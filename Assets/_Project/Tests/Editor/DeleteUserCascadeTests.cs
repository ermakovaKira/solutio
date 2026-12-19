using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Solutio.Tests
{
    /// <summary>Интеграционные тесты DatabaseManager.DeleteUserCascade на временной копии базы.</summary>
    public sealed class DeleteUserCascadeTests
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

        private void SeedFullUser(int userId, string login)
        {
            int firstMatch = _env.SeedMatch(userId, "Win", 500);
            int secondMatch = _env.SeedMatch(userId, "Loss", 120);
            int itemId = _env.FirstItemId();
            _env.SeedPurchase(firstMatch, userId, itemId);
            _env.SeedPurchase(secondMatch, userId, itemId);
            _env.SeedSettings(userId);
        }

        [Test]
        public void DeleteUserCascade_RemovesUserMatchesPurchasesAndSettings()
        {
            int userId = _env.SeedUser("cascade_a");
            SeedFullUser(userId, "cascade_a");

            bool deleted = _env.Db.DeleteUserCascade(userId);

            Assert.IsTrue(deleted);
            Assert.AreEqual(0, _env.CountUser(userId));
            Assert.AreEqual(0, _env.CountRows("match_history", userId));
            Assert.AreEqual(0, _env.CountRows("match_purchases", userId));
            Assert.AreEqual(0, _env.CountRows("user_settings", userId));
        }

        [Test]
        public void DeleteUserCascade_DoesNotTouchOtherUsers()
        {
            int userA = _env.SeedUser("cascade_a");
            int userB = _env.SeedUser("cascade_b");
            SeedFullUser(userA, "cascade_a");
            SeedFullUser(userB, "cascade_b");

            _env.Db.DeleteUserCascade(userA);

            Assert.AreEqual(1, _env.CountUser(userB));
            Assert.AreEqual(2, _env.CountRows("match_history", userB));
            Assert.AreEqual(2, _env.CountRows("match_purchases", userB));
            Assert.AreEqual(1, _env.CountRows("user_settings", userB));
        }

        [Test]
        public void DeleteUserCascade_UnknownUser_ReturnsFalse()
        {
            int userId = _env.SeedUser("cascade_a");
            SeedFullUser(userId, "cascade_a");

            bool deleted = _env.Db.DeleteUserCascade(999999);

            Assert.IsFalse(deleted);
            Assert.AreEqual(1, _env.CountUser(userId));
            Assert.AreEqual(2, _env.CountRows("match_history", userId));
        }

        [Test]
        public void DeleteUserCascade_ErrorInsideTransaction_RollsBackEverything()
        {
            int userId = _env.SeedUser("cascade_a");
            SeedFullUser(userId, "cascade_a");

            // Триггер заставляет последний DELETE (из users) упасть; транзакция должна откатиться целиком.
            _env.Db.ExecuteNonQuery(
                "CREATE TRIGGER block_user_delete BEFORE DELETE ON users BEGIN SELECT RAISE(ABORT, 'blocked'); END;");

            LogAssert.Expect(LogType.Error, new Regex("DeleteUserCascade"));
            bool deleted = _env.Db.DeleteUserCascade(userId);

            Assert.IsFalse(deleted);
            Assert.AreEqual(1, _env.CountUser(userId));
            Assert.AreEqual(2, _env.CountRows("match_history", userId));
            Assert.AreEqual(2, _env.CountRows("match_purchases", userId));
            Assert.AreEqual(1, _env.CountRows("user_settings", userId));
        }
    }
}
