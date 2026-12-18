namespace RoadCombat.Gameplay
{
    /// <summary>Dev-facing vehicle telemetry for the debug HUD (M1.04 spike/M1.05).</summary>
    public interface IVehicleTelemetry
    {
        string DebugText { get; }

        /// <summary>Current tuning values so on-device tuning can be screenshotted (plan §8.7).</summary>
        string TuningText { get; }

        /// <summary>Brake lights: service brake force/torque is being applied while moving forward (round 11).</summary>
        bool IsBraking { get; }

        /// <summary>Reverse lights: reverse drive is active and the car is moving backward (round 11).</summary>
        bool IsReversing { get; }
    }
}
