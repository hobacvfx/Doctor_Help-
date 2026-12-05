using System.Collections.Generic;
using NUnit.Framework;

namespace DoctorHelp.Tests
{
    // Deterministic round/session rules of the basement Mini Generator. No profile or save is touched:
    // the reward sink is a fake that records what would be credited.
    public sealed class MiniGeneratorTests
    {
        private const MiniGeneratorSide L = MiniGeneratorSide.Left, R = MiniGeneratorSide.Right;
        private readonly List<int> credited = new List<int>();

        // The logic tests below were written for the first balance (max 100, -1 every 0.4 s, +1 / alternate +2);
        // they keep those numbers so they stay exact. The shipped defaults are checked in the "Default" tests.
        private static MiniGeneratorRules Legacy(System.Action<MiniGeneratorRules> edit = null)
        {
            var rules = new MiniGeneratorRules { decayIntervalSeconds = .4f, decayAmount = 1, firstTapGain = 1,
                repeatTapGain = 1, alternateTapGain = 2, maxPower = 100 };
            edit?.Invoke(rules);
            return rules;
        }
        private MiniGeneratorSession NewSession(MiniGeneratorRules rules = null)
        {
            credited.Clear();
            return new MiniGeneratorSession(rules ?? Legacy(), amount => { credited.Add(amount); return true; });
        }

        [Test]
        public void IdleDoesNotRunOrDecay()
        {
            var session = NewSession();
            Assert.IsFalse(session.Advance(100));
            Assert.AreEqual(MiniGeneratorPhase.Idle, session.Phase);
            Assert.AreEqual(0, session.Power);
            Assert.AreEqual(5d, session.RemainingSeconds(100), 1e-9);
            CollectionAssert.IsEmpty(credited);
        }

        [Test]
        public void FirstTapAddsOneAndStartsTheClockAtThatTap()
        {
            var session = NewSession();
            Assert.AreEqual(MiniGeneratorTapResult.Started, session.Tap(L, 10));
            Assert.AreEqual(MiniGeneratorPhase.Running, session.Phase);
            Assert.AreEqual(1, session.Power);
            Assert.AreEqual(5d, session.RemainingSeconds(10), 1e-9);
            Assert.AreEqual(2.5d, session.RemainingSeconds(12.5), 1e-9);
        }

        [Test]
        public void AlternateAddsTwoRepeatAddsOne()
        {
            var session = NewSession();
            session.Tap(L, 0); session.Tap(L, .01); session.Tap(R, .02); session.Tap(L, .03);
            Assert.AreEqual(1 + 1 + 2 + 2, session.Power); // L,L,R,L before any decay
        }

        [Test]
        public void DecayFollowsFirstTapAndIsNotResetByTaps()
        {
            var session = NewSession();
            session.Tap(L, 0);                              // 1
            for (int i = 0; i < 9; i++) session.Tap(i % 2 == 0 ? R : L, .05 + i * .01); // +18 -> 19
            Assert.AreEqual(19, session.Power);
            session.Advance(.399); Assert.AreEqual(19, session.Power);
            session.Tap(R, .399);                            // last valid tap was R (i = 8): repeat +1
            Assert.AreEqual(20, session.Power);
            session.Advance(.4); Assert.AreEqual(19, session.Power);   // tick 1 still at 0.4 s
            session.Advance(.81); Assert.AreEqual(18, session.Power);  // tick 2 at 0.8 s
        }

        [Test]
        public void TwelveDecayTicksInFiveSecondsAndRoundEndsOnceWithRemainingPower()
        {
            var session = NewSession();
            session.Tap(L, 0);
            for (int i = 1; i <= 30; i++) session.Tap(i % 2 == 0 ? L : R, i * .001); // 1 + 30*2 = 61
            Assert.AreEqual(61, session.Power);
            Assert.IsFalse(session.Advance(4.85));
            Assert.AreEqual(61 - 12, session.Power);
            Assert.IsTrue(session.Advance(5.0));
            Assert.AreEqual(MiniGeneratorPhase.Reward, session.Phase);
            Assert.AreEqual(49, session.Reward);
            CollectionAssert.AreEqual(new[] { 49 }, credited);
            Assert.IsFalse(session.Advance(9));
            CollectionAssert.AreEqual(new[] { 49 }, credited);
        }

        [Test]
        public void OneLateAdvanceAppliesEveryTickAndTheDeadline()
        {
            var session = NewSession();
            session.Tap(L, 0);
            for (int i = 1; i <= 20; i++) session.Tap(i % 2 == 0 ? L : R, i * .001); // 41
            Assert.IsTrue(session.Advance(30)); // a long hitch: same result as many frames
            Assert.AreEqual(41 - 12, session.Reward);
        }

        [Test]
        public void ManySmallFramesMatchOneBigFrame()
        {
            var a = NewSession(); var b = new MiniGeneratorSession(Legacy(), _ => true);
            foreach (var s in new[] { a, b })
            {
                s.Tap(L, 0);
                for (int i = 1; i <= 10; i++) s.Tap(i % 2 == 0 ? L : R, i * .001);
            }
            for (double t = 0; t < 5.2; t += 1d / 137) a.Advance(t);
            b.Advance(5.2);
            Assert.AreEqual(b.Reward, a.Reward);
        }

        [Test]
        public void PowerClampsAtZeroAndMax()
        {
            var session = NewSession();
            session.Tap(L, 0); // 1
            session.Advance(2);
            Assert.AreEqual(0, session.Power);
            Assert.IsTrue(session.Advance(5));
            Assert.AreEqual(0, session.Reward);
            CollectionAssert.IsEmpty(credited); // +0 is never sent to the profile

            var full = NewSession();
            full.Tap(L, 0);
            for (int i = 1; i <= 80; i++) full.Tap(i % 2 == 0 ? L : R, i * .0001);
            Assert.AreEqual(100, full.Power);
            full.Tap(L, .01); // clamped but still recorded as the last side
            Assert.AreEqual(100, full.Power);
            full.Tap(R, .011);
            Assert.AreEqual(100, full.Power);
        }

        [Test]
        public void LastSideIsRecordedAtMaxSoNextAlternateCountsFromIt()
        {
            var rules = Legacy(r => r.maxPower = 3);
            var session = NewSession(rules);
            session.Tap(L, 0);    // 1
            session.Tap(R, .01);  // 3
            session.Tap(R, .02);  // 3 (clamped), last = R
            session.Advance(.4);  // 2
            session.Tap(L, .41);  // alternate from R: +2 -> 3 (clamped)
            Assert.AreEqual(3, session.Power);
            session.Advance(.8);  // 2
            session.Tap(L, .81);  // repeat L: +1 -> 3
            Assert.AreEqual(3, session.Power);
        }

        [Test]
        public void TapAtOrAfterDeadlineEndsRoundAndIsDropped()
        {
            var session = NewSession();
            session.Tap(L, 0);
            session.Tap(R, .1); // 3
            Assert.AreEqual(MiniGeneratorTapResult.RoundEnded, session.Tap(L, 5.0));
            Assert.AreEqual(MiniGeneratorPhase.Reward, session.Phase);
            Assert.AreEqual(0, session.Reward); // 3 - 12 ticks, clamped; the late tap is not added
            Assert.AreEqual(MiniGeneratorTapResult.Ignored, session.Tap(L, 5.1)); // does not start a round
            Assert.AreEqual(MiniGeneratorPhase.Reward, session.Phase);
        }

        [Test]
        public void TapJustBeforeDeadlineStillCounts()
        {
            var rules = Legacy(r => r.decayAmount = 0);
            var session = NewSession(rules);
            session.Tap(L, 0);
            Assert.AreEqual(MiniGeneratorTapResult.Added, session.Tap(R, 4.999));
            Assert.IsTrue(session.Advance(5));
            Assert.AreEqual(3, session.Reward);
        }

        [Test]
        public void RewardBlocksTapsAndClaimIsOnceThenOnlyANewTapStarts()
        {
            var session = NewSession();
            session.Tap(L, 0);
            session.Tap(R, .01);
            session.Tap(L, .02);       // 5
            Assert.IsTrue(session.Advance(5));
            Assert.AreEqual(MiniGeneratorTapResult.Ignored, session.Tap(R, 5.01));
            Assert.IsFalse(session.ReturnToIdle()); // not before the claim
            Assert.IsTrue(session.TryClaim(out int amount));
            Assert.AreEqual(0, amount); // 5 - 12 -> 0
            Assert.IsFalse(session.TryClaim(out _));
            Assert.IsTrue(session.ReturnToIdle());
            Assert.IsFalse(session.ReturnToIdle());
            Assert.AreEqual(MiniGeneratorPhase.Idle, session.Phase);
            Assert.AreEqual(5d, session.RemainingSeconds(50), 1e-9);
            Assert.IsFalse(session.Advance(50)); // idle again: nothing runs until a new press
            Assert.AreEqual(MiniGeneratorTapResult.Started, session.Tap(R, 60));
            Assert.AreEqual(1, session.Power); // alternation history was reset
        }

        [Test]
        public void ClaimPresentsCreditedAmountWithoutCreditingAgain()
        {
            var session = NewSession(Legacy(r => r.decayAmount = 0));
            session.Tap(L, 0); session.Tap(R, .1); session.Tap(L, .2); // 5
            session.Advance(5);
            Assert.IsTrue(session.TryClaim(out int amount));
            Assert.AreEqual(5, amount);
            session.ReturnToIdle();
            CollectionAssert.AreEqual(new[] { 5 }, credited);
        }

        [Test]
        public void RepeatedRoundsCreditEachRoundOnce()
        {
            var session = NewSession(Legacy(r => r.decayAmount = 0));
            for (int r = 0; r < 3; r++)
            {
                double t = r * 100;
                session.Tap(L, t); session.Tap(R, t + .1);
                session.Advance(t + 5);
                session.Advance(t + 6);
                session.TryClaim(out _);
                session.TryClaim(out _);
                session.ReturnToIdle();
            }
            CollectionAssert.AreEqual(new[] { 3, 3, 3 }, credited);
        }

        [Test]
        public void CancelWhileRunningGivesNothingAndNextOpenStartsIdle()
        {
            var session = NewSession();
            session.Tap(L, 0); session.Tap(R, .1);
            int id = session.RoundId;
            session.Cancel();
            Assert.AreNotEqual(id, session.RoundId);
            Assert.AreEqual(MiniGeneratorPhase.Idle, session.Phase);
            Assert.AreEqual(0, session.Power);
            Assert.IsFalse(session.Advance(10));
            CollectionAssert.IsEmpty(credited);
        }

        [Test]
        public void CancelAfterCommittedRewardKeepsCredit()
        {
            var session = NewSession(Legacy(r => r.decayAmount = 0));
            session.Tap(L, 0);
            session.Advance(5);
            session.Cancel();
            CollectionAssert.AreEqual(new[] { 1 }, credited);
            Assert.IsFalse(session.TryClaim(out _));
        }

        [Test]
        public void RulesAreConfigurable()
        {
            var rules = new MiniGeneratorRules { roundSeconds = 3, decayIntervalSeconds = .5f, decayAmount = 2,
                firstTapGain = 3, repeatTapGain = 2, alternateTapGain = 5, maxPower = 50 };
            var round = new MiniGeneratorRound(rules);
            Assert.AreEqual(5, round.MaxDecayTicks); // 0.5 .. 2.5, the tick at the 3 s deadline is not applied
            round.Tap(L, 0); round.Tap(L, .1); round.Tap(R, .2); // 3 + 2 + 5
            Assert.AreEqual(10, round.Power);
            Assert.IsTrue(round.Advance(3));
            Assert.AreEqual(0, round.Power);
            Assert.AreEqual(12, new MiniGeneratorRound(Legacy()).MaxDecayTicks);
        }

        [Test]
        public void FailedCreditIsNotPresentedAsGain()
        {
            var session = new MiniGeneratorSession(Legacy(r => r.decayAmount = 0), _ => false);
            session.Tap(L, 0);
            session.Advance(5);
            Assert.IsFalse(session.RewardCredited);
            Assert.IsTrue(session.TryClaim(out int amount));
            Assert.AreEqual(0, amount);
        }
        [Test]
        public void DefaultBalanceHalfPointsCapAndThreePerSecondDrain()
        {
            var rules = new MiniGeneratorRules();
            Assert.AreEqual(20, rules.maxPower);
            var session = new MiniGeneratorSession(rules, amount => { credited.Add(amount); return true; });
            credited.Clear();
            session.Tap(L, 0); session.Tap(L, .01); session.Tap(R, .02); session.Tap(L, .03); // 1 + 0.5 + 1 + 1
            Assert.AreEqual(3.5f, session.Power, 1e-5f);
            session.Advance(1.001); // 6 ticks of 0.5 in the first second = 3
            Assert.AreEqual(.5f, session.Power, 1e-5f);
            Assert.AreEqual(29, new MiniGeneratorRound(rules).MaxDecayTicks); // 1/6 .. 29/6 s, the 5 s tick is not applied
        }

        [Test]
        public void DefaultPowerCapsAtTwentyAndRewardDropsTheHalfPoint()
        {
            var full = new MiniGeneratorSession(new MiniGeneratorRules(), amount => { credited.Add(amount); return true; });
            credited.Clear();
            full.Tap(L, 0);
            for (int i = 1; i <= 40; i++) full.Tap(i % 2 == 0 ? L : R, i * .0001);
            Assert.AreEqual(20f, full.Power, 1e-5f);

            var half = new MiniGeneratorSession(new MiniGeneratorRules { decayAmount = 0 }, amount => { credited.Add(amount); return true; });
            half.Tap(L, 0); half.Tap(L, .1); half.Tap(R, .2); half.Tap(R, .3); // 1 + 0.5 + 1 + 0.5 = 3
            half.Tap(R, .4);                                                     // 3.5
            Assert.IsTrue(half.Advance(5));
            Assert.AreEqual(3, half.Reward); // whole electricity only
            CollectionAssert.AreEqual(new[] { 3 }, credited);
        }
    }
}