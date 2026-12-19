using NUnit.Framework;
using Solutio.Auth;

namespace Solutio.Tests
{
    /// <summary>Интеграционные тесты AccountService на временной копии базы.</summary>
    public sealed class AccountServiceDbTests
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

        [Test]
        public void TryLoadEmail_ExistingUser_ReturnsEmail()
        {
            int userId = _env.SeedUser("acc_a");

            Assert.IsTrue(AccountService.TryLoadEmail(userId, out string email));
            Assert.AreEqual("acc_a@test.local", email);
        }

        [Test]
        public void TryLoadEmail_UnknownUser_ReturnsFalse()
        {
            Assert.IsFalse(AccountService.TryLoadEmail(999999, out _));
        }

        [Test]
        public void TryChangeLogin_TakenNameIgnoringCase_Fails()
        {
            int userA = _env.SeedUser("acc_a");
            _env.SeedUser("acc_b");

            bool ok = AccountService.TryChangeLogin(userA, "ACC_B", out string error);

            Assert.IsFalse(ok);
            Assert.AreEqual("Имя уже занято!", error);
        }

        [Test]
        public void TryChangeLogin_FreeName_UpdatesLogin()
        {
            int userId = _env.SeedUser("acc_a");

            bool ok = AccountService.TryChangeLogin(userId, "acc_new", out _);

            Assert.IsTrue(ok);
            Assert.AreEqual(userId, _env.UserIdOf("acc_new"));
        }

        [TestCase("a b")]
        [TestCase("ab")]
        [TestCase("юзер")]
        public void TryChangeLogin_InvalidFormat_FailsWithoutTouchingDatabase(string login)
        {
            int userId = _env.SeedUser("acc_a");

            Assert.IsFalse(AccountService.TryChangeLogin(userId, login, out string error));
            Assert.IsNotEmpty(error);
            Assert.AreEqual(userId, _env.UserIdOf("acc_a"));
        }

        [Test]
        public void TryDeleteAccount_ValidUser_RemovesAccount()
        {
            int userId = _env.SeedUser("acc_a");

            bool ok = AccountService.TryDeleteAccount(userId, out string error);

            Assert.IsTrue(ok, error);
            Assert.AreEqual(0, _env.CountUser(userId));
        }

        [Test]
        public void TryDeleteAccount_InvalidId_Fails()
        {
            bool ok = AccountService.TryDeleteAccount(0, out string error);

            Assert.IsFalse(ok);
            Assert.AreEqual("Пользователь не определён.", error);
        }
    }
}
