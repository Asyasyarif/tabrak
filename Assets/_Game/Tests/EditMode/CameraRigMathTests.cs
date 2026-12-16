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
    }
}
