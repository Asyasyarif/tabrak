using System;

namespace RoadCombat.Core
{
    public readonly struct TickContext
    {
        public int Tick { get; }
        public float DeltaTime { get; }

        public TickContext(int tick, float deltaTime)
        {
            if (tick < 0)
                throw new ArgumentOutOfRangeException(nameof(tick), tick, "Tick must be non-negative.");
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "DeltaTime must be finite and non-negative.");

            Tick = tick;
            DeltaTime = deltaTime;
        }

        public TickContext Next(float deltaTime) => new TickContext(Tick + 1, deltaTime);
    }
}
