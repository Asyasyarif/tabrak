using NUnit.Framework;
using RoadCombat.Core;

namespace RoadCombat.Tests.EditMode
{
    public class VehicleInputFrameTests
    {
        [Test]
        public void VehicleInputFrame_WhenNeutral_HasZeroAxesAndNoButtons()
        {
            var neutral = VehicleInputFrame.Neutral;

            Assert.That(neutral.Steer, Is.EqualTo(0f));
            Assert.That(neutral.Throttle, Is.EqualTo(0f));
            Assert.That(neutral.Brake, Is.EqualTo(0f));
            Assert.That(neutral.FireHeld, Is.False);
            Assert.That(neutral.SpecialPressed, Is.False);
            Assert.That(neutral.RecoverPressed, Is.False);
        }

        [Test]
        public void VehicleInputFrame_WhenWithinRange_PreservesAxesAndButtons()
        {
            var frame = new VehicleInputFrame(0.5f, -0.25f, 0.75f, true, true, false);

            Assert.That(frame.Steer, Is.EqualTo(0.5f));
            Assert.That(frame.Throttle, Is.EqualTo(-0.25f));
            Assert.That(frame.Brake, Is.EqualTo(0.75f));
            Assert.That(frame.FireHeld, Is.True);
            Assert.That(frame.SpecialPressed, Is.True);
            Assert.That(frame.RecoverPressed, Is.False);
        }

        [TestCase(2f, 1f)]
        [TestCase(-2f, -1f)]
        public void VehicleInputFrame_WhenSteerOutOfRange_ClampsToUnitRange(float input, float expected)
        {
            var frame = new VehicleInputFrame(input, 0f, 0f, false, false, false);

            Assert.That(frame.Steer, Is.EqualTo(expected));
        }

        [TestCase(2f, 1f)]
        [TestCase(-2f, -1f)]
        public void VehicleInputFrame_WhenThrottleOutOfRange_ClampsToUnitRange(float input, float expected)
        {
            var frame = new VehicleInputFrame(0f, input, 0f, false, false, false);

            Assert.That(frame.Throttle, Is.EqualTo(expected));
        }

        [TestCase(2f, 1f)]
        [TestCase(-1f, 0f)]
        public void VehicleInputFrame_WhenBrakeOutOfRange_ClampsToZeroOne(float input, float expected)
        {
            var frame = new VehicleInputFrame(0f, 0f, input, false, false, false);

            Assert.That(frame.Brake, Is.EqualTo(expected));
        }

        [Test]
        public void VehicleInputFrame_WhenAxisIsNaN_TreatsAxisAsZero()
        {
            var frame = new VehicleInputFrame(float.NaN, float.NaN, float.NaN, false, false, false);

            Assert.That(frame.Steer, Is.EqualTo(0f));
            Assert.That(frame.Throttle, Is.EqualTo(0f));
            Assert.That(frame.Brake, Is.EqualTo(0f));
        }

        [Test]
        public void VehicleInputFrame_WhenAxisIsInfinity_ClampsToBound()
        {
            var positive = new VehicleInputFrame(
                float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity, false, false, false);
            var negative = new VehicleInputFrame(
                float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity, false, false, false);

            Assert.That(positive.Steer, Is.EqualTo(1f));
            Assert.That(positive.Throttle, Is.EqualTo(1f));
            Assert.That(positive.Brake, Is.EqualTo(1f));
            Assert.That(negative.Steer, Is.EqualTo(-1f));
            Assert.That(negative.Throttle, Is.EqualTo(-1f));
            Assert.That(negative.Brake, Is.EqualTo(0f));
        }
    }
}
