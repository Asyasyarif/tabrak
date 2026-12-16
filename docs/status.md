# Status

Mark a row DONE only after evidence exists (logs, test output, captures, observed results). Until then every item is TODO. Task IDs, dependencies and acceptance evidence come from `plan.md` §17.

## Milestones / backlog

| ID | Task / deliverable | Depends | Status | Evidence |
|---|---|---|---|---|
| M0.01 | Create repo, AGENTS.md, ignore/LFS, pin Unity + URP | — | DONE | git repo + AGENTS.md/.gitignore/.gitattributes/LFS; Unity 6000.7.0f1 (ea2b73bb28cf) installed arm64 + Android/iOS modules; URP blank template project created (URP 17.7.0, Input System 6.7.0, Cinemachine 6.7.0, Test Framework 1.9.0, Pipeline 1.1.0 per packages-lock.json); `ProjectSettings/ProjectVersion.txt` pinned; clean batchmode open state `ready`, console 0 errors / 1 URP Metal shader warning; ADR-001 accepted; initial commit |
| M0.02 | Install official agent plugin, inspect editor and console | M0.01 | DONE | Unity CLI 1.3.0 + `unity setup codex -y` installed official plugin `unity@unity-agent-plugin` 0.1.10-beta (35 skills, `using-unity` linked into `~/.agents/skills` for pi); live Editor checks via Pipeline 1.1.0: `unity status` ready, `pipeline editors` hasPipelinePackage=true, `scene get_hierarchy` returned SampleScene (Main Camera, Directional Light, Global Volume), `script eval` returned `SampleScene`, `console status` groundTruth consoleErrors 0 / compilationFailed false |
| M0.03 | Android player settings + debug APK, iOS settings + Xcode export/build tools | M0.01 | TODO | — |
| M0.04 | Install on Android and iPhone, lifecycle/touch smoke scene | M0.03 | TODO | — |
| M0.05 | Baseline quality assets, profiler captures, device registry | M0.04 | TODO | — |
| M1.01 | Core IDs/time/events and test assembly | M0 | TODO | — |
| M1.02 | Touch input and debug HUD | M1.01 | TODO | — |
| M1.03 | Graybox arena + camera | M1.01 | TODO | — |
| M1.04 | WheelCollider vs raycast suspension spike | M1.02–03 | TODO | — |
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
| Android device | None connected | M0.04 Android install/smoke test pending |
| iPhone 14 Pro | Paired (available) | Available for M0.04 iOS install once build and signing exist |
| Xcode 27.2 | Installed (Build 27B52) | Unity 6.7 docs require Xcode 26+; exact Xcode 27.2 compatibility unverified — M0.03 spike |

## Notes

- M0.01 and M0.02 done (repo + Unity project 6000.7.0f1/URP 17.7.0 + agent plugin/CLI live Editor checks). Next: M0.03 (Android player settings + debug APK, iOS settings + Xcode export/build) — separate task per plan §19.
- Toolchain research: `docs/research/toolchain-verification.md`, `docs/research/agent-plugin-setup.md`.
- ADR-001 accepted (owner-fixed mobile-only + Unity 6000.7.0f1 + resolved package pins).
- Unity Editor running? Check `unity status --project-path /Volumes/External/Dev/tabrak`; stop batchmode Editor with `unity close /Volumes/External/Dev/tabrak`.
