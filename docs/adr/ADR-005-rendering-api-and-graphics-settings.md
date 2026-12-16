# ADR-005: Rendering API and graphics settings per platform

- Status: Accepted (baseline; revisit with device profiling)
- Date: 2026-12-16

## Context

Mobile-only (Android + iOS) URP Forward project. Plan §13.2 and §15.1/§15.4 propose Vulkan primary with OpenGL ES 3 fallback on Android, Metal on iOS, Linear color space, one URP asset per quality tier. Graphics API settings must be reproducible from the build scripts, not hand-tuned per machine.

## Options

- Android: Vulkan + GLES3 fallback (plan baseline) vs GLES3 only vs automatic.
- iOS: Metal only (only supported option; Unity default graphics API list resolves to Metal).
- Color space: Linear (plan candidate) vs Gamma.

## Decision

- Android: scripting backend IL2CPP, explicit `[Vulkan, OpenGLES3]` graphics APIs (`m_Automatic: 0`), ARM64 only.
- iOS: IL2CPP, default graphics API list (Metal only); do not call `PlayerSettings.SetGraphicsAPIs` for iOS because Unity 6000.7 rejects an explicit single-entry Metal list with a warning and falls back to the default anyway.
- Shared: Linear color space, landscape left/right auto-rotation only, URP 17.7.0, Mobile_RPAsset/Mobile_Renderer as the build-included URP assets (URP preprocess build log confirms 1 URP asset included: `Mobile_RPAsset` + `Mobile_Renderer`).
- Vulkan vs GLES3 order remains provisional until physical Android device profiling (M0.05/M6.01).

## Rationale

- Matches plan §0.1/§13.2/§15.1/§15.4 baselines without adding custom renderers.
- Build scripts enforce the settings idempotently before each build.

## Consequences

- Must validate shader variants on both Android APIs and Metal on physical devices.
- If Vulkan shows driver/validation issues on the device matrix, switch to GLES3-first by changing `MobileBuild.ApplyAndroidBaseline`, recording evidence here.
- iOS Metal is implicit; no per-platform code beyond the shared URP asset.

## Evidence

- `Assets/_Game/Editor/Build/MobileBuild.cs` (`ApplySharedBaseline`, `ApplyAndroidBaseline`, `ApplyIosBaseline`).
- `ProjectSettings/ProjectSettings.asset`: `m_ActiveColorSpace: 1`, Android vulkan+GLES3 (`m_APIs: 150000000b000000i`, `m_Automatic: 0`), iOS default (`m_Automatic: 1`), `scriptingBackend: Android=1, iPhone=1`.
- Android build log: `1 URP assets included in build - Mobile_RPAsset / Mobile_Renderer`.
- iOS export log: no graphics API warning after removing the explicit Metal list.

## Reversal conditions

- Physical device profiling shows Vulkan instability or GLES3 significantly faster on target devices.
- URP feature requirements change (HDR, shadows, post-processing) beyond current baseline; re-evaluate with captures.
