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
        private const float MaxSafeLinearSpeed = 100f;
        private const float MaxSafeAngularSpeed = 60f;
        private const float MinAxisSqr = 1e-6f;
        // Round 8 visible suspension: the shock runs from the body mount in the gap between the
        // narrow chassis and the wheel (top inset 0.19 m from the wheel centre line) to the inner
        // wheel hub face (hub inset 0.125 m = half the 0.25 m wheel width). Scene builder mirrors it.
        private const float ShockTopInset = 0.19f;
        private const float ShockHubInset = 0.125f;
        private const float ShockDiameter = 0.08f;

        private static readonly Vector3[] DefaultMountPoints =
        {
            new Vector3(-0.80f, -0.15f, 1.355f),
            new Vector3(0.80f, -0.15f, 1.355f),
            new Vector3(-0.80f, -0.15f, -1.355f),
            new Vector3(0.80f, -0.15f, -1.355f),
        };

        public MonoBehaviour driverSource;
        public Transform[] visualWheels;
        // Round 8 visible suspension: per-wheel shock/strut transforms stretched between the body
        // mount (mount x/z at the fender line) and the visual wheel hub every LateUpdate.
        public Transform[] shockVisuals;
        // Round 8 (owner: suspension made the visual wheels poke through the body top): body-local
        // y of the fender/arch underside. The VISUAL wheel is clamped so its top (centre.y + radius)
        // never rises above this line; the physics suspension travel is unchanged.
        // Round 10 (FBX model WastelandCoupe, design ride height): the body's lowest surface above
        // the wheel band is 0.9108 m above the ground; rest root height 0.8645 m (0.48 + 0.3477 +
        // 0.15 - 0.1132 sag) -> root-local 0.0463 m (0.215 m of compression headroom from rest).
        public float fenderLineY = 0.0463f;
        // Round 13 (owner: wheels looked detached/dropped at ground level changes): the VISUAL
        // wheel is driven at frame rate in LateUpdate from a 3-ray front/centre/rear footprint cast
        // along the suspension axis, moves ONLY along that axis (local x/z pinned to the mount), is
        // clamped to [mount.y - restLength, fenderLineY - wheelRadius], extends toward droop at
        // visualDroopSpeed (rate-limited, no teleport at a step edge) and compresses at
        // visualCompressSpeed (quick, so it does not sink into a step). Physics is unchanged: it
        // still casts the single centre ray per wheel in FixedUpdate.
        public float visualFootprintFraction = 0.7f; // footprint ray offset as a fraction of wheelRadius
        public float visualDroopSpeed = 2.5f;         // m/s, max extension rate toward droop
        public float visualCompressSpeed = 12f;       // m/s, max compression rate toward the fender
        public LayerMask groundMask = ~0;
        public float mass = 1200f;
        // Round 10: 0.3605 -> 0.3477 m, the mean of the FBX model's design hub heights (front
        // 0.3371, rear 0.3583) so the body sits at the design ride height with every wheel within
        // 1.1 cm of its design position; mounts at +-0.80 / z +-1.355 (wheelbase 2.71 m, track
        // 1.60 m).
        public float wheelRadius = 0.3477f;
        // Round 7 (owner: landings too stiff/bouncy, no visible suspension absorption): travel
        // 0.30 -> 0.48 m, spring 35 -> 26 kN/m (static sag ~0.12 m = 25% of travel), asymmetric
        // damping (firm bump, soft rebound) and a progressive bump stop in the last 20% of travel.
        // Round 10 (owner: landing still stiff, no bounce like a car dropping from height): the
        // round-8 damping was near critical on bump (5200 = zeta ~0.93) and 0.36 on rebound, so
        // the body squashed then crept back (2 m rebound 0.036 m, 5 m 0.086 m). Retuned to an
        // underdamped landing: bump 1800 (zeta ~0.32), rebound 1300 (zeta ~0.23; critical per
        // wheel = 2*sqrt(k*m/4) = 5.59 kN*s/m). The 5 m case is carried by the last 45% of travel:
        // progressive stop 250 kN/m plus the compression-only bumpZoneDamper below (the sweep
        // showed a stiffer stop alone just stores the energy and launches the body). Measured
        // PlayMode drops: 2 m rebound 0.036 -> 0.100 m, 5 m rebound 0.086 -> 0.135 m, both
        // 2 cycles, wheel lift 0.049 / 0.061 m, body collider clearance 0.217 / 0.192 m.
        public float suspensionRestLength = 0.48f;
        public float springStiffness = 26000f;
        public float bumpDamper = 1800f;    // N per m/s while compressing (zeta ~0.32)
        public float reboundDamper = 1300f; // N per m/s while extending (zeta ~0.23: visible rebound)
        public float bumpStopZoneFraction = 0.45f; // last 45% of travel: progressive stop + extra damping
        public float bumpStopStiffness = 250000f; // N/m: extra force at full travel = k * zone width
        // Compression-only damping that ramps in over the same zone: it dissipates a deep
        // high-speed landing (5 m drop) instead of letting the stop store it and launch the body,
        // so the normal-travel damper stays low enough for a visible 2 m bounce.
        public float bumpZoneDamper = 50000f;
        // Safety cap only (a landing is absorbed by the stop + zone damper, not by this clamp):
        // round 10 raised 90 -> 250 kN per wheel; the 5 m drop's zone damping needs well over
        // 90 kN/wheel, and the old 90 kN cap acted as a hard wall that launched the body 1.5 m.
        public float maxSpringForce = 250000f;
        public float engineForcePerWheel = 2400f;
        // Round 11 (owner: "Buat brake rem depan aja" = front brakes only): the service brake acts
        // on the front wheels (indices 0,1) only; rear wheels get no brake force. 4500 -> 9000 per
        // front wheel keeps the previous total brake capacity (2 x 9000 = 4 x 4500) and lets the
        // front tyres reach their grip limit under load transfer (still grip-limited by the
        // combined traction scale). Coasting rolling resistance and the static hold are unchanged.
        public float brakeForcePerWheel = 9000f;
        public float maxSteerAngle = 32f;
        public float steerResponsePerSecond = 3.5f;
        public float steerReturnPerSecond = 6f;
        // Peak lateral grip (x normal load). Round 4: 0.95 -> 1.8. At 0.95 with full throttle the
        // grip circle left only ~half the lateral force (drive 2.4 kN of a 2.8 kN wheel limit), so
        // turning collapsed as speed rose (owner bug: turning got weaker when accelerating). 1.8
        // is ~1.8 g peak; rollover is handled by COM y -0.2, rollInfluence 0.4 and anti-roll below.
        public float lateralGrip = 1.8f;
        public float rearGripMultiplier = 1.1f;   // rear slightly grippier: stable, mild understeer
        public float peakSlipAngle = 7f;          // degrees; grip builds progressively up to here
        public float slideGripFraction = 0.8f;    // grip left when sliding well past the peak
        // Round 4: 9 -> 16 m/s^2 (~1.6 g) so the speed-dependent steer limit lets full grip be used
        // at speed instead of washing the front out.
        public float maxCorneringAccel = 16f;     // m/s^2 target for the speed-dependent steer limit
        public float steerSlipAllowance = 6f;     // degrees added on top of the kinematic angle
        // 0 = lateral/drive forces act at COM height (no body roll), 1 = at the contact patch.
        public float rollInfluence = 0.4f;
        // Round 7: 15000 -> 20000. The taller, softer suspension rolled more in turns and cost
        // ~2.8 deg/s of yaw at 15 m/s (42.8 -> 40.0, the existing test's floor); firmer bars keep
        // the turn-in margin without changing the landing absorption.
        public float antiRollStiffness = 20000f;  // N per metre of compression difference per axle
        // Round 7 natural air rotation: upright assist is off below a 30 deg tilt deadband (damping
        // only, 0.5/s) and ramps in over 20 deg beyond it as a safety net (plan §8.3 limited, §8.6).
        // The car keeps the nose-down pitch it picks up at the ramp lip instead of being levelled.
        public float airUprightStrength = 8f;     // rad/s^2 per sin(tilt) while tilted past the deadband
        public float airUprightDeadbandDegrees = 30f;
        public float airUprightRampDegrees = 5f;  // full safety assist by 35 deg tilt
        public float airAngularDamping = 0.5f;    // 1/s pitch/roll damping below the deadband
        public float airSafetyDamping = 3f;       // extra 1/s damping that ramps in beyond the deadband
        public float partialContactAngularDamping = 0.8f; // 1/s while only some wheels touch
        public float maxAirAngularAccel = 12f;    // rad/s^2 cap: limited assist, not full control
        // Round 7 gravity feel (plan §8.6): extra per-vehicle gravity applied as an acceleration
        // only to this body while airborne (Physics.gravity is untouched). Slight extra while
        // rising keeps the launch arc, stronger while falling removes the floaty hang at the apex,
        // and a soft fall-speed cap holds the terminal speed (22 m/s) with a 4 m/s fade-in.
        public float airRiseGravityMultiplier = 1.15f;
        public float airFallGravityMultiplier = 1.55f;
        public float airGravityApexBlend = 0.75f; // m/s: blend band between rise and fall around the apex
        public float maxFallSpeed = 22f;          // m/s soft cap on airborne fall speed
        public float fallSpeedSoftZone = 4f;      // m/s over which the extra fall gravity fades out
        // Round 7 landing: lateral grip ramps from 60% to 100% over 0.15 s after re-contact so a
        // touchdown does not snap the car; horizontal momentum is untouched (no braking).
        public float touchdownGripRampSeconds = 0.15f;
        public float touchdownGripStartFraction = 0.6f;
        // Landing telemetry window (debug HUD, §8.6 telemetry).
        public float landingTelemetrySeconds = 2f;
        public float landingBounceSpeedThreshold = 0.4f;
        // Round 5: coasting drag when there is no throttle/brake input (m/s^2 of deceleration,
        // applied per wheel as wheelMass * rollingResistance). 2.5 m/s^2 makes 20 m/s coast to rest
        // in ~8 s; before this the car only had Rigidbody linearDamping (0.7 m/s^2, ~28 s).
        public float rollingResistance = 2.5f;
        // Static hold: with no throttle/brake input and |forward speed| below this (m/s), wheel
        // forces cancel longitudinal velocity up to the grip limit, so steering in place cannot
        // creep. Throttle/brake disables it immediately; steep slopes beyond grip still slide.
        public float staticHoldSpeed = 0.75f;
        // Round 12: standard tyre relaxation for every raycast vehicle (plan §8.7). Each wheel keeps
        // a persistent lateral and longitudinal tyre force (preallocated arrays, no per-step
        // allocation) and moves it toward the target force with a contact-speed dependent rate:
        // alpha = clamp01((|v_contact| + relaxationMinSpeed) * dt / relaxationLength). Low slip
        // speed is soft (no per-step cancel-force ringing; gravity can start a creep), while at
        // driving speed alpha reaches 1 and the target is applied immediately (unchanged handling).
        // useTyreRelaxation=false restores the legacy instant-force path (including the 0.5
        // static-hold lateral hack) for A/B comparison. The handling profile (M1.08) exposes these
        // per-vehicle parameters.
        public bool useTyreRelaxation = true;
        public float lateralRelaxationLength = 0.3f;      // m: lateral tyre force build length
        public float longitudinalRelaxationLength = 0.05f; // m: drive/brake/coast force build length
        public float relaxationMinSpeed = 0.5f;           // m/s: keeps force build finite at zero speed
        public float maxSpeedKmh = 100f;
        public float fixedTimestep = 1f / 60f;
        public float recoverCooldownSeconds = 1f;
        // Below the body centre (~0.6 m above ground at rest): resists tipping in turns/landings.
        public Vector3 centerOfMass = new Vector3(0f, -0.2f, 0f);

        // Fixed-size buffers, allocated once; the physics loop never allocates.
        private readonly Vector3[] mountPoints = new Vector3[WheelCount];
        private readonly Vector3[] visualLocalPositions = new Vector3[WheelCount];
        private readonly float[] wheelSpinDegrees = new float[WheelCount];
        private readonly float[] wheelSteerDegrees = new float[WheelCount];
        private readonly RaycastHit[] rayHits = new RaycastHit[8];
        private readonly bool[] wheelGrounded = new bool[WheelCount];
        private readonly float[] wheelCompression = new float[WheelCount];
        private readonly Rigidbody[] supports = new Rigidbody[WheelCount];
        private readonly Vector3[] wheelContactPoint = new Vector3[WheelCount];
        private readonly Vector3[] wheelContactNormal = new Vector3[WheelCount];
        // Round 12 per-wheel tyre force memory (allocated once; reset on lift and Recover).
        private readonly float[] relaxedLateralForce = new float[WheelCount];
        private readonly float[] relaxedLongitudinalForce = new float[WheelCount];

        private Rigidbody body;
        private IDriverInput driver;
        private VehicleLightState lightState;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;
        private float recoverCooldownRemaining;
        private float currentSteer;
        private bool pedalChordHeld, burnout;
        private int groundedCount;
        private float wheelbase = 2.71f;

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

        public int GroundedWheelCount => groundedCount;
        public bool IsAirborne => groundedCount == 0;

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
                float speedKmh = body != null ? body.linearVelocity.magnitude * 3.6f : 0f;
                return $"Raycast\n" +
                       $"speed={speedKmh:0.0} km/h\n" +
                       $"grounded={groundedCount}/{WheelCount}\n" +
                       $"recover={RecoverCount} drift={DriftAmount:0.00}\n" +
                       $"impulse Ns {landingImpulse[0]:0}/{landingImpulse[1]:0}/{landingImpulse[2]:0}/{landingImpulse[3]:0} total={LastLandingImpulse:0}\n" +
                       $"pos=({position.x:0.0},{position.y:0.0},{position.z:0.0})\n" +
                       $"air={LastAirtime:0.00}s peak={LastPeakHeight:0.0}m fall={LastPeakFallSpeed:0.0}m/s\n" +
                       $"land01 comp={LastLandingPeakCompression:0.00}/{suspensionRestLength:0.00}m " +
                       $"force={LastLandingPeakForce / 1000f:0.0}kN bounce={LastLandingBounceCount} " +
                       $"pitch={LastLandingPitchDelta:0.0}deg";
            }
        }

        /// <summary>Current tuning values, shown in the debug HUD so device tuning can be screenshotted.</summary>
        public string TuningText
        {
            get
            {
                return $"tune rise={airRiseGravityMultiplier:0.00} fall={airFallGravityMultiplier:0.00} " +
                       $"air={airUprightStrength:0.0} k={springStiffness / 1000f:0.0}kN/m " +
                       $"bump={bumpDamper:0} reb={reboundDamper:0} rest={suspensionRestLength:0.00} " +
                       $"bs={bumpStopStiffness / 1000f:0}kN/m/{bumpStopZoneFraction * 100f:0}%";
            }
        }

        public float driftMinSpeed = 8f;
        public float driftRearGrip = 0.46f;
        public float driftReleaseSeconds = 0.36f;
        public float recoveryDelay = 1.5f;
        public float reverseSpeedKmh = 32f;
        public VehicleHandlingProfile profile;
        public DriveSettings driveSettings = new DriveSettings();
        public float dragArea = 0.7f;
        private readonly VehicleDrivetrain drivetrain = new VehicleDrivetrain();
        private readonly RaycastHit[] contacts = new RaycastHit[WheelCount];
        private readonly float[] wheelTorque = new float[WheelCount];
        public int Gear => drivetrain.Gear;
        public float WheelSlip(int i) => drivetrain.SlipRatio(i);
        public float WheelTorque(int i) => wheelTorque[i];
        public float WheelTravel(int i) => Mathf.Max(0f, suspensionRestLength - wheelCompression[i]);
        public float WheelSteer(int i) => wheelSteerDegrees[i];
        private AnimationCurve engineCurve, lockCurve;
        internal void SetCurves(AnimationCurve engine, AnimationCurve steering)
        {
            engineCurve = engine;
            lockCurve = steering;
        }
        public float DriftAmount { get; private set; }
        public bool CanRecover => recoverCooldownRemaining <= 0f && (profile == null || stuckTime >= recoveryDelay);
        public event System.Action<Vector3, Vector3, float> Landed;
        private float stuckTime;
        private float landingCooldown;
        private readonly float[] suspensionImpulse = new float[WheelCount];
        private readonly float[] landingImpulse = new float[WheelCount];
        private float impactWindow;
        public float LastLandingImpulse => landingImpulse[0] + landingImpulse[1] + landingImpulse[2] + landingImpulse[3];
        private BoxCollider chassis;
        private readonly Collider[] obstacles = new Collider[16];

        public static float StepDrift(float amount, float speed, float steer, float brake, bool grounded,
            float minimum, float releaseSeconds, float dt)
        {
            bool slide = grounded && speed >= minimum && Mathf.Abs(steer) >= 0.55f && brake >= 0.5f;
            return Mathf.MoveTowards(amount, slide ? 1f : 0f, dt / (slide ? 0.12f : Mathf.Max(0.01f, releaseSeconds)));
        }

        private bool SpawnIsClear()
        {
            if (chassis == null) return false;
            Vector3 center = spawnPosition + spawnRotation * chassis.center;
            int count = Physics.OverlapBoxNonAlloc(center, chassis.size * 0.5f, obstacles,
                spawnRotation, ~0, QueryTriggerInteraction.Ignore);
            if (count == obstacles.Length) return false;
            for (int i = 0; i < count; i++)
                if (obstacles[i].attachedRigidbody != body) return false;
            for (int i = 0; i < WheelCount; i++)
            {
                Vector3 origin = spawnPosition + spawnRotation * mountPoints[i];
                if (!CastSuspensionRay(origin, Vector3.down, suspensionRestLength + wheelRadius + 0.35f,
                    out RaycastHit hit) || hit.normal.y < 0.8f || hit.rigidbody != null) return false;
            }
            return true;
        }

        private void Awake()
        {
            chassis = GetComponent<BoxCollider>();
            if (profile != null && !profile.TryApply(this))
                Debug.LogError("Invalid vehicle handling profile. Using serialized fallback.", this);
            if (fixedTimestep > 0f && !float.IsNaN(fixedTimestep)) Time.fixedDeltaTime = fixedTimestep;

            driver = driverSource as IDriverInput;

            body = GetComponent<Rigidbody>();
            if (body == null) body = gameObject.AddComponent<Rigidbody>();
            body.mass = Mathf.Max(1f, mass);
            body.centerOfMass = centerOfMass;
            if (profile != null && engineCurve != null && profile.inertiaScale != 1f)
                body.inertiaTensor *= profile.inertiaScale;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.linearDamping = 0f;
            body.angularDamping = 0.5f;

            // The visual wheels start at their mount points; capture them before visuals move.
            for (int i = 0; i < WheelCount; i++)
            {
                Transform visual = visualWheels != null && i < visualWheels.Length ? visualWheels[i] : null;
                mountPoints[i] = visual != null ? visual.localPosition : DefaultMountPoints[i];
                // Round 13: the visual hub starts at full droop (never above the fender line);
                // LateUpdate drives it along the suspension axis from there.
                visualLocalPositions[i] = new Vector3(
                    mountPoints[i].x, mountPoints[i].y - Mathf.Max(0f, suspensionRestLength), mountPoints[i].z);
                wheelSpinDegrees[i] = 0f;
                wheelSteerDegrees[i] = 0f;
            }

            float measuredWheelbase = Mathf.Abs(mountPoints[0].z - mountPoints[2].z);
            if (measuredWheelbase > 0.1f) wheelbase = measuredWheelbase;

            spawnPosition = transform.position;
            spawnRotation = transform.rotation;

            // Spawn pose check: a vehicle placed on the ground is not "airborne" (air gravity,
            // assist and airtime telemetry only start once it has left/touched ground); a drop
            // test that spawns it above the ground is airborne from frame one.
            hasTouchedGround = false;
            spawnOnGround = false;
            float spawnRayLength = Mathf.Max(0f, suspensionRestLength) + Mathf.Max(0.01f, wheelRadius) + 0.1f;
            for (int i = 0; i < WheelCount && !spawnOnGround; i++)
            {
                Vector3 origin = body.position + body.rotation * mountPoints[i];
                if (CastSuspensionRay(origin, body.rotation * Vector3.down, spawnRayLength, out RaycastHit _))
                {
                    spawnOnGround = true;
                }
            }
        }

        private void FixedUpdate()
        {
            if (body == null) return;

            float dt = Time.fixedDeltaTime;
            if (dt <= 0f || float.IsNaN(dt)) return;

            landingCooldown = Mathf.Max(0f, landingCooldown - dt);
            if (recoverCooldownRemaining > 0f) recoverCooldownRemaining = Mathf.Max(0f, recoverCooldownRemaining - dt);

            // Safety: corrupt state or runaway body always returns to spawn, cooldown or not.
            if (IsUnstable())
            {
                Recover();
                return;
            }

            VehicleInputFrame frame = driver != null ? driver.Sample() : VehicleInputFrame.Neutral;
            bool stalled = body.linearVelocity.sqrMagnitude < 0.49f &&
                (transform.up.y < 0.3f || Mathf.Abs(frame.Throttle) > 0.7f);
            if (stalled) stuckTime = Mathf.Min(recoveryDelay + 0.5f, stuckTime + dt);
            else if (body.linearVelocity.sqrMagnitude > 1f) stuckTime = 0f;
            else stuckTime = Mathf.Max(0f, stuckTime - dt);
            if (frame.RecoverPressed && CanRecover && (profile == null || SpawnIsClear()))
            {
                Recover();
                return;
            }

            Quaternion rotation = body.rotation;
            Vector3 up = rotation * Vector3.up;
            Vector3 forwardAxis = rotation * Vector3.forward;
            Vector3 velocity = body.linearVelocity;
            if (velocity.sqrMagnitude > 0.0001f)
                body.AddForce(-0.5f * 1.225f * Mathf.Max(0f, dragArea) * velocity.magnitude * velocity);

            // Sample once so gear changes and braking see the current road, even on takeoff.
            float radius = Mathf.Max(0.01f, wheelRadius);
            float restLength = Mathf.Max(0f, suspensionRestLength);
            float rayLength = restLength + radius;
            int grounded = 0;
            Vector3 groundVelocity = Vector3.zero;
            for (int i = 0; i < WheelCount; i++)
            {
                Vector3 mount = body.position + rotation * mountPoints[i];
                wheelGrounded[i] = CastSuspensionRay(mount, -up, rayLength, out contacts[i]);
                drivetrain.SetContact(i, wheelGrounded[i]);
                supports[i] = wheelGrounded[i] ? contacts[i].rigidbody : null;
                if (!wheelGrounded[i]) continue;
                grounded++;
                if (supports[i] != null) groundVelocity += supports[i].GetPointVelocity(contacts[i].point);
            }
            if (grounded > 0) groundVelocity /= grounded;
            float forwardSpeed = Vector3.Dot(velocity - groundVelocity, forwardAxis);
            bool sustainDrift = DriftAmount > 0f && frame.Throttle > 0f
                && frame.Steer * Vector3.Dot(body.angularVelocity, up) < 0f;
            DriftAmount = StepDrift(DriftAmount, forwardSpeed, frame.Steer, sustainDrift ? 1f : frame.Brake,
                grounded >= 2, driftMinSpeed, driftReleaseSeconds, dt);
            float absForwardSpeed = Mathf.Abs(forwardSpeed);
            float maxSpeedMs = Mathf.Max(0.1f, maxSpeedKmh) / 3.6f;

            // Round 11 (owner: brake/reverse lights): pure state with hysteresis, shared by the
            // HUD and the VehicleLights presentation component.
            lightState = VehicleLightLogic.Evaluate(frame.Brake, frame.Throttle, forwardSpeed, lightState);
            IsBraking = lightState.Braking;
            IsReversing = lightState.Reversing;

            // ponytail: make sure input wakes a sleeping body before forces are applied, so a vehicle
            // that came to rest still picks up drive/reverse (and not only once touched).
            if ((frame.Throttle != 0f || frame.Brake > 0f || Mathf.Abs(frame.Steer) > 0.001f) && body.IsSleeping())
            {
                body.WakeUp();
            }

            // Smooth steering ramp (owner playtest: hold-buttons snapped straight to full lock).
            // Counter-steer (input sign opposite to the current wheel angle) uses the faster return
            // rate so quick left/right corrections do not feel sluggish.
            bool counterSteer = currentSteer * frame.Steer < 0f;
            float steerRate = Mathf.Abs(frame.Steer) > 0.001f && !counterSteer ? steerResponsePerSecond : steerReturnPerSecond;
            currentSteer = Mathf.MoveTowards(currentSteer, frame.Steer, Mathf.Max(0.01f, steerRate) * dt);

            float track = Mathf.Abs(mountPoints[1].x - mountPoints[0].x);
            float height = centerOfMass.y - mountPoints[0].y + rayLength
                - body.mass * Physics.gravity.magnitude / (WheelCount * Mathf.Max(1f, springStiffness));
            float assisted = SteeringMath.AssistedAngle(currentSteer, forwardSpeed,
                Vector3.Dot(body.angularVelocity, up), wheelbase, maxCorneringAccel,
                maxSteerAngle, steerSlipAllowance, track, height, counterSteer);
            bool correcting = frame.Steer * Vector3.Dot(body.angularVelocity, up) * forwardSpeed < -0.1f;
            float steerAngle = Mathf.Lerp(currentSteer * maxSteerAngle, assisted,
                correcting && !counterSteer ? 0f : driveSettings.steeringAssist);
            if (lockCurve != null) steerAngle *= Mathf.Clamp01(lockCurve.Evaluate(absForwardSpeed / maxSpeedMs));
            CurrentSteerAngle = steerAngle;

            // Driver input -> per-wheel longitudinal force (same brake/reverse rule as WheelColliderVehicle).
            float requestedDriveForce = 0f;
            float requestedBrakeForce = 0f;
            if (!pedalChordHeld) burnout = frame.HandbrakeHeld && absForwardSpeed < VehicleLightLogic.StationarySpeed;
            pedalChordHeld = frame.HandbrakeHeld;
            if (!pedalChordHeld) burnout = false;
            if (frame.HandbrakeHeld)
            {
                IsBraking = true;
                IsReversing = false;
                if (burnout) requestedBrakeForce = brakeForcePerWheel;
            }
            else if (frame.Brake > 0f)
            {
                // Brake while moving forward; reverse once nearly stationary (plan §11.1). A held
                // brake keeps reversing instead of hunting between brake and reverse.
                if (forwardSpeed > VehicleLightLogic.StationarySpeed) requestedBrakeForce = brakeForcePerWheel * frame.Brake;
                else if (forwardSpeed > -reverseSpeedKmh / 3.6f) requestedDriveForce = -engineForcePerWheel * ReverseForceScale * frame.Brake;
            }
            else if (frame.Throttle > 0f)
            {
                // Taper the motor near rated speed. Aerodynamic drag sets the equilibrium.
                requestedDriveForce = engineForcePerWheel * frame.Throttle
                    * Mathf.Clamp01((1f - forwardSpeed / maxSpeedMs) * 10f);
            }
            else if (frame.Throttle < 0f)
            {
                if (forwardSpeed > -reverseSpeedKmh / 3.6f) requestedDriveForce = engineForcePerWheel * ReverseForceScale * frame.Throttle;
            }

            // No throttle/brake: coast (rolling resistance), and hold statically when nearly stopped.
            if (engineCurve != null && requestedDriveForce > 0f)
                requestedDriveForce *= Mathf.Clamp01(engineCurve.Evaluate(absForwardSpeed / maxSpeedMs));
            bool coasting = !frame.HandbrakeHeld && frame.Throttle == 0f && frame.Brake <= 0f;
            bool staticHold = coasting && absForwardSpeed < Mathf.Max(0f, staticHoldSpeed);
            float rollingResistanceForce = Mathf.Max(1f, body.mass) / WheelCount * Mathf.Max(0f, rollingResistance);

            float sprungMass = Mathf.Max(1f, body.mass) / WheelCount;
            drivetrain.BeginStep(driveSettings, forwardSpeed, maxSpeedMs, grounded, dt, DriftAmount, burnout);
            Vector3 centerOfMassWorld = body.worldCenterOfMass;
            // The touchdown grip ramp only starts once the car has actually touched the ground
            // (the spawn pose is not a landing).
            float gripScale = AirborneAssistAllowed()
                ? SuspensionMath.TouchdownGripScale(touchdownTimer, touchdownGripRampSeconds, touchdownGripStartFraction)
                : 1f;
            float frameMaxCompression = 0f;
            float frameTotalSpringForce = 0f;

            for (int i = 0; i < WheelCount; i++)
            {
                wheelSteerDegrees[i] = SteeringMath.AckermannAngle(steerAngle, wheelbase, mountPoints[i], mountPoints[2].z);
                suspensionImpulse[i] = wheelTorque[i] = wheelCompression[i] = 0f;
                if (!wheelGrounded[i])
                {
                    drivetrain.FreeSpin(i, radius, requestedDriveForce);
                    AdvanceSpin(i, dt);
                    relaxedLateralForce[i] = 0f;
                    relaxedLongitudinalForce[i] = 0f;
                    continue;
                }

                RaycastHit hit = contacts[i];

                Vector3 normal = hit.normal;
                float compression = Mathf.Clamp(rayLength - hit.distance, 0f, rayLength);
                wheelCompression[i] = compression;
                wheelContactPoint[i] = hit.point;
                wheelContactNormal[i] = normal;
                if (compression > frameMaxCompression) frameMaxCompression = compression;
                Vector3 pointVelocity = body.GetPointVelocity(hit.point);
                if (supports[i] != null) pointVelocity -= supports[i].GetPointVelocity(hit.point);
                float extensionVelocity = Vector3.Dot(pointVelocity, up);
                float springForce = SuspensionMath.ComputeProgressiveSpringForce(
                    compression, restLength, springStiffness, bumpDamper, reboundDamper, extensionVelocity,
                    bumpStopZoneFraction, bumpStopStiffness, maxSpringForce, bumpZoneDamper) * Mathf.Clamp01(up.y);
                suspensionImpulse[i] = springForce * dt;
                frameTotalSpringForce += springForce;

                if (springForce > 0f)
                {
                    ApplyContactForce(i, normal * springForce, hit.point);
                }

                // Contact basis projected on the surface plane.
                Vector3 contactForward = Vector3.ProjectOnPlane(forwardAxis, normal);
                if (contactForward.sqrMagnitude < MinAxisSqr)
                {
                    contactForward = Vector3.ProjectOnPlane(up, normal);
                    if (contactForward.sqrMagnitude < MinAxisSqr) contactForward = forwardAxis;
                }
                contactForward.Normalize();

                // Each wheel owns a contact basis. Front wheels rotate their basis by the steer
                // angle around the contact normal, so velocity decomposition, drive and lateral
                // grip all act in the steered wheel frame; front lateral grip then produces a real
                // yaw moment instead of cancelling out against the body-aligned rear wheels.
                Vector3 wheelForward = contactForward;
                if (i < FrontWheelCount && Mathf.Abs(steerAngle) > 0.0001f)
                {
                    wheelForward = Quaternion.AngleAxis(wheelSteerDegrees[i], normal) * contactForward;
                    if (wheelForward.sqrMagnitude < MinAxisSqr) wheelForward = contactForward;
                    wheelForward.Normalize();
                }

                Vector3 wheelRight = Vector3.Cross(normal, wheelForward);
                if (wheelRight.sqrMagnitude < MinAxisSqr)
                {
                    wheelRight = Vector3.Cross(normal, rotation * Vector3.right);
                    if (wheelRight.sqrMagnitude < MinAxisSqr) wheelRight = rotation * Vector3.right;
                }
                wheelRight.Normalize();

                float longitudinalVelocity = Vector3.Dot(pointVelocity, wheelForward);
                float lateralVelocity = Vector3.Dot(pointVelocity, wheelRight);

                float wheelGrip = lateralGrip * (i < FrontWheelCount ? 1f : Mathf.Max(0f, rearGripMultiplier));
                float gripLimit = springForce * wheelGrip;

                // Both bodies change velocity under the contact impulse. Use
                // their reduced mass for the per-wheel stopping impulse.
                Rigidbody support = supports[i];
                bool dynamicGround = support != null && !support.isKinematic;
                float wheelMass = dynamicGround
                    ? sprungMass * (support.mass / (body.mass + support.mass))
                    : sprungMass;
                float driveForce = requestedDriveForce;
                if (requestedBrakeForce > 0f)
                {
                    // Round 11 (owner: front brakes only): the service brake cancels longitudinal
                    // velocity within the step on the front wheels (FL/FR) only, capped by brake
                    // force. Only deliberate brake-steer reduces rear lateral grip.
                    driveForce = i < FrontWheelCount
                        ? Mathf.Clamp(-longitudinalVelocity * wheelMass / dt, -requestedBrakeForce, requestedBrakeForce)
                        : 0f;
                }
                else if (coasting)
                {
                    // Rolling resistance while coasting; static hold near standstill (grip-clamped).
                    // Round 12: with relaxation the static hold also cancels the gravity impulse
                    // along the wheel so a parked car on a slope inside its grip does not creep
                    // downhill every step; the grip clamp still lets a steeper slope slide.
                    float gravityAlongForward = useTyreRelaxation
                        ? Vector3.Dot(Physics.gravity, wheelForward)
                        : 0f;
                    driveForce = SuspensionMath.CoastLongitudinalForce(
                        longitudinalVelocity, wheelMass, dt, rollingResistanceForce, staticHold, gripLimit,
                        gravityAlongForward);
                }
                bool rear = i >= FrontWheelCount;
                bool locked = rear && frame.HandbrakeHeld && !burnout;
                if (burnout)
                {
                    float spinForce = 2f * engineForcePerWheel;
                    // Turn-in frees the inside front brake, allowing a powered pivot.
                    float inside = Mathf.Sign(mountPoints[i].x) * currentSteer;
                    driveForce = rear ? spinForce * (1f - inside * 0.25f)
                        : Mathf.Clamp(-spinForce * 0.65f - longitudinalVelocity * wheelMass / dt,
                            -requestedBrakeForce, requestedBrakeForce) * (1f - Mathf.Max(0f, inside));
                }
                driveForce = drivetrain.Solve(i, longitudinalVelocity, radius, wheelMass, gripLimit,
                    driveForce, requestedBrakeForce > 0f && !(rear && burnout), coasting, locked, burnout);
                if (!IsFinite(driveForce)) driveForce = 0f;
                // Progressive slip curve instead of cancelling all sideways velocity in one tick:
                // turn-in builds smoothly and break-away is gradual and catchable.
                // Round 12: with relaxation the static hold also cancels the gravity impulse along
                // the contact right axis, so a car parked across a slope inside its grip is held
                // instead of creeping sideways (the lateral force memory starts moving from zero).
                float lateralVelocityForTyre = lateralVelocity;
                if (staticHold && useTyreRelaxation)
                {
                    lateralVelocityForTyre += Vector3.Dot(Physics.gravity, wheelRight) * dt;
                }
                float lateralCancel = -lateralVelocityForTyre * wheelMass / dt;
                if (staticHold && !useTyreRelaxation)
                {
                    // Legacy path only (useTyreRelaxation=false): the body/roll coupled mode has less
                    // effective mass than one wheel's share (1200 kg / 4), so a full explicit cancel
                    // overshoots and rings at ~15 Hz (measured 0.16 m/s jitter). Half the cancel
                    // force converges instead. With relaxation the force memory damps that mode at
                    // the root, so the hack is not applied on the standard path.
                    lateralCancel *= 0.5f;
                }
                // Touchdown grip ramp scales only the lateral grip: a landing must not snap the
                // car sideways, and horizontal momentum (drive/brake) is untouched.
                float lateralGripLimit = gripLimit * gripScale;
                if (i >= FrontWheelCount) lateralGripLimit *= Mathf.Lerp(1f, driftRearGrip, DriftAmount * driveSettings.driftAssist);
                if (locked) lateralGripLimit = 0f;
                float lateralForce = SuspensionMath.SlipLateralForce(
                    lateralVelocityForTyre, longitudinalVelocity, lateralCancel,
                    lateralGripLimit, peakSlipAngle, slideGripFraction, driveSettings.lateralResponse);
                if (gripLimit > 0f)
                {
                    // Drive/brake owns its slice of the grip circle first and lateral grip takes the
                    // remainder, so a large lateral demand can no longer scale drive/brake to zero
                    // (it used to starve reverse and braking while sliding).
                    float driveFraction = Mathf.Clamp01(Mathf.Abs(driveForce) / gripLimit);
                    float lateralBudget = lateralGripLimit * Mathf.Sqrt(Mathf.Max(0f, 1f - driveFraction * driveFraction));
                    lateralForce = Mathf.Clamp(lateralForce, -lateralBudget, lateralBudget);
                }

                if (useTyreRelaxation)
                {
                    // Round 12: first-order tyre force memory. The target above is unchanged; the
                    // applied lateral force is the relaxed stored force, with a rate that scales with
                    // the planar contact speed (soft at standstill, instant at driving speed).
                    float contactSpeed = Mathf.Sqrt(
                        longitudinalVelocity * longitudinalVelocity + lateralVelocity * lateralVelocity);
                    if (staticHold || locked || burnout)
                    {
                        // The static hold is a one-step deadbeat cancel (already grip-clamped and,
                        // above, gravity-compensated). Running that full-grip cancel through the
                        // longitudinal memory overshot into reverse when coasting to a stop
                        // (measured 0.305 m/s reverse vs 0.051 m/s on the legacy path) because the
                        // -grip force stayed stored after v hit 0. Keep the hold instant and sync
                        // the memory so the hand-off to coasting drag starts from the hold force.
                        relaxedLongitudinalForce[i] = driveForce;
                    }
                    else
                    {
                        relaxedLongitudinalForce[i] = SuspensionMath.RelaxTyreForce(
                            relaxedLongitudinalForce[i], driveForce, contactSpeed, dt,
                            longitudinalRelaxationLength, relaxationMinSpeed);
                        driveForce = relaxedLongitudinalForce[i];
                    }
                    relaxedLateralForce[i] = SuspensionMath.RelaxTyreForce(
                        relaxedLateralForce[i], lateralForce, contactSpeed, dt,
                        lateralRelaxationLength, relaxationMinSpeed);
                    // A moving deck can reverse relative slip before tyre memory
                    // decays. Never let static friction accelerate that new slip.
                    if (dynamicGround && staticHold)
                        relaxedLateralForce[i] = Mathf.Clamp(relaxedLateralForce[i],
                            Mathf.Min(0f, lateralCancel), Mathf.Max(0f, lateralCancel));
                    lateralForce = relaxedLateralForce[i];

                    // Re-apply the current grip budget to the stored force: a normal-load drop or
                    // the touchdown grip ramp must cap the memory immediately instead of waiting
                    // for the relaxation to decay.
                    if (gripLimit > 0f)
                    {
                        float relaxedDriveFraction = Mathf.Clamp01(Mathf.Abs(driveForce) / gripLimit);
                        float relaxedLateralBudget = lateralGripLimit
                            * Mathf.Sqrt(Mathf.Max(0f, 1f - relaxedDriveFraction * relaxedDriveFraction));
                        lateralForce = Mathf.Clamp(lateralForce, -relaxedLateralBudget, relaxedLateralBudget);
                        relaxedLateralForce[i] = lateralForce;
                    }
                }
                else
                {
                    // Legacy path for A/B: keep the memory in sync so toggling on starts cleanly.
                    relaxedLongitudinalForce[i] = driveForce;
                    relaxedLateralForce[i] = lateralForce;
                }
                float tractionScale = SuspensionMath.CombinedTractionScale(driveForce, lateralForce, gripLimit);

                Vector3 totalForce = wheelForward * (driveForce * tractionScale) + wheelRight * (lateralForce * tractionScale);
                if (IsFinite(totalForce))
                {
                    // Apply tyre forces part-way up toward COM height: keeps some visible body roll
                    // and pitch but removes most of the overturning lever arm.
                    float comHeight = Vector3.Dot(centerOfMassWorld - hit.point, normal);
                    Vector3 applyPoint = hit.point + normal * (comHeight * (1f - Mathf.Clamp01(rollInfluence)));
                    ApplyContactForce(i, totalForce, applyPoint);
                }

                float applied = driveForce * tractionScale;
                drivetrain.Commit(i, applied);
                wheelTorque[i] = applied * radius;
                AdvanceSpin(i, dt);
            }

            groundedCount = grounded;
            CurrentMaxCompression = frameMaxCompression;
            if (grounded > 0) hasTouchedGround = true;

            ApplyAntiRoll(0, 1);
            ApplyAntiRoll(2, 3);

            // Airborne: limited attitude assist (plan §8.3). Round 7: upright torque is off below the
            // tilt deadband (damping only, low), so the car pitches naturally along the arc; the
            // upright term only ramps in as a safety net for big tumbles, still capped.
            if (grounded == 0)
            {
                if (AirborneAssistAllowed())
                {
                    AddAngularAcceleration(SuspensionMath.AirStabilizeAcceleration(
                        up, body.angularVelocity, airUprightStrength, airAngularDamping, maxAirAngularAccel,
                        airUprightDeadbandDegrees, airUprightRampDegrees, airSafetyDamping));
                }

                // Per-vehicle extra gravity (plan §8.6): rise/fall multipliers plus a soft fall-speed
                // cap, applied to this body only (Physics.gravity is never changed).
                if (AirborneAssistAllowed())
                {
                    float extraGravity = SuspensionMath.AirGravityAcceleration(
                        body.linearVelocity.y, Physics.gravity.magnitude,
                        airRiseGravityMultiplier, airFallGravityMultiplier, airGravityApexBlend,
                        maxFallSpeed, fallSpeedSoftZone, dt);
                    if (extraGravity != 0f && IsFinite(extraGravity))
                    {
                        body.AddForce(Vector3.up * extraGravity, ForceMode.Acceleration);
                    }
                }
            }
            else if (grounded < WheelCount)
            {
                // Partial contact is not free flight: keep the low partial-contact damping and let
                // the same >30 deg tilt safety net ramp in so a kerb/kicker roll cannot tip the car.
                AddAngularAcceleration(SuspensionMath.AirStabilizeAcceleration(
                    up, body.angularVelocity, airUprightStrength, partialContactAngularDamping, maxAirAngularAccel,
                    airUprightDeadbandDegrees, airUprightRampDegrees, airSafetyDamping));
            }

            UpdateTouchdownAndTelemetry(dt, grounded, frameMaxCompression, frameTotalSpringForce);
        }

        /// <summary>
        /// Touchdown grip-ramp timer and the airtime/peak/landing telemetry shown in the debug HUD
        /// (plan §8.6). Allocation-free; every value is a field. Last* properties hold the previous
        /// jump, the live lifetime values are exposed while a landing window is open.
        /// </summary>
        private void UpdateTouchdownAndTelemetry(float dt, int grounded, float frameMaxCompression, float frameTotalSpringForce)
        {
            Vector3 velocity = body.linearVelocity;
            float pitchDegrees = Mathf.Asin(Mathf.Clamp(transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;

            if (grounded == 0)
            {
                impactWindow = 0f;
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
                if (airTimeSeconds >= 0.13f && landingCooldown <= 0f)
                {
                    float severity = Mathf.InverseLerp(2.5f, 13f, -velocity.y);
                    if (severity > 0f)
                    {
                        impactWindow = 0.15f;
                        System.Array.Clear(landingImpulse, 0, WheelCount);
                        for (int i = 0; i < WheelCount; i++)
                        {
                            if (!wheelGrounded[i]) continue;
                            Landed?.Invoke(wheelContactPoint[i], wheelContactNormal[i], severity);
                            landingCooldown = 0.35f;
                            break;
                        }
                    }
                }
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

            if (impactWindow > 0f)
            {
                impactWindow -= dt;
                for (int i = 0; i < WheelCount; i++) landingImpulse[i] += suspensionImpulse[i];
            }
            if (touchdownTimer < touchdownGripRampSeconds) touchdownTimer += dt;
            if (landingWindowRemaining > 0f)
            {
                landingWindowRemaining -= dt;
                if (frameMaxCompression > landingPeakCompression) landingPeakCompression = frameMaxCompression;
                if (frameTotalSpringForce > landingPeakForce) landingPeakForce = frameTotalSpringForce;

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

        /// <summary>
        /// True when the air gravity/assist may act: always once the car has been in the air after a
        /// real takeoff, and from frame one when it was spawned in the air (drop tests). A car that
        /// spawned resting on the ground ignores the first frames before its first ground contact.
        /// </summary>
        private bool AirborneAssistAllowed()
        {
            return hasTouchedGround || !spawnOnGround;
        }

        private void AddAngularAcceleration(Vector3 acceleration)
        {
            if (IsFinite(acceleration) && acceleration.sqrMagnitude > 0f)
            {
                body.AddTorque(acceleration, ForceMode.Acceleration);
            }
        }

        /// <summary>Anti-roll bar: pushes the more compressed wheel up and the other down.</summary>
        // The chassis uses a shortened roll arm. The supporting body always feels
        // the reaction at the actual patch, including the anti-roll contribution.
        private void ApplyContactForce(int index, Vector3 force, Vector3 chassisPoint)
        {
            body.AddForceAtPosition(force, chassisPoint, ForceMode.Force);
            Rigidbody support = supports[index];
            if (support != null && !support.isKinematic)
                support.AddForceAtPosition(-force, wheelContactPoint[index], ForceMode.Force);
        }

        private void ApplyAntiRoll(int left, int right)
        {
            if (antiRollStiffness <= 0f || (!wheelGrounded[left] && !wheelGrounded[right])) return;

            float force = (wheelCompression[left] - wheelCompression[right]) * antiRollStiffness;
            if (!IsFinite(force) || force == 0f) return;

            if (wheelGrounded[left])
            {
                ApplyContactForce(left, wheelContactNormal[left] * force, wheelContactPoint[left]);
            }
            if (wheelGrounded[right])
            {
                ApplyContactForce(right, wheelContactNormal[right] * -force, wheelContactPoint[right]);
            }
        }

        private void AdvanceSpin(int i, float dt)
        {
            wheelSpinDegrees[i] = Mathf.Repeat(
                wheelSpinDegrees[i] + drivetrain.AngularSpeed(i) * Mathf.Rad2Deg * dt, 360f);
        }

        private void LateUpdate()
        {
            // Round 13: the visual hub height is solved at frame rate at the (interpolated) body
            // pose. Three allocation-free rays across the wheel's rolling footprint along the
            // suspension axis pick the highest surface under the tyre, so a step edge lifts the
            // wheel when its leading contact reaches it, and leaving the edge hands the wheel to a
            // rate-limited extension instead of a one-step teleport to full droop.
            float dt = Time.deltaTime;
            float restLength = Mathf.Max(0f, suspensionRestLength);
            float radius = Mathf.Max(0.01f, wheelRadius);
            float maxVisualLocalY = fenderLineY - radius;
            float footprint = Mathf.Clamp(visualFootprintFraction, 0f, 1f) * radius;
            float castLength = restLength + radius;
            int count = visualWheels != null ? Mathf.Min(visualWheels.Length, WheelCount) : 0;
            for (int i = 0; i < count; i++)
            {
                Transform visual = visualWheels[i];
                if (visual == null) continue;

                Vector3 mount = mountPoints[i];
                float minLocalY = mount.y - restLength;
                float targetY = minLocalY; // nothing under the footprint: full droop
                Vector3 footForward = Quaternion.AngleAxis(wheelSteerDegrees[i], Vector3.up) * Vector3.forward;
                float bestY = float.NegativeInfinity;
                for (int s = -1; s <= 1; s++)
                {
                    Vector3 origin = transform.TransformPoint(mount + footForward * (s * footprint));
                    if (!CastSuspensionRay(origin, -transform.up, castLength, out RaycastHit hit)) continue;
                    float normalUp = Mathf.Max(0.5f, Vector3.Dot(hit.normal, transform.up));
                    float y = transform.InverseTransformPoint(hit.point).y + radius * normalUp;
                    if (y > bestY) bestY = y;
                }
                if (bestY > float.NegativeInfinity) targetY = bestY;

                // Only local y moves: local x/z stay pinned to the mount (suspension axis only).
                float yLocal = SuspensionMath.VisualWheelLocalY(
                    visualLocalPositions[i].y, targetY, visualDroopSpeed, visualCompressSpeed, dt,
                    minLocalY, maxVisualLocalY);
                Vector3 local = new Vector3(mount.x, yLocal, mount.z);
                visualLocalPositions[i] = local;
                visual.position = transform.TransformPoint(local);
                visual.localRotation = Quaternion.Euler(wheelSpinDegrees[i], wheelSteerDegrees[i], 0f);
            }

            if (shockVisuals == null) return;
            int shockCount = Mathf.Min(shockVisuals.Length, WheelCount);
            for (int i = 0; i < shockCount; i++)
            {
                Transform shock = shockVisuals[i];
                if (shock == null) continue;
                Vector3 hubLocal = visualLocalPositions[i];
                float sign = Mathf.Sign(mountPoints[i].x);
                float topX = mountPoints[i].x - sign * ShockTopInset;
                hubLocal.x = mountPoints[i].x - sign * ShockHubInset;
                Vector3 topWorld = transform.TransformPoint(new Vector3(topX, fenderLineY, mountPoints[i].z));
                Vector3 hubWorld = transform.TransformPoint(hubLocal);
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
            drivetrain.Reset();
            pedalChordHeld = burnout = false;
            System.Array.Clear(wheelTorque, 0, WheelCount);
            DriftAmount = stuckTime = impactWindow = 0f;
            System.Array.Clear(landingImpulse, 0, WheelCount);
            landingCooldown = 0.35f;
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

            float restLength = Mathf.Max(0f, suspensionRestLength);
            for (int i = 0; i < WheelCount; i++)
            {
                visualLocalPositions[i] = new Vector3(
                    mountPoints[i].x, mountPoints[i].y - restLength, mountPoints[i].z);
                wheelSpinDegrees[i] = 0f;
                wheelSteerDegrees[i] = 0f;
                suspensionImpulse[i] = 0f;
                wheelGrounded[i] = false;
                supports[i] = null;
                wheelCompression[i] = 0f;
                relaxedLateralForce[i] = 0f;
                relaxedLongitudinalForce[i] = 0f;
            }
            groundedCount = 0;
            CurrentMaxCompression = 0f;
            touchdownTimer = 0f;
            wasAirborne = false;
            telemetryAirborne = false;
            hasTouchedGround = false;
            spawnOnGround = false;
            landingWindowRemaining = 0f;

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
                if (hit.rigidbody == body || hit.collider == null) continue;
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
