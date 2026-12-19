using NUnit.Framework;
using Solutio.Heroes;

namespace Solutio.Tests
{
    public sealed class HeroRoleInfoTests
    {
        [TestCase("Tank", HeroRole.Tank)]
        [TestCase("Carry", HeroRole.Carry)]
        [TestCase("Support", HeroRole.Support)]
        public void TryParse_KnownDbValues(string dbValue, HeroRole expected)
        {
            Assert.IsTrue(HeroRoleInfo.TryParse(dbValue, out HeroRole role));
            Assert.AreEqual(expected, role);
        }

        [TestCase("Mage")]
        [TestCase("")]
        [TestCase(null)]
        public void TryParse_UnknownValue_Fails(string dbValue)
        {
            Assert.IsFalse(HeroRoleInfo.TryParse(dbValue, out _));
        }

        [Test]
        public void GetDbValue_MatchesConstants()
        {
            Assert.AreEqual(HeroRoleInfo.TankDbValue, HeroRoleInfo.GetDbValue(HeroRole.Tank));
            Assert.AreEqual(HeroRoleInfo.CarryDbValue, HeroRoleInfo.GetDbValue(HeroRole.Carry));
            Assert.AreEqual(HeroRoleInfo.SupportDbValue, HeroRoleInfo.GetDbValue(HeroRole.Support));
        }

        [Test]
        public void DbValue_RoundTripsForEveryRole()
        {
            foreach (HeroRole role in new[] { HeroRole.Tank, HeroRole.Carry, HeroRole.Support })
            {
                Assert.IsTrue(HeroRoleInfo.TryParse(HeroRoleInfo.GetDbValue(role), out HeroRole parsed));
                Assert.AreEqual(role, parsed);
            }
        }

        [Test]
        public void GetDisplayName_IsNonEmptyForEveryRole()
        {
            foreach (HeroRole role in new[] { HeroRole.Tank, HeroRole.Carry, HeroRole.Support })
            {
                Assert.IsNotEmpty(HeroRoleInfo.GetDisplayName(role));
            }
        }
    }
}
