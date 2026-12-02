using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoctorHelp
{
    [CreateAssetMenu(fileName = "Diff_System", menuName = "Doctor Help/Data/Difficulty Profile")]
    public sealed class DifficultyProfile : ScriptableObject
    {
        // The most diseases one NPC can carry (also the BPM range count).
        public const int MaxDifficulty = 4;
        // Player Diff (Diff Progress) 1–8; it never rises past 8.
        public const int MaxPlayerDifficulty = 8;
        // Office NPC Diff 1–8: two groups per disease count that differ only in patience.
        public const int MaxNpcDifficulty = 8;
        public const float DefaultSuccessStreak = 2f;
        public static int DiseasesFor(int npcDifficulty) => (Mathf.Clamp(npcDifficulty, 1, MaxNpcDifficulty) + 1) / 2;

        [SerializeField, Min(1), Tooltip("Consecutive clinic days with at most one incorrect consultation in total. Rounded up to whole days.")]
        private float successStreak = DefaultSuccessStreak;

        [Header("Spawn % of NPC Diff per player Diff (NPC Diff 1 = remainder of 100%)")]
        [SerializeField] private SpawnWeights progress1 = new(30, 0, 0, 0, 0, 0, 0);
        [SerializeField] private SpawnWeights progress2 = new(50, 30, 0, 0, 0, 0, 0);
        [SerializeField] private SpawnWeights progress3 = new(30, 40, 30, 0, 0, 0, 0);
        [SerializeField] private SpawnWeights progress4 = new(10, 25, 35, 30, 0, 0, 0);
        [SerializeField] private SpawnWeights progress5 = new(0, 15, 35, 30, 20, 0, 0);
        [SerializeField] private SpawnWeights progress6 = new(0, 0, 15, 35, 30, 20, 0);
        [SerializeField] private SpawnWeights progress7 = new(0, 0, 0, 15, 35, 30, 20);
        [SerializeField] private SpawnWeights progress8 = new(0, 0, 0, 0, 22.22f, 38.89f, 38.89f);

        [Header("Patience (real seconds) per NPC Diff 1–8, before furniture bonuses")]
        [SerializeField] private PatienceRange[] npcPatience =
        {
            new(140, 180), new(30, 55), new(70, 90), new(45, 70),
            new(60, 80), new(45, 70), new(60, 80), new(30, 55)
        };

        public float SuccessStreak => successStreak;

        [Serializable]
        private struct PatienceRange
        {
            [Min(1)] public float minSeconds;
            [Min(1)] public float maxSeconds;
            public PatienceRange(float min, float max) { minSeconds = min; maxSeconds = max; }
        }

        // Rolled once per consultation (roll = Random.value). Falls back to 45 s for a missing/invalid entry.
        internal float RollPatienceSeconds(int npcDifficulty, float roll)
        {
            int index = Mathf.Clamp(npcDifficulty, 1, MaxNpcDifficulty) - 1;
            if (npcPatience == null || index >= npcPatience.Length) return 45f;
            var range = npcPatience[index];
            float min = Mathf.Max(1f, Mathf.Min(range.minSeconds, range.maxSeconds));
            float max = Mathf.Max(min, Mathf.Max(range.minSeconds, range.maxSeconds));
            return Mathf.Lerp(min, max, Mathf.Clamp01(roll));
        }

        [Serializable]
        private struct SpawnWeights
        {
            [Range(0, 100), InspectorName("NPC Diff 2 (%)")] public float diff2;
            [Range(0, 100), InspectorName("NPC Diff 3 (%)")] public float diff3;
            [Range(0, 100), InspectorName("NPC Diff 4 (%)")] public float diff4;
            [Range(0, 100), InspectorName("NPC Diff 5 (%)")] public float diff5;
            [Range(0, 100), InspectorName("NPC Diff 6 (%)")] public float diff6;
            [Range(0, 100), InspectorName("NPC Diff 7 (%)")] public float diff7;
            [Range(0, 100), InspectorName("NPC Diff 8 (%)")] public float diff8;

            public SpawnWeights(float diff2, float diff3, float diff4, float diff5, float diff6, float diff7, float diff8)
            {
                this.diff2 = diff2; this.diff3 = diff3; this.diff4 = diff4; this.diff5 = diff5;
                this.diff6 = diff6; this.diff7 = diff7; this.diff8 = diff8;
            }

            private float Others => diff2 + diff3 + diff4 + diff5 + diff6 + diff7 + diff8;

            public float For(int difficulty) => difficulty switch
            {
                1 => 100f - Others < 0.01f ? 0f : 100f - Others, // rounding (e.g. 22.22 + 38.89 + 38.89) is not a Diff 1 share
                2 => diff2,
                3 => diff3,
                4 => diff4,
                5 => diff5,
                6 => diff6,
                7 => diff7,
                8 => diff8,
                _ => 0f
            };

            public bool IsValid => diff2 >= 0 && diff3 >= 0 && diff4 >= 0 && diff5 >= 0 && diff6 >= 0 &&
                diff7 >= 0 && diff8 >= 0 && Others <= 100.01f;
        }

        private SpawnWeights WeightsFor(int progress)
        {
            var weights = progress switch
            {
                1 => progress1,
                2 => progress2,
                3 => progress3,
                4 => progress4,
                5 => progress5,
                6 => progress6,
                7 => progress7,
                8 => progress8,
                _ => throw new ArgumentOutOfRangeException(nameof(progress))
            };
            if (!weights.IsValid)
                throw new InvalidOperationException($"Diff_System Progress {progress} percentages must add up to at most 100%.");
            return weights;
        }

        internal static DifficultyProfile Load()
        {
            var profile = Resources.Load<DifficultyProfile>("Diff_System");
            return profile != null ? profile : throw new InvalidOperationException("Missing Resources/Diff_System difficulty profile.");
        }

        internal List<NpcDefinition>[] GroupPatients(IReadOnlyList<NpcDefinition> roster, int progress)
        {
            var weights = WeightsFor(progress);
            var groups = new List<NpcDefinition>[MaxNpcDifficulty];
            for (int i = 0; i < groups.Length; i++) groups[i] = new List<NpcDefinition>();
            foreach (var npc in roster)
                if (npc.Difficulty >= 1 && weights.For(npc.Difficulty) > 0) groups[npc.Difficulty - 1].Add(npc);
            return groups;
        }

        internal int ChooseGroup(IReadOnlyList<List<NpcDefinition>> groups, int progress, float roll)
        {
            var weights = WeightsFor(progress);
            float total = 0;
            for (int i = 0; i < groups.Count; i++)
                if (groups[i].Count > 0) total += weights.For(i + 1);

            float remaining = roll * total;
            int lastAvailable = -1;
            for (int i = 0; i < groups.Count; i++)
            {
                if (groups[i].Count == 0 || weights.For(i + 1) <= 0) continue;
                lastAvailable = i;
                remaining -= weights.For(i + 1);
                if (remaining < 0) return i;
            }
            return lastAvailable; // Random.value can be exactly 1.
        }

        internal static void Advance(PlayerProfileData nextDay, int incorrectPatients,
            bool hadConsultations, float requiredDays)
        {
            if (!(requiredDays >= 1f && float.IsFinite(requiredDays)))
                throw new InvalidOperationException("Diff_System Success Streak must be at least one day.");
            if (!hadConsultations || incorrectPatients > 1 || nextDay.diffProgress >= MaxPlayerDifficulty)
            {
                ClearStreak(nextDay);
                return;
            }

            int completedDay = nextDay.currentDay - 1;
            nextDay.diffStreakDays++;
            if (incorrectPatients == 1)
            {
                // Drop the oldest mistake and keep the consecutive days after it.
                if (nextDay.diffStreakMistakeDay != 0)
                    nextDay.diffStreakDays = completedDay - nextDay.diffStreakMistakeDay;
                nextDay.diffStreakMistakeDay = completedDay;
            }
            if (nextDay.diffStreakDays < (double)requiredDays) return;
            nextDay.diffProgress++;
            ClearStreak(nextDay);
        }

        private static void ClearStreak(PlayerProfileData profile)
        {
            profile.diffStreakDays = 0;
            profile.diffStreakMistakeDay = 0;
        }
    }
}
