using System;

namespace RoadCombat.Core
{
    public readonly struct GameEvent : IEquatable<GameEvent>
    {
        public GameEventType Type { get; }
        public EntityId Source { get; }
        public EntityId Target { get; }
        public float Value { get; }

        public GameEvent(GameEventType type, EntityId source, EntityId target, float value)
        {
            Type = type;
            Source = source;
            Target = target;
            Value = value;
        }

        public bool Equals(GameEvent other) =>
            Type == other.Type &&
            Source.Equals(other.Source) &&
            Target.Equals(other.Target) &&
            Value.Equals(other.Value);

        public override bool Equals(object obj) => obj is GameEvent other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)Type;
                hash = (hash * 397) ^ Source.GetHashCode();
                hash = (hash * 397) ^ Target.GetHashCode();
                hash = (hash * 397) ^ Value.GetHashCode();
                return hash;
            }
        }

        public static bool operator ==(GameEvent left, GameEvent right) => left.Equals(right);

        public static bool operator !=(GameEvent left, GameEvent right) => !left.Equals(right);
    }
}
