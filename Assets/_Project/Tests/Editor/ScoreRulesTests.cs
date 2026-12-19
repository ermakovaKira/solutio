using NUnit.Framework;
using Solutio.Battle;
using Solutio.Settings;

namespace Solutio.Tests
{
    public sealed class ScoreRulesTests
    {
        [TestCase(AiDifficulty.Easy, 0.5f)]
        [TestCase(AiDifficulty.Normal, 1f)]
        [TestCase(AiDifficulty.Hard, 1.5f)]
        [TestCase(AiDifficulty.Nightmare, 2f)]
        public void GetDifficultyMultiplier_ReturnsDesignValue(AiDifficulty difficulty, float expected)
        {
            Assert.AreEqual(expected, ScoreRules.GetDifficultyMultiplier(difficulty), 0.0001f);
        }

        [Test]
        public void GetFinalPoints_Win_AddsWinBonusBeforeMultiplier()
        {
            // (100 + 10000) * 1.0
            Assert.AreEqual(10100, ScoreRules.GetFinalPoints(100, true, AiDifficulty.Normal));
        }

        [Test]
        public void GetFinalPoints_Win_WithoutKillsEqualsWinBonus()
        {
            Assert.AreEqual(ScoreRules.WinBonus, ScoreRules.GetFinalPoints(0, true, AiDifficulty.Normal));
        }

        [Test]
        public void GetFinalPoints_Loss_UsesLossFactor()
        {
            // 100 * 0.5 * 1.0
            Assert.AreEqual(50, ScoreRules.GetFinalPoints(100, false, AiDifficulty.Normal));
        }

        [Test]
        public void GetFinalPoints_Win_Easy_HalvesTotal()
        {
            // (0 + 10000) * 0.5
            Assert.AreEqual(5000, ScoreRules.GetFinalPoints(0, true, AiDifficulty.Easy));
        }

        [Test]
        public void GetFinalPoints_Loss_Hard_AppliesBothFactors()
        {
            // 100 * 0.5 * 1.5 = 75
            Assert.AreEqual(75, ScoreRules.GetFinalPoints(100, false, AiDifficulty.Hard));
        }

        [Test]
        public void GetFinalPoints_Loss_Nightmare_DoublesLossPoints()
        {
            // 100 * 0.5 * 2.0 = 100
            Assert.AreEqual(100, ScoreRules.GetFinalPoints(100, false, AiDifficulty.Nightmare));
        }

        [Test]
        public void GetFinalPoints_RoundsToNearestInteger()
        {
            // 3 * 0.5 * 0.5 = 0.75 -> 1
            Assert.AreEqual(1, ScoreRules.GetFinalPoints(3, false, AiDifficulty.Easy));
        }

        [Test]
        public void GetFinalPoints_MoreKills_NeverGivesFewerPoints()
        {
            int previous = -1;
            for (int kills = 0; kills <= 500; kills += 50)
            {
                int points = ScoreRules.GetFinalPoints(kills, true, AiDifficulty.Hard);
                Assert.GreaterOrEqual(points, previous);
                previous = points;
            }
        }
    }
}
