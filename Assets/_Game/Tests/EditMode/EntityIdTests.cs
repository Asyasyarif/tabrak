using NUnit.Framework;
using RoadCombat.Core;

namespace RoadCombat.Tests.EditMode
{
    public class EntityIdTests
    {
        [Test]
        public void EntityId_WhenCreatedWithPositiveValue_IsValid()
        {
            var id = new EntityId(7);

            Assert.That(id.Value, Is.EqualTo(7));
            Assert.That(id.IsValid, Is.True);
        }

        [TestCase(0)]
        [TestCase(-3)]
        public void EntityId_WhenValueIsNotPositive_IsInvalid(int value)
        {
            Assert.That(new EntityId(value).IsValid, Is.False);
        }

        [Test]
        public void EntityId_WhenNoneOrDefault_IsInvalid()
        {
            Assert.That(EntityId.None.Value, Is.EqualTo(0));
            Assert.That(EntityId.None.IsValid, Is.False);
            Assert.That(default(EntityId).IsValid, Is.False);
        }

        [Test]
        public void EntityId_WhenSameValue_AreEqual()
        {
            var a = new EntityId(4);
            var b = new EntityId(4);

            Assert.That(a == b, Is.True);
            Assert.That(a != b, Is.False);
            Assert.That(a.Equals(b), Is.True);
            Assert.That(a.Equals((object)b), Is.True);
            Assert.That(a.GetHashCode(), Is.EqualTo(b.GetHashCode()));
        }

        [Test]
        public void EntityId_WhenDifferentValue_AreNotEqual()
        {
            var a = new EntityId(4);
            var b = new EntityId(5);

            Assert.That(a == b, Is.False);
            Assert.That(a != b, Is.True);
            Assert.That(a.Equals(b), Is.False);
            Assert.That(a.Equals("4"), Is.False);
        }

        [Test]
        public void EntityId_WhenToString_ReturnsValueText()
        {
            Assert.That(new EntityId(12).ToString(), Is.EqualTo("12"));
        }
    }
}
