using RoadCombat.Core;
using UnityEngine;
using EntityId = RoadCombat.Core.EntityId;

namespace RoadCombat.Combat
{
    /// <summary>
    /// Scrap-barrel target dummy for the spike arena (plan §6.5 destruction tiers: no deformation,
    /// staged tint + smoke + fire only). Health clamped and death reported once via
    /// <see cref="DamageResolver"/>; takes Rigidbody impulses from hits/explosions; explodes and
    /// respawns after <see cref="respawnDelay"/> with the whole stage/VFX state reset.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class TargetDummy : DamageableBehaviour
    {
        public int targetId;
        public int team = 1;
        public float maxHealth = 60f;
        public float respawnDelay = 4f;
        public float aimHeightOffset = 0f;
        public TargetRegistry registry;
        public CombatVfxSystem vfx;
        public Renderer[] visuals;
        public bool tintVisuals = true;
        public Collider hitCollider;
        public Rigidbody body;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Color IntactTint = new Color(0.55f, 0.30f, 0.12f, 1f);
        private static readonly Color DamagedTint = new Color(0.43f, 0.24f, 0.10f, 1f);
        private static readonly Color WreckedTint = new Color(0.32f, 0.18f, 0.09f, 1f);
        private static readonly Color CriticalTint = new Color(0.24f, 0.12f, 0.08f, 1f);

        private HealthState _health;
        private bool _dead;
        private float _respawnTimer;
        private Vector3 _homePosition;
        private Quaternion _homeRotation;
        private DamageStage _stage = (DamageStage)(-1);
        private ParticleSystem _smoke;
        private ParticleSystem _fire;
        private MaterialPropertyBlock _block;

        public override int Team => team;
        public override bool IsAlive => !_dead && _health != null && _health.IsAlive;
        public override EntityId Id => new EntityId(targetId);
        public override Vector3 AimPoint => transform.position + Vector3.up * aimHeightOffset;
        public HealthState Health => _health ?? (_health = new HealthState(maxHealth));
        public DamageStage Stage => Health.Stage;
        public bool IsDead => _dead;
        public float RespawnCountdown => _respawnTimer;
        public int RespawnCount { get; private set; }

        private void Awake()
        {
            if (maxHealth <= 0f) maxHealth = 60f;
            _health = new HealthState(maxHealth);
            if (body == null) body = GetComponent<Rigidbody>();
            if (hitCollider == null) hitCollider = GetComponent<Collider>();
            if (visuals == null || visuals.Length == 0) visuals = GetComponentsInChildren<Renderer>(true);
            _homePosition = transform.position;
            _homeRotation = transform.rotation;
            _block = new MaterialPropertyBlock();
        }

        private void Start()
        {
            if (registry != null) registry.Register(this);
            if (vfx != null)
            {
                _smoke = vfx.CreateDummySmoke(transform, new Vector3(0f, 0.5f, 0f));
                _fire = vfx.CreateDummyFire(transform, new Vector3(0f, 0.15f, 0f));
            }
            ApplyStage(DamageStage.Intact);
        }

        private void OnDestroy()
        {
            if (registry != null) registry.Unregister(this);
        }

        public override void ApplyDamage(in DamageRequest request)
        {
            if (_dead || _health == null || !_health.IsAlive) return;
            if (request.SourceTeam == team) return;

            DamageOutcome outcome = _health.ApplyDamage(request.Amount);
            if (outcome.Ignored) return;

            if (request.ImpulseSpeed > 0f && body != null && !body.isKinematic)
            {
                Vector3 dir = request.Direction.sqrMagnitude > 1e-6f ? request.Direction.normalized : Vector3.up;
                body.AddForce(dir * (request.ImpulseSpeed * body.mass), ForceMode.Impulse);
            }

            ApplyStage(_health.Stage);
            if (registry != null) registry.Feedback.RaiseHit(request.Point, outcome.Killed);
            if (outcome.Killed) Die();
        }

        private void Die()
        {
            _dead = true;
            _respawnTimer = respawnDelay;
            if (hitCollider != null) hitCollider.enabled = false;
            if (visuals != null)
            {
                for (int i = 0; i < visuals.Length; i++)
                {
                    if (visuals[i] != null) visuals[i].enabled = false;
                }
            }
            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
            }
            if (vfx != null)
            {
                if (_smoke != null) vfx.SetEmitterRate(_smoke, 0f);
                if (_fire != null) vfx.SetEmitterRate(_fire, 0f);
                vfx.SpawnExplosion(transform.position + Vector3.up * 0.3f);
            }
            if (registry != null) registry.Feedback.RaiseShake(transform.position, 0.8f);
        }

        private void Update()
        {
            if (!_dead) return;
            _respawnTimer -= Time.deltaTime;
            if (_respawnTimer <= 0f) Respawn();
        }

        public void Respawn()
        {
            _dead = false;
            _respawnTimer = 0f;
            transform.SetPositionAndRotation(_homePosition, _homeRotation);
            if (hitCollider != null) hitCollider.enabled = true;
            if (visuals != null)
            {
                for (int i = 0; i < visuals.Length; i++)
                {
                    if (visuals[i] != null) visuals[i].enabled = true;
                }
            }
            if (body != null)
            {
                body.isKinematic = false;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.WakeUp();
            }
            if (_health == null) _health = new HealthState(maxHealth);
            else _health.Reset();
            _stage = (DamageStage)(-1);
            ApplyStage(DamageStage.Intact);
            RespawnCount++;
        }

        private void ApplyStage(DamageStage stage)
        {
            if (stage == _stage) return;
            _stage = stage;

            if (vfx != null)
            {
                float smokeRate = _dead
                    ? 0f
                    : stage == DamageStage.Damaged ? 7f
                    : stage == DamageStage.Wrecked ? 15f
                    : stage == DamageStage.Critical ? 26f
                    : 0f;
                if (_smoke != null) vfx.SetEmitterRate(_smoke, smokeRate);
                if (_fire != null) vfx.SetEmitterRate(_fire, stage == DamageStage.Critical && !_dead ? 14f : 0f);
            }

            if (!tintVisuals) return;
            Color tint;
            switch (stage)
            {
                case DamageStage.Intact: tint = IntactTint; break;
                case DamageStage.Damaged: tint = DamagedTint; break;
                case DamageStage.Wrecked: tint = WreckedTint; break;
                default: tint = CriticalTint; break;
            }
            if (_block == null) _block = new MaterialPropertyBlock();
            _block.SetColor(BaseColorId, tint);
            if (visuals != null)
            {
                for (int i = 0; i < visuals.Length; i++)
                {
                    if (visuals[i] != null) visuals[i].SetPropertyBlock(_block);
                }
            }
        }
    }
}
