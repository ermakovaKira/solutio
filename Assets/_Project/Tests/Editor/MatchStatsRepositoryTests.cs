using System.Collections.Generic;
using NUnit.Framework;
using Solutio.Settings;

namespace Solutio.Tests
{
    /// <summary>Интеграционные тесты MatchStatsRepository (только SELECT) на временной копии базы.</summary>
    public sealed class MatchStatsRepositoryTests
    {
        private TestDatabase _env;
        private int _userA;
        private int _userB;

        [SetUp]
        public void SetUp()
        {
            _env = new TestDatabase();
            _userA = _env.SeedUser("stats_a");
            _userB = _env.SeedUser("stats_b");

            _env.SeedMatch(_userA, "Win", 100);
            _env.SeedMatch(_userA, "Loss", 300);
            _env.SeedMatch(_userA, "Win", 200);
            _env.SeedMatch(_userB, "Win", 500);
        }

        [TearDown]
        public void TearDown()
        {
            _env.Dispose();
        }

        [Test]
        public void LoadUserMatches_ReturnsOnlyOwnMatches()
        {
            List<MatchRow> buffer = new List<MatchRow>();

            bool ok = MatchStatsRepository.LoadUserMatches(_env.Db, _userA, buffer);

            Assert.IsTrue(ok);
            Assert.AreEqual(3, buffer.Count);
            foreach (MatchRow row in buffer)
            {
                Assert.AreEqual(MatchCatalog.GetMapDisplayName("CathedralRuins"), row.Map);
            }
        }

        [Test]
        public void LoadUserMatches_InvalidUserId_ReturnsFalseAndEmptyBuffer()
        {
            List<MatchRow> buffer = new List<MatchRow>();

            Assert.IsFalse(MatchStatsRepository.LoadUserMatches(_env.Db, 0, buffer));
            Assert.IsEmpty(buffer);
        }

        [Test]
        public void LoadUserMatches_NullDatabase_ReturnsFalse()
        {
            Assert.IsFalse(MatchStatsRepository.LoadUserMatches(null, _userA, new List<MatchRow>()));
        }

        [Test]
        public void LoadLeaderboard_IsSortedByAveragePointsDescending()
        {
            List<PlayerRow> buffer = new List<PlayerRow>();

            bool ok = MatchStatsRepository.LoadLeaderboard(_env.Db, buffer);

            Assert.IsTrue(ok);
            for (int i = 1; i < buffer.Count; i++)
            {
                Assert.GreaterOrEqual(buffer[i - 1].AveragePoints, buffer[i].AveragePoints);
            }
        }

        [Test]
        public void LoadLeaderboard_AggregatesOwnMatches()
        {
            List<PlayerRow> buffer = new List<PlayerRow>();
            MatchStatsRepository.LoadLeaderboard(_env.Db, buffer);

            PlayerRow playerA = buffer.Find(row => row.UserId == _userA);

            Assert.AreEqual("stats_a", playerA.Login);
            Assert.AreEqual(3, playerA.Matches);
            Assert.AreEqual(2, playerA.Wins);
            Assert.AreEqual(200, playerA.AveragePoints);
        }

        [Test]
        public void LoadRecords_ContainsEveryMatchSortedByPointsDescending()
        {
            List<RecordRow> buffer = new List<RecordRow>();

            bool ok = MatchStatsRepository.LoadRecords(_env.Db, buffer);

            Assert.IsTrue(ok);
            Assert.IsTrue(buffer.Exists(row => row.UserId == _userB && row.Points == 500));
            for (int i = 1; i < buffer.Count; i++)
            {
                Assert.GreaterOrEqual(buffer[i - 1].Points, buffer[i].Points);
            }
        }

        [Test]
        public void LoadLeaderboard_LoginWithApostrophe_IsSafelyParameterized()
        {
            int userId = _env.SeedUser("o'neil");
            _env.SeedMatch(userId, "Win", 50);
            List<PlayerRow> buffer = new List<PlayerRow>();

            bool ok = MatchStatsRepository.LoadLeaderboard(_env.Db, buffer);

            Assert.IsTrue(ok);
            Assert.IsTrue(buffer.Exists(row => row.Login == "o'neil"));
        }

        [Test]
        public void LoadRecords_NullDatabase_ReturnsFalse()
        {
            Assert.IsFalse(MatchStatsRepository.LoadRecords(null, new List<RecordRow>()));
        }
    }
}
