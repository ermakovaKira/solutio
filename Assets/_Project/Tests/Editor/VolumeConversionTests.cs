using NUnit.Framework;
using Solutio.Audio;

namespace Solutio.Tests
{
    public sealed class VolumeConversionTests
    {
        [Test]
        public void ToDecibels_Zero_ReturnsMinDecibels()
        {
            Assert.AreEqual(VolumeConversion.MinDecibels, VolumeConversion.ToDecibels(0f), 0.0001f);
        }

        [Test]
        public void ToDecibels_One_ReturnsZero()
        {
            Assert.AreEqual(0f, VolumeConversion.ToDecibels(1f), 0.0001f);
        }

        [Test]
        public void ToDecibels_Half_IsAboutMinusSixDecibels()
        {
            Assert.AreEqual(-6.0206f, VolumeConversion.ToDecibels(0.5f), 0.01f);
        }

        [Test]
        public void ToDecibels_VerySmallValue_ClampsToMinDecibels()
        {
            Assert.AreEqual(VolumeConversion.MinDecibels, VolumeConversion.ToDecibels(0.00005f), 0.0001f);
        }

        [TestCase(-1f, -80f)]
        [TestCase(2f, 0f)]
        public void ToDecibels_OutOfRange_IsClamped(float input, float expected)
        {
            Assert.AreEqual(expected, VolumeConversion.ToDecibels(input), 0.0001f);
        }

        [Test]
        public void ToDecibels_IsMonotonic()
        {
            float previous = float.NegativeInfinity;
            for (int i = 1; i <= 10; i++)
            {
                float db = VolumeConversion.ToDecibels(i / 10f);
                Assert.GreaterOrEqual(db, previous);
                previous = db;
            }
        }
    }
}
