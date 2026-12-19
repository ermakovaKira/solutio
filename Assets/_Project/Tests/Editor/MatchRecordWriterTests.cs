using System.Collections.Generic;
using NUnit.Framework;
using Solutio.Items;
using UnityEngine.TestTools;

namespace Solutio.Tests
{
    /// <summary>Интеграционные тесты MatchRecordWriter.TryWrite на временной копии базы.</summary>
    public sealed class MatchRecordWriterTests
    {
        private TestDatabase _env;

        [SetUp]
        public void SetUp()
        {
            _env = new TestDatabase();
        }

        [TearDown]
        public void TearDown()
        {
            _env.Dispose();
        }

        private static MatchRecord Match(int userId, int points = 500)
        {
            return new MatchRecord(userId, "CathedralRuins", "Normal", "Win", points, 2, 1, 3);
        }

        [Test]
        public void TryWrite_ValidMatch_PersistsMatchAndPurchases()
        {
            int userId = _env.SeedUser("writer_a");
            int itemId = _env.FirstItemId();
            List<ItemTransaction> log = new List<ItemTransaction>
            {
                new ItemTransaction(ItemAction.Buy, 1, "Тест", itemId, -100, 10f),
                new ItemTransaction(ItemAction.Sell, 1, "Тест", itemId, 50, 20f)
            };

            bool ok = MatchRecordWriter.TryWrite(_env.Db, Match(userId), log, out int matchId);

            Assert.IsTrue(ok);
            Assert.Greater(matchId, 0);
            Assert.AreEqual(1, _env.CountMatch(matchId));
            Assert.AreEqual(log.Count, _env.CountPurchases(matchId));
        }

        [Test]
        public void TryWrite_EmptyLog_WritesOnlyMatch()
        {
            int userId = _env.SeedUser("writer_a");

            bool ok = MatchRecordWriter.TryWrite(_env.Db, Match(userId), new List<ItemTransaction>(), out int matchId);

            Assert.IsTrue(ok);
            Assert.AreEqual(1, _env.CountMatch(matchId));
            Assert.AreEqual(0, _env.CountPurchases(matchId));
        }

        [Test]
        public void TryWrite_NullDatabase_ReturnsFalse()
        {
            bool ok = MatchRecordWriter.TryWrite(null, Match(1), new List<ItemTransaction>(), out int matchId);

            Assert.IsFalse(ok);
            Assert.AreEqual(-1, matchId);
        }

        [Test]
        public void TryWrite_InvalidItem_RollsBackMatchToo()
        {
            int userId = _env.SeedUser("writer_a");
            List<ItemTransaction> log = new List<ItemTransaction>
            {
                new ItemTransaction(ItemAction.Buy, 1, "Тест", 999999, -100, 10f)
            };

            // Нарушение внешнего ключа id_item: ошибка записи ожидаема, лог Unity не должен валить тест.
            LogAssert.ignoreFailingMessages = true;
            try
            {
                bool ok = MatchRecordWriter.TryWrite(_env.Db, Match(userId), log, out _);

                Assert.IsFalse(ok);
                Assert.AreEqual(0, _env.CountRows("match_history", userId));
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
