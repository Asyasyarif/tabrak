using System.Collections;
using NUnit.Framework;
using RoadCombat.Core;
using RoadCombat.Gameplay.Input;
using RoadCombat.Vehicles;
using UnityEngine;
using UnityEngine.TestTools;

namespace RoadCombat.Tests.PlayMode
{
    /// <summary>
    /// Test driver: hands the same input frame to the vehicle on every physics tick (plan §7.2 seam).
    /// </summary>
    public sealed class FakeDriver : MonoBehaviour, IDriverInput
    {
        public VehicleInputFrame Frame;

        public VehicleInputFrame Sample() => Frame;
    }

    /// <summary>
    /// M1.04 vehicle spike acceptance checks (plan §8.5) for both graybox controllers: brake-while-held
    /// reverses, throttle drives forward, steering ramps instead of snapping to full lock, and the
    /// raycast controller recovers to spawn. Rigs are built in code, mirroring the spike scenes.
    /// </summary>
    public class VehicleSpikePlayModeTests
    {
        private const int SettleSteps = 30;  // ~1 s at 1/30 s (controller Awake sets the timestep)
        private const int DriveSteps = 60;   // ~2 s
        private const int RampSteps = 30;    // ~1 s
        private const int BrakeTransitionSteps = 90; // ~3 s
        private const int StepsPerSecond = 30; // controller Awake sets fixedDeltaTime to 1/30 s

        private static readonly Vector3[] RaycastMounts =
        {
            new Vector3(-0.85f, -0.15f, 1.35f),
            new Vector3(0.85f, -0.15f, 1.35f),
            new Vector3(-0.85f, -0.15f, -1.35f),
            new Vector3(0.85f, -0.15f, -1.35f),
        };

        private static readonly Vector3[] WheelColliderMounts =
        {
            new Vector3(-0.85f, -0.2f, 1.35f),
            new Vector3(0.85f, -0.2f, 1.35f),
            new Vector3(-0.85f, -0.2f, -1.35f),
            new Vector3(0.85f, -0.2f, -1.35f),
        };

        private sealed class VehicleRig
        {
            public GameObject Ground;
            public GameObject Root;
            public GameObject DriverObject;
            public Rigidbody Body;
            public FakeDriver Driver;
            public RaycastVehicle Raycast;
            public WheelColliderVehicle WheelColliders;
        }

        private VehicleRig activeRig;
        private float savedFixedDeltaTime;

        [SetUp]
        public void SetUp()
        {
            savedFixedDeltaTime = Time.fixedDeltaTime;
            activeRig = null;
        }

        [TearDown]
        public void TearDown()
        {
            if (activeRig != null)
            {
                DestroyObject(activeRig.Root);
                DestroyObject(activeRig.DriverObject);
                DestroyObject(activeRig.Ground);
                activeRig = null;
            }

            // Both controllers overwrite Time.fixedDeltaTime in Awake.
            Time.fixedDeltaTime = savedFixedDeltaTime;
        }

        // --- 1. Brake held from rest must reverse ---

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenBrakeHeldFromRest_Reverses()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return BrakeFromRestRoutine(rig, "RaycastVehicle");
        }

        [UnityTest]
        public IEnumerator WheelColliderVehicle_WhenBrakeHeldFromRest_Reverses()
        {
            VehicleRig rig = CreateWheelColliderRig();
            yield return BrakeFromRestRoutine(rig, "WheelColliderVehicle");
        }

        private static IEnumerator BrakeFromRestRoutine(VehicleRig rig, string label)
        {
            yield return WaitFixedSteps(SettleSteps);
            Vector3 startPosition = rig.Body.position;

            rig.Driver.Frame = new VehicleInputFrame(0f, 0f, 1f, false, false, false);
            yield return WaitFixedSteps(DriveSteps);

            Assert.That(rig.Body.linearVelocity.z, Is.LessThan(-0.5f),
                label + ": holding brake from rest must accelerate backward");
            Assert.That(rig.Body.position.z, Is.LessThan(startPosition.z - 0.5f),
                label + ": holding brake from rest must move backward");
        }

        // --- 2. Throttle must still drive forward ---

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenThrottleHeld_MovesForward()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return ThrottleRoutine(rig, "RaycastVehicle");
        }

        [UnityTest]
        public IEnumerator WheelColliderVehicle_WhenThrottleHeld_MovesForward()
        {
            VehicleRig rig = CreateWheelColliderRig();
            yield return ThrottleRoutine(rig, "WheelColliderVehicle");
        }

        private static IEnumerator ThrottleRoutine(VehicleRig rig, string label)
        {
            yield return WaitFixedSteps(SettleSteps);
            Vector3 startPosition = rig.Body.position;

            rig.Driver.Frame = new VehicleInputFrame(0f, 1f, 0f, false, false, false);
            yield return WaitFixedSteps(DriveSteps);

            Assert.That(rig.Body.linearVelocity.z, Is.GreaterThan(1f),
                label + ": holding throttle must drive forward");
            Assert.That(rig.Body.position.z, Is.GreaterThan(startPosition.z + 0.5f),
                label + ": holding throttle must move forward");
        }

        // --- 3. Steering ramps instead of snapping to full lock ---

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenSteerHeld_SteersGradually()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return SteerRampRoutine(rig, rig.Raycast.maxSteerAngle, "RaycastVehicle");
        }

        [UnityTest]
        public IEnumerator WheelColliderVehicle_WhenSteerHeld_SteersGradually()
        {
            VehicleRig rig = CreateWheelColliderRig();
            yield return SteerRampRoutine(rig, rig.WheelColliders.maxSteerAngle, "WheelColliderVehicle");
        }

        private static IEnumerator SteerRampRoutine(VehicleRig rig, float maxSteerAngle, string label)
        {
            yield return WaitFixedSteps(SettleSteps);
            Assert.That(Mathf.Abs(MeasureSteerAngle(rig)), Is.LessThan(0.01f),
                label + ": neutral input must apply no steer");

            rig.Driver.Frame = new VehicleInputFrame(1f, 0f, 0f, false, false, false);

            float[] trace = new float[RampSteps];
            for (int i = 0; i < RampSteps; i++)
            {
                yield return new WaitForFixedUpdate();
                trace[i] = Mathf.Abs(MeasureSteerAngle(rig));
            }

            // Never snaps: the first physics step that applies steer is a fraction of lock.
            float firstApplied = 0f;
            for (int i = 0; i < RampSteps; i++)
            {
                if (trace[i] > 0.0001f)
                {
                    firstApplied = trace[i];
                    break;
                }
            }

            Assert.That(firstApplied, Is.GreaterThan(0f), label + ": steer input must be applied");
            Assert.That(firstApplied, Is.LessThan(0.25f * maxSteerAngle),
                label + ": steer must ramp, not snap to full lock on the first physics step");

            // Monotonic-ish build-up (tolerance covers the speed-dependent steer factor).
            float backwardsTolerance = 0.02f * maxSteerAngle;
            for (int i = 1; i < RampSteps; i++)
            {
                Assert.That(trace[i], Is.GreaterThanOrEqualTo(trace[i - 1] - backwardsTolerance),
                    label + ": steer ramp must not jump backwards at sample " + i);
            }

            // Within ~1 s at low speed most of the lock is available.
            float held = trace[RampSteps - 1];
            Assert.That(held, Is.GreaterThan(0.6f * maxSteerAngle),
                label + ": held steer must build toward max lock");
            Assert.That(held, Is.LessThanOrEqualTo(maxSteerAngle + 0.01f),
                label + ": applied steer must not exceed max lock");

            // Releasing steer returns toward centre.
            rig.Driver.Frame = new VehicleInputFrame(0f, 0f, 0f, false, false, false);
            yield return WaitFixedSteps(20);
            Assert.That(Mathf.Abs(MeasureSteerAngle(rig)), Is.LessThan(0.05f * maxSteerAngle),
                label + ": released steer must return to centre");
        }

        // --- 4. Brake while moving forward decelerates, then reverses without hunting ---

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenBrakeHeldWhileMovingForward_DeceleratesThenReverses()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return BrakeWhileMovingForwardRoutine(rig, "RaycastVehicle");
        }

        [UnityTest]
        public IEnumerator WheelColliderVehicle_WhenBrakeHeldWhileMovingForward_DeceleratesThenReverses()
        {
            VehicleRig rig = CreateWheelColliderRig();
            yield return BrakeWhileMovingForwardRoutine(rig, "WheelColliderVehicle");
        }

        private static IEnumerator BrakeWhileMovingForwardRoutine(VehicleRig rig, string label)
        {
            yield return WaitFixedSteps(SettleSteps);

            rig.Driver.Frame = new VehicleInputFrame(0f, 1f, 0f, false, false, false);
            yield return WaitFixedSteps(45); // ~1.5 s forward
            Assert.That(rig.Body.linearVelocity.z, Is.GreaterThan(1.5f),
                label + ": setup needs forward speed before braking");

            rig.Driver.Frame = new VehicleInputFrame(0f, 0f, 1f, false, false, false);

            bool sawFastForwardWhileBraking = false;
            bool sawReverse = false;
            float previousSpeed = rig.Body.linearVelocity.z;

            for (int i = 0; i < BrakeTransitionSteps; i++)
            {
                yield return new WaitForFixedUpdate();
                float speed = rig.Body.linearVelocity.z;

                if (speed > 1.5f) sawFastForwardWhileBraking = true;
                if (previousSpeed > 1f && speed > previousSpeed + 0.15f)
                {
                    Assert.Fail(label + ": brake accelerated the vehicle while it was still moving forward");
                }
                if (speed < 0f) sawReverse = true;
                if (sawReverse)
                {
                    Assert.That(speed, Is.LessThan(0.3f),
                        label + ": reverse must not hunt back into forward motion");
                }

                previousSpeed = speed;
                if (speed < -1f) break; // clearly reversing
            }

            Assert.That(sawFastForwardWhileBraking, Is.True,
                label + ": brake must not flip direction while still moving forward fast");
            Assert.That(sawReverse, Is.True,
                label + ": held brake must transition into reverse once nearly stationary");
            Assert.That(rig.Body.linearVelocity.z, Is.LessThan(-0.5f),
                label + ": held brake must end up reversing");
        }

        // --- 5. Recover returns the raycast vehicle to spawn ---

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenRecoverPressed_ResetsToSpawn()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return WaitFixedSteps(SettleSteps);
            Vector3 spawnPosition = rig.Body.position;

            rig.Driver.Frame = new VehicleInputFrame(0f, 1f, 0f, false, false, false);
            yield return WaitFixedSteps(45);
            Assert.That(Vector3.Distance(rig.Body.position, spawnPosition), Is.GreaterThan(1f),
                "RaycastVehicle: setup needs the vehicle to drive away before recovering");

            rig.Driver.Frame = new VehicleInputFrame(0f, 0f, 0f, false, false, true);
            yield return WaitFixedSteps(2);

            Assert.That(rig.Raycast.RecoverCount, Is.GreaterThanOrEqualTo(1),
                "RaycastVehicle: recover press must be counted");
            Assert.That(Vector3.Distance(rig.Body.position, spawnPosition), Is.LessThan(1f),
                "RaycastVehicle: recover must return the vehicle to its spawn pose");
        }

        // --- 6. Steering while moving must actually turn the vehicle ---

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenDrivingAndSteering_TurnsWhileMoving()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return TurnWhileMovingRoutine(rig, "RaycastVehicle", StepsPerSecond, 15f);
        }

        [UnityTest]
        public IEnumerator WheelColliderVehicle_WhenDrivingAndSteering_TurnsWhileMoving()
        {
            VehicleRig rig = CreateWheelColliderRig();
            yield return TurnWhileMovingRoutine(rig, "WheelColliderVehicle", StepsPerSecond, 15f);
        }

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenDrivingAtHigherSpeedAndSteering_Turns()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return TurnWhileMovingRoutine(rig, "RaycastVehicle", 2 * StepsPerSecond, 10f);
        }

        private static IEnumerator TurnWhileMovingRoutine(
            VehicleRig rig, string label, int throttleSteps, float minYawDegrees)
        {
            yield return WaitFixedSteps(SettleSteps);
            Vector3 startPosition = rig.Body.position;
            Quaternion startForwardBasis = rig.Body.rotation;

            rig.Driver.Frame = new VehicleInputFrame(0f, 1f, 0f, false, false, false);
            yield return WaitFixedSteps(throttleSteps);

            Quaternion steerStartRotation = rig.Body.rotation;

            rig.Driver.Frame = new VehicleInputFrame(1f, 1f, 0f, false, false, false);
            yield return WaitFixedSteps(DriveSteps); // ~2 s of throttle + full steer

            float yawChange = Quaternion.Angle(steerStartRotation, rig.Body.rotation);
            float forwardDistance = Vector3.Dot(
                rig.Body.position - startPosition, startForwardBasis * Vector3.forward);
            float upright = Vector3.Dot(rig.Body.transform.up, Vector3.up);

            Assert.That(yawChange, Is.GreaterThan(minYawDegrees),
                label + ": steering while moving must change yaw, got " + yawChange.ToString("0.0") + " deg");
            Assert.That(forwardDistance, Is.GreaterThan(3f),
                label + ": steering while moving must still advance forward > 3 m, got " + forwardDistance.ToString("0.0"));
            Assert.That(upright, Is.GreaterThan(0.5f),
                label + ": steering while moving must not roll the body over, up dot " + upright.ToString("0.00"));
        }

        // --- Rig builders ---

        private VehicleRig CreateRaycastRig()
        {
            VehicleRig rig = CreateBaseRig();

            var visuals = new Transform[RaycastMounts.Length];
            for (int i = 0; i < RaycastMounts.Length; i++)
            {
                var wheelGo = new GameObject("Wheel_" + i);
                wheelGo.transform.SetParent(rig.Root.transform, false);
                wheelGo.transform.localPosition = RaycastMounts[i];
                visuals[i] = wheelGo.transform;
            }

            var vehicle = rig.Root.AddComponent<RaycastVehicle>();
            vehicle.driverSource = rig.Driver;
            vehicle.visualWheels = visuals;
            rig.Raycast = vehicle;

            // Activate last so Awake captures the spawn pose and the wheel mount points.
            rig.Root.SetActive(true);
            activeRig = rig;
            return rig;
        }

        private VehicleRig CreateWheelColliderRig()
        {
            VehicleRig rig = CreateBaseRig();

            var wheels = new WheelCollider[WheelColliderMounts.Length];
            var visuals = new Transform[WheelColliderMounts.Length];
            for (int i = 0; i < WheelColliderMounts.Length; i++)
            {
                var wheelGo = new GameObject("WheelCollider_" + i);
                wheelGo.transform.SetParent(rig.Root.transform, false);
                wheelGo.transform.localPosition = WheelColliderMounts[i];

                var wheel = wheelGo.AddComponent<WheelCollider>();
                wheel.radius = 0.45f;
                wheel.suspensionDistance = 0.25f;
                wheel.mass = 20f;
                wheel.suspensionSpring = new JointSpring { spring = 35000f, damper = 4500f, targetPosition = 0.5f };
                wheel.forwardFriction = new WheelFrictionCurve
                {
                    extremumSlip = 0.4f, extremumValue = 1f, asymptoteSlip = 0.8f, asymptoteValue = 0.75f, stiffness = 1.2f,
                };
                wheel.sidewaysFriction = new WheelFrictionCurve
                {
                    extremumSlip = 0.2f, extremumValue = 1f, asymptoteSlip = 0.5f, asymptoteValue = 0.75f, stiffness = 1.5f,
                };
                wheels[i] = wheel;

                var visualGo = new GameObject("WheelVisual_" + i);
                visualGo.transform.SetParent(rig.Root.transform, false);
                visualGo.transform.localPosition = WheelColliderMounts[i];
                visuals[i] = visualGo.transform;
            }

            var vehicle = rig.Root.AddComponent<WheelColliderVehicle>();
            vehicle.driverSource = rig.Driver;
            vehicle.wheels = wheels;
            vehicle.visualWheels = visuals;
            rig.WheelColliders = vehicle;

            rig.Root.SetActive(true);
            activeRig = rig;
            return rig;
        }

        private static VehicleRig CreateBaseRig()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "TestGround";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(50f, 1f, 50f);

            var root = new GameObject("TestVehicle");
            root.SetActive(false); // wire everything before Awake captures the spawn pose
            root.transform.position = new Vector3(0f, 0.9f, 0f);

            var collider = root.AddComponent<BoxCollider>();
            collider.size = new Vector3(1.8f, 0.5f, 4.2f);
            collider.center = Vector3.zero;

            var body = root.AddComponent<Rigidbody>();
            body.mass = 1200f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var driverGo = new GameObject("FakeDriver");
            var driver = driverGo.AddComponent<FakeDriver>();
            driver.Frame = VehicleInputFrame.Neutral;

            return new VehicleRig
            {
                Ground = ground,
                Root = root,
                DriverObject = driverGo,
                Body = body,
                Driver = driver,
            };
        }

        private static float MeasureSteerAngle(VehicleRig rig)
        {
            return rig.Raycast != null ? rig.Raycast.CurrentSteerAngle : rig.WheelColliders.CurrentSteerAngle;
        }

        private static IEnumerator WaitFixedSteps(int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                yield return new WaitForFixedUpdate();
            }
        }

        private static void DestroyObject(GameObject go)
        {
            if (go != null) Object.DestroyImmediate(go);
        }
    }
}
