using System;
using UnityEngine;

namespace RoadCombat.Combat
{
    public enum ShotKind { MachineGun, Rocket }

    /// <summary>
    /// Gameplay-to-presentation event hub (plan §10.1 step 7): presentation observes fire/hit/death
    /// events for HUD, camera impulse, particles and haptics; nothing here mutates gameplay state.
    /// CameraRig is owned elsewhere — the integration wires <see cref="ShakeRequested"/> to it.
    /// </summary>
    public sealed class CombatFeedback
    {
        /// <summary>Point, killed. Fired when a hit lands damage (HUD hit marker).</summary>
        public event Action<Vector3, bool> HitConfirmed;

        /// <summary>World position, amplitude (0..1). Camera shake hook — never required for gameplay.</summary>
        public event Action<Vector3, float> ShakeRequested;

        public event Action<Transform, ShotKind> ShotFired;
        public void RaiseShot(Transform owner, ShotKind kind) => ShotFired?.Invoke(owner, kind);

        public void RaiseHit(Vector3 point, bool killed) => HitConfirmed?.Invoke(point, killed);

        public void RaiseShake(Vector3 position, float amplitude) => ShakeRequested?.Invoke(position, amplitude);
    }

    /// <summary>Pure, allocation-free 32-bit xorshift for spread/smoke/explosion jitter.</summary>
    public struct XorShift32
    {
        private uint _state;

        public XorShift32(uint seed)
        {
            _state = seed == 0u ? 0x9E3779B9u : seed;
        }

        public uint NextUInt()
        {
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        public float Next01() => (NextUInt() & 0xFFFFFFu) / 16777216f;

        public float NextRange(float min, float max) => min + (max - min) * Next01();
    }

    /// <summary>Aim helpers shared by the machine gun and tests.</summary>
    public static class AimMath
    {
        /// <summary>
        /// Offset <paramref name="direction"/> by a random angle inside a cone of half-angle
        /// <paramref name="spreadDegrees"/>. Deterministic for a given rng state; zero spread is a
        /// no-op. The result is always normalized and within the cone.
        /// </summary>
        public static Vector3 ApplySpread(Vector3 direction, float spreadDegrees, ref XorShift32 rng)
        {
            if (direction.sqrMagnitude < 1e-8f) return Vector3.forward;
            Vector3 dir = direction.normalized;
            if (spreadDegrees <= 0f) return dir;

            float angle = spreadDegrees * Mathf.Sqrt(rng.Next01());
            float azimuth = rng.Next01() * Mathf.PI * 2f;
            Vector3 up = Mathf.Abs(dir.y) > 0.98f ? Vector3.right : Vector3.up;
            Vector3 right = Vector3.Cross(up, dir).normalized;
            Vector3 realUp = Vector3.Cross(dir, right);
            Vector3 axis = right * Mathf.Cos(azimuth) + realUp * Mathf.Sin(azimuth);
            return (Quaternion.AngleAxis(angle, axis) * dir).normalized;
        }

        /// <summary>
        /// Shared machine gun line: <paramref name="vehicleForward"/> pitched down by
        /// <paramref name="pitchDegrees"/> (positive = down) about the vehicle's right axis, so
        /// the pitch follows vehicle pitch and roll. Both the shot direction and the HUD
        /// crosshair aim point go through this one function so they can never disagree.
        /// Zero/negative pitch is honoured; degenerate axes fall back to world axes.
        /// </summary>
        public static Vector3 GunDirection(Vector3 vehicleForward, Vector3 vehicleRight, float pitchDegrees)
        {
            Vector3 forward = vehicleForward.sqrMagnitude > 1e-8f ? vehicleForward.normalized : Vector3.forward;
            if (Mathf.Abs(pitchDegrees) <= 1e-6f) return forward;
            Vector3 right = vehicleRight.sqrMagnitude > 1e-8f ? vehicleRight.normalized : Vector3.right;
            return (Quaternion.AngleAxis(pitchDegrees, right) * forward).normalized;
        }

        /// <summary>
        /// Machine gun aim point (owner round 13: the crosshair tells the truth): the first hit
        /// along the fixed gun line, or the point at max range when nothing is hit. Never bends
        /// toward a target.
        /// </summary>
        public static Vector3 ResolveAimPoint(Vector3 muzzle, Vector3 forward, float range, bool hasHit, Vector3 hitPoint)
        {
            if (hasHit) return hitPoint;
            Vector3 dir = forward.sqrMagnitude > 1e-8f ? forward.normalized : Vector3.forward;
            float clampedRange = range > 0f ? range : 0f;
            return muzzle + dir * clampedRange;
        }

        /// <summary>
        /// Projects a world aim point's viewport coordinate to the HUD: returns false when the
        /// point is behind the camera (<c>viewport.z &lt;= 0.02</c>), otherwise clamps x/y inside
        /// [margin, 1 - margin] so an off-screen-in-front aim point stays readable at the edge.
        /// </summary>
        public static bool WorldAimToViewport(Vector3 viewport, float margin, out Vector2 clamped)
        {
            if (viewport.z <= 0.02f || float.IsNaN(viewport.x) || float.IsNaN(viewport.y))
            {
                clamped = default;
                return false;
            }
            float m = Mathf.Clamp(margin, 0f, 0.45f);
            clamped = new Vector2(Mathf.Clamp(viewport.x, m, 1f - m), Mathf.Clamp(viewport.y, m, 1f - m));
            return true;
        }

        /// <summary>Frame-rate independent exponential smoothing (converges monotonically, no overshoot).</summary>
        public static Vector2 SmoothViewport(Vector2 current, Vector2 target, float dt, float sharpness)
        {
            if (dt <= 0f || sharpness <= 0f) return current;
            float t = 1f - Mathf.Exp(-sharpness * dt);
            return Vector2.LerpUnclamped(current, target, t);
        }

        /// <summary>Linear decay of the HUD crosshair kick (1 -&gt; 0 over <paramref name="duration"/> s).</summary>
        public static float DecayKick(float kick, float dt, float duration)
        {
            if (kick <= 0f) return 0f;
            if (duration <= 0f) return 0f;
            float next = kick - (dt > 0f ? dt / duration : 0f);
            return next > 0f ? (next > 1f ? 1f : next) : 0f;
        }
    }
}
