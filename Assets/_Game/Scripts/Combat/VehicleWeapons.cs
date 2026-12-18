using System;
using RoadCombat.Core;
using UnityEngine;
using EntityId = RoadCombat.Core.EntityId;

namespace RoadCombat.Combat
{
    /// <summary>
    /// Non-consuming combat input seam. The vehicle controller already calls
    /// <c>IDriverInput.Sample()</c> every physics tick, which consumes the Special edge latch, so
    /// combat reads held state (<see cref="TouchCombatInput"/> wraps TouchInputDriver.IsHeld) and
    /// derives its own rising edge for Special.
    /// </summary>
    public interface ICombatInputSource
    {
        bool IsFireHeld { get; }
        bool IsSpecialHeld { get; }
    }

    /// <summary>
    /// Thin MonoBehaviour adapter over the pure combat rules (plan §10.1 firing flow, owner round 13):
    /// machine gun = fixed forward aim (no auto-aim, never bends toward a lock), rounds originate at
    /// the real barrel-tip socket (<see cref="muzzleA"/>), held fire forever (no overheat lockout),
    /// 12 rounds/s of 0.95 damage, tiny spread; prototype homing rocket special pressed on its own
    /// edge and launched from its own roof socket (<see cref="rocketSocket"/>) with a 6 s cooldown;
    /// 10 Hz rocket lock with hysteresis and LOS; pooled VFX; damage through <see cref="DamageableBehaviour"/>.
    /// The gen body is the happy path; state rules live in MachineGunState / SpecialAbilityState.
    /// </summary>
    public sealed class VehicleWeapons : MonoBehaviour
    {
        public Transform ownerRoot;
        public MonoBehaviour inputSourceBehaviour;
        /// <summary>Machine gun barrel-tip socket (measured from the FBX minigun barrel cluster).</summary>
        public Transform muzzleA;
        /// <summary>Rocket launcher socket (roof, round-11 position); falls back to the muzzle.</summary>
        public Transform rocketSocket;
        public TargetRegistry registry;
        public CombatVfxSystem vfx;
        public MachineGunConfig machineGun = MachineGunConfig.Default;
        public RocketConfig rocket = RocketConfig.Default;
        public TargetingConfig targeting = TargetingConfig.Default;
        public int team = 0;
        public int ownerIdValue = 1;
        public uint spreadSeed = 0x51ED270Bu;
        public bool weaponsEnabled = true;
        public bool specialUnlocked = true;
        public bool autoTick = true;

        private const float BarrelSmokeHeat = 0.55f;

        private readonly MachineGunState _gun = new MachineGunState();
        private readonly SpecialAbilityState _special = new SpecialAbilityState();
        private readonly RaycastHit[] _hitBuffer = new RaycastHit[8];

        private ICombatInputSource _input;
        private XorShift32 _rng;
        private Func<Vector3, Vector3, bool> _losQuery;
        private RocketPool _rocketPool;
        private ParticleSystem _barrelSmoke;
        private bool _barrelSmokeOn;
        private float _barrelSmokeRate = -1f;
        private CombatFeedback _fallbackFeedback;
        private int _lockId;
        private TargetDummy _lockedTarget;
        private float _targetingTimer;
        private int _simTick;
        private bool _rngSeeded;
        private Transform _muzzleAnchor;

        public CombatFeedback Feedback =>
            registry != null ? registry.Feedback : (_fallbackFeedback ?? (_fallbackFeedback = new CombatFeedback()));

        /// <summary>Cosmetic heat 0..1 (barrel smoke, HUD bar); never blocks firing.</summary>
        public float Heat01 => _gun.Heat01;
        public float SpecialCooldownRemaining => _special.CooldownRemaining;
        public float SpecialCooldown01 => _special.Cooldown01(rocket.cooldownSeconds);
        public bool SpecialReady => _special.IsReady;
        public int ShotsFired => _gun.ShotsFired;
        public int SpecialActivations => _special.Activations;
        public int LockId => _lockId;
        public TargetDummy LockedTarget => _lockedTarget;
        public bool HasLock => _lockedTarget != null && _lockedTarget.IsAlive && _lockId != 0;
        public RocketPool Rockets => _rocketPool;
        public MachineGunState GunState => _gun;
        public SpecialAbilityState SpecialState => _special;

        /// <summary>World aim point of the gun line: first hit along forward, else muzzle + forward * range.</summary>
        public Vector3 AimPoint { get; private set; }
        /// <summary>True when the gun line's first hit belongs to a living enemy (HUD reticle tint).</summary>
        public bool AimOnEnemy { get; private set; }
        /// <summary>True when the gun line hit something at all (HUD reticle tint when on enemy).</summary>
        public bool AimHasHit { get; private set; }
        public Vector3 LastShotOrigin { get; private set; }
        public Vector3 LastShotDirection { get; private set; }
        public Vector3 LastShotEnd { get; private set; }

        /// <summary>World position of the machine gun barrel tip.</summary>
        public Vector3 MuzzlePosition
        {
            get
            {
                if (muzzleA != null) return muzzleA.position;
                if (ownerRoot != null) return ownerRoot.position;
                return transform.position;
            }
        }

        /// <summary>Vehicle forward (no pitch): rocket lock cone / flight reference.</summary>
        public Vector3 GunForward
        {
            get
            {
                Vector3 forward = ownerRoot != null ? ownerRoot.forward : transform.forward;
                return forward.sqrMagnitude > 1e-8f ? forward.normalized : Vector3.forward;
            }
        }

        /// <summary>
        /// The car's machine gun line: vehicle forward pitched down by
        /// <see cref="MachineGunConfig.gunPitchDegrees"/> about the vehicle's right axis
        /// (<see cref="AimMath.GunDirection"/>). Shared by the shot direction and the crosshair
        /// aim point; the MG never aims at a target.
        /// </summary>
        public Vector3 GunLineDirection
        {
            get
            {
                Vector3 forward = ownerRoot != null ? ownerRoot.forward : transform.forward;
                Vector3 right = ownerRoot != null ? ownerRoot.right : transform.right;
                return AimMath.GunDirection(forward, right, machineGun.gunPitchDegrees);
            }
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void FixedUpdate()
        {
            if (autoTick) Step(Time.fixedDeltaTime);
        }

        /// <summary>
        /// Idempotent wiring pass; safe when fields are assigned after AddComponent in code-built
        /// rigs (PlayMode tests) because each missing piece is filled on the next Step.
        /// </summary>
        private void EnsureInitialized()
        {
            if (ownerRoot == null) ownerRoot = transform;
            if (_input == null && inputSourceBehaviour != null) _input = inputSourceBehaviour as ICombatInputSource;
            if (!_rngSeeded)
            {
                _rng = new XorShift32(spreadSeed);
                _rngSeeded = true;
            }
            if (_losQuery == null) _losQuery = HasLineOfSight;
            EnsureRocketPool();
            if (vfx != null)
            {
                Transform anchor = muzzleA != null ? muzzleA : transform;
                if (_muzzleAnchor != anchor)
                {
                    _muzzleAnchor = anchor;
                    vfx.AttachMuzzle(anchor);
                    _barrelSmoke = null;
                }
                if (_barrelSmoke == null) _barrelSmoke = vfx.CreateBarrelSmoke(anchor, Vector3.zero);
            }
        }

        /// <summary>Re-reads the input adapter (code-built rigs that swap adapters after Awake).</summary>
        public void Rebind()
        {
            _input = inputSourceBehaviour as ICombatInputSource;
            EnsureInitialized();
        }

        private void EnsureRocketPool()
        {
            if (_rocketPool != null) return;
            if (vfx == null) return;
            _rocketPool = new RocketPool(vfx.transform, vfx);
        }

        /// <summary>Single simulation step (FixedUpdate calls this; tests may step manually).</summary>
        public void Step(float dt)
        {
            EnsureInitialized();
            if (dt <= 0f) return;
            _simTick++;

            bool canAct = weaponsEnabled && isActiveAndEnabled;
            bool fireHeld = canAct && _input != null && _input.IsFireHeld;
            bool rawSpecialHeld = _input != null && _input.IsSpecialHeld;

            _targetingTimer -= dt;
            if (_targetingTimer <= 0f)
            {
                _targetingTimer = Mathf.Max(0.01f, targeting.tickInterval);
                UpdateTargeting();
            }

            UpdateAimPoint();
            if (_gun.Tick(dt, fireHeld, machineGun)) FireMachineGun();
            if (_special.Tick(dt, rawSpecialHeld, rocket, specialUnlocked && canAct)) FireRocket();
            UpdateBarrelSmoke();
        }

        /// <summary>Rocket lock-on only (the machine gun ignores the lock and fires straight ahead).</summary>
        private void UpdateTargeting()
        {
            if (registry == null)
            {
                _lockId = 0;
                _lockedTarget = null;
                return;
            }

            int count = registry.FillCandidates();
            Vector3 origin = MuzzlePosition;
            Vector3 forward = GunForward;
            int newLockId = TargetingMath.SelectTarget(
                origin, forward, registry.Candidates, count, targeting, team, _lockId, _losQuery);
            _lockId = newLockId;
            _lockedTarget = registry.FindById(_lockId);
        }

        private bool HasLineOfSight(Vector3 from, Vector3 to)
        {
            if (Physics.Linecast(from, to, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
            {
                if (ownerRoot != null && hit.collider.transform.IsChildOf(ownerRoot)) return true;
                return hit.collider.GetComponentInParent<DamageableBehaviour>() != null;
            }
            return true;
        }

        /// <summary>
        /// Gun-line aim point for the HUD crosshair: first non-owner hit along the pitched gun line
        /// (<see cref="GunLineDirection"/>) from the barrel tip, else the point at max range. No
        /// spread, no target bending.
        /// </summary>
        private void UpdateAimPoint()
        {
            Vector3 origin = MuzzlePosition;
            Vector3 forward = GunLineDirection;
            float range = machineGun.range;

            bool hasHit = false;
            Vector3 hitPoint = default;
            bool onEnemy = false;

            int hitCount = Physics.RaycastNonAlloc(
                origin, forward, _hitBuffer, range, ~0, QueryTriggerInteraction.Ignore);
            float bestDistance = float.MaxValue;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = _hitBuffer[i];
                if (hit.collider == null) continue;
                if (ownerRoot != null && hit.collider.transform.IsChildOf(ownerRoot)) continue;
                if (hit.distance >= bestDistance) continue;
                bestDistance = hit.distance;
                hasHit = true;
                hitPoint = hit.point;
                DamageableBehaviour damageable = hit.collider.GetComponentInParent<DamageableBehaviour>();
                onEnemy = damageable != null && damageable.Team != team && damageable.IsAlive;
            }

            AimHasHit = hasHit;
            AimOnEnemy = onEnemy;
            AimPoint = AimMath.ResolveAimPoint(origin, forward, range, hasHit, hitPoint);
        }

        private void FireMachineGun()
        {
            Transform socket = muzzleA != null ? muzzleA : transform;
            Vector3 muzzlePosition = socket.position;
            Vector3 forward = GunLineDirection;

            // Owner round 13: the machine gun never auto-targets. It fires straight along the car's
            // fixed gun line (vehicle forward pitched down by gunPitchDegrees) with only tiny spread.
            Vector3 direction = AimMath.ApplySpread(forward, machineGun.spreadDegrees, ref _rng);
            float range = machineGun.range;
            Vector3 endPoint = muzzlePosition + direction * range;

            bool hitAny = false;
            RaycastHit best = default;
            int hitCount = Physics.RaycastNonAlloc(
                muzzlePosition, direction, _hitBuffer, range, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = _hitBuffer[i];
                if (hit.collider == null) continue;
                if (ownerRoot != null && hit.collider.transform.IsChildOf(ownerRoot)) continue;
                if (!hitAny || hit.distance < best.distance)
                {
                    hitAny = true;
                    best = hit;
                }
            }

            bool metalHit = false;
            if (hitAny)
            {
                endPoint = best.point;
                DamageableBehaviour damageable = best.collider.GetComponentInParent<DamageableBehaviour>();
                if (damageable != null)
                {
                    metalHit = true;
                    if (damageable.Team != team)
                    {
                        var request = new DamageRequest(
                            machineGun.damage, new EntityId(ownerIdValue), team, DamageType.MachineGun,
                            best.point, direction, machineGun.impulseSpeed, _simTick);
                        damageable.ApplyDamage(in request);
                    }
                }
            }

            LastShotOrigin = muzzlePosition;
            LastShotDirection = direction;
            LastShotEnd = endPoint;

            if (vfx != null)
            {
                vfx.SpawnMuzzleFlash(muzzlePosition, socket.rotation, 1.24f);
                vfx.SpawnTracer(muzzlePosition, endPoint);
                vfx.PlayShot();
                if (hitAny)
                {
                    vfx.SpawnImpact(endPoint, best.normal, metalHit);
                    vfx.MarkHit(in best);
                }
            }

            Feedback.RaiseShot(ownerRoot, ShotKind.MachineGun);
        }

        private void FireRocket()
        {
            EnsureRocketPool();
            Vector3 forward = GunForward;
            Vector3 basePosition;
            if (rocketSocket != null) basePosition = rocketSocket.position;
            else if (muzzleA != null) basePosition = muzzleA.position;
            else basePosition = transform.position;
            Vector3 position = basePosition + forward * 0.35f;

            TargetDummy target = _lockedTarget != null && _lockedTarget.IsAlive ? _lockedTarget : null;
            Vector3 direction = target != null ? (target.AimPoint - position).normalized : forward;
            if (_rocketPool != null)
            {
                _rocketPool.Launch(
                    position, direction, target, rocket, new EntityId(ownerIdValue), team,
                    ownerRoot != null ? ownerRoot : transform, registry);
            }

            if (vfx != null)
            {
                vfx.SpawnMuzzleFlash(position, Quaternion.LookRotation(direction.sqrMagnitude > 1e-6f ? direction : forward), 2f);
                vfx.SpawnLaunchSmoke(position, direction);
                vfx.PlayShot(0.62f);
            }
            Feedback.RaiseShot(ownerRoot, ShotKind.Rocket);
        }

        private void UpdateBarrelSmoke()
        {
            if (_barrelSmoke == null) return;
            // Cosmetic only (owner round 13: no overheat lockout); heat drives the smoke rate.
            bool hot = _gun.Heat01 > BarrelSmokeHeat;
            const float rate = 14f;
            if (hot != _barrelSmokeOn)
            {
                _barrelSmokeOn = hot;
                vfx.SetEmitterRate(_barrelSmoke, hot ? rate : 0f);
                _barrelSmokeRate = hot ? rate : 0f;
            }
            else if (hot && rate != _barrelSmokeRate)
            {
                _barrelSmokeRate = rate;
                vfx.SetEmitterRate(_barrelSmoke, rate);
            }
        }
    }
}
