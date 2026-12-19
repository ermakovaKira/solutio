using System.Linq;
using NUnit.Framework;
using Solutio.Settings;

namespace Solutio.Tests
{
    public sealed class MatchCatalogTests
    {
        [Test]
        public void FpsOptions_AreDesignValuesInOrder()
        {
            CollectionAssert.AreEqual(new[] { 60, 144, 240, 360, 0 }, MatchCatalog.FpsOptions.ToArray());
        }

        [Test]
        public void Difficulties_ListAllFourInOrder()
        {
            CollectionAssert.AreEqual(
                new[] { AiDifficulty.Easy, AiDifficulty.Normal, AiDifficulty.Hard, AiDifficulty.Nightmare },
                MatchCatalog.Difficulties.ToArray());
        }

        [Test]
        public void Maps_ContainFiveUniqueKeys()
        {
            Assert.AreEqual(5, MatchCatalog.Maps.Count);
            Assert.AreEqual(5, MatchCatalog.Maps.Select(m => m.Key).Distinct().Count());
        }

        [Test]
        public void Defaults_AreAmongValidOptions()
        {
            Assert.Contains(MatchCatalog.DefaultFpsLimit, MatchCatalog.FpsOptions.ToArray());
            Assert.Contains(MatchCatalog.DefaultDifficulty, MatchCatalog.Difficulties.ToArray());
            Assert.IsTrue(MatchCatalog.IsValidMapKey(MatchCatalog.DefaultMapKey));
            Assert.AreEqual(AiDifficulty.Normal, MatchCatalog.DefaultDifficulty);
            Assert.AreEqual(MatchCatalog.RandomMapKey, MatchCatalog.DefaultMapKey);
        }

        [TestCase(0, true)]
        [TestCase(60, true)]
        [TestCase(144, true)]
        [TestCase(240, true)]
        [TestCase(360, true)]
        [TestCase(30, false)]
        [TestCase(-1, false)]
        public void IsValidFps_AcceptsOnlyCatalogValues(int fps, bool expected)
        {
            Assert.AreEqual(expected, MatchCatalog.IsValidFps(fps));
        }

        [Test]
        public void IndexOfFps_ReturnsPositionOrMinusOne()
        {
            Assert.AreEqual(2, MatchCatalog.IndexOfFps(240));
            Assert.AreEqual(-1, MatchCatalog.IndexOfFps(999));
        }

        [Test]
        public void IsValidMapKey_AcceptsRandomAndCatalogMaps()
        {
            Assert.IsTrue(MatchCatalog.IsValidMapKey(MatchCatalog.RandomMapKey));
            foreach (MapDefinition map in MatchCatalog.Maps)
            {
                Assert.IsTrue(MatchCatalog.IsValidMapKey(map.Key), map.Key);
            }

            Assert.IsFalse(MatchCatalog.IsValidMapKey("NoSuchMap"));
        }

        [TestCase("hard", AiDifficulty.Hard)]
        [TestCase(" Nightmare ", AiDifficulty.Nightmare)]
        [TestCase("Easy", AiDifficulty.Easy)]
        public void TryParseDifficulty_ParsesKnownValues(string raw, AiDifficulty expected)
        {
            Assert.IsTrue(MatchCatalog.TryParseDifficulty(raw, out AiDifficulty difficulty));
            Assert.AreEqual(expected, difficulty);
        }

        [TestCase("")]
        [TestCase("Godlike")]
        [TestCase(null)]
        public void TryParseDifficulty_RejectsUnknownValues(string raw)
        {
            Assert.IsFalse(MatchCatalog.TryParseDifficulty(raw, out _));
        }

        [TestCase(AiDifficulty.Easy, "Послушник")]
        [TestCase(AiDifficulty.Normal, "Страж")]
        [TestCase(AiDifficulty.Hard, "Инквизитор")]
        [TestCase(AiDifficulty.Nightmare, "Кошмар")]
        public void GetDifficultyDisplayName_ReturnsTitle(AiDifficulty difficulty, string expected)
        {
            Assert.AreEqual(expected, MatchCatalog.GetDifficultyDisplayName(difficulty));
        }
    }
}
