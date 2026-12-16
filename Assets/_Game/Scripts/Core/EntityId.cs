using System;
using System.Globalization;

namespace RoadCombat.Core
{
    public readonly struct EntityId : IEquatable<EntityId>
    {
        public int Value { get; }
        public bool IsValid => Value > 0;
        public static EntityId None => default;

        public EntityId(int value)
        {
            Value = value;
        }

        public bool Equals(EntityId other) => Value == other.Value;

        public override bool Equals(object obj) => obj is EntityId other && Equals(other);

        public override int GetHashCode() => Value;

        public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);

        public static bool operator ==(EntityId left, EntityId right) => left.Equals(right);

        public static bool operator !=(EntityId left, EntityId right) => !left.Equals(right);
    }
}
