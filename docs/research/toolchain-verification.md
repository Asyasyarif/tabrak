# Toolchain Verification — Unity 6.7 LTS (M0)

Verified: 2026-12-16 (UTC) against official Unity release API, `docs.unity.com` 6000.7 manual, `docs.unity3d.com` package docs, and `packages.unity.com` registry.
No downloads or installs were run for this note. Sections separate **Verified** from **Unconfirmed / Pending**.

## 1. Unity 6.7 LTS patch — Verified

Source: official release API query
`https://services.api.unity.com/unity/editor/release/v1/releases?limit=25&stream=LTS&order=RELEASE_DATE_DESC`
(also cross-checked against `https://unity.com/releases/editor/archive` and the release announcement `https://unity.com/blog/unity-6.7-lts-is-now-available`).

| Field | Value |
|---|---|
| Version | **6000.7.0f1** |
| Stream | LTS (`recommended: true`, `skuFamily: CLASSIC`) |
| Release date | 2026-12-09T09:56:58.323Z |
| Changeset / short revision | **ea2b73bb28cf** |
| Hub deep link | `unityhub://6000.7.0f1/ea2b73bb28cf` |
| Release notes | https://storage.googleapis.com/live-platform-resources-prd/templates/assets/6000_7_0f1_da26202154/6000_7_0f1_da26202154.md |

- 6000.7.0f1 is the newest release in the LTS stream as of 2026-12-16. Next newest LTS entries are 6000.3.30f1 (2026-12-03) and 6000.3.29f1. Only 6000.7.0f1 exists in the 6000.7 line so far (no 6000.7.1f1 published).
- Archive page contains `6000.7.0f1` and changeset `ea2b73bb28cf`.
- Blog confirms 6.7 LTS ships with two years of bug-fix patches.

## 2. macOS ARM64 editor + modules — Verified

All URLs/sizes below are from the release API entry for `6000.7.0f1` (MAC_OS / ARM64). Every URL returned HTTP 200 with matching `Content-Length` on HEAD check.

| Component | Download URL | Download size (bytes) | Installed size | Integrity |
|---|---|---:|---:|---|
| Editor (macOS Apple silicon) | https://download.unity3d.com/download_unity/ea2b73bb28cf/MacEditorInstallerArm64/Unity-6000.7.0f1.pkg | 5,096,897,205 (4,860.8 MiB) | 10,634,600,000 | `md5-2kFjlphV6+JsfRVj1fA7mw==` |
| Android Build Support | https://download.unity3d.com/download_unity/ea2b73bb28cf/MacEditorTargetInstaller/UnitySetup-Android-Support-for-Editor-6000.7.0f1.pkg | 2,561,842,566 (2,443.2 MiB) | 7,917,543,000 | `md5-KkwJceqmvbAXZ/cGDTY96Q==` |
| iOS Build Support | https://download.unity3d.com/download_unity/ea2b73bb28cf/MacEditorTargetInstaller/UnitySetup-iOS-Support-for-Editor-6000.7.0f1.pkg | 906,553,388 (864.6 MiB) | 2,913,535,000 | `md5-N2u8gwoGNTmWkNoneoTo1A==` |

### Android Build Support sub-modules (macOS ARM64) — Verified

| Sub-module | URL | Download bytes | Installed bytes |
|---|---|---:|---:|
| OpenJDK 17.0.21.1+2 (required) | https://download.unity3d.com/download_unity/open-jdk/open-jdk-mac-aarch64/jdk17.0.21.1-2_1a0e6d9e85d52df49ac35a53800ae1099a425df098d399414b76b6440122c8c3.zip | 115,664,919 | 246,283,720 |
| Android SDK & NDK Tools (required, wrapper) | https://download.unity3d.com/download_unity/android-sdk-tools/1_5312bb398affd0d94b90d3780976e1a162aa91944ef6bb40c8feb10ad6cc360d.zip | 166 | 1 |
| └ Android NDK r27c | https://dl.google.com/android/repository/android-ndk-r27c-darwin.dmg | 921,212,233 | 2,568,019,969 |
| └ CMake 3.22.1 | https://dl.google.com/android/repository/cmake-3.22.1-darwin.zip | 38,223,266 | 89,092,010 |
| └ Android SDK Build Tools 36.0.0 | https://dl.google.com/android/repository/build-tools_r36_macosx.zip | 79,121,749 | 197,101,194 |
| └ Android SDK Platform Tools 37.0.1 | https://dl.google.com/android/repository/platform-tools_r37.0.1-darwin.zip | 16,110,554 | 38,814,256 |
| └ Android SDK Platform 34 | https://dl.google.com/android/repository/platform-34-ext7_r02.zip | 63,180,079 | 99,855,424 |
| └ Android SDK Platform 36 | https://dl.google.com/android/repository/platform-36_r02.zip | 65,878,410 | 106,177,284 |
| └ Android SDK Platform 37.0 | https://dl.google.com/android/repository/platform-37.0_r02.zip | 67,281,901 | 124,986,304 |
| └ Android SDK Command-line Tools 21.0 | https://dl.google.com/android/repository/commandlinetools-mac-15641748_latest.zip | 152,127,646 | 175,003,498 |

Note: the MAC_OS **X86_64** entry differs in sub-modules (platform-tools 36.0.0, cmdline-tools 16.0); use the ARM64 values above on this Apple silicon host.

## 3. Package compatibility for 6000.7 — Verified (with one patch caveat)

Sources:
- Core packages (bound to editor, version not selectable): https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/packages-all/pack-core
- Released packages (verified with 6000.7): https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/packages-all/pack-safe
- 6000.7.0f1 release notes "Packages updated": https://storage.googleapis.com/live-platform-resources-prd/templates/assets/6000_7_0f1_da26202154/6000_7_0f1_da26202154.md
- Package docs (version shown in page title): see table links
- Registry: `https://packages.unity.com/<package>`

| Package | Kind for 6000.7 | Verified for 6000.7 | Registry `latest` (2026-12-16) | Evidence |
|---|---|---|---|---|
| `com.unity.render-pipelines.universal` (URP) | Core (bundled with editor) | **17.7** line; docs say core package displays major.minor and gives example `17.2.0` for all 6.2.x → expected **17.7.0**; exact patch in 6000.7.0f1 not enumerated | `10.10.1` (stale; last 2022 release, no 17.x in public feed) | [pack-core](https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/packages-all/pack-core), [URP requirements](https://docs.unity.com/en-us/engine/6000.7/manual/render-pipelines/universal-render-pipeline/requirements) |
| `com.unity.inputsystem` | Core since Unity 6.7 (not pre-added in empty projects) | **6.7.0** | `1.20.2` (no 6.7.x in public feed) | [pack-core](https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/packages-all/pack-core), [docs page](https://docs.unity3d.com/Packages/com.unity.inputsystem@6.7/manual/index.html) |
| `com.unity.cinemachine` | Core (docs: install separately from Editor) | **6.7.0** | `3.1.8` (no 6.7.x in public feed) | [pack-core](https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/packages-all/pack-core), [docs page](https://docs.unity3d.com/Packages/com.unity.cinemachine@6.7/manual/index.html) |
| `com.unity.test-framework` | Core | **1.9.1** | `1.4.6` (no 1.9.x in public feed) | [pack-core](https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/packages-all/pack-core), [docs page](https://docs.unity3d.com/Packages/com.unity.test-framework@1.9/manual/index.html) |
| `com.unity.memoryprofiler` | Released (not bundled) | **1.2.1** (release notes: updated 1.2.0 → 1.2.1 in 6000.7.0f1) | `1.2.1` | [pack-safe](https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/packages-all/pack-safe), [release notes](https://storage.googleapis.com/live-platform-resources-prd/templates/assets/6000_7_0f1_da26202154/6000_7_0f1_da26202154.md), [docs page](https://docs.unity3d.com/Packages/com.unity.memoryprofiler@1.2/manual/index.html) (page title says 1.2.0; 1.2.1 is newer and shipped in f1) |
| `com.unity.ai.navigation` | Released (optional) | **2.0.17** (release notes: updated 2.0.16 → 2.0.17 in 6000.7.0f1) | `2.0.17` | [pack-safe](https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/packages-all/pack-safe), [release notes](https://storage.googleapis.com/live-platform-resources-prd/templates/assets/6000_7_0f1_da26202154/6000_7_0f1_da26202154.md), [docs page](https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/manual/index.html) |
| `com.unity.splines` | Released (optional) | **2.9.2** (final 6000.7.0f1 package changes: 2.9.0 → 2.9.2) | `2.9.2` | [pack-safe](https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/packages-all/pack-safe), [release notes](https://storage.googleapis.com/live-platform-resources-prd/templates/assets/6000_7_0f1_da26202154/6000_7_0f1_da26202154.md), [docs page](https://docs.unity3d.com/Packages/com.unity.splines@2.9/manual/index.html) |

Registry URLs:
`https://packages.unity.com/com.unity.render-pipelines.universal`, `.../com.unity.inputsystem`, `.../com.unity.cinemachine`, `.../com.unity.test-framework`, `.../com.unity.memoryprofiler`, `.../com.unity.ai.navigation`, `.../com.unity.splines`.

Observation on the registry: the public npm-style registry appears not to receive core-package builds. URP stops at 10.10.1 (2022), Input System at 1.20.2, Cinemachine at 3.1.8, Test Framework at 1.4.6 — all older than the versions listed as core for 6000.7. Non-core packages match (memoryprofiler 1.2.1, ai.navigation 2.0.17, splines 2.9.2).

### Unconfirmed / Pending (packages)
- Exact URP patch number bundled in 6000.7.0f1 (17.7.x). Docs expose 17.7 and the 6000.7 manual redirect; the public registry has no 17.7 metadata. Confirm in `Packages/packages-lock.json` on first project open and record the resolved patch.
- Whether 6000.7.0f1 bundles Input System 6.7.0, Cinemachine 6.7.0, Test Framework 1.9.1 at exactly those patches: docs page titles show those versions for the 6000.7 doc set, but the f1 release notes do not list core-package version bumps. Confirm via `packages-lock.json` on first open.

## 4. Android toolchain for Unity 6.7 — Verified

Sources:
- https://docs.unity.com/en-us/engine/6000.7/manual/platform-specific/android/getting-started/sdksetup/supported-dependency-versions
- https://docs.unity.com/en-us/engine/6000.7/manual/get-started/install-and-upgrade/getting-started-installing-unity/system-requirements
- https://docs.unity.com/en-us/engine/6000.7/manual/platform-specific/android/introducing/requirements-and-compatibility
- https://docs.unity.com/en-us/engine/6000.7/manual/platform-specific/android/getting-started/sdksetup/setup-target-api
- Release API downloads above

| Item | Unity 6.7 requirement |
|---|---|
| Android SDK Build Tools | 36.0.0 |
| Android SDK Command-line Tools | 21.0 |
| Android SDK Platform Tools | 37.0.1 |
| Android NDK | r27c (27.2.12479018) for Unity 6000.0+ |
| JDK | 17 (OpenJDK 17; bundled 17.0.21.1+2) |
| CMake | 3.22.1 (supported by Unity 6+) |
| SDK platforms bundled by editor | 34, 36, 37.0 |
| Target API levels docs statement | "You can now target Android API levels 35 and 36" (plan target API 36 aligned) |
| Minimum Android player | Android 8.0 (API 26)+; plan min Android 10/API 29 is compatible |
| Graphics APIs | Vulkan, OpenGL ES 3.1+ (GLES3 fallback supported) |

## 5. Xcode / iOS SDK compatibility — Partially verified, exact Xcode 27.2 pairing unconfirmed

Sources:
- https://docs.unity.com/en-us/engine/6000.7/manual/platform-specific/iphone/ios-introducing/ios-requirements-and-compatibility
- https://docs.unity.com/en-us/engine/6000.7/manual/get-started/install-and-upgrade/getting-started-installing-unity/system-requirements
- 6000.7.0f1 release notes (above)

Verified:
- Unity 6000.7 supports iOS/iPadOS 16+ and requires "Xcode version 26 or later".
- The 6000.7 manual does not list a maximum Xcode version or an Xcode 27.2 / iOS 27.2 matrix row.
- 6000.7.0f1 release notes contain fixes explicitly referencing macOS 27 (window resize fix UUM-160497) and iOS 27 (secondary display mirroring fix UUM-149106), so macOS 27 / iOS 27 are known to the release, but this is not a compatibility statement for Xcode 27.2.
- Local Xcode 27.2 (Build 27B52, iOS SDK 27.2) satisfies the literal "Xcode 26 or later" wording.

Unconfirmed / Pending:
- Explicit Unity 6000.7.0f1 support for **Xcode 27.2 / iOS 27.2 SDK on macOS 27.0.1** is **not verified** by a Unity compatibility table. Treat as an M0.03 spike item: install editor, export iOS project, build with Xcode 27.2, run on physical device; if IL2CPP/linker/signing issues appear, test a supported Xcode 26.x per Apple's Xcode support page and record the evidence.

## 6. Local environment facts (observed 2026-12-16)

| Item | Observed |
|---|---|
| OS | macOS 27.0.1 (Build 26A434), arm64 |
| Xcode | Xcode 27.2 (Build 27B52); SDKs: iOS 27.2, macOS 27.2, tvOS 27.2, visionOS; Apple clang 21.0.0 |
| Android SDK | `ANDROID_HOME=/Users/arif/Library/Android/sdk` |
| Android platforms | `android-34`, `android-35`, `android-36`, `android-37.0` |
| Android build-tools | `34.0.0`, `35.0.0`, `36.0.0`, `37.0.0` |
| Android NDK | `27.1.12297006`, `28.2.13676358` (neither is r27c/27.2.12479018) |
| Android cmdline-tools | `latest` = 19.0 (Unity 6.7 wants 21.0) |
| Android platform-tools | adb 1.0.41 / 36.0.0 (Unity bundles 37.0.1) |
| CMake | 3.22.1 and 3.31.6 installed |
| OpenJDK | PATH `java` = OpenJDK 17.0.14 (Homebrew openjdk@17); `/usr/libexec/java_home` resolves Homebrew OpenJDK 27.0.1.1; Unity bundles its own OpenJDK 17.0.21.1+2 |
| Unity Hub | Installed: `/Applications/Unity Hub.app` version 4.0.3 |
| Unity Editor | Not installed (`/Applications/Unity/Hub/Editor` absent, no editor found) |
| Unity Hub downloads cache | Pre-existing files under `~/Library/Application Support/UnityHub/downloads`: iOS/Android/NDK/SDK/OpenJDK archives and partially downloaded editor pkg (~1.1 GiB of 4.86 GiB) and Android pkg (~551 MiB of 2.44 GiB) at time of check |
| Git / Git LFS | git 2.54.0; git-lfs 3.8.1 at `/opt/homebrew/bin/git-lfs` (installed) |
| Disk free | ~61 GiB on `/Volumes/External` |

Discrepancy vs task brief: the brief said "no Unity Hub/Editor installed, no git-lfs". Observed today: Unity Hub 4.0.3 and git-lfs 3.8.1 **are** installed; no Unity Editor is installed. The Android NDK present locally is not the Unity-required r27c, and cmdline-tools/platform-tools are older than Unity 6.7's bundled versions; Unity Hub's module install will supply its own pinned versions into the editor's `PlaybackEngines/AndroidPlayer`, so do not rely on the system SDK for the pinned toolchain.

## 7. Recommended pins for `ProjectSettings/ProjectVersion.txt` and `Packages/manifest.json`

```
Unity Editor: 6000.7.0f1 (changeset ea2b73bb28cf)
```

```json
{
  "dependencies": {
    "com.unity.render-pipelines.universal": "17.7.0",
    "com.unity.inputsystem": "6.7.0",
    "com.unity.cinemachine": "6.7.0",
    "com.unity.test-framework": "1.9.1",
    "com.unity.memoryprofiler": "1.2.1",
    "com.unity.ai.navigation": "2.0.17",
    "com.unity.splines": "2.9.2"
  }
}
```

Notes:
- URP/Input System/Cinemachine/Test Framework are core packages bound to 6000.7; manifest version is nominal, the editor resolves the bundled build. After first open, commit `packages-lock.json` and record the exact resolved URP 17.7.x patch (see Pending in §3).
- Splines and AI Navigation are optional per plan §4.2; include only if adopted.
- Confirm Xcode 27.2 build compatibility in M0.03 spike before claiming iOS gate green.
