using NUnit.Framework;
using RoadCombat.Core;

namespace RoadCombat.Tests.EditMode
{
    public class GameEventTests
    {
        [Test]
        public void GameEvent_WhenConstructed_ExposesFields()
        {
            var gameEvent = new GameEvent(GameEventType.DamageApplied, new EntityId(1), new EntityId(2), 25f);

            Assert.That(gameEvent.Type, Is.EqualTo(GameEventType.DamageApplied));
            Assert.That(gameEvent.Source, Is.EqualTo(new EntityId(1)));
            Assert.That(gameEvent.Target, Is.EqualTo(new EntityId(2)));
            Assert.That(gameEvent.Value, Is.EqualTo(25f));
        }

        [Test]
        public void GameEvent_WhenAllFieldsMatch_AreEqual()
        {
            var a = new GameEvent(GameEventType.WeaponFired, new EntityId(1), new EntityId(2), 3.5f);
            var b = new GameEvent(GameEventType.WeaponFired, new EntityId(1), new EntityId(2), 3.5f);

            Assert.That(a == b, Is.True);
            Assert.That(a != b, Is.False);
            Assert.That(a.Equals(b), Is.True);
            Assert.That(a.Equals((object)b), Is.True);
            Assert.That(a.GetHashCode(), Is.EqualTo(b.GetHashCode()));
        }

        [Test]
        public void GameEvent_WhenTypeDiffers_AreNotEqual()
        {
            var a = new GameEvent(GameEventType.WeaponFired, new EntityId(1), new EntityId(2), 3.5f);
            var b = new GameEvent(GameEventType.DamageApplied, new EntityId(1), new EntityId(2), 3.5f);

            Assert.That(a == b, Is.False);
            Assert.That(a.Equals(b), Is.False);
        }

        [Test]
        public void GameEvent_WhenSourceDiffers_AreNotEqual()
        {
            var a = new GameEvent(GameEventType.WeaponFired, new EntityId(1), new EntityId(2), 3.5f);
            var b = new GameEvent(GameEventType.WeaponFired, new EntityId(9), new EntityId(2), 3.5f);

            Assert.That(a.Equals(b), Is.False);
        }

        [Test]
        public void GameEvent_WhenTargetDiffers_AreNotEqual()
        {
            var a = new GameEvent(GameEventType.WeaponFired, new EntityId(1), new EntityId(2), 3.5f);
            var b = new GameEvent(GameEventType.WeaponFired, new EntityId(1), EntityId.None, 3.5f);

            Assert.That(a.Equals(b), Is.False);
        }

        [Test]
        public void GameEvent_WhenValueDiffers_AreNotEqual()
        {
            var a = new GameEvent(GameEventType.WeaponFired, new EntityId(1), new EntityId(2), 3.5f);
            var b = new GameEvent(GameEventType.WeaponFired, new EntityId(1), new EntityId(2), 3.6f);

            Assert.That(a.Equals(b), Is.False);
        }
    }
}
