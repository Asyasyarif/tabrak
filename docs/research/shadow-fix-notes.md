# Vehicle shadow "patah-patah" fix (M1.04 vehicle spike)

Owner report (physical iPhone 14 Pro, scenes `Assets/Scenes/Dev/VehicleSpike_Raycast.unity`, `VehicleSpike_WheelCollider.unity`): the car's realtime shadow looks fragmented / blocky / jittery ("patah-patah").

## What was active in device builds

- Quality platform defaults in `ProjectSettings/QualitySettings.asset`: Android → 0, iPhone → 0 (quality level `Mobile`) → RP asset `5e6cbd92db86f4b18aec3ed561671858` = `Assets/Settings/Mobile_RPAsset.asset`.
- URP reads shadow distance, cascade count, cascade splits and main-light shadowmap resolution **only from the RP asset** (verified in `com.unity.render-pipelines.universal@713cdbd875f7`: `Runtime/UniversalRenderPipeline.cs` `CreateShadowData` / `InitializeMainLightShadowResolution`, `Runtime/UniversalRenderPipelineAsset` properties). The legacy `QualitySettings` fields (`shadowDistance: 40`, `shadowCascades: 2`, `shadowResolution: 1`) are built-in-pipeline only and do **not** override URP; they were left untouched.
- `Mobile_RPAsset.asset` before:
  - `m_MainLightShadowmapResolution: 1024`
  - `m_ShadowDistance: 50`
  - `m_ShadowCascadeCount: 1`
  - `m_Cascade2Split: 0.25`
  - `m_ShadowDepthBias: 1`, `m_ShadowNormalBias: 1`
  - `m_SoftShadowsSupported: 0` (soft shadows disabled)
  - `m_SoftShadowQuality: 2` (Medium, unused while soft shadows off)
  - `m_UseAdaptivePerformance: 1` (no Adaptive Performance package installed, module only → no effect)
  - Bias mode in `Assets/Settings/UniversalRenderPipelineGlobalSettings.asset` (`URPShadowBiasSettings`): `m_DepthBiasMode: 1` = SlopeScale (bias 1.0 is the max slope-scale multiplier, not a texel push).
- Scene light (built by `VehicleSpikeSceneBuilder` / `GrayboxSceneBuilder`): Directional, `LightShadows.Soft`, rotation (50, -30, 0), intensity 1.1, strength 1; the saved scene light has no `UniversalAdditionalLightData` → URP uses the RP asset bias (`light.shadowBias 0.05/0.4` in the YAML is ignored).
- Camera rig: fov 60, chase distance 8.5 m, near 0.1, far 700; vehicle sits ~8.5 m from the camera.

## Cause

One 1024 px cascade had to cover the whole 50 m shadow frustum. The directional cascade is fitted to the camera frustum with a bounding sphere; for fov 60 / 50 m that sphere is tens of metres across, so one shadow texel was roughly **~5–9 cm** in world space. A 1.7 m wide car is only ~20–30 texels across → visibly stair-stepped silhouette. On top of that `m_SoftShadowsSupported: 0` forced URP to ignore the light's `Soft` mode (`ShadowUtils.GetShadowStrengthAndSoftShadows` sets the soft-shadow strength to 0 → hard shadow keyword, `Shadows.hlsl` takes the raw `SAMPLE_TEXTURE2D_SHADOW` path). The cascades are re-fitted to the moving chase camera every frame with no texel snapping, so the coarse texel grid crawls as the camera/vehicle moves — the "patah-patah" jitter.

## Changes (only `Assets/Settings/Mobile_RPAsset.asset`)

| Property | Before | After | Why |
|---|---:|---:|---|
| `m_MainLightShadowmapResolution` | 1024 | 2048 | Doubles atlas texel density. With 2 cascades the atlas is 2048×1024 and each cascade tile is 1024×1024 (`GetMaxTileResolutionInAtlas`). |
| `m_ShadowCascadeCount` | 1 | 2 | Near cascade gets a 1024 tile over a ~13 m slice → ~1–2 cm texels where the car is; far cascade covers the rest coarsely. Stays within the §13.2 "limit cascades" policy. |
| `m_Cascade2Split` | 0.25 (10 m) | 0.33333334 (13.3 m) | Car sits at ~8.5 m from camera (camera can approach down to 1.2 m); 13.3 m keeps the car and its cast shadow solidly inside the near cascade, away from the fade seam. |
| `m_ShadowDistance` | 50 | 40 | Shrinks the far cascade sphere and matches the arena/chase-camera needs; distant geometry gets no realtime shadow (policy §13.2 prefers baked/blob shadows far away). Matches the (unused) QualitySettings value. |
| `m_SoftShadowsSupported` | 0 | 1 | Enables the `_SHADOWS_SOFT` path so the light's `LightShadows.Soft` actually filters the shadow map (PCF), smoothing the remaining texel steps and the crawl. `m_PrefilterSoftShadows: 0` already keeps the soft-shadow shader variant in the build (`UniversalRenderPipelineAssetPrefiltering.cs`), so no prefilter edit is needed. |
| `m_SoftShadowQuality` | 2 (Medium 5×5 tent) | 1 (Low, 4-tap PCF) | URP docs: "Low quality soft shadows. Recommended for mobile. 4 PCF sample filtering." Cheapest filtering that removes hard-edge aliasing/crawl; no extra shadow-map pass. |

Kept as-is deliberately:

- `m_ShadowDepthBias: 1`, `m_ShadowNormalBias: 1` (URP defaults). Slope-scale bias mode already applies the max slope-scale bias; normal bias scales with texel size, so the 2.5× smaller texels reduce the old ~9–13 cm caster expansion to ~2–3 cm. Do not tune bias blind; adjust only if device capture shows shadow acne or peter-panning (detached shadow).
- `m_CascadeBorder: 0.2` (cascade fade width; keeps the 2-cascade seam blended).
- `Assets/Settings/PC_RPAsset.asset` — mobile-only task, PC quality is excluded from Android/iOS. PC asset untouched.
- `ProjectSettings/QualitySettings.asset` — legacy shadow fields are ignored by URP (verified above). No churn.
- `VehicleSpikeSceneBuilder.cs` / `GrayboxSceneBuilder.cs` — light is already `LightShadows.Soft`; the fix belongs in the RP asset, so no builder edits (scenes already saved with Soft).
- Render scale (`m_RenderScale: 0.8`) and MSAA (`m_MSAA: 1`) untouched; shadow map resolution is independent of render scale.

## Still needs device verification (not run here, per instruction)

- Rebuild release-equivalent IL2CPP iOS/Android, re-run both vehicle-spike scenes on the iPhone, confirm the car shadow is continuous and no longer crawling, and check Frame Debugger / GPU capture for the extra cascade pass cost against the §13.1 33.3 ms frame budget (30 FPS).
- Check the cascade seam at ~13 m behind the car for a visible jump; if visible, lower `m_Cascade2Split` toward 0.3 or increase `m_CascadeBorder`.
- If residual shimmer remains on device, step `m_SoftShadowQuality` from Low (1) to Medium (2) and re-measure; if acne appears, raise `m_ShadowDepthBias`/`m_ShadowNormalBias` in small increments; if peter-panning appears, lower `m_ShadowNormalBias` (e.g. 0.5).
- Verify the `Lit` shader soft-shadow variant is present in the built player (Shader variant log / no pink or unfiltered fallback) — it should be since `m_PrefilterSoftShadows` is 0.
