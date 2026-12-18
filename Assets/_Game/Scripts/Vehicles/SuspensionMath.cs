using UnityEngine;

namespace RoadCombat.Vehicles
{
    /// <summary>
    /// Pure suspension/traction math used by <see cref="RaycastVehicle"/> (plan §8.2) and covered
    /// by EditMode tests. Every function is total: non-finite or degenerate inputs fall back to a
    /// neutral safe value instead of propagating NaN/Inf.
    /// </summary>
    public static class SuspensionMath
    {
        /// <summary>
        /// Hooke spring + damper along the contact normal:
        /// <c>F = k * compression - c * extensionVelocity</c>, clamped to <c>[0, maxForce]</c>.
        /// <paramref name="extensionVelocity"/> is the body point velocity along the contact normal:
        /// positive when the body moves away from the ground (extends), negative when moving into
        /// it (compresses). Never returns a negative (ground-pulling) force.
        /// </summary>
        public static float ComputeSpringForce(
            float compression,
            float springStiffness,
            float springDamper,
            float extensionVelocity,
            float maxForce)
        {
            if (!IsFinite(compression) || !IsFinite(springStiffness) || !IsFinite(springDamper)
                || !IsFinite(extensionVelocity) || !IsFinite(maxForce))
            {
                return 0f;
            }

            if (compression <= 0f || springStiffness <= 0f || springDamper < 0f || maxForce <= 0f) return 0f;

            float force = springStiffness * compression - springDamper * extensionVelocity;
            if (!IsFinite(force) || force <= 0f) return 0f;
            return force > maxForce ? maxForce : force;
        }

        /// <summary>
        /// Damping coefficient (N per m/s) for the current suspension velocity: compressing
        /// (<paramref name="extensionVelocity"/> &lt; 0, the body moving toward the ground) uses the
        /// firmer <paramref name="bumpDamper"/>; extending (rebound, &gt; 0) uses
        /// <paramref name="reboundDamper"/>. Negative or invalid dampers are treated as 0.
        /// </summary>
        public static float DampingCoefficient(float extensionVelocity, float bumpDamper, float reboundDamper)
        {
            if (!IsFinite(extensionVelocity) || !IsFinite(bumpDamper) || !IsFinite(reboundDamper)) return 0f;
            float bump = Mathf.Max(0f, bumpDamper);
            float rebound = Mathf.Max(0f, reboundDamper);
            return extensionVelocity < 0f ? bump : rebound;
        }

        /// <summary>
        /// Progressive bump-stop force (N) that only acts once <paramref name="compression"/>
        /// enters the last <paramref name="zoneFraction"/> of <paramref name="restLength"/>. Zero
        /// everywhere below the zone and rising quadratically (<c>k * t^2 * zoneWidth</c>) to
        /// <c>bumpStopStiffness * zoneWidth</c> at full travel: continuous in value and slope at
        /// the zone entry and monotonic, so a landing squashes instead of hitting a hard step.
        /// Never negative; invalid input or zero stiffness returns 0.
        /// </summary>
        public static float BumpStopForce(float compression, float restLength, float zoneFraction, float bumpStopStiffness)
        {
            if (!IsFinite(compression) || !IsFinite(restLength) || !IsFinite(zoneFraction) || !IsFinite(bumpStopStiffness))
            {
                return 0f;
            }
            if (compression <= 0f || restLength <= 0f || bumpStopStiffness <= 0f) return 0f;

            float fraction = Mathf.Clamp(zoneFraction, 0f, 0.98f);
            if (fraction <= 0f) return 0f;
            float zoneWidth = restLength * fraction;
            float zoneStart = restLength - zoneWidth;
            if (compression <= zoneStart) return 0f;

            float t = (compression - zoneStart) / zoneWidth;
            float force = bumpStopStiffness * t * t * zoneWidth;
            return IsFinite(force) && force > 0f ? force : 0f;
        }

        /// <summary>
        /// Full suspension force along the contact normal with asymmetric damping and a progressive
        /// bump stop: <c>k * compression - c(v) * v + F_bumpStop</c>, clamped to
        /// <c>[0, maxForce]</c> (<paramref name="maxForce"/> is a safety cap only; the bump stop is
        /// what stiffens the end of the travel). <paramref name="extensionVelocity"/> is the body
        /// point velocity along the contact normal, positive when extending. Never pulls the
        /// ground; invalid or degenerate input returns 0.
        /// <para>
        /// <paramref name="bumpZoneDamper"/> (N per m/s at full zone, 0 disables) adds extra
        /// compression-only damping that ramps in linearly over the same last
        /// <paramref name="bumpStopZoneFraction"/> of travel as the bump stop. It lets the normal
        /// travel keep a low, lively bump damper (visible landing bounce) while a deep high-speed
        /// landing is dissipated inside the stop instead of being stored by it and thrown back.
        /// </para>
        /// </summary>
        public static float ComputeProgressiveSpringForce(
            float compression,
            float restLength,
            float springStiffness,
            float bumpDamper,
            float reboundDamper,
            float extensionVelocity,
            float bumpStopZoneFraction,
            float bumpStopStiffness,
            float maxForce,
            float bumpZoneDamper = 0f)
        {
            if (!IsFinite(compression) || !IsFinite(restLength) || !IsFinite(springStiffness)
                || !IsFinite(bumpDamper) || !IsFinite(reboundDamper) || !IsFinite(extensionVelocity)
                || !IsFinite(bumpStopZoneFraction) || !IsFinite(bumpStopStiffness) || !IsFinite(maxForce))
            {
                return 0f;
            }
            if (compression <= 0f || springStiffness <= 0f || maxForce <= 0f) return 0f;

            float damper = DampingCoefficient(extensionVelocity, bumpDamper, reboundDamper);
            if (extensionVelocity < 0f && bumpZoneDamper > 0f && restLength > 0f && compression > 0f)
            {
                float fraction = Mathf.Clamp(bumpStopZoneFraction, 0f, 0.98f);
                float zoneWidth = restLength * fraction;
                if (fraction > 0f && zoneWidth > 0f)
                {
                    float zoneStart = restLength - zoneWidth;
                    if (compression > zoneStart)
                    {
                        float t = Mathf.Clamp01((compression - zoneStart) / zoneWidth);
                        damper += bumpZoneDamper * t;
                    }
                }
            }
            float force = springStiffness * compression - damper * extensionVelocity
                + BumpStopForce(compression, restLength, bumpStopZoneFraction, bumpStopStiffness);
            if (!IsFinite(force) || force <= 0f) return 0f;
            return force > maxForce ? maxForce : force;
        }

        /// <summary>
        /// Selects the airborne gravity multiplier from vertical velocity (world up): rising above
        /// <paramref name="apexBlend"/> m/s uses <paramref name="riseMultiplier"/> (keep the
        /// launch arc), falling below -apexBlend uses <paramref name="fallMultiplier"/> (come down
        /// with weight), and the apex band blends smoothly between them so there is no step in
        /// acceleration at the top of the arc. Invalid input returns 1.
        /// </summary>
        public static float AirGravityMultiplier(
            float verticalVelocity, float riseMultiplier, float fallMultiplier, float apexBlend)
        {
            if (!IsFinite(verticalVelocity) || !IsFinite(riseMultiplier) || !IsFinite(fallMultiplier)
                || !IsFinite(apexBlend))
            {
                return 1f;
            }
            float rise = Mathf.Max(0f, riseMultiplier);
            float fall = Mathf.Max(0f, fallMultiplier);
            float band = Mathf.Max(0.0001f, apexBlend);
            float t = Mathf.Clamp01((verticalVelocity + band) / (2f * band));
            return Mathf.Lerp(fall, rise, t);
        }

        /// <summary>
        /// Extra gravity acceleration (m/s^2, signed along world up: negative is extra downward)
        /// to add to an airborne body on top of <c>Physics.gravity</c> (never changes the global
        /// gravity): <c>-(multiplier - 1) * g</c>. The multiplier is never below 1 so gravity is
        /// only ever added, never removed. The extra fades out linearly over
        /// <paramref name="fallSoftZone"/> m/s below <paramref name="maxFallSpeed"/> (soft cap) and
        /// once faster than the cap the result includes the upward correction
        /// <c>(fallSpeed - maxFallSpeed) / dt</c> that holds the terminal fall speed. Invalid or
        /// degenerate input returns 0.
        /// </summary>
        public static float AirGravityAcceleration(
            float verticalVelocity,
            float gravityMagnitude,
            float riseMultiplier,
            float fallMultiplier,
            float apexBlend,
            float maxFallSpeed,
            float fallSoftZone,
            float dt)
        {
            if (!IsFinite(verticalVelocity) || !IsFinite(gravityMagnitude) || !IsFinite(riseMultiplier)
                || !IsFinite(fallMultiplier) || !IsFinite(apexBlend) || !IsFinite(maxFallSpeed)
                || !IsFinite(fallSoftZone) || !IsFinite(dt) || gravityMagnitude <= 0f || dt <= 0f)
            {
                return 0f;
            }

            float multiplier = AirGravityMultiplier(verticalVelocity, riseMultiplier, fallMultiplier, apexBlend);
            float extraDown = Mathf.Max(0f, multiplier - 1f) * gravityMagnitude;
            float fallSpeed = Mathf.Max(0f, -verticalVelocity);
            float soft = Mathf.Max(0.0001f, fallSoftZone);
            float cap = Mathf.Max(0f, maxFallSpeed);
            if (cap > 0f)
            {
                if (fallSpeed > cap - soft)
                {
                    float scale = Mathf.Clamp01((cap - fallSpeed) / soft);
                    extraDown *= scale;
                }
                if (fallSpeed > cap)
                {
                    extraDown -= (fallSpeed - cap) / dt;
                }
            }

            float acceleration = -extraDown;
            return IsFinite(acceleration) ? acceleration : 0f;
        }

        /// <summary>
        /// Lateral grip scale right after touchdown: ramps linearly from
        /// <paramref name="startFraction"/> at 0 s to 1 at <paramref name="rampSeconds"/>, and
        /// stays 1 afterwards (or when the ramp is disabled with rampSeconds &lt;= 0). Never exceeds
        /// 1; invalid input returns 1 (full grip, the safe fallback).
        /// </summary>
        public static float TouchdownGripScale(float secondsSinceTouchdown, float rampSeconds, float startFraction)
        {
            if (!IsFinite(secondsSinceTouchdown) || !IsFinite(rampSeconds) || !IsFinite(startFraction)) return 1f;
            if (rampSeconds <= 0f) return 1f;
            float start = Mathf.Clamp01(startFraction);
            if (secondsSinceTouchdown >= rampSeconds) return 1f;
            if (secondsSinceTouchdown <= 0f) return start;
            return Mathf.Lerp(start, 1f, secondsSinceTouchdown / rampSeconds);
        }

        /// <summary>
        /// Clamps a lateral force to the grip circle <c>|force| &lt;= normalLoad * lateralGrip</c>.
        /// Returns 0 when the load/grip is zero or any input is invalid.
        /// </summary>
        public static float ClampLateralForce(float lateralForce, float normalLoad, float lateralGrip)
        {
            if (!IsFinite(lateralForce) || !IsFinite(normalLoad) || !IsFinite(lateralGrip)) return 0f;
            if (normalLoad <= 0f || lateralGrip <= 0f) return 0f;

            float limit = normalLoad * lateralGrip;
            if (!IsFinite(limit)) return 0f;
            if (lateralForce > limit) return limit;
            if (lateralForce < -limit) return -limit;
            return lateralForce;
        }

        /// <summary>
        /// Scale factor in <c>[0, 1]</c> applied to both drive and lateral force so that the
        /// combined magnitude <c>sqrt(drive^2 + lateral^2)</c> stays within
        /// <paramref name="maxTraction"/>. Returns 1 when no scaling is needed (including zero
        /// requested force), 0 when traction is non-positive and a force was requested.
        /// </summary>
        public static float CombinedTractionScale(float driveForce, float lateralForce, float maxTraction)
        {
            if (!IsFinite(driveForce) || !IsFinite(lateralForce) || !IsFinite(maxTraction)) return 0f;

            float magnitudeSqr = driveForce * driveForce + lateralForce * lateralForce;
            if (!IsFinite(magnitudeSqr)) return 0f;
            if (magnitudeSqr <= 1e-12f) return 1f;
            if (maxTraction <= 0f) return 0f;

            float magnitude = Mathf.Sqrt(magnitudeSqr);
            if (magnitude <= maxTraction) return 1f;
            float scale = maxTraction / magnitude;
            return IsFinite(scale) ? Mathf.Clamp01(scale) : 0f;
        }

        /// <summary>
        /// Speed-dependent steering reduction:
        /// <c>Lerp(1, minFactor, clamp01(|speed| / maxSpeed))</c>, clamped to <c>[0, 1]</c>.
        /// Full steer when stopped, <paramref name="minFactor"/> at or above maxSpeed.
        /// Invalid speed or non-positive maxSpeed falls back to full steer (1).
        /// </summary>
        public static float SpeedSteerFactor(float speed, float maxSpeed, float minFactor = 0.35f)
        {
            if (!IsFinite(speed)) return 1f;
            float min = IsFinite(minFactor) ? Mathf.Clamp01(minFactor) : 0f;
            if (!IsFinite(maxSpeed) || maxSpeed <= 0f) return 1f;

            float speedRatio = Mathf.Abs(speed) / maxSpeed;
            if (!IsFinite(speedRatio)) return min;
            float t = Mathf.Clamp01(speedRatio);
            float factor = 1f + (min - 1f) * t;
            return Mathf.Clamp(factor, min, 1f);
        }

        /// <summary>
        /// Progressive tyre lateral force (arcade slip curve). Grip builds linearly with slip angle
        /// <c>atan(|vLat| / |vLong|)</c> up to <paramref name="gripLimit"/> at
        /// <paramref name="peakSlipDegrees"/>, then eases down to
        /// <c>gripLimit * slideGripFraction</c> by three times the peak (break-away you can catch).
        /// The result never exceeds <paramref name="cancelForce"/> (the force that would cancel the
        /// lateral velocity in one step), so it cannot overshoot at low speed. Sign follows
        /// <paramref name="cancelForce"/>. Invalid input returns 0.
        /// </summary>
        public static float SlipLateralForce(
            float lateralVelocity,
            float longitudinalVelocity,
            float cancelForce,
            float gripLimit,
            float peakSlipDegrees,
            float slideGripFraction, AnimationCurve lateralResponse = null)
        {
            if (!IsFinite(lateralVelocity) || !IsFinite(longitudinalVelocity) || !IsFinite(cancelForce)
                || !IsFinite(gripLimit) || !IsFinite(peakSlipDegrees) || !IsFinite(slideGripFraction))
            {
                return 0f;
            }
            if (gripLimit <= 0f || cancelForce == 0f) return 0f;

            float peak = Mathf.Max(0.1f, peakSlipDegrees);
            float slide = Mathf.Clamp01(slideGripFraction);
            float slipDegrees = Mathf.Atan2(Mathf.Abs(lateralVelocity), Mathf.Abs(longitudinalVelocity)) * Mathf.Rad2Deg;

            float response = Mathf.Clamp01(slipDegrees / peak);
            if (lateralResponse != null) response = Mathf.Clamp01(lateralResponse.Evaluate(response));
            float curve = slipDegrees <= peak
                ? response
                : Mathf.Lerp(response, response * slide, Mathf.Clamp01((slipDegrees - peak) / (2f * peak)));

            float magnitude = Mathf.Min(Mathf.Abs(cancelForce), gripLimit * curve);
            if (!IsFinite(magnitude)) return 0f;
            return cancelForce > 0f ? magnitude : -magnitude;
        }

        /// <summary>
        /// Grip-aware steering limit: the kinematic (Ackermann) angle that would produce
        /// <paramref name="maxLateralAccel"/> at this speed, <c>atan(L * a / v^2)</c>, plus a slip
        /// allowance so the front tyres can reach peak grip; clamped to <c>[0, maxSteerDegrees]</c>.
        /// Full lock at walking pace, progressively less at speed, so full input at speed turns
        /// near the grip limit instead of washing the front out. Invalid input returns max lock.
        /// </summary>
        public static float GripLimitedSteerAngle(
            float speed,
            float wheelbase,
            float maxLateralAccel,
            float maxSteerDegrees,
            float slipAllowanceDegrees)
        {
            float maxSteer = IsFinite(maxSteerDegrees) ? Mathf.Max(0f, maxSteerDegrees) : 0f;
            if (!IsFinite(speed) || !IsFinite(wheelbase) || !IsFinite(maxLateralAccel) || !IsFinite(slipAllowanceDegrees))
            {
                return maxSteer;
            }
            if (wheelbase <= 0f || maxLateralAccel <= 0f) return maxSteer;

            float v = Mathf.Abs(speed);
            if (v < 0.5f) return maxSteer;

            float kinematic = Mathf.Atan(wheelbase * maxLateralAccel / (v * v)) * Mathf.Rad2Deg;
            float angle = kinematic + Mathf.Max(0f, slipAllowanceDegrees);
            return IsFinite(angle) ? Mathf.Clamp(angle, 0f, maxSteer) : maxSteer;
        }

        /// <summary>
        /// Limited airborne attitude assist (plan §8.3: limited angular torque, no full control).
        /// Returns an angular acceleration (rad/s^2, for <c>ForceMode.Acceleration</c>) that damps
        /// pitch/roll rate (yaw about world up is left alone) and gently rotates
        /// <paramref name="bodyUp"/> toward world up, capped at <paramref name="maxAcceleration"/>.
        /// Pass <paramref name="uprightStrength"/> 0 for damping only. A positive
        /// <paramref name="uprightDeadbandDegrees"/> leaves the upright torque off below that tilt
        /// (only damping acts, so the car pitches naturally in flight) and ramps it in smoothly
        /// over <paramref name="uprightRampDegrees"/> of additional tilt; 0 keeps the old
        /// always-on behaviour. <paramref name="safetyDamping"/> is extra pitch/roll damping added
        /// with the same tilt factor, so below the deadband only the low <paramref name="angularDamping"/> acts
        /// and a big tumble still gets the firm safety net. Invalid input returns zero.
        /// </summary>
        public static Vector3 AirStabilizeAcceleration(
            Vector3 bodyUp,
            Vector3 angularVelocity,
            float uprightStrength,
            float angularDamping,
            float maxAcceleration,
            float uprightDeadbandDegrees = 0f,
            float uprightRampDegrees = 0f,
            float safetyDamping = 0f)
        {
            if (!IsFinite(bodyUp) || !IsFinite(angularVelocity) || !IsFinite(uprightStrength)
                || !IsFinite(angularDamping) || !IsFinite(maxAcceleration) || maxAcceleration <= 0f)
            {
                return Vector3.zero;
            }

            Vector3 worldUp = Vector3.up;
            Vector3 pitchRoll = angularVelocity - worldUp * Vector3.Dot(angularVelocity, worldUp);

            float factor = 1f;
            float unitUpLength = bodyUp.magnitude;
            if (IsFinite(uprightDeadbandDegrees) && uprightDeadbandDegrees > 0f && unitUpLength > 1e-3f)
            {
                float tilt = Vector3.Angle(bodyUp / unitUpLength, worldUp);
                float ramp = IsFinite(uprightRampDegrees) ? Mathf.Max(0f, uprightRampDegrees) : 0f;
                if (ramp <= 0.0001f)
                {
                    factor = tilt <= uprightDeadbandDegrees ? 0f : 1f;
                }
                else
                {
                    float t = Mathf.Clamp01((tilt - uprightDeadbandDegrees) / ramp);
                    factor = t * t * (3f - 2f * t);
                }
            }

            float damping = Mathf.Max(0f, angularDamping)
                + (IsFinite(safetyDamping) ? Mathf.Max(0f, safetyDamping) : 0f) * factor;
            Vector3 acceleration = -pitchRoll * damping;

            if (uprightStrength > 0f && bodyUp.sqrMagnitude > 1e-6f)
            {
                Vector3 normalizedUp = bodyUp.normalized;
                acceleration += Vector3.Cross(normalizedUp, worldUp) * (uprightStrength * factor);
            }

            if (!IsFinite(acceleration)) return Vector3.zero;
            return Vector3.ClampMagnitude(acceleration, maxAcceleration);
        }

        /// <summary>
        /// Longitudinal force for a wheel that has no throttle or brake input (coasting).
        /// <para>
        /// When <paramref name="staticHold"/> is true (car is nearly stopped and parked) the force
        /// cancels the wheel's longitudinal velocity <c>-v * m / dt</c>, clamped to
        /// <paramref name="gripLimit"/> so a slope steeper than the available grip still slides.
        /// <paramref name="gravityAlong"/> is the gravity acceleration component along the wheel
        /// forward axis (m/s^2, signed). When relaxation is active the static hold also cancels
        /// the gravity impulse of the coming step (<c>-(v + gravityAlong * dt) * m / dt</c>), so a
        /// car parked on a slope inside its grip holds with zero creep instead of fighting gravity
        /// every step; the grip clamp still lets a slope beyond grip slide. Pass 0 for the legacy
        /// behaviour. Otherwise the wheel gets a constant rolling-resistance drag
        /// <paramref name="rollingResistanceForce"/> opposing motion, never overshooting to reverse
        /// the velocity in one step and never exceeding the grip limit. Returns 0 for invalid or
        /// degenerate input (no grip, zero dt/mass).
        /// </para>
        /// </summary>
        public static float CoastLongitudinalForce(
            float longitudinalVelocity,
            float wheelMass,
            float dt,
            float rollingResistanceForce,
            bool staticHold,
            float gripLimit,
            float gravityAlong = 0f)
        {
            if (!IsFinite(longitudinalVelocity) || !IsFinite(wheelMass) || !IsFinite(dt)
                || !IsFinite(rollingResistanceForce) || !IsFinite(gripLimit) || !IsFinite(gravityAlong))
            {
                return 0f;
            }
            if (wheelMass <= 0f || dt <= 0f) return 0f;

            float limit = Mathf.Max(0f, gripLimit);
            if (limit <= 0f) return 0f;

            float cancelVelocity = longitudinalVelocity + (staticHold ? gravityAlong * dt : 0f);
            if (cancelVelocity == 0f) return 0f;
            float cancelForce = -cancelVelocity * wheelMass / dt;
            if (!IsFinite(cancelForce)) return 0f;

            if (staticHold)
            {
                return Mathf.Clamp(cancelForce, -limit, limit);
            }

            float drag = Mathf.Max(0f, rollingResistanceForce);
            if (drag <= 0f) return 0f;
            float magnitude = Mathf.Min(Mathf.Min(Mathf.Abs(cancelForce), drag), limit);
            if (!IsFinite(magnitude)) return 0f;
            return cancelForce > 0f ? magnitude : -magnitude;
        }

        /// <summary>
        /// First-order tyre relaxation factor per physics step (round 12, plan §8.7):
        /// <c>clamp01((|contactSpeed| + minSpeed) * dt / relaxationLength)</c>. A relaxation-length
        /// style rate: at very low contact speed the factor is small (soft force build, so gravity
        /// can start a slow creep and per-step cancel forces cannot ring), while at driving speed
        /// it approaches 1 (the target force is reached almost immediately). <paramref name="minSpeed"/>
        /// keeps the force build finite at zero speed. A non-positive <paramref name="relaxationLength"/>
        /// disables relaxation (returns 1); zero/negative or invalid dt returns 0 (frozen); non-finite
        /// input returns 0. The result is always clamped to [0, 1].
        /// </summary>
        public static float RelaxationAlpha(
            float contactSpeed,
            float dt,
            float relaxationLength,
            float minSpeed)
        {
            if (!IsFinite(contactSpeed) || !IsFinite(dt) || !IsFinite(relaxationLength) || !IsFinite(minSpeed))
            {
                return 0f;
            }
            if (dt <= 0f) return 0f;
            if (relaxationLength <= 0f) return 1f;

            float effectiveSpeed = Mathf.Abs(contactSpeed) + Mathf.Max(0f, minSpeed);
            float alpha = effectiveSpeed * dt / relaxationLength;
            if (!IsFinite(alpha)) return 1f;
            return Mathf.Clamp01(alpha);
        }

        /// <summary>
        /// Moves a stored tyre force toward the current target force with the round-12 relaxation
        /// factor: <c>current + (target - current) * alpha</c>. Because <c>alpha</c> is clamped to
        /// [0, 1] the stored force never overshoots the target and always stays between the old and
        /// the new target; large dt clamps to the target, repeated steps converge, and faster contact
        /// speed converges faster. Invalid (non-finite) input returns 0.
        /// </summary>
        public static float RelaxTyreForce(
            float currentForce,
            float targetForce,
            float contactSpeed,
            float dt,
            float relaxationLength,
            float minSpeed)
        {
            if (!IsFinite(currentForce) || !IsFinite(targetForce) || !IsFinite(contactSpeed)
                || !IsFinite(dt) || !IsFinite(relaxationLength) || !IsFinite(minSpeed))
            {
                return 0f;
            }

            float alpha = RelaxationAlpha(contactSpeed, dt, relaxationLength, minSpeed);
            float relaxed = currentForce + (targetForce - currentForce) * alpha;
            return IsFinite(relaxed) ? relaxed : 0f;
        }

        /// <summary>
        /// Round 13 (owner: the wheels dropped off / glitched when the ground level changed):
        /// advances the VISUAL wheel hub height along the suspension axis toward its target contact
        /// height. Extension toward droop (<paramref name="targetY"/> below
        /// <paramref name="currentY"/>) is rate-limited at <paramref name="maxExtendSpeed"/> m/s so
        /// a wheel leaving a step edge never teleports to full droop; compression stays quick
        /// (<paramref name="maxCompressSpeed"/> m/s) so the tyre does not sink into a step it is
        /// climbing. The step is <c>speed * dt</c>, so the motion is frame-rate independent, the
        /// result never overshoots the target and is clamped to <c>[minY, maxY]</c> (droop floor
        /// and fender line). Invalid input or a non-positive dt returns the clamped current height.
        /// </summary>
        public static float VisualWheelLocalY(
            float currentY,
            float targetY,
            float maxExtendSpeed,
            float maxCompressSpeed,
            float dt,
            float minY,
            float maxY)
        {
            if (!IsFinite(minY) || !IsFinite(maxY)) return IsFinite(currentY) ? currentY : 0f;
            if (maxY < minY)
            {
                float swap = minY;
                minY = maxY;
                maxY = swap;
            }
            float current = IsFinite(currentY) ? Mathf.Clamp(currentY, minY, maxY) : minY;
            if (!IsFinite(currentY)) return minY;
            if (!IsFinite(targetY) || !IsFinite(maxExtendSpeed) || !IsFinite(maxCompressSpeed) || !IsFinite(dt))
            {
                return current;
            }
            if (dt <= 0f) return current;
            float target = Mathf.Clamp(targetY, minY, maxY);
            float speed = target >= current ? Mathf.Max(0f, maxCompressSpeed) : Mathf.Max(0f, maxExtendSpeed);
            float step = speed * dt;
            if (!IsFinite(step)) return current;
            return Mathf.Clamp(Mathf.MoveTowards(current, target, step), minY, maxY);
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
