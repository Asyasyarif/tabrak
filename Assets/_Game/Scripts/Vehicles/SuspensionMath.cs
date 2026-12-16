using UnityEngine;

namespace RoadCombat.Vehicles
{
    /// <summary>
    /// Pure suspension/traction math used by <see cref="RaycastVehicle"/> (plan §8.2) and covered
    /// by EditMode tests. Every function is total: non-finite or degenerate inputs fall back to a
    /// neutral safe value instead of propagating NaN/Inf.
    /// </summary>
    public static class SuspensionMath
    {
        /// <summary>
        /// Hooke spring + damper along the contact normal:
        /// <c>F = k * compression - c * extensionVelocity</c>, clamped to <c>[0, maxForce]</c>.
        /// <paramref name="extensionVelocity"/> is the body point velocity along the contact normal:
        /// positive when the body moves away from the ground (extends), negative when moving into
        /// it (compresses). Never returns a negative (ground-pulling) force.
        /// </summary>
        public static float ComputeSpringForce(
            float compression,
            float springStiffness,
            float springDamper,
            float extensionVelocity,
            float maxForce)
        {
            if (!IsFinite(compression) || !IsFinite(springStiffness) || !IsFinite(springDamper)
                || !IsFinite(extensionVelocity) || !IsFinite(maxForce))
            {
                return 0f;
            }

            if (compression <= 0f || springStiffness <= 0f || springDamper < 0f || maxForce <= 0f) return 0f;

            float force = springStiffness * compression - springDamper * extensionVelocity;
            if (!IsFinite(force) || force <= 0f) return 0f;
            return force > maxForce ? maxForce : force;
        }

        /// <summary>
        /// Clamps a lateral force to the grip circle <c>|force| &lt;= normalLoad * lateralGrip</c>.
        /// Returns 0 when the load/grip is zero or any input is invalid.
        /// </summary>
        public static float ClampLateralForce(float lateralForce, float normalLoad, float lateralGrip)
        {
            if (!IsFinite(lateralForce) || !IsFinite(normalLoad) || !IsFinite(lateralGrip)) return 0f;
            if (normalLoad <= 0f || lateralGrip <= 0f) return 0f;

            float limit = normalLoad * lateralGrip;
            if (!IsFinite(limit)) return 0f;
            if (lateralForce > limit) return limit;
            if (lateralForce < -limit) return -limit;
            return lateralForce;
        }

        /// <summary>
        /// Scale factor in <c>[0, 1]</c> applied to both drive and lateral force so that the
        /// combined magnitude <c>sqrt(drive^2 + lateral^2)</c> stays within
        /// <paramref name="maxTraction"/>. Returns 1 when no scaling is needed (including zero
        /// requested force), 0 when traction is non-positive and a force was requested.
        /// </summary>
        public static float CombinedTractionScale(float driveForce, float lateralForce, float maxTraction)
        {
            if (!IsFinite(driveForce) || !IsFinite(lateralForce) || !IsFinite(maxTraction)) return 0f;

            float magnitudeSqr = driveForce * driveForce + lateralForce * lateralForce;
            if (!IsFinite(magnitudeSqr)) return 0f;
            if (magnitudeSqr <= 1e-12f) return 1f;
            if (maxTraction <= 0f) return 0f;

            float magnitude = Mathf.Sqrt(magnitudeSqr);
            if (magnitude <= maxTraction) return 1f;
            float scale = maxTraction / magnitude;
            return IsFinite(scale) ? Mathf.Clamp01(scale) : 0f;
        }

        /// <summary>
        /// Speed-dependent steering reduction:
        /// <c>Lerp(1, minFactor, clamp01(|speed| / maxSpeed))</c>, clamped to <c>[0, 1]</c>.
        /// Full steer when stopped, <paramref name="minFactor"/> at or above maxSpeed.
        /// Invalid speed or non-positive maxSpeed falls back to full steer (1).
        /// </summary>
        public static float SpeedSteerFactor(float speed, float maxSpeed, float minFactor = 0.35f)
        {
            if (!IsFinite(speed)) return 1f;
            float min = IsFinite(minFactor) ? Mathf.Clamp01(minFactor) : 0f;
            if (!IsFinite(maxSpeed) || maxSpeed <= 0f) return 1f;

            float speedRatio = Mathf.Abs(speed) / maxSpeed;
            if (!IsFinite(speedRatio)) return min;
            float t = Mathf.Clamp01(speedRatio);
            float factor = 1f + (min - 1f) * t;
            return Mathf.Clamp(factor, min, 1f);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
