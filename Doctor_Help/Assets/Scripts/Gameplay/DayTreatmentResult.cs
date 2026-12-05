using System;
using System.Collections.Generic;

namespace DoctorHelp
{
    public sealed class DayTreatmentResult
    {
        internal const int CorrectGold = 25;
        // A failed patient earns nothing (2026-11-27); some failures are fined instead (see the FineGold constants).
        internal const int IncorrectGold = 0;
        // A Vampire/Zombie the player did not report to the police: fined at day end (2026-11-30; 30 -> 20 on 2026-12-03).
        public const int PoliceFineGold = 20;
        // An ordinary patient reported to the police (false report) / one who ran out of patience and left (2026-11-30).
        public const int FalseReportFineGold = 20;
        public const int WalkOutFineGold = 10;
        // An ordinary patient given the wrong or incomplete medicine (who dies of it), 2026-12-03.
        public const int WrongMedicineFineGold = 15;
        public int Day { get; }
        public int CorrectPatients { get; }
        public int IncorrectPatients { get; }
        public bool HasCompletedConsultations => CorrectPatients > 0 || IncorrectPatients > 0;
        public bool IsSuccess => HasCompletedConsultations && IncorrectPatients == 0;
        // (2026-11-30) Only an ordinary patient given the wrong medicine dies: the fail cutscene/video. Walk-outs,
        // unreported Vampires/Zombies (fined instead), false police reports, declines... all play the win cutscene.
        public bool HasDeaths { get; }
        // Someone to show in Endday_Cutscene. A day where every patient walked out skips it and goes to the report.
        public bool HasCutscenePatients { get; }
        public int TotalEarn { get; }
        // Police fines (positive number), shown as "Fine" in the report and taken from the balance.
        public int TotalLoss { get; }
        public int FinedPatients { get; }
        // Gold already paid for medicines when they were given (display only, 2026-12-03): the balance this report starts
        // from (GoldBefore) is after these payments, so they are not part of NetGold.
        public int TotalMedicineCost { get; }
        public int NetGold => TotalEarn - TotalLoss;
        // TOTAL EARN shown on the report (2026-12-03): the day's profit, earnings minus fines minus the medicines paid at
        // Give. Display only: the gold credited at Dinner stays NetGold, since medicines were already paid when given.
        public int ReportedEarn => checked(NetGold - TotalMedicineCost);
        public int GoldBefore { get; }
        public int GoldAfter => checked(GoldBefore + NetGold);
        public IReadOnlyList<PatientTreatmentResult> Patients { get; }
        public float? DailyRating { get; }
        public bool HasDirtyClinicFeedback { get; }
        public bool HasColdClinicFeedback { get; }
        // Passive income from furniture (gold per minute open), already included in TotalEarn.
        public int PassiveGold { get; }
        // True when the rating-based daily client limit closed the clinic early.
        public bool ClientLimitReached { get; internal set; }
        public DayTreatmentResult(int day, int correct, int incorrect)
            : this(day, correct, incorrect, 0, new List<PatientTreatmentResult>()) { }
        internal DayTreatmentResult(int day, int correct, int incorrect, int goldBefore, List<PatientTreatmentResult> patients,
            int passiveGold = 0)
        {
            Day = day;
            CorrectPatients = correct;
            IncorrectPatients = incorrect;
            GoldBefore = goldBefore;
            Patients = patients.AsReadOnly();
            TotalEarn = patients.Count == 0 ? checked(correct * CorrectGold) : 0;
            float totalStars = 0;
            int votes = 0;
            foreach (var patient in patients)
            {
                if (patient.IsCorrect) TotalEarn = checked(TotalEarn + patient.GoldDelta);
                if (patient.IsFined) { TotalLoss = checked(TotalLoss - patient.GoldDelta); FinedPatients++; }
                TotalMedicineCost = checked(TotalMedicineCost + patient.MedicineCost);
                if (patient.FeedbackStars is not float stars) continue;
                totalStars += stars;
                votes++;
                HasDirtyClinicFeedback |= patient.RatingReducedByDirt;
                HasColdClinicFeedback |= patient.RatingReducedByGhost;
            }
            if (votes > 0) DailyRating = totalStars / votes;
            HasDeaths = patients.Count == 0 ? incorrect > 0 : patients.Exists(x => x.DiedFromMedicine);
            HasCutscenePatients = patients.Count == 0 ? correct > 0 || incorrect > 0 : patients.Exists(x => !x.LeftWithoutTreatment);
            PassiveGold = passiveGold;
            TotalEarn = checked(TotalEarn + passiveGold);
        }
    }

    public enum TreatmentTextTone { Normal, Correct, Incorrect }

    public sealed class TreatmentTextPart
    {
        public string Text { get; }
        public TreatmentTextTone Tone { get; }
        public TreatmentTextPart(string text, TreatmentTextTone tone = TreatmentTextTone.Normal)
        { Text = text; Tone = tone; }
    }

    // Immutable presentation snapshot survives journal cleanup and Home/video retries.
    public sealed class PatientTreatmentResult
    {
        public string NpcId { get; }
        public string NpcName { get; }
        public string Illness { get; }
        public bool IsCorrect { get; }
        public float? FeedbackStars { get; }
        public bool IsJailed { get; }
        // Ran out of patience and left (TreatmentDecisionKind.LostPatience): no gold, 1 star, not in the death scene.
        public bool LeftWithoutTreatment { get; }
        // An ordinary patient (not Vampire/Zombie) who took the wrong medicine: dies in the end-of-day cutscene.
        public bool DiedFromMedicine { get; }
        // Fined at day end (2026-11-30): unreported Vampire/Zombie (any other action) PoliceFineGold, false police report
        // on an ordinary patient FalseReportFineGold, ordinary patient who walked out WalkOutFineGold, ordinary patient given the
        // wrong medicine WrongMedicineFineGold (2026-12-03). Never stacked: one fine per patient.
        public bool IsFined => FineGold > 0;
        public int FineGold { get; }
        public bool ReportedToPolice { get; }
        public bool RatingReducedByDirt { get; }
        public bool RatingReducedByGhost { get; }
        public int GoldDelta { get; }
        // Gold paid for the medicines given to this patient, at Give time (display only; already out of the balance).
        public int MedicineCost { get; }
        public IReadOnlyList<TreatmentTextPart> Required { get; }
        public IReadOnlyList<TreatmentTextPart> Action { get; }
        internal PatientTreatmentResult(TreatmentJournal.Entry entry, bool correct, bool isPoliceCase,
            List<TreatmentTextPart> required, List<TreatmentTextPart> action, float clinicDirtPenalty,
            float receptionRatingBonus, float goldMultiplier, float ghostPenalty)
        {
            NpcId = entry.npcId; NpcName = entry.npcName; IsCorrect = correct;
            ReportedToPolice = entry.decisionKind == TreatmentDecisionKind.ReportToPolice;
            LeftWithoutTreatment = entry.decisionKind == TreatmentDecisionKind.LostPatience;
            DiedFromMedicine = !isPoliceCase && !correct && entry.decisionKind == TreatmentDecisionKind.GiveMedicine;
            FineGold = correct ? 0 : isPoliceCase ? (ReportedToPolice ? 0 : DayTreatmentResult.PoliceFineGold) :
                ReportedToPolice ? DayTreatmentResult.FalseReportFineGold :
                LeftWithoutTreatment ? DayTreatmentResult.WalkOutFineGold :
                DiedFromMedicine ? DayTreatmentResult.WrongMedicineFineGold : 0;
            GoldDelta = correct ? (int)Math.Round(DayTreatmentResult.CorrectGold * goldMultiplier, MidpointRounding.AwayFromZero) :
                IsFined ? -FineGold : DayTreatmentResult.IncorrectGold;
            IsJailed = isPoliceCase && correct;
            foreach (var medicine in entry.medicines) MedicineCost = checked(MedicineCost + Math.Max(0, medicine.price));
            if (!isPoliceCase)
            {
                int baseStars = correct ? Math.Clamp(entry.patienceStars, 1, 5) : 1;
                float withoutGhosts = PatientReview.Stars(baseStars, clinicDirtPenalty, 0f, receptionRatingBonus);
                float stars = PatientReview.Stars(baseStars, clinicDirtPenalty, ghostPenalty, receptionRatingBonus);
                FeedbackStars = stars;
                RatingReducedByDirt = withoutGhosts < Math.Min(baseStars + receptionRatingBonus, PlayerProfileData.MaxRating);
                RatingReducedByGhost = stars < withoutGhosts;
            }
            Illness = string.Join(" + ", entry.sicknesses.ConvertAll(x => x.name));
            Required = required.AsReadOnly(); Action = action.AsReadOnly();
        }
    }

    public enum ReviewReason { None = 0, Dirty = 1, Cold = 2, Slow = 3 }

    // One rating rule for the newspaper and the patient's spoken review when leaving (2026-11-27).
    public static class PatientReview
    {
        // patienceStars (1-5, 1 for a wrong treatment at day end) minus dirt and cold (home flies) plus the
        // reception bonus, clamped to 1..MaxRating.
        public static float Stars(int baseStars, float dirtPenalty, float ghostPenalty, float receptionBonus) =>
            Math.Clamp(baseStars - dirtPenalty - ghostPenalty + receptionBonus, 1f, PlayerProfileData.MaxRating);

        // The cause that cost the most stars (ties: dirty, cold, slow). None when nothing was deducted.
        public static ReviewReason MainReason(int patienceStars, float dirtPenalty, float ghostPenalty)
        {
            float slow = 5 - Math.Clamp(patienceStars, 1, 5);
            var reason = ReviewReason.None;
            float worst = 0f;
            if (dirtPenalty > worst) { worst = dirtPenalty; reason = ReviewReason.Dirty; }
            if (ghostPenalty > worst) { worst = ghostPenalty; reason = ReviewReason.Cold; }
            if (slow > worst) reason = ReviewReason.Slow;
            return reason;
        }
    }

    public static class TreatmentEvaluator
    {
        public static DayTreatmentResult Evaluate(int day, TreatmentJournal.Day history, AllSickness medical,
            int goldBefore = 0, float clinicDirtPenalty = 0f, float receptionRatingBonus = 0f,
            float goldMultiplier = 1f, float ghostPenalty = 0f, int passiveGold = 0)
        {
            if (!(goldMultiplier >= 1f && float.IsFinite(goldMultiplier)))
                throw new ArgumentOutOfRangeException(nameof(goldMultiplier));
            if (passiveGold < 0) throw new ArgumentOutOfRangeException(nameof(passiveGold));
            if (!(ghostPenalty >= 0f && float.IsFinite(ghostPenalty)))
                throw new ArgumentOutOfRangeException(nameof(ghostPenalty));
            if (!(clinicDirtPenalty >= 0f && float.IsFinite(clinicDirtPenalty)))
                throw new ArgumentOutOfRangeException(nameof(clinicDirtPenalty));
            if (!(receptionRatingBonus >= 0f && float.IsFinite(receptionRatingBonus)))
                throw new ArgumentOutOfRangeException(nameof(receptionRatingBonus));
            if (day < 1 || (history != null && (history.day != day || history.treatments == null)))
                throw new InvalidOperationException("Missing treatment history for the closing day.");
            if (history == null || history.treatments.Count == 0)
                return new DayTreatmentResult(day, 0, 0, goldBefore, new List<PatientTreatmentResult>(), passiveGold);
            if (medical == null || medical.PillProfile == null)
                throw new InvalidOperationException("Medical catalogue is unavailable for day results.");
            int correct = 0, incorrect = 0;
            var patients = new List<PatientTreatmentResult>();
            var consultations = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in history.treatments)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.consultationId) || !consultations.Add(entry.consultationId))
                    throw new InvalidOperationException("Treatment history contains a missing or duplicate consultation.");
                bool valid = IsCorrect(entry, medical);
                if (valid) correct++; else incorrect++;
                patients.Add(BuildPatient(entry, medical, valid, clinicDirtPenalty, receptionRatingBonus, goldMultiplier, ghostPenalty));
            }
            return new DayTreatmentResult(day, correct, incorrect, goldBefore, patients, passiveGold);
        }

        private static PatientTreatmentResult BuildPatient(TreatmentJournal.Entry entry, AllSickness medical,
            bool correct, float clinicDirtPenalty, float receptionRatingBonus, float goldMultiplier, float ghostPenalty)
        {
            var required = new List<TreatmentTextPart>();
            var action = new List<TreatmentTextPart>();
            bool police = entry.sicknesses.Exists(x => x.id == NpcMedicalConditions.Vampire || x.id == NpcMedicalConditions.Zombie);
            var requiredIds = new HashSet<string>(StringComparer.Ordinal);
            if (police)
            {
                string reason = entry.sicknesses.Exists(x => x.id == NpcMedicalConditions.Vampire) ? "Vampire infected" : "Zombie infected";
                required.Add(new TreatmentTextPart("Report to police (" + reason + ")"));
            }
            else
                foreach (var disease in entry.sicknesses)
                    foreach (var id in medical.Find(disease.id).PillIds)
                        if (requiredIds.Add(id))
                        {
                            bool supplied = entry.decisionKind == TreatmentDecisionKind.GiveMedicine && entry.medicines.Exists(x => x.id == id && x.quantity > 0);
                            required.Add(new TreatmentTextPart(medical.PillProfile.Find(id).DisplayName,
                                supplied ? TreatmentTextTone.Normal : TreatmentTextTone.Incorrect));
                        }
            if (!police && entry.sicknesses.Exists(x => medical.Find(x.id).Treatment == SicknessTreatment.RemoveGhosts))
            {
                required.Insert(0, new TreatmentTextPart("Remove all flies"));
                action.Add(new TreatmentTextPart(entry.hauntingCleared ? "Removed all flies" : "Flies remaining",
                    entry.hauntingCleared ? TreatmentTextTone.Correct : TreatmentTextTone.Incorrect));
            }
            if (entry.decisionKind == TreatmentDecisionKind.HitPatientWithRock)
                action.Add(new TreatmentTextPart("Hit patient with a rock", TreatmentTextTone.Incorrect));
            else if (entry.decisionKind == TreatmentDecisionKind.Decline)
                action.Add(new TreatmentTextPart("Declined patient", TreatmentTextTone.Incorrect));
            else if (entry.decisionKind == TreatmentDecisionKind.LostPatience)
                action.Add(new TreatmentTextPart("Patient ran out of patience and left", TreatmentTextTone.Incorrect));
            else if (entry.decisionKind == TreatmentDecisionKind.ReportToPolice)
            {
                string reason = entry.reportReason == PoliceReportReason.VampireInfected ? "Vampire infected" :
                    entry.reportReason == PoliceReportReason.ZombieInfected ? "Zombie infected" : "Unspecified";
                action.Add(new TreatmentTextPart("Reported to police (" + reason + ")",
                    correct ? TreatmentTextTone.Correct : TreatmentTextTone.Incorrect));
            }
            else
            {
                foreach (var item in entry.medicines)
                    if (item.quantity > 0)
                        action.Add(new TreatmentTextPart(item.name, police ? TreatmentTextTone.Incorrect :
                            requiredIds.Contains(item.id) ? TreatmentTextTone.Correct : TreatmentTextTone.Normal));
                if (entry.medicines.Count == 0 && (police || requiredIds.Count > 0))
                    action.Add(new TreatmentTextPart("No medicine given", TreatmentTextTone.Incorrect));
                if (!police)
                    foreach (var part in required)
                        if (part.Tone == TreatmentTextTone.Incorrect)
                            action.Add(new TreatmentTextPart("Missing: " + part.Text, TreatmentTextTone.Incorrect));
            }
            if (police && !correct && entry.decisionKind != TreatmentDecisionKind.ReportToPolice)
                action.Add(new TreatmentTextPart("Fine: not reported to police", TreatmentTextTone.Incorrect));
            else if (!police && entry.decisionKind == TreatmentDecisionKind.ReportToPolice)
                action.Add(new TreatmentTextPart("Fine: false police report", TreatmentTextTone.Incorrect));
            else if (!police && entry.decisionKind == TreatmentDecisionKind.LostPatience)
                action.Add(new TreatmentTextPart("Fine: patient left", TreatmentTextTone.Incorrect));
            else if (!police && !correct && entry.decisionKind == TreatmentDecisionKind.GiveMedicine)
                action.Add(new TreatmentTextPart("Fine: wrong medicine", TreatmentTextTone.Incorrect));
            return new PatientTreatmentResult(entry, correct, police, required, action,
                clinicDirtPenalty, receptionRatingBonus, goldMultiplier, ghostPenalty);
        }

        private static bool IsCorrect(TreatmentJournal.Entry entry, AllSickness medical)
        {
            if (entry.sicknesses == null || entry.medicines == null)
                throw new InvalidOperationException("Treatment history is incomplete.");
            var diseases = new HashSet<string>(StringComparer.Ordinal);
            var definitions = new List<SicknessDefinition>();
            foreach (var item in entry.sicknesses)
            {
                var sickness = item != null ? medical.Find(item.id) : null;
                if (sickness == null || !diseases.Add(item.id))
                    throw new InvalidOperationException("Treatment references a missing or duplicate disease.");
                definitions.Add(sickness);
            }
            bool vampire = diseases.Contains(NpcMedicalConditions.Vampire), zombie = diseases.Contains(NpcMedicalConditions.Zombie);
            if (vampire && zombie) throw new InvalidOperationException("A patient cannot have both Vampire and Zombie Infection.");
            if (vampire || zombie)
            {
                var expected = vampire ? PoliceReportReason.VampireInfected : PoliceReportReason.ZombieInfected;
                return entry.decisionKind == TreatmentDecisionKind.ReportToPolice && entry.reportReason == expected &&
                    entry.reportedSicknessId == PoliceReportReasons.SicknessId(expected) && entry.medicines.Count == 0;
            }
            if (entry.decisionKind != TreatmentDecisionKind.GiveMedicine ||
                (!entry.hauntingCleared && definitions.Exists(x => x.Treatment == SicknessTreatment.RemoveGhosts))) return false;
            var required = new HashSet<string>(StringComparer.Ordinal);
            foreach (var sickness in definitions)
            {
                if (sickness.Treatment == SicknessTreatment.RemoveGhosts) continue;
                if (sickness.Treatment != SicknessTreatment.RequiredPills || sickness.PillIds.Count == 0)
                    throw new InvalidOperationException("Missing or unsupported treatment recipe: " + sickness.DisplayName);
                var own = new HashSet<string>(StringComparer.Ordinal);
                foreach (var id in sickness.PillIds)
                {
                    if (medical.PillProfile.Find(id) == null || !own.Add(id))
                        throw new InvalidOperationException("Invalid medicine recipe: " + sickness.DisplayName);
                    required.Add(id);
                }
            }
            var provided = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in entry.medicines)
            {
                if (item == null || medical.PillProfile.Find(item.id) == null)
                    throw new InvalidOperationException("Treatment references a missing medicine.");
                if (item.quantity > 0) provided.Add(item.id);
            }
            // Each distinct required type needs one unit. Extra medicine is allowed by design.
            return required.IsSubsetOf(provided);
        }
    }
}
