using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace DoctorHelp
{
    [DisallowMultipleComponent]
    public sealed class PatientSpawnPoint : MonoBehaviour
    {
        [SerializeField] private NpcProfile npcProfile;
        private GameObject patient;
        private PatientExaminationProfile currentPatient;
        // Office is loaded once per working day. A fresh scene gets a fresh roster.
        private List<NpcDefinition>[] remainingPatients;
        private DifficultyProfile difficultySettings;
        private int difficultyProgress;
        private bool hasSpawnedPatient;
        private bool departureStarted, paused, unfocused, skipPatienceFrame;
        // Raised every frame while the current patient is out of patience and not yet handled; DailyGameLoop decides.
        internal static event Action<PatientExaminationProfile> PatienceRanOut;
        [Header("Out of patience")]
        [SerializeField] private ParticleSystem angryEffect;
        [SerializeField] private GameObject madEyesPrefab;
        [SerializeField] private string[] walkoutLines = { "I waited for too long!", "This is a waste of time!" };
        [SerializeField, Min(0f)] private float walkoutLineHoldSeconds = 1.5f;
        [Header("Review on leaving (after medicine)")]
        [Tooltip("Seconds the review line and its star rating stay up before the patient walks out.")]
        [SerializeField, Min(0)] private float reviewHoldSeconds = 3f;
        [SerializeField] private string reviewDirtyLine = "Your clinic is too dirty!";
        [SerializeField] private string reviewColdLine = "It's too cold here!";
        [SerializeField] private string reviewSlowLine = "This clinic is so slow!";
        [SerializeField] private string reviewAwesomeLine = "You are awesome!";
        [Tooltip("4 stars or more with a deduction. {0} = the reason line starting in lower case.")]
        [SerializeField] private string reviewAwesomeButFormat = "You are awesome, but {0}";
        [SerializeField, Min(1)] private float reviewAwesomeStars = 4f;
        private bool medicineThanksStarted, walkoutStarted, reviewStarted;
        private static readonly int IdleState = Animator.StringToHash("Base Layer.NPC_Idle");
        private static readonly int DepartureState = Animator.StringToHash("Base Layer.A_Walk_Out");
        public NpcProfile NpcProfile => npcProfile;
        public PatientExaminationProfile CurrentPatient => patient != null ? currentPatient : null;
        public bool IsDeparting => departureStarted;
        // Office is reloaded each working day, so this counts today's admitted patients.
        public int ArrivedCount { get; private set; }
        public bool HasRemainingPatients => remainingPatients != null &&
            Array.Exists(remainingPatients, group => group.Count > 0);
        private void Awake() => unfocused = !Application.isFocused;

        internal float LastPatienceDelta { get; private set; }
        private void Update()
        {
            LastPatienceDelta = 0;
            if (!paused && !unfocused && !skipPatienceFrame && currentPatient != null &&
                FirstRunTutorial.Instance?.IsHauntedActive != true && !OfficeRewardedAdPause.Active)
            {
                LastPatienceDelta = Time.unscaledDeltaTime;
                currentPatient.AdvancePatience(LastPatienceDelta);
            }
            // This consultation clock is ticked once, regardless of how many UI views display it.
            if (currentPatient != null && currentPatient.CanReceivePatienceReward)
                currentPatient.PatienceOffer.Tick(currentPatient.PatienceSecondsLeft,LastPatienceDelta);
            skipPatienceFrame = false;
            if (currentPatient != null && currentPatient.OutOfPatience && !currentPatient.PatienceOutHandled && !departureStarted)
                PatienceRanOut?.Invoke(currentPatient);
        }

        private void OnApplicationPause(bool value) { paused = value; skipPatienceFrame = true; }
        private void OnApplicationFocus(bool focused) { unfocused = !focused; skipPatienceFrame = true; }

        private Animator RequireAnimator()
        {
            var animator = patient != null ? patient.GetComponentInChildren<Animator>() : null;
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null ||
                !animator.HasState(0, IdleState) || !animator.HasState(0, DepartureState))
                throw new InvalidOperationException("Patient requires the arrival/idle/departure animation controller.");
            return animator;
        }

        public async Task WaitForArrivalAsync(CancellationToken token)
        {
            var animator = RequireAnimator();
            while (true)
            {
                token.ThrowIfCancellationRequested();
                if (animator == null || !animator.isActiveAndEnabled)
                    throw new InvalidOperationException("Patient animator was removed during arrival.");
                if (!animator.IsInTransition(0) && animator.GetCurrentAnimatorStateInfo(0).fullPathHash == IdleState)
                {
                    CurrentPatient.BeginPatience();
                    skipPatienceFrame = true;
                    patient.GetComponent<NpcDialogue>()?.BeginAfterArrival();
                    return;
                }
                await Awaitable.NextFrameAsync(token);
            }
        }

        // The review the patient believes in when leaving: wrong medicine is only found out at day end, so the
        // stars use the patience stars like a correct treatment (same rule as the newspaper otherwise).
        private (string line, float stars) BuildReview(PatientExaminationProfile patient)
        {
            var profile = PlayerProfileService.Instance;
            if (patient == null || profile == null || !profile.IsLoaded) return (null, 0f);
            float dirt = profile.ClinicDirtPenalty();
            float cold = ClinicDemand.HomeGhostRatingPenalty(profile.GhostNumber);
            float stars = PatientReview.Stars(patient.PatienceStars, dirt, cold, profile.ReceptionRatingBonus);
            var reason = stars >= PlayerProfileData.MaxRating ? ReviewReason.None : PatientReview.MainReason(patient.PatienceStars, dirt, cold);
            return (ComposeReview(stars, reason, reviewDirtyLine, reviewColdLine, reviewSlowLine, reviewAwesomeLine,
                reviewAwesomeButFormat, reviewAwesomeStars), stars);
        }

        // < awesomeStars: the reason line; >= awesomeStars: "You are awesome, but <reason>"; no reason: awesome line.
        internal static string ComposeReview(float stars, ReviewReason reason, string dirty, string cold, string slow,
            string awesome, string awesomeButFormat, float awesomeStars)
        {
            string because = reason switch
            {
                ReviewReason.Dirty => dirty,
                ReviewReason.Cold => cold,
                ReviewReason.Slow => slow,
                _ => null
            };
            if (string.IsNullOrEmpty(because)) return awesome;
            if (stars >= awesomeStars) return string.Format(awesomeButFormat, char.ToLowerInvariant(because[0]) + because.Substring(1));
            return because;
        }

        public async Task DepartAsync(CancellationToken token)
        {
            // A successful departure is idempotent if a later transition needs retrying.
            if (patient == null) return;
            var animator = RequireAnimator();
            if (!departureStarted)
            {
                CurrentPatient.StopPatience();
                if (CurrentPatient.RockReaction != null)
                    await CurrentPatient.RockReaction.PlayAsync(token);
                else if (CurrentPatient.WalkedOut && !walkoutStarted)
                {
                    walkoutStarted = true;
                    await PlayWalkoutAsync(token);
                }
                else if (CurrentPatient.HasReceivedMedicine && patient.TryGetComponent<NpcDialogue>(out var dialogue))
                {
                    if (!medicineThanksStarted)
                    {
                        dialogue.ThankForMedicine();
                        medicineThanksStarted = true;
                    }
                    while (dialogue != null && dialogue.IsShowing)
                        await Awaitable.NextFrameAsync(token);
                    if (!reviewStarted && dialogue != null)
                    {
                        reviewStarted = true;
                        var review = BuildReview(CurrentPatient);
                        if (review.line != null) dialogue.SpeakReview(review.line, review.stars, reviewHoldSeconds);
                        while (dialogue != null && dialogue.IsShowing)
                            await Awaitable.NextFrameAsync(token);
                    }
                }
                patient.GetComponent<NpcDialogue>()?.CloseBox();
                animator.ResetTrigger("Leave");
                animator.SetTrigger("Leave");
                departureStarted = true;
            }
            while (true)
            {
                token.ThrowIfCancellationRequested();
                if (animator == null || !animator.isActiveAndEnabled)
                    throw new InvalidOperationException("Patient animator was removed during departure.");
                var state = animator.GetCurrentAnimatorStateInfo(0);
                if (!animator.IsInTransition(0) && state.fullPathHash == DepartureState && state.normalizedTime >= 1) break;
                await Awaitable.NextFrameAsync(token);
            }
            var departed = patient;
            patient = null;
            currentPatient = null;
            departureStarted = false;
            Destroy(departed);
            // Destroy is deferred: allow it to complete before another NPC can be instantiated.
            await Awaitable.NextFrameAsync(token);
        }

        public void EnsurePatient(NpcCatalog catalog, DifficultyProfile settings, int progress)
        {
            if (patient != null) return;
            if (remainingPatients == null)
            {
                remainingPatients = settings.GroupPatients(BuildRoster(catalog), progress);
                difficultySettings = settings;
                difficultyProgress = progress;
            }
            if (!HasRemainingPatients)
                throw new InvalidOperationException($"No eligible patients remain for Diff Progress {difficultyProgress}.");
            int preferred = !hasSpawnedPatient
                ? FirstRunTutorial.Instance?.ChooseFirstPatient(remainingPatients[0], npcProfile.AllSickness) ?? -1
                : -1;
            int groupIndex = preferred >= 0 ? 0 :
                difficultySettings.ChooseGroup(remainingPatients, difficultyProgress, UnityEngine.Random.value);
            if (groupIndex < 0)
                throw new InvalidOperationException($"No configured patient groups remain for Diff Progress {difficultyProgress}.");
            var group = remainingPatients[groupIndex];
            int index = preferred >= 0 ? preferred : UnityEngine.Random.Range(0, group.Count);
            var definition = group[index];
            var prefab = definition.Prefab;
            var template = prefab.GetComponent<PatientExaminationProfile>();
            if (template == null || template.Heart == null)
                throw new InvalidOperationException("NPC prefab is missing its examination profile or Heart anchor: " + prefab.name);
            departureStarted = false;
            medicineThanksStarted = walkoutStarted = reviewStarted = false;
            var spawned = Instantiate(prefab, transform, false);
            try
            {
                var examination = spawned.GetComponent<PatientExaminationProfile>();
                examination.Initialize(npcProfile, definition,
                    difficultySettings.RollPatienceSeconds(definition.Difficulty, UnityEngine.Random.value));
                // Keep this consultation protected even after the tutorial completes or times out.
                examination.IgnoresPatienceTimeout = preferred >= 0;
                spawned.transform.localPosition = Vector3.zero;
                spawned.transform.localRotation = Quaternion.identity;
                spawned.name = prefab.name;
                patient = spawned;
                currentPatient = examination;
                group.RemoveAt(index);
                hasSpawnedPatient = true;
                ArrivedCount++;
            }
            catch
            {
                // A failed examination setup must not consume the slot on retry.
                Destroy(spawned);
                throw;
            }
        }

        // Out of patience: angry puff over the head, mad eyes, then the two complaint lines before walking out.
        private async Task PlayWalkoutAsync(CancellationToken token)
        {
            var dialogue = patient.GetComponent<NpcDialogue>();
            dialogue?.CloseBox();
            SetMadEyes(patient);
            PlayAngryEffect(patient);
            if (dialogue == null) return;
            foreach (var line in walkoutLines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                dialogue.SpeakFor(line, walkoutLineHoldSeconds);
                while (dialogue != null && dialogue.IsShowing)
                    await Awaitable.NextFrameAsync(token);
            }
        }

        private void SetMadEyes(GameObject npc)
        {
            if (madEyesPrefab == null) return;
            var appearance = npc.GetComponent<NpcAppearanceProfile>();
            if (appearance?.Slots == null) return;
            foreach (var slot in appearance.Slots)
            {
                if (slot?.attachPoint == null || !string.Equals(slot.id, "Eye", StringComparison.OrdinalIgnoreCase)) continue;
                for (int i = slot.attachPoint.childCount - 1; i >= 0; i--)
                    slot.attachPoint.GetChild(i).gameObject.SetActive(false);
                // The expression prefab keeps its own placement/size on the slot (special looks scale their own eyes).
                Instantiate(madEyesPrefab, slot.attachPoint, false).name = madEyesPrefab.name;
            }
        }

        private void PlayAngryEffect(GameObject npc)
        {
            if (angryEffect == null) return;
            // Above the head sprite; the chat bubble's own sprites are ignored.
            SpriteRenderer head = null;
            int topOrder = int.MinValue;
            int layer = 0;
            foreach (var sprite in npc.GetComponentsInChildren<SpriteRenderer>())
            {
                if (InChatBox(sprite.transform, npc.transform)) continue;
                if (sprite.name == "Head" && head == null) head = sprite;
                if (sprite.enabled && sprite.sortingOrder > topOrder) { topOrder = sprite.sortingOrder; layer = sprite.sortingLayerID; }
            }
            var examination = npc.GetComponent<PatientExaminationProfile>();
            Vector3 position = head != null ? head.bounds.center :
                examination != null && examination.Heart != null ? examination.Heart.position : npc.transform.position;
            var effect = Instantiate(angryEffect, position, angryEffect.transform.rotation, npc.transform);
            foreach (var system in effect.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = system.main;
                main.loop = false;
                main.ringBufferMode = ParticleSystemRingBufferMode.Disabled;
            }
            if (topOrder != int.MinValue)
                foreach (var renderer in effect.GetComponentsInChildren<ParticleSystemRenderer>(true))
                {
                    renderer.sortingLayerID = layer;
                    renderer.sortingOrder = Mathf.Max(renderer.sortingOrder, topOrder + 2);
                }
            effect.Play(true);
        }

        private static bool InChatBox(Transform node, Transform root)
        {
            for (; node != null && node != root; node = node.parent)
                if (node.name.StartsWith("ChatBox", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private List<NpcDefinition> BuildRoster(NpcCatalog catalog)
        {
            if (catalog == null || catalog.prefabs == null || catalog.prefabs.Length == 0 ||
                Array.Exists(catalog.prefabs, prefab => prefab == null))
                throw new InvalidOperationException("NPC catalog is missing or contains invalid prefab references.");
            var result = new List<NpcDefinition>(catalog.prefabs.Length);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var prefab in catalog.prefabs)
            {
                var definition = npcProfile != null ? npcProfile.FindByPrefab(prefab) : null;
                if (definition == null || string.IsNullOrWhiteSpace(definition.Id))
                    throw new InvalidOperationException("NPC catalog prefab has no stable NpcProfile identity: " + prefab.name);
                if (ids.Add(definition.Id)) result.Add(definition);
            }
            return result;
        }
    }
}




