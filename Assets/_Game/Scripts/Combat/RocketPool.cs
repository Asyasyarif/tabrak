using RoadCombat.Core;
using UnityEngine;
using UnityEngine.Rendering;
using EntityId = RoadCombat.Core.EntityId;

namespace RoadCombat.Combat
{
    /// <summary>
    /// Fixed pool of prototype special rockets (cap 6, plan §13.1 projectile cap budget). Prebuilt
    /// once; <see cref="Launch"/> reuses an inactive rocket or the oldest one round-robin so a full
    /// pool never instantiates (bounded fallback: reuse oldest, gameplay never silently dropped).
    /// </summary>
    public sealed class RocketPool
    {
        public const int Capacity = 6;

        private readonly FixedPool<RocketProjectile> _rockets;

        public int CapacityCount => _rockets.Capacity;

        public int ActiveCount
        {
            get
            {
                int active = 0;
                for (int i = 0; i < _rockets.Capacity; i++)
                {
                    if (_rockets[i].IsActive) active++;
                }
                return active;
            }
        }

        public RocketPool(Transform parent, CombatVfxSystem vfx)
        {
            _rockets = new FixedPool<RocketProjectile>(Capacity, () => CreateRocket(parent, vfx));
        }

        public RocketProjectile Launch(
            Vector3 position,
            Vector3 direction,
            TargetDummy target,
            in RocketConfig config,
            EntityId ownerId,
            int ownerTeam,
            Transform ownerRoot,
            TargetRegistry registry)
        {
            RocketProjectile chosen = null;
            for (int i = 0; i < _rockets.Capacity; i++)
            {
                RocketProjectile candidate = _rockets[i];
                if (!candidate.IsActive)
                {
                    chosen = candidate;
                    break;
                }
            }
            if (chosen == null) chosen = _rockets.Next();
            chosen.Launch(position, direction, target, config, ownerId, ownerTeam, ownerRoot, registry);
            return chosen;
        }

        private static RocketProjectile CreateRocket(Transform parent, CombatVfxSystem vfx)
        {
            var go = new GameObject("Rocket");
            go.transform.SetParent(parent, false);
            var rocket = go.AddComponent<RocketProjectile>();

            ParticleSystem trail = null;
            if (vfx != null)
            {
                trail = vfx.CreateRocketTrail(go.transform, new Vector3(0f, 0f, -0.25f));

                var meshGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                meshGo.name = "Mesh";
                var primitiveCollider = meshGo.GetComponent<Collider>();
                if (primitiveCollider != null)
                {
                    if (Application.isPlaying) Object.Destroy(primitiveCollider);
                    else Object.DestroyImmediate(primitiveCollider);
                }
                meshGo.transform.SetParent(go.transform, false);
                meshGo.transform.localPosition = Vector3.zero;
                meshGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                meshGo.transform.localScale = new Vector3(0.12f, 0.22f, 0.12f);
                var renderer = meshGo.GetComponent<Renderer>();
                renderer.sharedMaterial = vfx.Library.Additive;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            rocket.Configure(vfx, trail);
            go.SetActive(false);
            return rocket;
        }
    }
}
