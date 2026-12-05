using System;
using System.Threading;
using System.Threading.Tasks;

namespace DoctorHelp
{
    public enum GameScene { Office, Player_Home }

    public interface IDayFlowView
    {
        event Action OpenRequested;
        event Action TreatmentRequested;
        event Action DecisionConfirmed;
        event Action DeclineRequested;
        event Action EndDayRequested;
        event Action RetryRequested;
        event Action CancelTreatmentRequested;
        System.Collections.Generic.IReadOnlyList<string> SelectedMedicineIds { get; }
        TreatmentDecisionKind DecisionKind { get; }
        PoliceReportReason SelectedReportReason { get; }
        void ShowTreatmentError(string message);
        void ShowPreparation(int day);
        void ShowPreparationNavigationError(string message);
        Task RevealSceneAsync(CancellationToken token);
        Task FadeToBlackAsync(CancellationToken token);
        void ShowExamination(int day);
        void ShowTreatment(int day);
        // afterCutscene: the in-game end-of-day cutscene already played, so only the newspaper and the new-day line remain.
        Task PresentResultsAsync(DayTreatmentResult result, bool afterCutscene, CancellationToken token);
        void HideAll();
        void ShowFlowError(string message);
    }

    public interface IDaySceneService
    {
        IDayFlowView CurrentView { get; }
        INeighborhoodView CurrentNeighborhood { get; }
        Task<IDayFlowView> LoadAsync(GameScene scene, CancellationToken cancellation);
        Task<INeighborhoodView> LoadNeighborhoodAsync(string destination, CancellationToken cancellation);
        // Loads Endday_Cutscene and plays it to black. False when it could not play (the day still goes on).
        Task<bool> PlayDayEndCutsceneAsync(DayTreatmentResult result, CancellationToken cancellation);
        // Loads the DiningRoom scene and binds its Dinner view.
        Task<IDinnerView> LoadDinnerAsync(CancellationToken cancellation);
    }

    // The interactive evening (DiningRoom). The view owns meals/shop; the flow only listens for End day.
    public interface IDinnerView
    {
        event Action EndDayRequested;
        void ShowDinner(int day);
        // Locks End day while it is being processed; false re-enables it (e.g. after a failed save).
        void SetEndDayBusy(bool busy);
        void ShowEndDayError(string message);
        // Capture the selected meals before the checkpoint clears the saved evening.
        void CaptureEndDayMeal();
        Task PresentEndDayAsync(CancellationToken token);
        Task RevealSceneAsync(CancellationToken token);
        Task FadeToBlackAsync(CancellationToken token);
        void HideAll();
    }

    public interface INeighborhoodView
    {
        event Action<string> TravelRequested;
    }

    public interface IDayProfile
    {
        int CurrentDay { get; }
        // A Dinner checkpoint of the current day is waiting for End day (also after a restart).
        bool HasPendingDinner { get; }
        bool TryBeginDinner(PendingDaySettlement settlement, out string error);
        DayEndOutcome TryEndDay(out int completedDay, out string error);
    }

    public interface IPatientService { void EnsurePatient(); }
    public interface IAnimatedPatientService : IPatientService
    {
        bool HasRemainingPatients { get; }
        int ArrivedToday { get; }
        Task WaitForArrivalAsync(CancellationToken token);
        Task DepartAsync(CancellationToken token);
    }

    public interface IPatientMotionView
    {
        void ShowPatientArrival(int day);
        void ShowPatientDeparture(int day);
        void ShowWaitingForPatient();
        void ShowClientLimitReached(int secondsLeft);
    }

    // The clinic session's result, evaluated once per day for presentation (cutscene/report) and for the pending
    // settlement saved at Dinner entry. It never changes the profile: day completion happens only at End day.
    public sealed class DayResultSnapshotService
    {
        private readonly Func<int, DayTreatmentResult> evaluate;
        public DayTreatmentResult LatestResult { get; private set; }
        public DayResultSnapshotService(Func<int, DayTreatmentResult> evaluate) => this.evaluate = evaluate;
        public DayTreatmentResult Snapshot(int day)
        {
            if (LatestResult != null && LatestResult.Day == day) return LatestResult;
            var result = evaluate(day) ?? throw new InvalidOperationException("Could not evaluate the day.");
            if (result.Day != day) throw new InvalidOperationException("Unexpected day in the day result.");
            return LatestResult = result;
        }
        public DayTreatmentResult ResultFor(int day) => LatestResult != null && LatestResult.Day == day ? LatestResult : null;
    }

    public sealed class PreparationState : IDayFlowState
    {
        public DayStep Id => DayStep.Preparation;
        private readonly IDaySceneService scenes;
        private readonly IDayProfile profile;
        private readonly Action advance;
        private IDayFlowView view;
        private INeighborhoodView neighborhood;
        private CancellationToken lifetime;
        public bool IsNavigating { get; private set; }

        // Where Preparation opens: Player_Home, unless a scripted start says otherwise (day 4 dart tutorial: Street).
        private readonly Func<string> entryScene;

        public PreparationState(IDaySceneService scenes, IDayProfile profile, Action advance, Func<string> entryScene = null)
        {
            this.scenes = scenes;
            this.profile = profile;
            this.advance = advance;
            this.entryScene = entryScene;
        }

        public Task EnterAsync(CancellationToken token)
        {
            lifetime = token;
            var destination = entryScene?.Invoke();
            return ShowNeighborhoodAsync(string.IsNullOrWhiteSpace(destination) ? nameof(GameScene.Player_Home) : destination, token);
        }

        private async Task ShowNeighborhoodAsync(string destination, CancellationToken token)
        {
            var next = await scenes.LoadNeighborhoodAsync(destination, token);
            DetachPreparation();
            DetachNeighborhood();
            neighborhood = next;
            neighborhood.TravelRequested += Travel;
            view = scenes.CurrentView;
            if (view != null)
            {
                view.OpenRequested += OpenClinic;
                view.ShowPreparation(profile.CurrentDay);
                await view.RevealSceneAsync(token);
            }
        }

        private void OpenClinic()
        {
            if (!IsNavigating) advance();
        }

        private async void Travel(string destination) => await NavigateAsync(destination);

        private async Task NavigateAsync(string destination)
        {
            if (IsNavigating || lifetime.IsCancellationRequested) return;
            IsNavigating = true;
            try
            {
                await ShowNeighborhoodAsync(destination, lifetime);
            }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
            catch (Exception error)
            {
                UnityEngine.Debug.LogException(error);
                if (scenes.CurrentView == null && scenes.CurrentNeighborhood == null &&
                    !lifetime.IsCancellationRequested)
                {
                    // If the destination replaced the scene but could not bind its view, return to Preparation.
                    DetachPreparation();
                    DetachNeighborhood();
                    try { await ShowNeighborhoodAsync(nameof(GameScene.Player_Home), lifetime); }
                    catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
                    catch (Exception recoveryError) { UnityEngine.Debug.LogException(recoveryError); }
                }
                if (view != null && ReferenceEquals(view, scenes.CurrentView))
                    view.ShowPreparationNavigationError("Không thể chuyển cảnh. Hãy thử lại.");
            }
            finally { IsNavigating = false; }
        }

        private void DetachPreparation()
        {
            if (view == null) return;
            view.OpenRequested -= OpenClinic;
            if (view is not UnityEngine.Object component || component != null) view.HideAll();
            view = null;
        }

        private void DetachNeighborhood()
        {
            if (neighborhood == null) return;
            neighborhood.TravelRequested -= Travel;
            neighborhood = null;
        }

        public void Exit()
        {
            DetachPreparation();
            DetachNeighborhood();
        }
    }

    public sealed class ExaminationState : IDayFlowState
    {
        public DayStep Id => DayStep.Examination;
        private readonly IDaySceneService scenes;
        private readonly IDayProfile profile;
        private readonly IPatientService patients;
        private readonly Action advance;
        private readonly Action endDay;
        private readonly Action onExamStarted;
        private readonly Func<PatientExaminationProfile, string> recordRockHit;
        private IDayFlowView view;
        private OfficeHaunting haunting;
        internal bool RockHitRecorded { get; private set; }
        public ExaminationState(IDaySceneService scenes, IDayProfile profile, IPatientService patients,
            Action advance, Action endDay, Action onExamStarted = null,
            Func<PatientExaminationProfile, string> recordRockHit = null)
        {
            this.scenes = scenes; this.profile = profile; this.patients = patients;
            this.advance = advance; this.endDay = endDay; this.onExamStarted = onExamStarted;
            this.recordRockHit = recordRockHit;
        }
        public async Task EnterAsync(CancellationToken token)
        {
            view = await scenes.LoadAsync(GameScene.Office, token);
            RockHitRecorded = false;
            onExamStarted?.Invoke();
            view.EndDayRequested += endDay;
            if (view is IPatientMotionView motionView) motionView.ShowPatientArrival(profile.CurrentDay);
            patients.EnsurePatient();
            if (patients is IAnimatedPatientService animated) await animated.WaitForArrivalAsync(token);
            view.TreatmentRequested += advance;
            haunting = (view as SceneGameplayUI)?.OfficeHaunting;
            if (haunting != null) haunting.PatientStruck += OnPatientStruck;
            view.ShowExamination(profile.CurrentDay);
        }
        private void OnPatientStruck(PatientExaminationProfile patient)
        {
            string error = recordRockHit?.Invoke(patient);
            if (error != null)
            {
                UnityEngine.Object.Destroy(patient.RockReaction.gameObject);
                patient.RockReaction = null;
                view.ShowPreparationNavigationError(error);
                return;
            }
            RockHitRecorded = true;
            advance();
        }
        public void Exit()
        {
            if (haunting != null) haunting.PatientStruck -= OnPatientStruck;
            haunting = null;
            if (view == null) return;
            view.EndDayRequested -= endDay;
            view.TreatmentRequested -= advance;
            view.HideAll();
            view = null;
        }
    }

    public sealed class TreatmentDecisionState : IDayFlowState
    {
        public DayStep Id => DayStep.TreatmentDecision;
        private readonly IDaySceneService scenes;
        private readonly IDayProfile profile;
        private readonly Action advance;
        private readonly Action cancel;
        private readonly Func<System.Collections.Generic.IReadOnlyList<string>, string> confirm;
        private readonly Func<PoliceReportReason, string> report;
        private readonly Func<string> decline;
        private bool committed;
        private IDayFlowView view;
        public System.Collections.Generic.IReadOnlyList<string> SelectedMedicineIds { get; private set; } = Array.Empty<string>();
        public TreatmentDecisionState(IDaySceneService scenes, IDayProfile profile, Action advance,
            Action cancel, Func<System.Collections.Generic.IReadOnlyList<string>, string> confirm, Func<PoliceReportReason, string> report,
            Func<string> decline)
        { this.scenes = scenes; this.profile = profile; this.advance = advance; this.cancel = cancel; this.confirm = confirm; this.report = report; this.decline = decline; }
        public async Task EnterAsync(CancellationToken token)
        {
            SelectedMedicineIds = Array.Empty<string>();
            committed = false;
            view = await scenes.LoadAsync(GameScene.Office, token);
            view.DecisionConfirmed += ConfirmTreatment;
            view.DeclineRequested += ConfirmDecline;
            view.CancelTreatmentRequested += cancel;
            view.ShowTreatment(profile.CurrentDay);
        }
        private void ConfirmTreatment()
        {
            if (committed) return;
            if (view.DecisionKind == TreatmentDecisionKind.ReportToPolice)
            {
                if (view.SelectedReportReason == PoliceReportReason.None) return;
                string reportError = report(view.SelectedReportReason);
                if (reportError != null) { view.ShowTreatmentError(reportError); return; }
                committed = true;
                advance();
                return;
            }
            // Keep a snapshot of the confirmed selection as the popup closes.
            var ids = new System.Collections.Generic.List<string>(view.SelectedMedicineIds);
            string error = confirm(ids);
            if (error != null) { view.ShowTreatmentError(error); return; }
            committed = true;
            SelectedMedicineIds = ids.AsReadOnly();
            advance();
        }
        private void ConfirmDecline()
        {
            if (committed) return;
            string error = decline();
            if (error != null) { view.ShowTreatmentError(error); return; }
            committed = true;
            advance();
        }
        public void Exit()
        {
            if (view == null) return;
            view.DecisionConfirmed -= ConfirmTreatment;
            view.DeclineRequested -= ConfirmDecline;
            view.CancelTreatmentRequested -= cancel;
            view.HideAll();
            view = null;
        }
    }

    public sealed class PatientDepartureState : IDayFlowState
    {
        public DayStep Id => DayStep.PatientDeparture;
        private readonly IDaySceneService scenes;
        private readonly IDayProfile profile;
        private readonly IAnimatedPatientService patients;
        private readonly ClinicClock clock;
        private readonly Func<bool> acceptingPatients;
        private readonly Func<int> signLevel;
        private readonly Func<float> rating;
        private readonly Action clientLimitReached;
        private const int ClientLimitCountdownSeconds = 10; // 2026-12-01, was 15.
        private readonly Action endDay;
        private IDayFlowView view;
        public PatientDepartureState(IDaySceneService scenes, IDayProfile profile, IAnimatedPatientService patients,
            Action endDay, ClinicClock clock, Func<bool> acceptingPatients, Func<int> signLevel, Func<float> rating,
            Action clientLimitReached)
        { this.scenes = scenes; this.profile = profile; this.patients = patients; this.endDay = endDay; this.clock = clock; this.acceptingPatients = acceptingPatients; this.signLevel = signLevel; this.rating = rating; this.clientLimitReached = clientLimitReached; }
        public async Task EnterAsync(CancellationToken token)
        {
            view = await scenes.LoadAsync(GameScene.Office, token);
            view.EndDayRequested += endDay;
            var motion = view as IPatientMotionView;
            motion?.ShowPatientDeparture(profile.CurrentDay);
            await patients.DepartAsync(token);
            if (!acceptingPatients()) return;

            // The rating caps today's clients; once reached, count down and close like a normal day end.
            if (patients.ArrivedToday >= ClinicDemand.DailyClientLimit(rating(), signLevel()))
            {
                clientLimitReached();
                for (int secondsLeft = ClientLimitCountdownSeconds; secondsLeft > 0; secondsLeft--)
                {
                    motion?.ShowClientLimitReached(secondsLeft);
                    float until = UnityEngine.Time.unscaledTime + 1f;
                    while (UnityEngine.Time.unscaledTime < until)
                        await UnityEngine.Awaitable.NextFrameAsync(token);
                }
                return;
            }

            double delay = patients.HasRemainingPatients
                ? ClinicDemand.NextPatientDelay(signLevel(), rating(), UnityEngine.Random.value, UnityEngine.Random.value)
                : double.PositiveInfinity;
            if (delay <= 0) return;

            motion?.ShowWaitingForPatient();
            double nextArrival = clock.ElapsedSeconds + delay;
            while (acceptingPatients() && clock.ElapsedSeconds < nextArrival)
                await UnityEngine.Awaitable.NextFrameAsync(token);
        }
        public void Exit()
        {
            if (view == null) return;
            view.EndDayRequested -= endDay;
            view.HideAll();
            view = null;
        }
    }

    // End of the clinic session: presentation only. Freezes the session result (patients, earnings, passive gold
    // and play time are taken now), plays the win/fail cutscene when there is one and shows the report. Nothing
    // is settled and no ad is shown here; the flow then moves to Dinner of the same day.
    public sealed class DayResultsState : IDayFlowState
    {
        public DayStep Id => DayStep.DayResults;
        private readonly IDaySceneService scenes;
        private readonly IDayProfile profile;
        private readonly DayResultSnapshotService snapshots;
        private IDayFlowView view;
        // A retry after the cutscene (e.g. Home failed to load) does not replay it.
        private int? cutsceneShownDay;
        public DayResultsState(IDaySceneService scenes, IDayProfile profile, DayResultSnapshotService snapshots)
        { this.scenes = scenes; this.profile = profile; this.snapshots = snapshots; }
        public async Task EnterAsync(CancellationToken token)
        {
            int day = profile.CurrentDay;
            if (scenes.CurrentView != null) await scenes.CurrentView.FadeToBlackAsync(token);
            var result = snapshots.Snapshot(day);
            // Days with someone cured, jailed or dead show the in-game cutscene; a day without patients, or where
            // every patient ran out of patience and left, goes straight to Home and the report.
            bool cutsceneShown = cutsceneShownDay == day;
            if (result.HasCutscenePatients && !cutsceneShown && await scenes.PlayDayEndCutsceneAsync(result, token))
            {
                cutsceneShownDay = day;
                cutsceneShown = true;
            }
            await scenes.LoadNeighborhoodAsync(nameof(GameScene.Player_Home), token);
            view = scenes.CurrentView;
            await view.PresentResultsAsync(result, cutsceneShown, token);
        }
        public void Exit()
        { if (view == null) return; view.HideAll(); view = null; }
    }

    // The evening of day N in DiningRoom. Entering checkpoints the profile with day N's pending settlement (still
    // day N, nothing settled) before anything is interactive; a saved evening is resumed as is. End day is the
    // only official end of the day: it settles day N once, starts N+1, then shows the end-of-day ad and moves on
    // to Preparation. A failed save keeps the evening for a retry; a failed scene load after a successful save
    // only retries the transition.
    public sealed class DinnerState : IDayFlowState
    {
        public DayStep Id => DayStep.Dinner;
        private readonly IDaySceneService scenes;
        private readonly IDayProfile profile;
        private readonly DayResultSnapshotService snapshots;
        private readonly IDayEndAdvertisement advertisement;
        private readonly Action advance;
        private IDinnerView view;
        private CancellationToken lifetime;
        private bool ending;
        // Set after a successful End day: a re-entry (retry) never ends the next day by itself.
        private int? completedDay;
        public DinnerState(IDaySceneService scenes, IDayProfile profile, DayResultSnapshotService snapshots,
            Action advance, IDayEndAdvertisement advertisement = null)
        {
            this.scenes = scenes; this.profile = profile; this.snapshots = snapshots;
            this.advance = advance; this.advertisement = advertisement;
        }
        public async Task EnterAsync(CancellationToken token)
        {
            lifetime = token;
            ending = false;
            completedDay = null;
            if (!profile.HasPendingDinner)
            {
                var result = snapshots.ResultFor(profile.CurrentDay) ??
                    throw new InvalidOperationException("The day result is missing; Dinner cannot start.");
                if (!profile.TryBeginDinner(PendingDaySettlement.From(result), out var error))
                    throw new InvalidOperationException(error);
            }
            if (scenes.CurrentView != null) await scenes.CurrentView.FadeToBlackAsync(token);
            view = await scenes.LoadDinnerAsync(token);
            view.EndDayRequested += EndDay;
            view.ShowDinner(profile.CurrentDay);
            await view.RevealSceneAsync(token);
        }

        private async void EndDay()
        {
            if (ending || view == null || lifetime.IsCancellationRequested) return;
            ending = true; // Double clicks and repeated events are ignored while this runs.
            view.SetEndDayBusy(true);
            try
            {
                if (!completedDay.HasValue)
                {
                    view.CaptureEndDayMeal();
                    var outcome = profile.TryEndDay(out int day, out string error);
                    if (outcome == DayEndOutcome.Failed)
                    {
                        view.ShowEndDayError(error);
                        view.SetEndDayBusy(false);
                        ending = false;
                        return;
                    }
                    completedDay = outcome == DayEndOutcome.Completed ? day : profile.CurrentDay - 1;
                }
                await view.PresentEndDayAsync(lifetime);
                if (advertisement != null)
                {
                    // Same service and placement as before, now after the End day checkpoint. A failed or missing
                    // ad never rolls the day back.
                    try { await advertisement.ShowAfterResultsAsync(completedDay.Value, lifetime); }
                    catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { throw; }
                    catch (Exception adError) { UnityEngine.Debug.LogException(adError); }
                }
                advance();
            }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
            catch (Exception error)
            {
                UnityEngine.Debug.LogException(error);
                if (view != null && !(view is UnityEngine.Object component && component == null))
                {
                    view.ShowEndDayError("Could not continue. Tap End day to retry.");
                    view.SetEndDayBusy(false);
                }
                ending = false;
            }
        }

        public void Exit()
        {
            if (view == null) return;
            view.EndDayRequested -= EndDay;
            if (view is not UnityEngine.Object component || component != null) view.HideAll();
            view = null;
        }
    }
}
