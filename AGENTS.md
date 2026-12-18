# Agent instructions

## Project

Mobile-only 3D vehicular combat game: Android + iOS, landscape, touch-first, offline single-player. Unity 6 LTS (target 6.7) + URP + C#, code-first C#. Original IP; inspired by the genre of Vigilante 8: 2nd Offense, never copying protected assets.

## Read first

- `plan.md` — authoritative scope, architecture, backlog, constraints.
- `docs/adr/` — relevant ADR before changing an affected decision; ADR-001 fixes Android + iOS only.
- `docs/status.md` — task IDs, dependencies, blockers, what is actually verified.
- `docs/research/` — verified toolchain/facts, when present.

## Skills

If you're working on a Unity project, or the user is starting a new game project, always load the `using-unity` skill first: it has references for every part of game development with Unity and its ecosystem. Check its references against each request, even when the request doesn't explicitly mention Unity.

Project skills live in `.agents/skills/` — a filtered subset of [awesome-gamedev-agent-skills](https://github.com/gamedev-skills/awesome-gamedev-agent-skills) (Apache-2.0), picked for this project: Unity 6 + URP, 3D vehicular combat, touch-first, Android + iOS, offline single-player. Load the one matching the task; `using-unity` still comes first.

| Task | Skill |
|---|---|
| C# gameplay scripts, lifecycle, GC, `.meta`/GUID issues | `unity-csharp-scripting` |
| Rigidbody, WheelCollider, raycasts, collision layers, triggers | `unity-physics` |
| Touch controls, `.inputactions`, action maps, control schemes | `unity-input-system` |
| Config assets, data-driven vehicle/weapon data, event channels | `unity-scriptableobjects` |
| Android/iOS builds, Build Profiles, IL2CPP, stripping, CI | `unity-build-pipeline` |
| APK/AAB too big, texture/audio import size levers | `unity-build-size` |
| Opponent AI design: FSM/BT/utility/GOAP, perception, steering | `game-ai` |
| Behavior tree / utility AI code | `ai-behavior-trees-utility-ai` |
| Vehicle jitter, CCD, fixed timestep, collision matrices | `physics-tuning` |
| Frame budget, draw calls, pooling, GC spikes on device | `performance-optimization` |
| Impact juice: screen shake, hit-stop, knockback, easing | `game-feel` |
| Chase camera, follow, deadzones, shake offset | `camera-systems` |
| Touch HUD, menu flow, safe areas, scaling | `game-ui-ux` |
| Save/load slots, autosave, atomic writes, save migration | `save-systems` |
| Mixer buses, adaptive music, SFX variation, loudness | `audio-design` |
| Look, lighting, materials, particles, URP rendering choices | `game-visuals` |
| Original-IP art sourcing, style guides, license records | `create-game-assets` |

Not installed on purpose: Godot/Unreal/other-engine skills, 2D tilemap, PC/Web/console publishing (itch, Steam, WebGL), and genre skills — they conflict with the Android + iOS offline-only scope.

## Hard rules

- Android and iOS are the only targets, now and in every milestone. No standalone PC (Windows/macOS/Linux), WebGL/browser or console builds or profiles. Unity Editor is a development tool only.
- Offline single-player only. No backend, account, cloud AI or paid API required for shipped gameplay.
- Unity URP, C# code-first. Keep gameplay independent of backend, cloud AI, rendering and UI.
- Read `plan.md` and the relevant ADR before editing. Make small, testable changes; do not touch unrelated files.
- Use the `unity-pipeline` / `unity-cli` skills to drive the Editor, inspect scene hierarchy and Console, and verify changes. Use Editor tools for prefab/scene edits when practical.
- Preserve `.meta` GUIDs; commit `.meta` with its asset. Avoid GUID churn.
- Never invent APIs, package versions, test results, command syntax or performance numbers. Verify against installed versions or primary sources; state when unknown.
- No per-frame managed allocation in hot gameplay loops after warmup unless measured and justified. Respect mobile frame/memory budgets; profile on physical devices.
- No new runtime dependency without a stated reason and compatibility/license review. Record third-party provenance in `ThirdPartyNotices.md`.
- Never publish, buy assets, reveal secrets, accept licenses, or run destructive Git operations (reset dirty owner changes, force push) without explicit owner approval. Use environment/secret management for credentials.
- Do not disable tests or weaken acceptance criteria to make a check pass. Do not run parallel agents editing the same scene, prefab or project settings.

## Done means

Compile succeeds; relevant EditMode/PlayMode tests pass; no new unexplained errors in Console; assets and GUIDs valid; acceptance criteria demonstrated; device verification done where applicable or marked pending; docs updated for architectural changes. Evidence (logs, observed results, commands actually run) is required — agent output alone is not proof.

## Reporting

Report changed files, commands actually run, exact results, known limits, failed commands and pending manual/device checks. Do not claim builds, device tests, signing or performance results that were not actually performed.
