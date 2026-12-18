using RoadCombat.Core;
using UnityEngine;
using EntityId = RoadCombat.Core.EntityId;

namespace RoadCombat.Combat
{
    /// <summary>Weapon/damage source kind (plan §6.3 "damage type").</summary>
    public enum DamageType
    {
        MachineGun,
        Explosion
    }

    /// <summary>Presentation tier from health ratio (plan §6.5.1). Presentation only.</summary>
    public enum DamageStage
    {
        Intact,
        Damaged,
        Wrecked,
        Critical
    }

    /// <summary>
    /// Every hit carries source, team, weapon/damage type, contact point, direction, impulse and
    /// simulation tick (plan §6.3). Damage math is separate from any rendering.
    /// </summary>
    public readonly struct DamageRequest
    {
        public float Amount { get; }
        public EntityId Source { get; }
        public int SourceTeam { get; }
        public DamageType Type { get; }
        public Vector3 Point { get; }
        public Vector3 Direction { get; }
        /// <summary>Target velocity change request in m/s (separate from HP, plan §10.1 step 6).</summary>
        public float ImpulseSpeed { get; }
        public int SimulationTick { get; }

        public DamageRequest(
            float amount,
            EntityId source,
            int sourceTeam,
            DamageType type,
            Vector3 point,
            Vector3 direction,
            float impulseSpeed,
            int simulationTick)
        {
            Amount = amount;
            Source = source;
            SourceTeam = sourceTeam;
            Type = type;
            Point = point;
            Direction = direction;
            ImpulseSpeed = impulseSpeed;
            SimulationTick = simulationTick;
        }
    }

    /// <summary>Result of one damage application.</summary>
    public readonly struct DamageOutcome
    {
        public float Applied { get; }
        public bool Killed { get; }
        public bool Ignored { get; }

        public DamageOutcome(float applied, bool killed, bool ignored)
        {
            Applied = applied;
            Killed = killed;
            Ignored = ignored;
        }
    }

    /// <summary>Pure damage rules: clamp at zero, death reported exactly once, invulnerability ignored.</summary>
    public static class DamageResolver
    {
        public static DamageOutcome Resolve(float currentHealth, float amount, bool invulnerable = false)
        {
            if (invulnerable || float.IsNaN(amount) || amount <= 0f || currentHealth <= 0f)
            {
                return new DamageOutcome(0f, false, true);
            }

            float remaining = currentHealth - amount;
            bool killed = remaining <= 0f;
            if (killed) remaining = 0f;
            return new DamageOutcome(currentHealth - remaining, killed, false);
        }

        /// <summary>
        /// Explosion damage falloff: center damage at 0 m linearly down to edge damage at the radius
        /// boundary, 0 outside the radius.
        /// </summary>
        public static float ExplosionDamage(float distance, float radius, float centerDamage, float edgeDamage)
        {
            if (radius <= 0f || distance >= radius) return 0f;
            if (distance <= 0f) return centerDamage;
            return Mathf.Lerp(centerDamage, edgeDamage, distance / radius);
        }
    }

    /// <summary>Pure health-ratio to damage-stage mapping (plan §6.5.1 thresholds).</summary>
    public static class DamageStageRules
    {
        public const float IntactThreshold = 0.75f;
        public const float DamagedThreshold = 0.50f;
        public const float WreckedThreshold = 0.25f;

        /// <summary>
        /// Intact &gt; 0.75; Damaged 0.75..0.50; Wrecked 0.50..0.25; Critical &lt; 0.25.
        /// Exactly at a threshold takes the more damaged stage (0.75 Damaged, 0.50 Wrecked, 0.25 Wrecked).
        /// </summary>
        public static DamageStage FromHealth(float healthRatio)
        {
            if (healthRatio > IntactThreshold) return DamageStage.Intact;
            if (healthRatio > DamagedThreshold) return DamageStage.Damaged;
            if (healthRatio >= WreckedThreshold) return DamageStage.Wrecked;
            return DamageStage.Critical;
        }
    }

    /// <summary>Mutable health state driven only by <see cref="DamageResolver"/>.</summary>
    public sealed class HealthState
    {
        public float Max { get; }
        public float Current { get; private set; }
        public bool IsAlive => Current > 0f;
        public float Health01 => Max > 0f ? Current / Max : 0f;
        public DamageStage Stage => DamageStageRules.FromHealth(Health01);

        public HealthState(float maxHealth)
        {
            Max = maxHealth > 0f ? maxHealth : 1f;
            Current = Max;
        }

        public DamageOutcome ApplyDamage(float amount, bool invulnerable = false)
        {
            DamageOutcome outcome = DamageResolver.Resolve(Current, amount, invulnerable);
            if (!outcome.Ignored) Current -= outcome.Applied;
            if (Current < 0f) Current = 0f;
            return outcome;
        }

        public void Reset() => Current = Max;
    }

    /// <summary>Runtime damage target seam (plan §7.4, extended with identity/aim point).</summary>
    public interface IDamageable
    {
        int Team { get; }
        bool IsAlive { get; }
        EntityId Id { get; }
        Vector3 AimPoint { get; }
        void ApplyDamage(in DamageRequest request);
    }

    /// <summary>Base MonoBehaviour for anything weapons can damage (dummies now, vehicles in M2.01).</summary>
    public abstract class DamageableBehaviour : MonoBehaviour, IDamageable
    {
        public abstract int Team { get; }
        public abstract bool IsAlive { get; }
        public abstract EntityId Id { get; }
        public abstract Vector3 AimPoint { get; }
        public abstract void ApplyDamage(in DamageRequest request);
    }
}
