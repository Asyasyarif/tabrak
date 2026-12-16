using RoadCombat.Core;
using RoadCombat.Gameplay;
using RoadCombat.Gameplay.Input;
using UnityEngine;

namespace RoadCombat.Vehicles
{
    /// <summary>
    /// M1.04 suspension spike: graybox vehicle driven through Unity WheelColliders. Physics is
    /// force/torque based only (plan §8.1, §8.4: fixed timestep 1/30 s experiment); recovery is the
    /// only teleport and is rate-limited. Scene builder assigns the public fields.
    /// </summary>
    public sealed class WheelColliderVehicle : MonoBehaviour, IVehicleTelemetry
    {
        private const float ReverseTorqueScale = 0.6f;
        private const float StationarySpeed = 1f;
        private const float MaxSafeLinearSpeed = 100f;
        private const float MaxSafeAngularSpeed = 60f;
        private const int FrontWheelCount = 2;

        public MonoBehaviour driverSource;
        public WheelCollider[] wheels;
        public Transform[] visualWheels;
        public float mass = 1200f;
        public float motorTorquePerWheel = 1200f;
        public float brakeTorque = 3500f;
        public float maxSteerAngle = 32f;
        public float steerResponsePerSecond = 3.5f;
        public float steerReturnPerSecond = 6f;
        public float maxSpeedKmh = 100f;
        public float fixedTimestep = 1f / 30f;
        public float recoverCooldownSeconds = 1f;
        public Vector3 centerOfMass = new Vector3(0f, 0.25f, 0f);
        public float antiRollStiffness = 9000f;

        private Rigidbody body;
        private IDriverInput driver;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;
        private float recoverCooldownRemaining;
        private float currentSteer;

        public int RecoverCount { get; private set; }

        /// <summary>Steer angle in degrees actually applied on the last FixedUpdate (0 when neutral).</summary>
        public float CurrentSteerAngle { get; private set; }

        public string DebugText
        {
            get
            {
                Vector3 position = transform.position;
                int total = wheels != null ? wheels.Length : 0;
                int grounded = 0;
                for (int i = 0; i < total; i++)
                {
                    WheelCollider wheel = wheels[i];
                    if (wheel != null && wheel.isGrounded) grounded++;
                }

                float speedKmh = body != null ? body.linearVelocity.magnitude * 3.6f : 0f;
                return $"WheelCollider\n" +
                       $"speed={speedKmh:0.0} km/h\n" +
                       $"grounded={grounded}/{total}\n" +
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

            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
        }

        private void FixedUpdate()
        {
            if (body == null) return;

            float dt = Time.fixedDeltaTime;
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

            // ponytail: WheelCollider motor torque may not wake a sleeping Rigidbody, so holding brake
            // after coming to rest could stay frozen instead of reversing. One line, no cost when awake.
            if ((frame.Throttle != 0f || frame.Brake > 0f || Mathf.Abs(frame.Steer) > 0.001f) && body.IsSleeping())
            {
                body.WakeUp();
            }

            float forwardSpeed = Vector3.Dot(body.linearVelocity, transform.forward);
            float absForwardSpeed = Mathf.Abs(forwardSpeed);
            float maxSpeedMs = Mathf.Max(0f, maxSpeedKmh) / 3.6f;

            // Smooth steering ramp (owner playtest: hold-buttons snapped straight to full lock).
            float steerRate = Mathf.Abs(frame.Steer) > 0.001f ? steerResponsePerSecond : steerReturnPerSecond;
            currentSteer = Mathf.MoveTowards(currentSteer, frame.Steer, Mathf.Max(0.01f, steerRate) * dt);

            float steerAngle = maxSteerAngle
                * SuspensionMath.SpeedSteerFactor(absForwardSpeed, maxSpeedMs, 0.45f)
                * currentSteer;
            CurrentSteerAngle = steerAngle;

            float motorTorque = 0f;
            float wheelBrakeTorque = 0f;

            if (frame.Brake > 0f)
            {
                // Brake while moving forward; reverse once nearly stationary (plan §11.1). A held
                // brake keeps reversing instead of hunting between brake and reverse.
                if (forwardSpeed > StationarySpeed) wheelBrakeTorque = brakeTorque * frame.Brake;
                else if (forwardSpeed > -maxSpeedMs) motorTorque = -motorTorquePerWheel * ReverseTorqueScale * frame.Brake;
            }
            else if (frame.Throttle > 0f)
            {
                if (forwardSpeed < maxSpeedMs) motorTorque = motorTorquePerWheel * frame.Throttle;
            }
            else if (frame.Throttle < 0f)
            {
                if (forwardSpeed > -maxSpeedMs) motorTorque = motorTorquePerWheel * ReverseTorqueScale * frame.Throttle;
            }

            if (wheels != null)
            {
                for (int i = 0; i < wheels.Length; i++)
                {
                    WheelCollider wheel = wheels[i];
                    if (wheel == null) continue;
                    wheel.steerAngle = i < FrontWheelCount ? steerAngle : 0f;
                    wheel.motorTorque = motorTorque;
                    wheel.brakeTorque = wheelBrakeTorque;
                }
            }

            ApplyAntiRoll();
        }

        /// <summary>Modest anti-roll bars per axle keep the high graybox body from tipping into turns.</summary>
        private void ApplyAntiRoll()
        {
            if (wheels == null || wheels.Length < 4 || body == null) return;
            ApplyAntiRollAxle(wheels[0], wheels[1]);
            ApplyAntiRollAxle(wheels[2], wheels[3]);
        }

        private void ApplyAntiRollAxle(WheelCollider left, WheelCollider right)
        {
            if (left == null || right == null) return;

            bool groundedLeft = left.GetGroundHit(out WheelHit hitLeft);
            bool groundedRight = right.GetGroundHit(out WheelHit hitRight);
            if (!groundedLeft && !groundedRight) return;

            float travelLeft = 1f;
            float travelRight = 1f;
            if (groundedLeft)
            {
                travelLeft = (-left.transform.InverseTransformPoint(hitLeft.point).y - left.radius) / Mathf.Max(0.01f, left.suspensionDistance);
            }
            if (groundedRight)
            {
                travelRight = (-right.transform.InverseTransformPoint(hitRight.point).y - right.radius) / Mathf.Max(0.01f, right.suspensionDistance);
            }

            float force = (travelLeft - travelRight) * antiRollStiffness;
            if (groundedLeft)
            {
                body.AddForceAtPosition(left.transform.up * -force, left.transform.position, ForceMode.Force);
            }
            if (groundedRight)
            {
                body.AddForceAtPosition(right.transform.up * force, right.transform.position, ForceMode.Force);
            }
        }

        private void LateUpdate()
        {
            if (wheels == null || visualWheels == null) return;

            int count = Mathf.Min(wheels.Length, visualWheels.Length);
            for (int i = 0; i < count; i++)
            {
                WheelCollider wheel = wheels[i];
                Transform visual = visualWheels[i];
                if (wheel == null || visual == null) continue;

                wheel.GetWorldPose(out Vector3 wheelPosition, out Quaternion wheelRotation);
                visual.SetPositionAndRotation(wheelPosition, wheelRotation);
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

            if (wheels != null)
            {
                for (int i = 0; i < wheels.Length; i++)
                {
                    WheelCollider wheel = wheels[i];
                    if (wheel == null) continue;
                    wheel.motorTorque = 0f;
                    wheel.brakeTorque = 0f;
                    wheel.steerAngle = 0f;
                }
            }

            RecoverCount++;
            recoverCooldownRemaining = Mathf.Max(0f, recoverCooldownSeconds);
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
    }
}
