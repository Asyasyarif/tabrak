using NUnit.Framework;
using RoadCombat.Gameplay.Input;

namespace RoadCombat.Tests.EditMode
{
    public class InputLatchTests
    {
        [Test]
        public void InputLatch_WhenSpecialLatched_ConsumeReportsSpecialPressed()
        {
            var latch = new InputLatch();

            latch.LatchSpecial();
            var frame = latch.Consume(0f, 0f, 0f, false);

            Assert.That(frame.SpecialPressed, Is.True);
            Assert.That(frame.RecoverPressed, Is.False);
        }

        [Test]
        public void InputLatch_WhenRecoverLatched_ConsumeReportsRecoverPressed()
        {
            var latch = new InputLatch();

            latch.LatchRecover();
            var frame = latch.Consume(0f, 0f, 0f, false);

            Assert.That(frame.RecoverPressed, Is.True);
            Assert.That(frame.SpecialPressed, Is.False);
        }

        [Test]
        public void InputLatch_WhenConsumed_EdgeIsNotReportedAgain()
        {
            var latch = new InputLatch();
            latch.LatchSpecial();

            Assert.That(latch.Consume(0f, 0f, 0f, false).SpecialPressed, Is.True);
            Assert.That(latch.Consume(0f, 0f, 0f, false).SpecialPressed, Is.False);
        }

        [Test]
        public void InputLatch_WhenSameEdgeLatchedTwiceBeforeConsume_EdgeReportedOnce()
        {
            var latch = new InputLatch();
            latch.LatchSpecial();
            latch.LatchSpecial();
            latch.LatchRecover();
            latch.LatchRecover();

            var first = latch.Consume(0f, 0f, 0f, false);
            var second = latch.Consume(0f, 0f, 0f, false);

            Assert.That(first.SpecialPressed, Is.True);
            Assert.That(first.RecoverPressed, Is.True);
            Assert.That(second.SpecialPressed, Is.False);
            Assert.That(second.RecoverPressed, Is.False);
        }

        [Test]
        public void InputLatch_WhenCleared_ConsumeReportsNoEdge()
        {
            var latch = new InputLatch();
            latch.LatchSpecial();
            latch.LatchRecover();

            latch.Clear();
            var frame = latch.Consume(0f, 0f, 0f, false);

            Assert.That(frame.SpecialPressed, Is.False);
            Assert.That(frame.RecoverPressed, Is.False);
        }

        [Test]
        public void InputLatch_WhenConsuming_PassesAxesAndFireThrough()
        {
            var latch = new InputLatch();

            var frame = latch.Consume(0.5f, 1f, 0.25f, true);

            Assert.That(frame.Steer, Is.EqualTo(0.5f));
            Assert.That(frame.Throttle, Is.EqualTo(1f));
            Assert.That(frame.Brake, Is.EqualTo(0.25f));
            Assert.That(frame.FireHeld, Is.True);
            Assert.That(frame.SpecialPressed, Is.False);
            Assert.That(frame.RecoverPressed, Is.False);
        }
    }
}
