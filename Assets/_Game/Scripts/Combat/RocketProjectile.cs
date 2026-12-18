using RoadCombat.Core;
using UnityEngine;
using EntityId = RoadCombat.Core.EntityId;

namespace RoadCombat.Combat
{
    /// <summary>
    /// Pooled prototype special projectile (homing rocket, plan §6.3 W02/W01 hybrid): swept sphere
    /// movement (no tunnelling), soft homing toward the locked target, proximity fuse, then one
    /// area-damage explosion with physics impulse. Grants one hit per target per explosion instance
    /// (collider dedup) and excludes the owner's colliders/team. Returned to the pool exactly once
    /// on impact or timeout; reset clears velocity/timers/trail state.
    /// </summary>
    public sealed class RocketProjectile : MonoBehaviour
    {
        public bool autoTick = true;

        private const float MaxExplosionTargets = 16;

        private CombatVfxSystem _vfx;
        private ParticleSystem _trail;
        private RocketConfig _config;
        private EntityId _ownerId;
        private int _ownerTeam;
        private Transform _ownerRoot;
        private TargetRegistry _registry;
        private Vector3 _direction;
        private float _age;
        private TargetDummy _target;
        private int _simTick;

        private readonly RaycastHit[] _hits = new RaycastHit[8];
        private readonly Collider[] _overlap = new Collider[32];
        private readonly DamageableBehaviour[] _damaged = new DamageableBehaviour[16];

        public bool IsActive { get; private set; }

        public void Configure(CombatVfxSystem vfx, ParticleSystem trail)
        {
            _vfx = vfx;
            _trail = trail;
            if (_trail != null) _trail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            IsActive = false;
            gameObject.SetActive(false);
        }

        public void Launch(
            Vector3 position,
            Vector3 direction,
            TargetDummy target,
            in RocketConfig config,
            EntityId ownerId,
            int ownerTeam,
            Transform ownerRoot,
            TargetRegistry registry)
        {
            _config = config;
            _ownerId = ownerId;
            _ownerTeam = ownerTeam;
            _ownerRoot = ownerRoot;
            _registry = registry;
            _target = target;
            _direction = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector3.forward;
            _age = 0f;
            _simTick = 0;

            transform.SetPositionAndRotation(position, LookRotationSafe(_direction));
            gameObject.SetActive(true);
            IsActive = true;
            if (_trail != null)
            {
                _trail.Clear(true);
                _trail.Play(true);
            }
        }

        private void FixedUpdate()
        {
            if (autoTick) Tick(Time.fixedDeltaTime);
        }

        public void Tick(float dt)
        {
            if (!IsActive || dt <= 0f) return;

            _age += dt;
            _simTick++;
            Vector3 position = transform.position;

            if (_age >= _config.lifetime)
            {
                Explode(position);
                return;
            }

            if (_target != null && _target.IsAlive)
            {
                Vector3 toTarget = _target.AimPoint - position;
                float sqr = toTarget.sqrMagnitude;
                if (sqr <= _config.proximityRadius * _config.proximityRadius)
                {
                    Explode(_target.AimPoint);
                    return;
                }
                if (sqr > 1e-4f)
                {
                    float maxRadians = _config.turnRateDegrees * Mathf.Deg2Rad * dt;
                    _direction = Vector3.RotateTowards(_direction, toTarget / Mathf.Sqrt(sqr), maxRadians, 0f).normalized;
                }
            }

            Vector3 next = position + _direction * (_config.speed * dt);
            float stepLength = Vector3.Distance(position, next);
            if (stepLength > 1e-5f)
            {
                int count = Physics.SphereCastNonAlloc(
                    position, _config.sweepRadius, _direction, _hits, stepLength, ~0, QueryTriggerInteraction.Ignore);
                bool hitFound = false;
                RaycastHit closest = default;
                for (int i = 0; i < count; i++)
                {
                    RaycastHit hit = _hits[i];
                    if (hit.collider == null) continue;
                    if (_ownerRoot != null && hit.collider.transform.IsChildOf(_ownerRoot)) continue;
                    if (!hitFound || hit.distance < closest.distance)
                    {
                        hitFound = true;
                        closest = hit;
                    }
                }
                if (hitFound)
                {
                    Explode(closest.point + closest.normal * 0.05f);
                    return;
                }
            }

            transform.SetPositionAndRotation(next, LookRotationSafe(_direction));

            if (_target != null && _target.IsAlive)
            {
                Vector3 toTarget = _target.AimPoint - next;
                if (toTarget.sqrMagnitude <= _config.proximityRadius * _config.proximityRadius)
                {
                    Explode(next);
                }
            }
        }

        private void Explode(Vector3 point)
        {
            if (!IsActive) return;
            if (_vfx != null) _vfx.SpawnExplosion(point);
            if (_registry != null) _registry.Feedback.RaiseShake(point, 1f);
            ApplyAreaDamage(point);
            IsActive = false;
            if (_trail != null) _trail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (this != null && gameObject != null) gameObject.SetActive(false);
        }

        private void ApplyAreaDamage(Vector3 point)
        {
            int count = Physics.OverlapSphereNonAlloc(
                point, _config.explosionRadius, _overlap, ~0, QueryTriggerInteraction.Ignore);
            int damagedCount = 0;
            for (int i = 0; i < count; i++)
            {
                Collider col = _overlap[i];
                if (col == null) continue;
                if (_ownerRoot != null && col.transform.IsChildOf(_ownerRoot)) continue;

                DamageableBehaviour damageable = col.GetComponentInParent<DamageableBehaviour>();
                if (damageable != null)
                {
                    if (damageable.Team == _ownerTeam) continue;
                    bool duplicate = false;
                    for (int d = 0; d < damagedCount; d++)
                    {
                        if (_damaged[d] == damageable)
                        {
                            duplicate = true;
                            break;
                        }
                    }
                    if (duplicate) continue;
                    if (damagedCount >= MaxExplosionTargets) break;
                    _damaged[damagedCount++] = damageable;

                    Vector3 delta = damageable.AimPoint - point;
                    float distance = delta.magnitude;
                    float damage = DamageResolver.ExplosionDamage(
                        distance, _config.explosionRadius, _config.damageCenter, _config.damageEdge);
                    if (damage <= 0f) continue;
                    float falloff = 1f - Mathf.Clamp01(distance / _config.explosionRadius);
                    Vector3 dir = distance > 1e-4f ? delta / distance : Vector3.up;
                    var request = new DamageRequest(
                        damage, _ownerId, _ownerTeam, DamageType.Explosion, point, dir,
                        _config.impulseSpeedMax * falloff, _simTick);
                    damageable.ApplyDamage(in request);
                    continue;
                }

                // Loose rigidbodies (debris, later vehicles without health) still get the shove.
                Rigidbody body = col.attachedRigidbody;
                if (body == null || body.isKinematic) continue;
                Vector3 toBody = body.worldCenterOfMass - point;
                float bodyDistance = toBody.magnitude;
                if (bodyDistance >= _config.explosionRadius || bodyDistance < 1e-4f) continue;
                float bodyFalloff = 1f - bodyDistance / _config.explosionRadius;
                body.AddForce(toBody / bodyDistance * (_config.impulseSpeedMax * bodyFalloff * body.mass), ForceMode.Impulse);
            }
        }

        private static Quaternion LookRotationSafe(Vector3 direction)
        {
            if (direction.sqrMagnitude < 1e-8f) return Quaternion.identity;
            Vector3 dir = direction.normalized;
            Vector3 up = Mathf.Abs(dir.y) > 0.99f ? Vector3.forward : Vector3.up;
            return Quaternion.LookRotation(dir, up);
        }
    }
}
