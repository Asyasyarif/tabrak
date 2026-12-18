using UnityEngine;

namespace RoadCombat.Presentation
{
    /// <summary>
    /// Pure trauma-model camera shake math (plan §11.3, game-feel trauma pattern): combat events add
    /// trauma scaled by distance falloff, trauma decays at a constant rate, and the offset/rotation
    /// scale with trauma² so a hit reads strongly and fades smoothly to exact zero. Offsets are
    /// capped (default 0.03 m / 0.25 deg) to stay readable without being nauseating. All noise comes
    /// from Mathf.PerlinNoise with time/axis seeds: no allocations, deterministic for tests.
    /// </summary>
    public static class CameraShakeMath
    {
        public const float DefaultDecayPerSecond = 5f;
        public const float DefaultMaxOffset = 0.03f;
        public const float DefaultMaxAngleDegrees = 0.25f;
        public const float DefaultFrequency = 12f;
        public const float DefaultFalloffRadius = 12f;

        // Hold across the 83 ms MG interval. Repeated shots refresh the hold, never add displacement.
        public static float RecoilEnvelope(float age, bool rocket)
        {
            float release = rocket ? 0.1f : 0.04f;
            float t = Mathf.Clamp01((age - (rocket ? 0f : 0.105f)) / release);
            return 1f - t * t * (3f - 2f * t);
        }

        /// <summary>Linear distance falloff: 1 at the camera, 0 at (or beyond) the falloff radius.</summary>
        public static float Falloff(float distance, float radius)
        {
            if (float.IsNaN(distance) || distance <= 0f) return 1f;
            if (float.IsNaN(radius) || radius <= 0f) return 0f;
            if (distance >= radius) return 0f;
            return 1f - distance / radius;
        }

        /// <summary>
        /// Adds <paramref name="amplitude"/> scaled by distance falloff to the current trauma and
        /// clamps the result to [0, 1]. Non-positive amplitude or distance beyond the radius leaves
        /// trauma unchanged.
        /// </summary>
        public static float AddTrauma(float trauma, float amplitude, float distance, float falloffRadius)
        {
            if (float.IsNaN(trauma) || trauma < 0f) trauma = 0f;
            if (trauma > 1f) trauma = 1f;
            if (float.IsNaN(amplitude) || amplitude <= 0f) return trauma;
            float scaled = amplitude * Falloff(distance, falloffRadius);
            if (scaled <= 0f) return trauma;
            float next = trauma + scaled;
            return next > 1f ? 1f : next;
        }

        /// <summary>Linear trauma decay (per second), clamped at zero. Non-positive dt holds.</summary>
        public static float Decay(float trauma, float dt, float decayPerSecond)
        {
            if (float.IsNaN(trauma) || trauma <= 0f) return 0f;
            if (dt <= 0f || float.IsNaN(dt) || float.IsNaN(decayPerSecond) || decayPerSecond <= 0f) return trauma;
            float next = trauma - decayPerSecond * dt;
            return next > 0f ? next : 0f;
        }

        /// <summary>Quadratic trauma response: trauma² in [0, 1], zero for no trauma.</summary>
        public static float Amount(float trauma)
        {
            if (float.IsNaN(trauma) || trauma <= 0f) return 0f;
            float t = trauma > 1f ? 1f : trauma;
            return t * t;
        }

        /// <summary>
        /// Positional shake offset in metres: smooth Perlin noise per axis, magnitude capped at
        /// <paramref name="maxOffset"/> * trauma².
        /// </summary>
        public static Vector3 Offset(float trauma, float maxOffset, float time, float frequency, float seed)
        {
            float amount = Amount(trauma);
            if (amount <= 0f || float.IsNaN(maxOffset) || maxOffset <= 0f) return Vector3.zero;
            float t = time * (frequency > 0f && !float.IsNaN(frequency) ? frequency : 1f);
            if (float.IsNaN(t) || float.IsInfinity(t)) t = 0f;
            var raw = new Vector3(
                Noise(t + seed, seed + 11.3f),
                Noise(seed + 37.1f, t + seed),
                Noise(t * 0.9f + seed + 17.7f, seed + 53.9f));
            return Vector3.ClampMagnitude(raw, 1f) * (maxOffset * amount);
        }

        /// <summary>
        /// Rotational shake as Euler angles in degrees: magnitude capped at
        /// <paramref name="maxAngleDegrees"/> * trauma².
        /// </summary>
        public static Vector3 Euler(float trauma, float maxAngleDegrees, float time, float frequency, float seed)
        {
            float amount = Amount(trauma);
            if (amount <= 0f || float.IsNaN(maxAngleDegrees) || maxAngleDegrees <= 0f) return Vector3.zero;
            float t = time * (frequency > 0f && !float.IsNaN(frequency) ? frequency : 1f);
            if (float.IsNaN(t) || float.IsInfinity(t)) t = 0f;
            var raw = new Vector3(
                Noise(seed + 71.3f, t + seed + 5.1f),
                Noise(t + seed + 23.9f, seed + 91.7f),
                Noise(t + seed + 41.3f, seed + 13.1f));
            return Vector3.ClampMagnitude(raw, 1f) * (maxAngleDegrees * amount);
        }

        private static float Noise(float x, float y)
        {
            return Mathf.Clamp(Mathf.PerlinNoise(x, y) * 2f - 1f, -1f, 1f);
        }
    }
}
