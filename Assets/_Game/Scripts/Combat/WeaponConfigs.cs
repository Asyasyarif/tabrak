using System;

namespace RoadCombat.Combat
{
    /// <summary>
    /// Combat tuning (plan §10.3 "Initial tuning sheet" + owner round 13 decisions). Machine gun:
    /// fixed forward aim (no auto-aim) pitched down by <see cref="gunPitchDegrees"/> about the
    /// vehicle's right axis so the hood-mounted gun line meets ground targets instead of passing
    /// over them (barrel tip 1.133 m, dummy top 1.12 m), held fire forever (no overheat lockout),
    /// 12 rounds/s at 60 Hz (0.083 s interval → 5 fixed steps), 0.95 damage per shot so DPS stays
    /// at the original 4 / 0.35 ≈ 11.43, 35 m range, tiny 0.8° spread. Heat is cosmetic only
    /// (barrel smoke + HUD heat bar): it rises per shot, cools when idle and never blocks firing.
    /// </summary>
    [Serializable]
    public struct MachineGunConfig
    {
        public float fireInterval;
        public float damage;
        public float range;
        public float spreadDegrees;
        /// <summary>Fixed downward pitch of the gun line in degrees, about the vehicle's right axis.</summary>
        public float gunPitchDegrees;
        public float heatPerShot;
        public float coolPerSecond;
        public float impulseSpeed;

        public static MachineGunConfig Default => new MachineGunConfig
        {
            // 0.083 s / 60 Hz = 4.98 steps -> fires every 5 fixed steps = 12 rounds/s.
            fireInterval = 0.083f,
            // 12 rounds/s × 0.95 = 11.4 DPS ≈ legacy 4 dmg / 0.35 s = 11.43 DPS.
            damage = 0.95f,
            range = 35f,
            spreadDegrees = 0.8f,
            // 1.133 m muzzle drops to ~0.98 m at 6 m, ~0.74 m at 15 m, ~0.35 m at 30 m — inside
            // the 0..1.12 m dummy capsule and the 1.02 m car collider at rest.
            gunPitchDegrees = 1.5f,
            // Cosmetic heat: +0.36/s at full rate, -0.20/s idle -> saturates after ~6 s of hold.
            heatPerShot = 0.03f,
            coolPerSecond = 0.2f,
            impulseSpeed = 0.085f,
        };
    }

    /// <summary>
    /// Prototype special: homing rocket (pooled, smoke trail, area damage + impulse). Temporary
    /// prototype slice of M2.02/M2.03 — the final per-vehicle specials stay the plan §6.2 roster
    /// abilities (Pulse Dash etc.) with a data-driven 15–25 s cooldown. The rocket keeps its lock-on;
    /// it launches from its own roof socket.
    /// </summary>
    [Serializable]
    public struct RocketConfig
    {
        public float cooldownSeconds;
        public float speed;
        public float turnRateDegrees;
        public float lifetime;
        public float sweepRadius;
        public float proximityRadius;
        public float explosionRadius;
        public float damageCenter;
        public float damageEdge;
        public float impulseSpeedMax;

        public static RocketConfig Default => new RocketConfig
        {
            cooldownSeconds = 6f,
            speed = 30f,
            turnRateDegrees = 140f,
            lifetime = 4f,
            sweepRadius = 0.25f,
            proximityRadius = 1.25f,
            explosionRadius = 5f,
            damageCenter = 22f,
            damageEdge = 8f,
            impulseSpeedMax = 3.5f,
        };
    }

    /// <summary>Rocket lock-on selection (MG ignores it; the HUD lock ring is the rocket's).</summary>
    [Serializable]
    public struct TargetingConfig
    {
        public float range;
        public float coneDegrees;
        public float keepRangeBonus;
        public float keepConeBonusDegrees;
        public float tickInterval;

        public static TargetingConfig Default => new TargetingConfig
        {
            range = 35f,
            coneDegrees = 45f,
            keepRangeBonus = 5f,
            keepConeBonusDegrees = 20f,
            tickInterval = 0.1f,
        };
    }

    [Serializable]
    public struct DummyConfig
    {
        public float maxHealth;
        public float respawnDelay;

        public static DummyConfig Default => new DummyConfig
        {
            maxHealth = 60f,
            respawnDelay = 4f,
        };
    }
}
