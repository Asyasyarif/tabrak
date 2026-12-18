using UnityEngine;

namespace RoadCombat.Combat
{
    /// <summary>
    /// Pure machine gun state: fire interval and cosmetic heat. Owner round 13: holding fire fires
    /// continuously for as long as it is held — there is no overheat lockout. Heat rises per shot
    /// and cools when idle, driving barrel smoke and the HUD bar only; it never blocks firing. The
    /// weapon fires when <see cref="Tick"/> returns true. No engine calls, EditMode-tested.
    /// </summary>
    public sealed class MachineGunState
    {
        private const float ReadyEpsilon = 1e-4f;

        private float _cooldown;

        /// <summary>Cosmetic 0..1 heat level (barrel smoke, HUD heat bar).</summary>
        public float Heat01 { get; private set; }
        public int ShotsFired { get; private set; }
        public float CooldownRemaining => _cooldown;

        public void Reset()
        {
            _cooldown = 0f;
            Heat01 = 0f;
            ShotsFired = 0;
        }

        /// <summary>
        /// Advances timers by <paramref name="dt"/> seconds and returns true on a shot tick.
        /// A held trigger fires as soon as the cooldown allows, forever.
        /// </summary>
        public bool Tick(float dt, bool fireHeld, in MachineGunConfig config)
        {
            if (dt > 0f)
            {
                _cooldown -= dt;
                if (_cooldown < 0f) _cooldown = 0f;
                Heat01 -= config.coolPerSecond * dt;
                if (Heat01 < 0f) Heat01 = 0f;
            }

            if (!fireHeld || _cooldown > ReadyEpsilon) return false;

            _cooldown = config.fireInterval;
            Heat01 += config.heatPerShot;
            if (Heat01 > 1f) Heat01 = 1f;
            ShotsFired++;
            return true;
        }
    }

    /// <summary>
    /// Pure special-ability state: rising-edge press detection plus cooldown. A press activates at
    /// most one activation; holding never repeats; a press during cooldown is swallowed (must
    /// release and press again).
    /// </summary>
    public sealed class SpecialAbilityState
    {
        private const float ReadyEpsilon = 5e-4f;

        private bool _wasHeld;

        public float CooldownRemaining { get; private set; }
        public int Activations { get; private set; }
        public bool IsReady => CooldownRemaining <= ReadyEpsilon;

        public float Cooldown01(float cooldownSeconds)
        {
            if (cooldownSeconds <= 0f) return 0f;
            return Mathf.Clamp01(CooldownRemaining / cooldownSeconds);
        }

        public void Reset()
        {
            _wasHeld = false;
            CooldownRemaining = 0f;
            Activations = 0;
        }

        public bool Tick(float dt, bool held, in RocketConfig config, bool allowed = true)
        {
            if (dt > 0f)
            {
                CooldownRemaining -= dt;
                if (CooldownRemaining < 0f) CooldownRemaining = 0f;
            }

            bool pressed = held && !_wasHeld;
            _wasHeld = held;
            if (!pressed || !allowed || CooldownRemaining > ReadyEpsilon) return false;

            CooldownRemaining = config.cooldownSeconds;
            Activations++;
            return true;
        }
    }
}
