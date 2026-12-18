using UnityEngine;

namespace RoadCombat.Presentation
{
    /// <summary>
    /// Pure math for the free-look chase camera (owner round 6): swipe pixels -> yaw/pitch offsets
    /// in degrees per screen fraction (resolution independent), pitch clamp, yaw wrap, exponential
    /// smoothing and the auto-recenter timer. No scene objects, so all of it is EditMode-testable.
    /// </summary>
    public static class CameraOrbitMath
    {
        // Scene-builder / component defaults, kept here so tests use the same numbers as the scenes.
        public const float DefaultYawDegreesPerScreen = 180f;   // full screen width swipe = 180 deg
        public const float DefaultPitchDegreesPerScreen = 90f;  // full screen height swipe = 90 deg
        public const float DefaultMinPitchOffset = -25f;        // relative to the default chase elevation
        public const float DefaultMaxPitchOffset = 50f;         // relative to the default chase elevation
        public const float DefaultOrbitSharpness = 14f;         // light input smoothing (1/s)
        public const float DefaultRecenterDelay = 2.5f;         // seconds of moving without look input; 0 = off
        public const float DefaultRecenterSharpness = 8f;       // short ease back to default (1/s)
        public const float DefaultRecenterSpeedThreshold = 1.5f; // m/s; below this the look stays put

        // Round 11 chase-follow defaults (owner: camera must lag turns, not snap, and sit closer
        // to the 4.56 m car). Kept here so tests and scene defaults share one source.
        public const float DefaultChaseDistance = 6f;             // m behind the look pivot
        public const float DefaultChaseHeight = 2.3f;             // m above the look pivot
        public const float DefaultChaseLookHeight = 1.1f;         // m above the chassis root
        public const float DefaultChaseLookAhead = 3f;            // m ahead of the pivot
        public const float DefaultYawSmoothTime = 0.45f;          // s; critically damped follow time
        public const float DefaultMaxYawRate = 150f;              // deg/s cap against sharp turns/spins
        public const float DefaultVelocityHeadingMinSpeed = 4f;   // m/s; below this use chassis yaw
        public const float DefaultVelocityHeadingFullSpeed = 16f; // m/s; full travel-direction blend here
        public const float DefaultVelocityHeadingBlend = 0.5f;    // max blend toward travel direction
        public const float DefaultSpeedFovBoost = 5f;             // degrees of FOV at full speed
        public const float DefaultSpeedDistanceBoost = 1f;        // metres of pull-back at full speed
        public const float DefaultSpeedBoostFullSpeed = 25f;      // m/s (about 90 km/h) = full boost
        public const float DefaultSpeedBoostSharpness = 2.5f;     // 1/s; smooths the speed widening

        /// <summary>Horizontal swipe pixels -> yaw offset delta in degrees.</summary>
        public static float SwipeYawDelta(float deltaX, float screenWidth, float degreesPerScreen)
        {
            if (float.IsNaN(deltaX) || float.IsNaN(screenWidth) || float.IsNaN(degreesPerScreen)) return 0f;
            if (screenWidth <= 0f) return 0f;
            return deltaX / screenWidth * degreesPerScreen;
        }

        /// <summary>Vertical swipe pixels -> pitch offset delta in degrees (finger up = higher camera).</summary>
        public static float SwipePitchDelta(float deltaY, float screenHeight, float degreesPerScreen)
        {
            if (float.IsNaN(deltaY) || float.IsNaN(screenHeight) || float.IsNaN(degreesPerScreen)) return 0f;
            if (screenHeight <= 0f) return 0f;
            return deltaY / screenHeight * degreesPerScreen;
        }

        public static float ClampPitchOffset(float pitchOffset, float min, float max)
        {
            if (float.IsNaN(pitchOffset)) return 0f;
            if (float.IsNaN(min)) min = DefaultMinPitchOffset;
            if (float.IsNaN(max)) max = DefaultMaxPitchOffset;
            if (min > max)
            {
                float t = min;
                min = max;
                max = t;
            }
            return pitchOffset < min ? min : (pitchOffset > max ? max : pitchOffset);
        }

        /// <summary>Wraps a yaw offset into [-180, 180) so unclamped full 360 orbits stay bounded.</summary>
        public static float WrapYawOffset(float yawOffset)
        {
            if (float.IsNaN(yawOffset) || float.IsInfinity(yawOffset)) return 0f;
            return Mathf.Repeat(yawOffset + 180f, 360f) - 180f;
        }

        /// <summary>Frame-rate independent exponential approach toward <paramref name="target"/>.</summary>
        public static float Smooth(float current, float target, float sharpness, float dt)
        {
            if (float.IsNaN(current) || float.IsNaN(target)) return 0f;
            if (dt <= 0f || sharpness <= 0f || float.IsNaN(sharpness)) return current;
            return Mathf.Lerp(current, target, 1f - Mathf.Exp(-sharpness * dt));
        }

        /// <summary>Like <see cref="Smooth"/> but takes the shortest angular path and stays wrapped.</summary>
        public static float SmoothAngle(float current, float target, float sharpness, float dt)
        {
            if (float.IsNaN(current) || float.IsNaN(target)) return 0f;
            if (dt <= 0f || sharpness <= 0f || float.IsNaN(sharpness)) return WrapYawOffset(current);
            float delta = Mathf.DeltaAngle(current, target);
            float blend = 1f - Mathf.Exp(-sharpness * dt);
            return WrapYawOffset(current + delta * blend);
        }

        /// <summary>
        /// Critically damped angular follow (round 11): eases <paramref name="current"/> toward
        /// <paramref name="target"/> on the shortest arc, carries angular velocity state so a
        /// step input converges without overshoot, and caps the per-step rate at
        /// <paramref name="maxRateDegPerSecond"/> (non-positive disables the cap).
        /// <paramref name="smoothTime"/> is the critically damped time constant in the Unity
        /// SmoothDamp sense (omega = 2 / smoothTime), so a steady turn trails by about smoothTime
        /// seconds. Returns wrapped yaw in [-180, 180); <paramref name="velocityDegPerSecond"/> is
        /// the angular rate of the returned yaw.
        /// </summary>
        public static float DampedYaw(float current, float target, ref float velocityDegPerSecond, float smoothTime, float maxRateDegPerSecond, float dt)
        {
            if (float.IsNaN(current) || float.IsNaN(target))
            {
                velocityDegPerSecond = 0f;
                return 0f;
            }
            if (dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt))
            {
                return WrapYawOffset(current);
            }
            if (float.IsNaN(velocityDegPerSecond) || float.IsInfinity(velocityDegPerSecond))
            {
                velocityDegPerSecond = 0f;
            }
            if (smoothTime <= 0f || float.IsNaN(smoothTime) || float.IsInfinity(smoothTime))
            {
                velocityDegPerSecond = 0f;
                return WrapYawOffset(target);
            }

            float omega = 2f / smoothTime;
            // Error in target-local space (current - target on the shortest arc) so 359 -> 1 wraps.
            float error = Mathf.DeltaAngle(target, current);
            float velocity = velocityDegPerSecond;
            float b = velocity + omega * error;
            float decay = Mathf.Exp(-omega * dt);
            float nextError = (error + b * dt) * decay;
            float nextVelocity = (velocity - omega * b * dt) * decay;

            float step = nextError - error;
            if (maxRateDegPerSecond > 0f && !float.IsNaN(maxRateDegPerSecond))
            {
                float maxStep = maxRateDegPerSecond * dt;
                if (step > maxStep)
                {
                    step = maxStep;
                    nextError = error + step;
                    nextVelocity = step / dt;
                }
                else if (step < -maxStep)
                {
                    step = -maxStep;
                    nextError = error + step;
                    nextVelocity = step / dt;
                }
            }

            velocityDegPerSecond = nextVelocity;
            return WrapYawOffset(target + nextError);
        }

        /// <summary>
        /// Target heading for the chase yaw (round 11): the car's yaw, blended toward the
        /// horizontal travel direction between <paramref name="fullSpeed"/> and
        /// <paramref name="lowSpeed"/> (smoothstep, capped at <paramref name="maxBlend"/>).
        /// Below <paramref name="lowSpeed"/> and while reversing (velocity opposing the car's
        /// forward) it returns the car yaw unchanged, so stopped cars and reversing never spin
        /// the camera around.
        /// </summary>
        public static float ChaseHeadingTarget(float carYaw, Vector3 velocity, float lowSpeed, float fullSpeed, float maxBlend)
        {
            if (float.IsNaN(carYaw)) return 0f;
            float yaw = WrapYawOffset(carYaw);
            float vx = velocity.x;
            float vz = velocity.z;
            if (float.IsNaN(vx) || float.IsNaN(vz)) return yaw;
            if (float.IsNaN(lowSpeed) || lowSpeed < 0f) lowSpeed = 0f;
            float speed = Mathf.Sqrt(vx * vx + vz * vz);
            if (speed <= 0f || speed < lowSpeed) return yaw;
            float yawRad = carYaw * Mathf.Deg2Rad;
            float forwardX = Mathf.Sin(yawRad);
            float forwardZ = Mathf.Cos(yawRad);
            if (vx * forwardX + vz * forwardZ < 0f) return yaw; // reversing: stay behind the car nose
            if (float.IsNaN(maxBlend) || maxBlend <= 0f) return yaw;
            float high = float.IsNaN(fullSpeed) || fullSpeed <= lowSpeed ? lowSpeed + 0.0001f : fullSpeed;
            float t = Mathf.Clamp01((speed - lowSpeed) / (high - lowSpeed));
            float weight = t * t * (3f - 2f * t) * Mathf.Clamp01(maxBlend);
            float velocityYaw = Mathf.Atan2(vx, vz) * Mathf.Rad2Deg;
            return WrapYawOffset(carYaw + Mathf.DeltaAngle(carYaw, velocityYaw) * weight);
        }

        /// <summary>0..1 speed fraction for the modest speed FOV/distance widening.</summary>
        public static float SpeedBoostFraction(float speed, float fullSpeed)
        {
            if (float.IsNaN(speed) || float.IsNaN(fullSpeed) || speed <= 0f || fullSpeed <= 0f || float.IsInfinity(fullSpeed)) return 0f;
            float t = speed / fullSpeed;
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            return t;
        }

        /// <summary>Extra vertical FOV in degrees at <paramref name="speed"/> (0 at rest, max at fullSpeed).</summary>
        public static float SpeedFovBoost(float speed, float fullSpeed, float maxBoostDegrees)
        {
            if (float.IsNaN(maxBoostDegrees) || maxBoostDegrees <= 0f) return 0f;
            return SpeedBoostFraction(speed, fullSpeed) * maxBoostDegrees;
        }

        /// <summary>Field of view at <paramref name="speed"/>: base FOV plus the modest speed boost.</summary>
        public static float SpeedFov(float baseFov, float speed, float fullSpeed, float maxBoostDegrees)
        {
            return baseFov + SpeedFovBoost(speed, fullSpeed, maxBoostDegrees);
        }

        /// <summary>Chase distance at <paramref name="speed"/>: base distance plus the modest pull-back.</summary>
        public static float DistanceForSpeed(float baseDistance, float speed, float fullSpeed, float maxDistanceBoost)
        {
            if (float.IsNaN(maxDistanceBoost) || maxDistanceBoost <= 0f) return baseDistance;
            return baseDistance + SpeedBoostFraction(speed, fullSpeed) * maxDistanceBoost;
        }

        /// <summary>Auto-recenter idle timer only advances while the car is moving.</summary>
        public static float AdvanceRecenterTimer(float timer, float dt, bool moving)
        {
            if (float.IsNaN(timer) || timer < 0f) timer = 0f;
            if (!moving || dt <= 0f || float.IsNaN(dt)) return timer;
            return timer + dt;
        }

        /// <summary>
        /// True when the car has been moving long enough without look input and the camera is off
        /// the default chase offset. A non-positive <paramref name="delay"/> disables auto-recenter.
        /// </summary>
        public static bool ShouldRecenter(float timer, float delay, float yawOffset, float pitchOffset)
        {
            if (float.IsNaN(delay) || delay <= 0f) return false;
            if (Mathf.Abs(yawOffset) < 0.01f && Mathf.Abs(pitchOffset) < 0.01f) return false;
            return timer >= delay;
        }
    }
}
