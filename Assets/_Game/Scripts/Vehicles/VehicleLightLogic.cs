namespace RoadCombat.Vehicles
{
    /// <summary>Brake/reverse light flags exposed by the vehicles (owner round 11).</summary>
    public struct VehicleLightState
    {
        public bool Braking;
        public bool Reversing;
    }

    /// <summary>
    /// Pure brake/reverse light state machine (owner round 11: brake lights while braking, lights
    /// while reversing). Both controllers share one brake button that brakes while moving forward
    /// and reverses once nearly stationary (<see cref="StationarySpeed"/>); this logic turns that
    /// input plus forward speed into hysteresis-smoothed light flags:
    /// <list type="bullet">
    /// <item>Braking: brake input held while the service brake is applied (forward speed above
    /// <see cref="StationarySpeed"/>), and it stays on while the car still rolls forward (above
    /// <see cref="BrakeHoldSpeed"/>) after the controller hands over to reverse drive, so the brake
    /// light does not flicker at the handover.</item>
    /// <item>Reversing: reverse drive requested (brake held at/below the handover, or throttle
    /// below zero = stick pulled down) while the car actually rolls backward (below
    /// <see cref="ReverseEnterSpeed"/>); it stays on until the car is clearly moving forward
    /// again (above <see cref="ReverseHoldSpeed"/>).</item>
    /// </list>
    /// Coasting, throttle-forward and the round-5 static hold produce neither flag. Invalid input
    /// is off.
    /// </summary>
    public static class VehicleLightLogic
    {
        /// <summary>Speed (m/s) where both controllers hand over from braking to reverse drive.</summary>
        public const float StationarySpeed = 1f;
        /// <summary>Forward speed (m/s) above which a held brake keeps the brake light on after the handover.</summary>
        public const float BrakeHoldSpeed = 0.2f;
        /// <summary>Forward speed (m/s) below which the car counts as actually reversing.</summary>
        public const float ReverseEnterSpeed = -0.05f;
        /// <summary>Forward speed (m/s) below which a reversing light stays on (hysteresis).</summary>
        public const float ReverseHoldSpeed = 0.2f;

        public static VehicleLightState Evaluate(
            float brakeInput, float throttleInput, float forwardSpeed, VehicleLightState previous)
        {
            if (!IsFinite(brakeInput) || !IsFinite(throttleInput) || !IsFinite(forwardSpeed))
            {
                return default;
            }

            bool brakeHeld = brakeInput > 0f;
            bool reverseInput = throttleInput < 0f;
            bool braking = false;
            bool reversing = false;

            if (brakeHeld)
            {
                // Same rule as the controllers: service brake above StationarySpeed, reverse drive
                // at or below it. Brake input overrides throttle input (see TouchInputState.Compose).
                bool serviceBrake = forwardSpeed > StationarySpeed;
                braking = serviceBrake || (previous.Braking && forwardSpeed > BrakeHoldSpeed);
                if (!braking && !serviceBrake)
                {
                    reversing = forwardSpeed < (previous.Reversing ? ReverseHoldSpeed : ReverseEnterSpeed);
                }
            }
            else if (reverseInput)
            {
                reversing = forwardSpeed < (previous.Reversing ? ReverseHoldSpeed : ReverseEnterSpeed);
            }

            return new VehicleLightState { Braking = braking, Reversing = reversing };
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
