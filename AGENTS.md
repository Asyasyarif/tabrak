# Agent instructions

## Project

Mobile-only 3D vehicular combat game: Android + iOS, landscape, touch-first, offline single-player. Unity 6 LTS (target 6.7) + URP + C#, code-first C#. Original IP; inspired by the genre of Vigilante 8: 2nd Offense, never copying protected assets.

## Read first

- `plan.md` — authoritative scope, architecture, backlog, constraints.
- `docs/adr/` — relevant ADR before changing an affected decision; ADR-001 fixes Android + iOS only.
- `docs/status.md` — task IDs, dependencies, blockers, what is actually verified.
- `docs/research/` — verified toolchain/facts, when present.

## Hard rules

- Android and iOS are the only targets, now and in every milestone. No standalone PC (Windows/macOS/Linux), WebGL/browser or console builds or profiles. Unity Editor is a development tool only.
- Offline single-player only. No backend, account, cloud AI or paid API required for shipped gameplay.
- Unity URP, C# code-first. Keep gameplay independent of backend, cloud AI, rendering and UI.
- Read `plan.md` and the relevant ADR before editing. Make small, testable changes; do not touch unrelated files.
- Use Unity tools to inspect scene hierarchy and Console and to verify changes when available. Use editor tools for prefab/scene edits when practical.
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
