using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Solutio.Auth;

namespace Solutio.Tests
{
    public sealed class ValidatorsTests
    {
        private static readonly Regex LoginRegex =
            (Regex)typeof(AccountService).GetField("LoginRegex", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);

        [TestCase("abc")]
        [TestCase("Kira_2026")]
        [TestCase("A1_")]
        [TestCase("abcdefghijklmnopqrst")]
        public void Login_ValidFormat_Accepted(string login)
        {
            Assert.IsTrue(LoginRegex.IsMatch(login));
        }

        [TestCase("")]
        [TestCase("ab")]
        [TestCase("abcdefghijklmnopqrstu")]
        [TestCase("with space")]
        [TestCase("юзер")]
        [TestCase("a-b")]
        [TestCase("a.b")]
        public void Login_InvalidFormat_Rejected(string login)
        {
            Assert.IsFalse(LoginRegex.IsMatch(login));
        }

        [Test]
        public void Password_Empty_Rejected()
        {
            Assert.IsFalse(AccountService.TryChangePassword(1, string.Empty, string.Empty, out string error));
            Assert.IsNotEmpty(error);
        }

        [Test]
        public void Password_ShorterThanMinimum_Rejected()
        {
            string password = new string('x', AuthController.MinPasswordLength - 1);
            Assert.IsFalse(AccountService.TryChangePassword(1, password, password, out string error));
            Assert.IsNotEmpty(error);
        }

        [Test]
        public void Password_Mismatch_Rejected()
        {
            string password = new string('x', AuthController.MinPasswordLength);
            Assert.IsFalse(AccountService.TryChangePassword(1, password, password + "y", out string error));
            Assert.IsNotEmpty(error);
        }

        [Test]
        public void Email_ValidWithUpperCase_IsSanitizedToLowerCase()
        {
            Assert.IsTrue(EmailValidator.ValidateEmail("  Kira@Mail.RU ", out string sanitized, out string error));
            Assert.AreEqual("kira@mail.ru", sanitized);
            Assert.IsEmpty(error);
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("abc")]
        [TestCase("a@b")]
        [TestCase("no-at-sign.ru")]
        public void Email_Invalid_Rejected(string email)
        {
            Assert.IsFalse(EmailValidator.ValidateEmail(email, out _, out _));
        }

        [Test]
        public void Email_LongerThan254_Rejected()
        {
            string email = new string('a', 250) + "@x.ru";
            Assert.IsFalse(EmailValidator.ValidateEmail(email, out _, out _));
        }
    }
}
