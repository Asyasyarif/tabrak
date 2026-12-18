using RoadCombat.Combat;
using RoadCombat.Vehicles;
using UnityEngine;

namespace RoadCombat.Presentation
{
    /// <summary>
    /// Third-person chase camera (plan §11.3). Follows the target transform, keeps the forward
    /// route readable with look-ahead, and pulls in on collisions instead of clipping through walls.
    /// Round 11: the chase yaw lags the car with critically damped smoothing (no rigid lock, no
    /// roll, no body-pitch jitter) and the framing sits closer with a modest speed FOV/distance boost.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public Transform target;
        public float distance = CameraOrbitMath.DefaultChaseDistance;
        public float height = CameraOrbitMath.DefaultChaseHeight;
        public float lookHeight = CameraOrbitMath.DefaultChaseLookHeight;
        public float lookAhead = CameraOrbitMath.DefaultChaseLookAhead;
        public float positionSharpness = 10f;
        // Round 10 (owner: landing bounce must be visible): vertical follow uses a higher sharpness
        // than the horizontal follow, so a 1-2 Hz landing bounce reaches the camera instead of being
        // filtered out (at 10/s a 1.5 Hz bob kept only ~70% of its amplitude; at 24/s ~93%).
        public float verticalSharpness = 24f;
        public float collisionRadius = 0.4f;
        public float minDistance = 0.6f;
        public LayerMask collisionMask = ~0;
        public float snapDistanceThreshold = 15f;

        // Round 11 chase-follow (owner: camera turned rigidly with the car and sat too far back).
        public float yawSmoothTime = CameraOrbitMath.DefaultYawSmoothTime;          // 0 snaps to the car
        public float maxYawRate = CameraOrbitMath.DefaultMaxYawRate;                // deg/s cap
        public float velocityHeadingMinSpeed = CameraOrbitMath.DefaultVelocityHeadingMinSpeed;
        public float velocityHeadingFullSpeed = CameraOrbitMath.DefaultVelocityHeadingFullSpeed;
        public float velocityHeadingBlend = CameraOrbitMath.DefaultVelocityHeadingBlend;
        public float speedFovBoost = CameraOrbitMath.DefaultSpeedFovBoost;          // degrees at full speed
        public float speedDistanceBoost = CameraOrbitMath.DefaultSpeedDistanceBoost; // metres at full speed
        public float speedBoostFullSpeed = CameraOrbitMath.DefaultSpeedBoostFullSpeed;
        public float speedBoostSharpness = CameraOrbitMath.DefaultSpeedBoostSharpness;

        // Free-look orbit (owner round 6). Defaults live in CameraOrbitMath so tests share them.
        public float yawSensitivity = CameraOrbitMath.DefaultYawDegreesPerScreen;
        public float pitchSensitivity = CameraOrbitMath.DefaultPitchDegreesPerScreen;
        public float minPitchOffset = CameraOrbitMath.DefaultMinPitchOffset;
        public float maxPitchOffset = CameraOrbitMath.DefaultMaxPitchOffset;
        public float orbitSharpness = CameraOrbitMath.DefaultOrbitSharpness;
        public float recenterDelay = CameraOrbitMath.DefaultRecenterDelay;         // 0 disables auto-recenter
        public float recenterSharpness = CameraOrbitMath.DefaultRecenterSharpness; // short ease, reset + auto recenter
        public float recenterSpeedThreshold = CameraOrbitMath.DefaultRecenterSpeedThreshold;

        // Round 11 integration: combat shake hook (CombatFeedback.ShakeRequested). Wired by
        // CombatSpikeSetup.Install; runtime subscribes once in OnEnable, unsubscribes in OnDisable.
        public TargetRegistry combatRegistry;
        public float shakeDecayPerSecond = CameraShakeMath.DefaultDecayPerSecond;
        public float shakeMaxOffset = CameraShakeMath.DefaultMaxOffset;
        public float shakeMaxAngleDegrees = CameraShakeMath.DefaultMaxAngleDegrees;
        public float shakeFalloffRadius = CameraShakeMath.DefaultFalloffRadius;
        public float shakeFrequency = CameraShakeMath.DefaultFrequency;
        public float shakeSeed = 0.37f;

        // ponytail: 8 hits is plenty for one chase camera; switch to SphereCastAll if a scene ever exceeds it.
        private readonly RaycastHit[] hits = new RaycastHit[8];
        private bool snapRequested = true;

        private float targetYawOffset;
        private float targetPitchOffset;
        private float yawOffset;
        private float pitchOffset;
        private float lookIdleTimer;
        private bool isLooking;
        private bool recentering;
        private Transform cachedTarget;
        private Rigidbody targetBody;
        private Vector3 lastTargetPosition;
        private Vector3 targetVelocity;

        private Camera cachedCamera;
        private float baseFieldOfView = 60f;
        private float chaseYaw;
        private float chaseYawVelocity;
        private bool chaseYawInitialized;
        // Aim height filtered with the same vertical sharpness as the position so the r10 landing
        // bob still translates the camera without pitching it (body pitch is ignored entirely).
        private float smoothedLookY;
        private bool smoothedLookInitialized;
        private float speedBoost;
        private Vector3 smoothedPosition;
        public enum ShakeLevel { Off, Low, Medium, High }
        private const string ShakeKey = "tabrak.camera.shake";
        public ShakeLevel Level { get; private set; } = ShakeLevel.Low;
        private float shotAge = 1f;
        private float rocketAge = 1f;

        public void SetShakeLevel(ShakeLevel level, bool save = false)
        {
            Level = (ShakeLevel)Mathf.Clamp((int)level, 0, 3);
            ClearEffects();
            if (save)
            {
                PlayerPrefs.SetInt(ShakeKey, (int)Level);
                PlayerPrefs.Save();
            }
        }

        private void ClearEffects()
        {
            shotAge = rocketAge = 1f;
            landingDip = shakeTrauma = 0f;
        }

        private float shakeTrauma;
        private bool shakeSubscribed;

        public float YawOffset => yawOffset;
        public float PitchOffset => pitchOffset;
        public float TargetYawOffset => targetYawOffset;
        public float TargetPitchOffset => targetPitchOffset;
        public bool IsLooking => isLooking;
        public bool IsRecentering => recentering;
        public float ChaseYaw => chaseYaw;
        public float SpeedBoost => speedBoost;
        public float ShakeTrauma => shakeTrauma;

        private void Awake()
        {
            SetShakeLevel((ShakeLevel)PlayerPrefs.GetInt(ShakeKey, (int)ShakeLevel.Low));
            HapticsEnabled = PlayerPrefs.GetInt(HapticKey, 0) == 1;
            cachedCamera = GetComponent<Camera>();
            if (cachedCamera != null) baseFieldOfView = cachedCamera.fieldOfView;
        }

        private void OnEnable() => SubscribeShake();

        private RaycastVehicle followedCar;
        private CombatVfxSystem landingFx;
        private float landingDip;

        public event System.Action<float> LandingHapticRequested;
        private const string HapticKey = "tabrak.haptics";
        public bool HapticsEnabled { get; private set; }
        private float nextHaptic;
        private float lastGunTime = float.NegativeInfinity;

        public void SetHaptics(bool enabled)
        {
            HapticsEnabled = enabled;
            PlayerPrefs.SetInt(HapticKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        private void Pulse(float strength)
        {
            if (!HapticsEnabled || !Application.isFocused || Time.unscaledTime < nextHaptic) return;
            nextHaptic = Time.unscaledTime + 0.25f;
            MobileImpact.Play(strength);
        }

        private void OnDisable()
        {
            UnsubscribeShake();
            if (followedCar != null) followedCar.Landed -= OnLanding;
            followedCar = null;
            cachedTarget = null;
            landingDip = 0f;
        }

        private void OnLanding(Vector3 point, Vector3 normal, float severity)
        {
            if (Level != ShakeLevel.Off) landingDip = 0.2f * Mathf.InverseLerp(0.25f, 1f, severity);
            if (landingFx != null) landingFx.SpawnLanding(point, normal, severity);
            LandingHapticRequested?.Invoke(severity);
            if (severity > 0.6f) Pulse(severity * 0.45f);
        }

        private void OnDestroy() => UnsubscribeShake();

        /// <summary>Serialized combat feedback wiring used by scene builders; runtime subscribes in OnEnable.</summary>
        public void BindCombatRegistry(TargetRegistry registry)
        {
            if (combatRegistry == registry) return;
            UnsubscribeShake();
            combatRegistry = registry;
            if (shakeSubscribed == false && Application.isPlaying && isActiveAndEnabled) SubscribeShake();
        }

        /// <summary>Adds a trauma pulse at a world position (also usable directly by tests/dev tools).</summary>
        public void AddShake(Vector3 worldPosition, float amplitude)
        {
            if (Level == ShakeLevel.Off || float.IsNaN(amplitude) || amplitude <= 0f) return;
            float distance = Vector3.Distance(worldPosition, transform.position);
            // Rocket impact and destruction may both arrive on the same tick.
            shakeTrauma = Mathf.Max(shakeTrauma, CameraShakeMath.AddTrauma(0f, amplitude, distance, shakeFalloffRadius));
        }

        private void OnShot(Transform owner, ShotKind kind)
        {
            if (owner != target) return;
            if (kind == ShotKind.Rocket)
            {
                Pulse(0.65f);
                if (Level != ShakeLevel.Off) rocketAge = 0f;
            }
            else
            {
                // One tap on burst onset, even when firing continuously.
                if (Time.unscaledTime - lastGunTime > 0.25f) Pulse(0.3f);
                lastGunTime = Time.unscaledTime;
                if (Level != ShakeLevel.Off) shotAge = 0f;
            }
        }

        private void SubscribeShake()
        {
            if (shakeSubscribed || combatRegistry == null) return;
            combatRegistry.Feedback.ShakeRequested += AddShake;
            combatRegistry.Feedback.ShotFired += OnShot;
            shakeSubscribed = true;
        }

        private void UnsubscribeShake()
        {
            if (!shakeSubscribed) return;
            if (combatRegistry != null) combatRegistry.Feedback.ShakeRequested -= AddShake;
            if (combatRegistry != null) combatRegistry.Feedback.ShotFired -= OnShot;
            ClearEffects();
            shakeSubscribed = false;
        }

        /// <summary>Snap on the next LateUpdate instead of interpolating (respawn/teleport).</summary>
        public void SnapToTarget() => snapRequested = true;

        /// <summary>Look drag started on the look zone (pauses auto-recenter).</summary>
        public void BeginLook()
        {
            isLooking = true;
            lookIdleTimer = 0f;
        }

        /// <summary>Look drag ended (release, cancel, focus loss, pause, disable).</summary>
        public void EndLook()
        {
            isLooking = false;
            lookIdleTimer = 0f;
        }

        /// <summary>Swipes delta pixels of look input into the smoothed orbit targets.</summary>
        public void ApplyLookDelta(Vector2 deltaPixels)
        {
            if (recentering)
            {
                // Continue from where the eased pose currently is so a new drag never snaps back.
                targetYawOffset = yawOffset;
                targetPitchOffset = pitchOffset;
                recentering = false;
            }

            float screenWidth = Screen.width > 0 ? Screen.width : 1f;
            float screenHeight = Screen.height > 0 ? Screen.height : 1f;
            targetYawOffset = CameraOrbitMath.WrapYawOffset(targetYawOffset +
                CameraOrbitMath.SwipeYawDelta(deltaPixels.x, screenWidth, yawSensitivity));
            targetPitchOffset = CameraOrbitMath.ClampPitchOffset(targetPitchOffset +
                CameraOrbitMath.SwipePitchDelta(deltaPixels.y, screenHeight, pitchSensitivity), minPitchOffset, maxPitchOffset);
            lookIdleTimer = 0f;
        }

        /// <summary>Reset button: ease back to the default chase offset with a short ease.</summary>
        public void ResetOrbit()
        {
            targetYawOffset = 0f;
            targetPitchOffset = 0f;
            lookIdleTimer = 0f;
            recentering = true;
        }

        /// <summary>
        /// Camera position behind the target. The pivot is targetPosition + up * lookHeight; the camera
        /// sits <paramref name="distance"/> behind that pivot along the target yaw and
        /// <paramref name="height"/> above it.
        /// </summary>
        public static Vector3 ComputeDesiredPosition(Vector3 targetPosition, float targetYaw, float distance, float height, float lookHeight)
        {
            Vector3 pivot = targetPosition + Vector3.up * lookHeight;
            Vector3 forward = Quaternion.Euler(0f, targetYaw, 0f) * Vector3.forward;
            return pivot + Vector3.up * height - forward * distance;
        }

        /// <summary>
        /// Desired position with free-look offsets: orbits on the sphere of radius
        /// sqrt(distance^2 + height^2) around the look pivot at the target yaw + yaw offset, with
        /// the elevation raised/lowered by the clamped pitch offset. Zero offsets equal
        /// <see cref="ComputeDesiredPosition"/>.
        /// </summary>
        public static Vector3 ComputeOrbitPosition(
            Vector3 targetPosition, float targetYaw, float yawOffset, float pitchOffset,
            float distance, float height, float lookHeight, float minPitchOffset, float maxPitchOffset)
        {
            Vector3 pivot = targetPosition + Vector3.up * lookHeight;
            float baseElevation = Mathf.Atan2(height, distance) * Mathf.Rad2Deg;
            float elevation = (baseElevation + CameraOrbitMath.ClampPitchOffset(pitchOffset, minPitchOffset, maxPitchOffset)) * Mathf.Deg2Rad;
            float radius = Mathf.Sqrt(distance * distance + height * height);
            Vector3 forward = Quaternion.Euler(0f, targetYaw + yawOffset, 0f) * Vector3.forward;
            float horizontal = radius * Mathf.Cos(elevation);
            float vertical = radius * Mathf.Sin(elevation);
            return pivot + Vector3.up * vertical - forward * horizontal;
        }

        /// <summary>
        /// Smooths the camera toward <paramref name="desired"/> with exponential sharpness
        /// (1/s); the vertical axis uses <paramref name="verticalSharpness"/> so body bob and
        /// landing bounce keep their amplitude while the horizontal follow stays soft. Zero or
        /// negative sharpness (or a non-positive dt) leaves that axis unchanged.
        /// </summary>
        public static Vector3 BlendPosition(Vector3 current, Vector3 desired, float horizontalSharpness, float verticalSharpness, float dt)
        {
            if (dt <= 0f || float.IsNaN(dt)) return current;
            float horizontal = horizontalSharpness > 0f ? 1f - Mathf.Exp(-horizontalSharpness * dt) : 0f;
            float vertical = verticalSharpness > 0f ? 1f - Mathf.Exp(-verticalSharpness * dt) : 0f;
            return new Vector3(
                Mathf.Lerp(current.x, desired.x, horizontal),
                Mathf.Lerp(current.y, desired.y, vertical),
                Mathf.Lerp(current.z, desired.z, horizontal));
        }

        /// <summary>
        /// Allowed distance along the pivot-to-camera ray. No hit (hitDistance &lt;= 0) or a hit at or
        /// beyond <paramref name="desiredDistance"/> returns <paramref name="desiredDistance"/>. Otherwise the
        /// hit is pulled in by <paramref name="radius"/> and clamped into
        /// [min(minDistance, desiredDistance), desiredDistance].
        /// </summary>
        public static float ResolveCollisionDistance(float desiredDistance, float hitDistance, float radius, float minDistance)
        {
            if (hitDistance <= 0f || hitDistance >= desiredDistance) return desiredDistance;
            float floor = Mathf.Min(minDistance, desiredDistance);
            return Mathf.Clamp(hitDistance - radius, floor, desiredDistance);
        }

        private void LateUpdate()
        {
            if (target == null) return;

            float dt = Time.deltaTime;
            float speed = UpdateOrbit(dt);

            float horizontalSpeed = Mathf.Sqrt(targetVelocity.x * targetVelocity.x + targetVelocity.z * targetVelocity.z);
            float desiredHeading = CameraOrbitMath.ChaseHeadingTarget(
                target.eulerAngles.y, targetVelocity, velocityHeadingMinSpeed, velocityHeadingFullSpeed, velocityHeadingBlend);

            // A teleport/recover/snap resets the heading state too, so the camera never eases across
            // the arena or spins through 180 degrees after a respawn.
            bool teleported = Vector3.Distance(transform.position, target.position) > snapDistanceThreshold;
            bool snap = snapRequested || teleported || !chaseYawInitialized || !smoothedLookInitialized;

            if (snap)
            {
                chaseYaw = desiredHeading;
                chaseYawVelocity = 0f;
            }
            else
            {
                chaseYaw = CameraOrbitMath.DampedYaw(chaseYaw, desiredHeading, ref chaseYawVelocity, yawSmoothTime, maxYawRate, dt);
            }

            float boostTarget = CameraOrbitMath.SpeedBoostFraction(horizontalSpeed, speedBoostFullSpeed);
            if (snap || dt <= 0f || float.IsNaN(dt))
            {
                speedBoost = boostTarget;
            }
            else
            {
                speedBoost = CameraOrbitMath.Smooth(speedBoost, boostTarget, speedBoostSharpness, dt);
            }

            float effectiveDistance = distance + speedDistanceBoost * speedBoost;
            if (cachedCamera != null)
            {
                cachedCamera.fieldOfView = baseFieldOfView + speedFovBoost * speedBoost;
            }

            Vector3 pivot = target.position + Vector3.up * lookHeight;
            Vector3 desired = ComputeOrbitPosition(
                target.position, chaseYaw, yawOffset, pitchOffset,
                effectiveDistance, height, lookHeight, minPitchOffset, maxPitchOffset);

            Vector3 toDesired = desired - pivot;
            float desiredLength = toDesired.magnitude;
            if (desiredLength > 0.0001f)
            {
                Vector3 direction = toDesired / desiredLength;
                float hitDistance = ClosestBlockingHit(pivot, direction, desiredLength);
                float allowed = ResolveCollisionDistance(desiredLength, hitDistance, collisionRadius, minDistance);
                desired = pivot + direction * allowed;
            }
            // Smooth state is kept separate from transform.position so the additive shake below
            // never feeds back into the follow smoothing.
            smoothedPosition = snap
                ? desired
                : BlendPosition(smoothedPosition, desired, positionSharpness, verticalSharpness, dt);
            snapRequested = false;
            chaseYawInitialized = true;

            // Body pitch and roll never reach the aim: the look target moves along the horizontal
            // chase heading and its height is filtered at the same vertical sharpness as the camera
            // position, so landings bob the camera without pitching it.
            float targetLookY = target.position.y + lookHeight;
            smoothedLookY = snap ? targetLookY : CameraOrbitMath.Smooth(smoothedLookY, targetLookY, verticalSharpness, dt);
            smoothedLookInitialized = true;

            Vector3 headingForward = Quaternion.Euler(0f, chaseYaw, 0f) * Vector3.forward;
            Vector3 lookTarget = new Vector3(pivot.x, smoothedLookY, pivot.z) + headingForward * lookAhead;
            Vector3 lookDirection = lookTarget - smoothedPosition;
            Quaternion baseRotation = lookDirection.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(lookDirection, Vector3.up)
                : transform.rotation;

            if (Level == ShakeLevel.Off || (shakeTrauma <= 0f && landingDip <= 0f &&
                shotAge >= 0.145f && rocketAge >= 0.1f))
            {
                transform.SetPositionAndRotation(smoothedPosition, baseRotation);
                return;
            }

            // Camera effects stay out of the follow state and gun line. Never rotate on fire.
            float gain = Level == ShakeLevel.Low ? 1f : Level == ShakeLevel.Medium ? 1.5f : 2f;
            float limit = Mathf.Max(0f, shakeMaxOffset);
            float angle = Mathf.Max(0f, shakeMaxAngleDegrees);
            float kick = Mathf.Max(0.05f * CameraShakeMath.RecoilEnvelope(shotAge, false),
                0.2f * CameraShakeMath.RecoilEnvelope(rocketAge, true));
            Vector3 offset = baseRotation * Vector3.back * (kick * limit);
            offset.y -= landingDip * limit;
            Vector3 euler = Vector3.zero;
            if (shakeTrauma > 0f)
            {
                offset += CameraShakeMath.Offset(shakeTrauma, limit * 0.45f, Time.time, shakeFrequency, shakeSeed);
                euler = CameraShakeMath.Euler(shakeTrauma, angle * 0.45f, Time.time, shakeFrequency, shakeSeed);
                euler.z = 0f;
            }
            transform.SetPositionAndRotation(smoothedPosition + Vector3.ClampMagnitude(offset * gain, limit),
                baseRotation * Quaternion.Euler(Vector3.ClampMagnitude(euler * gain, angle)));
            shakeTrauma = CameraShakeMath.Decay(shakeTrauma, dt, shakeDecayPerSecond);
            landingDip = Mathf.MoveTowards(landingDip, 0f, dt * (0.2f / 0.12f));
            shotAge += dt;
            rocketAge += dt;
        }

        private float UpdateOrbit(float dt)
        {
            if (target != cachedTarget)
            {
                if (followedCar != null) followedCar.Landed -= OnLanding;
                followedCar = target.GetComponentInParent<RaycastVehicle>();
                if (followedCar != null) followedCar.Landed += OnLanding;
                landingFx = combatRegistry != null ? combatRegistry.GetComponent<CombatVfxSystem>() : null;
                cachedTarget = target;
                targetBody = target != null ? target.GetComponentInParent<Rigidbody>() : null;
                lastTargetPosition = target != null ? target.position : Vector3.zero;
                targetVelocity = Vector3.zero;
                chaseYawInitialized = false;
                smoothedLookInitialized = false;
            }

            Vector3 velocity;
            if (targetBody != null)
            {
                velocity = targetBody.linearVelocity;
            }
            else
            {
                Vector3 moved = target.position - lastTargetPosition;
                velocity = dt > 0f ? moved / dt : Vector3.zero;
            }
            lastTargetPosition = target.position;
            targetVelocity = velocity;
            float speed = velocity.magnitude;

            bool moving = speed > recenterSpeedThreshold;
            if (!isLooking)
            {
                lookIdleTimer = CameraOrbitMath.AdvanceRecenterTimer(lookIdleTimer, dt, moving);
                if (!recentering && CameraOrbitMath.ShouldRecenter(lookIdleTimer, recenterDelay, targetYawOffset, targetPitchOffset))
                {
                    targetYawOffset = 0f;
                    targetPitchOffset = 0f;
                    recentering = true;
                }
            }

            if (recentering)
            {
                yawOffset = CameraOrbitMath.SmoothAngle(yawOffset, 0f, recenterSharpness, dt);
                pitchOffset = CameraOrbitMath.Smooth(pitchOffset, 0f, recenterSharpness, dt);
                if (Mathf.Abs(yawOffset) < 0.05f && Mathf.Abs(pitchOffset) < 0.05f)
                {
                    yawOffset = 0f;
                    pitchOffset = 0f;
                    recentering = false;
                }
            }
            else
            {
                yawOffset = CameraOrbitMath.SmoothAngle(yawOffset, targetYawOffset, orbitSharpness, dt);
                pitchOffset = CameraOrbitMath.Smooth(pitchOffset, targetPitchOffset, orbitSharpness, dt);
            }

            return speed;
        }

        /// <summary>Closest blocking hit distance along the ray; 0 means nothing blocks it.</summary>
        private float ClosestBlockingHit(Vector3 origin, Vector3 direction, float maxDistance)
        {
            int count = Physics.SphereCastNonAlloc(origin, collisionRadius, direction, hits, maxDistance, collisionMask, QueryTriggerInteraction.Ignore);
            float closest = 0f;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null || hit.distance <= 0f) continue;
                if (target != null && hit.collider.transform.IsChildOf(target)) continue;
                if (closest <= 0f || hit.distance < closest) closest = hit.distance;
            }
            return closest;
        }
    }
}
