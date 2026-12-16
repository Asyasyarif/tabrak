using RoadCombat.Core;
using RoadCombat.Gameplay;
using RoadCombat.Gameplay.Input;
using UnityEngine;

namespace RoadCombat.Vehicles
{
    /// <summary>
    /// M1.04 suspension spike: arcade raycast-suspension vehicle per plan §8.2. Four probes cast
    /// along -transform.up from fixed local mount points; spring/damper normal force, grip-limited
    /// lateral friction and steerable drive force are applied at the contact points. Physics is
    /// force based only; recovery is the only teleport. Scene builder assigns the public fields.
    /// </summary>
    public sealed class RaycastVehicle : MonoBehaviour, IVehicleTelemetry
    {
        private const int WheelCount = 4;
        private const int FrontWheelCount = 2; // indices 0,1 = FL, FR
        private const float ReverseForceScale = 0.6f;
        private const float StationarySpeed = 1f;
        private const float MaxSafeLinearSpeed = 100f;
        private const float MaxSafeAngularSpeed = 60f;
        private const float MinAxisSqr = 1e-6f;

        private static readonly Vector3[] DefaultMountPoints =
        {
            new Vector3(-0.85f, -0.15f, 1.35f),
            new Vector3(0.85f, -0.15f, 1.35f),
            new Vector3(-0.85f, -0.15f, -1.35f),
            new Vector3(0.85f, -0.15f, -1.35f),
        };

        public MonoBehaviour driverSource;
        public Transform[] visualWheels;
        public LayerMask groundMask = ~0;
        public float mass = 1200f;
        public float wheelRadius = 0.45f;
        public float suspensionRestLength = 0.3f;
        public float springStiffness = 35000f;
        public float springDamper = 4000f;
        public float maxSpringForce = 20000f;
        public float engineForcePerWheel = 2400f;
        public float brakeForcePerWheel = 4500f;
        public float maxSteerAngle = 32f;
        public float steerResponsePerSecond = 3.5f;
        public float steerReturnPerSecond = 6f;
        public float lateralGrip = 1.4f;
        public float maxSpeedKmh = 100f;
        public float fixedTimestep = 1f / 30f;
        public float recoverCooldownSeconds = 1f;
        public Vector3 centerOfMass = new Vector3(0f, 0.45f, 0f);

        // Fixed-size buffers, allocated once; the physics loop never allocates.
        private readonly Vector3[] mountPoints = new Vector3[WheelCount];
        private readonly Vector3[] visualLocalPositions = new Vector3[WheelCount];
        private readonly float[] wheelSpinDegrees = new float[WheelCount];
        private readonly float[] wheelSteerDegrees = new float[WheelCount];
        private readonly RaycastHit[] rayHits = new RaycastHit[8];

        private Rigidbody body;
        private IDriverInput driver;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;
        private float recoverCooldownRemaining;
        private float currentSteer;
        private int groundedCount;

        public int RecoverCount { get; private set; }

        /// <summary>Steer angle in degrees actually applied on the last FixedUpdate (0 when neutral).</summary>
        public float CurrentSteerAngle { get; private set; }

        public string DebugText
        {
            get
            {
                Vector3 position = transform.position;
                float speedKmh = body != null ? body.linearVelocity.magnitude * 3.6f : 0f;
                return $"Raycast\n" +
                       $"speed={speedKmh:0.0} km/h\n" +
                       $"grounded={groundedCount}/{WheelCount}\n" +
                       $"recover={RecoverCount}\n" +
                       $"pos=({position.x:0.0},{position.y:0.0},{position.z:0.0})";
            }
        }

        private void Awake()
        {
            if (fixedTimestep > 0f && !float.IsNaN(fixedTimestep)) Time.fixedDeltaTime = fixedTimestep;

            driver = driverSource as IDriverInput;

            body = GetComponent<Rigidbody>();
            if (body == null) body = gameObject.AddComponent<Rigidbody>();
            body.mass = Mathf.Max(1f, mass);
            body.centerOfMass = centerOfMass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.linearDamping = 0.05f;
            body.angularDamping = 0.5f;

            // The visual wheels start at their mount points; capture them before visuals move.
            for (int i = 0; i < WheelCount; i++)
            {
                Transform visual = visualWheels != null && i < visualWheels.Length ? visualWheels[i] : null;
                mountPoints[i] = visual != null ? visual.localPosition : DefaultMountPoints[i];
                visualLocalPositions[i] = mountPoints[i];
                wheelSpinDegrees[i] = 0f;
                wheelSteerDegrees[i] = 0f;
            }

            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
        }

        private void FixedUpdate()
        {
            if (body == null) return;

            float dt = Time.fixedDeltaTime;
            if (dt <= 0f || float.IsNaN(dt)) return;

            if (recoverCooldownRemaining > 0f) recoverCooldownRemaining = Mathf.Max(0f, recoverCooldownRemaining - dt);

            // Safety: corrupt state or runaway body always returns to spawn, cooldown or not.
            if (IsUnstable())
            {
                Recover();
                return;
            }

            VehicleInputFrame frame = driver != null ? driver.Sample() : VehicleInputFrame.Neutral;
            if (frame.RecoverPressed && recoverCooldownRemaining <= 0f)
            {
                Recover();
                return;
            }

            Vector3 up = transform.up;
            Vector3 forwardAxis = transform.forward;
            float forwardSpeed = Vector3.Dot(body.linearVelocity, forwardAxis);
            float absForwardSpeed = Mathf.Abs(forwardSpeed);
            float maxSpeedMs = Mathf.Max(0f, maxSpeedKmh) / 3.6f;

            // ponytail: make sure input wakes a sleeping body before forces are applied, so a vehicle
            // that came to rest still picks up drive/reverse (and not only once touched).
            if ((frame.Throttle != 0f || frame.Brake > 0f || Mathf.Abs(frame.Steer) > 0.001f) && body.IsSleeping())
            {
                body.WakeUp();
            }

            // Smooth steering ramp (owner playtest: hold-buttons snapped straight to full lock).
            float steerRate = Mathf.Abs(frame.Steer) > 0.001f ? steerResponsePerSecond : steerReturnPerSecond;
            currentSteer = Mathf.MoveTowards(currentSteer, frame.Steer, Mathf.Max(0.01f, steerRate) * dt);

            float steerAngle = maxSteerAngle
                * SuspensionMath.SpeedSteerFactor(absForwardSpeed, maxSpeedMs)
                * currentSteer;
            CurrentSteerAngle = steerAngle;

            // Driver input -> per-wheel longitudinal force (same brake/reverse rule as WheelColliderVehicle).
            float requestedDriveForce = 0f;
            float requestedBrakeForce = 0f;
            if (frame.Brake > 0f)
            {
                // Brake while moving forward; reverse once nearly stationary (plan §11.1). A held
                // brake keeps reversing instead of hunting between brake and reverse.
                if (forwardSpeed > StationarySpeed) requestedBrakeForce = brakeForcePerWheel * frame.Brake;
                else if (forwardSpeed > -maxSpeedMs) requestedDriveForce = -engineForcePerWheel * ReverseForceScale * frame.Brake;
            }
            else if (frame.Throttle > 0f)
            {
                if (forwardSpeed < maxSpeedMs) requestedDriveForce = engineForcePerWheel * frame.Throttle;
            }
            else if (frame.Throttle < 0f)
            {
                if (forwardSpeed > -maxSpeedMs) requestedDriveForce = engineForcePerWheel * ReverseForceScale * frame.Throttle;
            }

            float wheelMass = Mathf.Max(1f, body.mass) / WheelCount;
            float radius = Mathf.Max(0.01f, wheelRadius);
            float restLength = Mathf.Max(0f, suspensionRestLength);
            float rayLength = restLength + radius;
            int grounded = 0;

            for (int i = 0; i < WheelCount; i++)
            {
                Vector3 mountWorld = transform.TransformPoint(mountPoints[i]);
                wheelSteerDegrees[i] = i < FrontWheelCount ? steerAngle : 0f;

                if (!CastSuspensionRay(mountWorld, -up, rayLength, out RaycastHit hit))
                {
                    // Wheel lifted: no forces, visual hangs at full droop.
                    visualLocalPositions[i] = mountPoints[i] - Vector3.up * restLength;
                    continue;
                }

                grounded++;

                Vector3 normal = hit.normal;
                float compression = Mathf.Clamp(rayLength - hit.distance, 0f, rayLength);
                Vector3 pointVelocity = body.GetPointVelocity(hit.point);
                float extensionVelocity = Vector3.Dot(pointVelocity, normal);
                float springForce = SuspensionMath.ComputeSpringForce(
                    compression, springStiffness, springDamper, extensionVelocity, maxSpringForce);

                if (springForce > 0f)
                {
                    body.AddForceAtPosition(normal * springForce, hit.point, ForceMode.Force);
                }

                // Contact basis projected on the surface plane.
                Vector3 contactForward = Vector3.ProjectOnPlane(forwardAxis, normal);
                if (contactForward.sqrMagnitude < MinAxisSqr)
                {
                    contactForward = Vector3.ProjectOnPlane(up, normal);
                    if (contactForward.sqrMagnitude < MinAxisSqr) contactForward = forwardAxis;
                }
                contactForward.Normalize();

                Vector3 contactRight = Vector3.Cross(normal, contactForward);
                if (contactRight.sqrMagnitude < MinAxisSqr)
                {
                    contactRight = Vector3.Cross(normal, transform.right);
                    if (contactRight.sqrMagnitude < MinAxisSqr) contactRight = transform.right;
                }
                contactRight.Normalize();

                float longitudinalVelocity = Vector3.Dot(pointVelocity, contactForward);
                float lateralVelocity = Vector3.Dot(pointVelocity, contactRight);

                // Steering rotates the drive direction of the front wheels.
                Vector3 driveDirection = contactForward;
                if (i < FrontWheelCount && Mathf.Abs(steerAngle) > 0.0001f)
                {
                    driveDirection = Quaternion.AngleAxis(steerAngle, normal) * contactForward;
                    if (driveDirection.sqrMagnitude < MinAxisSqr) driveDirection = contactForward;
                    driveDirection.Normalize();
                }

                float driveForce = requestedDriveForce;
                if (requestedBrakeForce > 0f)
                {
                    // Brake cancels longitudinal velocity within the step, capped by brake force.
                    driveDirection = contactForward;
                    driveForce = Mathf.Clamp(-longitudinalVelocity * wheelMass / dt, -requestedBrakeForce, requestedBrakeForce);
                }
                if (!IsFinite(driveForce)) driveForce = 0f;

                float gripLimit = springForce * lateralGrip;
                float lateralForce = SuspensionMath.ClampLateralForce(
                    -lateralVelocity * wheelMass / dt, springForce, lateralGrip);
                if (gripLimit > 0f)
                {
                    // Drive/brake owns its slice of the grip circle first and lateral grip takes the
                    // remainder, so a large lateral demand can no longer scale drive/brake to zero
                    // (it used to starve reverse and braking while sliding).
                    float driveFraction = Mathf.Clamp01(Mathf.Abs(driveForce) / gripLimit);
                    float lateralBudget = gripLimit * Mathf.Sqrt(Mathf.Max(0f, 1f - driveFraction * driveFraction));
                    lateralForce = Mathf.Clamp(lateralForce, -lateralBudget, lateralBudget);
                }
                float tractionScale = SuspensionMath.CombinedTractionScale(driveForce, lateralForce, gripLimit);

                Vector3 totalForce = driveDirection * (driveForce * tractionScale) + contactRight * (lateralForce * tractionScale);
                if (IsFinite(totalForce))
                {
                    body.AddForceAtPosition(totalForce, hit.point, ForceMode.Force);
                }

                // Visual wheel: contact point plus radius along the contact normal.
                Vector3 wheelWorldPosition = hit.point + normal * radius;
                visualLocalPositions[i] = transform.InverseTransformPoint(wheelWorldPosition);
                wheelSpinDegrees[i] = Mathf.Repeat(
                    wheelSpinDegrees[i] + longitudinalVelocity / radius * Mathf.Rad2Deg * dt, 360f);
            }

            groundedCount = grounded;
        }

        private void LateUpdate()
        {
            if (visualWheels == null) return;

            int count = Mathf.Min(visualWheels.Length, WheelCount);
            for (int i = 0; i < count; i++)
            {
                Transform visual = visualWheels[i];
                if (visual == null) continue;
                visual.position = transform.TransformPoint(visualLocalPositions[i]);
                visual.localRotation = Quaternion.Euler(wheelSpinDegrees[i], wheelSteerDegrees[i], 0f);
            }
        }

        private void Recover()
        {
            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.position = spawnPosition;
                body.rotation = spawnRotation;
                body.WakeUp();
            }

            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            currentSteer = 0f;
            CurrentSteerAngle = 0f;

            for (int i = 0; i < WheelCount; i++)
            {
                visualLocalPositions[i] = mountPoints[i];
                wheelSpinDegrees[i] = 0f;
                wheelSteerDegrees[i] = 0f;
            }
            groundedCount = 0;

            RecoverCount++;
            recoverCooldownRemaining = Mathf.Max(0f, recoverCooldownSeconds);
        }

        private bool CastSuspensionRay(Vector3 origin, Vector3 direction, float distance, out RaycastHit bestHit)
        {
            bestHit = default;
            if (distance <= 0f) return false;

            int count = Physics.RaycastNonAlloc(
                origin, direction, rayHits, distance, groundMask, QueryTriggerInteraction.Ignore);

            float nearest = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = rayHits[i];
                if (hit.collider == null) continue;
                // Ignore the vehicle's own compound colliders (and anything parented to it).
                if (hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                    bestHit = hit;
                    found = true;
                }
            }
            return found;
        }

        private bool IsUnstable()
        {
            Vector3 linear = body.linearVelocity;
            Vector3 angular = body.angularVelocity;

            if (!IsFinite(linear.x) || !IsFinite(linear.y) || !IsFinite(linear.z)) return true;
            if (!IsFinite(angular.x) || !IsFinite(angular.y) || !IsFinite(angular.z)) return true;

            return linear.sqrMagnitude > MaxSafeLinearSpeed * MaxSafeLinearSpeed
                || angular.sqrMagnitude > MaxSafeAngularSpeed * MaxSafeAngularSpeed;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }
    }
}
