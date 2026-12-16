using NUnit.Framework;
using RoadCombat.Vehicles;

namespace RoadCombat.Tests.EditMode
{
    public class VehicleMathTests
    {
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
    }
}
