namespace RoadCombat.Gameplay.Input
{
    /// <summary>
    /// Pure shaping for the analog drive stick: horizontal finger offset -> steer axis in [-1, 1],
    /// vertical offset -> throttle (push up) and brake (push down). A small deadzone stops thumb
    /// jitter from wobbling the wheels; the exponent (&gt;1) gives fine control near centre and full
    /// lock at the rim.
    /// </summary>
    public static class SteerStickMath
    {
        // Scene-builder / component defaults, kept here so tests use the same numbers as the scenes.
        // Round 5: throttle deadzone 0.08 -> 0.2. Horizontal steering with a thumb drifting ~15%
        // of the radius up produced 0.027 throttle (10 px deadzone of a 130 px stick), and with no
        // rolling resistance that crept the parked car 1.7 m in 4 s. 0.2 = 26 px so sideways
        // steering stays at zero throttle while a deliberate push up still accelerates smoothly.
        public const float DefaultSteerDeadzone = 0.08f;
        public const float DefaultThrottleDeadzone = 0.2f;
        public const float DefaultBrakeDeadzone = 0.35f;
        public const float DefaultResponseExponent = 1.4f;
        public const float DefaultRadius = 130f;

        /// <summary>
        /// Vertical stick axis -> throttle (up) and brake (down), both in <c>[0, 1]</c>. Up uses the
        /// steer deadzone and curve; down uses a larger deadzone so a thumb drifting down while
        /// steering hard does not brake. Invalid input returns zero on both axes.
        /// </summary>
        public static void EvaluateDrive(
            float offsetY, float radius, float throttleDeadzone, float brakeDeadzone, float exponent,
            out float throttle, out float brake)
        {
            throttle = offsetY > 0f ? Evaluate(offsetY, radius, throttleDeadzone, exponent) : 0f;
            brake = offsetY < 0f ? -Evaluate(offsetY, radius, brakeDeadzone, exponent) : 0f;
        }

        public static float Evaluate(float offsetX, float radius, float deadzone, float exponent)
        {
            if (float.IsNaN(offsetX) || float.IsInfinity(offsetX) || float.IsNaN(radius) || radius <= 0f) return 0f;

            float dz = float.IsNaN(deadzone) ? 0f : (deadzone < 0f ? 0f : (deadzone > 0.95f ? 0.95f : deadzone));
            float exp = float.IsNaN(exponent) || exponent < 0.1f ? 1f : exponent;

            float normalized = offsetX / radius;
            float magnitude = normalized < 0f ? -normalized : normalized;
            if (magnitude > 1f) magnitude = 1f;
            if (magnitude <= dz) return 0f;

            float t = (magnitude - dz) / (1f - dz);
            float shaped = (float)System.Math.Pow(t, exp);
            return normalized < 0f ? -shaped : shaped;
        }
    }
}
