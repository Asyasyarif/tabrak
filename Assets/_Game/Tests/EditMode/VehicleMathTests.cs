using NUnit.Framework;
using RoadCombat.Vehicles;
using UnityEngine;

namespace RoadCombat.Tests.EditMode
{
    public class VehicleMathTests
    {
        [Test]
        public void DriftRequiresGroundSpeedSteeringAndBrakeAndReleasesSmoothly()
        {
            float Step(float amount, float speed = 12f, float steer = -0.8f, float brake = 1f, bool ground = true)
                => RaycastVehicle.StepDrift(amount, speed, steer, brake, ground, 8f, 0.36f, 0.06f);
            Assert.That(Step(0f, speed: 5f), Is.Zero);
            Assert.That(Step(0f, steer: 0f), Is.Zero);
            Assert.That(Step(0f, brake: 0f), Is.Zero);
            Assert.That(Step(0f, ground: false), Is.Zero);
            float amount = Step(Step(0f));
            Assert.That(amount, Is.EqualTo(1f).Within(0.001f));
            Assert.That(Step(amount, brake: 0f), Is.InRange(0.8f, 0.9f));
            for (int i = 0; i < 7; i++) amount = Step(amount, brake: 0f);
            Assert.That(amount, Is.Zero);
        }

        [Test]
        public void ProfileRejectsNonFiniteForcesAndMissingCurves()
        {
            var profile = ScriptableObject.CreateInstance<VehicleHandlingProfile>();
            try
            {
                Assert.That(profile.IsValid(), Is.True);
                profile.engineForcePerWheel = float.NaN;
                Assert.That(profile.IsValid(), Is.False);
                profile.engineForcePerWheel = 2400f;
                profile.steering = null;
                Assert.That(profile.IsValid(), Is.False);
            }
            finally { Object.DestroyImmediate(profile); }
        }

        // --- ComputeSpringForce ---

        [Test]
        public void ComputeSpringForce_WhenCompressedAtRest_ReturnsStiffnessTimesCompression()
        {
            // k * x = 35000 * 0.1 = 3500
            float force = SuspensionMath.ComputeSpringForce(0.1f, 35000f, 4000f, 0f, 20000f);

            Assert.That(force, Is.EqualTo(3500f).Within(0.001f));
        }

        [Test]
        public void ComputeSpringForce_WhenBodyMovesTowardGround_AddsDamping()
        {
            // k * x - c * v = 3500 - 4000 * (-0.5) = 5500
            float force = SuspensionMath.ComputeSpringForce(0.1f, 35000f, 4000f, -0.5f, 20000f);

            Assert.That(force, Is.EqualTo(5500f).Within(0.001f));
        }

        [Test]
        public void ComputeSpringForce_WhenBodyExtendsAway_SubtractsDamping()
        {
            // 3500 - 4000 * 0.5 = 1500
            float force = SuspensionMath.ComputeSpringForce(0.1f, 35000f, 4000f, 0.5f, 20000f);

            Assert.That(force, Is.EqualTo(1500f).Within(0.001f));
        }

        [Test]
        public void ComputeSpringForce_WhenZeroCompressionAtRest_ReturnsZero()
        {
            Assert.That(SuspensionMath.ComputeSpringForce(0f, 35000f, 4000f, 0f, 20000f), Is.EqualTo(0f));
        }

        [Test]
        public void ComputeSpringForce_WhenZeroCompressionAndExtending_ReturnsZero()
        {
            Assert.That(SuspensionMath.ComputeSpringForce(0f, 35000f, 4000f, 1f, 20000f), Is.EqualTo(0f));
        }

        [Test]
        public void ComputeSpringForce_WhenDampingExceedsSpringForce_NeverPullsGround()
        {
            // k * x = 1750, -c * v = -8000 -> negative force must clamp to 0
            float force = SuspensionMath.ComputeSpringForce(0.05f, 35000f, 4000f, 2f, 20000f);

            Assert.That(force, Is.EqualTo(0f));
        }

        [Test]
        public void ComputeSpringForce_WhenOverMaxForce_ClampsToMaxForce()
        {
            // k * x = 35000 would exceed the 20000 cap
            float force = SuspensionMath.ComputeSpringForce(1f, 35000f, 4000f, 0f, 20000f);

            Assert.That(force, Is.EqualTo(20000f));
        }

        [Test]
        public void ComputeSpringForce_WhenCompressionNegative_ReturnsZero()
        {
            Assert.That(SuspensionMath.ComputeSpringForce(-0.1f, 35000f, 4000f, 0f, 20000f), Is.EqualTo(0f));
        }

        [Test]
        public void ComputeSpringForce_WhenInputsAreNaN_ReturnsZero()
        {
            Assert.That(SuspensionMath.ComputeSpringForce(float.NaN, 35000f, 4000f, 0f, 20000f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.ComputeSpringForce(0.1f, float.NaN, 4000f, 0f, 20000f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.ComputeSpringForce(0.1f, 35000f, float.NaN, 0f, 20000f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.ComputeSpringForce(0.1f, 35000f, 4000f, float.NaN, 20000f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.ComputeSpringForce(0.1f, 35000f, 4000f, 0f, float.NaN), Is.EqualTo(0f));
        }

        [Test]
        public void ComputeSpringForce_WhenInputsAreInfinite_ReturnsZero()
        {
            Assert.That(SuspensionMath.ComputeSpringForce(float.PositiveInfinity, 35000f, 4000f, 0f, 20000f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.ComputeSpringForce(0.1f, float.PositiveInfinity, 4000f, 0f, 20000f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.ComputeSpringForce(0.1f, 35000f, 4000f, float.NegativeInfinity, 20000f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.ComputeSpringForce(0.1f, 35000f, 4000f, 0f, float.PositiveInfinity), Is.EqualTo(0f));
        }

        // --- ClampLateralForce ---

        [Test]
        public void ClampLateralForce_WhenWithinGrip_ReturnsUnchanged()
        {
            // limit = 5000 * 1.4 = 7000
            Assert.That(SuspensionMath.ClampLateralForce(1000f, 5000f, 1.4f), Is.EqualTo(1000f));
        }

        [Test]
        public void ClampLateralForce_WhenAboveGrip_ClampsToNormalLoadTimesGrip()
        {
            // limit = 5000 * 1.4 = 7000
            Assert.That(SuspensionMath.ClampLateralForce(10000f, 5000f, 1.4f), Is.EqualTo(7000f).Within(0.001f));
        }

        [Test]
        public void ClampLateralForce_WhenNegativeAboveGrip_ClampsToNegativeLimit()
        {
            Assert.That(SuspensionMath.ClampLateralForce(-10000f, 5000f, 1.4f), Is.EqualTo(-7000f).Within(0.001f));
        }

        [Test]
        public void ClampLateralForce_WhenNormalLoadZero_ReturnsZero()
        {
            Assert.That(SuspensionMath.ClampLateralForce(1000f, 0f, 1.4f), Is.EqualTo(0f));
        }

        [Test]
        public void ClampLateralForce_WhenInputsInvalid_ReturnsZero()
        {
            Assert.That(SuspensionMath.ClampLateralForce(float.NaN, 5000f, 1.4f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.ClampLateralForce(1000f, float.PositiveInfinity, 1.4f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.ClampLateralForce(1000f, 5000f, float.NaN), Is.EqualTo(0f));
        }

        // --- CombinedTractionScale ---

        [Test]
        public void CombinedTractionScale_WhenWithinTraction_ReturnsOne()
        {
            // magnitude = sqrt(3000^2 + 4000^2) = 5000 <= 6000
            Assert.That(SuspensionMath.CombinedTractionScale(3000f, 4000f, 6000f), Is.EqualTo(1f));
        }

        [Test]
        public void CombinedTractionScale_WhenOverTraction_ScalesToMaxOverMagnitude()
        {
            // magnitude = 5000, max = 2500 -> scale = 0.5
            Assert.That(SuspensionMath.CombinedTractionScale(3000f, 4000f, 2500f), Is.EqualTo(0.5f).Within(0.0001f));
        }

        [Test]
        public void CombinedTractionScale_WhenForcesZero_ReturnsOne()
        {
            Assert.That(SuspensionMath.CombinedTractionScale(0f, 0f, 0f), Is.EqualTo(1f));
        }

        [Test]
        public void CombinedTractionScale_WhenTractionZeroWithForce_ReturnsZero()
        {
            Assert.That(SuspensionMath.CombinedTractionScale(1000f, 0f, 0f), Is.EqualTo(0f));
        }

        [Test]
        public void CombinedTractionScale_WhenInputsInvalid_ReturnsZero()
        {
            Assert.That(SuspensionMath.CombinedTractionScale(float.NaN, 0f, 5000f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.CombinedTractionScale(1000f, float.PositiveInfinity, 5000f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.CombinedTractionScale(1000f, 0f, float.NaN), Is.EqualTo(0f));
        }

        // --- SpeedSteerFactor ---

        [Test]
        public void SpeedSteerFactor_WhenStopped_ReturnsFullSteer()
        {
            Assert.That(SuspensionMath.SpeedSteerFactor(0f, 27.78f), Is.EqualTo(1f).Within(0.0001f));
        }

        [Test]
        public void SpeedSteerFactor_WhenAtMaxSpeed_ReturnsMinFactor()
        {
            Assert.That(SuspensionMath.SpeedSteerFactor(20f, 20f), Is.EqualTo(0.35f).Within(0.0001f));
        }

        [Test]
        public void SpeedSteerFactor_WhenAboveMaxSpeed_ClampsToMinFactor()
        {
            Assert.That(SuspensionMath.SpeedSteerFactor(40f, 20f), Is.EqualTo(0.35f).Within(0.0001f));
        }

        [Test]
        public void SpeedSteerFactor_WhenHalfMaxSpeed_LerpsTowardMinFactor()
        {
            // Lerp(1, 0.35, 0.5) = 0.675
            Assert.That(SuspensionMath.SpeedSteerFactor(10f, 20f), Is.EqualTo(0.675f).Within(0.0001f));
        }

        [Test]
        public void SpeedSteerFactor_WhenSpeedNegative_UsesMagnitude()
        {
            Assert.That(SuspensionMath.SpeedSteerFactor(-10f, 20f), Is.EqualTo(0.675f).Within(0.0001f));
        }

        [Test]
        public void SpeedSteerFactor_WhenCustomMinFactor_RespectsBound()
        {
            Assert.That(SuspensionMath.SpeedSteerFactor(20f, 20f, 0.5f), Is.EqualTo(0.5f).Within(0.0001f));
        }

        [Test]
        public void SpeedSteerFactor_WhenInputsInvalid_ReturnsFullSteer()
        {
            Assert.That(SuspensionMath.SpeedSteerFactor(float.NaN, 20f), Is.EqualTo(1f));
            Assert.That(SuspensionMath.SpeedSteerFactor(10f, 0f), Is.EqualTo(1f));
        }

        // --- SlipLateralForce ---

        [Test]
        public void SlipLateralForce_WhenSmallSlip_IsProgressiveFractionOfGrip()
        {
            // atan(1/20) = 2.86 deg; peak 7 deg -> 0.409 of grip 3000 = 1227, below cancel 9000.
            float force = SuspensionMath.SlipLateralForce(1f, 20f, -9000f, 3000f, 7f, 0.8f);
            Assert.That(force, Is.EqualTo(-3000f * 2.862f / 7f).Within(5f));
        }

        [Test]
        public void SlipLateralForce_AtPeak_ReturnsFullGripOpposingSlip()
        {
            float lat = 20f * Mathf.Tan(7f * Mathf.Deg2Rad);
            float force = SuspensionMath.SlipLateralForce(-lat, 20f, 50000f, 3000f, 7f, 0.8f);
            Assert.That(force, Is.EqualTo(3000f).Within(1f));
        }

        [Test]
        public void SlipLateralForce_WhenSlidingFarPastPeak_FallsToSlideFraction()
        {
            float force = SuspensionMath.SlipLateralForce(10f, 1f, -90000f, 3000f, 7f, 0.8f);
            Assert.That(force, Is.EqualTo(-2400f).Within(1f));
        }

        [Test]
        public void SlipLateralForce_NeverExceedsOneStepCancelForce()
        {
            float force = SuspensionMath.SlipLateralForce(0.05f, 0.01f, -150f, 3000f, 7f, 0.8f);
            Assert.That(force, Is.EqualTo(-150f).Within(0.001f));
        }

        [Test]
        public void SlipLateralForce_WhenInvalid_ReturnsZero()
        {
            Assert.That(SuspensionMath.SlipLateralForce(float.NaN, 1f, -10f, 3000f, 7f, 0.8f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.SlipLateralForce(1f, 1f, -10f, 0f, 7f, 0.8f), Is.EqualTo(0f));
        }

        // --- GripLimitedSteerAngle ---

        [Test]
        public void GripLimitedSteerAngle_AtWalkingPace_ReturnsFullLock()
        {
            Assert.That(SuspensionMath.GripLimitedSteerAngle(0.2f, 2.7f, 9f, 32f, 6f), Is.EqualTo(32f));
            Assert.That(SuspensionMath.GripLimitedSteerAngle(4f, 2.7f, 9f, 32f, 6f), Is.EqualTo(32f));
        }

        [Test]
        public void GripLimitedSteerAngle_AtSpeed_IsKinematicAnglePlusAllowance()
        {
            // atan(2.7 * 9 / 400) = 3.476 deg + 6 = 9.476
            Assert.That(SuspensionMath.GripLimitedSteerAngle(-20f, 2.7f, 9f, 32f, 6f), Is.EqualTo(9.476f).Within(0.01f));
        }

        [Test]
        public void GripLimitedSteerAngle_DecreasesWithSpeed()
        {
            float slow = SuspensionMath.GripLimitedSteerAngle(10f, 2.7f, 9f, 32f, 6f);
            float fast = SuspensionMath.GripLimitedSteerAngle(25f, 2.7f, 9f, 32f, 6f);
            Assert.That(fast, Is.LessThan(slow));
            Assert.That(fast, Is.GreaterThan(6f));
        }

        [Test]
        public void GripLimitedSteerAngle_WhenInvalid_ReturnsMaxLock()
        {
            Assert.That(SuspensionMath.GripLimitedSteerAngle(float.NaN, 2.7f, 9f, 32f, 6f), Is.EqualTo(32f));
            Assert.That(SuspensionMath.GripLimitedSteerAngle(20f, 0f, 9f, 32f, 6f), Is.EqualTo(32f));
        }

        // --- AirStabilizeAcceleration ---

        [Test]
        public void AirStabilize_WhenUprightAndStill_ReturnsZero()
        {
            Vector3 a = SuspensionMath.AirStabilizeAcceleration(Vector3.up, Vector3.zero, 8f, 3.5f, 12f);
            Assert.That(a.magnitude, Is.LessThan(1e-5f));
        }

        [Test]
        public void AirStabilize_DampsPitchRollButNotYaw()
        {
            Vector3 a = SuspensionMath.AirStabilizeAcceleration(Vector3.up, new Vector3(1f, 2f, 0f), 0f, 3f, 100f);
            Assert.That(a.x, Is.EqualTo(-3f).Within(1e-4f));
            Assert.That(a.y, Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void AirStabilize_WhenTilted_RotatesUpTowardWorldUp()
        {
            Vector3 tiltedUp = Quaternion.Euler(0f, 0f, 30f) * Vector3.up; // rolled left
            Vector3 a = SuspensionMath.AirStabilizeAcceleration(tiltedUp, Vector3.zero, 8f, 3.5f, 12f);
            // Applying the acceleration about its axis must reduce the tilt angle.
            Vector3 after = Quaternion.AngleAxis(a.magnitude * Mathf.Rad2Deg * 0.01f, a.normalized) * tiltedUp;
            Assert.That(Vector3.Angle(after, Vector3.up), Is.LessThan(30f));
        }

        [Test]
        public void AirStabilize_IsCappedAndSafe()
        {
            Vector3 a = SuspensionMath.AirStabilizeAcceleration(Vector3.right, new Vector3(50f, 0f, 50f), 8f, 3.5f, 12f);
            Assert.That(a.magnitude, Is.LessThanOrEqualTo(12.0001f));
            Assert.That(SuspensionMath.AirStabilizeAcceleration(Vector3.up, new Vector3(float.NaN, 0f, 0f), 8f, 3.5f, 12f), Is.EqualTo(Vector3.zero));
        }

        // --- CoastLongitudinalForce ---

        [Test]
        public void CoastLongitudinalForce_StaticHold_CancelsVelocityUpToGripLimit()
        {
            // 0.5 m/s * 300 kg / (1/30 s) = 4500 N, within 5000 N grip.
            float force = SuspensionMath.CoastLongitudinalForce(0.5f, 300f, 1f / 30f, 0f, true, 5000f);
            Assert.That(force, Is.EqualTo(-4500f).Within(0.01f));

            // Backward creep is cancelled symmetrically.
            float backward = SuspensionMath.CoastLongitudinalForce(-0.5f, 300f, 1f / 30f, 0f, true, 5000f);
            Assert.That(backward, Is.EqualTo(4500f).Within(0.01f));
        }

        [Test]
        public void CoastLongitudinalForce_StaticHold_IsClampedByGripLimit()
        {
            // 0.75 m/s needs 6750 N but only 5000 N of grip is available: clamp, do not hold a
            // slope steeper than the tyres can.
            float force = SuspensionMath.CoastLongitudinalForce(0.75f, 300f, 1f / 30f, 0f, true, 5000f);
            Assert.That(force, Is.EqualTo(-5000f).Within(0.01f));
            Assert.That(SuspensionMath.CoastLongitudinalForce(0.75f, 300f, 1f / 30f, 0f, true, 0f), Is.EqualTo(0f));
        }

        [Test]
        public void CoastLongitudinalForce_Coasting_AppliesRollingResistanceWithoutReversing()
        {
            // At speed: constant drag of 750 N opposing forward motion.
            float force = SuspensionMath.CoastLongitudinalForce(10f, 300f, 1f / 30f, 750f, false, 5000f);
            Assert.That(force, Is.EqualTo(-750f).Within(0.01f));

            // Very slow: drag never exceeds the force that stops the wheel in one step.
            float slow = SuspensionMath.CoastLongitudinalForce(0.01f, 300f, 1f / 30f, 750f, false, 5000f);
            Assert.That(slow, Is.EqualTo(-90f).Within(0.01f));

            // Rolling resistance is also capped by grip.
            float lowGrip = SuspensionMath.CoastLongitudinalForce(10f, 300f, 1f / 30f, 750f, false, 300f);
            Assert.That(lowGrip, Is.EqualTo(-300f).Within(0.01f));
        }

        [Test]
        public void CoastLongitudinalForce_WhenInvalidOrDegenerate_ReturnsZero()
        {
            Assert.That(SuspensionMath.CoastLongitudinalForce(0f, 300f, 1f / 30f, 750f, true, 5000f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.CoastLongitudinalForce(float.NaN, 300f, 1f / 30f, 750f, true, 5000f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.CoastLongitudinalForce(1f, 0f, 1f / 30f, 750f, true, 5000f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.CoastLongitudinalForce(1f, 300f, 0f, 750f, true, 5000f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.CoastLongitudinalForce(1f, 300f, 1f / 30f, 750f, false, float.NaN), Is.EqualTo(0f));
        }

        // --- Round 7: asymmetric damping, progressive bump stop, air gravity, landing grip (plan §8.6) ---

        [Test]
        public void DampingCoefficient_WhenCompressing_UsesBumpDamper_WhenExtending_UsesReboundDamper()
        {
            Assert.That(SuspensionMath.DampingCoefficient(-0.5f, 6000f, 2400f), Is.EqualTo(6000f));
            Assert.That(SuspensionMath.DampingCoefficient(0.5f, 6000f, 2400f), Is.EqualTo(2400f));
            Assert.That(SuspensionMath.DampingCoefficient(float.NaN, 6000f, 2400f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.DampingCoefficient(-0.5f, -1f, 2400f), Is.EqualTo(0f));
        }

        [Test]
        public void BumpStopForce_IsZeroBelowTheZoneAndQuadraticInsideIt()
        {
            // rest 0.48, zone 20% -> zone starts at 0.384 with width 0.096.
            Assert.That(SuspensionMath.BumpStopForce(0f, 0.48f, 0.2f, 250000f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.BumpStopForce(0.3839f, 0.48f, 0.2f, 250000f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.BumpStopForce(0.384f, 0.48f, 0.2f, 250000f), Is.EqualTo(0f));

            // Halfway into the zone (t = 0.5): k * t^2 * zoneWidth = 250000 * 0.25 * 0.096 = 6000.
            Assert.That(SuspensionMath.BumpStopForce(0.432f, 0.48f, 0.2f, 250000f), Is.EqualTo(6000f).Within(0.01f));
            // Full travel (t = 1): k * zoneWidth = 24000.
            Assert.That(SuspensionMath.BumpStopForce(0.48f, 0.48f, 0.2f, 250000f), Is.EqualTo(24000f).Within(0.01f));

            // Continuous and monotonic across the zone entry and the whole travel.
            float previous = 0f;
            for (float compression = 0f; compression <= 0.48f; compression += 0.002f)
            {
                float force = SuspensionMath.BumpStopForce(compression, 0.48f, 0.2f, 250000f);
                Assert.That(force, Is.GreaterThanOrEqualTo(previous - 1e-4f), "bump stop must not decrease at " + compression);
                Assert.That(force - previous, Is.LessThan(1200f), "bump stop must not jump at " + compression);
                previous = force;
            }
        }

        [Test]
        public void BumpStopForce_WhenInvalid_ReturnsZero()
        {
            Assert.That(SuspensionMath.BumpStopForce(float.NaN, 0.48f, 0.2f, 250000f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.BumpStopForce(0.45f, 0f, 0.2f, 250000f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.BumpStopForce(0.45f, 0.48f, 0.2f, 0f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.BumpStopForce(0.45f, 0.48f, 0f, 250000f), Is.EqualTo(0f));
        }

        [Test]
        public void ComputeProgressiveSpringForce_OutsideTheBumpZone_UsesAsymmetricDamping()
        {
            // k*x = 26000 * 0.2 = 5200; at rest the damping term is zero.
            Assert.That(
                SuspensionMath.ComputeProgressiveSpringForce(0.2f, 0.48f, 26000f, 6000f, 2400f, 0f, 0.2f, 250000f, 90000f),
                Is.EqualTo(5200f).Within(0.001f));

            // Compressing (v = -0.5) uses the 6000 bump damper: 5200 + 3000 = 8200.
            Assert.That(
                SuspensionMath.ComputeProgressiveSpringForce(0.2f, 0.48f, 26000f, 6000f, 2400f, -0.5f, 0.2f, 250000f, 90000f),
                Is.EqualTo(8200f).Within(0.001f));

            // Extending (v = +0.5) uses the 2400 rebound damper: 5200 - 1200 = 4000, firmer bump than rebound.
            Assert.That(
                SuspensionMath.ComputeProgressiveSpringForce(0.2f, 0.48f, 26000f, 6000f, 2400f, 0.5f, 0.2f, 250000f, 90000f),
                Is.EqualTo(4000f).Within(0.001f));
        }

        [Test]
        public void ComputeProgressiveSpringForce_InTheBumpZone_AddsProgressiveStopAndClampsToSafetyCap()
        {
            // Full travel, v = 0: 26000 * 0.48 + 24000 = 36480.
            Assert.That(
                SuspensionMath.ComputeProgressiveSpringForce(0.48f, 0.48f, 26000f, 6000f, 2400f, 0f, 0.2f, 250000f, 90000f),
                Is.EqualTo(36480f).Within(0.01f));

            // Safety cap still clamps the total.
            Assert.That(
                SuspensionMath.ComputeProgressiveSpringForce(0.48f, 0.48f, 26000f, 6000f, 2400f, 0f, 0.2f, 250000f, 20000f),
                Is.EqualTo(20000f));
        }

        [Test]
        public void ComputeProgressiveSpringForce_BumpZoneDamper_AddsOnlyCompressionDampingInsideTheZone()
        {
            // restLength 0.48, zone 0.45 -> zoneWidth 0.216, the stop zone starts at 0.264 m.
            // 0.3504 is 40% into the zone (t = 0.4). Compressing at v = -1:
            // k*x + (bump 1800 + 50000 * 0.4) * 1 + stop 250000 * 0.16 * 0.216.
            float spring = 26000f * 0.3504f;
            float stop = 250000f * 0.4f * 0.4f * 0.216f;
            float atZone = SuspensionMath.ComputeProgressiveSpringForce(
                0.3504f, 0.48f, 26000f, 1800f, 1300f, -1f, 0.45f, 250000f, 250000f, 50000f);
            Assert.That(atZone, Is.EqualTo(spring + 1800f + 50000f * 0.4f + stop).Within(0.05f));

            // Outside the zone (compression 0.2) the zone damper is inactive.
            float outside = SuspensionMath.ComputeProgressiveSpringForce(
                0.2f, 0.48f, 26000f, 1800f, 1300f, -1f, 0.45f, 250000f, 250000f, 50000f);
            Assert.That(outside, Is.EqualTo(26000f * 0.2f + 1800f).Within(0.001f));
            float outsideZero = SuspensionMath.ComputeProgressiveSpringForce(
                0.2f, 0.48f, 26000f, 1800f, 1300f, -1f, 0.45f, 250000f, 250000f, 0f);
            Assert.That(outside, Is.EqualTo(outsideZero).Within(0.001f));

            // Extending (v = +1) inside the zone never uses the zone damper: rebound damper only.
            float rebound = SuspensionMath.ComputeProgressiveSpringForce(
                0.4f, 0.48f, 26000f, 1800f, 1300f, 1f, 0.45f, 250000f, 250000f, 50000f);
            float reboundWithout = SuspensionMath.ComputeProgressiveSpringForce(
                0.4f, 0.48f, 26000f, 1800f, 1300f, 1f, 0.45f, 250000f, 250000f, 0f);
            Assert.That(rebound, Is.EqualTo(reboundWithout).Within(0.001f));

            // The zone damper still respects the safety cap.
            float capped = SuspensionMath.ComputeProgressiveSpringForce(
                0.4f, 0.48f, 26000f, 1800f, 1300f, -10f, 0.45f, 250000f, 250000f, 50000f);
            Assert.That(capped, Is.EqualTo(250000f));
        }

        [Test]
        public void ComputeProgressiveSpringForce_NeverPullsAndRejectsInvalidInput()
        {
            // Extending fast at tiny compression: k*x - c*v < 0 must clamp to 0, not pull the ground.
            Assert.That(
                SuspensionMath.ComputeProgressiveSpringForce(0.01f, 0.48f, 26000f, 6000f, 2400f, 1f, 0.2f, 250000f, 90000f),
                Is.EqualTo(0f));
            Assert.That(
                SuspensionMath.ComputeProgressiveSpringForce(0f, 0.48f, 26000f, 6000f, 2400f, 0f, 0.2f, 250000f, 90000f),
                Is.EqualTo(0f));
            Assert.That(
                SuspensionMath.ComputeProgressiveSpringForce(float.NaN, 0.48f, 26000f, 6000f, 2400f, 0f, 0.2f, 250000f, 90000f),
                Is.EqualTo(0f));
            Assert.That(
                SuspensionMath.ComputeProgressiveSpringForce(0.2f, 0.48f, 26000f, 6000f, 2400f, float.PositiveInfinity, 0.2f, 250000f, 90000f),
                Is.EqualTo(0f));
        }

        [Test]
        public void AirGravityMultiplier_SelectsRiseAndFallWithAContinuousApexBlend()
        {
            Assert.That(SuspensionMath.AirGravityMultiplier(5f, 1.2f, 1.6f, 0.75f), Is.EqualTo(1.2f).Within(1e-4f));
            Assert.That(SuspensionMath.AirGravityMultiplier(-5f, 1.2f, 1.6f, 0.75f), Is.EqualTo(1.6f).Within(1e-4f));
            Assert.That(SuspensionMath.AirGravityMultiplier(0.75f, 1.2f, 1.6f, 0.75f), Is.EqualTo(1.2f).Within(1e-4f));
            Assert.That(SuspensionMath.AirGravityMultiplier(-0.75f, 1.2f, 1.6f, 0.75f), Is.EqualTo(1.6f).Within(1e-4f));
            // At the apex the blend sits in the middle with no step across zero.
            Assert.That(SuspensionMath.AirGravityMultiplier(0f, 1.2f, 1.6f, 0.75f), Is.EqualTo(1.4f).Within(1e-4f));
            float below = SuspensionMath.AirGravityMultiplier(-0.001f, 1.2f, 1.6f, 0.75f);
            float above = SuspensionMath.AirGravityMultiplier(0.001f, 1.2f, 1.6f, 0.75f);
            Assert.That(Mathf.Abs(above - below), Is.LessThan(0.001f));
            Assert.That(SuspensionMath.AirGravityMultiplier(float.NaN, 1.2f, 1.6f, 0.75f), Is.EqualTo(1f));
        }

        [Test]
        public void AirGravityAcceleration_AddsTheMultiplierExtraOnTopOfGravity()
        {
            const float g = 10f;
            // Rising: -(1.2 - 1) * 10 = -2 (extra downward acceleration along world up).
            float rising = SuspensionMath.AirGravityAcceleration(5f, g, 1.2f, 1.6f, 0.75f, 22f, 4f, 1f / 30f);
            Assert.That(rising, Is.EqualTo(-2f).Within(1e-4f));

            // Falling: -(1.6 - 1) * 10 = -6.
            float falling = SuspensionMath.AirGravityAcceleration(-5f, g, 1.2f, 1.6f, 0.75f, 22f, 4f, 1f / 30f);
            Assert.That(falling, Is.EqualTo(-6f).Within(1e-4f));

            // A rise multiplier below 1 never removes gravity.
            Assert.That(SuspensionMath.AirGravityAcceleration(5f, g, 0.8f, 1.6f, 0.75f, 22f, 4f, 1f / 30f), Is.EqualTo(0f));
        }

        [Test]
        public void AirGravityAcceleration_SoftensNearTheFallCapAndHoldsTheTerminalSpeed()
        {
            const float g = 10f;
            const float dt = 1f / 30f;
            // 20 m/s with cap 22 and a 4 m/s soft zone: extra fades to half -> -3.
            float nearCap = SuspensionMath.AirGravityAcceleration(-20f, g, 1.2f, 1.6f, 0.75f, 22f, 4f, dt);
            Assert.That(nearCap, Is.EqualTo(-3f).Within(1e-3f));

            // At the cap the extra is fully faded: no extra gravity at all.
            float atCap = SuspensionMath.AirGravityAcceleration(-22f, g, 1.2f, 1.6f, 0.75f, 22f, 4f, dt);
            Assert.That(atCap, Is.EqualTo(0f).Within(1e-2f));

            // Above the cap the result pushes upward to hold the terminal speed: (25 - 22) / dt = 90.
            float aboveCap = SuspensionMath.AirGravityAcceleration(-25f, g, 1.2f, 1.6f, 0.75f, 22f, 4f, dt);
            Assert.That(aboveCap, Is.EqualTo(90f).Within(0.01f));

            // The cap never touches rising bodies.
            float rising = SuspensionMath.AirGravityAcceleration(12f, g, 1.2f, 1.6f, 0.75f, 22f, 4f, dt);
            Assert.That(rising, Is.EqualTo(-2f).Within(1e-3f));

            Assert.That(SuspensionMath.AirGravityAcceleration(float.NaN, g, 1.2f, 1.6f, 0.75f, 22f, 4f, dt), Is.EqualTo(0f));
            Assert.That(SuspensionMath.AirGravityAcceleration(-5f, g, 1.2f, 1.6f, 0.75f, 22f, 4f, 0f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.AirGravityAcceleration(-5f, 0f, 1.2f, 1.6f, 0.75f, 22f, 4f, dt), Is.EqualTo(0f));
        }

        [Test]
        public void TouchdownGripScale_RampsFromStartFractionToOneAndStaysThere()
        {
            Assert.That(SuspensionMath.TouchdownGripScale(0f, 0.15f, 0.6f), Is.EqualTo(0.6f).Within(1e-4f));
            Assert.That(SuspensionMath.TouchdownGripScale(0.075f, 0.15f, 0.6f), Is.EqualTo(0.8f).Within(1e-4f));
            Assert.That(SuspensionMath.TouchdownGripScale(0.15f, 0.15f, 0.6f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(SuspensionMath.TouchdownGripScale(5f, 0.15f, 0.6f), Is.EqualTo(1f).Within(1e-4f));

            // Ramp disabled, clamped start, invalid input: full grip.
            Assert.That(SuspensionMath.TouchdownGripScale(0f, 0f, 0.6f), Is.EqualTo(1f));
            Assert.That(SuspensionMath.TouchdownGripScale(0f, 0.15f, 2f), Is.EqualTo(1f));
            Assert.That(SuspensionMath.TouchdownGripScale(float.NaN, 0.15f, 0.6f), Is.EqualTo(1f));

            // Monotonic over the ramp.
            float previous = 0f;
            for (float t = 0f; t <= 0.3f; t += 0.01f)
            {
                float scale = SuspensionMath.TouchdownGripScale(t, 0.15f, 0.6f);
                Assert.That(scale, Is.GreaterThanOrEqualTo(previous - 1e-5f));
                Assert.That(scale, Is.InRange(0.6f, 1f));
                previous = scale;
            }
        }

        [Test]
        public void AirStabilize_WithDeadband_IsDampingOnlyBelowTheDeadband()
        {
            Vector3 tilted = Quaternion.Euler(0f, 0f, 15f) * Vector3.up;
            Vector3 acceleration = SuspensionMath.AirStabilizeAcceleration(tilted, Vector3.zero, 4f, 0.5f, 12f, 30f, 20f);
            Assert.That(acceleration.magnitude, Is.LessThan(1e-5f), "no upright torque below the 30 deg deadband");

            // Damping still acts at low rate (0.5/s), pitch/roll only.
            Vector3 damped = SuspensionMath.AirStabilizeAcceleration(tilted, new Vector3(2f, 0f, 0f), 4f, 0.5f, 12f, 30f, 20f);
            Assert.That(damped.x, Is.EqualTo(-1f).Within(1e-3f));
            Assert.That(damped.y, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(damped.magnitude, Is.LessThan(1.01f), "damping-only assist must not add upright torque");
        }

        [Test]
        public void AirStabilize_WithDeadband_RampsUprightTorqueInAndStillCaps()
        {
            Vector3 full = SuspensionMath.AirStabilizeAcceleration(Quaternion.Euler(0f, 0f, 50f) * Vector3.up, Vector3.zero, 4f, 0.5f, 12f);
            // Beyond deadband + ramp (30 + 20 = 50 deg) the assist equals the old always-on strength.
            Vector3 atRampEnd = SuspensionMath.AirStabilizeAcceleration(Quaternion.Euler(0f, 0f, 50f) * Vector3.up, Vector3.zero, 4f, 0.5f, 12f, 30f, 20f);
            Assert.That(atRampEnd.magnitude, Is.EqualTo(full.magnitude).Within(1e-3f));

            // Halfway into the ramp (40 deg) the smoothstep factor is 0.5.
            Vector3 midway = SuspensionMath.AirStabilizeAcceleration(Quaternion.Euler(0f, 0f, 40f) * Vector3.up, Vector3.zero, 4f, 0.5f, 12f, 30f, 20f);
            Vector3 midwayFull = SuspensionMath.AirStabilizeAcceleration(Quaternion.Euler(0f, 0f, 40f) * Vector3.up, Vector3.zero, 4f, 0.5f, 12f);
            Assert.That(midway.magnitude, Is.GreaterThan(0f));
            Assert.That(midway.magnitude, Is.LessThan(midwayFull.magnitude));
            Assert.That(midway.magnitude / midwayFull.magnitude, Is.EqualTo(0.5f).Within(1e-3f));

            // Still capped by maxAcceleration even upside down and spinning.
            Vector3 extreme = SuspensionMath.AirStabilizeAcceleration(Vector3.down, new Vector3(50f, 0f, 50f), 4f, 0.5f, 12f, 30f, 20f);
            Assert.That(extreme.magnitude, Is.LessThanOrEqualTo(12.0001f));
        }

        [Test]
        public void AirStabilize_WithDeadband_SafetyDampingOnlyRampsInBeyondTheDeadband()
        {
            // Below the 30 deg deadband the safety damping is off: only 0.5/s damping -> -1 on x.
            Vector3 low = SuspensionMath.AirStabilizeAcceleration(
                Quaternion.Euler(0f, 0f, 15f) * Vector3.up, new Vector3(2f, 0f, 0f), 8f, 0.5f, 12f, 30f, 15f, 3f);
            Assert.That(low.x, Is.EqualTo(-1f).Within(1e-3f));

            // Beyond deadband + ramp (30 + 15 = 45 deg) the safety damping is fully on: 0.5 + 3 = 3.5/s -> -7 on x.
            Vector3 high = SuspensionMath.AirStabilizeAcceleration(
                Quaternion.Euler(0f, 0f, 60f) * Vector3.up, new Vector3(2f, 0f, 0f), 8f, 0.5f, 12f, 30f, 15f, 3f);
            Assert.That(high.x, Is.EqualTo(-7f).Within(1e-3f));
        }

        // --- Round 12: tyre relaxation (slip integration / force memory) ---

        [Test]
        public void RelaxationAlpha_ScalesWithContactSpeedAndClampsToUnit()
        {
            const float dt = 1f / 60f;
            float low = SuspensionMath.RelaxationAlpha(0.5f, dt, 0.3f, 0.5f);
            float high = SuspensionMath.RelaxationAlpha(10f, dt, 0.3f, 0.5f);
            Assert.That(low, Is.EqualTo((0.5f + 0.5f) * dt / 0.3f).Within(1e-5f));
            Assert.That(high, Is.EqualTo((10f + 0.5f) * dt / 0.3f).Within(1e-5f));
            Assert.That(high, Is.GreaterThan(low));

            // Zero contact speed still builds with minSpeed, and needs minSpeed > 0 to move at all.
            Assert.That(SuspensionMath.RelaxationAlpha(0f, dt, 0.3f, 0.5f),
                Is.EqualTo(0.5f * dt / 0.3f).Within(1e-5f));
            Assert.That(SuspensionMath.RelaxationAlpha(0f, dt, 0.3f, 0f), Is.EqualTo(0f));

            // Large dt clamps to 1 (no overshoot / NaN).
            Assert.That(SuspensionMath.RelaxationAlpha(1f, 10f, 0.3f, 0.5f), Is.EqualTo(1f));
            Assert.That(SuspensionMath.RelaxationAlpha(30f, dt, 0.3f, 0.5f), Is.EqualTo(1f));

            // Non-positive relaxation length disables relaxation (instant target).
            Assert.That(SuspensionMath.RelaxationAlpha(1f, dt, 0f, 0.5f), Is.EqualTo(1f));
            Assert.That(SuspensionMath.RelaxationAlpha(1f, dt, -1f, 0.5f), Is.EqualTo(1f));

            // Zero/invalid dt freezes (0); non-finite input is guarded.
            Assert.That(SuspensionMath.RelaxationAlpha(1f, 0f, 0.3f, 0.5f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.RelaxationAlpha(float.NaN, dt, 0.3f, 0.5f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.RelaxationAlpha(1f, float.PositiveInfinity, 0.3f, 0.5f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.RelaxationAlpha(1f, dt, float.NaN, 0.5f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.RelaxationAlpha(1f, dt, 0.3f, float.NegativeInfinity), Is.EqualTo(0f));
        }

        [Test]
        public void RelaxTyreForce_ConvergesTowardTargetWithoutOvershoot()
        {
            const float dt = 1f / 60f;
            const float target = 1000f;
            // 1 m/s with minSpeed 0.5 and L 0.3: alpha ~0.083 per step -> converges over ~1 s.
            float current = 0f;
            float previous = current;
            for (int i = 0; i < 400; i++)
            {
                current = SuspensionMath.RelaxTyreForce(current, target, 1f, dt, 0.3f, 0.5f);
                Assert.That(current, Is.GreaterThanOrEqualTo(previous - 1e-4f));
                Assert.That(current, Is.LessThanOrEqualTo(target + 1e-4f));
                previous = current;
            }
            Assert.That(current, Is.EqualTo(target).Within(0.01f));

            // Works toward a negative target symmetrically, never crossing it.
            float negative = SuspensionMath.RelaxTyreForce(0f, -500f, 1f, dt, 0.3f, 0.5f);
            Assert.That(negative, Is.LessThan(0f));
            Assert.That(negative, Is.GreaterThanOrEqualTo(-500f));

            // Huge dt / zero length snap straight to the target.
            Assert.That(SuspensionMath.RelaxTyreForce(100f, 300f, 5f, 10f, 0.3f, 0.5f), Is.EqualTo(300f));
            Assert.That(SuspensionMath.RelaxTyreForce(100f, 300f, 0f, dt, 0f, 0.5f), Is.EqualTo(300f));
        }

        [Test]
        public void RelaxTyreForce_HighSpeedConvergesFasterThanLowSpeed()
        {
            const float dt = 1f / 60f;
            float low = SuspensionMath.RelaxTyreForce(0f, 1000f, 0.2f, dt, 0.3f, 0.5f);
            float high = SuspensionMath.RelaxTyreForce(0f, 1000f, 10f, dt, 0.3f, 0.5f);
            Assert.That(high, Is.GreaterThan(low * 5f));

            // Shorter relaxation length also reaches the target faster.
            float shortLength = SuspensionMath.RelaxTyreForce(0f, 1000f, 1f, dt, 0.05f, 0.5f);
            float longLength = SuspensionMath.RelaxTyreForce(0f, 1000f, 1f, dt, 0.5f, 0.5f);
            Assert.That(shortLength, Is.GreaterThan(longLength));
        }

        [Test]
        public void RelaxTyreForce_WhenInvalid_ReturnsZero()
        {
            const float dt = 1f / 60f;
            Assert.That(SuspensionMath.RelaxTyreForce(float.NaN, 100f, 1f, dt, 0.3f, 0.5f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.RelaxTyreForce(0f, float.PositiveInfinity, 1f, dt, 0.3f, 0.5f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.RelaxTyreForce(0f, 100f, float.NaN, dt, 0.3f, 0.5f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.RelaxTyreForce(0f, 100f, 1f, float.NaN, 0.3f, 0.5f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.RelaxTyreForce(0f, 100f, 1f, dt, float.NaN, 0.5f), Is.EqualTo(0f));
            Assert.That(SuspensionMath.RelaxTyreForce(0f, 100f, 1f, dt, 0.3f, float.NaN), Is.EqualTo(0f));
        }

        [Test]
        public void CoastLongitudinalForce_StaticHold_WithGravityAlong_HoldsSlopeInsideGripAndSlidesBeyond()
        {
            const float dt = 1f / 60f;
            const float wheelMass = 300f;
            float uphillPuling = -9.81f * Mathf.Sin(10f * Mathf.Deg2Rad); // gravity acceleration along forward, facing uphill
            float hold = SuspensionMath.CoastLongitudinalForce(0f, wheelMass, dt, 0f, true, 5000f, uphillPuling);
            // -(0 + gAlong * dt) * m / dt = -gAlong * m = 511 N uphill; holds with zero velocity.
            Assert.That(hold, Is.EqualTo(-uphillPuling * wheelMass).Within(0.01f));
            Assert.That(hold, Is.GreaterThan(0f));

            // Facing downhill holds symmetrically.
            float downhill = SuspensionMath.CoastLongitudinalForce(0f, wheelMass, dt, 0f, true, 5000f, -uphillPuling);
            Assert.That(downhill, Is.EqualTo(uphillPuling * wheelMass).Within(0.01f));

            // Steep slope beyond grip: the hold is still clamped to the grip limit (car slides).
            float steep = -9.81f * Mathf.Sin(65f * Mathf.Deg2Rad);
            float clamped = SuspensionMath.CoastLongitudinalForce(0f, wheelMass, dt, 0f, true, 1000f, steep);
            Assert.That(clamped, Is.EqualTo(1000f).Within(0.001f));

            // Gravity compensation only acts in static hold, never on coasting rolling resistance.
            float coast = SuspensionMath.CoastLongitudinalForce(10f, wheelMass, dt, 750f, false, 5000f, uphillPuling);
            Assert.That(coast, Is.EqualTo(-750f).Within(0.01f));

            // Invalid gravity value is guarded.
            Assert.That(SuspensionMath.CoastLongitudinalForce(0f, wheelMass, dt, 0f, true, 5000f, float.NaN), Is.EqualTo(0f));
        }

        // --- Round 13: visual wheel hub smoothing (owner: wheels dropped off at level changes) ---

        [Test]
        public void VisualWheelLocalY_ExtensionTowardDroopIsRateLimited_AtAnyFrameRate()
        {
            const float droopSpeed = 2.5f;
            const float compressSpeed = 12f;
            const float dt = 1f / 60f;
            // One 60 Hz step extends at most droopSpeed * dt instead of snapping to the target.
            float oneStep = SuspensionMath.VisualWheelLocalY(0f, -0.48f, droopSpeed, compressSpeed, dt, -0.48f, 0.05f);
            Assert.That(oneStep, Is.EqualTo(-droopSpeed * dt).Within(1e-5f));
            // 60 Hz and 120 Hz cover the same distance in the same wall time (frame-rate independent).
            float sixty = 0f;
            for (int i = 0; i < 60; i++)
            {
                sixty = SuspensionMath.VisualWheelLocalY(sixty, -0.48f, droopSpeed, compressSpeed, 1f / 60f, -0.48f, 0.05f);
            }
            float oneTwenty = 0f;
            for (int i = 0; i < 120; i++)
            {
                oneTwenty = SuspensionMath.VisualWheelLocalY(oneTwenty, -0.48f, droopSpeed, compressSpeed, 1f / 120f, -0.48f, 0.05f);
            }
            Assert.That(sixty, Is.EqualTo(oneTwenty).Within(1e-4f));
            Assert.That(sixty, Is.EqualTo(-0.48f).Within(1e-4f)); // 0.48 m at 2.5 m/s = 0.192 s
        }

        [Test]
        public void VisualWheelLocalY_CompressionIsQuick_AndClampedToFenderAndDroop()
        {
            const float dt = 1f / 60f;
            // Climbing a 0.12 m step: the hub reaches the target within one frame at the 12 m/s cap.
            float climbed = SuspensionMath.VisualWheelLocalY(-0.40f, -0.28f, 2.5f, 12f, dt, -0.63f, -0.15f);
            Assert.That(climbed, Is.EqualTo(-0.28f).Within(1e-5f));
            // Fender clamp: a target above the fender line stops at the fender line.
            float clampedTop = SuspensionMath.VisualWheelLocalY(-0.40f, 0.50f, 2.5f, 12f, dt, -0.63f, -0.15f);
            Assert.That(clampedTop, Is.EqualTo(-0.20f).Within(1e-5f));
            clampedTop = SuspensionMath.VisualWheelLocalY(clampedTop, 0.50f, 2.5f, 12f, dt, -0.63f, -0.15f);
            Assert.That(clampedTop, Is.EqualTo(-0.15f).Within(1e-5f));
            // Droop floor: a target below the droop limit stops at the droop limit.
            float clampedBottom = SuspensionMath.VisualWheelLocalY(-0.60f, -5f, 2.5f, 12f, dt, -0.63f, -0.15f);
            Assert.That(clampedBottom, Is.EqualTo(-0.63f).Within(1e-5f));
            // A current value outside the range is clamped immediately; non-positive dt freezes.
            Assert.That(SuspensionMath.VisualWheelLocalY(0.9f, 0.9f, 2.5f, 12f, dt, -0.63f, -0.15f), Is.EqualTo(-0.15f).Within(1e-5f));
            Assert.That(SuspensionMath.VisualWheelLocalY(-0.40f, -0.28f, 2.5f, 12f, 0f, -0.63f, -0.15f), Is.EqualTo(-0.40f).Within(1e-6f));
        }

        [Test]
        public void VisualWheelLocalY_WhenInvalid_ReturnsClampedCurrent()
        {
            const float dt = 1f / 60f;
            Assert.That(SuspensionMath.VisualWheelLocalY(float.NaN, -0.3f, 2.5f, 12f, dt, -0.63f, -0.15f), Is.EqualTo(-0.63f).Within(1e-5f));
            Assert.That(SuspensionMath.VisualWheelLocalY(-0.40f, float.NaN, 2.5f, 12f, dt, -0.63f, -0.15f), Is.EqualTo(-0.40f).Within(1e-5f));
            Assert.That(SuspensionMath.VisualWheelLocalY(-0.40f, -0.30f, float.NaN, 12f, dt, -0.63f, -0.15f), Is.EqualTo(-0.40f).Within(1e-5f));
            Assert.That(SuspensionMath.VisualWheelLocalY(-0.40f, -0.30f, 2.5f, float.NaN, dt, -0.63f, -0.15f), Is.EqualTo(-0.40f).Within(1e-5f));
            Assert.That(SuspensionMath.VisualWheelLocalY(-0.40f, -0.30f, 2.5f, 12f, float.NaN, -0.63f, -0.15f), Is.EqualTo(-0.40f).Within(1e-5f));
        }
    }
}
