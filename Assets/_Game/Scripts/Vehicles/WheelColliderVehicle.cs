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
        private const float MaxSafeLinearSpeed = 100f;
        private const float MaxSafeAngularSpeed = 60f;
        private const int FrontWheelCount = 2;
        // Round 8 visible suspension: mirrors RaycastVehicle (top mount inset in the chassis/wheel
        // gap, hub end at the inner wheel face, shock diameter). Scene builder uses the same values.
        private const float ShockTopInset = 0.19f;
        private const float ShockHubInset = 0.125f;
        private const float ShockDiameter = 0.08f;

        public MonoBehaviour driverSource;
        public WheelCollider[] wheels;
        public Transform[] visualWheels;
        // Round 8 visible suspension: per-wheel shock/strut transforms stretched between the body
        // mount and the visual wheel hub every LateUpdate.
        public Transform[] shockVisuals;
        // Round 8 (owner: suspension made the visual wheels poke through the body top): body-local
        // y of the fender/arch underside. The VISUAL wheel is clamped so its top (centre.y + radius)
        // never rises above this line; the WheelCollider physics travel is unchanged.
        // Round 10 (FBX model WastelandCoupe, design ride height): the WheelCollider radius stays
        // 0.45 m (round-8 WC physics: the FBX wheel radius broke the brake-onset and turn-rate
        // tests) and the FBX wheel mesh (0.3477 m) is a child of the visual hub offset -0.1023 m.
        // The clamp target is the mesh top against the body's lowest surface above the wheels
        // (0.9108 m above ground): at the clamp the mesh top sits at root-local
        // (fenderLineY - 0.45) - 0.1023 + 0.3477 = 0.9108 - 0.980, i.e. exactly that surface, so
        // fenderLineY = 0.9108 - 0.980 + 2 * (0.45 - 0.3477) = 0.1354 m.
        public float fenderLineY = 0.1354f;
        // Round 13 (owner: wheels looked detached/dropped at ground level changes): same visual
        // contract as RaycastVehicle. The visual hub is driven at frame rate in LateUpdate from a
        // 3-ray front/centre/rear footprint cast, moves ONLY along the suspension axis (local x/z
        // pinned to the WheelCollider mount), is clamped to
        // [mount.y - suspensionDistance, fenderLineY - wheel.radius], extends toward droop at
        // visualDroopSpeed (rate-limited) and compresses at visualCompressSpeed (quick). The
        // WheelCollider physics is unchanged.
        public float visualFootprintFraction = 0.7f; // footprint ray offset as a fraction of wheel.radius
        public float visualDroopSpeed = 2.5f;         // m/s, max extension rate toward droop
        public float visualCompressSpeed = 12f;       // m/s, max compression rate toward the fender
        public float mass = 1200f;
        public float dragArea = 0.7f; // Cd times frontal area, m²
        public float steeringPivotOffset; // metres ahead of axle 2
        public float motorTorquePerWheel = 1200f;
        // Round 11 (owner: "Buat brake rem depan aja" = front brakes only): the service brake torque
        // acts on the front wheels (indices 0,1) only; rear wheels get no service brake torque.
        // 3500 -> 7000 N*m per front wheel keeps the previous total brake torque (2 x 7000 =
        // 4 x 3500) so the front tyres are grip-limited (the WheelCollider clamps brake torque to
        // tyre friction). Static hold (round 5) still brakes all four wheels so parking is unchanged.
        public float brakeTorque = 7000f;
        public float maxSteerAngle = 32f;
        public float steerResponsePerSecond = 3.5f;
        public float steerReturnPerSecond = 6f;
        // Round 5: coasting rolling resistance as a small reverse motor torque per wheel (N*m).
        // 300 N*m on the 1200 kg / 0.45 m rig is 4 * T / (r * m) ~ 2.2 m/s^2, matching
        // RaycastVehicle's coasting drag; before this the car only had Rigidbody linearDamping
        // (0.7 m/s^2, ~28 s from 20 m/s). A small brakeTorque was tried instead: WheelCollider
        // let the wheels slow into a lock and deceleration grew from 1.4 to ~12 m/s^2.
        // Round 9: the WheelCollider radius stays 0.45 m (the FBX wheel mesh is offset below the
        // hub), so this torque's deceleration is unchanged.
        public float rollingResistanceTorque = 300f;
        // Static hold: with no throttle/brake input and |forward speed| below this (m/s), apply
        // staticHoldBrakeTorque so steering in place cannot creep. The WheelCollider clamps it to
        // tyre friction, so steep slopes beyond grip still slide.
        public float staticHoldSpeed = 0.75f;
        public float staticHoldBrakeTorque = 1200f;
        public float maxSpeedKmh = 100f;
        public float fixedTimestep = 1f / 60f;
        public float recoverCooldownSeconds = 1f;
        // Round 10: -0.2 -> -0.45 (world COM 0.98 - 0.45 = 0.53 m above the ground, round 9:
        // 0.94 - 0.2 = 0.74 m). At the 60 Hz step and the taller travel the round-9-style COM rolled
        // this car over on the PlayMode one-side kicker (min up dot -0.20); -0.45 keeps it upright
        // (min up dot 0.39, settles 1.00) and does not change the drop results.
        public Vector3 centerOfMass = new Vector3(0f, -0.45f, 0f);
        // Anti-roll is applied on the travel FRACTION difference, so round 10's 0.45 -> 0.50 m
        // travel needs 10200 * 0.50/0.45 = 11330 to keep the round-9 roll stiffness (the one-side
        // kicker rolled the car over when the bar was effectively weaker or the droop longer).
        public float antiRollStiffness = 10200f;
        // Round 4: 9 -> 16 m/s^2 (same as RaycastVehicle) so the speed-dependent steer limit lets
        // the tyres use their grip at speed instead of washing the front out.
        public float maxCorneringAccel = 16f;     // m/s^2 target for the speed-dependent steer limit
        public float steerSlipAllowance = 6f;     // degrees added on top of the kinematic angle
        // Round 7 (plan §8.6, mirrors RaycastVehicle where WheelCollider allows): natural air
        // rotation (upright assist off below a 30 deg tilt deadband, damping 0.5/s, ramps in over
        // 20 deg beyond it), extra per-vehicle rise/fall gravity with a soft fall-speed cap, a
        // touchdown lateral grip ramp and a progressive bump stop (WheelCollider's own suspension
        // cannot express asymmetric damping or a progressive stop, so those are added as forces).
        public float airUprightStrength = 8f;     // rad/s^2 per sin(tilt) while tilted past the deadband
        public float airUprightDeadbandDegrees = 30f;
        public float airUprightRampDegrees = 5f;  // full safety assist by 35 deg tilt
        public float airAngularDamping = 0.5f;    // 1/s pitch/roll damping below the deadband
        public float airSafetyDamping = 3f;       // extra 1/s damping that ramps in beyond the deadband
        public float partialContactAngularDamping = 1.5f;
        public float maxAirAngularAccel = 12f;
        public float airRiseGravityMultiplier = 1.15f;
        public float airFallGravityMultiplier = 1.55f;
        public float airGravityApexBlend = 0.75f;
        public float maxFallSpeed = 22f;
        public float fallSpeedSoftZone = 4f;
        public float touchdownGripRampSeconds = 0.15f;
        public float touchdownGripStartFraction = 0.6f;
        // Round 10 (60 Hz fixed step, 0.50 m travel, targetPosition 0.34): the 2 m / 5 m drops land
        // with a visible rebound and 1-2 cycles; the progressive stop is 700 kN/m over the last 25%
        // of travel so a 5 m drop stops around 92% of travel instead of hitting the hard stop.
        // Damper defaults stay at the round-8 6000/2400 (lower values launched the WheelCollider
        // body on a 5 m drop in the round 10 sweep).
        public float bumpDamper = 6000f;
        public float reboundDamper = 2400f;
        public float bumpStopZoneFraction = 0.25f;
        public float bumpStopStiffness = 700000f;
        public float landingTelemetrySeconds = 2f;
        public float landingBounceSpeedThreshold = 0.4f;

        private Rigidbody body;
        private IDriverInput driver;
        private VehicleLightState lightState;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;
        private float recoverCooldownRemaining;
        private float currentSteer;
        private float wheelbase = 2.71f;
        private float pivotZ = -1.355f;
        private float trackWidth;
        private float centerHeight;
        private float[] baseSidewaysStiffness;
        private bool gripRampApplied;
        // Round 13: per-wheel visual hub state (sized in Awake; no per-frame allocations).
        private Vector3[] wheelMounts;
        private Vector3[] visualLocalPositions;
        private readonly RaycastHit[] rayHits = new RaycastHit[8];

        // --- state ---
        private float touchdownTimer;
        private bool wasAirborne;
        private bool hasTouchedGround; // latched on the first real ground contact
        private bool spawnOnGround;    // spawned resting on the ground: pre-contact frames are not a jump
        private bool telemetryAirborne;
        private float airTimeSeconds;
        private float airStartHeight;
        private float peakAirHeight;
        private float peakFallSpeed;
        private float takeoffPitchDegrees;
        private float landingWindowRemaining;
        private float landingPeakCompression;
        private float landingPeakForce;
        private int landingBounces;
        private int landingVerticalSign;

        public int RecoverCount { get; private set; }

        /// <summary>Round 11: brake light state from <see cref="VehicleLightLogic"/>.</summary>
        public bool IsBraking { get; private set; }

        /// <summary>Round 11: reverse light state from <see cref="VehicleLightLogic"/>.</summary>
        public bool IsReversing { get; private set; }

        /// <summary>Steer angle in degrees actually applied on the last FixedUpdate (0 when neutral).</summary>
        public float CurrentSteerAngle { get; private set; }

        public int GroundedWheelCount { get; private set; }
        public bool IsAirborne => GroundedWheelCount == 0;

        /// <summary>Deepest suspension compression (m) among the wheels on the last FixedUpdate.</summary>
        public float CurrentMaxCompression { get; private set; }

        // --- landing telemetry (debug HUD, plan §8.6) ---
        public float LastAirtime { get; private set; }
        public float LastPeakHeight { get; private set; }
        public float LastPeakFallSpeed { get; private set; }
        public float LastLandingPeakCompression { get; private set; }
        public float LastLandingPeakForce { get; private set; }
        public int LastLandingBounceCount { get; private set; }
        public float LastLandingPitchDelta { get; private set; }

        public string DebugText
        {
            get
            {
                Vector3 position = transform.position;
                int total = wheels != null ? wheels.Length : 0;
                float speedKmh = body != null ? body.linearVelocity.magnitude * 3.6f : 0f;
                float rest = wheels != null && wheels.Length > 0 && wheels[0] != null ? wheels[0].suspensionDistance : 0f;
                return $"WheelCollider\n" +
                       $"speed={speedKmh:0.0} km/h\n" +
                       $"grounded={GroundedWheelCount}/{total}\n" +
                       $"recover={RecoverCount}\n" +
                       $"pos=({position.x:0.0},{position.y:0.0},{position.z:0.0})\n" +
                       $"air={LastAirtime:0.00}s peak={LastPeakHeight:0.0}m fall={LastPeakFallSpeed:0.0}m/s\n" +
                       $"land01 comp={LastLandingPeakCompression:0.00}/{rest:0.00}m " +
                       $"force~{LastLandingPeakForce / 1000f:0.0}kN bounce={LastLandingBounceCount} " +
                       $"pitch={LastLandingPitchDelta:0.0}deg";
            }
        }

        /// <summary>Current tuning values, shown in the debug HUD so device tuning can be screenshotted.</summary>
        public string TuningText
        {
            get
            {
                float spring = wheels != null && wheels.Length > 0 && wheels[0] != null
                    ? wheels[0].suspensionSpring.spring
                    : 0f;
                float travel = wheels != null && wheels.Length > 0 && wheels[0] != null
                    ? wheels[0].suspensionDistance
                    : 0f;
                return $"tune rise={airRiseGravityMultiplier:0.00} fall={airFallGravityMultiplier:0.00} " +
                       $"air={airUprightStrength:0.0} k={spring / 1000f:0.0}kN/m " +
                       $"bump={bumpDamper:0} reb={reboundDamper:0} travel={travel:0.00} " +
                       $"bs={bumpStopStiffness / 1000f:0}kN/m/{bumpStopZoneFraction * 100f:0}%";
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
            body.linearDamping = 0f;
            body.angularDamping = 0.5f;

            if (wheels != null && wheels.Length >= 4 && wheels[0] != null && wheels[2] != null)
            {
                pivotZ = wheels[2].transform.localPosition.z + steeringPivotOffset;
                float measured = Mathf.Abs(wheels[0].transform.localPosition.z - pivotZ);
                if (wheels[1] != null)
                    trackWidth = Mathf.Abs(wheels[1].transform.localPosition.x - wheels[0].transform.localPosition.x);
                if (measured > 0.1f) wheelbase = measured;
            }

            baseSidewaysStiffness = wheels != null ? new float[wheels.Length] : new float[0];
            for (int i = 0; i < baseSidewaysStiffness.Length; i++)
            {
                baseSidewaysStiffness[i] = wheels[i] != null ? wheels[i].sidewaysFriction.stiffness : 0f;
            }

            int wheelCount = wheels != null ? wheels.Length : 0;
            // Authored rates correspond to a 1200 kg four-wheel rig. Preserve sag
            // and damping ratio as static load per wheel changes.
            float loadScale = body.mass / (300f * Mathf.Max(1, wheelCount));
            bumpDamper *= loadScale;
            reboundDamper *= loadScale;
            wheelMounts = new Vector3[wheelCount];
            visualLocalPositions = new Vector3[wheelCount];
            for (int i = 0; i < wheelCount; i++)
            {
                WheelCollider wheel = wheels[i];
                if (wheel == null) continue;
                wheelMounts[i] = wheel.transform.localPosition;
                JointSpring joint = wheel.suspensionSpring;
                joint.spring *= loadScale;
                joint.damper *= loadScale;
                wheel.suspensionSpring = joint;
                float height = centerOfMass.y - wheelMounts[i].y + wheel.radius
                    + wheel.suspensionDistance * (1f - joint.targetPosition);
                centerHeight = Mathf.Max(centerHeight, height);
                wheel.forceAppPointDistance = Mathf.Max(0.01f, height - 0.15f);
                // Round 13: the visual hub starts at full droop (never above the fender line).
                visualLocalPositions[i] = new Vector3(
                    wheelMounts[i].x, wheelMounts[i].y - Mathf.Max(0f, wheel.suspensionDistance), wheelMounts[i].z);
            }

            spawnPosition = transform.position;
            spawnRotation = transform.rotation;

            // Spawn pose check: a vehicle placed on the ground is not "airborne" (WheelCollider
            // reports isGrounded == false before its first physics step, and a drop test that
            // spawns the car in the air must still count as airborne from frame one).
            hasTouchedGround = false;
            spawnOnGround = false;
            if (wheels != null)
            {
                for (int i = 0; i < wheels.Length && !spawnOnGround; i++)
                {
                    WheelCollider wheel = wheels[i];
                    if (wheel == null) continue;
                    float length = wheel.suspensionDistance + wheel.radius + 0.1f;
                    RaycastHit[] hits = Physics.RaycastAll(
                        wheel.transform.position, -wheel.transform.up, length, ~0, QueryTriggerInteraction.Ignore);
                    for (int h = 0; h < hits.Length; h++)
                    {
                        if (hits[h].collider != null && !hits[h].collider.transform.IsChildOf(transform))
                        {
                            spawnOnGround = true;
                            break;
                        }
                    }
                }
            }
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

            // Round 11 (owner: brake/reverse lights): pure state with hysteresis, shared by the
            // HUD and the VehicleLights presentation component.
            lightState = VehicleLightLogic.Evaluate(frame.Brake, frame.Throttle, forwardSpeed, lightState);
            IsBraking = lightState.Braking;
            IsReversing = lightState.Reversing;

            // Smooth steering ramp (owner playtest: hold-buttons snapped straight to full lock).
            bool counterSteer = currentSteer * frame.Steer < 0f;
            float steerRate = Mathf.Abs(frame.Steer) > 0.001f && !counterSteer ? steerResponsePerSecond : steerReturnPerSecond;
            currentSteer = Mathf.MoveTowards(currentSteer, frame.Steer, Mathf.Max(0.01f, steerRate) * dt);

            float steerAngle = SteeringMath.AssistedAngle(currentSteer, forwardSpeed,
                Vector3.Dot(body.angularVelocity, transform.up), wheelbase, maxCorneringAccel,
                maxSteerAngle, steerSlipAllowance, trackWidth, centerHeight, counterSteer);
            CurrentSteerAngle = steerAngle;

            float motorTorque = 0f;
            float wheelBrakeTorque = 0f;
            bool serviceBrake = false;

            if (frame.Brake > 0f)
            {
                // Brake while moving forward; reverse once nearly stationary (plan §11.1). A held
                // brake keeps reversing instead of hunting between brake and reverse.
                if (forwardSpeed > VehicleLightLogic.StationarySpeed)
                {
                    serviceBrake = true;
                    wheelBrakeTorque = brakeTorque * frame.Brake;
                }
                else if (forwardSpeed > -maxSpeedMs)
                {
                    motorTorque = -motorTorquePerWheel * ReverseTorqueScale * frame.Brake;
                }
            }
            else if (frame.Throttle > 0f)
            {
                if (forwardSpeed < maxSpeedMs) motorTorque = motorTorquePerWheel * frame.Throttle;
            }
            else if (frame.Throttle < 0f)
            {
                if (forwardSpeed > -maxSpeedMs) motorTorque = motorTorquePerWheel * ReverseTorqueScale * frame.Throttle;
            }
            else
            {
                // No throttle/brake: coast with light rolling resistance, or hold statically when
                // nearly stopped so steering in place cannot creep.
                if (absForwardSpeed < Mathf.Max(0f, staticHoldSpeed))
                {
                    wheelBrakeTorque = Mathf.Max(0f, staticHoldBrakeTorque);
                }
                else
                {
                    motorTorque = -Mathf.Sign(forwardSpeed) * Mathf.Max(0f, rollingResistanceTorque);
                }
            }

            // Taper propulsion in the upper speed range. Leave braking and coasting intact.
            if (motorTorque * forwardSpeed > 0f && maxSpeedMs > 0f)
                motorTorque *= 1f - Mathf.InverseLerp(0.7f * maxSpeedMs, maxSpeedMs, absForwardSpeed);

            Vector3 velocity = body.linearVelocity;
            if (velocity.sqrMagnitude > 0.01f)
                body.AddForce(-0.5f * 1.225f * Mathf.Max(0f, dragArea) * velocity.magnitude * velocity, ForceMode.Force);

            int grounded = 0;
            int wheelCount = wheels != null ? wheels.Length : 0;
            for (int i = 0; i < wheelCount; i++)
            {
                if (wheels[i] != null && wheels[i].isGrounded) grounded++;
            }
            GroundedWheelCount = grounded;
            if (grounded > 0) hasTouchedGround = true;

            // The touchdown grip ramp only starts once the car has actually touched the ground
            // (the spawn pose is not a landing).
            float gripScale = hasTouchedGround
                ? SuspensionMath.TouchdownGripScale(touchdownTimer, touchdownGripRampSeconds, touchdownGripStartFraction)
                : 1f;

            if (wheels != null)
            {
                for (int i = 0; i < wheels.Length; i++)
                {
                    WheelCollider wheel = wheels[i];
                    if (wheel == null) continue;
                    wheel.steerAngle = SteeringMath.AckermannAngle(steerAngle, wheelbase, wheelMounts[i], pivotZ);
                    wheel.motorTorque = motorTorque;
                    // Round 11 (owner: front brakes only): service brake torque acts on the front
                    // wheels (FL/FR) only; static hold keeps braking all four wheels.
                    wheel.brakeTorque = serviceBrake && i >= FrontWheelCount ? 0f : wheelBrakeTorque;
                }
            }

            ApplyTouchdownGrip(gripScale);
            float frameMaxCompression;
            float frameTotalForce;
            ApplyBumpStopAndExtraBumpDamping(dt, out frameMaxCompression, out frameTotalForce);
            CurrentMaxCompression = frameMaxCompression;

            ApplyAntiRoll();
            ApplyAirStabilization(grounded, wheelCount);
            ApplyAirGravity(grounded, dt);
            UpdateTouchdownAndTelemetry(dt, grounded, frameMaxCompression, frameTotalForce);
        }

        /// <summary>Touchdown lateral grip ramp: scales the WheelCollider sideways friction stiffness.</summary>
        private void ApplyTouchdownGrip(float scale)
        {
            if (wheels == null || baseSidewaysStiffness == null) return;
            if (scale >= 0.9999f && !gripRampApplied) return;

            for (int i = 0; i < wheels.Length && i < baseSidewaysStiffness.Length; i++)
            {
                WheelCollider wheel = wheels[i];
                if (wheel == null) continue;
                WheelFrictionCurve curve = wheel.sidewaysFriction;
                curve.stiffness = baseSidewaysStiffness[i] * Mathf.Clamp01(scale);
                wheel.sidewaysFriction = curve;
            }
            gripRampApplied = scale < 0.9999f;
        }

        /// <summary>
        /// Progressive bump stop and the extra compression damping WheelCollider's single symmetric
        /// damper cannot express: for every grounded wheel, the stop force ramps quadratically over
        /// the last 20% of the suspension travel and the bump-only damper adds
        /// (bumpDamper - reboundDamper) * compression speed while compressing.
        /// </summary>
        private void ApplyBumpStopAndExtraBumpDamping(float dt, out float maxCompression, out float totalForce)
        {
            maxCompression = 0f;
            totalForce = 0f;
            if (wheels == null || body == null) return;

            for (int i = 0; i < wheels.Length; i++)
            {
                WheelCollider wheel = wheels[i];
                if (wheel == null) continue;
                if (!wheel.GetGroundHit(out WheelHit hit)) continue;

                float travel = wheel.suspensionDistance;
                if (travel <= 0.001f) continue;
                // Distance from the mount to the ground minus the radius is the EXTENSION below the
                // mount; compression from full droop is travel - extension (the anti-roll code uses
                // the extension form too).
                float extension = -wheel.transform.InverseTransformPoint(hit.point).y - wheel.radius;
                float compression = travel - extension;
                if (compression < 0f) compression = 0f;
                if (compression > travel) compression = travel;
                if (compression > maxCompression) maxCompression = compression;

                float springForce = wheel.suspensionSpring.spring * compression;
                float bumpStopForce = SuspensionMath.BumpStopForce(
                    compression, travel, bumpStopZoneFraction, bumpStopStiffness);
                // The extra bump damping is gated to the bump-stop zone: at normal ride sag it must
                // not touch the WheelCollider's own damping (it made brake onset lurch the car
                // forward a step by adding a pitch-up force at the front contacts).
                float pointVelocity = Vector3.Dot(body.GetPointVelocity(hit.point), hit.normal);
                float extraDampingForce = 0f;
                if (compression > travel * (1f - Mathf.Clamp(bumpStopZoneFraction, 0f, 0.98f)))
                {
                    float extraDamper = Mathf.Max(0f, bumpDamper - reboundDamper);
                    if (pointVelocity < 0f) extraDampingForce = -extraDamper * pointVelocity;
                }
                float normalForce = springForce + bumpStopForce + extraDampingForce;
                totalForce += normalForce;

                float added = bumpStopForce + extraDampingForce;
                if (added > 0f && IsFinite(added))
                {
                    body.AddForceAtPosition(hit.normal * added, hit.point, ForceMode.Force);
                }
            }
        }

        /// <summary>Limited airborne attitude assist (plan §8.3), same model as RaycastVehicle.</summary>
        private void ApplyAirStabilization(int grounded, int total)
        {
            if (wheels == null || total == 0) return;

            Vector3 acceleration;
            if (grounded == 0)
            {
                // Spawn pose: ignore the pre-first-contact frames (WheelCollider reports
                // isGrounded == false before its first physics step).
                if (!hasTouchedGround && spawnOnGround) return;
                acceleration = SuspensionMath.AirStabilizeAcceleration(
                    transform.up, body.angularVelocity, airUprightStrength, airAngularDamping, maxAirAngularAccel,
                    airUprightDeadbandDegrees, airUprightRampDegrees, airSafetyDamping);
            }
            else if (grounded < total)
            {
                // Partial contact (wheels still on the ground) keeps the original damping-only
                // assist: with WheelCollider's tilted suspension forces, any upright torque or
                // extra roll damping while wheels touch made the one-side kicker roll pump instead
                // of settling. The tilt deadband + low damping apply to real free flight only.
                acceleration = SuspensionMath.AirStabilizeAcceleration(
                    transform.up, body.angularVelocity, 0f, partialContactAngularDamping, maxAirAngularAccel);
            }
            else
            {
                return;
            }

            if (acceleration.sqrMagnitude > 0f) body.AddTorque(acceleration, ForceMode.Acceleration);
        }

        /// <summary>Per-vehicle extra gravity while fully airborne (plan §8.6), RaycastVehicle parity.</summary>
        private void ApplyAirGravity(int grounded, float dt)
        {
            if (grounded != 0 || body == null) return;
            if (!hasTouchedGround && spawnOnGround) return;
            float extraGravity = SuspensionMath.AirGravityAcceleration(
                body.linearVelocity.y, Physics.gravity.magnitude,
                airRiseGravityMultiplier, airFallGravityMultiplier, airGravityApexBlend,
                maxFallSpeed, fallSpeedSoftZone, dt);
            if (extraGravity != 0f && IsFinite(extraGravity))
            {
                body.AddForce(Vector3.up * extraGravity, ForceMode.Acceleration);
            }
        }

        /// <summary>Touchdown grip-ramp timer and airtime/peak/landing telemetry (plan §8.6).</summary>
        private void UpdateTouchdownAndTelemetry(float dt, int grounded, float frameMaxCompression, float frameTotalForce)
        {
            Vector3 velocity = body.linearVelocity;
            float pitchDegrees = Mathf.Asin(Mathf.Clamp(transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;

            if (grounded == 0)
            {
                touchdownTimer = 0f;
                if (!hasTouchedGround && spawnOnGround) return;
                wasAirborne = true;
                if (!telemetryAirborne)
                {
                    telemetryAirborne = true;
                    airTimeSeconds = 0f;
                    airStartHeight = transform.position.y;
                    peakAirHeight = 0f;
                    peakFallSpeed = 0f;
                    takeoffPitchDegrees = pitchDegrees;
                    landingWindowRemaining = 0f;
                }
                airTimeSeconds += dt;
                float height = transform.position.y - airStartHeight;
                if (height > peakAirHeight) peakAirHeight = height;
                float fallSpeed = -velocity.y;
                if (fallSpeed > peakFallSpeed) peakFallSpeed = fallSpeed;
                return;
            }

            if (wasAirborne)
            {
                wasAirborne = false;
                telemetryAirborne = false;
                LastAirtime = airTimeSeconds;
                LastPeakHeight = peakAirHeight;
                LastPeakFallSpeed = peakFallSpeed;
                LastLandingPitchDelta = pitchDegrees - takeoffPitchDegrees;
                landingWindowRemaining = Mathf.Max(0f, landingTelemetrySeconds);
                landingPeakCompression = 0f;
                landingPeakForce = 0f;
                landingBounces = 0;
                landingVerticalSign = 0;
            }

            if (touchdownTimer < touchdownGripRampSeconds) touchdownTimer += dt;
            if (landingWindowRemaining > 0f)
            {
                landingWindowRemaining -= dt;
                if (frameMaxCompression > landingPeakCompression) landingPeakCompression = frameMaxCompression;
                if (frameTotalForce > landingPeakForce) landingPeakForce = frameTotalForce;

                float verticalSpeed = velocity.y;
                if (Mathf.Abs(verticalSpeed) > landingBounceSpeedThreshold)
                {
                    int sign = verticalSpeed > 0f ? 1 : -1;
                    if (landingVerticalSign != 0 && sign != landingVerticalSign) landingBounces++;
                    landingVerticalSign = sign;
                }

                if (landingWindowRemaining <= 0f)
                {
                    LastLandingPeakCompression = landingPeakCompression;
                    LastLandingPeakForce = landingPeakForce;
                    LastLandingBounceCount = landingBounces;
                }
            }
        }

        /// <summary>Modest anti-roll bars per axle keep the high graybox body from tipping into turns.</summary>
        private void ApplyAntiRoll()
        {
            if (wheels == null || wheels.Length < 4 || body == null) return;
            for (int i = 0; i + 1 < wheels.Length; i += 2)
                ApplyAntiRollAxle(wheels[i], wheels[i + 1]);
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
            if (wheels == null || visualWheels == null || wheelMounts == null) return;

            // Round 13: same visual hub solve as RaycastVehicle: three allocation-free rays across
            // the wheel's rolling footprint along the suspension axis, local x/z pinned to the
            // WheelCollider mount, rate-limited extension toward droop, quick compression, clamped
            // to [mount.y - suspensionDistance, fenderLineY - radius]. Spin still comes from the
            // WheelCollider pose.
            float dt = Time.deltaTime;
            float footprintFraction = Mathf.Clamp(visualFootprintFraction, 0f, 1f);
            int count = Mathf.Min(wheels.Length, visualWheels.Length);
            count = Mathf.Min(count, wheelMounts.Length);
            for (int i = 0; i < count; i++)
            {
                WheelCollider wheel = wheels[i];
                Transform visual = visualWheels[i];
                if (wheel == null || visual == null) continue;

                Vector3 mount = wheelMounts[i];
                float radius = Mathf.Max(0.01f, wheel.radius);
                float travel = Mathf.Max(0f, wheel.suspensionDistance);
                float minLocalY = mount.y - travel;
                float maxLocalY = fenderLineY - radius;
                float footprint = footprintFraction * radius;
                float castLength = travel + radius;

                float targetY = minLocalY; // nothing under the footprint: full droop
                float bestY = float.NegativeInfinity;
                for (int s = -1; s <= 1; s++)
                {
                    Vector3 origin = transform.TransformPoint(mount + Vector3.forward * (s * footprint));
                    if (!CastGroundRay(origin, -transform.up, castLength, out RaycastHit hit)) continue;
                    float normalUp = Mathf.Max(0.5f, Vector3.Dot(hit.normal, transform.up));
                    float y = transform.InverseTransformPoint(hit.point).y + radius * normalUp;
                    if (y > bestY) bestY = y;
                }
                if (bestY > float.NegativeInfinity) targetY = bestY;

                float yLocal = SuspensionMath.VisualWheelLocalY(
                    visualLocalPositions[i].y, targetY, visualDroopSpeed, visualCompressSpeed, dt,
                    minLocalY, maxLocalY);
                Vector3 local = new Vector3(mount.x, yLocal, mount.z);
                visualLocalPositions[i] = local;
                wheel.GetWorldPose(out Vector3 _, out Quaternion wheelRotation);
                visual.position = transform.TransformPoint(local);
                visual.rotation = wheelRotation;
            }

            if (shockVisuals == null) return;
            int shockCount = Mathf.Min(shockVisuals.Length, count);
            for (int i = 0; i < shockCount; i++)
            {
                WheelCollider wheel = wheels[i];
                Transform shock = shockVisuals[i];
                Transform visual = visualWheels[i];
                if (wheel == null || shock == null || visual == null) continue;

                Vector3 mount = wheelMounts[i];
                float sign = Mathf.Sign(mount.x);
                float topX = mount.x - sign * ShockTopInset;
                Vector3 localHub = transform.InverseTransformPoint(visual.position);
                localHub.x = mount.x - sign * ShockHubInset;
                Vector3 topWorld = transform.TransformPoint(new Vector3(topX, fenderLineY, mount.z));
                Vector3 hubWorld = transform.TransformPoint(localHub);
                UpdateShockTransform(shock, topWorld, hubWorld);
            }
        }

        private static void UpdateShockTransform(Transform shock, Vector3 top, Vector3 bottom)
        {
            Vector3 axis = bottom - top;
            float length = axis.magnitude;
            if (length < 0.001f || float.IsNaN(length)) return;
            shock.position = top + axis * 0.5f;
            shock.rotation = Quaternion.FromToRotation(Vector3.up, axis / length);
            shock.localScale = new Vector3(ShockDiameter, length * 0.5f, ShockDiameter);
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
            lightState = default;
            IsBraking = false;
            IsReversing = false;
            touchdownTimer = 0f;
            wasAirborne = false;
            telemetryAirborne = false;
            hasTouchedGround = false;
            spawnOnGround = false;
            landingWindowRemaining = 0f;
            GroundedWheelCount = 0;
            CurrentMaxCompression = 0f;

            if (wheels != null)
            {
                for (int i = 0; i < wheels.Length; i++)
                {
                    WheelCollider wheel = wheels[i];
                    if (wheel == null) continue;
                    wheel.motorTorque = 0f;
                    wheel.brakeTorque = 0f;
                    wheel.steerAngle = 0f;
                    if (visualLocalPositions != null && wheelMounts != null
                        && i < visualLocalPositions.Length && i < wheelMounts.Length)
                    {
                        Vector3 mount = wheelMounts[i];
                        visualLocalPositions[i] = new Vector3(
                            mount.x, mount.y - Mathf.Max(0f, wheel.suspensionDistance), mount.z);
                    }
                }
            }

            RecoverCount++;
            recoverCooldownRemaining = Mathf.Max(0f, recoverCooldownSeconds);
        }

        /// <summary>
        /// Round 13: allocation-free ground probe for the visual wheel footprint: nearest hit
        /// within <paramref name="distance"/> that is not one of the vehicle's own colliders.
        /// </summary>
        private bool CastGroundRay(Vector3 origin, Vector3 direction, float distance, out RaycastHit bestHit)
        {
            bestHit = default;
            if (distance <= 0f) return false;

            int count = Physics.RaycastNonAlloc(
                origin, direction, rayHits, distance, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            bool found = false;
            for (int h = 0; h < count; h++)
            {
                RaycastHit hit = rayHits[h];
                if (hit.collider == null) continue;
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
    }
}
