# ADR-001: Mobile-only targets and engine (Android + iOS, Unity 6 LTS + URP)

- Status: Accepted (owner-fixed constraint; engine patch verified)
- Date: 2026-12-16

## Context

The owner fixed the game as mobile-only: Android and iOS, landscape, touch-first, offline single-player. The plan requires a code-first 3D engine with a mobile URP pipeline, plus a toolchain that a coding agent can drive and verify. Hardware workstation and macOS runner exist only for development and builds; they are not game targets.

## Options

- Unity 6.7 LTS + URP Forward (plan baseline; 6.3 LTS fallback only if compatibility blocks).
- Unity 6.3 LTS + URP (fallback).
- Other engines/runtimes — excluded by owner constraint on toolchain and plan scope.

## Decision

- Game targets: Android and iOS only. No standalone PC (Windows/macOS/Linux), WebGL/browser, console or other platform builds or build profiles at any milestone.
- Engine: **Unity 6000.7.0f1** (6.7 LTS, changeset `ea2b73bb28cf`, released 2026-12-09) with **URP 17.7.0**, mac arm64 Editor.
- Language/scripts: C#, code-first.
- Toolchain access: Unity CLI 1.3.0 + official Unity agent plugin/skills (pipeline package for live editor control).

## Rationale

- 6000.7.0f1 is the newest LTS patch verified from the official Unity release API on 2026-12-16; `unity editors` lists it and it installed with Android Build Support (NDK r27c, OpenJDK 17.0.21.1+2, build-tools 36.0.0) and iOS Build Support modules.
- URP is the plan baseline for mobile Forward rendering. First project open resolved built-in packages: URP 17.7.0, Input System 6.7.0, Cinemachine 6.7.0 (manifest template listed 3.1.8 but the editor resolves the 6.7.0 built-in), Test Framework 1.9.0, uGUI 2.7.0, Pipeline 1.1.0, Splines 2.9.2 (transitive).
- Android toolchain matches Unity 6.7 docs: SDK Build Tools 36.0.0, cmdline-tools 21.0, platform-tools 37.0.1, NDK r27c, JDK 17, CMake 3.22.1. Local Xcode is 27.2; Unity 6.7 requires "Xcode 26 or later" but exact Xcode 27.2 compatibility is an M0.03 spike.

## Consequences

- All CI/build commands must target Android and iOS; no other target profiles.
- Unity 6.7 + Xcode 27.2 compatibility is verified only by an M0.03 iOS export/build on device; if blocked, evaluate 6.3 LTS fallback or a supported Xcode per evidence.
- Editor use requires an activated Unity license (currently waiting on owner sign-in in browser OAuth).

## Evidence

- `docs/research/toolchain-verification.md` (official release API + Unity 6000.7 docs, 2026-12-16).
- `unity editors -i` output: `6000.7.0f1 / 6.7.0f1 / arm64 / /Applications/Unity/Hub/Editor/6000.7.0f1/Unity.app / default=true / modules: Android, Android SDK & NDK Tools, iOS, OpenJDK`.
- Editor install log (CLI install completed, 13 components installed, exit 0).
- URP blank template `17.3.2` project created (`/tmp/rc-create/RoadCombat`) and copied into repo; `ProjectSettings/ProjectVersion.txt` = `6000.7.0f1 (ea2b73bb28cf)`; `Packages/packages-lock.json` resolved URP 17.7.0, Input System 6.7.0, Cinemachine 6.7.0, Test Framework 1.9.0, uGUI 2.7.0, Pipeline 1.1.0.
- Clean open in batchmode: `unity status` state `ready` (port 7800, pid 39121); `console status` 0 errors, 1 URP shader warning (`Estimation` kernel, metal); `scene get_hierarchy` / `script eval` read SampleScene.
- Pending: M0.03 verifies Xcode 27.2 compatibility and device builds.

## Reversal conditions

- Unity 6.7 + installed Xcode 27.2 fails to export/build/run on physical iPhone in M0.03 with no workaround → evaluate Unity 6.3 LTS fallback (plan §0.1) and record new evidence.
- Any request to add a non-mobile target requires explicit owner approval and a new ADR; do not create those profiles meanwhile.
