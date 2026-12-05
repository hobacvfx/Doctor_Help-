using System;
using UnityEngine;

namespace DoctorHelp
{
    public enum MiniGeneratorSide { Left, Right }
    public enum MiniGeneratorPhase { Idle, Running, Reward }
    public enum MiniGeneratorTapResult { Ignored, Started, Added, RoundEnded }

    // Tunable round rules. Defaults follow Design/Minigames/MiniGenerator/Production/GameplayDefaults.json.
    [Serializable]
    public sealed class MiniGeneratorRules
    {
        [Min(.1f)] public float roundSeconds = 5f;
        // 2026-12-02 balance: max 20, drain 3/s (0.5 every 1/6 s), alternate +1, same button +0.5.
        [Tooltip("Seconds between decay ticks, counted from the first tap of the round (1/6 s x 0.5 = 3 power per second).")]
        [Min(.01f)] public float decayIntervalSeconds = 1f / 6f;
        [Tooltip("Power lost per decay tick.")]
        [Min(0)] public float decayAmount = .5f;
        [Min(0)] public float firstTapGain = 1f;
        [Tooltip("Tap on the same button as the previous valid tap of this round.")]
        [Min(0)] public float repeatTapGain = .5f;
        [Tooltip("Tap on the other button than the previous valid tap of this round.")]
        [Min(0)] public float alternateTapGain = 1f;
        [Min(0)] public int minPower = 0;
        [Min(1)] public int maxPower = 20;

        internal void Validate()
        {
            if (!(roundSeconds > 0f)) throw new ArgumentException("roundSeconds must be positive.");
            if (!(decayIntervalSeconds > 0f)) throw new ArgumentException("decayIntervalSeconds must be positive.");
            if (maxPower <= minPower) throw new ArgumentException("maxPower must be above minPower.");
        }
    }

    // One timed round, pure logic with an explicit clock (seconds as double) so it is frame-rate independent
    // and testable. Ticks that fell due are always applied before a tap or the deadline is handled.
    public sealed class MiniGeneratorRound
    {
        private const double Epsilon = 1e-7;
        private readonly MiniGeneratorRules rules;
        private double start;
        private int ticksApplied;

        public MiniGeneratorRound(MiniGeneratorRules rules)
        {
            this.rules = rules ?? throw new ArgumentNullException(nameof(rules));
            rules.Validate();
            Reset();
        }

        public bool IsRunning { get; private set; }
        public bool IsFinished { get; private set; }
        // Can be fractional (half-point taps); the reward is the whole part of what remains.
        public float Power { get; private set; }
        public MiniGeneratorSide? LastSide { get; private set; }
        public int DecayTicksApplied => ticksApplied;
        public MiniGeneratorRules Rules => rules;
        // Inspector floats (0.4f) are rounded so tick times land exactly on their decimal values.
        private double RoundSeconds => Math.Round((double)rules.roundSeconds, 6);
        private double Interval => Math.Round((double)rules.decayIntervalSeconds, 6);
        private double Deadline => start + RoundSeconds;

        public void Reset()
        {
            IsRunning = IsFinished = false;
            Power = rules.minPower;
            LastSide = null;
            ticksApplied = 0;
            start = 0;
        }

        public double RemainingSeconds(double now)
        {
            if (IsFinished) return 0;
            if (!IsRunning) return RoundSeconds;
            return Math.Max(0, Deadline - now);
        }

        // Decay ticks fall at interval, 2*interval, ... strictly before the deadline (5 s / 0.4 s: 12 ticks).
        public int MaxDecayTicks => TicksDueAt(RoundSeconds);

        private int TicksDueAt(double elapsed)
        {
            double interval = Interval, length = RoundSeconds;
            elapsed = Math.Min(elapsed, length);
            int due = (int)Math.Floor(elapsed / interval + Epsilon);
            while (due > 0 && due * interval >= length - Epsilon) due--;
            return Math.Max(0, due);
        }

        // Applies every tick that fell due and finishes the round at its deadline.
        // Returns true only on the call that finished the round.
        public bool Advance(double now)
        {
            if (!IsRunning) return false;
            int due = TicksDueAt(now - start);
            for (; ticksApplied < due; ticksApplied++)
                Power = Math.Max(rules.minPower, Power - rules.decayAmount);
            if (now < Deadline - Epsilon) return false;
            IsRunning = false;
            IsFinished = true;
            return true;
        }

        // A tap at or after the deadline first closes the round and is then dropped.
        public MiniGeneratorTapResult Tap(MiniGeneratorSide side, double now)
        {
            if (IsFinished) return MiniGeneratorTapResult.Ignored;
            if (!IsRunning)
            {
                IsRunning = true;
                start = now;
                ticksApplied = 0;
                Gain(rules.firstTapGain, side);
                return MiniGeneratorTapResult.Started;
            }
            if (Advance(now)) return MiniGeneratorTapResult.RoundEnded;
            Gain(LastSide.HasValue && LastSide.Value != side ? rules.alternateTapGain : rules.repeatTapGain, side);
            return MiniGeneratorTapResult.Added;
        }

        private void Gain(float amount, MiniGeneratorSide side)
        {
            Power = Mathf.Clamp(Power + amount, rules.minPower, rules.maxPower);
            LastSide = side; // Recorded even when clamped at the maximum.
        }
    }

    // Idle -> Running -> Reward -> Idle, plus cancelling. The reward is committed exactly once when the
    // round ends; claiming only presents it. RoundId changes whenever a round is cancelled or reset so
    // stale callbacks from an earlier round can be recognised and dropped.
    public sealed class MiniGeneratorSession
    {
        private readonly MiniGeneratorRound round;
        private readonly Func<int, bool> commitReward;
        private bool claimed;

        // commitReward receives the whole remaining power (> 0 only) and returns whether it was credited.
        public MiniGeneratorSession(MiniGeneratorRules rules, Func<int, bool> commitReward)
        {
            round = new MiniGeneratorRound(rules);
            this.commitReward = commitReward ?? throw new ArgumentNullException(nameof(commitReward));
        }

        public MiniGeneratorPhase Phase { get; private set; } = MiniGeneratorPhase.Idle;
        public int RoundId { get; private set; } = 1;
        public float Power => round.Power;
        public int Reward { get; private set; }
        public bool RewardCredited { get; private set; }
        public bool RewardClaimed => claimed;
        public MiniGeneratorRules Rules => round.Rules;
        public double RemainingSeconds(double now) => Phase == MiniGeneratorPhase.Reward ? 0 : round.RemainingSeconds(now);

        public event Action RoundEnded;

        public MiniGeneratorTapResult Tap(MiniGeneratorSide side, double now)
        {
            if (Phase == MiniGeneratorPhase.Reward) return MiniGeneratorTapResult.Ignored;
            var result = round.Tap(side, now);
            if (result == MiniGeneratorTapResult.Started) Phase = MiniGeneratorPhase.Running;
            else if (result == MiniGeneratorTapResult.RoundEnded) Finish();
            return result;
        }

        // Returns true on the call that ended the round.
        public bool Advance(double now)
        {
            if (Phase != MiniGeneratorPhase.Running || !round.Advance(now)) return false;
            Finish();
            return true;
        }

        private void Finish()
        {
            Phase = MiniGeneratorPhase.Reward;
            Reward = (int)Math.Floor(round.Power + 1e-4f); // Electricity is whole: half points left over are dropped.
            claimed = false;
            RewardCredited = Reward > 0 && commitReward(Reward);
            RoundEnded?.Invoke();
        }

        // Presentation only: true once per finished round.
        public bool TryClaim(out int amount)
        {
            amount = 0;
            if (Phase != MiniGeneratorPhase.Reward || claimed) return false;
            claimed = true;
            amount = RewardCredited ? Reward : 0;
            return true;
        }

        // After the reward modal has really closed: back to Idle, waiting for a new press.
        public bool ReturnToIdle()
        {
            if (Phase != MiniGeneratorPhase.Reward || !claimed) return false;
            ResetToIdle();
            return true;
        }

        // Leaving the minigame: an unfinished round is discarded without reward. A committed reward stays.
        public void Cancel() => ResetToIdle();

        private void ResetToIdle()
        {
            round.Reset();
            Phase = MiniGeneratorPhase.Idle;
            Reward = 0;
            RewardCredited = claimed = false;
            RoundId++;
        }
    }
}
