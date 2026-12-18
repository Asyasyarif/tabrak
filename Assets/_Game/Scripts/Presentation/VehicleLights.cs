using RoadCombat.Gameplay;
using UnityEngine;

namespace RoadCombat.Presentation
{
    /// <summary>
    /// Round 11 lights presentation (owner: turn the brake lights on when braking and the lights on
    /// when reversing). Reads the vehicle state through <see cref="IVehicleTelemetry.IsBraking"/> /
    /// <see cref="IVehicleTelemetry.IsReversing"/> (pure logic in VehicleLightLogic) and fades:
    /// <list type="bullet">
    /// <item>rear tail/brake lamps: dim red tail level normally, bright red emission while braking;</item>
    /// <item>white reverse lamps: off normally, white emission while reversing.</item>
    /// </list>
    /// One cached material instance per renderer (created in Awake, never per frame; destroyed in
    /// OnDestroy) so no per-frame allocation. The URP Lit _EMISSION keyword is enabled on the
    /// material assets (created by VehicleSpikeSceneBuilder) so the variant ships in the iOS build,
    /// and is re-asserted on the instance. No real-time Light components (mobile budget, plan §13.2).
    /// </summary>
    public sealed class VehicleLights : MonoBehaviour
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public MonoBehaviour vehicleBehaviour;
        public Renderer tailLightsRenderer;
        public Renderer reverseLightsRenderer;
        /// <summary>Emission fade time between states (seconds), owner round 11: ~0.05-0.1 s.</summary>
        public float fadeSeconds = 0.07f;
        public Color tailIdleEmission = new Color(0.18f, 0.02f, 0.015f, 1f);
        public Color tailBrakeEmission = new Color(2.2f, 0.12f, 0.08f, 1f);
        public Color reverseOffEmission = Color.black;
        public Color reverseOnEmission = new Color(1.9f, 1.9f, 1.75f, 1f);

        private IVehicleTelemetry telemetry;
        private Material tailMaterial;
        private Material reverseMaterial;
        private float brakeLevel;
        private float reverseLevel;
        private float appliedBrakeLevel = -1f;
        private float appliedReverseLevel = -1f;

        /// <summary>0 = tail level, 1 = brake level (faded).</summary>
        public float BrakeLevel => brakeLevel;

        /// <summary>0 = reverse lamps off, 1 = reverse lamps on (faded).</summary>
        public float ReverseLevel => reverseLevel;

        /// <summary>Live tail/brake emission colour set on this vehicle's material instance.</summary>
        public Color TailEmission => tailMaterial != null ? tailMaterial.GetColor(EmissionColorId) : Color.black;

        /// <summary>Live reverse emission colour set on this vehicle's material instance.</summary>
        public Color ReverseEmission => reverseMaterial != null ? reverseMaterial.GetColor(EmissionColorId) : Color.black;

        private void Awake()
        {
            telemetry = vehicleBehaviour as IVehicleTelemetry;
            tailMaterial = CreateEmissiveInstance(tailLightsRenderer);
            reverseMaterial = CreateEmissiveInstance(reverseLightsRenderer);
            ApplyEmission(true);
        }

        private void LateUpdate()
        {
            bool braking = telemetry != null && telemetry.IsBraking;
            bool reversing = telemetry != null && telemetry.IsReversing;
            float step = Time.deltaTime / Mathf.Max(0.001f, fadeSeconds);
            brakeLevel = Mathf.MoveTowards(brakeLevel, braking ? 1f : 0f, step);
            reverseLevel = Mathf.MoveTowards(reverseLevel, reversing ? 1f : 0f, step);
            ApplyEmission(false);
        }

        private void ApplyEmission(bool force)
        {
            if (!force
                && Mathf.Abs(brakeLevel - appliedBrakeLevel) < 0.0005f
                && Mathf.Abs(reverseLevel - appliedReverseLevel) < 0.0005f)
            {
                return;
            }
            appliedBrakeLevel = brakeLevel;
            appliedReverseLevel = reverseLevel;
            if (tailMaterial != null)
            {
                tailMaterial.SetColor(EmissionColorId, Color.Lerp(tailIdleEmission, tailBrakeEmission, brakeLevel));
            }
            if (reverseMaterial != null)
            {
                reverseMaterial.SetColor(EmissionColorId, Color.Lerp(reverseOffEmission, reverseOnEmission, reverseLevel));
            }
        }

        private static Material CreateEmissiveInstance(Renderer source)
        {
            if (source == null || source.sharedMaterial == null) return null;
            var material = new Material(source.sharedMaterial);
            material.EnableKeyword("_EMISSION");
            source.sharedMaterial = material;
            return material;
        }

        private void OnDestroy()
        {
            if (tailMaterial != null) Destroy(tailMaterial);
            if (reverseMaterial != null) Destroy(reverseMaterial);
        }
    }
}
