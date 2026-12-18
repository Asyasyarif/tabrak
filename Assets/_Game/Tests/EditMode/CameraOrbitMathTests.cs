using NUnit.Framework;
using RoadCombat.Presentation;
using UnityEngine;

namespace RoadCombat.Tests.EditMode
{
    /// <summary>
    /// Seam under test: pure free-look orbit math (<see cref="CameraOrbitMath"/> and the orbit
    /// position in <see cref="CameraRig"/>). Catches swipe mapping, clamp, wrap and recenter
    /// timing/easing mistakes. Misses the actual UI pointer routing, which is covered by
    /// <see cref="TouchLookZoneTests"/> and device playtests.
    /// </summary>
    public sealed class CameraOrbitMathTests
    {
        private const float Tolerance = 1e-4f;

        [Test]
        public void SwipeYawDelta_AcrossFullScreenWidth_EqualsSensitivity()
        {
            Assert.That(CameraOrbitMath.SwipeYawDelta(1920f, 1920f, 180f), Is.EqualTo(180f).Within(Tolerance));
        }

        [Test]
        public void SwipeYawDelta_IsResolutionIndependent_SameScreenFractionSameAngle()
        {
            float a = CameraOrbitMath.SwipeYawDelta(1000f, 2000f, 180f);
            float b = CameraOrbitMath.SwipeYawDelta(2000f, 4000f, 180f);

            Assert.That(a, Is.EqualTo(90f).Within(Tolerance));
            Assert.That(b, Is.EqualTo(a).Within(Tolerance));
        }

        [Test]
        public void SwipePitchDelta_AcrossFullScreenHeight_EqualsSensitivity()
        {
            Assert.That(CameraOrbitMath.SwipePitchDelta(1080f, 1080f, 90f), Is.EqualTo(90f).Within(Tolerance));
            Assert.That(CameraOrbitMath.SwipePitchDelta(-540f, 1080f, 90f), Is.EqualTo(-45f).Within(Tolerance));
        }

        [Test]
        public void SwipeDelta_WithZeroOrNaNInput_ReturnsZero()
        {
            Assert.That(CameraOrbitMath.SwipeYawDelta(100f, 0f, 180f), Is.EqualTo(0f));
            Assert.That(CameraOrbitMath.SwipePitchDelta(float.NaN, 1080f, 90f), Is.EqualTo(0f));
        }

        [Test]
        public void ClampPitchOffset_ClampsToLimitsAndHandlesNaN()
        {
            Assert.That(CameraOrbitMath.ClampPitchOffset(-90f, -25f, 50f), Is.EqualTo(-25f));
            Assert.That(CameraOrbitMath.ClampPitchOffset(90f, -25f, 50f), Is.EqualTo(50f));
            Assert.That(CameraOrbitMath.ClampPitchOffset(12f, -25f, 50f), Is.EqualTo(12f));
            Assert.That(CameraOrbitMath.ClampPitchOffset(float.NaN, -25f, 50f), Is.EqualTo(0f));
        }

        [Test]
        public void WrapYawOffset_FullTurnWrapsIntoMinus180To180()
        {
            Assert.That(CameraOrbitMath.WrapYawOffset(370f), Is.EqualTo(10f).Within(Tolerance));
            Assert.That(CameraOrbitMath.WrapYawOffset(-370f), Is.EqualTo(-10f).Within(Tolerance));
            Assert.That(CameraOrbitMath.WrapYawOffset(180f), Is.EqualTo(-180f).Within(Tolerance));
            Assert.That(CameraOrbitMath.WrapYawOffset(720f), Is.EqualTo(0f).Within(Tolerance));
            Assert.That(CameraOrbitMath.WrapYawOffset(-180f), Is.EqualTo(-180f).Within(Tolerance));
        }

        [Test]
        public void SmoothAngle_TakesShortestPathAcrossWrapBoundary()
        {
            // 170 -> -170 is +20 degrees through 180, not -340 the long way around.
            float next = CameraOrbitMath.SmoothAngle(170f, -170f, 10f, 0.016f);

            Assert.That(Mathf.Abs(Mathf.DeltaAngle(170f, next)), Is.LessThan(5f));
            Assert.That(next, Is.GreaterThan(170f));
        }

        [Test]
        public void RecenterEasing_FromOrbitOffset_ReachesDefaultWithinShortEase()
        {
            float yaw = 120f;
            float pitch = 35f;
            float dt = 1f / 60f;
            float previousMagnitude = float.MaxValue;

            for (int i = 0; i < 60; i++) // 1 s
            {
                yaw = CameraOrbitMath.SmoothAngle(yaw, 0f, CameraOrbitMath.DefaultRecenterSharpness, dt);
                pitch = CameraOrbitMath.Smooth(pitch, 0f, CameraOrbitMath.DefaultRecenterSharpness, dt);
                float magnitude = Mathf.Abs(yaw) + Mathf.Abs(pitch);
                Assert.That(magnitude, Is.LessThanOrEqualTo(previousMagnitude + 1e-4f),
                    "recenter ease must move monotonically toward the default offset");
                previousMagnitude = magnitude;
            }

            Assert.That(Mathf.Abs(yaw), Is.LessThan(1f), "yaw should nearly reach default within 1 s");
            Assert.That(Mathf.Abs(pitch), Is.LessThan(1f), "pitch should nearly reach default within 1 s");

            for (int i = 0; i < 120; i++) // 2 more seconds
            {
                yaw = CameraOrbitMath.SmoothAngle(yaw, 0f, CameraOrbitMath.DefaultRecenterSharpness, dt);
                pitch = CameraOrbitMath.Smooth(pitch, 0f, CameraOrbitMath.DefaultRecenterSharpness, dt);
            }

            Assert.That(yaw, Is.EqualTo(0f).Within(0.05f));
            Assert.That(pitch, Is.EqualTo(0f).Within(0.05f));
        }

        [Test]
        public void AdvanceRecenterTimer_OnlyAdvancesWhileMoving()
        {
            float timer = CameraOrbitMath.AdvanceRecenterTimer(0f, 0.5f, moving: true);
            Assert.That(timer, Is.EqualTo(0.5f).Within(Tolerance));

            float stopped = CameraOrbitMath.AdvanceRecenterTimer(timer, 10f, moving: false);
            Assert.That(stopped, Is.EqualTo(0.5f).Within(Tolerance));
        }

        [Test]
        public void ShouldRecenter_RequiresDelayElapsedWhileMovingAndNonZeroOffset()
        {
            Assert.That(CameraOrbitMath.ShouldRecenter(1f, 2.5f, 40f, 0f), Is.False, "timer below delay");
            Assert.That(CameraOrbitMath.ShouldRecenter(2.6f, 2.5f, 40f, 0f), Is.True, "delay elapsed and camera off default");
            Assert.That(CameraOrbitMath.ShouldRecenter(2.6f, 2.5f, 0f, 0f), Is.False, "already at default");
            Assert.That(CameraOrbitMath.ShouldRecenter(2.6f, 0f, 40f, 0f), Is.False, "delay 0 disables recenter");
        }

        [Test]
        public void ComputeOrbitPosition_WithZeroOffsets_EqualsChasePosition()
        {
            Vector3 expected = CameraRig.ComputeDesiredPosition(new Vector3(3f, 0.5f, 10f), 137f, 9f, 4f, 1.2f);
            Vector3 actual = CameraRig.ComputeOrbitPosition(
                new Vector3(3f, 0.5f, 10f), 137f, 0f, 0f, 9f, 4f, 1.2f,
                CameraOrbitMath.DefaultMinPitchOffset, CameraOrbitMath.DefaultMaxPitchOffset);

            Assert.That(Vector3.Distance(expected, actual), Is.LessThan(Tolerance));
        }

        [Test]
        public void ComputeOrbitPosition_KeepsOrbitRadiusAroundPivot()
        {
            Vector3 target = new Vector3(1f, 2f, -3f);
            float radius = Mathf.Sqrt(9f * 9f + 4f * 4f);
            float[][] cases =
            {
                new[] { 0f, 0f },
                new[] { 90f, 20f },
                new[] { 180f, -25f },
                new[] { -90f, 50f },
            };

            foreach (float[] c in cases)
            {
                Vector3 pos = CameraRig.ComputeOrbitPosition(
                    target, 30f, c[0], c[1], 9f, 4f, 1.2f,
                    CameraOrbitMath.DefaultMinPitchOffset, CameraOrbitMath.DefaultMaxPitchOffset);
                Vector3 pivot = target + Vector3.up * 1.2f;
                Assert.That(Vector3.Distance(pos, pivot), Is.EqualTo(radius).Within(Tolerance),
                    $"yaw {c[0]} pitch {c[1]} must stay on the orbit sphere");
            }
        }

        [Test]
        public void ComputeOrbitPosition_PitchClampsBetweenLowAndTopDown()
        {
            Vector3 target = Vector3.zero;
            Vector3 low = CameraRig.ComputeOrbitPosition(
                target, 0f, 0f, -999f, 9f, 4f, 1.2f,
                CameraOrbitMath.DefaultMinPitchOffset, CameraOrbitMath.DefaultMaxPitchOffset);
            Vector3 high = CameraRig.ComputeOrbitPosition(
                target, 0f, 0f, 999f, 9f, 4f, 1.2f,
                CameraOrbitMath.DefaultMinPitchOffset, CameraOrbitMath.DefaultMaxPitchOffset);
            Vector3 expectedLow = CameraRig.ComputeOrbitPosition(
                target, 0f, 0f, CameraOrbitMath.DefaultMinPitchOffset, 9f, 4f, 1.2f,
                CameraOrbitMath.DefaultMinPitchOffset, CameraOrbitMath.DefaultMaxPitchOffset);
            Vector3 expectedHigh = CameraRig.ComputeOrbitPosition(
                target, 0f, 0f, CameraOrbitMath.DefaultMaxPitchOffset, 9f, 4f, 1.2f,
                CameraOrbitMath.DefaultMinPitchOffset, CameraOrbitMath.DefaultMaxPitchOffset);

            Assert.That(Vector3.Distance(low, expectedLow), Is.LessThan(Tolerance));
            Assert.That(Vector3.Distance(high, expectedHigh), Is.LessThan(Tolerance));
            Assert.That(low.y, Is.LessThan(1.2f), "min pitch sits slightly below the pivot");
            Assert.That(high.y, Is.GreaterThan(5.2f), "max pitch is higher than the default chase height");
            Assert.That(Vector3.Distance(high, new Vector3(0f, 1.2f, 0f)), Is.LessThan(10f),
                "top-down pitch pulls the horizontal distance in");
        }

        [Test]
        public void ComputeOrbitPosition_YawIsRelativeToTargetYaw()
        {
            Vector3 a = CameraRig.ComputeOrbitPosition(
                Vector3.zero, 0f, 90f, 0f, 9f, 4f, 1.2f, -25f, 50f);
            Vector3 b = CameraRig.ComputeOrbitPosition(
                Vector3.zero, 360f, 90f, 0f, 9f, 4f, 1.2f, -25f, 50f);

            Assert.That(Vector3.Distance(a, b), Is.LessThan(Tolerance));
        }

        [Test]
        public void ChaseDefaults_AreCloserFramingWithTunableYawLagAndModestBoost()
        {
            Assert.That(CameraOrbitMath.DefaultChaseDistance, Is.InRange(5.5f, 6.5f), "camera sits close to the 4.56 m car");
            Assert.That(CameraOrbitMath.DefaultChaseHeight, Is.InRange(2.0f, 2.6f));
            Assert.That(CameraOrbitMath.DefaultChaseLookHeight, Is.InRange(1.0f, 1.2f));
            Assert.That(CameraOrbitMath.DefaultYawSmoothTime, Is.InRange(0.35f, 0.6f));
            Assert.That(CameraOrbitMath.DefaultMaxYawRate, Is.InRange(120f, 180f));
            Assert.That(CameraOrbitMath.DefaultSpeedFovBoost, Is.GreaterThan(0f).And.LessThanOrEqualTo(5f));
            Assert.That(CameraOrbitMath.DefaultSpeedDistanceBoost, Is.GreaterThan(0f).And.LessThanOrEqualTo(1f));
        }

        [Test]
        public void DampedYaw_StepInput_ConvergesMonotonicallyWithoutOvershoot()
        {
            float yaw = 0f;
            float velocity = 0f;
            float dt = 1f / 60f;
            float previous = yaw;

            for (int i = 0; i < 240; i++) // 4 s
            {
                yaw = CameraOrbitMath.DampedYaw(yaw, 90f, ref velocity,
                    CameraOrbitMath.DefaultYawSmoothTime, CameraOrbitMath.DefaultMaxYawRate, dt);
                Assert.That(yaw, Is.GreaterThanOrEqualTo(previous - 1e-4f), $"frame {i}: must ease toward target, not reverse");
                Assert.That(yaw, Is.LessThanOrEqualTo(90f + 1e-3f), $"frame {i}: must not overshoot the target");
                previous = yaw;
            }

            Assert.That(yaw, Is.EqualTo(90f).Within(0.1f), "must converge to the target");
            Assert.That(velocity, Is.EqualTo(0f).Within(0.5f), "velocity state settles with the yaw");
        }

        [Test]
        public void DampedYaw_RespectsMaxYawRateCap()
        {
            float yaw = 0f;
            float velocity = 0f;
            float dt = 1f / 60f;
            float maxRate = 120f;
            float firstStep = 0f;

            for (int i = 0; i < 90; i++)
            {
                float before = yaw;
                yaw = CameraOrbitMath.DampedYaw(yaw, 179f, ref velocity, 0.2f, maxRate, dt);
                float step = Mathf.Abs(Mathf.DeltaAngle(before, yaw));
                if (i == 0) firstStep = step;
                Assert.That(step, Is.LessThanOrEqualTo(maxRate * dt + 1e-3f), $"frame {i}: step {step} exceeded the cap");
            }

            Assert.That(firstStep, Is.EqualTo(maxRate * dt).Within(1e-3f), "large error must be clamped by the rate cap");
            Assert.That(yaw, Is.LessThan(179f), "still approaching from the capped side");
        }

        [Test]
        public void DampedYaw_Handles359To1WrapOnTheShortArc()
        {
            float yaw = 359f;
            float velocity = 0f;
            float dt = 1f / 60f;
            float next = CameraOrbitMath.DampedYaw(yaw, 1f, ref velocity,
                CameraOrbitMath.DefaultYawSmoothTime, CameraOrbitMath.DefaultMaxYawRate, dt);
            float step = Mathf.DeltaAngle(yaw, next);

            Assert.That(step, Is.GreaterThan(0f), "must move forward through 360 toward 1");
            Assert.That(step, Is.LessThan(1f), "must not take the -358 degree long path");

            for (int i = 0; i < 240; i++)
            {
                next = CameraOrbitMath.DampedYaw(next, 1f, ref velocity,
                    CameraOrbitMath.DefaultYawSmoothTime, CameraOrbitMath.DefaultMaxYawRate, dt);
            }
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(next, 1f)), Is.LessThan(0.1f));
        }

        [Test]
        public void DampedYaw_WithZeroSmoothTime_SnapsToWrappedTarget()
        {
            float velocity = 10f;
            float snapped = CameraOrbitMath.DampedYaw(350f, 10f, ref velocity, 0f, 150f, 1f / 60f);
            Assert.That(snapped, Is.EqualTo(10f).Within(Tolerance));
            Assert.That(velocity, Is.EqualTo(0f));
        }

        [Test]
        public void ChaseHeadingTarget_StoppedOrReversing_KeepsChassisYaw()
        {
            const float carYaw = 30f;
            // Stopped.
            Assert.That(CameraOrbitMath.ChaseHeadingTarget(carYaw, Vector3.zero, 4f, 16f, 0.5f), Is.EqualTo(carYaw).Within(Tolerance));
            // Rolling forward slower than the low-speed threshold.
            Vector3 forward = Quaternion.Euler(0f, carYaw, 0f) * Vector3.forward;
            Assert.That(CameraOrbitMath.ChaseHeadingTarget(carYaw, forward * 2f, 4f, 16f, 0.5f), Is.EqualTo(carYaw).Within(Tolerance));
            // Reversing at speed must not flip the camera around toward the velocity direction.
            Assert.That(CameraOrbitMath.ChaseHeadingTarget(carYaw, -forward * 12f, 4f, 16f, 0.5f), Is.EqualTo(carYaw).Within(Tolerance));
            // Forward aligned: velocity direction equals chassis yaw anyway.
            Assert.That(CameraOrbitMath.ChaseHeadingTarget(carYaw, forward * 16f, 4f, 16f, 0.5f), Is.EqualTo(carYaw).Within(Tolerance));
        }

        [Test]
        public void ChaseHeadingTarget_AtSpeed_BlendsTowardVelocityDirection()
        {
            // Car faces +Z (yaw 0), sliding sideways toward +X (velocity yaw 90) at full speed.
            Vector3 velocity = new Vector3(16f, 0f, 0f);
            float full = CameraOrbitMath.ChaseHeadingTarget(0f, velocity, 4f, 16f, 0.5f);
            Assert.That(full, Is.EqualTo(45f).Within(Tolerance), "half blend toward 90 degrees at full speed");

            // Halfway between low and full speed -> half weight -> 22.5 degrees.
            float half = CameraOrbitMath.ChaseHeadingTarget(0f, velocity * 0.625f, 4f, 16f, 0.5f);
            Assert.That(half, Is.EqualTo(22.5f).Within(Tolerance));

            // Zero blend keeps the chassis yaw.
            Assert.That(CameraOrbitMath.ChaseHeadingTarget(0f, velocity, 4f, 16f, 0f), Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void SpeedFov_MapsSpeedToBoostAndClampsAtFullSpeed()
        {
            Assert.That(CameraOrbitMath.SpeedFovBoost(0f, 25f, 5f), Is.EqualTo(0f));
            Assert.That(CameraOrbitMath.SpeedFovBoost(12.5f, 25f, 5f), Is.EqualTo(2.5f).Within(Tolerance));
            Assert.That(CameraOrbitMath.SpeedFovBoost(25f, 25f, 5f), Is.EqualTo(5f).Within(Tolerance));
            Assert.That(CameraOrbitMath.SpeedFovBoost(50f, 25f, 5f), Is.EqualTo(5f).Within(Tolerance), "clamps at full speed");
            Assert.That(CameraOrbitMath.SpeedFovBoost(-3f, 25f, 5f), Is.EqualTo(0f));
            Assert.That(CameraOrbitMath.SpeedFovBoost(float.NaN, 25f, 5f), Is.EqualTo(0f));
            Assert.That(CameraOrbitMath.SpeedFov(60f, 25f, 25f, 5f), Is.EqualTo(65f).Within(Tolerance));
            Assert.That(CameraOrbitMath.SpeedFov(60f, 0f, 25f, 5f), Is.EqualTo(60f).Within(Tolerance));
        }

        [Test]
        public void DistanceForSpeed_AddsModestPullBackAtSpeedAndClamps()
        {
            Assert.That(CameraOrbitMath.DistanceForSpeed(6f, 0f, 25f, 1f), Is.EqualTo(6f).Within(Tolerance));
            Assert.That(CameraOrbitMath.DistanceForSpeed(6f, 12.5f, 25f, 1f), Is.EqualTo(6.5f).Within(Tolerance));
            Assert.That(CameraOrbitMath.DistanceForSpeed(6f, 25f, 25f, 1f), Is.EqualTo(7f).Within(Tolerance));
            Assert.That(CameraOrbitMath.DistanceForSpeed(6f, 99f, 25f, 1f), Is.EqualTo(7f).Within(Tolerance));
            Assert.That(CameraOrbitMath.DistanceForSpeed(6f, 25f, 25f, 0f), Is.EqualTo(6f).Within(Tolerance));
        }
    }
}
