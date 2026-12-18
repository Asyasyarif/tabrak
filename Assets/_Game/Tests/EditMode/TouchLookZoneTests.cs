using NUnit.Framework;
using RoadCombat.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RoadCombat.Tests.EditMode
{
    /// <summary>
    /// Seam under test: the look-zone pointer adapter (owner round 6). A look swipe must orbit the
    /// camera without changing any vehicle input frame, track only the pointer that started on the
    /// zone, and stop on release/cancel/disable. Scene raycast ordering is verified by the scene
    /// checks; real multi-touch needs a device.
    /// </summary>
    public sealed class TouchLookZoneTests
    {
        private GameObject rigGo;
        private GameObject driverGo;
        private GameObject zoneGo;
        private CameraRig rig;
        private TouchInputDriver driver;
        private TouchLookZone zone;

        [SetUp]
        public void SetUp()
        {
            rigGo = new GameObject("Rig");
            rig = rigGo.AddComponent<CameraRig>();
            driverGo = new GameObject("Driver");
            driver = driverGo.AddComponent<TouchInputDriver>();
            zoneGo = new GameObject("LookZone", typeof(RectTransform));
            zone = zoneGo.AddComponent<TouchLookZone>();
            zone.cameraRig = rig;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(zoneGo);
            Object.DestroyImmediate(driverGo);
            Object.DestroyImmediate(rigGo);
        }

        private static PointerEventData Pointer(int id, Vector2 position)
        {
            return new PointerEventData(null) { pointerId = id, position = position };
        }

        [Test]
        public void LookZone_WhenPointerStartsAndDrags_OrbitsCameraWithoutLeakingIntoVehicleInput()
        {
            zone.OnPointerDown(Pointer(7, new Vector2(500f, 500f)));
            zone.OnDrag(Pointer(7, new Vector2(537f, 510f)));

            Assert.That(rig.IsLooking, Is.True);
            Assert.That(rig.TargetPitchOffset, Is.GreaterThan(0f), "vertical swipe must pitch the orbit");
            Assert.That(rig.TargetYawOffset, Is.Not.EqualTo(0f), "horizontal swipe must yaw the orbit");

            var frame = driver.Sample();
            Assert.That(frame.Steer, Is.EqualTo(0f));
            Assert.That(frame.Throttle, Is.EqualTo(0f));
            Assert.That(frame.Brake, Is.EqualTo(0f));
            Assert.That(frame.FireHeld, Is.False);
            Assert.That(frame.SpecialPressed, Is.False);
            Assert.That(frame.RecoverPressed, Is.False);
            Assert.That(driver.ActivePointerCount, Is.EqualTo(0));
            Assert.That(driver.IsSteerStickActive, Is.False);
        }

        [Test]
        public void LookZone_WhenSteeringAndLookingSimultaneously_KeepsBothIndependent()
        {
            driver.SetStick(1, 0.5f, 0.8f, 0f);
            zone.OnPointerDown(Pointer(2, new Vector2(400f, 400f)));
            zone.OnDrag(Pointer(2, new Vector2(437f, 410f)));

            var frame = driver.Sample();
            Assert.That(frame.Steer, Is.EqualTo(0.5f));
            Assert.That(frame.Throttle, Is.EqualTo(0.8f));
            Assert.That(rig.IsLooking, Is.True);
            Assert.That(rig.TargetPitchOffset, Is.GreaterThan(0f));
        }

        [Test]
        public void LookZone_WhenDragComesFromAnotherPointer_IsIgnored()
        {
            zone.OnPointerDown(Pointer(7, new Vector2(500f, 500f)));
            zone.OnDrag(Pointer(8, new Vector2(600f, 600f)));

            Assert.That(rig.TargetYawOffset, Is.EqualTo(0f));
            Assert.That(rig.TargetPitchOffset, Is.EqualTo(0f));
        }

        [Test]
        public void LookZone_WhenAnotherPointerTouchesOrReleases_DoesNotStealOrEndDrag()
        {
            zone.OnPointerDown(Pointer(7, new Vector2(500f, 500f)));
            zone.OnPointerDown(Pointer(8, new Vector2(100f, 100f)));
            zone.OnPointerUp(Pointer(8, new Vector2(100f, 100f)));
            zone.OnDrag(Pointer(7, new Vector2(537f, 510f)));

            Assert.That(rig.IsLooking, Is.True);
            Assert.That(rig.TargetPitchOffset, Is.GreaterThan(0f));
        }

        [Test]
        public void LookZone_WhenPointerReleased_StopsOrbitInput()
        {
            zone.OnPointerDown(Pointer(7, new Vector2(500f, 500f)));
            zone.OnDrag(Pointer(7, new Vector2(537f, 510f)));
            float yawAfterSwipe = rig.TargetYawOffset;
            float pitchAfterSwipe = rig.TargetPitchOffset;

            zone.OnPointerUp(Pointer(7, new Vector2(537f, 510f)));
            zone.OnDrag(Pointer(7, new Vector2(900f, 900f)));

            Assert.That(rig.IsLooking, Is.False);
            Assert.That(rig.TargetYawOffset, Is.EqualTo(yawAfterSwipe));
            Assert.That(rig.TargetPitchOffset, Is.EqualTo(pitchAfterSwipe));
        }

        [Test]
        public void LookZone_WhenCanceled_FocusLossPauseOrDisable_StopsOrbitInput()
        {
            zone.OnPointerDown(Pointer(7, new Vector2(500f, 500f)));
            zone.OnDrag(Pointer(7, new Vector2(537f, 510f)));
            float yawAfterSwipe = rig.TargetYawOffset;

            zone.CancelDrag();
            zone.OnDrag(Pointer(7, new Vector2(900f, 900f)));

            Assert.That(rig.IsLooking, Is.False);
            Assert.That(zone.IsActive, Is.False);
            Assert.That(rig.TargetYawOffset, Is.EqualTo(yawAfterSwipe));

            zone.OnPointerDown(Pointer(9, new Vector2(500f, 500f)));
            Assert.That(rig.IsLooking, Is.True);
            zone.OnDisable();
            Assert.That(rig.IsLooking, Is.False);
            Assert.That(zone.IsActive, Is.False);
        }

        [Test]
        public void ResetCameraButton_WhenPressed_EasesTargetsToDefaultChaseOffset()
        {
            zone.OnPointerDown(Pointer(7, new Vector2(500f, 500f)));
            zone.OnDrag(Pointer(7, new Vector2(537f, 510f)));
            zone.OnPointerUp(Pointer(7, new Vector2(537f, 510f)));
            Assert.That(rig.TargetYawOffset, Is.Not.EqualTo(0f));

            var buttonGo = new GameObject("ResetCamera");
            try
            {
                var button = buttonGo.AddComponent<ResetCameraButton>();
                button.cameraRig = rig;
                button.OnPointerDown(Pointer(3, new Vector2(0f, 0f)));

                Assert.That(rig.TargetYawOffset, Is.EqualTo(0f));
                Assert.That(rig.TargetPitchOffset, Is.EqualTo(0f));
                Assert.That(rig.IsRecentering, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(buttonGo);
            }
        }
    }
}
