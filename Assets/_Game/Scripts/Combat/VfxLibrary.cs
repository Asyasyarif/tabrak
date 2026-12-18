using UnityEngine;
using UnityEngine.Rendering;

namespace RoadCombat.Combat
{
    /// <summary>
    /// Shared VFX materials/textures (URP Particles/Unlit additive + alpha, soft procedural circle,
    /// procedural star/cross muzzle flash). Scene installer assigns authored assets from
    /// Assets/_Game/Art/VFX; tests and code-built rigs fall back to runtime-generated originals
    /// (procedural, no third-party art).
    /// </summary>
    public sealed class VfxLibrary : System.IDisposable
    {
        public Material Additive { get; private set; }
        public Material Smoke { get; private set; }
        public Material Tracer { get; private set; }
        public Material Flash { get; private set; }
        public Texture2D Texture { get; private set; }
        public Texture2D StarTexture { get; private set; }
        public bool OwnsAssets { get; private set; }

        public static VfxLibrary Create(Material additiveAsset, Material smokeAsset, Material tracerAsset, Material flashAsset = null)
        {
            if (additiveAsset != null && smokeAsset != null && tracerAsset != null)
            {
                return new VfxLibrary
                {
                    Additive = additiveAsset,
                    Smoke = smokeAsset,
                    Tracer = tracerAsset,
                    Flash = flashAsset != null ? flashAsset : additiveAsset,
                    OwnsAssets = false,
                };
            }
            return CreateRuntime();
        }

        public static VfxLibrary CreateRuntime()
        {
            Texture2D texture = CreateSoftCircleTexture(64);
            Texture2D star = CreateStarTexture(64);
            var library = new VfxLibrary
            {
                Texture = texture,
                StarTexture = star,
                Additive = CreateParticleMaterial("VfxAdditiveRuntime", texture, additive: true, Color.white),
                Smoke = CreateParticleMaterial("VfxSmokeRuntime", texture, additive: false, Color.white),
                Tracer = CreateParticleMaterial("VfxTracerRuntime", texture, additive: true, Color.white),
                Flash = CreateParticleMaterial("VfxFlashRuntime", star, additive: true, Color.white),
                OwnsAssets = true,
            };
            return library;
        }

        /// <summary>Original 64x64 soft radial disc with smooth alpha falloff (procedural texture).</summary>
        public static Texture2D CreateSoftCircleTexture(int size)
        {
            if (size < 8) size = 8;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
            {
                name = "VfxSoftCircle",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * (3f - 2f * a); // smoothstep
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, false);
            return texture;
        }

        /// <summary>
        /// Original 64x64 four-point star/cross with a hot core and a faint halo — the machine gun
        /// muzzle flash sprite (random rotation per shot). Procedural, no third-party art.
        /// </summary>
        public static Texture2D CreateStarTexture(int size)
        {
            if (size < 8) size = 8;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
            {
                name = "VfxStar",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float ax = Mathf.Abs(dx);
                    float ay = Mathf.Abs(dy);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);

                    // Tapered vertical + horizontal spikes.
                    float spikeY = Mathf.Clamp01(1f - ax * 9f) * Mathf.Clamp01(1f - ay * 1.05f);
                    float spikeX = Mathf.Clamp01(1f - ay * 9f) * Mathf.Clamp01(1f - ax * 1.05f);
                    // Short diagonal glints.
                    float d1 = Mathf.Abs(dx - dy) * 0.7071f;
                    float d2 = Mathf.Abs(dx + dy) * 0.7071f;
                    float diag = Mathf.Clamp01(1f - Mathf.Min(d1, d2) * 14f) * Mathf.Clamp01(0.75f - r) * 1.6f;
                    // Hot core + halo.
                    float core = Mathf.Clamp01(1f - r * 2.6f);
                    core *= core;
                    float halo = Mathf.Clamp01(1f - r * 1.15f) * 0.35f;

                    float a = Mathf.Max(Mathf.Max(spikeX, spikeY), Mathf.Max(diag, Mathf.Max(core, halo)));
                    a = Mathf.Clamp01(a);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, false);
            return texture;
        }

        public static Material CreateParticleMaterial(string name, Texture2D texture, bool additive, Color tint)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            var material = new Material(shader) { name = name };
            ConfigureParticleMaterial(material, texture, additive, tint);
            return material;
        }

        /// <summary>Configures a URP Particles/Unlit material for transparent additive or alpha blend.</summary>
        public static void ConfigureParticleMaterial(Material material, Texture2D texture, bool additive, Color tint)
        {
            if (material == null) return;
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
            if (!material.HasProperty("_Surface")) return;

            material.SetFloat("_Surface", 1f); // Transparent
            material.SetFloat("_Blend", additive ? 2f : 0f); // Additive / Alpha
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
        }

        public void Dispose()
        {
            if (!OwnsAssets) return;
            OwnedDestroy(Additive);
            OwnedDestroy(Smoke);
            OwnedDestroy(Tracer);
            if (Flash != null && Flash != Additive) OwnedDestroy(Flash);
            if (Texture != null)
            {
                if (Application.isPlaying) Object.Destroy(Texture);
                else Object.DestroyImmediate(Texture);
            }
            if (StarTexture != null)
            {
                if (Application.isPlaying) Object.Destroy(StarTexture);
                else Object.DestroyImmediate(StarTexture);
            }
            Additive = Smoke = Tracer = Flash = null;
            Texture = StarTexture = null;
        }

        private static void OwnedDestroy(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }
}
