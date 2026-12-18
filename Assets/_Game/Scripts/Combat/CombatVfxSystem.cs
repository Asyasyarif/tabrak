using UnityEngine;
using UnityEngine.Rendering;

namespace RoadCombat.Combat
{
    /// <summary>
    /// Pooled, mobile-cheap combat VFX (plan §12.1 "pooled and short-lived", §13.3 no instantiate
    /// during sustained combat). Every effect is prebuilt once at Awake into a fixed pool and
    /// re-triggered through <c>ParticleSystem.Emit</c> / TrailRenderer updates — no per-frame managed
    /// allocation after warmup. Materials are URP Particles/Unlit additive (flash, fire, sparks,
    /// tracer, shells) and alpha blend (smoke, dust) with procedural soft-circle and star textures.
    /// Owner round 13 (punchier machine gun): star/cross muzzle flash is a local-space emitter
    /// parented to the barrel-tip socket so it follows the moving car at 25 m/s (no lag), random
    /// rotation/scale per shot; tracers are thick bright travelling segments that start at the
    /// barrel tip; each shot puffs muzzle smoke and ejects a brass casing; impacts throw stronger
    /// sparks/dust.
    /// Budgets (all preallocated, never grows): muzzle flash ×2 local-space emitters (≤24 particles),
    /// impact sparks ×10 (≤16 each), dust ×10 (≤12), muzzle smoke ×1 (≤48), shells ×1 (≤32),
    /// tracers ×24, explosions ×4 (≤30 each), persistent smoke/fire emitters per target and one
    /// barrel-smoke emitter per weapon.
    /// </summary>
    public sealed class CombatVfxSystem : MonoBehaviour
    {
        // Authored material references (Assets/_Game/Art/VFX), assigned by CombatSpikeSetup.Install.
        public Material additiveMaterial;
        public Material smokeMaterial;
        public Material tracerMaterial;
        public Material flashMaterial;
        public bool autoTick = true;

        public const int MuzzleFlashPoolSize = 2;
        public const int SparkPoolSize = 10;
        public const int DustPoolSize = 10;
        public const int TracerPoolSize = 24;
        public const int ExplosionPoolSize = 4;
        public const int ShellPoolSize = 1;
        public const int MuzzleSmokePoolSize = 1;

        private const int MuzzleFlashMax = 24;
        private const int SparkParticles = 10;
        private const int SparkMax = 16;
        private const int DustParticles = 6;
        private const int DustMax = 12;
        private const int MuzzleSmokeMax = 48;
        private const int ShellMax = 32;
        private const float TracerSpeed = 240f;
        private const float TracerLength = 3.2f;
        private const float TracerHardCap = 0.6f;
        public GameObject bulletHolePrefab;
        private const int MarkCapacity = 32;
        private readonly Vector3[] _localPoints = new Vector3[MarkCapacity];
        private readonly Quaternion[] _localRotations = new Quaternion[MarkCapacity];
        private readonly Transform[] _marks = new Transform[MarkCapacity];
        private readonly Collider[] _surfaces = new Collider[MarkCapacity];
        private readonly float[] _remaining = new float[MarkCapacity];
        private int _nextMark;
        private readonly AudioSource[] _voices = new AudioSource[4];
        private int _nextVoice;
        private AudioClip _shot;
        private AudioSource _landing;
        private AudioClip _thud;
        public void SpawnLanding(Vector3 point, Vector3 normal, float severity)
        {
            EnsureBuilt();
            SpawnDust(point, normal);
            if (severity >= 0.8f) SpawnSparks(point, normal);
            _landing.volume = Mathf.Lerp(0.12f, 0.8f, severity);
            _landing.Play();
        }
        private XorShift32 _pitch = new XorShift32(0x764A1u);

        private sealed class ExplosionRig
        {
            public Transform Root;
            public ParticleSystem Flash;
            public ParticleSystem Fireball;
            public ParticleSystem Smoke;
            public ParticleSystem Sparks;
        }

        private VfxLibrary _library;
        private Transform _root;
        private XorShift32 _rng;
        private int _pooledObjects;
        private bool _built;

        private Transform _muzzleAnchor;
        private GameObject _muzzleRig;
        private ParticleSystem[] _muzzleFlashes;
        private int _nextMuzzle;
        private ParticleSystem _muzzleSmoke;
        private ParticleSystem _shells;
        private ParticleSystem[] _sparks;
        private int _nextSpark;
        private ParticleSystem[] _dust;
        private int _nextDust;
        private TrailRenderer[] _tracers;
        private Vector3[] _tracerOrigin;
        private Vector3[] _tracerDirection;
        private float[] _tracerDistance;
        private float[] _tracerHead;
        private float[] _tracerTimers;
        private int _nextTracer;
        private ExplosionRig[] _explosions;
        private int _nextExplosion;

        private Gradient _fadeGradient;
        private Gradient _fireGradient;
        private Gradient _smokeGradient;
        private AnimationCurve _growCurve;

        public VfxLibrary Library
        {
            get
            {
                EnsureBuilt();
                return _library;
            }
        }

        /// <summary>Number of pooled VFX objects built at warmup (constant; never grows).</summary>
        public int PooledObjectCount => _pooledObjects;

        /// <summary>Last tracer endpoints (test evidence that the tracer starts at the barrel tip).</summary>
        public Vector3 LastTracerStart { get; private set; }
        public Vector3 LastTracerEnd { get; private set; }

        private void Awake()
        {
            EnsureBuilt();
        }

        private void Update()
        {
            if (autoTick) Tick(Time.deltaTime);
        }

        private void OnDestroy()
        {
            if (_muzzleRig != null && _muzzleRig != gameObject) ReleaseObject(_muzzleRig);
            if (_shot != null) ReleaseObject(_shot);
            if (_thud != null) ReleaseObject(_thud);
            _muzzleRig = null;
            if (_library != null && _library.OwnsAssets) _library.Dispose();
            _library = null;
        }

        public void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            _library = VfxLibrary.Create(additiveMaterial, smokeMaterial, tracerMaterial, flashMaterial);
            _rng = new XorShift32(0xC0FFEEu);
            _fadeGradient = CreateFadeGradient(0.85f, 0f);
            _fireGradient = CreateFireGradient();
            _smokeGradient = CreateFadeGradient(0.55f, 0f);
            _growCurve = new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.6f));

            var rootGo = new GameObject("VfxPoolRoot");
            rootGo.transform.SetParent(transform, false);
            _root = rootGo.transform;

            BuildGunAudio();
            if (bulletHolePrefab != null)
            {
                for (int i = 0; i < _marks.Length; i++)
                {
                    _marks[i] = Instantiate(bulletHolePrefab, _root).transform;
                    _marks[i].gameObject.SetActive(false);
                    _pooledObjects++;
                }
            }
            BuildSparks();
            BuildDust();
            BuildTracers();
            BuildExplosions();
            BuildMuzzleSmoke();
            BuildShells();
        }

        /// <summary>
        /// Parents the muzzle flash emitters to the barrel-tip socket (local-space particles) so the
        /// flash moves with the car instead of trailing behind at speed. Idempotent per anchor.
        /// </summary>
        public void AttachMuzzle(Transform anchor)
        {
            EnsureBuilt();
            if (_muzzleAnchor == anchor) return;
            if (_muzzleRig != null)
            {
                ReleaseObject(_muzzleRig);
                _pooledObjects -= 1 + MuzzleFlashPoolSize;
            }
            _muzzleAnchor = anchor;
            _muzzleRig = null;
            _muzzleFlashes = null;
            if (anchor == null) return;

            var rigGo = new GameObject("MuzzleFlashRig");
            rigGo.transform.SetParent(anchor, false);
            _muzzleRig = rigGo;
            _pooledObjects++;
            _muzzleFlashes = new ParticleSystem[MuzzleFlashPoolSize];
            for (int i = 0; i < _muzzleFlashes.Length; i++)
            {
                ParticleSystem ps = CreateParticleObject(rigGo.transform, "MuzzleFlash_" + i, _library.Flash, MuzzleFlashMax, false);
                var main = ps.main;
                main.loop = false;
                main.duration = 0.09f;
                EnableGradient(ps, _fireGradient);
                _muzzleFlashes[i] = ps;
            }
            _nextMuzzle = 0;
        }

        // ---------------------------------------------------------------- public spawn API

        public void SpawnMuzzleFlash(Vector3 position, Quaternion rotation, float scale)
        {
            EnsureBuilt();
            Vector3 forward = rotation * Vector3.forward;
            Vector3 right = rotation * Vector3.right;
            Vector3 up = rotation * Vector3.up;

            // 1. Star/cross burst in local space (follows the socket/car), random spin and size.
            if (_muzzleFlashes != null && _muzzleFlashes.Length > 0)
            {
                ParticleSystem ps = _muzzleFlashes[_nextMuzzle];
                ps.transform.SetPositionAndRotation(position, rotation);
                ps.Play(false);
                _nextMuzzle = (_nextMuzzle + 1) % _muzzleFlashes.Length;
                float spin = _rng.Next01() * Mathf.PI * 2f;

                ParticleSystem.EmitParams ep = default;
                ep.position = Vector3.zero;
                ep.velocity = Vector3.zero;
                ep.startLifetime = 0.06f;
                ep.startSize = 0.98f * scale * _rng.NextRange(0.85f, 1.15f);
                ep.rotation = spin;
                ep.startColor = new Color32(255, 236, 170, 255);
                ps.Emit(ep, 1);

                ep.rotation = spin + Mathf.PI * 0.25f;
                ep.position = new Vector3(0f, 0f, 0.06f * scale);
                ep.startLifetime = 0.05f;
                ep.startSize = 0.62f * scale * _rng.NextRange(0.8f, 1.2f);
                ep.startColor = new Color32(255, 170, 70, 235);
                ps.Emit(ep, 1);

                ep.rotation = 0f;
                ep.position = new Vector3(0f, 0f, 0.16f * scale);
                ep.velocity = new Vector3(0f, 0f, 2f * scale);
                ep.startLifetime = 0.045f;
                ep.startSize = 0.42f * scale;
                ep.startColor = new Color32(255, 248, 220, 255);
                ps.Emit(ep, 1);
            }

            // 2. World-space muzzle smoke puff (stays behind as the car moves).
            if (_muzzleSmoke != null)
            {
                ParticleSystem.EmitParams ep = default;
                ep.position = position + forward * 0.2f;
                ep.velocity = forward * _rng.NextRange(0.8f, 1.8f)
                    + Vector3.up * _rng.NextRange(0.25f, 0.7f)
                    + right * _rng.NextRange(-0.35f, 0.35f);
                ep.startLifetime = _rng.NextRange(0.22f, 0.42f);
                ep.startSize = _rng.NextRange(0.18f, 0.32f);
                ep.startColor = new Color32(175, 170, 162, 125);
                _muzzleSmoke.Emit(ep, 1);

                ep.position = position + forward * 0.32f + up * 0.04f;
                ep.velocity = forward * _rng.NextRange(1.2f, 2.4f) + Vector3.up * _rng.NextRange(0.2f, 0.5f);
                ep.startLifetime = _rng.NextRange(0.16f, 0.3f);
                ep.startSize = _rng.NextRange(0.12f, 0.2f);
                ep.startColor = new Color32(190, 185, 175, 95);
                _muzzleSmoke.Emit(ep, 1);
            }

            // 3. Ejected brass casing from the gun body (behind/below the barrel tip).
            if (_shells != null)
            {
                ParticleSystem.EmitParams ep = default;
                ep.position = position - forward * 0.36f - up * 0.11f - right * 0.02f;
                ep.velocity = right * _rng.NextRange(1.8f, 3.0f)
                    + up * _rng.NextRange(1.4f, 2.4f)
                    + forward * _rng.NextRange(-0.6f, 0.4f);
                ep.startLifetime = _rng.NextRange(0.45f, 0.7f);
                ep.startSize = _rng.NextRange(0.035f, 0.055f);
                ep.startColor = new Color32(255, 196, 84, 255);
                _shells.Emit(ep, 1);
            }
        }

        public void SpawnTracer(Vector3 from, Vector3 to)
        {
            EnsureBuilt();
            LastTracerStart = from;
            LastTracerEnd = to;
            float distance = Vector3.Distance(from, to);
            if (distance < 0.001f) return;

            int index = _nextTracer;
            _nextTracer = (_nextTracer + 1) % _tracers.Length;
            TrailRenderer line = _tracers[index];

            _tracerOrigin[index] = from;
            _tracerDirection[index] = (to - from) / distance;
            _tracerDistance[index] = distance;
            _tracerHead[index] = Mathf.Min(distance, TracerLength);
            _tracerTimers[index] = TracerHardCap;

            line.Clear();
            line.AddPosition(from);
            ApplyTracer(index);
            line.enabled = true;
        }

        public void SpawnImpact(Vector3 point, Vector3 normal, bool metal)
        {
            EnsureBuilt();
            if (metal) SpawnSparks(point, normal);
            else SpawnDust(point, normal);
        }

        private void SpawnSparks(Vector3 point, Vector3 normal)
        {
            ParticleSystem ps = _sparks[_nextSpark];
            _nextSpark = (_nextSpark + 1) % _sparks.Length;
            Vector3 n = normal.sqrMagnitude > 1e-4f ? normal.normalized : Vector3.up;

            ParticleSystem.EmitParams ep = default;
            // Impact flash.
            ep.position = point;
            ep.velocity = Vector3.zero;
            ep.startLifetime = 0.055f;
            ep.startSize = 0.32f;
            ep.rotation = _rng.Next01() * Mathf.PI * 2f;
            ep.startColor = new Color32(255, 240, 200, 255);
            ps.Emit(ep, 1);

            for (int i = 0; i < SparkParticles; i++)
            {
                Vector3 scatter = RandomUnit(ref _rng) * 0.7f;
                Vector3 velocity = (n + scatter).normalized * _rng.NextRange(4f, 10f);
                ep.position = point;
                ep.velocity = velocity;
                ep.startLifetime = _rng.NextRange(0.14f, 0.32f);
                ep.startSize = _rng.NextRange(0.04f, 0.09f);
                ep.startColor = new Color32(255, 210, 120, 255);
                ps.Emit(ep, 1);
            }
        }

        private void SpawnDust(Vector3 point, Vector3 normal)
        {
            ParticleSystem ps = _dust[_nextDust];
            _nextDust = (_nextDust + 1) % _dust.Length;
            Vector3 n = normal.sqrMagnitude > 1e-4f ? normal.normalized : Vector3.up;

            ParticleSystem.EmitParams ep = default;
            for (int i = 0; i < DustParticles; i++)
            {
                Vector3 velocity = n * _rng.NextRange(0.5f, 1.6f) + RandomUnit(ref _rng) * 0.6f;
                ep.position = point;
                ep.velocity = velocity;
                ep.startLifetime = _rng.NextRange(0.35f, 0.75f);
                ep.startSize = _rng.NextRange(0.24f, 0.56f);
                ep.startColor = new Color32(168, 140, 100, 165);
                ps.Emit(ep, 1);
            }
        }

        public void SpawnLaunchSmoke(Vector3 position, Vector3 direction)
        {
            EnsureBuilt();
            ParticleSystem ps = _dust[_nextDust];
            _nextDust = (_nextDust + 1) % _dust.Length;
            Vector3 back = direction.sqrMagnitude > 1e-4f ? -direction.normalized : Vector3.down;

            ParticleSystem.EmitParams ep = default;
            for (int i = 0; i < DustParticles + 2; i++)
            {
                Vector3 velocity = back * _rng.NextRange(1.5f, 3.5f) + RandomUnit(ref _rng) * 0.8f;
                ep.position = position;
                ep.velocity = velocity;
                ep.startLifetime = _rng.NextRange(0.45f, 0.85f);
                ep.startSize = _rng.NextRange(0.35f, 0.65f);
                ep.startColor = new Color32(190, 185, 175, 170);
                ps.Emit(ep, 1);
            }
        }

        public void SpawnExplosion(Vector3 point)
        {
            EnsureBuilt();
            ExplosionRig rig = _explosions[_nextExplosion];
            _nextExplosion = (_nextExplosion + 1) % _explosions.Length;
            rig.Root.position = point;

            // 1. Flash core (additive, 2 particles).
            ParticleSystem.EmitParams ep = default;
            ep.position = point;
            ep.velocity = Vector3.zero;
            ep.startLifetime = 0.12f;
            ep.startSize = 2.6f;
            ep.startColor = new Color32(255, 240, 200, 255);
            rig.Flash.Emit(ep, 1);
            ep.startLifetime = 0.18f;
            ep.startSize = 1.5f;
            ep.startColor = new Color32(255, 160, 70, 230);
            rig.Flash.Emit(ep, 1);

            // 2. Fireball chunks (additive, 9 particles).
            for (int i = 0; i < 9; i++)
            {
                Vector3 dir = RandomUnit(ref _rng);
                ep.position = point + dir * 0.2f;
                ep.velocity = dir * _rng.NextRange(1f, 4f) + Vector3.up * 0.8f;
                ep.startLifetime = _rng.NextRange(0.3f, 0.55f);
                ep.startSize = _rng.NextRange(0.8f, 1.5f);
                ep.startColor = new Color32(255, 140, 45, 235);
                rig.Fireball.Emit(ep, 1);
            }

            // 3. Smoke column (alpha blend, 9 particles, rises).
            for (int i = 0; i < 9; i++)
            {
                Vector3 radial = RandomUnit(ref _rng);
                radial.y = 0f;
                ep.position = point + radial * 0.35f + Vector3.up * 0.2f;
                ep.velocity = radial * _rng.NextRange(0.5f, 1.5f) + Vector3.up * _rng.NextRange(1.2f, 2.8f);
                ep.startLifetime = _rng.NextRange(1.0f, 1.8f);
                ep.startSize = _rng.NextRange(0.9f, 1.8f);
                ep.startColor = new Color32(48, 45, 42, 190);
                rig.Smoke.Emit(ep, 1);
            }

            // 4. Debris sparks (additive, 14 particles).
            for (int i = 0; i < 14; i++)
            {
                Vector3 dir = RandomUnit(ref _rng);
                dir.y = Mathf.Abs(dir.y) * 0.8f + 0.2f;
                ep.position = point + Vector3.up * 0.1f;
                ep.velocity = dir.normalized * _rng.NextRange(5f, 12f);
                ep.startLifetime = _rng.NextRange(0.35f, 0.8f);
                ep.startSize = _rng.NextRange(0.06f, 0.12f);
                ep.startColor = new Color32(255, 185, 90, 255);
                rig.Sparks.Emit(ep, 1);
            }
        }

        // ---------------------------------------------------------------- persistent emitters

        /// <summary>Per-target damage smoke (stage drives emission via <see cref="SetEmitterRate"/>).</summary>
        public ParticleSystem CreateDummySmoke(Transform parent, Vector3 localPosition)
        {
            EnsureBuilt();
            ParticleSystem ps = CreateEmitter(parent, "DummySmoke", _library.Smoke, worldSpace: true, maxParticles: 32, localPosition);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.28f, 0.27f, 0.26f, 0.55f));
            main.gravityModifier = -0.04f;
            ConfigureUpCone(ps, 12f, 0.25f);
            EnableGrow(ps);
            EnableGradient(ps, _smokeGradient);
            ps.Play(true);
            return ps;
        }

        /// <summary>Per-target critical fire (enabled by the dummy only at Critical stage).</summary>
        public ParticleSystem CreateDummyFire(Transform parent, Vector3 localPosition)
        {
            EnsureBuilt();
            ParticleSystem ps = CreateEmitter(parent, "DummyFire", _library.Additive, worldSpace: true, maxParticles: 20, localPosition);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.15f, 0.9f));
            main.gravityModifier = -0.1f;
            ConfigureUpCone(ps, 14f, 0.22f);
            EnableGradient(ps, _fireGradient);
            ps.Play(true);
            return ps;
        }

        /// <summary>Barrel heat smoke on the weapon muzzle (rate driven by the cosmetic heat level).</summary>
        public ParticleSystem CreateBarrelSmoke(Transform parent, Vector3 localPosition)
        {
            EnsureBuilt();
            ParticleSystem ps = CreateEmitter(parent, "BarrelSmoke", _library.Smoke, worldSpace: true, maxParticles: 24, localPosition);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.4f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.42f, 0.4f, 0.38f, 0.5f));
            main.gravityModifier = -0.05f;
            ConfigureUpCone(ps, 16f, 0.08f);
            EnableGrow(ps);
            EnableGradient(ps, _smokeGradient);
            ps.Play(true);
            return ps;
        }

        /// <summary>Rocket smoke trail (continuous world-space emitter, parented to the pooled rocket).</summary>
        public ParticleSystem CreateRocketTrail(Transform parent, Vector3 localPosition)
        {
            EnsureBuilt();
            ParticleSystem ps = CreateEmitter(parent, "RocketTrail", _library.Smoke, worldSpace: true, maxParticles: 40, localPosition);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.82f, 0.78f, 0.6f));
            main.gravityModifier = -0.02f;
            EnableGrow(ps);
            EnableGradient(ps, _smokeGradient);
            ps.Play(true);
            SetEmitterRate(ps, 44f);
            return ps;
        }

        public void SetEmitterRate(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            emission.enabled = rate > 0f;
        }

        // ---------------------------------------------------------------- tick

        public void Tick(float dt)
        {
            if (!_built || dt <= 0f) return;
            for (int i = 0; i < _tracers.Length; i++)
            {
                if (!_tracers[i].enabled) continue;
                float previousHead = _tracerHead[i];
                _tracerTimers[i] -= dt;
                _tracerHead[i] += TracerSpeed * dt;
                if (previousHead < _tracerDistance[i])
                {
                    ApplyTracer(i);
                    continue;
                }
                if (_tracerTimers[i] <= 0f || _tracerHead[i] >= _tracerDistance[i] + TracerSpeed * _tracers[i].time)
                {
                    _tracers[i].enabled = false;
                    _tracers[i].Clear();
                    continue;
                }
            }
            for (int i = 0; i < _marks.Length; i++)
            {
                if (_remaining[i] <= 0f) continue;
                _remaining[i] -= dt;
                if (_remaining[i] > 0f && _surfaces[i] != null && _surfaces[i].enabled &&
                    _surfaces[i].gameObject.activeInHierarchy)
                {
                    Transform surface = _surfaces[i].transform;
                    _marks[i].SetPositionAndRotation(surface.TransformPoint(_localPoints[i]), surface.rotation * _localRotations[i]);
                    continue;
                }
                _remaining[i] = 0f;
                _surfaces[i] = null;
                _marks[i].gameObject.SetActive(false);
            }
        }

        private void ApplyTracer(int index)
        {
            float end = Mathf.Min(_tracerDistance[index], _tracerHead[index]);
            _tracers[index].AddPosition(_tracerOrigin[index] + _tracerDirection[index] * end);
        }

        public void MarkHit(in RaycastHit hit)
        {
            Collider collider = hit.collider;
            if (_marks[0] == null || collider == null || !collider.enabled) return;
            int i = _nextMark;
            _nextMark = (i + 1) % _marks.Length;
            Transform mark = _marks[i];
            _surfaces[i] = collider;
            _remaining[i] = 5f;
            mark.SetPositionAndRotation(hit.point + hit.normal * 0.004f, Quaternion.LookRotation(-hit.normal));
            Transform surface = collider.transform;
            _localPoints[i] = surface.InverseTransformPoint(mark.position);
            _localRotations[i] = Quaternion.Inverse(surface.rotation) * mark.rotation;
            mark.gameObject.SetActive(true);
        }

        private void BuildGunAudio()
        {
            // Original mono transient with a low, rapidly decaying body. Synthesized once per arena.
            const int rate = 24000;
            var noise = new XorShift32(0x48DBu);
            var samples = new float[rate / 6];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                samples[i] = 0.53f * noise.NextRange(-1f, 1f) * Mathf.Exp(-46f * t)
                    + 0.44f * Mathf.Sin(2f * Mathf.PI * (155f - 350f * t) * t) * Mathf.Exp(-33f * t);
            }
            _shot = AudioClip.Create("CoupeShot", samples.Length, 1, rate, false);
            _shot.SetData(samples, 0);
            _landing = gameObject.AddComponent<AudioSource>();
            _landing.playOnAwake = false;
            // Low suspension knock plus a short gravel transient, generated only at warmup.
            for (int i = 0; i < samples.Length; i++)
            {
                float time = (float)i / rate;
                float knock = Mathf.Sin(2f * Mathf.PI * (115f - 235f * time) * time);
                samples[i] = 0.75f * knock * Mathf.Exp(-32f * time)
                    + noise.NextRange(-0.21f, 0.21f) * Mathf.Exp(-68f * time);
            }
            _thud = AudioClip.Create("SuspensionThud", samples.Length, 1, rate, false);
            _thud.SetData(samples, 0);
            _landing.clip = _thud;
            for (int i = 0; i < _voices.Length; i++)
            {
                AudioSource source = _root.gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.volume = 0.55f;
                source.clip = _shot;
                _voices[i] = source;
            }
        }

        public void PlayShot(float pitchScale = 1f)
        {
            AudioSource voice = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            voice.pitch = pitchScale * _pitch.NextRange(0.97f, 1.03f);
            voice.Play();
        }

        // ---------------------------------------------------------------- pool builders

        private void BuildSparks()
        {
            _sparks = new ParticleSystem[SparkPoolSize];
            for (int i = 0; i < _sparks.Length; i++)
            {
                ParticleSystem ps = CreateBurst(_root, "ImpactSparks_" + i, _library.Additive, SparkMax, 0.8f);
                EnableGradient(ps, _fadeGradient);
                _sparks[i] = ps;
            }
        }

        private void BuildDust()
        {
            _dust = new ParticleSystem[DustPoolSize];
            for (int i = 0; i < _dust.Length; i++)
            {
                ParticleSystem ps = CreateBurst(_root, "DustPuff_" + i, _library.Smoke, DustMax, 0f);
                EnableGradient(ps, _smokeGradient);
                EnableGrow(ps);
                _dust[i] = ps;
            }
        }

        private void BuildMuzzleSmoke()
        {
            _muzzleSmoke = CreateBurst(_root, "MuzzleSmoke", _library.Smoke, MuzzleSmokeMax, -0.03f);
            EnableGradient(_muzzleSmoke, _smokeGradient);
        }

        private void BuildShells()
        {
            _shells = CreateBurst(_root, "ShellCasings", _library.Additive, ShellMax, 1.7f);
        }

        private void BuildTracers()
        {
            _tracers = new TrailRenderer[TracerPoolSize];
            _tracerOrigin = new Vector3[TracerPoolSize];
            _tracerDirection = new Vector3[TracerPoolSize];
            _tracerDistance = new float[TracerPoolSize];
            _tracerHead = new float[TracerPoolSize];
            _tracerTimers = new float[TracerPoolSize];
            for (int i = 0; i < _tracers.Length; i++)
            {
                var go = new GameObject("Tracer_" + i);
                go.transform.SetParent(_root, false);
                var line = go.AddComponent<TrailRenderer>();
                line.emitting = false;
                line.autodestruct = false;
                line.time = 0.055f;
                line.sharedMaterial = _library.Tracer;
                line.startWidth = 0.09f;
                line.endWidth = 0.05f;
                line.startColor = new Color(1f, 0.95f, 0.72f, 1f);
                line.endColor = new Color(1f, 0.58f, 0.22f, 0.55f);
                line.alignment = LineAlignment.View;
                line.textureMode = LineTextureMode.Stretch;
                line.numCornerVertices = 0;
                line.numCapVertices = 0;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.enabled = false;
                _tracers[i] = line;
                _pooledObjects++;
            }
        }

        private void BuildExplosions()
        {
            _explosions = new ExplosionRig[ExplosionPoolSize];
            for (int i = 0; i < _explosions.Length; i++)
            {
                var rootGo = new GameObject("Explosion_" + i);
                rootGo.transform.SetParent(_root, false);
                var rig = new ExplosionRig { Root = rootGo.transform };

                rig.Flash = CreateBurst(rootGo.transform, "Flash", _library.Additive, 4, 0f);
                EnableGradient(rig.Flash, _fireGradient);

                rig.Fireball = CreateBurst(rootGo.transform, "Fireball", _library.Additive, 16, -0.05f);
                EnableGradient(rig.Fireball, _fireGradient);
                EnableGrow(rig.Fireball);

                rig.Smoke = CreateBurst(rootGo.transform, "Smoke", _library.Smoke, 16, 0f);
                EnableGradient(rig.Smoke, _smokeGradient);
                EnableGrow(rig.Smoke);

                rig.Sparks = CreateBurst(rootGo.transform, "Sparks", _library.Additive, 24, 1.2f);
                EnableGradient(rig.Sparks, _fadeGradient);
                _explosions[i] = rig;
            }
        }

        private ParticleSystem CreateBurst(Transform parent, string name, Material material, int maxParticles, float gravityModifier, bool worldSpace = true)
        {
            ParticleSystem ps = CreateParticleObject(parent, name, material, maxParticles, worldSpace);
            var main = ps.main;
            main.gravityModifier = gravityModifier;
            ps.Play(true);
            return ps;
        }

        private ParticleSystem CreateEmitter(Transform parent, string name, Material material, bool worldSpace, int maxParticles, Vector3 localPosition)
        {
            ParticleSystem ps = CreateParticleObject(parent, name, material, maxParticles, worldSpace);
            ps.transform.localPosition = localPosition;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            return ps;
        }

        private ParticleSystem CreateParticleObject(Transform parent, string name, Material material, int maxParticles, bool worldSpace)
        {
            // Created inactive so the ParticleSystem is not playing while duration/modules are set
            // (Unity asserts if the duration changes on a playing system). Callers call Play() last.
            var go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 2f;
            main.maxParticles = maxParticles;
            main.simulationSpace = worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.stopAction = ParticleSystemStopAction.None;
            var emission = ps.emission;
            emission.enabled = false;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _pooledObjects++;
            go.SetActive(true);
            return ps;
        }

        private static void ConfigureUpCone(ParticleSystem ps, float angle, float radius)
        {
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = radius;
            shape.rotation = new Vector3(-90f, 0f, 0f);
        }

        private void EnableGrow(ParticleSystem ps)
        {
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, _growCurve);
        }

        private static void EnableGradient(ParticleSystem ps, Gradient gradient)
        {
            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(gradient);
        }

        private static Vector3 RandomUnit(ref XorShift32 rng)
        {
            float z = rng.NextRange(-1f, 1f);
            float a = rng.Next01() * Mathf.PI * 2f;
            float r = Mathf.Sqrt(Mathf.Max(0f, 1f - z * z));
            return new Vector3(r * Mathf.Cos(a), z, r * Mathf.Sin(a));
        }

        private static void ReleaseObject(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        private static Gradient CreateFadeGradient(float startAlpha, float endAlpha)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(startAlpha, 0f),
                    new GradientAlphaKey(startAlpha * 0.55f, 0.35f),
                    new GradientAlphaKey(endAlpha, 1f),
                });
            return gradient;
        }

        private static Gradient CreateFireGradient()
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.95f, 0.65f), 0f),
                    new GradientColorKey(new Color(1f, 0.45f, 0.1f), 0.55f),
                    new GradientColorKey(new Color(0.25f, 0.08f, 0.03f), 1f),
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.85f, 0.5f),
                    new GradientAlphaKey(0f, 1f),
                });
            return gradient;
        }
    }
}
