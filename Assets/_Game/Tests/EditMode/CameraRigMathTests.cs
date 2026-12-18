using NUnit.Framework;
using RoadCombat.Presentation;
using UnityEngine;

namespace RoadCombat.Tests.EditMode
{
    /// <summary>
    /// Seam under test: the pure math of <see cref="CameraRig"/> (desired chase position and
    /// collision distance resolution). Catches sign/yaw/height/clamp mistakes without a scene.
    /// Misses smoothing, snapping and the actual sphere cast, which need PlayMode or device checks.
    /// </summary>
    public sealed class CameraRigMathTests
    {
        private const float Tolerance = 1e-4f;

        private static void AssertPosition(Vector3 expected, Vector3 actual)
        {
            Assert.That(Vector3.Distance(expected, actual), Is.LessThan(Tolerance), $"expected {expected} but was {actual}");
        }

        [Test]
        public void ComputeDesiredPosition_WhenYawIsZero_PlacesCameraBehindOnNegativeZ()
        {
            // target (3, 0.5, 10) + lookHeight 1.2 => pivot y 1.7; + height 4 => 5.7; 9 behind => z 1
            AssertPosition(new Vector3(3f, 5.7f, 1f),
                CameraRig.ComputeDesiredPosition(new Vector3(3f, 0.5f, 10f), 0f, 9f, 4f, 1.2f));
        }

        [Test]
        public void ComputeDesiredPosition_WhenYawIs90_PlacesCameraOnNegativeX()
        {
            AssertPosition(new Vector3(-9f, 5.2f, 0f),
                CameraRig.ComputeDesiredPosition(Vector3.zero, 90f, 9f, 4f, 1.2f));
        }

        [Test]
        public void ComputeDesiredPosition_WhenYawIs180_PlacesCameraOnPositiveZ()
        {
            AssertPosition(new Vector3(0f, 5.2f, 9f),
                CameraRig.ComputeDesiredPosition(Vector3.zero, 180f, 9f, 4f, 1.2f));
        }

        [Test]
        public void ComputeDesiredPosition_WhenDistanceIsZero_SitsDirectlyAbovePivot()
        {
            AssertPosition(new Vector3(1f, 7.2f, 3f),
                CameraRig.ComputeDesiredPosition(new Vector3(1f, 2f, 3f), 137f, 0f, 4f, 1.2f));
        }

        [Test]
        public void ComputeDesiredPosition_WhenYawChanges_KeepsHeightAndHorizontalDistance()
        {
            Vector3 a = CameraRig.ComputeDesiredPosition(Vector3.zero, 0f, 9f, 4f, 1.2f);
            Vector3 b = CameraRig.ComputeDesiredPosition(Vector3.zero, 215f, 9f, 4f, 1.2f);

            Assert.That(a.y, Is.EqualTo(5.2f).Within(Tolerance));
            Assert.That(b.y, Is.EqualTo(5.2f).Within(Tolerance));
            Assert.That(new Vector2(a.x, a.z).magnitude, Is.EqualTo(9f).Within(Tolerance));
            Assert.That(new Vector2(b.x, b.z).magnitude, Is.EqualTo(9f).Within(Tolerance));
        }

        [Test]
        public void ResolveCollisionDistance_WhenNothingIsHit_ReturnsDesiredDistance()
        {
            Assert.That(CameraRig.ResolveCollisionDistance(9f, 0f, 0.4f, 1.5f), Is.EqualTo(9f));
        }

        [Test]
        public void ResolveCollisionDistance_WhenHitIsBeyondDesired_ReturnsDesiredDistance()
        {
            Assert.That(CameraRig.ResolveCollisionDistance(9f, 12f, 0.4f, 1.5f), Is.EqualTo(9f));
        }

        [Test]
        public void ResolveCollisionDistance_WhenWallIsCloser_PullsInByCollisionRadius()
        {
            Assert.That(CameraRig.ResolveCollisionDistance(9f, 6f, 0.4f, 1.5f), Is.EqualTo(5.6f).Within(Tolerance));
        }

        [Test]
        public void ResolveCollisionDistance_WhenWallIsAtPivot_ClampsToMinDistance()
        {
            Assert.That(CameraRig.ResolveCollisionDistance(9f, 1f, 0.4f, 1.5f), Is.EqualTo(1.5f).Within(Tolerance));
        }

        [Test]
        public void ResolveCollisionDistance_WhenMinDistanceExceedsDesired_ReturnsDesiredDistance()
        {
            Assert.That(CameraRig.ResolveCollisionDistance(1f, 0.5f, 0.4f, 1.5f), Is.EqualTo(1f).Within(Tolerance));
        }

        [Test]
        public void BlendPosition_VerticalSharpnessTracksBodyBobFasterThanHorizontal()
        {
            // Same 10 cm error on every axis: vertical sharpness 24/s vs horizontal 10/s at 1/60 s.
            Vector3 current = Vector3.zero;
            Vector3 desired = new Vector3(0.1f, 0.1f, 0.1f);
            Vector3 blended = CameraRig.BlendPosition(current, desired, 10f, 24f, 1f / 60f);
            Assert.That(blended.y, Is.GreaterThan(blended.x * 2f), $"vertical {blended.y} should lead horizontal {blended.x}");
            Assert.That(blended.z, Is.EqualTo(blended.x).Within(Tolerance));
            Assert.That(blended.y, Is.LessThan(desired.y));
            // Zero dt or non-positive sharpness leaves that axis unchanged.
            Assert.That(CameraRig.BlendPosition(current, desired, 10f, 24f, 0f), Is.EqualTo(current));
            Assert.That(CameraRig.BlendPosition(current, desired, 10f, 0f, 1f / 60f).y, Is.EqualTo(0f));
            // A 1.5 Hz, 10 cm landing bob reaches the camera with >= 70% of its amplitude (a 10/s
            // follow kept only ~70%; the old pure horizontal sharpness was the same 10/s).
            Vector3 settled = current;
            for (int i = 0; i < 360; i++)
            {
                float phase = i / 60f * 1.5f * 2f * Mathf.PI;
                Vector3 target = new Vector3(0f, 0.1f * Mathf.Sin(phase), 0f);
                settled = CameraRig.BlendPosition(settled, target, 10f, 24f, 1f / 60f);
                if (i > 180) Assert.That(Mathf.Abs(settled.y - target.y), Is.LessThan(0.03f), "bounce amplitude must reach the camera");
            }
        }

        [Test]
        public void Recoil_HoldsThroughAutomaticIntervalsThenSettles()
        {
            foreach (int hz in new[] { 30, 60, 120 })
            {
                for (int frame = 0; frame <= hz / 10; frame++)
                    Assert.That(CameraShakeMath.RecoilEnvelope((float)frame / hz, false), Is.EqualTo(1f));
            }
            Assert.That(CameraShakeMath.RecoilEnvelope(0.125f, false), Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(CameraShakeMath.RecoilEnvelope(0.146f, false), Is.Zero);
            Assert.That(CameraShakeMath.RecoilEnvelope(0.05f, true), Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(CameraShakeMath.RecoilEnvelope(0.1f, true), Is.Zero);
        }

        [Test]
        public void ShakeMath_ZeroTrauma_ProducesNoOffsetOrRotation()
        {
            Assert.That(CameraShakeMath.Amount(0f), Is.EqualTo(0f));
            Assert.That(CameraShakeMath.Offset(0f, 0.15f, 3.7f, 30f, 0.3f), Is.EqualTo(Vector3.zero));
            Assert.That(CameraShakeMath.Euler(0f, 1.5f, 3.7f, 30f, 0.3f), Is.EqualTo(Vector3.zero));
            Assert.That(CameraShakeMath.Offset(-0.5f, 0.15f, 3.7f, 30f, 0.3f), Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void ShakeMath_AddTrauma_ScalesByDistanceFalloffAndClamps()
        {
            Assert.That(CameraShakeMath.Falloff(0f, 12f), Is.EqualTo(1f));
            Assert.That(CameraShakeMath.Falloff(6f, 12f), Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(CameraShakeMath.Falloff(12f, 12f), Is.EqualTo(0f));
            Assert.That(CameraShakeMath.Falloff(30f, 12f), Is.EqualTo(0f));

            // 0.5 amplitude at 6 m of a 12 m falloff adds 0.25 trauma.
            Assert.That(CameraShakeMath.AddTrauma(0.2f, 0.5f, 6f, 12f), Is.EqualTo(0.45f).Within(Tolerance));
            // Point-blank 1.0 amplitude saturates at 1.
            Assert.That(CameraShakeMath.AddTrauma(0.9f, 1f, 0f, 12f), Is.EqualTo(1f));
            // Explosion beyond the falloff radius and MG-scale amplitudes add nothing.
            Assert.That(CameraShakeMath.AddTrauma(0.3f, 1f, 40f, 12f), Is.EqualTo(0.3f).Within(Tolerance));
            Assert.That(CameraShakeMath.AddTrauma(0.3f, 0f, 0f, 12f), Is.EqualTo(0.3f).Within(Tolerance));
            // A distant low-amplitude impact should produce negligible displacement.
            float mgTrauma = CameraShakeMath.AddTrauma(0f, 0.12f, 7f, 12f);
            Assert.That(mgTrauma, Is.LessThan(0.06f));
            Assert.That(CameraShakeMath.Amount(mgTrauma), Is.LessThan(0.004f));
        }

        [Test]
        public void ShakeMath_Decay_RemovesTraumaAtRateAndStopsAtZero()
        {
            Assert.That(CameraShakeMath.Decay(1f, 0.2f, 1.5f), Is.EqualTo(0.7f).Within(Tolerance));
            Assert.That(CameraShakeMath.Decay(0.2f, 1f, 1.5f), Is.EqualTo(0f));
            Assert.That(CameraShakeMath.Decay(0f, 1f, 1.5f), Is.EqualTo(0f));
            Assert.That(CameraShakeMath.Decay(0.5f, 0f, 1.5f), Is.EqualTo(0.5f).Within(Tolerance));
            // 1 / 1.5 s from full trauma reaches zero.
            float trauma = 1f;
            for (int i = 0; i < 45; i++) trauma = CameraShakeMath.Decay(trauma, 1f / 60f, 1.5f);
            Assert.That(trauma, Is.EqualTo(0f));
        }

        [Test]
        public void ShakeMath_OffsetAndEuler_AreCappedByTraumaSquaredLimits()
        {
            const float maxOffset = 0.15f;
            const float maxAngle = 1.5f;
            bool moved = false;
            // Sample many times: magnitude never exceeds the cap, and full trauma reaches a visible offset.
            for (int i = 0; i < 240; i++)
            {
                float t = i * 0.017f;
                Vector3 fullOffset = CameraShakeMath.Offset(1f, maxOffset, t, 30f, 0.37f);
                Vector3 halfOffset = CameraShakeMath.Offset(0.5f, maxOffset, t, 30f, 0.37f);
                Vector3 fullEuler = CameraShakeMath.Euler(1f, maxAngle, t, 30f, 0.37f);
                Vector3 halfEuler = CameraShakeMath.Euler(0.5f, maxAngle, t, 30f, 0.37f);

                Assert.That(fullOffset.magnitude, Is.LessThanOrEqualTo(maxOffset + Tolerance));
                Assert.That(halfOffset.magnitude, Is.LessThanOrEqualTo(maxOffset * 0.25f + Tolerance));
                Assert.That(fullEuler.magnitude, Is.LessThanOrEqualTo(maxAngle + Tolerance));
                Assert.That(halfEuler.magnitude, Is.LessThanOrEqualTo(maxAngle * 0.25f + Tolerance));
                if (fullOffset.magnitude > 0.01f) moved = true;
            }
            Assert.That(moved, Is.True, "full trauma should produce a noticeable offset");
        }

        [Test]
        public void Rig_AddShake_ScalesByCameraDistance()
        {
            var go = new GameObject("CameraRigShake");
            try
            {
                var rig = go.AddComponent<CameraRig>();
                rig.SetShakeLevel(CameraRig.ShakeLevel.Low);
                go.transform.position = Vector3.zero;
                rig.AddShake(new Vector3(0f, 0f, 0f), 0.5f);
                Assert.That(rig.ShakeTrauma, Is.EqualTo(0.5f).Within(Tolerance));
                rig.AddShake(new Vector3(100f, 0f, 0f), 1f);
                Assert.That(rig.ShakeTrauma, Is.EqualTo(0.5f).Within(Tolerance), "far events must not add trauma");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void RigDefaults_UseCloserFramingAndBoundedYawLagParameters()
        {
            var go = new GameObject("CameraRigDefaults");
            try
            {
                var rig = go.AddComponent<CameraRig>();
                Assert.That(rig.distance, Is.EqualTo(CameraOrbitMath.DefaultChaseDistance));
                Assert.That(rig.height, Is.EqualTo(CameraOrbitMath.DefaultChaseHeight));
                Assert.That(rig.lookHeight, Is.EqualTo(CameraOrbitMath.DefaultChaseLookHeight));
                Assert.That(rig.yawSmoothTime, Is.EqualTo(CameraOrbitMath.DefaultYawSmoothTime));
                Assert.That(rig.maxYawRate, Is.EqualTo(CameraOrbitMath.DefaultMaxYawRate));
                Assert.That(rig.speedFovBoost, Is.EqualTo(CameraOrbitMath.DefaultSpeedFovBoost));
                Assert.That(rig.speedDistanceBoost, Is.EqualTo(CameraOrbitMath.DefaultSpeedDistanceBoost));
                Assert.That(rig.shakeDecayPerSecond, Is.EqualTo(CameraShakeMath.DefaultDecayPerSecond));
                Assert.That(rig.shakeMaxOffset, Is.EqualTo(CameraShakeMath.DefaultMaxOffset));
                Assert.That(rig.shakeMaxAngleDegrees, Is.EqualTo(CameraShakeMath.DefaultMaxAngleDegrees));
                Assert.That(rig.shakeFalloffRadius, Is.EqualTo(CameraShakeMath.DefaultFalloffRadius));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}