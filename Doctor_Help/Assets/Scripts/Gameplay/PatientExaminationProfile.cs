using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoctorHelp
{
    // The spawned patient's authored identity and examination anchors, separate from appearance.
    [DisallowMultipleComponent]
    public sealed class PatientExaminationProfile : MonoBehaviour
    {
        [SerializeField] private Transform heart;
        [SerializeField] private SpriteRenderer treasureBody;
        [SerializeField, HideInInspector] private NpcProfile profile;
        [SerializeField, HideInInspector] private string npcId;
        [SerializeField, HideInInspector] private bool hasConsultationTemperature;
        [SerializeField, HideInInspector] private float consultationTemperature;
        [SerializeField, HideInInspector] private bool hasConsultationHeartbeat;
        [SerializeField, HideInInspector] private float consultationHeartbeat;
        public Transform Heart => heart;
        internal SpriteRenderer TreasureBody => treasureBody;
        public NpcProfile Profile => profile;
        private NpcDefinition consultationDefinition;
        public NpcDefinition Definition => consultationDefinition ?? (profile != null ? profile.Find(npcId) : null);
        internal SicknessDefinition Haunting { get; private set; }
        internal bool HauntingCleared { get; set; }
        internal bool CanConfirmWithoutMedicine => HauntingCleared && Definition?.IsHauntedOnly == true;
        internal PatientRockReaction RockReaction { get; set; }
        [SerializeField, HideInInspector] private string consultationId;
        public string ConsultationId => consultationId;
        [SerializeField, HideInInspector] private List<string> stagedMedicineIds = new List<string>();
        internal IReadOnlyList<string> StagedMedicineIds => stagedMedicineIds.AsReadOnly();
        internal bool StageMedicine(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || stagedMedicineIds.Contains(id)) return false;
            stagedMedicineIds.Add(id);
            return true;
        }
        internal bool RemoveStagedMedicine(string id) => stagedMedicineIds.Remove(id);
        internal void ClearStagedMedicines() => stagedMedicineIds.Clear();

        private const double PatienceDuration = 45;
        private double maximumPatienceSeconds = PatienceDuration;
        private double patienceSeconds;
        private bool patienceRunning, rewardedPatienceClaimed;
        internal PatienceAdOffer PatienceOffer { get; private set; } = new PatienceAdOffer();
        public bool HasArrived { get; private set; }
        internal bool HasReceivedMedicine { get; set; }
        // Patience reached 0 after arrival: the patient will walk out angry unless a decision was already made.
        internal bool IgnoresPatienceTimeout { get; set; }
        internal bool OutOfPatience => !IgnoresPatienceTimeout && HasArrived && patienceSeconds <= 0;
        // Set once the walk-out was recorded; the departure then plays the angry exit instead of thanks.
        internal bool WalkedOut { get; set; }
        // The walk-out check ran for this consultation (recorded or refused because a decision already exists).
        internal bool PatienceOutHandled { get; set; }
        public float Patience => (float)(100 * patienceSeconds / maximumPatienceSeconds);
        // Real seconds left before the patient walks out (shown on the patience bar).
        public float PatienceSecondsLeft => (float)patienceSeconds;
        public int PatienceStars => Mathf.Min(5, 1 + Mathf.FloorToInt(Patience / 10f));

        internal void BeginPatience()
        {
            if (HasArrived) return;
            HasArrived = patienceRunning = true;
        }

        internal void StopPatience() => patienceRunning = false;
        internal bool CanReceivePatienceReward => patienceRunning && HasArrived && !rewardedPatienceClaimed &&
            !HasReceivedMedicine && !WalkedOut && !PatienceOutHandled && !OutOfPatience && !IgnoresPatienceTimeout;
        internal bool TryAddRewardedPatience()
        {
            if (!CanReceivePatienceReward) return false;
            rewardedPatienceClaimed = true;
            patienceSeconds += PatienceAdOffer.BonusSeconds;
            maximumPatienceSeconds = Math.Max(maximumPatienceSeconds, patienceSeconds);
            return true;
        }

        internal void AdvancePatience(float seconds)
        {
            if (!patienceRunning) return;
            patienceSeconds = Math.Max(0, patienceSeconds - seconds);
            if (patienceSeconds == 0) StopPatience();
        }

        public float GetConsultationTemperature(TemperatureRules rules)
        {
            if (rules == null || profile == null || Definition == null)
                throw new InvalidOperationException("Temperature requires an initialized patient consultation and rules.");
            if (!hasConsultationTemperature)
            {
                float sampled = rules.Sample(Definition, profile.AllSickness, UnityEngine.Random.value);
                consultationTemperature = sampled;
                hasConsultationTemperature = true;
            }
            return consultationTemperature;
        }

        // One BPM per consultation: listening again or switching tools never re-rolls it.
        public float GetConsultationHeartbeat(HeartbeatRhythm rules)
        {
            if (rules == null || profile == null || Definition == null)
                throw new InvalidOperationException("Heartbeat requires an initialized patient consultation and rules.");
            if (!hasConsultationHeartbeat)
            {
                consultationHeartbeat = rules.Sample(Definition, profile.AllSickness, UnityEngine.Random.value);
                hasConsultationHeartbeat = true;
            }
            return consultationHeartbeat;
        }

        public void Initialize(NpcProfile source, NpcDefinition definition, float basePatienceSeconds = (float)PatienceDuration)
        {
            if (source == null || definition == null || heart == null)
                throw new InvalidOperationException("Patient requires an NPC profile record and an assigned Heart anchor.");
            profile = source;
            npcId = definition.Id;
            bool forceHaunted = PlayerProfileService.Instance?.HauntedTest == true;
            definition = definition.ForConsultation(forceHaunted);
            consultationDefinition = ReferenceEquals(definition, source.Find(npcId)) ? null : definition;
            Haunting = NpcMedicalConditions.Resolve(definition.SicknessIds, source.AllSickness)
                .Contains(NpcMedicalConditions.HauntedSymptom) ? source.AllSickness.Find(NpcMedicalConditions.Haunted) : null;
            HauntingCleared = false;
            RockReaction = null;
            consultationId = Guid.NewGuid().ToString("N");
            // Initialize marks a new consultation, including reuse of a pooled patient.
            HasArrived = patienceRunning = false;
            HasReceivedMedicine = false;
            rewardedPatienceClaimed = false;
            PatienceOffer = new PatienceAdOffer();
            WalkedOut = PatienceOutHandled = false;
            IgnoresPatienceTimeout = false;
            stagedMedicineIds.Clear();
            var playerProfile = PlayerProfileService.Instance;
            float patienceMultiplier = playerProfile != null && playerProfile.IsLoaded ? playerProfile.PatienceMultiplier : 1f;
            // Base seconds come from the NPC's Office Diff range (Diff_System); furniture bonuses multiply on top.
            maximumPatienceSeconds = Math.Max(1d, basePatienceSeconds) * patienceMultiplier;
            patienceSeconds = maximumPatienceSeconds;
            hasConsultationTemperature = false;
            consultationTemperature = 0;
            hasConsultationHeartbeat = false;
            consultationHeartbeat = 0;
            if (TryGetComponent<BoneFractureAppearance>(out var boneAppearance))
                boneAppearance.Initialize(definition, source.AllSickness);
            if (TryGetComponent<WormInfestationAppearance>(out var wormAppearance))
                wormAppearance.Initialize(definition, source.AllSickness);
            if (TryGetComponent<OrganAbnormalityAppearance>(out var organAppearance))
                organAppearance.Initialize(definition, source.AllSickness);
            if (TryGetComponent<SymptomPrefabAppearance>(out var symptomAppearance))
                symptomAppearance.Initialize(definition, source.AllSickness);
            if (TryGetComponent<DirtyPatientAppearance>(out var dirtyAppearance))
                dirtyAppearance.Initialize(Haunting != null);
            if (TryGetComponent<NpcDialogue>(out var dialogue))
                dialogue.Initialize(definition.Dialogue, definition.HasBrainRot);
        }
    }
}






