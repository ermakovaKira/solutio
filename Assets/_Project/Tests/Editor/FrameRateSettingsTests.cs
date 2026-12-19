using NUnit.Framework;
using Solutio.Session;
using Solutio.Settings;

namespace Solutio.Tests
{
    public sealed class FrameRateSettingsTests
    {
        [TestCase(60)]
        [TestCase(144)]
        [TestCase(240)]
        [TestCase(360)]
        public void Resolve_CappedLimit_SetsTargetAndDisablesVSync(int fps)
        {
            FrameRateSettings settings = FrameRatePolicy.Resolve(fps);

            Assert.AreEqual(fps, settings.FpsLimit);
            Assert.AreEqual(fps, settings.TargetFrameRate);
            Assert.AreEqual(FrameRatePolicy.DisabledVSyncCount, settings.VSyncCount);
            Assert.IsFalse(settings.IsUncapped);
        }

        [Test]
        public void Resolve_Uncapped_UsesUnlimitedTarget()
        {
            FrameRateSettings settings = FrameRatePolicy.Resolve(MatchCatalog.UncappedFps);

            Assert.AreEqual(FrameRateSettings.UnlimitedTargetFrameRate, settings.TargetFrameRate);
            Assert.IsTrue(settings.IsUncapped);
        }

        [TestCase(999)]
        [TestCase(-5)]
        public void Resolve_InvalidLimit_FallsBackToDefault(int fps)
        {
            FrameRateSettings settings = FrameRatePolicy.Resolve(fps);

            Assert.AreEqual(MatchCatalog.DefaultFpsLimit, settings.FpsLimit);
            Assert.AreEqual(MatchCatalog.DefaultFpsLimit, settings.TargetFrameRate);
        }

        [Test]
        public void Equality_SameValues_AreEqual()
        {
            Assert.IsTrue(FrameRatePolicy.Resolve(360) == FrameRatePolicy.Resolve(360));
            Assert.IsTrue(FrameRatePolicy.Resolve(360).Equals(FrameRatePolicy.Resolve(360)));
        }

        [Test]
        public void Equality_DifferentValues_AreNotEqual()
        {
            Assert.IsTrue(FrameRatePolicy.Resolve(360) != FrameRatePolicy.Resolve(240));
        }
    }
}
