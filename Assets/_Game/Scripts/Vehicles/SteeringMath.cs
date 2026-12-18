using UnityEngine;

namespace RoadCombat.Vehicles
{
    public static class SteeringMath
    {
        // Centre lock is measured at the reference axle, wheelbase metres ahead of pivotZ.
        // Signed longitudinal offsets naturally reverse steering behind the pivot.
        public static float AckermannAngle(float centerDegrees, float wheelbase, Vector3 localMount, float pivotZ)
        {
            if (Mathf.Abs(centerDegrees) < 0.0001f || wheelbase <= 0f) return 0f;
            float curvature = Mathf.Tan(Mathf.Clamp(centerDegrees, -89f, 89f) * Mathf.Deg2Rad) / wheelbase;
            return Mathf.Atan2((localMount.z - pivotZ) * curvature,
                Mathf.Max(0.001f, 1f - localMount.x * curvature)) * Mathf.Rad2Deg;
        }

        // v * yaw estimates lateral acceleration in m/s². Reserve a small part of the
        // tyre slip allowance for turn-in, releasing it once the requested yaw is reached.
        public static float AssistedAngle(float input, float speed, float yawRate, float wheelbase,
            float maxCorneringAccel, float maxSteerAngle, float steerSlipAllowance,
            float trackWidth, float centerHeight, bool counterSteer)
        {
            input = Mathf.Clamp(input, -1f, 1f);
            if (input == 0f || maxCorneringAccel <= 0f) return 0f;

            // Static flat-ground tip threshold (moments about the outboard tyres).
            float limit = maxCorneringAccel;
            if (centerHeight > 0f && trackWidth > 0f)
                limit = Mathf.Min(limit, 9.81f * trackWidth / (2f * centerHeight));

            float lateral = speed * yawRate * Mathf.Sign(input);
            float turnIn = counterSteer || lateral < 0f ? 0f
                : 1f - Mathf.Clamp01(lateral / (limit * Mathf.Abs(input)));
            float slip = steerSlipAllowance * (limit / maxCorneringAccel) * Mathf.Lerp(0.9f, 1f, turnIn);
            return input * SuspensionMath.GripLimitedSteerAngle(speed, wheelbase, limit, maxSteerAngle, slip);
        }
    }
}
