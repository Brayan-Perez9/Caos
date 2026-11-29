using NUnit.Framework;
using Caos.UI;

namespace Caos.Tests
{
    public class CaosResultTests
    {
        [Test]
        public void Score_RewardsProgressAndVictory()
        {
            var result = new CaosMatchResult
            {
                Kills = 6,
                BossesDefeated = 1,
                DamageDealt = 100f,
                DamageTaken = 50f,
                Elapsed = 100f,
                Victory = true
            };

            Assert.AreEqual(4045, CaosMatchResult.ComputeScore(result));
        }

        [Test]
        public void Score_NeverGoesBelowZero()
        {
            var result = new CaosMatchResult
            {
                Deaths = 3,
                DamageTaken = 99999f
            };

            Assert.AreEqual(0, CaosMatchResult.ComputeScore(result));
        }

        [Test]
        public void Grade_UsesStableThresholds()
        {
            Assert.AreEqual("S", CaosMatchResult.GradeFor(9000));
            Assert.AreEqual("A", CaosMatchResult.GradeFor(6000));
            Assert.AreEqual("B", CaosMatchResult.GradeFor(3500));
            Assert.AreEqual("C", CaosMatchResult.GradeFor(1800));
            Assert.AreEqual("D", CaosMatchResult.GradeFor(1799));
        }

        [Test]
        public void FormatTime_ShowsMinutesAndSeconds()
        {
            Assert.AreEqual("00:00", CaosMatchResult.FormatTime(-4f));
            Assert.AreEqual("01:05", CaosMatchResult.FormatTime(65f));
        }
    }
}
