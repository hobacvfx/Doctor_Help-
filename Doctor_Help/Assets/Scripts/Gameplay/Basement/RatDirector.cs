using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoctorHelp
{
    // Saved in BasementRatState.kind / BasementPendingRat.kind.
    public enum BasementRatKind { Normal = 0, Fast = 1, Tanker = 2 }

    // Rat_Director (Assets/Resources/Rat_Director.asset): which rats leave the pipe, how often and how strong they
    // are, by the generator level. A generator upgrade only changes the waves after UpgradeDelayDays clinic days,
    // so a fresh upgrade is not immediately bitten by the stronger rats it unlocks.
    [CreateAssetMenu(menuName = "Doctor Help/Rat Director", fileName = "Rat_Director")]
    public sealed class RatDirector : ScriptableObject
    {
        internal const string ResourcePath = "Rat_Director";

        [Serializable]
        public sealed class RatKindStats
        {
            public string name = "Normal";
            [Tooltip("Speed compared with the normal rat (1 = runs the pipe in Travel Seconds of BasementDefenseSettings).")]
            [Min(.05f)] public float speed = 1f;
            [Min(.1f)] public float health = 20f;
            [Tooltip("Run/walk flipbook, art facing up like the normal rat. Empty = the rat prefab's own Animator.")]
            public Sprite[] frames = Array.Empty<Sprite>();
            [Min(1f)] public float framesPerSecond = 16f;
        }

        [Serializable]
        public struct Wave
        {
            [Min(0)] public int normal;
            [Min(0)] public int fast;
            [Min(0)] public int tanker;
            public Wave(int normal, int fast, int tanker) { this.normal = normal; this.fast = fast; this.tanker = tanker; }
        }

        [Header("Waves")]
        [Tooltip("A wave leaves the pipe every this many seconds (the first one this long after the basement starts).")]
        [SerializeField, Min(1f)] private float waveIntervalSeconds = 20f;
        [Tooltip("Within a wave each next rat follows the previous one after a random delay in this range (seconds).")]
        [SerializeField] private Vector2 staggerSeconds = new Vector2(.3f, 1f);
        [Tooltip("Clinic days a generator upgrade waits before the waves follow the new level. Downgrades apply at once.")]
        [SerializeField, Min(0)] private int upgradeDelayDays = 1;
        [Tooltip("Rats in one wave for generator Lv1, Lv2, … Lv5 (index 0 = Lv1).")]
        [SerializeField] private Wave[] wavesByGeneratorLevel =
        {
            new Wave(1, 0, 0), new Wave(3, 2, 0), new Wave(5, 2, 1), new Wave(7, 2, 2), new Wave(10, 4, 3)
        };

        [Header("Rat kinds")]
        [SerializeField] private RatKindStats normal = new RatKindStats { name = "Normal", speed = 1f, health = 20f };
        [SerializeField] private RatKindStats fast = new RatKindStats
            { name = "Fast White", speed = 2f, health = 10f, framesPerSecond = 24f };
        [SerializeField] private RatKindStats tanker = new RatKindStats
            { name = "Tanker Black", speed = .5f, health = 70f, framesPerSecond = 10f };

        public float WaveIntervalSeconds => waveIntervalSeconds;
        public int UpgradeDelayDays => upgradeDelayDays;

        public RatKindStats Stats(int kind) => kind switch
        {
            (int)BasementRatKind.Fast => fast ?? normal,
            (int)BasementRatKind.Tanker => tanker ?? normal,
            _ => normal
        };

        public Wave WaveFor(int generatorLevel)
        {
            if (wavesByGeneratorLevel == null || wavesByGeneratorLevel.Length == 0) return new Wave(1, 0, 0);
            return wavesByGeneratorLevel[Mathf.Clamp(generatorLevel, 1, wavesByGeneratorLevel.Length) - 1];
        }

        // One wave in random order: the first rat at 0 s, each next one stagger seconds after the previous.
        public void BuildWave(int generatorLevel, System.Random random, List<BasementPendingRat> into)
        {
            var wave = WaveFor(generatorLevel);
            var kinds = new List<int>();
            for (int i = 0; i < wave.normal; i++) kinds.Add((int)BasementRatKind.Normal);
            for (int i = 0; i < wave.fast; i++) kinds.Add((int)BasementRatKind.Fast);
            for (int i = 0; i < wave.tanker; i++) kinds.Add((int)BasementRatKind.Tanker);
            for (int i = kinds.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (kinds[i], kinds[j]) = (kinds[j], kinds[i]);
            }
            float min = Mathf.Max(0f, Mathf.Min(staggerSeconds.x, staggerSeconds.y));
            float max = Mathf.Max(min, Mathf.Max(staggerSeconds.x, staggerSeconds.y));
            float offset = 0f;
            for (int i = 0; i < kinds.Count; i++)
            {
                if (i > 0) offset += Mathf.Lerp(min, max, (float)random.NextDouble());
                into.Add(new BasementPendingRat { kind = kinds[i], delay = offset });
            }
        }

        internal static RatDirector Load()
        {
            var director = Resources.Load<RatDirector>(ResourcePath);
            if (director != null) return director;
            Debug.LogWarning("Resources/Rat_Director is missing; using the default rat waves (normal rats look only).");
            return CreateInstance<RatDirector>();
        }
    }
}
