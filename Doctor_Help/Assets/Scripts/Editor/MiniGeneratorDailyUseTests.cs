using NUnit.Framework;

namespace DoctorHelp.Tests
{
    // Mini Generator daily uses (2026-12-04): one round a day; a first round under 10 electricity earns one extra
    // round that day, never more. Old saves (fields missing = 0) start with the full count. No save is touched.
    public sealed class MiniGeneratorDailyUseTests
    {
        private static PlayerProfileData Profile(int day = 1) => new PlayerProfileData { currentDay = day };

        [Test]
        public void OneUsePerDayWhenFirstRoundIsGood()
        {
            var data = Profile();
            Assert.AreEqual(1, data.MiniGeneratorUsesLeft);
            data.UseMiniGenerator(10);
            Assert.AreEqual(0, data.MiniGeneratorUsesLeft);
        }

        [Test]
        public void WeakFirstRoundGivesExactlyOneExtraUse()
        {
            var data = Profile();
            data.UseMiniGenerator(9);
            Assert.AreEqual(1, data.MiniGeneratorUsesLeft);
            data.UseMiniGenerator(0); // The extra round is weak too: no further round.
            Assert.AreEqual(0, data.MiniGeneratorUsesLeft);
        }

        [Test]
        public void NewDayResetsUsesAndExtra()
        {
            var data = Profile(3);
            data.UseMiniGenerator(2);
            data.UseMiniGenerator(2);
            Assert.AreEqual(0, data.MiniGeneratorUsesLeft);
            data.currentDay = 4;
            Assert.AreEqual(1, data.MiniGeneratorUsesLeft);
            data.UseMiniGenerator(15);
            Assert.AreEqual(0, data.MiniGeneratorUsesLeft);
            Assert.IsFalse(data.miniGeneratorRetry);
        }

        [Test]
        public void OldSaveStartsWithFullCountAndCopyKeepsState()
        {
            var data = Profile(5); // miniGeneratorDay 0 = never played, as in saves made before this field.
            Assert.AreEqual(1, data.MiniGeneratorUsesLeft);
            data.UseMiniGenerator(3);
            var copy = data.Copy();
            Assert.AreEqual(data.miniGeneratorDay, copy.miniGeneratorDay);
            Assert.AreEqual(data.miniGeneratorUses, copy.miniGeneratorUses);
            Assert.AreEqual(data.miniGeneratorRetry, copy.miniGeneratorRetry);
            Assert.AreEqual(1, copy.MiniGeneratorUsesLeft);
        }
    }
}
