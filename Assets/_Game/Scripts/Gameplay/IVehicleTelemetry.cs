namespace RoadCombat.Gameplay
{
    /// <summary>Dev-facing vehicle telemetry for the debug HUD (M1.04 spike/M1.05).</summary>
    public interface IVehicleTelemetry
    {
        string DebugText { get; }
    }
}
