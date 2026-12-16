using System;
using NUnit.Framework;
using RoadCombat.Core;

namespace RoadCombat.Tests.EditMode
{
    public class TickContextTests
    {
        [Test]
        public void TickContext_WhenConstructed_ExposesTickAndDeltaTime()
        {
            var context = new TickContext(0, 0.02f);

            Assert.That(context.Tick, Is.EqualTo(0));
            Assert.That(context.DeltaTime, Is.EqualTo(0.02f));
        }

        [TestCase(-1)]
        [TestCase(int.MinValue)]
        public void TickContext_WhenTickIsNegative_Throws(int tick)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new TickContext(tick, 0.02f));
        }

        [TestCase(-0.001f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void TickContext_WhenDeltaTimeIsNegativeOrNotFinite_Throws(float deltaTime)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new TickContext(0, deltaTime));
        }

        [Test]
        public void TickContext_WhenNext_AdvancesTickAndUsesGivenDeltaTime()
        {
            var context = new TickContext(4, 0.02f);

            var next = context.Next(0.01f);

            Assert.That(next.Tick, Is.EqualTo(5));
            Assert.That(next.DeltaTime, Is.EqualTo(0.01f));
        }

        [Test]
        public void TickContext_WhenNextReceivesInvalidDeltaTime_Throws()
        {
            var context = new TickContext(0, 0.02f);

            Assert.Throws<ArgumentOutOfRangeException>(() => context.Next(float.NaN));
        }
    }
}
