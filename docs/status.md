# Status

Mark a row DONE only after evidence exists (logs, test output, captures, observed results). Until then every item is TODO. Task IDs, dependencies and acceptance evidence come from `plan.md` §17.

## Milestones / backlog

| ID | Task / deliverable | Depends | Status | Evidence |
|---|---|---|---|---|
| M0.01 | Create repo, AGENTS.md, ignore/LFS, pin Unity + URP | — | DONE | git repo + AGENTS.md/.gitignore/.gitattributes/LFS; Unity 6000.7.0f1 (ea2b73bb28cf) installed arm64 + Android/iOS modules; URP blank template project created (URP 17.7.0, Input System 6.7.0, Cinemachine 6.7.0, Test Framework 1.9.0, Pipeline 1.1.0 per packages-lock.json); `ProjectSettings/ProjectVersion.txt` pinned; clean batchmode open state `ready`, console 0 errors / 1 URP Metal shader warning; ADR-001 accepted; initial commit |
| M0.02 | Install official agent plugin, inspect editor and console | M0.01 | DONE | Unity CLI 1.3.0 + `unity setup codex -y` installed official plugin `unity@unity-agent-plugin` 0.1.10-beta (35 skills, `using-unity` linked into `~/.agents/skills` for pi); live Editor checks via Pipeline 1.1.0: `unity status` ready, `pipeline editors` hasPipelinePackage=true, `scene get_hierarchy` returned SampleScene (Main Camera, Directional Light, Global Volume), `script eval` returned `SampleScene`, `console status` groundTruth consoleErrors 0 / compilationFailed false |
| M0.03 | Android player settings + debug APK, iOS settings + Xcode export/build tools | M0.01 | DONE | Editor scripts `Assets/_Game/Editor/Build/{MobileBuild,AndroidBuild,IosBuild}.cs` + `RoadCombat.Editor.asmdef`; Android debug APK `Builds/Android/road-combat-debug.apk` (47.9 MB, arm64-v8a only, minSdk 29, targetSdk 36, `com.example.roadcombat` 0.1.0/1, IL2CPP, Vulkan+GLES3) + `Builds/Android/build-report.json` (Succeeded, 0 errors/warnings); release guard refuses missing signing env vars; iOS export `Builds/iOS/Unity-iPhone.xcodeproj` + `build-report.json` (Succeeded, 0/0); Xcode 27.2 signed dev build **BUILD SUCCEEDED** (arm64 `RoadCombat.app`, iOS 16.0 min, codesign verify OK, auto profile for `com.example.roadcombat`, expires 2026-12-23) — Xcode 27.2 + Unity 6.7 build compatibility confirmed |
| M0.04 | Install on Android and iPhone, lifecycle/touch smoke scene | M0.03 | PARTIAL | iOS: `RoadCombat.app` installed on Arif-iPhone (iPhone 14 Pro, iOS 27.2.1), free-team profile trusted on device, launched via `devicectl` (running pid 12024), screenshot `docs/QA/ios-m0.04-launch.png` (2556x1179 landscape, URP sky+ground rendered, Development Build). Pending: lifecycle/touch smoke scene, Android install (no Android device connected) |
| M0.05 | Baseline quality assets, profiler captures, device registry | M0.04 | TODO | — |
| M1.01 | Core IDs/time/events and test assembly | M0 | DONE | `RoadCombat.Core` (EntityId, TickContext, GameEvent, VehicleInputFrame) + `RoadCombat.Gameplay` input core (IDriverInput, InputLatch, TouchControl, TouchInputState) + `RoadCombat.Tests.EditMode`; `unity test --mode EditMode`: **70 passed / 0 failed / 0 skipped** (`docs/QA/editmode-results-m1.01.xml`) |
| M1.02 | Touch input and debug HUD | M1.01 | PARTIAL | `TouchInputDriver`, `TouchControlButton` (uGUI pointer adapter), `DebugHud` (IMGUI), `GrayboxTargetMover`; EditMode tests cover 3 simultaneous pointers, brake override, stuck-input CancelAll/focus-pause; iOS device screenshot `docs/QA/ios-m1.02-graybox.png` shows 7 touch buttons + HUD and input worked (target moved, special press counted). Owner iOS playtest 2026-12-16: fire/special feedback, multi-touch and hold controls confirmed working. Pending: Android device test |
| M1.03 | Graybox arena + camera | M1.01 | PARTIAL | `GrayboxSceneBuilder` builds `Assets/Scenes/Dev/Graybox.unity`: 300 m arena, perimeter walls, 6 obstacles, 2 ramps, URP materials; `CameraRig` chase camera with sphere-cast collision avoidance/look-ahead/snap recovery + 10 math tests (in 70 passing); iOS screenshot `docs/QA/ios-m1.02-graybox.png` shows arena rendered with no initial clipping. Owner iOS playtest 2026-12-16: target stops at walls/pillars, camera stays in front of geometry (no clipping). Pending: Android screenshot |
| M1.04 | WheelCollider vs raycast suspension spike | M1.02–03 | IN PROGRESS | `WheelColliderVehicle` + `RaycastVehicle` (custom raycast suspension per §8.2) + `SuspensionMath`; isolated scenes `VehicleSpike_Raycast.unity` / `VehicleSpike_WheelCollider.unity` with shared spike track, uGUI scene-switch button; EditMode 97/97 + PlayMode 12/12 passed (`docs/QA/*-m1.04.xml`), incl. reverse-from-rest, brake-then-reverse, gradual steering ramp, turn-while-moving + no-rollover; owner feedback fixes applied: linear steer ramp (3.5/s lock, 6/s return), wake-on-input reverse fix, raycast lateral/shear traction fix, TouchControlButton no longer releases on finger drift, shadow stability fix (`Mobile_RPAsset`: 2048 shadowmap, 2 cascades, 40 m, soft PCF Low — `docs/research/shadow-fix-notes.md`). Round 2 fix: Raycast per-wheel steered contact basis (yaw while moving), lateralGrip 0.65, COM y 0.25, min speed steer 0.45; WheelCollider anti-roll 9000 + COM y 0.25 + sideways friction 1.15. Owner confirmed brake/reverse OK; pending retest of turning while moving + ADR-002 decision |
| M1.05 | Final vehicle motor, grip, jump, drift, recovery | M1.04 | TODO | — |
| M2.01 | Health, damage resolver, match clock, inventory | M1 | TODO | — |
| M2.02 | Basic fire, targeting and impact feedback | M2.01 | TODO | — |
| M2.03 | Pooled projectile and pickup spawn lifecycle | M2.02 | TODO | — |
| M2.04 | Death, respawn, score and match end | M2.03 | TODO | — |
| M3.01 | Waypoint editor, graph/path solver | M1 | TODO | — |
| M3.02 | Bot steering/perception/recovery | M3.01 | TODO | — |
| M3.03 | Utility AI attack/evasion/pickup | M2, M3.02 | TODO | — |
| M4.01 | Original arena layout, 4 spawn points + pickups | M3 | TODO | — |
| M4.02 | Breakable props + authored structure event | M4.01 | TODO | — |
| M4.03 | Three original vehicles and abilities | M2, M4.01 | TODO | — |
| M4.04 | Remaining weapon types and HUD feedback | M2, M4.03 | TODO | — |
| M5.01 | Main menu, garage, pause, results, tutorial | M4 | TODO | — |
| M5.02 | Versioned save/settings/unlocks | M5.01 | TODO | — |
| M5.03 | Art/audio polish, LOD, safe area, accessibility | M4–5 | TODO | — |
| M6.01 | Profiling and optimization pass | M5 | TODO | — |
| M6.02 | Lifecycle and device regression | M6.01 | TODO | — |
| M6.03 | Release AAB and iOS archive pipeline, native/plugin and privacy validation | M6.02 | TODO | — |
| M6.04 | Play internal testing, TestFlight and dual-store release review | M6.03 | TODO | — |

Acceptance evidence per task is defined in `plan.md` §17 and milestone exit gates; not reproduced here.

## Blockers / pending manual checks

Recorded 2026-12-16 during M0.01; not re-verified unless noted.

| Item | State | Impact / pending action |
|---|---|---|
| Unity CLI | Installed 1.3.0 (`~/.unity/bin/unity`) | On PATH via `~/.unity/env`; skills installed for codex/vscode/cursor |
| Unity Editor | Installed 6000.7.0f1 arm64 + Android/iOS modules at `/Applications/Unity/Hub/Editor/6000.7.0f1/Unity.app` | Verified via `unity editors -i`; project created and opened clean in batchmode (state `ready`) |
| Unity license | Active: Unity Personal + Asset Store (Assigned); signed in via `unity auth login` | `unity license status` shows Unity Personal Assigned; `unity license activate --personal --accept-eula` succeeded. Do not store credentials or license files in repo |
| Unity Editor Software Terms | `unity terms status` = not-accepted (CLI) | Batchmode open worked via `-acceptSoftwareTermsForThisRunOnly`; first windowed open will show the terms dialog — owner must accept once (or `unity terms accept 6000.7.0f1`) |
| git-lfs | Installed 3.8.1; `git lfs install --local` done | LFS filters active for this repo |
| Android device | None connected | M0.03/M1.02 debug APK built (`Builds/Android/road-combat-debug.apk`, 51.4 MB, Graybox scene); M0.04/M1.02/M1.03 Android install/smoke/3-touch test pending (needs physical device via adb) |
| iPhone 14 Pro | Paired, profile trusted, `RoadCombat` installed & launched (M0.04 iOS smoke OK) | Free-team profile for `com.example.roadcombat` expires 2026-12-23 (rebuild/reinstall to renew) |
| Xcode 27.2 | Installed (Build 27B52) | Unity 6.7 docs require Xcode 26+; exact Xcode 27.2 compatibility verified at build in M0.03 (`BUILD SUCCEEDED`, codesign OK). Device install/run still pending M0.04 |
| iOS signing | Free Personal Team profile auto-created for `com.example.roadcombat`, expires 2026-12-23 (7-day) | Enough for M0.04 device smoke; TestFlight/App Store still blocked pending owner paid Apple Developer Program enrollment |

## Notes

- M0.01–M0.03 done; M0.04 partial (iOS install/launch), M1.01 done, M1.02/M1.03 partial (iOS verified, manual multi-touch/clipping + Android device pending).
- Active build scene: `Assets/Scenes/Dev/Graybox.unity` (only enabled scene in `EditorBuildSettings`); SampleScene retained but not built.
- iPhone playtest feedback (2026-12-16): fire/special had no visible response and target drove through walls. Fixed: `GrayboxTargetMover` now sphere-cast blocks against arena geometry (`collisionRadius 0.9`), flashes target color on fire (red) / special (purple), and `DebugHud` got a dark readable panel; `CameraRig.minDistance` reduced to 0.6 to avoid pushing the camera through walls when close. Fire/Special counters confirmed working on device (`fire=2`, target red while held in `docs/QA/ios-m1.02-graybox.png`); actual shooting/abilities are M2 scope.
- M1.04 owner playtest round 1 feedback (2026-12-16): steering snapped to full lock (fix: smooth steer ramp), reverse unreliable (fix: wake sleeping Rigidbody on input + traction fix + hold-button pointer-drift fix), car shadow patah-patah on iPhone (fix: `Mobile_RPAsset` shadow settings 2048 / 2 cascades / 40 m / soft PCF Low). Pending owner retest.
- Next: M1.04 (WheelCollider vs raycast suspension spike, comparative capture + ADR-002) then M1.05; owner playtest on iPhone (3-touch, camera clipping) before combat milestone.
- Toolchain research: `docs/research/toolchain-verification.md`, `docs/research/agent-plugin-setup.md`, `docs/research/ios-signing-audit.md` (UDID redacted).
- ADR-001 accepted (mobile-only + Unity 6000.7.0f1 pins); ADR-005 (graphics APIs) and ADR-007 (build/release pipeline) added by M0.03; ADR-002/003/004/006 still Proposed.
- Build entry points: `RoadCombat.Editor.AndroidBuild.BuildDebug`, `.BuildRelease` (requires `ROADCOMBAT_ANDROID_KEYSTORE_*` env; refuses when missing), `RoadCombat.Editor.IosBuild.ExportDevelopment` (team ID via `ROADCOMBAT_IOS_TEAM_ID` env only, restored after export). Scene builder: `RoadCombat.Editor.GrayboxSceneBuilder.Build`.
- Known release-gate item: Android debug APK currently carries Unity's default `android.permission.INTERNET`; remove via custom AndroidManifest before release (M6.03) per plan §15.1.
- Unity Editor running? Check `unity status --project-path /Volumes/External/Dev/tabrak`; stop batchmode Editor with `unity close /Volumes/External/Dev/tabrak`.
