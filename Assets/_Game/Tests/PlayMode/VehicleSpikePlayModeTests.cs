using System.Collections;
using NUnit.Framework;
using RoadCombat.Core;
using RoadCombat.Gameplay;
using RoadCombat.Gameplay.Input;
using RoadCombat.Presentation;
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
        // Round 10: the controllers set fixedDeltaTime to 1/60 s (was 1/30 s): at 1/30 s a 5 m
        // landing moved the suspension 0.36 m in the first contact step, overran the 0.48 m travel
        // and launched the body (measured 101% travel, 1.05 m hop). Every duration below is
        // expressed in StepsPerSecond so the timings stay what they were.
        private const int StepsPerSecond = 60; // controller Awake sets fixedDeltaTime to 1/60 s
        private const int SettleSteps = StepsPerSecond;      // ~1 s
        private const int DriveSteps = 2 * StepsPerSecond;   // ~2 s
        private const int RampSteps = StepsPerSecond;        // ~1 s
        private const int BrakeTransitionSteps = 3 * StepsPerSecond; // ~3 s
        // Round 10 FBX model geometry (WastelandCoupe placeholder, shared with
        // VehicleSpikeSceneBuilder): wheel mesh radius 0.3477 m (mean of the design hub heights
        // 0.3371 front / 0.3583 rear), mounts x +-0.80 / z +-1.355 (track 1.60 m, wheelbase
        // 2.71 m), no body lift (design ride height), lowest body surface above the wheels 0.9108 m.
        // Raycast uses wheelRadius 0.3477 m and fender line = 0.9108 - 0.8645 rest = 0.0463 m.
        // WheelCollider keeps radius 0.45 m (round-8 WC physics; the FBX radius broke the
        // brake-onset and medium turn-rate tests) with the FBX mesh offset -0.1023 m under the
        // visual hub, so its fender line is 0.9108 - 0.980 + 2 * 0.1023 = 0.1354 m.
        private const float CarWheelRadius = 0.3477f;
        private const float WheelColliderRadius = 0.45f;
        private const float RaycastFenderLineY = 0.0463f;
        private const float WheelColliderFenderLineY = 0.1354f;
        private const float FenderTolerance = 0.005f;
        // Body collider = the model's lower body (shared with VehicleSpikeSceneBuilder): bottom
        // 0.42 m above the ground at rest, footprint 1.97 x 4.56 m.
        private const float BodyColliderWidth = 1.97f;
        private const float BodyColliderHeight = 0.6f;
        private const float BodyColliderLength = 4.56f;
        private const float BodyColliderBottomY = 0.42f;
        private const float BodyColliderCenterX = -0.03f;
        private const float BodyColliderCenterZ = 0.084f;
        // Rest root height: spawn a hair above rest so the rigs settle onto the ground instead of
        // dropping 10-50 cm (drop tests pass their spawn heights explicitly below). The
        // WheelCollider rest height is 0.980 m with the round-10 0.60 m travel / targetPosition
        // 0.45 (round 8/9: 0.940 m with 0.45 / 0.35): the WheelCollider rests at
        // travel * (1 - targetPosition), measured in the round 10 drop logs.
        private const float RaycastRestRootHeight = 0.8645f;
        private const float WheelColliderRestRootHeight = 0.980f;
        private const float RigSpawnMargin = 0.003f;
        // Same 4 cm below rest as the round-8 0.90 m spawn height was for the 0.940 m rest.
        private const float WheelColliderSpawnHeight = WheelColliderRestRootHeight - 0.04f;
        // Round 10: drop heights are measured above static rest (round 8: 2 m / 5 m spawns were
        // 1.033 / 4.033 m above the raycast rest height and the WheelCollider rigs spawn at 2 m /
        // 5 m absolute, 1.02 / 4.02 m above their 0.980 m rest). Keeping the fall height identical
        // keeps the before/after landing numbers comparable while the rest height moves.
        private const float RaycastDrop2mFall = 1.0332f;
        private const float RaycastDrop5mFall = 4.0332f;
        private const float RaycastDrop2mSpawnHeight = RaycastRestRootHeight + RaycastDrop2mFall;
        private const float RaycastDrop5mSpawnHeight = RaycastRestRootHeight + RaycastDrop5mFall;

        private static readonly Vector3[] RaycastMounts =
        {
            new Vector3(-0.80f, -0.15f, 1.355f),
            new Vector3(0.80f, -0.15f, 1.355f),
            new Vector3(-0.80f, -0.15f, -1.355f),
            new Vector3(0.80f, -0.15f, -1.355f),
        };

        private static readonly Vector3[] WheelColliderMounts =
        {
            new Vector3(-0.80f, -0.2f, 1.355f),
            new Vector3(0.80f, -0.2f, 1.355f),
            new Vector3(-0.80f, -0.2f, -1.355f),
            new Vector3(0.80f, -0.2f, -1.355f),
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
            public GameObject Ramp;
            public VehicleLights Lights;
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
            DestroyActiveRig();

            // Both controllers overwrite Time.fixedDeltaTime in Awake.
            Time.fixedDeltaTime = savedFixedDeltaTime;
        }

        private void DestroyActiveRig()
        {
            if (activeRig == null) return;
            DestroyObject(activeRig.Root);
            DestroyObject(activeRig.DriverObject);
            DestroyObject(activeRig.Ground);
            DestroyObject(activeRig.Ramp);
            activeRig = null;
        }

        [UnityTest]
        public IEnumerator RaycastVehicle_MovingDeck_TransfersMomentumBothWays()
        {
            VehicleRig rig = CreateRaycastRig();
            rig.Ground.SetActive(false);
            rig.Ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rig.Ramp.transform.position = Vector3.down * 0.5f;
            rig.Ramp.transform.localScale = new Vector3(30f, 1f, 30f);
            Rigidbody deck = rig.Ramp.AddComponent<Rigidbody>();
            deck.mass = rig.Body.mass * 2f;
            deck.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
            yield return WaitFixedSteps(SettleSteps);
            deck.linearVelocity = Vector3.right * 3f;
            yield return WaitFixedSteps(30);
            Assert.That(rig.Body.linearVelocity.x, Is.GreaterThan(1f));
            Assert.That(deck.linearVelocity.x, Is.LessThan(2.5f));
            Assert.That(deck.linearVelocity.x, Is.EqualTo(rig.Body.linearVelocity.x).Within(0.15f));
        }

        [UnityTest]
        public IEnumerator RaycastVehicle_CrossSlope_StaysParkedWithForwardLoad()
        {
            VehicleRig rig = CreateRaycastRig(slopeDegrees: 10f);
            rig.Body.rotation *= Quaternion.Euler(0f, 90f, 0f);
            rig.Body.centerOfMass += Vector3.forward * 0.18f;
            yield return WaitFixedSteps(2 * SettleSteps);
            Vector3 start = rig.Body.position;
            yield return WaitFixedSteps(3 * StepsPerSecond);
            Assert.That(rig.Raycast.GroundedWheelCount, Is.EqualTo(4));
            Assert.That(Vector3.Distance(start, rig.Body.position), Is.LessThan(0.02f));
        }

        [UnityTest]
        public IEnumerator RaycastVehicle_PedalChord_LatchesHandbrakeUntilReleased()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return WaitFixedSteps(SettleSteps);
            rig.Body.linearVelocity = Vector3.forward * 10f;
            var chord = new VehicleInputFrame(0f, 0f, 1f, false, false, false, true);
            rig.Driver.Frame = chord;
            yield return WaitFixedSteps(8);
            Assert.That(rig.Raycast.WheelSlip(2), Is.EqualTo(-1f).Within(0.01f));
            yield return WaitFixedSteps(2 * StepsPerSecond);
            Assert.That(rig.Body.linearVelocity.magnitude, Is.LessThan(0.3f));
            Assert.That(rig.Raycast.IsReversing, Is.False);
            rig.Driver.Frame = VehicleInputFrame.Neutral;
            yield return WaitFixedSteps(SettleSteps);
            rig.Driver.Frame = chord;
            yield return WaitFixedSteps(30);
            Assert.That(rig.Raycast.WheelSlip(2), Is.GreaterThan(0.5f));
            Assert.That(rig.Body.linearVelocity.magnitude, Is.LessThan(0.5f));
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
            yield return WaitFixedSteps(2 * StepsPerSecond / 3);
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
            yield return WaitFixedSteps(3 * StepsPerSecond / 2); // ~1.5 s forward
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
                    Assert.Fail(label + ": brake accelerated the vehicle while it was still moving forward (step "
                        + i + ": " + previousSpeed.ToString("0.000") + " -> " + speed.ToString("0.000") + " m/s, +"
                        + (speed - previousSpeed).ToString("0.000") + " m/s)");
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
            yield return WaitFixedSteps(3 * StepsPerSecond / 2);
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

        // --- 7. Ramp jumps land on the wheels (owner playtest: car flipped very easily) ---

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenJumpingStraightOffRamp_LandsUpright()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return RampJumpRoutine(rig, "RaycastVehicle", 0f);
        }

        [UnityTest]
        public IEnumerator WheelColliderVehicle_WhenJumpingStraightOffRamp_LandsUpright()
        {
            VehicleRig rig = CreateWheelColliderRig();
            yield return RampJumpRoutine(rig, "WheelColliderVehicle", 0f);
        }

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenOneSideHitsRamp_LandsUpright()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return RampJumpRoutine(rig, "RaycastVehicle", -1.6f);
        }

        [UnityTest]
        public IEnumerator WheelColliderVehicle_WhenOneSideHitsRamp_LandsUpright()
        {
            VehicleRig rig = CreateWheelColliderRig();
            yield return RampJumpRoutine(rig, "WheelColliderVehicle", -1.6f);
        }

        /// <summary>
        /// Full throttle into the spike scene's 12 deg ramp (lip ~3.7 m high). rampCenterX 0 = both
        /// sides on the ramp; -1.6 with a 2.5 m wide ramp = only the left wheels, which kicks roll.
        /// Center y = (length/2)*sin12 - 0.5*cos12 so the leading edge's top surface meets the ground.
        /// The one-side ramp is a 4 m kicker (lip ~0.8 m): a 1.7 m track cannot follow a 3.7 m
        /// single-side climb without rolling over by pure geometry, so the asymmetric case must use
        /// an obstacle one side can actually ride (a raised edge / kerb kicker).
        /// </summary>
        private IEnumerator RampJumpRoutine(VehicleRig rig, string label, float rampCenterX)
        {
            bool oneSide = !Mathf.Approximately(rampCenterX, 0f);
            float rampWidth = oneSide ? 2.5f : 14f;
            float rampLength = oneSide ? 4f : 18f;
            const float rampPitch = 12f;
            float rampY = rampLength * 0.5f * Mathf.Sin(rampPitch * Mathf.Deg2Rad)
                - 0.5f * Mathf.Cos(rampPitch * Mathf.Deg2Rad);
            rig.Ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rig.Ramp.name = "TestRamp";
            rig.Ramp.transform.position = new Vector3(rampCenterX, rampY, 30f);
            rig.Ramp.transform.rotation = Quaternion.Euler(-rampPitch, 0f, 0f);
            rig.Ramp.transform.localScale = new Vector3(rampWidth, 1f, rampLength);

            yield return WaitFixedSteps(SettleSteps);
            rig.Driver.Frame = new VehicleInputFrame(0f, 1f, 0f, false, false, false);

            bool wentAirborne = false;
            float minUpright = 1f;
            for (int i = 0; i < 6 * StepsPerSecond; i++)
            {
                yield return new WaitForFixedUpdate();
                if (rig.Body.position.y > 2.5f) wentAirborne = true;
                minUpright = Mathf.Min(minUpright, Vector3.Dot(rig.Body.transform.up, Vector3.up));
            }

            // Coast to rest so the final pose is the settled landing.
            rig.Driver.Frame = VehicleInputFrame.Neutral;
            yield return WaitFixedSteps(2 * StepsPerSecond);

            float upright = Vector3.Dot(rig.Body.transform.up, Vector3.up);
            int recovers = rig.Raycast != null ? rig.Raycast.RecoverCount : rig.WheelColliders.RecoverCount;

            Vector3 endPosition = rig.Body.position;
            Vector3 endVelocity = rig.Body.linearVelocity;
            string endPose = " pos=(" + endPosition.x.ToString("0.0") + "," + endPosition.y.ToString("0.0") + ","
                + endPosition.z.ToString("0.0") + ") vel=(" + endVelocity.x.ToString("0.0") + ","
                + endVelocity.y.ToString("0.0") + "," + endVelocity.z.ToString("0.0") + ")";
            Debug.Log("[RoadCombat.RampJump] " + label + (oneSide ? " one-side kicker" : " ramp")
                + ": minUpright=" + minUpright.ToString("0.00") + ", endUpright=" + upright.ToString("0.00")
                + ", wentAirborne=" + wentAirborne + ", recovers=" + recovers + endPose);
            Assert.That(endPosition.z, Is.GreaterThan(45f), label + ": setup must clear the ramp" + endPose);
            if (Mathf.Approximately(rampCenterX, 0f))
            {
                Assert.That(wentAirborne, Is.True, label + ": setup must actually jump");
            }
            Assert.That(recovers, Is.EqualTo(0), label + ": jump must not trip the unstable-state recover");
            Assert.That(upright, Is.GreaterThan(0.9f),
                label + ": must settle on its wheels after the jump, up dot " + upright.ToString("0.00")
                + " (min during run " + minUpright.ToString("0.00") + ")");
            Assert.That(minUpright, Is.GreaterThan(0.3f),
                label + ": must never tip past ~72 deg during the jump, min up dot " + minUpright.ToString("0.00"));
        }

        // --- 8. Left/right weaving at speed stays planted (no spin, no roll) ---

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenWeavingLeftRightAtSpeed_StaysPlanted()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return WaitFixedSteps(SettleSteps);

            rig.Driver.Frame = new VehicleInputFrame(0f, 1f, 0f, false, false, false);
            yield return WaitFixedSteps(2 * StepsPerSecond);

            float maxSlip = 0f;
            float minUpright = 1f;
            for (int i = 0; i < 4 * StepsPerSecond; i++)
            {
                float steer = (i / StepsPerSecond) % 2 == 0 ? 1f : -1f;
                rig.Driver.Frame = new VehicleInputFrame(steer, 1f, 0f, false, false, false);
                yield return new WaitForFixedUpdate();

                Vector3 v = rig.Body.linearVelocity;
                v.y = 0f;
                if (v.magnitude > 3f)
                {
                    Vector3 fwd = rig.Body.transform.forward;
                    fwd.y = 0f;
                    maxSlip = Mathf.Max(maxSlip, Vector3.Angle(fwd, v));
                }
                minUpright = Mathf.Min(minUpright, Vector3.Dot(rig.Body.transform.up, Vector3.up));
            }

            Assert.That(maxSlip, Is.LessThan(20f),
                "RaycastVehicle: weaving at speed must not spin out, max body slip " + maxSlip.ToString("0.0") + " deg");
            Assert.That(minUpright, Is.GreaterThan(0.9f),
                "RaycastVehicle: weaving at speed must stay flat-ish, min up dot " + minUpright.ToString("0.00"));
        }

        // --- 9. Turning at speed stays tight (owner playtest: turning got weaker as speed rose) ---

        private const float MediumTurnSpeed = 15f;      // m/s (~54 km/h): ~2 s of full throttle from rest
        private const float HighTurnSpeed = 25f;        // m/s (~90 km/h): ~3.5 s of full throttle from rest
        private const float MediumTurnMinYawRate = 40f; // deg/s
        private const float HighTurnMinYawRate = 28f;   // deg/s
        private const int TurnHoldSteps = StepsPerSecond;         // 1 s of full steer + throttle
        private const int TurnMeasureSteps = StepsPerSecond / 2;  // yaw rate measured over the last 0.5 s

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenSteeringAtMediumSpeed_TurnsAtLeast40DegreesPerSecond()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return SpeedTurnRoutine(rig, "RaycastVehicle", MediumTurnSpeed, MediumTurnMinYawRate);
        }

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenSteeringAtHighSpeed_StaysTightAndUpright()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return SpeedTurnRoutine(rig, "RaycastVehicle", HighTurnSpeed, HighTurnMinYawRate);
        }

        [UnityTest]
        public IEnumerator WheelColliderVehicle_WhenSteeringAtMediumSpeed_TurnsAtLeast40DegreesPerSecond()
        {
            VehicleRig rig = CreateWheelColliderRig();
            yield return SpeedTurnRoutine(rig, "WheelColliderVehicle", MediumTurnSpeed, MediumTurnMinYawRate);
        }

        [UnityTest]
        public IEnumerator WheelColliderVehicle_WhenSteeringAtHighSpeed_StaysTightAndUpright()
        {
            VehicleRig rig = CreateWheelColliderRig();
            yield return SpeedTurnRoutine(rig, "WheelColliderVehicle", HighTurnSpeed, HighTurnMinYawRate);
        }

        /// <summary>
        /// Accelerates to <paramref name="targetSpeed"/> with full throttle, then holds full steer +
        /// throttle for 1 s. The yaw rate is the heading change over the last 0.5 s (after the steer
        /// ramp and yaw transient), the turn radius is the mean planar speed over that window divided
        /// by the yaw rate. Reports measured values in the log and in assertion messages.
        /// </summary>
        private static IEnumerator SpeedTurnRoutine(VehicleRig rig, string label, float targetSpeed, float minYawRate)
        {
            yield return WaitFixedSteps(SettleSteps);

            rig.Driver.Frame = new VehicleInputFrame(0f, 1f, 0f, false, false, false);
            int accelSteps = 0;
            while (rig.Body.linearVelocity.z < targetSpeed && accelSteps < 6 * StepsPerSecond)
            {
                yield return new WaitForFixedUpdate();
                accelSteps++;
            }

            float speedAtTurnStart = rig.Body.linearVelocity.z;
            Assert.That(speedAtTurnStart, Is.GreaterThanOrEqualTo(targetSpeed - 0.5f),
                label + ": setup must reach " + targetSpeed.ToString("0") + " m/s, got "
                + speedAtTurnStart.ToString("0.0") + " m/s after " + accelSteps.ToString() + " steps");

            rig.Driver.Frame = new VehicleInputFrame(1f, 1f, 0f, false, false, false);

            float windowYaw = 0f;
            float windowSpeedSum = 0f;
            float previousHeading = PlanarHeading(rig.Body);
            float minUpright = 1f;
            float maxSlip = 0f;
            for (int i = 0; i < TurnHoldSteps; i++)
            {
                yield return new WaitForFixedUpdate();

                float heading = PlanarHeading(rig.Body);
                float deltaYaw = Mathf.DeltaAngle(previousHeading, heading);
                previousHeading = heading;

                minUpright = Mathf.Min(minUpright, Vector3.Dot(rig.Body.transform.up, Vector3.up));
                Vector3 planarVelocity = rig.Body.linearVelocity;
                planarVelocity.y = 0f;
                float planarSpeed = planarVelocity.magnitude;
                if (planarSpeed > 3f)
                {
                    Vector3 planarForward = rig.Body.transform.forward;
                    planarForward.y = 0f;
                    maxSlip = Mathf.Max(maxSlip, Vector3.Angle(planarForward, planarVelocity));
                }

                if (i >= TurnHoldSteps - TurnMeasureSteps)
                {
                    windowYaw += deltaYaw;
                    windowSpeedSum += planarSpeed;
                }
            }

            float windowSeconds = (float)TurnMeasureSteps / StepsPerSecond;
            float yawRate = windowYaw / windowSeconds;
            float windowSpeed = windowSpeedSum / TurnMeasureSteps;
            float turnRadius = Mathf.Abs(yawRate) > 0.01f ? windowSpeed / (Mathf.Abs(yawRate) * Mathf.Deg2Rad) : float.PositiveInfinity;
            int recovers = rig.Raycast != null ? rig.Raycast.RecoverCount : rig.WheelColliders.RecoverCount;

            string measured = label + " turn @" + speedAtTurnStart.ToString("0.0") + " m/s: yawRate="
                + yawRate.ToString("0.0") + " deg/s, radius=" + turnRadius.ToString("0.0") + " m, windowSpeed="
                + windowSpeed.ToString("0.0") + " m/s, minUpright=" + minUpright.ToString("0.00")
                + ", maxSlip=" + maxSlip.ToString("0.0") + " deg, recovers=" + recovers;
            Debug.Log("[RoadCombat.Turn] " + measured);

            Assert.That(yawRate, Is.GreaterThanOrEqualTo(minYawRate), measured);
            Assert.That(minUpright, Is.GreaterThan(0.9f), measured);
            Assert.That(maxSlip, Is.LessThan(20f), measured);
            Assert.That(recovers, Is.EqualTo(0), measured);
        }

        private static float PlanarHeading(Rigidbody body)
        {
            Vector3 forward = body.transform.forward;
            return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        }

        // --- 10. Steering in place must not move the car (owner playtest round 5) ---

        private const int StationarySteerSeconds = 4;
        private const float MaxStationaryDisplacement = 0.1f; // metres
        private const float MaxStationarySpeed = 0.1f;        // m/s

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenStationaryAndSteeringBackAndForth_DoesNotMove()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return StationarySteeringRoutine(rig, "RaycastVehicle");
        }

        [UnityTest]
        public IEnumerator WheelColliderVehicle_WhenStationaryAndSteeringBackAndForth_DoesNotMove()
        {
            VehicleRig rig = CreateWheelColliderRig();
            yield return StationarySteeringRoutine(rig, "WheelColliderVehicle");
        }

        /// <summary>
        /// No throttle/brake, full left/right steer for 4 s: first 2 s alternating every 0.5 s,
        /// then a 2 s continuous left-to-right-to-left sweep. The car must not creep.
        /// </summary>
        private static IEnumerator StationarySteeringRoutine(VehicleRig rig, string label)
        {
            yield return WaitFixedSteps(SettleSteps);
            yield return WaitFixedSteps(StepsPerSecond); // let the settle bounce die out

            Vector3 startPosition = rig.Body.position;
            float startSpeed = PlanarSpeed(rig.Body);
            float maxDisplacement = 0f;
            float maxSpeed = 0f;
            int totalSteps = StationarySteerSeconds * StepsPerSecond;
            int phaseSteps = 2 * StepsPerSecond;
            int switchSteps = StepsPerSecond / 2;

            for (int i = 0; i < totalSteps; i++)
            {
                float steer;
                if (i < phaseSteps)
                {
                    steer = (i / switchSteps) % 2 == 0 ? 1f : -1f;
                }
                else
                {
                    float phase = (float)(i - phaseSteps) / phaseSteps; // 0..1
                    steer = phase < 0.5f ? Mathf.Lerp(-1f, 1f, phase * 2f) : Mathf.Lerp(1f, -1f, (phase - 0.5f) * 2f);
                }

                rig.Driver.Frame = new VehicleInputFrame(steer, 0f, 0f, false, false, false);
                yield return new WaitForFixedUpdate();

                Vector3 offset = rig.Body.position - startPosition;
                offset.y = 0f;
                maxDisplacement = Mathf.Max(maxDisplacement, offset.magnitude);
                maxSpeed = Mathf.Max(maxSpeed, PlanarSpeed(rig.Body));
            }

            rig.Driver.Frame = new VehicleInputFrame(0f, 0f, 0f, false, false, false);
            yield return WaitFixedSteps(StepsPerSecond / 2);

            Vector3 endOffset = rig.Body.position - startPosition;
            endOffset.y = 0f;
            float endDisplacement = endOffset.magnitude;
            float endSpeed = PlanarSpeed(rig.Body);
            Vector3 endVelocity = rig.Body.linearVelocity;
            Vector3 endAngular = rig.Body.angularVelocity;
            string measured = label + " stationary steering: startSpeed=" + startSpeed.ToString("0.000")
                + " m/s, endDisp=" + endDisplacement.ToString("0.000") + " m, maxDisp="
                + maxDisplacement.ToString("0.000") + " m, endSpeed=" + endSpeed.ToString("0.000")
                + " m/s, maxSpeed=" + maxSpeed.ToString("0.000") + " m/s, endVel=("
                + endVelocity.x.ToString("0.000") + "," + endVelocity.y.ToString("0.000") + ","
                + endVelocity.z.ToString("0.000") + ") endAng=(" + endAngular.x.ToString("0.000") + ","
                + endAngular.y.ToString("0.000") + "," + endAngular.z.ToString("0.000") + ")";
            Debug.Log("[RoadCombat.Creep] " + measured);

            Assert.That(endDisplacement, Is.LessThan(MaxStationaryDisplacement), measured);
            Assert.That(maxDisplacement, Is.LessThan(MaxStationaryDisplacement), measured);
            Assert.That(endSpeed, Is.LessThan(MaxStationarySpeed), measured);
        }

        // --- 11. Coasting: releasing throttle slows the car, not instantly and not never ---

        private const float CoastStartSpeed = 15f;       // m/s (~54 km/h)
        private const float CoastQuickCheckSpeed = 8f;   // still rolling 0.5 s after release
        private const float CoastSlowFraction = 0.7f;    // 3 s after release: < 70% of release speed
        private const float CoastStopSpeed = 0.2f;       // considered stopped (m/s)
        private const int CoastStopTimeoutSeconds = 15;

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenThrottleReleased_CoastsToStop()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return CoastRoutine(rig, "RaycastVehicle");
        }

        [UnityTest]
        public IEnumerator WheelColliderVehicle_WhenThrottleReleased_CoastsToStop()
        {
            VehicleRig rig = CreateWheelColliderRig();
            yield return CoastRoutine(rig, "WheelColliderVehicle");
        }

        private static IEnumerator CoastRoutine(VehicleRig rig, string label)
        {
            yield return WaitFixedSteps(SettleSteps);

            rig.Driver.Frame = new VehicleInputFrame(0f, 1f, 0f, false, false, false);
            int accelSteps = 0;
            while (rig.Body.linearVelocity.z < CoastStartSpeed && accelSteps < 6 * StepsPerSecond)
            {
                yield return new WaitForFixedUpdate();
                accelSteps++;
            }

            float releaseSpeed = rig.Body.linearVelocity.z;
            Assert.That(releaseSpeed, Is.GreaterThanOrEqualTo(CoastStartSpeed - 0.5f),
                label + ": setup must reach ~15 m/s, got " + releaseSpeed.ToString("0.0"));

            rig.Driver.Frame = new VehicleInputFrame(0f, 0f, 0f, false, false, false);

            yield return WaitFixedSteps(StepsPerSecond / 2);
            float halfSecondSpeed = rig.Body.linearVelocity.z;

            yield return WaitFixedSteps(StepsPerSecond * 5 / 2); // 3 s after release total
            float threeSecondSpeed = rig.Body.linearVelocity.z;

            int stopSteps = 0;
            while (rig.Body.linearVelocity.z > CoastStopSpeed && stopSteps < (CoastStopTimeoutSeconds - 3) * StepsPerSecond)
            {
                yield return new WaitForFixedUpdate();
                stopSteps++;
            }
            float stopSeconds = 3f + (float)stopSteps / StepsPerSecond;
            float endSpeed = rig.Body.linearVelocity.z;
            float endDisplacement = Mathf.Abs(rig.Body.position.z);
            float decel = (releaseSpeed - threeSecondSpeed) / 3f;
            float predicted20 = decel > 0.01f ? 20f / decel : float.PositiveInfinity;

            string measured = label + " coast: release=" + releaseSpeed.ToString("0.0") + " m/s, @0.5s="
                + halfSecondSpeed.ToString("0.0") + " m/s, @3s=" + threeSecondSpeed.ToString("0.0")
                + " m/s (" + (threeSecondSpeed / releaseSpeed * 100f).ToString("0") + "% of release), stopped in "
                + stopSeconds.ToString("0.0") + " s at endSpeed=" + endSpeed.ToString("0.000")
                + " m/s, mean decel=" + decel.ToString("0.00") + " m/s^2, est. 20 m/s stop ~"
                + predicted20.ToString("0.0") + " s";
            Debug.Log("[RoadCombat.Coast] " + measured);

            Assert.That(halfSecondSpeed, Is.GreaterThan(CoastQuickCheckSpeed),
                label + ": release must not stop the car instantly; " + measured);
            Assert.That(threeSecondSpeed, Is.LessThan(releaseSpeed * CoastSlowFraction),
                label + ": rolling resistance must slow the car; " + measured);
            Assert.That(threeSecondSpeed, Is.GreaterThan(0f),
                label + ": coasting must not reverse direction; " + measured);
            Assert.That(endSpeed, Is.LessThanOrEqualTo(CoastStopSpeed),
                label + ": car must coast to a stop within " + CoastStopTimeoutSeconds + " s; " + measured);
            Assert.That(endDisplacement, Is.GreaterThan(1f),
                label + ": car must actually coast some distance before stopping; " + measured);
        }

        // --- 12. Analog stick steering with thumb wobble must not throttle the car ---

        /// <summary>
        /// Owner playtest round 5: dragging the stick left/right while parked moved the car. A thumb
        /// drifting up ~15% of the radius while steering must not produce throttle, so the composed
        /// input frame stays at zero throttle and the car stays put.
        /// </summary>
        [UnityTest]
        public IEnumerator RaycastVehicle_WhenStickSteersWithVerticalWobble_DoesNotCreep()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return StickWobbleRoutine(rig, "RaycastVehicle");
        }

        [UnityTest]
        public IEnumerator WheelColliderVehicle_WhenStickSteersWithVerticalWobble_DoesNotCreep()
        {
            VehicleRig rig = CreateWheelColliderRig();
            yield return StickWobbleRoutine(rig, "WheelColliderVehicle");
        }

        private static IEnumerator StickWobbleRoutine(VehicleRig rig, string label)
        {
            yield return WaitFixedSteps(SettleSteps);
            yield return WaitFixedSteps(StepsPerSecond);

            Vector3 startPosition = rig.Body.position;
            float radius = SteerStickMath.DefaultRadius;
            const float wobble = 0.15f; // thumb drifts 15% of the radius up while steering sideways
            float wobbleY = wobble * radius;
            float maxThrottle = 0f;
            var state = new TouchInputState();
            int totalSteps = StationarySteerSeconds * StepsPerSecond;
            int switchSteps = StepsPerSecond / 2;

            for (int i = 0; i < totalSteps; i++)
            {
                float offsetX = (i / switchSteps) % 2 == 0 ? radius : -radius;
                float steer = SteerStickMath.Evaluate(
                    offsetX, radius, SteerStickMath.DefaultSteerDeadzone, SteerStickMath.DefaultResponseExponent);
                SteerStickMath.EvaluateDrive(
                    wobbleY, radius, SteerStickMath.DefaultThrottleDeadzone, SteerStickMath.DefaultBrakeDeadzone,
                    SteerStickMath.DefaultResponseExponent, out float throttle, out float brake);
                maxThrottle = Mathf.Max(maxThrottle, throttle);
                state.SetStick(7, steer, throttle, brake);
                rig.Driver.Frame = state.Compose();
                yield return new WaitForFixedUpdate();
            }

            state.ReleaseStick(7);
            rig.Driver.Frame = VehicleInputFrame.Neutral;
            yield return WaitFixedSteps(StepsPerSecond / 2);

            Vector3 endOffset = rig.Body.position - startPosition;
            endOffset.y = 0f;
            float endDisplacement = endOffset.magnitude;
            float endSpeed = PlanarSpeed(rig.Body);
            string measured = label + " stick wobble: maxThrottle=" + maxThrottle.ToString("0.000")
                + ", endDisp=" + endDisplacement.ToString("0.000") + " m, endSpeed="
                + endSpeed.ToString("0.000") + " m/s";
            Debug.Log("[RoadCombat.StickCreep] " + measured);

            Assert.That(maxThrottle, Is.EqualTo(0f), label + ": horizontal stick steering with 15% up wobble must not throttle; " + measured);
            Assert.That(endDisplacement, Is.LessThan(MaxStationaryDisplacement), measured);
            Assert.That(endSpeed, Is.LessThan(MaxStationarySpeed), measured);
        }

        private static float PlanarSpeed(Rigidbody body)
        {
            Vector3 v = body.linearVelocity;
            v.y = 0f;
            return v.magnitude;
        }

        // --- 13. Airborne/landing feel (owner round 7, plan §8.6) ---

        private const float DropSettleSeconds = 2f;
        private const float DropBounceThreshold = 0.35f; // m/s vertical speed that counts as a bounce

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenDroppedFrom2m_LandsSoftlyAndStaysUpright()
        {
            VehicleRig rig = CreateRaycastRig(RaycastDrop2mSpawnHeight);
            yield return DropRoutine(rig, "RaycastVehicle", 2f);
        }

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenDroppedFrom5m_LandsSoftlyAndStaysUpright()
        {
            VehicleRig rig = CreateRaycastRig(RaycastDrop5mSpawnHeight);
            yield return DropRoutine(rig, "RaycastVehicle", 5f);
        }

        [UnityTest]
        public IEnumerator WheelColliderVehicle_WhenDroppedFrom2m_LandsSoftlyAndStaysUpright()
        {
            VehicleRig rig = CreateWheelColliderRig(2f, true);
            yield return DropRoutine(rig, "WheelColliderVehicle", 2f);
        }

        [UnityTest]
        public IEnumerator WheelColliderVehicle_WhenDroppedFrom5m_LandsSoftlyAndStaysUpright()
        {
            VehicleRig rig = CreateWheelColliderRig(5f, true);
            yield return DropRoutine(rig, "WheelColliderVehicle", 5f);
        }

        /// <summary>
        /// Drop from a height onto flat ground with no input (plan §8.6): the body collider must never
        /// touch the ground (min clearance > 0), the landing must rebound visibly (round 10, owner:
        /// a real bounce) but at most twice (vertical velocity sign changes above 0.35 m/s), no wheel
        /// may launch more than 0.15 m off the ground, the car settles upright at the design rest
        /// height within 2 s of touchdown.
        /// </summary>
        private static IEnumerator DropRoutine(VehicleRig rig, string label, float dropHeight)
        {
            float dt = Time.fixedDeltaTime; // controllers set 1/30 s in Awake
            bool touched = false;
            float time = 0f;
            float touchdownTime = 0f;
            float minClearance = float.MaxValue;
            float minUpright = 1f;
            float peakFallSpeed = 0f;
            float peakCompression = 0f;
            int bounces = 0;
            int lastSign = 0;
            float uprightAt2s = 0f;
            float speedAt2s = float.MaxValue;
            bool sampledAt2s = false;
            // Round 8: post-squash rebound amplitude = highest body y reached after touchdown
            // minus the settled rest height, plus the squash depth and peak upward speed.
            float minBodyY = float.MaxValue;
            float maxBodyY = float.MinValue;
            float maxUpwardSpeed = 0f;
            float maxWheelRise = 0f;

            int maxSteps = 12 * StepsPerSecond;
            for (int i = 0; i < maxSteps; i++)
            {
                yield return new WaitForFixedUpdate();
                time += dt;

                Vector3 velocity = rig.Body.linearVelocity;
                float upright = Vector3.Dot(rig.Body.transform.up, Vector3.up);
                minUpright = Mathf.Min(minUpright, upright);
                minClearance = Mathf.Min(minClearance, LowestBodyPointY(rig.Body));

                float compression = MeasureCompression(rig);
                if (!touched)
                {
                    if (compression > 0.001f)
                    {
                        touched = true;
                        touchdownTime = time;
                        // Round 8: the car arrives falling, so seed the sign with -1; the first
                        // upward velocity above the threshold is the first rebound cycle.
                        lastSign = -1;
                    }
                    else
                    {
                        peakFallSpeed = Mathf.Max(peakFallSpeed, -velocity.y);
                    }
                }
                else
                {
                    peakCompression = Mathf.Max(peakCompression, compression);
                    float bodyY = rig.Body.position.y;
                    if (bodyY < minBodyY) minBodyY = bodyY;
                    if (bodyY > maxBodyY) maxBodyY = bodyY;
                    if (velocity.y > maxUpwardSpeed) maxUpwardSpeed = velocity.y;
                    maxWheelRise = Mathf.Max(maxWheelRise, MaxWheelBottomY(rig));
                    float sinceTouchdown = time - touchdownTime;
                    if (sinceTouchdown <= DropSettleSeconds)
                    {
                        if (Mathf.Abs(velocity.y) > DropBounceThreshold)
                        {
                            int sign = velocity.y > 0f ? 1 : -1;
                            if (lastSign != 0 && sign != lastSign) bounces++;
                            lastSign = sign;
                        }
                    }
                    else if (!sampledAt2s)
                    {
                        sampledAt2s = true;
                        uprightAt2s = upright;
                        speedAt2s = Mathf.Sqrt(PlanarSpeed(rig.Body) * PlanarSpeed(rig.Body) + velocity.y * velocity.y);
                    }
                    else if (sinceTouchdown >= DropSettleSeconds + 1f)
                    {
                        break;
                    }
                }
            }

            float settledBodyY = rig.Body.position.y;
            float reboundAmplitude = maxBodyY - settledBodyY;
            float squashDepth = settledBodyY - minBodyY;
            float telemetryAirtime = rig.Raycast != null ? rig.Raycast.LastAirtime : rig.WheelColliders.LastAirtime;
            float telemetryPeakCompression = rig.Raycast != null ? rig.Raycast.LastLandingPeakCompression : rig.WheelColliders.LastLandingPeakCompression;
            int telemetryBounces = rig.Raycast != null ? rig.Raycast.LastLandingBounceCount : rig.WheelColliders.LastLandingBounceCount;
            float telemetryForce = rig.Raycast != null ? rig.Raycast.LastLandingPeakForce : rig.WheelColliders.LastLandingPeakForce;
            float restLength = rig.Raycast != null
                ? rig.Raycast.suspensionRestLength
                : (rig.WheelColliders.wheels != null && rig.WheelColliders.wheels.Length > 0 ? rig.WheelColliders.wheels[0].suspensionDistance : 0f);
            int recovers = rig.Raycast != null ? rig.Raycast.RecoverCount : rig.WheelColliders.RecoverCount;
            float endUpright = Vector3.Dot(rig.Body.transform.up, Vector3.up);
            float endVerticalSpeed = Mathf.Abs(rig.Body.linearVelocity.y);
            bool finite = !float.IsNaN(rig.Body.position.y) && !float.IsNaN(rig.Body.linearVelocity.y);
            float expectedRestY = rig.Raycast != null ? RaycastRestRootHeight : WheelColliderRestRootHeight;

            string measured = label + " drop " + dropHeight.ToString("0.0") + "m: touched=" + touched
                + " @" + touchdownTime.ToString("0.00") + "s, air=" + telemetryAirtime.ToString("0.00")
                + "s, fall=" + peakFallSpeed.ToString("0.0") + " m/s, peakComp=" + peakCompression.ToString("0.000")
                + "m (" + (restLength > 0f ? (peakCompression / restLength * 100f).ToString("0") : "?") + "% of "
                + restLength.ToString("0.00") + "m travel, telemetry " + telemetryPeakCompression.ToString("0.000")
                + "m), peakForce=" + (telemetryForce / 1000f).ToString("0.0") + "kN, bounce=" + bounces
                + " (telemetry " + telemetryBounces + "), reboundAmp=" + reboundAmplitude.ToString("0.000")
                + "m squash=" + squashDepth.ToString("0.000") + "m maxUpSpeed=" + maxUpwardSpeed.ToString("0.00")
                + "m/s settledY=" + settledBodyY.ToString("0.000") + " (design rest " + expectedRestY.ToString("0.000")
                + "), wheelRise=" + maxWheelRise.ToString("0.000") + "m, minClearance=" + minClearance.ToString("0.000")
                + "m, minUpright=" + minUpright.ToString("0.00") + ", upright@2s=" + uprightAt2s.ToString("0.000")
                + ", speed@2s=" + speedAt2s.ToString("0.00") + " m/s, endUpright=" + endUpright.ToString("0.000")
                + ", endVerticalSpeed=" + endVerticalSpeed.ToString("0.000") + " m/s, recovers=" + recovers;
            Debug.Log("[RoadCombat.Drop] " + measured);

            Assert.That(touched, Is.True, measured + " — the drop never touched the ground");
            Assert.That(minClearance, Is.GreaterThan(0f), measured + " — the body collider must not touch the ground");
            Assert.That(peakCompression, Is.LessThan(restLength * 0.98f),
                measured + " — the bump stop must catch the landing before full travel");
            Assert.That(bounces, Is.InRange(1, 2),
                measured + " — landing must rebound once and settle (1..2 cycles, no pogo)");
            // Round 10 (owner: landing still felt stiff, no bounce like a car dropping from height):
            // raised from 0.025 m. Measured with the round 10 soft rebound damping: 2 m drop 0.100 m
            // (raycast) / 0.111 m (wheelcollider), 5 m drop 0.135 m / 0.131 m.
            Assert.That(reboundAmplitude, Is.GreaterThanOrEqualTo(0.06f),
                measured + " — landing must give a clearly visible rebound (>= 6 cm body rise after the squash)");
            Assert.That(maxWheelRise, Is.LessThanOrEqualTo(0.15f),
                measured + " — wheels must not launch off the ground (> 0.15 m) after the landing");
            Assert.That(Mathf.Abs(settledBodyY - expectedRestY), Is.LessThanOrEqualTo(0.01f),
                measured + " — must settle at the design rest height (body mesh then sits at world y = 0)");
            Assert.That(uprightAt2s, Is.GreaterThan(0.95f), measured + " — must settle upright within 2 s");
            Assert.That(speedAt2s, Is.LessThan(0.25f), measured + " — must settle within 2 s");
            Assert.That(minUpright, Is.GreaterThan(0.8f), measured + " — the drop must not tip the car");
            Assert.That(endUpright, Is.GreaterThan(0.95f), measured + " — must stay upright after settling");
            Assert.That(endVerticalSpeed, Is.LessThan(0.15f), measured + " — must not keep bouncing");
            Assert.That(recovers, Is.EqualTo(0), measured);
            Assert.That(finite, Is.True, measured + " — no NaN after landing");
        }

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenJumpingRamp_PitchesNoseDownNaturally()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return RampPitchRoutine(rig, "RaycastVehicle");
        }

        [UnityTest]
        public IEnumerator WheelColliderVehicle_WhenJumpingRamp_PitchesNoseDownNaturally()
        {
            VehicleRig rig = CreateWheelColliderRig(WheelColliderSpawnHeight, true);
            yield return RampPitchRoutine(rig, "WheelColliderVehicle");
        }

        /// <summary>
        /// Full throttle off the spike ramp's 12 deg, 18 m ramp (lip ~3.7 m): the longest airborne
        /// span is measured from takeoff to landing. With the upright assist's tilt deadband the car
        /// must pitch its nose down along the arc (pitch delta > 3 deg nose-down) while still landing
        /// upright on its wheels.
        /// </summary>
        private static IEnumerator RampPitchRoutine(VehicleRig rig, string label)
        {
            const float rampPitch = 12f;
            const float rampLength = 18f;
            float rampY = rampLength * 0.5f * Mathf.Sin(rampPitch * Mathf.Deg2Rad) - 0.5f * Mathf.Cos(rampPitch * Mathf.Deg2Rad);
            rig.Ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rig.Ramp.name = "TestRamp";
            rig.Ramp.transform.position = new Vector3(0f, rampY, 30f);
            rig.Ramp.transform.rotation = Quaternion.Euler(-rampPitch, 0f, 0f);
            rig.Ramp.transform.localScale = new Vector3(14f, 1f, rampLength);

            yield return WaitFixedSteps(SettleSteps);
            rig.Driver.Frame = new VehicleInputFrame(0f, 1f, 0f, false, false, false);

            float dt = Time.fixedDeltaTime;
            bool airborne = false;
            int spanSteps = 0;
            float spanStartPitch = 0f;
            float spanStartHeight = 0f;
            float spanPeakHeight = 0f;
            float spanPeakFall = 0f;
            float bestAirtime = 0f;
            float bestStartPitch = 0f;
            float bestLandingPitch = 0f;
            float bestPeakHeight = 0f;
            float bestPeakFall = 0f;
            float minUpright = 1f;
            int spans = 0;

            for (int i = 0; i < 5 * StepsPerSecond; i++)
            {
                yield return new WaitForFixedUpdate();
                minUpright = Mathf.Min(minUpright, Vector3.Dot(rig.Body.transform.up, Vector3.up));
                float pitch = PitchDegrees(rig.Body);
                if (IsAirborne(rig))
                {
                    if (!airborne)
                    {
                        airborne = true;
                        spanSteps = 0;
                        spanStartPitch = pitch;
                        spanStartHeight = rig.Body.position.y;
                        spanPeakHeight = 0f;
                        spanPeakFall = 0f;
                    }
                    spanSteps++;
                    spanPeakHeight = Mathf.Max(spanPeakHeight, rig.Body.position.y - spanStartHeight);
                    spanPeakFall = Mathf.Max(spanPeakFall, -rig.Body.linearVelocity.y);
                }
                else if (airborne)
                {
                    airborne = false;
                    spans++;
                    float duration = spanSteps * dt;
                    if (duration > bestAirtime)
                    {
                        bestAirtime = duration;
                        bestStartPitch = spanStartPitch;
                        bestLandingPitch = pitch;
                        bestPeakHeight = spanPeakHeight;
                        bestPeakFall = spanPeakFall;
                    }
                }
            }

            rig.Driver.Frame = VehicleInputFrame.Neutral;
            yield return WaitFixedSteps(2 * StepsPerSecond);

            float endUpright = Vector3.Dot(rig.Body.transform.up, Vector3.up);
            int recovers = rig.Raycast != null ? rig.Raycast.RecoverCount : rig.WheelColliders.RecoverCount;
            float telemetryAirtime = rig.Raycast != null ? rig.Raycast.LastAirtime : rig.WheelColliders.LastAirtime;
            float telemetryPeakHeight = rig.Raycast != null ? rig.Raycast.LastPeakHeight : rig.WheelColliders.LastPeakHeight;
            float telemetryPeakFall = rig.Raycast != null ? rig.Raycast.LastPeakFallSpeed : rig.WheelColliders.LastPeakFallSpeed;
            float telemetryPitchDelta = rig.Raycast != null ? rig.Raycast.LastLandingPitchDelta : rig.WheelColliders.LastLandingPitchDelta;
            float pitchDelta = bestLandingPitch - bestStartPitch;

            string measured = label + " ramp pitch: spans=" + spans + ", airtime=" + bestAirtime.ToString("0.00")
                + "s (telemetry " + telemetryAirtime.ToString("0.00") + "s), takeoffPitch=" + bestStartPitch.ToString("0.0")
                + "deg, landingPitch=" + bestLandingPitch.ToString("0.0") + "deg, pitchDelta=" + pitchDelta.ToString("0.0")
                + "deg (telemetry " + telemetryPitchDelta.ToString("0.0") + "deg), peakHeight=" + bestPeakHeight.ToString("0.00")
                + "m (telemetry " + telemetryPeakHeight.ToString("0.00") + "m), peakFall=" + bestPeakFall.ToString("0.0")
                + "m/s (telemetry " + telemetryPeakFall.ToString("0.0") + "m/s), minUpright=" + minUpright.ToString("0.00")
                + ", endUpright=" + endUpright.ToString("0.00") + ", recovers=" + recovers;
            Debug.Log("[RoadCombat.RampPitch] " + measured);

            Assert.That(bestAirtime, Is.GreaterThan(0.2f), measured + " — setup must fly off the ramp");
            Assert.That(pitchDelta, Is.LessThan(-3f), measured + " — the nose must drop naturally in flight");
            Assert.That(endUpright, Is.GreaterThan(0.9f), measured + " — must still land upright");
            Assert.That(minUpright, Is.GreaterThan(0.3f), measured + " — must not tip past ~72 deg");
            Assert.That(recovers, Is.EqualTo(0), measured);
        }

        private static bool IsAirborne(VehicleRig rig)
        {
            return rig.Raycast != null ? rig.Raycast.IsAirborne : rig.WheelColliders.IsAirborne;
        }

        private static float MeasureCompression(VehicleRig rig)
        {
            return rig.Raycast != null ? rig.Raycast.CurrentMaxCompression : rig.WheelColliders.CurrentMaxCompression;
        }

        /// <summary>Highest visual wheel bottom (tyre contact point) above the y = 0 ground plane.</summary>
        private static float MaxWheelBottomY(VehicleRig rig)
        {
            float max = 0f;
            if (rig.Raycast != null)
            {
                Transform[] wheels = rig.Raycast.visualWheels;
                if (wheels == null) return 0f;
                for (int i = 0; i < wheels.Length; i++)
                {
                    if (wheels[i] == null) continue;
                    max = Mathf.Max(max, wheels[i].position.y - rig.Raycast.wheelRadius);
                }
                return max;
            }
            WheelColliderVehicle vehicle = rig.WheelColliders;
            if (vehicle == null || vehicle.visualWheels == null || vehicle.wheels == null) return 0f;
            int count = Mathf.Min(vehicle.visualWheels.Length, vehicle.wheels.Length);
            for (int i = 0; i < count; i++)
            {
                if (vehicle.visualWheels[i] == null || vehicle.wheels[i] == null) continue;
                max = Mathf.Max(max, vehicle.visualWheels[i].position.y - vehicle.wheels[i].radius);
            }
            return max;
        }

        private static float PitchDegrees(Rigidbody body)
        {
            return Mathf.Asin(Mathf.Clamp(body.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// Lowest point of the body collider above the y = 0 ground plane: the min y of the box's
        /// world-space bounds, exact for a rotated box.
        /// </summary>
        private static float LowestBodyPointY(Rigidbody body)
        {
            BoxCollider box = body.GetComponent<BoxCollider>();
            if (box == null) return body.position.y;
            return box.bounds.min.y;
        }

        // --- 14. Visual wheels stay under the fender line (owner round 8) ---

        /// <summary>
        /// Round 8 owner report: when the suspension compressed, the visual wheels poked through
        /// the top of the car body. Both controllers clamp only the VISUAL wheel hub below the
        /// fender line (round 10: the body's lowest surface above the wheels, 0.9108 m above the
        /// ground; 0.0463 m raycast where the hub is the mesh centre, 0.1354 m WheelCollider where
        /// the clamp targets the 0.45 m hub carrying the FBX mesh offset -0.1023 m, so the clamped
        /// MESH top is that surface in both cases); physics travel is unchanged. Checks settle,
        /// hard cornering, the 12 deg ramp jump and a 5 m drop: every visual wheel top (root-local
        /// centre.y + radius) must stay at or below the fender line.
        /// </summary>
        [UnityTest]
        public IEnumerator RaycastVehicle_VisualWheelsStayBelowFenderLine_InSettleCornerJumpAndDrop()
        {
            yield return FenderLineRoutine(true);
        }

        [UnityTest]
        public IEnumerator WheelColliderVehicle_VisualWheelsStayBelowFenderLine_InSettleCornerJumpAndDrop()
        {
            yield return FenderLineRoutine(false);
        }

        private IEnumerator FenderLineRoutine(bool raycast)
        {
            string label = raycast ? "RaycastVehicle" : "WheelColliderVehicle";
            float fenderLine = raycast ? RaycastFenderLineY : WheelColliderFenderLineY;

            // 1. Settle from spawn.
            VehicleRig rig = raycast ? CreateRaycastRig() : CreateWheelColliderRig();
            yield return null; // let LateUpdate apply the first visual pose
            float settleMax = float.MinValue;
            for (int i = 0; i < 2 * StepsPerSecond; i++)
            {
                yield return new WaitForFixedUpdate();
                // Skip the first few frames (the Raycast rig starts its wheel transforms at the
                // mount until the first suspension solve); measure the actual settle.
                if (i >= 5) settleMax = Mathf.Max(settleMax, MaxVisualWheelTopLocalY(rig));
            }

            // 2. Hard cornering at speed (full throttle then full steer + throttle).
            rig.Driver.Frame = new VehicleInputFrame(0f, 1f, 0f, false, false, false);
            yield return WaitFixedSteps(3 * StepsPerSecond / 2);
            rig.Driver.Frame = new VehicleInputFrame(1f, 1f, 0f, false, false, false);
            float cornerMax = float.MinValue;
            for (int i = 0; i < 2 * StepsPerSecond; i++)
            {
                yield return new WaitForFixedUpdate();
                cornerMax = Mathf.Max(cornerMax, MaxVisualWheelTopLocalY(rig));
            }
            DestroyActiveRig();

            // 3. Ramp jump (same 12 deg, 18 m ramp as the jump tests).
            rig = raycast ? CreateRaycastRig() : CreateWheelColliderRig();
            yield return null;
            const float rampPitch = 12f;
            const float rampLength = 18f;
            float rampY = rampLength * 0.5f * Mathf.Sin(rampPitch * Mathf.Deg2Rad)
                - 0.5f * Mathf.Cos(rampPitch * Mathf.Deg2Rad);
            rig.Ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rig.Ramp.name = "TestRamp";
            rig.Ramp.transform.position = new Vector3(0f, rampY, 30f);
            rig.Ramp.transform.rotation = Quaternion.Euler(-rampPitch, 0f, 0f);
            rig.Ramp.transform.localScale = new Vector3(14f, 1f, rampLength);
            yield return WaitFixedSteps(SettleSteps);
            rig.Driver.Frame = new VehicleInputFrame(0f, 1f, 0f, false, false, false);
            float jumpMax = float.MinValue;
            for (int i = 0; i < 6 * StepsPerSecond; i++)
            {
                yield return new WaitForFixedUpdate();
                jumpMax = Mathf.Max(jumpMax, MaxVisualWheelTopLocalY(rig));
            }
            DestroyActiveRig();

            // 4. 5 m drop onto flat ground.
            rig = raycast ? CreateRaycastRig(RaycastDrop5mSpawnHeight) : CreateWheelColliderRig(5f, true);
            yield return null;
            float dropMax = float.MinValue;
            for (int i = 0; i < 4 * StepsPerSecond; i++)
            {
                yield return new WaitForFixedUpdate();
                dropMax = Mathf.Max(dropMax, MaxVisualWheelTopLocalY(rig));
            }
            DestroyActiveRig();

            string measured = label + " visual wheel top vs fender line " + fenderLine.ToString("0.000")
                + "m: settle=" + settleMax.ToString("0.000") + "m, corner=" + cornerMax.ToString("0.000")
                + "m, rampJump=" + jumpMax.ToString("0.000") + "m, drop5m=" + dropMax.ToString("0.000") + "m";
            Debug.Log("[RoadCombat.Fender] " + measured);

            float limit = fenderLine + FenderTolerance;
            Assert.That(settleMax, Is.LessThanOrEqualTo(limit), measured + " — settle poked above the fender line");
            Assert.That(cornerMax, Is.LessThanOrEqualTo(limit), measured + " — cornering poked above the fender line");
            Assert.That(jumpMax, Is.LessThanOrEqualTo(limit), measured + " — ramp landing poked above the fender line");
            Assert.That(dropMax, Is.LessThanOrEqualTo(limit), measured + " — 5 m drop poked above the fender line");
        }

        private static float MaxVisualWheelTopLocalY(VehicleRig rig)
        {
            Transform root = rig.Root.transform;
            float max = float.MinValue;
            if (rig.Raycast != null)
            {
                Transform[] wheels = rig.Raycast.visualWheels;
                float radius = rig.Raycast.wheelRadius;
                for (int i = 0; i < wheels.Length; i++)
                {
                    if (wheels[i] == null) continue;
                    Vector3 local = root.InverseTransformPoint(wheels[i].position);
                    max = Mathf.Max(max, local.y + radius);
                }
            }
            else
            {
                WheelColliderVehicle vehicle = rig.WheelColliders;
                for (int i = 0; i < vehicle.visualWheels.Length; i++)
                {
                    if (vehicle.visualWheels[i] == null || vehicle.wheels[i] == null) continue;
                    Vector3 local = root.InverseTransformPoint(vehicle.visualWheels[i].position);
                    max = Mathf.Max(max, local.y + vehicle.wheels[i].radius);
                }
            }
            return max;
        }

        // --- 15. Braking distance and stability (owner round 11: front-only brakes) ---

        private const float BrakeMeasureSpeed15 = 15f;
        private const float BrakeMeasureSpeed25 = 25f;
        private const int BrakeMeasureTimeoutSteps = 10 * StepsPerSecond;

        [UnityTest]
        public IEnumerator BrakingStraight_RaycastVehicle_StopsStably()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return BrakingStraightRoutine(rig, "RaycastVehicle");
        }

        [UnityTest]
        public IEnumerator BrakingStraight_WheelColliderVehicle_StopsStably()
        {
            VehicleRig rig = CreateWheelColliderRig();
            yield return BrakingStraightRoutine(rig, "WheelColliderVehicle");
        }

        /// <summary>
        /// Full throttle to ~15 and ~25 m/s, then full brake straight: logs the stopping distance,
        /// mean deceleration, heading drift, body slip and upright and asserts the car stops in a
        /// straight line without spinning or tipping.
        /// </summary>
        private static IEnumerator BrakingStraightRoutine(VehicleRig rig, string label)
        {
            yield return WaitFixedSteps(SettleSteps);
            float[] targets = { BrakeMeasureSpeed15, BrakeMeasureSpeed25 };
            for (int t = 0; t < targets.Length; t++)
            {
                float target = targets[t];
                rig.Driver.Frame = new VehicleInputFrame(0f, 1f, 0f, false, false, false);
                int accelSteps = 0;
                while (rig.Body.linearVelocity.z < target && accelSteps < 8 * StepsPerSecond)
                {
                    yield return new WaitForFixedUpdate();
                    accelSteps++;
                }

                float startSpeed = rig.Body.linearVelocity.z;
                Assert.That(startSpeed, Is.GreaterThanOrEqualTo(target - 1f),
                    label + ": setup must reach ~" + target.ToString("0") + " m/s, got " + startSpeed.ToString("0.0"));
                Vector3 startPosition = rig.Body.position;
                Vector3 flatForward = rig.Body.transform.forward;
                flatForward.y = 0f;
                flatForward.Normalize();
                float startHeading = PlanarHeading(rig.Body);

                rig.Driver.Frame = new VehicleInputFrame(0f, 0f, 1f, false, false, false);

                bool stopped = false;
                int stopSteps = 0;
                float maxSlip = 0f;
                float minUpright = 1f;
                float maxLateral = 0f;
                float maxLurch = 0f;
                float previousSpeed = startSpeed;
                for (int i = 0; i < BrakeMeasureTimeoutSteps; i++)
                {
                    yield return new WaitForFixedUpdate();
                    stopSteps = i + 1;
                    Vector3 velocity = rig.Body.linearVelocity;
                    minUpright = Mathf.Min(minUpright, Vector3.Dot(rig.Body.transform.up, Vector3.up));
                    if (velocity.z > previousSpeed + 0.01f && previousSpeed > 1f)
                    {
                        maxLurch = Mathf.Max(maxLurch, velocity.z - previousSpeed);
                    }
                    previousSpeed = velocity.z;
                    Vector3 planar = new Vector3(velocity.x, 0f, velocity.z);
                    if (planar.magnitude > 2f)
                    {
                        Vector3 forward = rig.Body.transform.forward;
                        forward.y = 0f;
                        maxSlip = Mathf.Max(maxSlip, Vector3.Angle(forward, planar));
                    }
                    maxLateral = Mathf.Max(maxLateral, Mathf.Abs(Vector3.Dot(rig.Body.position - startPosition, rig.Body.transform.right)));
                    if (velocity.z <= 0.1f)
                    {
                        stopped = true;
                        break;
                    }
                }

                float stopSeconds = (float)stopSteps / StepsPerSecond;
                float stopDistance = Vector3.Dot(rig.Body.position - startPosition, flatForward);
                float headingDrift = Mathf.Abs(Mathf.DeltaAngle(startHeading, PlanarHeading(rig.Body)));
                float meanDecel = startSpeed / Mathf.Max(0.01f, stopSeconds);
                int recovers = rig.Raycast != null ? rig.Raycast.RecoverCount : rig.WheelColliders.RecoverCount;
                string measured = label + " brake straight from " + startSpeed.ToString("0.0")
                    + " m/s: stopDist=" + stopDistance.ToString("0.00") + " m in " + stopSeconds.ToString("0.00")
                    + " s (mean decel " + meanDecel.ToString("0.0") + " m/s^2), headingDrift="
                    + headingDrift.ToString("0.0") + " deg, maxSlip=" + maxSlip.ToString("0.0")
                    + " deg, maxLateral=" + maxLateral.ToString("0.00") + " m, minUpright="
                    + minUpright.ToString("0.00") + ", maxLurch=" + maxLurch.ToString("0.000")
                    + " m/s/step, recovers=" + recovers;
                Debug.Log("[RoadCombat.Brake] " + measured);

                Assert.That(stopped, Is.True, measured + " — must stop within the timeout");
                Assert.That(minUpright, Is.GreaterThan(0.9f), measured + " — must stay upright while braking");
                Assert.That(maxSlip, Is.LessThan(15f), measured + " — must not slide sideways while braking straight");
                Assert.That(maxLateral, Is.LessThan(1.5f), measured + " — must stop in a straight line");
                Assert.That(recovers, Is.EqualTo(0), measured);

                rig.Driver.Frame = VehicleInputFrame.Neutral;
                yield return WaitFixedSteps(StepsPerSecond / 2);
            }
        }

        [UnityTest]
        public IEnumerator BrakingInATurn_RaycastVehicle_StaysStable()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return BrakingInATurnRoutine(rig, "RaycastVehicle");
        }

        [UnityTest]
        public IEnumerator BrakingInATurn_WheelColliderVehicle_StaysStable()
        {
            VehicleRig rig = CreateWheelColliderRig();
            yield return BrakingInATurnRoutine(rig, "WheelColliderVehicle");
        }

        /// <summary>
        /// Accelerates to ~15 m/s, establishes a full-steer turn for 0.7 s and then holds full steer
        /// + full brake for up to 3 s: logs the peak slip, yaw rate, upright and heading change and
        /// asserts the car stays upright and does not spin (front-only braking should understeer).
        /// </summary>
        private static IEnumerator BrakingInATurnRoutine(VehicleRig rig, string label)
        {
            yield return WaitFixedSteps(SettleSteps);
            rig.Driver.Frame = new VehicleInputFrame(0f, 1f, 0f, false, false, false);
            int accelSteps = 0;
            while (rig.Body.linearVelocity.z < BrakeMeasureSpeed15 && accelSteps < 6 * StepsPerSecond)
            {
                yield return new WaitForFixedUpdate();
                accelSteps++;
            }
            float startSpeed = rig.Body.linearVelocity.z;
            Assert.That(startSpeed, Is.GreaterThanOrEqualTo(BrakeMeasureSpeed15 - 1f),
                label + ": setup must reach ~15 m/s, got " + startSpeed.ToString("0.0"));

            rig.Driver.Frame = new VehicleInputFrame(1f, 1f, 0f, false, false, false);
            yield return WaitFixedSteps(7 * StepsPerSecond / 10);
            float speedAtBrake = PlanarSpeed(rig.Body);
            float turnStartHeading = PlanarHeading(rig.Body);
            float previousHeading = turnStartHeading;

            rig.Driver.Frame = new VehicleInputFrame(1f, 0f, 1f, false, false, false);
            float maxSlip = 0f;
            float minUpright = 1f;
            float maxYawRate = 0f;
            float maxLateral = 0f;
            int steps = 0;
            bool stopped = false;
            for (int i = 0; i < 3 * StepsPerSecond; i++)
            {
                yield return new WaitForFixedUpdate();
                steps = i + 1;
                Vector3 velocity = rig.Body.linearVelocity;
                Vector3 forward = rig.Body.transform.forward;
                forward.y = 0f;
                float forwardSpeed = Vector3.Dot(velocity, forward);
                // The controller hands over to reverse drive below 1 m/s, so stop measuring the
                // braking phase once the car is no longer moving forward (avoids counting reverse).
                if (forwardSpeed <= 0.1f)
                {
                    stopped = true;
                    break;
                }
                float heading = PlanarHeading(rig.Body);
                float yawRate = Mathf.Abs(Mathf.DeltaAngle(previousHeading, heading)) * StepsPerSecond;
                previousHeading = heading;
                maxYawRate = Mathf.Max(maxYawRate, yawRate);
                minUpright = Mathf.Min(minUpright, Vector3.Dot(rig.Body.transform.up, Vector3.up));
                Vector3 planar = new Vector3(velocity.x, 0f, velocity.z);
                if (planar.magnitude > 2f && forwardSpeed > 0.5f)
                {
                    maxSlip = Mathf.Max(maxSlip, Vector3.Angle(forward, planar));
                    maxLateral = Mathf.Max(maxLateral, Mathf.Abs(Vector3.Dot(velocity, rig.Body.transform.right)));
                }
            }

            float yawDuringBrake = Mathf.Abs(Mathf.DeltaAngle(turnStartHeading, PlanarHeading(rig.Body)));
            float brakeSeconds = (float)steps / StepsPerSecond;
            int recovers = rig.Raycast != null ? rig.Raycast.RecoverCount : rig.WheelColliders.RecoverCount;
            string measured = label + " brake in a turn from " + speedAtBrake.ToString("0.0")
                + " m/s: brakeSeconds=" + brakeSeconds.ToString("0.00") + " s, stopped=" + stopped
                + ", yawDuringBrake=" + yawDuringBrake.ToString("0.0") + " deg, maxYawRate="
                + maxYawRate.ToString("0.0") + " deg/s, maxSlip=" + maxSlip.ToString("0.0")
                + " deg, maxLateral=" + maxLateral.ToString("0.00") + " m, minUpright="
                + minUpright.ToString("0.00") + ", recovers=" + recovers;
            Debug.Log("[RoadCombat.BrakeTurn] " + measured);

            Assert.That(stopped, Is.True, measured + " — must stop within 3 s while braking in a turn");
            Assert.That(minUpright, Is.GreaterThan(0.9f), measured + " — must stay upright braking in a turn");
            // Round 11 measured body slip during hard turn braking: 4-wheel brake 84.1 deg (raycast)
            // / 72.5 deg (WheelCollider); front-only 29.4 deg / 61.4 deg — understeer slide, no spin,
            // upright 1.00, 0 recovers. The WheelCollider front wheels lock and slide sideways in a
            // full-lock 19 m/s turn stop; the raycast car keeps its rear lateral grip.
            Assert.That(maxSlip, Is.LessThan(70f), measured + " — must not spin while braking in a turn");
            Assert.That(recovers, Is.EqualTo(0), measured);

            rig.Driver.Frame = VehicleInputFrame.Neutral;
            yield return WaitFixedSteps(StepsPerSecond / 2);
        }

        // --- 16. Brake and reverse lights (owner round 11) ---

        private static bool VehicleIsBraking(VehicleRig rig)
        {
            return rig.Raycast != null ? rig.Raycast.IsBraking : rig.WheelColliders.IsBraking;
        }

        private static bool VehicleIsReversing(VehicleRig rig)
        {
            return rig.Raycast != null ? rig.Raycast.IsReversing : rig.WheelColliders.IsReversing;
        }

        /// <summary>
        /// Wires a VehicleLights component onto an already-built rig with two renderers using URP
        /// Lit materials that carry the _EMISSION keyword (mirroring the scene's lamp materials).
        /// </summary>
        private static VehicleLights AttachTestLights(VehicleRig rig)
        {
            rig.Root.SetActive(false);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Assert.That(lit, Is.Not.Null, "URP Lit shader must be available in the Editor for the lamp test materials");

            var tailGo = new GameObject("TestTailLights");
            tailGo.transform.SetParent(rig.Root.transform, false);
            var tailRenderer = tailGo.AddComponent<MeshRenderer>();
            var tailMaterial = new Material(lit) { name = "TestTailLights" };
            tailMaterial.EnableKeyword("_EMISSION");
            tailMaterial.SetColor("_EmissionColor", new Color(0.18f, 0.02f, 0.015f, 1f));
            tailRenderer.sharedMaterial = tailMaterial;

            var reverseGo = new GameObject("TestReverseLights");
            reverseGo.transform.SetParent(rig.Root.transform, false);
            var reverseRenderer = reverseGo.AddComponent<MeshRenderer>();
            var reverseMaterial = new Material(lit) { name = "TestReverseLights" };
            reverseMaterial.EnableKeyword("_EMISSION");
            reverseMaterial.SetColor("_EmissionColor", Color.black);
            reverseRenderer.sharedMaterial = reverseMaterial;

            var lights = rig.Root.AddComponent<VehicleLights>();
            lights.vehicleBehaviour = rig.Raycast != null ? (MonoBehaviour)rig.Raycast : rig.WheelColliders;
            lights.tailLightsRenderer = tailRenderer;
            lights.reverseLightsRenderer = reverseRenderer;
            rig.Root.SetActive(true);
            rig.Lights = lights;
            return lights;
        }

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenBrakingThenReversing_ShowsBrakeThenReverseLights()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return BrakeAndReverseLightsRoutine(rig, "RaycastVehicle");
        }

        [UnityTest]
        public IEnumerator WheelColliderVehicle_WhenBrakingThenReversing_ShowsBrakeThenReverseLights()
        {
            VehicleRig rig = CreateWheelColliderRig();
            yield return BrakeAndReverseLightsRoutine(rig, "WheelColliderVehicle");
        }

        /// <summary>
        /// Round 11 acceptance: braking while moving forward -> IsBraking true and the tail-light
        /// emission is at brake level (bright red), reverse off; holding the brake on into reverse
        /// -> IsReversing true, white reverse emission on, brake light off (idle dim tail red);
        /// releasing -> coasting, both off.
        /// </summary>
        private static IEnumerator BrakeAndReverseLightsRoutine(VehicleRig rig, string label)
        {
            VehicleLights lights = AttachTestLights(rig);
            yield return WaitFixedSteps(SettleSteps);
            yield return WaitFixedSteps(StepsPerSecond / 4);

            // Parked / static hold: both lights off, tail light at dim idle red, reverse black.
            Assert.That(VehicleIsBraking(rig), Is.False, label + ": parked/static hold must not light the brake");
            Assert.That(VehicleIsReversing(rig), Is.False, label + ": parked/static hold must not light reverse");
            Assert.That(lights.BrakeLevel, Is.LessThan(0.05f), label + ": brake light level at rest");
            Assert.That(lights.ReverseLevel, Is.LessThan(0.05f), label + ": reverse light level at rest");
            Assert.That(lights.TailEmission.r, Is.GreaterThan(0.1f), label + ": tail light keeps a dim red idle level");
            Assert.That(lights.TailEmission.r, Is.LessThan(0.4f), label + ": tail light idle level must be dim");
            Assert.That(lights.ReverseEmission.maxColorComponent, Is.LessThan(0.02f), label + ": reverse lamps off at rest");

            // Drive forward ~1 s, then brake while still moving forward.
            rig.Driver.Frame = new VehicleInputFrame(0f, 1f, 0f, false, false, false);
            yield return WaitFixedSteps(StepsPerSecond);
            Assert.That(rig.Body.linearVelocity.z, Is.GreaterThan(3f), label + ": setup needs forward speed before braking");

            rig.Driver.Frame = new VehicleInputFrame(0f, 0f, 1f, false, false, false);
            yield return WaitFixedSteps(StepsPerSecond / 4);
            Assert.That(rig.Body.linearVelocity.z, Is.GreaterThan(1.5f), label + ": setup must still be moving forward while braking");
            Assert.That(VehicleIsBraking(rig), Is.True, label + ": braking while moving forward must set IsBraking");
            Assert.That(VehicleIsReversing(rig), Is.False, label + ": braking while moving forward must not set IsReversing");
            Assert.That(lights.BrakeLevel, Is.GreaterThan(0.9f), label + ": brake light must fade in within ~0.07 s");
            Assert.That(lights.TailEmission.r, Is.GreaterThan(1.5f), label + ": brake emission must be high (bright red)");
            Assert.That(lights.TailEmission.r, Is.GreaterThan(lights.TailEmission.g * 5f), label + ": brake light must be red");
            Assert.That(lights.ReverseLevel, Is.LessThan(0.05f), label + ": reverse light must stay off while braking");
            Assert.That(lights.ReverseEmission.maxColorComponent, Is.LessThan(0.02f), label + ": reverse lamps off while braking");

            // Keep the brake held: the car stops and reverses.
            int reverseSteps = 0;
            while (rig.Body.linearVelocity.z > -1f && reverseSteps < 3 * StepsPerSecond)
            {
                yield return new WaitForFixedUpdate();
                reverseSteps++;
            }
            Assert.That(rig.Body.linearVelocity.z, Is.LessThan(-0.5f), label + ": held brake must end up reversing");
            yield return WaitFixedSteps(StepsPerSecond / 4);
            Assert.That(VehicleIsReversing(rig), Is.True, label + ": reversing must set IsReversing");
            Assert.That(VehicleIsBraking(rig), Is.False, label + ": reversing must clear IsBraking");
            Assert.That(lights.ReverseLevel, Is.GreaterThan(0.9f), label + ": reverse light must fade in within ~0.07 s");
            Assert.That(lights.ReverseEmission.r, Is.GreaterThan(1.5f), label + ": reverse light must glow white (r)");
            Assert.That(lights.ReverseEmission.g, Is.GreaterThan(1.5f), label + ": reverse light must glow white (g)");
            Assert.That(lights.ReverseEmission.b, Is.GreaterThan(1.3f), label + ": reverse light must glow white (b)");
            Assert.That(lights.BrakeLevel, Is.LessThan(0.05f), label + ": brake light must be off while reversing");
            Assert.That(lights.TailEmission.r, Is.LessThan(0.4f), label + ": tail light returns to dim idle red");

            // Release: coasting, both lights off.
            rig.Driver.Frame = VehicleInputFrame.Neutral;
            yield return WaitFixedSteps(StepsPerSecond / 4);
            Assert.That(VehicleIsBraking(rig), Is.False, label + ": coasting must clear IsBraking");
            Assert.That(VehicleIsReversing(rig), Is.False, label + ": coasting must clear IsReversing");
            Assert.That(lights.BrakeLevel, Is.LessThan(0.05f), label + ": brake light off while coasting");
            Assert.That(lights.ReverseLevel, Is.LessThan(0.05f), label + ": reverse light off while coasting");
            Assert.That(lights.TailEmission.r, Is.LessThan(0.4f), label + ": tail light idle while coasting");
            Assert.That(lights.ReverseEmission.maxColorComponent, Is.LessThan(0.02f), label + ": reverse lamps off while coasting");
        }

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenBrakeHeldFromRest_ReversingLightsOnBrakeOff()
        {
            VehicleRig rig = CreateRaycastRig();
            yield return BrakeFromRestLightsRoutine(rig, "RaycastVehicle");
        }

        [UnityTest]
        public IEnumerator WheelColliderVehicle_WhenBrakeHeldFromRest_ReversingLightsOnBrakeOff()
        {
            VehicleRig rig = CreateWheelColliderRig();
            yield return BrakeFromRestLightsRoutine(rig, "WheelColliderVehicle");
        }

        private static IEnumerator BrakeFromRestLightsRoutine(VehicleRig rig, string label)
        {
            VehicleLights lights = AttachTestLights(rig);
            yield return WaitFixedSteps(SettleSteps);

            rig.Driver.Frame = new VehicleInputFrame(0f, 0f, 1f, false, false, false);
            int steps = 0;
            while (rig.Body.linearVelocity.z > -0.5f && steps < 2 * StepsPerSecond)
            {
                yield return new WaitForFixedUpdate();
                steps++;
            }
            Assert.That(rig.Body.linearVelocity.z, Is.LessThan(-0.5f), label + ": holding brake from rest must reverse");
            yield return WaitFixedSteps(StepsPerSecond / 4);

            Assert.That(VehicleIsReversing(rig), Is.True, label + ": holding brake from rest then reversing must set IsReversing");
            Assert.That(VehicleIsBraking(rig), Is.False, label + ": holding brake from rest must not set IsBraking");
            Assert.That(lights.ReverseLevel, Is.GreaterThan(0.9f), label + ": reverse light must be on");
            Assert.That(lights.ReverseEmission.r, Is.GreaterThan(1.5f), label + ": reverse light white (r)");
            Assert.That(lights.ReverseEmission.g, Is.GreaterThan(1.5f), label + ": reverse light white (g)");
            Assert.That(lights.BrakeLevel, Is.LessThan(0.05f), label + ": brake light must be off while reversing from rest");
            Assert.That(lights.TailEmission.r, Is.LessThan(0.4f), label + ": tail light dim idle while reversing");

            rig.Driver.Frame = VehicleInputFrame.Neutral;
            yield return WaitFixedSteps(StepsPerSecond / 4);
            Assert.That(VehicleIsReversing(rig), Is.False, label + ": releasing brake must clear IsReversing");
            Assert.That(lights.ReverseLevel, Is.LessThan(0.05f), label + ": reverse light off after release");
        }

        [UnityTest]
        public IEnumerator WheelColliderVehicle_WhenBrakingAtSpeed_AppliesServiceBrakeTorqueToFrontWheelsOnly()
        {
            VehicleRig rig = CreateWheelColliderRig();
            yield return WaitFixedSteps(SettleSteps);
            rig.Driver.Frame = new VehicleInputFrame(0f, 1f, 0f, false, false, false);
            yield return WaitFixedSteps(StepsPerSecond);
            Assert.That(rig.Body.linearVelocity.z, Is.GreaterThan(3f), "WheelColliderVehicle: setup needs forward speed before braking");

            rig.Driver.Frame = new VehicleInputFrame(0f, 0f, 1f, false, false, false);
            yield return new WaitForFixedUpdate();
            Assert.That(rig.Body.linearVelocity.z, Is.GreaterThan(1f), "WheelColliderVehicle: setup must be moving forward on the brake step");
            Assert.That(rig.WheelColliders.wheels[0].brakeTorque, Is.GreaterThan(0f), "FL must receive service brake torque");
            Assert.That(rig.WheelColliders.wheels[1].brakeTorque, Is.GreaterThan(0f), "FR must receive service brake torque");
            Assert.That(rig.WheelColliders.wheels[2].brakeTorque, Is.EqualTo(0f), "RL must receive no service brake torque (front brakes only)");
            Assert.That(rig.WheelColliders.wheels[3].brakeTorque, Is.EqualTo(0f), "RR must receive no service brake torque (front brakes only)");

            // Round 5 static hold still brakes all four wheels when parked with no input.
            rig.Driver.Frame = VehicleInputFrame.Neutral;
            rig.Body.linearVelocity = Vector3.zero;
            rig.Body.angularVelocity = Vector3.zero;
            yield return new WaitForFixedUpdate();
            float hold = rig.WheelColliders.staticHoldBrakeTorque;
            Assert.That(hold, Is.GreaterThan(0f));
            Assert.That(rig.WheelColliders.wheels[0].brakeTorque, Is.EqualTo(hold), "static hold keeps braking FL");
            Assert.That(rig.WheelColliders.wheels[2].brakeTorque, Is.EqualTo(hold), "static hold keeps braking RL");
            Assert.That(rig.WheelColliders.wheels[3].brakeTorque, Is.EqualTo(hold), "static hold keeps braking RR");
        }

        // --- 16. Round 12: standard tyre relaxation (slip integration / force memory) ---

        private const float SlopeParkDegrees = 10f;
        // Breakaway is atan(lateralGrip) = 61.0 deg front, atan(1.8 * 1.1) = 63.2 deg rear, so
        // 65 deg is beyond grip on every wheel (the task's illustrative 35-40 deg assumed a
        // ~0.8 friction coefficient; this vehicle's lateralGrip is 1.8).
        private const float SlopeSlideDegrees = 65f;
        private const int SlopeSettleSteps = 2 * StepsPerSecond;
        private const int SlopeMeasureSteps = 5 * StepsPerSecond;

        private sealed class SlopeTrial
        {
            public float drift;
            public float travel;
            public float endSpeed;
            public float rmsSpeed;
            public float rmsStepSpeedChange;
            public float maxStepSpeedChange;
            public float rmsStepAngularChange;
            public int speedSignFlips;
            public int recovers;
            public float minUpright;
            public float endUpright;
        }

        private sealed class LowSpeedTrial
        {
            public float displacement;
            public float rmsStepSpeedChange;
            public float lowSpeedRmsStepSpeedChange;
            public float maxStepSpeedChange;
            public int speedSignFlips;
            public int lowSpeedSteps;
            public int recovers;
            public float maxBackwardSpeed;
        }

        private SlopeTrial lastSlopeTrial;
        private LowSpeedTrial lastLowSpeedTrial;

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenParkedOnSlopeInsideGrip_StaysPutWithoutJitter()
        {
            yield return SlopeParkTrial(false, SlopeParkDegrees, "baseline");
            SlopeTrial baseline = lastSlopeTrial;
            DestroyActiveRig();
            yield return SlopeParkTrial(true, SlopeParkDegrees, "relaxed");
            SlopeTrial relaxed = lastSlopeTrial;

            string measured = "RaycastVehicle 10deg slope park: baseline drift="
                + baseline.drift.ToString("0.00000") + " m, rmsSpeed=" + baseline.rmsSpeed.ToString("0.000000")
                + " m/s, rmsStep=" + baseline.rmsStepSpeedChange.ToString("0.000000") + " m/s, maxStep="
                + baseline.maxStepSpeedChange.ToString("0.000000") + " m/s, rmsAng="
                + baseline.rmsStepAngularChange.ToString("0.000000") + " rad/s, flips=" + baseline.speedSignFlips
                + ", recovers=" + baseline.recovers + " | relaxed drift=" + relaxed.drift.ToString("0.00000")
                + " m, rmsSpeed=" + relaxed.rmsSpeed.ToString("0.000000") + " m/s, rmsStep="
                + relaxed.rmsStepSpeedChange.ToString("0.000000") + " m/s, maxStep="
                + relaxed.maxStepSpeedChange.ToString("0.000000") + " m/s, rmsAng="
                + relaxed.rmsStepAngularChange.ToString("0.000000") + " rad/s, flips=" + relaxed.speedSignFlips
                + ", recovers=" + relaxed.recovers;
            Debug.Log("[RoadCombat.SlopePark] " + measured);

            // Measured on the aligned 10 deg slope: the legacy path (useTyreRelaxation=false) already
            // has ~zero per-step jitter because the round-5 0.5 lateral-cancel hack removed the 15 Hz
            // ringing; its remaining defect is a constant 0.0284 m/s downhill creep (0.142 m in 5 s).
            // Relaxation + gravity-compensated hold removes the creep (rmsSpeed) while keeping the
            // per-step jitter at or below the baseline.
            Assert.That(baseline.recovers, Is.EqualTo(0), measured);
            Assert.That(relaxed.recovers, Is.EqualTo(0), measured);
            Assert.That(relaxed.endUpright, Is.GreaterThan(0.95f), "stays upright on the slope: " + measured);
            Assert.That(relaxed.drift, Is.LessThan(0.01f), "parked inside grip must stay put: " + measured);
            Assert.That(relaxed.drift, Is.LessThan(baseline.drift * 0.1f + 0.0001f),
                "creep must be clearly below the legacy baseline: " + measured);
            Assert.That(relaxed.rmsSpeed, Is.LessThan(baseline.rmsSpeed * 0.1f + 0.0001f),
                "parked speed must be clearly below the legacy baseline: " + measured);
            Assert.That(relaxed.rmsStepSpeedChange, Is.LessThan(0.01f), "no low-speed jitter: " + measured);
            Assert.That(relaxed.rmsStepSpeedChange, Is.LessThanOrEqualTo(baseline.rmsStepSpeedChange * 1.1f + 1e-4f),
                "relaxed per-step jitter must not exceed baseline: " + measured);
        }

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenParkedOnSlopeBeyondGrip_SlidesDownhillSmoothly()
        {
            yield return SlopeParkTrial(true, SlopeSlideDegrees, "relaxed");
            SlopeTrial slide = lastSlopeTrial;
            string measured = "RaycastVehicle " + SlopeSlideDegrees.ToString("0") + "deg slope slide: travel="
                + slide.travel.ToString("0.00") + " m, endSpeed=" + slide.endSpeed.ToString("0.00")
                + " m/s, drift=" + slide.drift.ToString("0.00") + " m, rmsStep="
                + slide.rmsStepSpeedChange.ToString("0.000000") + " m/s, maxStep="
                + slide.maxStepSpeedChange.ToString("0.000000") + " m/s, flips=" + slide.speedSignFlips
                + ", minUpright=" + slide.minUpright.ToString("0.00") + ", recovers=" + slide.recovers;
            Debug.Log("[RoadCombat.SlopeSlide] " + measured);

            Assert.That(slide.recovers, Is.EqualTo(0), measured);
            Assert.That(slide.travel, Is.GreaterThan(2f), "must slide downhill beyond grip: " + measured);
            Assert.That(slide.endSpeed, Is.GreaterThan(2f), "slides downhill smoothly: " + measured);
            Assert.That(slide.speedSignFlips, Is.EqualTo(0), "no speed reversals / stutter: " + measured);
            Assert.That(slide.minUpright, Is.GreaterThan(0.9f), "stays upright on the slope: " + measured);
            Assert.That(slide.maxStepSpeedChange, Is.LessThan(0.35f), "bounded jerk: " + measured);
        }

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenStoppingAndGoingAtLowSpeed_DoesNotJitterMoreThanBaseline()
        {
            yield return LowSpeedTrialRoutine(false, "baseline");
            LowSpeedTrial baseline = lastLowSpeedTrial;
            DestroyActiveRig();
            yield return LowSpeedTrialRoutine(true, "relaxed");
            LowSpeedTrial relaxed = lastLowSpeedTrial;

            string measured = "RaycastVehicle low-speed stop-and-go: baseline disp="
                + baseline.displacement.ToString("0.000") + " m, rmsStep=" + baseline.rmsStepSpeedChange.ToString("0.00000")
                + " m/s, lowSpeedRms=" + baseline.lowSpeedRmsStepSpeedChange.ToString("0.00000")
                + " m/s (" + baseline.lowSpeedSteps + " steps), maxStep=" + baseline.maxStepSpeedChange.ToString("0.00000")
                + " m/s, flips=" + baseline.speedSignFlips + ", maxBack=" + baseline.maxBackwardSpeed.ToString("0.000")
                + " | relaxed disp=" + relaxed.displacement.ToString("0.000") + " m, rmsStep="
                + relaxed.rmsStepSpeedChange.ToString("0.00000") + " m/s, lowSpeedRms="
                + relaxed.lowSpeedRmsStepSpeedChange.ToString("0.00000") + " m/s (" + relaxed.lowSpeedSteps
                + " steps), maxStep=" + relaxed.maxStepSpeedChange.ToString("0.00000") + " m/s, flips="
                + relaxed.speedSignFlips + ", maxBack=" + relaxed.maxBackwardSpeed.ToString("0.000");
            Debug.Log("[RoadCombat.LowSpeed] " + measured);

            Assert.That(baseline.recovers, Is.EqualTo(0), measured);
            Assert.That(relaxed.recovers, Is.EqualTo(0), measured);
            Assert.That(relaxed.displacement, Is.GreaterThan(0.2f), "stop-and-go must actually move: " + measured);
            Assert.That(relaxed.lowSpeedRmsStepSpeedChange,
                Is.LessThanOrEqualTo(baseline.lowSpeedRmsStepSpeedChange * 1.1f + 0.002f),
                "no low-speed jitter regression vs baseline: " + measured);
            Assert.That(relaxed.rmsStepSpeedChange,
                Is.LessThanOrEqualTo(baseline.rmsStepSpeedChange * 1.1f + 0.002f),
                "no overall jitter regression vs baseline: " + measured);
            Assert.That(relaxed.maxStepSpeedChange,
                Is.LessThanOrEqualTo(baseline.maxStepSpeedChange * 1.1f + 0.01f),
                "no max-step jitter regression vs baseline: " + measured);
            Assert.That(relaxed.speedSignFlips, Is.LessThanOrEqualTo(baseline.speedSignFlips + 2),
                "no extra direction flips vs baseline: " + measured);
            Assert.That(relaxed.maxBackwardSpeed, Is.LessThan(0.1f),
                "no reverse creep while coasting to a stop: " + measured);
        }

        private IEnumerator SlopeParkTrial(bool useRelaxation, float slopeDegrees, string label)
        {
            VehicleRig rig = CreateRaycastRig(slopeDegrees: slopeDegrees, useTyreRelaxation: useRelaxation);
            Quaternion slopeRotation = Quaternion.Euler(slopeDegrees, 0f, 0f);
            Vector3 slopeNormal = slopeRotation * Vector3.up;
            Vector3 downSlope = slopeRotation * Vector3.forward; // +X tilt: forward points downhill

            yield return WaitFixedSteps(SlopeSettleSteps);

            Vector3 startPosition = rig.Body.position;
            Vector3 previousVelocity = rig.Body.linearVelocity;
            Vector3 previousAngular = rig.Body.angularVelocity;
            float sumSqDeltaV = 0f;
            float maxDeltaV = 0f;
            float sumSqSpeed = 0f;
            float sumSqDeltaAngular = 0f;
            float travel = 0f;
            int signFlips = 0;
            int lastSign = 0;
            float minUpright = 1f;
            for (int i = 0; i < SlopeMeasureSteps; i++)
            {
                yield return new WaitForFixedUpdate();
                Vector3 velocity = rig.Body.linearVelocity;
                Vector3 angular = rig.Body.angularVelocity;
                float deltaV = (velocity - previousVelocity).magnitude;
                sumSqDeltaV += deltaV * deltaV;
                sumSqSpeed += velocity.sqrMagnitude;
                if (deltaV > maxDeltaV) maxDeltaV = deltaV;
                Vector3 deltaAngular = angular - previousAngular;
                sumSqDeltaAngular += deltaAngular.sqrMagnitude;
                previousVelocity = velocity;
                previousAngular = angular;

                float downSpeed = Vector3.Dot(velocity, downSlope);
                travel += downSpeed * Time.fixedDeltaTime;
                int sign = downSpeed > 0.01f ? 1 : downSpeed < -0.01f ? -1 : 0;
                if (sign != 0)
                {
                    if (lastSign != 0 && sign != lastSign) signFlips++;
                    lastSign = sign;
                }
                minUpright = Mathf.Min(minUpright, Vector3.Dot(rig.Body.transform.up, slopeNormal));
            }

            lastSlopeTrial = new SlopeTrial
            {
                drift = (rig.Body.position - startPosition).magnitude,
                travel = travel,
                endSpeed = Vector3.Dot(rig.Body.linearVelocity, downSlope),
                rmsSpeed = Mathf.Sqrt(sumSqSpeed / SlopeMeasureSteps),
                rmsStepSpeedChange = Mathf.Sqrt(sumSqDeltaV / SlopeMeasureSteps),
                maxStepSpeedChange = maxDeltaV,
                rmsStepAngularChange = Mathf.Sqrt(sumSqDeltaAngular / SlopeMeasureSteps),
                speedSignFlips = signFlips,
                recovers = rig.Raycast != null ? rig.Raycast.RecoverCount : rig.WheelColliders.RecoverCount,
                minUpright = minUpright,
                endUpright = Vector3.Dot(rig.Body.transform.up, slopeNormal),
            };
        }

        private IEnumerator LowSpeedTrialRoutine(bool useRelaxation, string label)
        {
            VehicleRig rig = CreateRaycastRig(useTyreRelaxation: useRelaxation);
            yield return WaitFixedSteps(SlopeSettleSteps);

            Vector3 startPosition = rig.Body.position;
            Vector3 previousVelocity = rig.Body.linearVelocity;
            float sumSqDeltaV = 0f;
            float maxDeltaV = 0f;
            float lowSpeedSumSqDeltaV = 0f;
            int lowSpeedSteps = 0;
            int signFlips = 0;
            int lastSign = 0;
            float maxBackwardSpeed = 0f;
            const int cycles = 4;
            const int onSteps = StepsPerSecond * 45 / 100;  // 0.45 s light throttle
            const int offSteps = StepsPerSecond * 105 / 100; // 1.05 s coast to a stop
            const float pulseThrottle = 0.35f;
            for (int cycle = 0; cycle < cycles; cycle++)
            {
                for (int phase = 0; phase < onSteps + offSteps; phase++)
                {
                    rig.Driver.Frame = phase < onSteps
                        ? new VehicleInputFrame(0f, pulseThrottle, 0f, false, false, false)
                        : VehicleInputFrame.Neutral;
                    yield return new WaitForFixedUpdate();

                    Vector3 velocity = rig.Body.linearVelocity;
                    float deltaV = (velocity - previousVelocity).magnitude;
                    sumSqDeltaV += deltaV * deltaV;
                    if (deltaV > maxDeltaV) maxDeltaV = deltaV;
                    float forwardSpeed = Vector3.Dot(velocity, rig.Body.transform.forward);
                    float speed = PlanarSpeed(rig.Body);
                    if (speed < 0.5f)
                    {
                        lowSpeedSumSqDeltaV += deltaV * deltaV;
                        lowSpeedSteps++;
                    }
                    int sign = forwardSpeed > 0.02f ? 1 : forwardSpeed < -0.02f ? -1 : 0;
                    if (sign != 0)
                    {
                        if (lastSign != 0 && sign != lastSign) signFlips++;
                        lastSign = sign;
                    }
                    if (forwardSpeed < 0f) maxBackwardSpeed = Mathf.Max(maxBackwardSpeed, -forwardSpeed);
                    previousVelocity = velocity;
                }
            }

            Vector3 offset = rig.Body.position - startPosition;
            offset.y = 0f;
            lastLowSpeedTrial = new LowSpeedTrial
            {
                displacement = offset.magnitude,
                rmsStepSpeedChange = Mathf.Sqrt(sumSqDeltaV / (cycles * (onSteps + offSteps))),
                lowSpeedRmsStepSpeedChange = lowSpeedSteps > 0
                    ? Mathf.Sqrt(lowSpeedSumSqDeltaV / lowSpeedSteps)
                    : 0f,
                maxStepSpeedChange = maxDeltaV,
                speedSignFlips = signFlips,
                lowSpeedSteps = lowSpeedSteps,
                recovers = rig.Raycast != null ? rig.Raycast.RecoverCount : rig.WheelColliders.RecoverCount,
                maxBackwardSpeed = maxBackwardSpeed,
            };
        }

        // --- 17. Round 13: visual wheels stay on the suspension axis at level changes ---
        // Owner: "roda ketika ada perbedaan level, roda seperti terjatuh atau terlepas dan glitch"
        // (when the ground level changes the wheels look like they drop off / detach and glitch).
        // The visual wheel must only move along the suspension axis (local x/z == mount), extend
        // toward droop at a rate limit (no single-step teleport to full droop at a step edge),
        // stay inside [mount.y - travel, fenderLineY - radius], and roll over a step edge via a
        // front/rear footprint rather than one centre ray.
        private const float StepHeight = 0.12f;
        private const float StepNearEdgeZ = 5.5f;
        private const float StepFarEdgeZ = 8.5f;

        [UnityTest]
        public IEnumerator RaycastVehicle_WhenDrivingOverStepAndRampLip_VisualWheelsStayMountedAndBounded()
        {
            yield return VisualWheelLevelChangeRoutine(true);
        }

        [UnityTest]
        public IEnumerator WheelColliderVehicle_WhenDrivingOverStepAndRampLip_VisualWheelsStayMountedAndBounded()
        {
            yield return VisualWheelLevelChangeRoutine(false);
        }

        /// <summary>
        /// Round 13 defect probe: drives over a 0.12 m step slab (up and off the far edge) and
        /// then over the 12 deg jump ramp lip, sampling every visual wheel on every physics step:
        /// largest local x/z offset from the mount, lowest/highest hub height against the droop
        /// floor and the fender line, largest extension step per sample and extension rate (m/s).
        /// </summary>
        private IEnumerator VisualWheelLevelChangeRoutine(bool raycast)
        {
            string label = raycast ? "RaycastVehicle" : "WheelColliderVehicle";
            float fenderLine = raycast ? RaycastFenderLineY : WheelColliderFenderLineY;
            Vector3[] mounts = raycast ? RaycastMounts : WheelColliderMounts;
            VehicleRig rig = raycast ? CreateRaycastRig() : CreateWheelColliderRig();
            float radius = raycast ? rig.Raycast.wheelRadius : WheelColliderRadius;
            float travel = raycast ? rig.Raycast.suspensionRestLength : rig.WheelColliders.wheels[0].suspensionDistance;
            // Extension rate limit the controller is configured with (m/s); every sample's
            // downward change per elapsed second must stay inside it.
            float droopSpeed = raycast ? rig.Raycast.visualDroopSpeed : rig.WheelColliders.visualDroopSpeed;
            Assert.That(droopSpeed, Is.GreaterThan(0f), label + ": visualDroopSpeed must be a positive rate limit");
            var probe = new WheelVisualProbe
            {
                Raycast = raycast,
                Mounts = mounts,
                Radius = radius,
                Travel = travel,
                FenderLine = fenderLine,
            };

            // Scenario 1: 0.12 m step slab across the driving line (top y = 0.12, z 5.5 .. 8.5).
            rig.Ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rig.Ramp.name = "TestStep";
            rig.Ramp.transform.position = new Vector3(0f, StepHeight * 0.5f, (StepNearEdgeZ + StepFarEdgeZ) * 0.5f);
            rig.Ramp.transform.localScale = new Vector3(14f, StepHeight, StepFarEdgeZ - StepNearEdgeZ);
            yield return WaitFixedSteps(SettleSteps);
            yield return null; // let LateUpdate place the visuals at the settled pose
            probe.Sample(rig, Time.time);
            rig.Driver.Frame = new VehicleInputFrame(0f, 1f, 0f, false, false, false);
            for (int i = 0; i < 5 * StepsPerSecond; i++)
            {
                yield return new WaitForFixedUpdate();
                probe.Sample(rig, Time.time);
            }
            float stepEndZ = rig.Root.transform.position.z;
            DestroyActiveRig();

            // Scenario 2: the 12 deg, 18 m jump ramp lip (same ramp as the jump tests).
            rig = raycast ? CreateRaycastRig() : CreateWheelColliderRig();
            const float rampPitch = 12f;
            const float rampLength = 18f;
            float rampY = rampLength * 0.5f * Mathf.Sin(rampPitch * Mathf.Deg2Rad) - 0.5f * Mathf.Cos(rampPitch * Mathf.Deg2Rad);
            rig.Ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rig.Ramp.name = "TestRamp";
            rig.Ramp.transform.position = new Vector3(0f, rampY, 30f);
            rig.Ramp.transform.rotation = Quaternion.Euler(-rampPitch, 0f, 0f);
            rig.Ramp.transform.localScale = new Vector3(14f, 1f, rampLength);
            yield return WaitFixedSteps(SettleSteps);
            yield return null;
            probe.Sample(rig, Time.time);
            rig.Driver.Frame = new VehicleInputFrame(0f, 1f, 0f, false, false, false);
            for (int i = 0; i < 5 * StepsPerSecond; i++)
            {
                yield return new WaitForFixedUpdate();
                probe.Sample(rig, Time.time);
            }
            float rampEndZ = rig.Root.transform.position.z;
            DestroyActiveRig();

            string measured = label + " visual wheels over step edge (0.12 m, z " + StepNearEdgeZ.ToString("0.0")
                + ".." + StepFarEdgeZ.ToString("0.0") + ") + 12 deg ramp lip: maxMountOffsetXZ="
                + probe.MaxMountOffsetXZ.ToString("0.0000") + "m, droopMargin=" + probe.MinDroopMargin.ToString("0.0000")
                + "m, fenderOvershoot=" + probe.MaxFenderOvershoot.ToString("0.0000") + "m, wheelYrange="
                + (probe.MaxLocalY - probe.MinLocalY).ToString("0.000") + "m, maxExtStep="
                + probe.MaxExtensionStep.ToString("0.000") + "m, maxExtRate=" + probe.MaxExtensionRate.ToString("0.00")
                + " m/s (limit " + droopSpeed.ToString("0.0") + "), maxCompStep="
                + probe.MaxCompressionStep.ToString("0.000") + "m, stepEndZ=" + stepEndZ.ToString("0.0")
                + "m, rampEndZ=" + rampEndZ.ToString("0.0") + "m";
            Debug.Log("[RoadCombat.WheelVisual] " + measured);

            Assert.That(stepEndZ, Is.GreaterThan(StepFarEdgeZ + 1f), measured + " — the car must drive up and off the step");
            Assert.That(rampEndZ, Is.GreaterThan(21f), measured + " — the car must reach the ramp lip");
            Assert.That(probe.MaxLocalY - probe.MinLocalY, Is.GreaterThan(0.05f),
                measured + " — the wheels must visibly travel over the level change");
            Assert.That(probe.MaxMountOffsetXZ, Is.LessThanOrEqualTo(0.0005f),
                measured + " — the visual wheel must stay on its mount (local x/z equal to the mount)");
            Assert.That(probe.MinDroopMargin, Is.GreaterThanOrEqualTo(-0.0005f),
                measured + " — no visual wheel may hang below the droop limit");
            Assert.That(probe.MaxFenderOvershoot, Is.LessThanOrEqualTo(FenderTolerance),
                measured + " — no visual wheel top may rise above the fender line");
            Assert.That(probe.MaxExtensionRate, Is.LessThanOrEqualTo(droopSpeed + 0.25f),
                measured + " — extension toward droop must be rate-limited per frame (no teleport to full droop)");
        }

        /// <summary>Round 13 visual-wheel probe: accumulates bounds and rate metrics of one run.</summary>
        private sealed class WheelVisualProbe
        {
            public bool Raycast;
            public Vector3[] Mounts;
            public float Radius;
            public float Travel;
            public float FenderLine;
            public float MaxMountOffsetXZ;
            public float MinDroopMargin = float.MaxValue;
            public float MaxFenderOvershoot = float.MinValue;
            public float MaxExtensionStep;
            public float MaxExtensionRate;
            public float MaxCompressionStep;
            public float MinLocalY = float.MaxValue;
            public float MaxLocalY = float.MinValue;
            private readonly float[] previousY = new float[4];
            private float previousTime;
            private bool hasPrevious;

            public void Sample(VehicleRig rig, float time)
            {
                Transform root = rig.Root.transform;
                Transform[] visuals = Raycast ? rig.Raycast.visualWheels : rig.WheelColliders.visualWheels;
                float elapsed = time - previousTime;
                int count = Mathf.Min(visuals.Length, Mounts.Length);
                for (int i = 0; i < count; i++)
                {
                    Transform visual = visuals[i];
                    if (visual == null) continue;
                    Vector3 local = root.InverseTransformPoint(visual.position);
                    Vector3 mount = Mounts[i];
                    MaxMountOffsetXZ = Mathf.Max(MaxMountOffsetXZ,
                        Mathf.Max(Mathf.Abs(local.x - mount.x), Mathf.Abs(local.z - mount.z)));
                    MinDroopMargin = Mathf.Min(MinDroopMargin, local.y - (mount.y - Travel));
                    MaxFenderOvershoot = Mathf.Max(MaxFenderOvershoot, local.y + Radius - FenderLine);
                    MinLocalY = Mathf.Min(MinLocalY, local.y);
                    MaxLocalY = Mathf.Max(MaxLocalY, local.y);
                    if (hasPrevious && elapsed > 1e-5f)
                    {
                        float delta = local.y - previousY[i];
                        if (delta > 0f)
                        {
                            MaxCompressionStep = Mathf.Max(MaxCompressionStep, delta);
                        }
                        else if (delta < 0f)
                        {
                            float extension = -delta;
                            MaxExtensionStep = Mathf.Max(MaxExtensionStep, extension);
                            MaxExtensionRate = Mathf.Max(MaxExtensionRate, extension / elapsed);
                        }
                    }
                    previousY[i] = local.y;
                }
                previousTime = time;
                hasPrevious = true;
            }
        }

        // --- Rig builders ---

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator Recovery_WaitsForStallAndRefusesOccupiedSpawn()
        {
            var profile = UnityEditor.AssetDatabase.LoadAssetAtPath<VehicleHandlingProfile>(
                "Assets/_Game/Art/Vehicles/Coupe.asset");
            Assert.That(profile, Is.Not.Null);
            VehicleRig rig = CreateRaycastRig(profile: profile);
            yield return WaitFixedSteps(SettleSteps);
            Vector3 start = rig.Body.position;
            rig.Body.position += Vector3.right * 8f;
            rig.Body.constraints = RigidbodyConstraints.FreezeAll;
            rig.Driver.Frame = new VehicleInputFrame(0f, 1f, 0f, false, false, true);
            yield return WaitFixedSteps(10);
            Assert.That(rig.Raycast.RecoverCount, Is.Zero);
            rig.Ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rig.Ramp.transform.position = start;
            yield return WaitFixedSteps(2 * StepsPerSecond);
            Assert.That(rig.Raycast.RecoverCount, Is.Zero);
            rig.Ramp.SetActive(false);
            yield return WaitFixedSteps(3);
            Assert.That(rig.Raycast.RecoverCount, Is.EqualTo(1));
            Assert.That(Vector3.Distance(start, rig.Body.position), Is.LessThan(0.15f));
        }

        [UnityTest]
        public IEnumerator Presets_DriveBrakeSteerDriftAndLand()
        {
            foreach (string key in new[] { "Coupe", "Roadster", "Utility", "Rally" })
            {
                var profile = UnityEditor.AssetDatabase.LoadAssetAtPath<VehicleHandlingProfile>(
                    "Assets/_Game/Art/Vehicles/" + key + ".asset");
                Assert.That(profile, Is.Not.Null, key);
                Assert.That(profile.IsValid(), Is.True, key);
                VehicleRig rig = CreateRaycastRig(profile: profile);
                yield return WaitFixedSteps(SettleSteps);
                Assert.That(rig.Body.mass, Is.EqualTo(profile.mass), key);
                Assert.That(rig.Raycast.CanRecover, Is.False, key);
                rig.Driver.Frame = new VehicleInputFrame(0f, 1f, 0f, false, false, false);
                int steps = 0;
                while (rig.Body.linearVelocity.z < 60f / 3.6f && steps < StepsPerSecond * 8)
                {
                    yield return new WaitForFixedUpdate();
                    steps++;
                }
                Assert.That(rig.Body.linearVelocity.z, Is.GreaterThanOrEqualTo(60f / 3.6f), key);
                float start = rig.Body.position.z;
                rig.Driver.Frame = new VehicleInputFrame(0f, 0f, 1f, false, false, false);
                for (int i = 0; i < StepsPerSecond * 5 && rig.Body.linearVelocity.z > 0.5f; i++)
                    yield return new WaitForFixedUpdate();
                Assert.That(Mathf.Abs(rig.Body.linearVelocity.z), Is.LessThan(1f), key);
                Debug.Log($"[M1.08] {key} 0-60={steps * Time.fixedDeltaTime:F2}s brake={rig.Body.position.z - start:F2}m");
                rig.Body.linearVelocity = Vector3.forward * 17f;
                rig.Driver.Frame = new VehicleInputFrame(0.9f, 0f, 0.6f, false, false, false);
                yield return WaitFixedSteps(8);
                Assert.That(rig.Raycast.DriftAmount, Is.GreaterThan(0.5f), key);
                rig.Driver.Frame = VehicleInputFrame.Neutral;
                yield return WaitFixedSteps(StepsPerSecond);
                Assert.That(rig.Raycast.DriftAmount, Is.Zero, key);
                int landings = 0;
                rig.Raycast.Landed += (point, normal, severity) => landings++;
                rig.Body.position += Vector3.up * 2f;
                rig.Body.linearVelocity = Vector3.zero;
                rig.Body.angularVelocity = Vector3.zero;
                yield return WaitFixedSteps(StepsPerSecond * 3);
                Assert.That(landings, Is.EqualTo(1), key);
                Assert.That(rig.Raycast.LastLandingImpulse, Is.GreaterThan(0f), key);
                Assert.That(rig.Raycast.GroundedWheelCount, Is.EqualTo(4), key);
                Assert.That(rig.Raycast.RecoverCount, Is.Zero, key);
                DestroyActiveRig();
            }
        }
#endif

        private VehicleRig CreateRaycastRig(
            float spawnHeight = RaycastRestRootHeight + RigSpawnMargin,
            float slopeDegrees = 0f,
            bool useTyreRelaxation = true, VehicleHandlingProfile profile = null)
        {
            VehicleRig rig = CreateBaseRig(spawnHeight, RaycastRestRootHeight, slopeDegrees);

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
            vehicle.fenderLineY = RaycastFenderLineY;
            vehicle.useTyreRelaxation = useTyreRelaxation;
            vehicle.profile = profile;
            rig.Raycast = vehicle;

            // Activate last so Awake captures the spawn pose and the wheel mount points.
            rig.Root.SetActive(true);
            activeRig = rig;
            return rig;
        }

        // Round 9: the WheelCollider rigs keep the round-8 spawn height 0.9 m (4 cm below the 0.94 m
        // rest height, i.e. already resting on the ground with zero drop). Round 7 notes record
        // that the 30 Hz WC wheel-spin limit cycle is sensitive to the spawn settle: spawning at
        // rest + 3 mm flipped the brake-onset lurch test (+0.59 m/s) and made the one-side kicker
        // roll further (min up dot 0.18 vs pass threshold 0.3).
        private VehicleRig CreateWheelColliderRig(float spawnHeight = WheelColliderSpawnHeight, bool round7Suspension = true)
        {
            VehicleRig rig = CreateBaseRig(spawnHeight, WheelColliderRestRootHeight);

            var wheels = new WheelCollider[WheelColliderMounts.Length];
            var visuals = new Transform[WheelColliderMounts.Length];
            for (int i = 0; i < WheelColliderMounts.Length; i++)
            {
                var wheelGo = new GameObject("WheelCollider_" + i);
                wheelGo.transform.SetParent(rig.Root.transform, false);
                wheelGo.transform.localPosition = WheelColliderMounts[i];

                var wheel = wheelGo.AddComponent<WheelCollider>();
                // Round 10: WheelCollider radius stays 0.45 m (the scene's WC path; the FBX mesh
                // radius 0.3477 is offset -0.1023 m under the visual hub in the scene).
                wheel.radius = WheelColliderRadius;
                // Round 10: every WheelCollider test rig uses the scene's 0.60 m travel, 26 kN/m,
                // targetPosition 0.45 (rest root height 0.980 m = 0.45 + 0.60*(1-0.45) + 0.2),
                // damper 2400 with the script's bump difference and 700 kN/m progressive stop.
                // The old 0.25 m / 35 kN/m rig is kept behind round7Suspension=false for comparison.
                wheel.suspensionDistance = round7Suspension ? 0.60f : 0.25f;
                wheel.mass = 20f;
                wheel.suspensionSpring = round7Suspension
                    ? new JointSpring { spring = 26000f, damper = 2400f, targetPosition = 0.45f }
                    : new JointSpring { spring = 35000f, damper = 4500f, targetPosition = 0.5f };
                // Round 4: forward 1.2 -> 1.8 and sideways 1.5 -> 1.8, matching the spike scene and
                // RaycastVehicle.lateralGrip 1.8. Higher sideways grip alone failed the brake test:
                // the old 1.2 forward stiffness left the wheels spinning at ~5x ground speed, and the
                // stronger friction made that spin-down lurch the car forward a step when braking.
                wheel.forwardFriction = new WheelFrictionCurve
                {
                    extremumSlip = 0.4f, extremumValue = 1f, asymptoteSlip = 0.8f, asymptoteValue = 0.75f, stiffness = 1.8f,
                };
                wheel.sidewaysFriction = new WheelFrictionCurve
                {
                    extremumSlip = 0.2f, extremumValue = 1f, asymptoteSlip = 0.5f, asymptoteValue = 0.75f, stiffness = 1.8f,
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
            vehicle.fenderLineY = WheelColliderFenderLineY;
            rig.WheelColliders = vehicle;

            rig.Root.SetActive(true);
            activeRig = rig;
            return rig;
        }

        private static VehicleRig CreateBaseRig(float spawnHeight, float restRootHeight, float slopeDegrees = 0f)
        {
            Quaternion slopeRotation = Quaternion.Euler(slopeDegrees, 0f, 0f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "TestGround";
            ground.transform.position = Vector3.zero;
            ground.transform.rotation = slopeRotation;
            ground.transform.localScale = new Vector3(50f, 1f, 50f);

            var root = new GameObject("TestVehicle");
            root.SetActive(false); // wire everything before Awake captures the spawn pose
            root.transform.rotation = slopeRotation;
            root.transform.position = slopeRotation * new Vector3(0f, spawnHeight, 0f);

            // Round 10: the model's lower-body box (bottom 0.42 m above the ground at rest).
            var collider = root.AddComponent<BoxCollider>();
            collider.size = new Vector3(BodyColliderWidth, BodyColliderHeight, BodyColliderLength);
            collider.center = new Vector3(
                BodyColliderCenterX,
                BodyColliderBottomY + BodyColliderHeight * 0.5f - restRootHeight,
                BodyColliderCenterZ);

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
