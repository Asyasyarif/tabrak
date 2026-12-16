# ADR-007: Build, signing and release pipeline

- Status: Accepted (baseline; release signing/store gates still owner-gated)
- Date: 2026-12-16

## Context

Plan §15 requires reproducible mobile builds on macOS: Android debug APK and release AAB (explicit signing opt-in, never debug key for release), iOS Xcode export via Unity then xcodebuild/archive with signing configuration kept out of source control, build reports with commit SHA/checksum, and both platforms share one project.

## Options

- Build entry points in Editor C# invoked through Unity CLI `unity build --execute-method` (chosen) vs a generic Unity CLI built-in build profile (Android/iOS need scripted settings/signing control) vs manual Editor GUI builds (not reproducible).
- iOS signing: local Xcode automatic signing with free Personal Team for development (chosen for M0.03/M0.04) vs paid team/TestFlight (owner gate, later).
- Signing secrets: environment variables passed to the batch process, restored after build; never stored in ProjectSettings or repo (chosen).

## Decision

- Shared code under `Assets/_Game/Editor/Build/` (`MobileBuild.cs`) + entry points:
  - `RoadCombat.Editor.AndroidBuild.BuildDebug` → `Builds/Android/road-combat-debug.apk` (Development, APK).
  - `RoadCombat.Editor.AndroidBuild.BuildRelease` → `Builds/Android/road-combat-release.aab` (AAB); requires `ROADCOMBAT_ANDROID_KEYSTORE_PATH`, `ROADCOMBAT_ANDROID_KEYSTORE_PASS`, `ROADCOMBAT_ANDROID_KEY_ALIAS`, `ROADCOMBAT_ANDROID_KEY_PASS`; refuses without them; restores keystore fields after build.
  - `RoadCombat.Editor.IosBuild.ExportDevelopment` → `Builds/iOS/Unity-iPhone.xcodeproj`; team ID only from `ROADCOMBAT_IOS_TEAM_ID` env and restored to previous (empty) value after export; automatic signing enabled.
- Baselines: Unity 6000.7.0f1 enforced; `com.example.roadcombat` placeholder app id; version `0.1.0`, Android versionCode 1, iOS buildNumber 1; Android min API 29 / target API 36 / ARM64 only / IL2CPP; iOS min 16.0 / IL2CPP / Metal; landscape left+right only; Linear color space.
- Build reports written to `Builds/<platform>/build-report.json` (result, target, variant, unityVersion, timestampUtc, gitCommit, outputPath, artifactType/Bytes/Sha256, applicationId, bundleVersion, scenes, totalErrors/Warnings, errorSummary); iOS report checksums the exported directory. `Builds/` stays git-ignored.
- xcodebuild step lives outside Unity (`-allowProvisioningUpdates`, `DEVELOPMENT_TEAM`, `CODE_SIGN_STYLE=Automatic`, `-derivedDataPath Builds/iOS/DerivedData`); Unity never runs xcodebuild.

## Rationale

- Enforces plan constraints in code; refuses unsafe release without secrets; keeps personal team ID and signing material out of tracked ProjectSettings.
- Works headlessly through Unity CLI + Pipeline package already verified in M0.02.
- Selected tested conventions from plan §15.2/§15.5 verbatim method names (`BuildDebug`, `BuildRelease`, `ExportDevelopment`).

## Consequences

- iOS development signing on this Mac uses the free Personal Team `2RD4AN6LYN`; profiles expire after 7 days and require rebuild/re-sign; no TestFlight/App Store distribution until the owner enrolls in the paid Apple Developer Program.
- `windowed` Editor first open still needs the Unity Editor Software Terms accepted once by the owner (`unity terms accept 6000.7.0f1`); batchmode builds work.
- Android debug APK currently includes Unity's default `android.permission.INTERNET`; release manifest cleanup is required before store submission (M6.03).
- Build logs are under git-ignored `Logs/`; reports under git-ignored `Builds/` — evidence summarized in `docs/status.md`.

## Evidence

- Android: `unity build --target Android --execute-method RoadCombat.Editor.AndroidBuild.BuildDebug` exit 0, `Builds/Android/road-combat-debug.apk` 47,949,353 bytes, sha256 `a60928a7bf3551029eaff3874db04d1adbb1190ff8ed962e5b0dcb8cee911306`; aapt2 badging: `com.example.roadcombat` versionCode 1 versionName 0.1.0, minSdk 29, targetSdk 36, native-code `arm64-v8a` only; `build-report.json` Succeeded, 0 errors/warnings. Release guard test without env vars failed fast with `Required environment variable is not set: ROADCOMBAT_ANDROID_KEYSTORE_PATH` (no AAB produced — see Logs/android-release-guard.log).
- iOS: `ROADCOMBAT_IOS_TEAM_ID=2RD4AN6LYN unity build --target iOS --execute-method RoadCombat.Editor.IosBuild.ExportDevelopment` exit 0, `Builds/iOS/build-report.json` Succeeded, 0 errors/warnings, artifact directory 1,437,505,773 bytes; `xcodebuild ... build` with Xcode 27.2 (27B52) → **BUILD SUCCEEDED**, `RoadCombat.app` arm64 (app + UnityFramework), codesign verify OK (`Apple Development`, team `2RD4AN6LYN`), embedded profile `iOS Team Provisioning Profile: com.example.roadcombat` (auto-created, expires 2026-12-23), Info.plist minOS 16.0, orientations landscape right+left only.
- Xcode 27.2 compatibility with Unity 6000.7.0f1 verified for export and signed device build (device install/run = M0.04).

## Reversal conditions

- Owner confirms a permanent reverse-DNS bundle id (replace placeholder `com.example.roadcombat`).
- Owner enrolls in paid Apple Developer Program and supplies distribution signing/CI credentials → add signed archive/TestFlight workflow with protected jobs.
- Release AAB signing secrets move to CI secret store; keep the same env var names.
