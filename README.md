# Tabrak

Mobile-only (Android + iOS) 3D vehicular combat game built in Unity 6 LTS + URP + C#. Offline single-player, landscape, touch-first. Original IP.

## Status

- Current milestone tracking, dependencies and blockers: [`docs/status.md`](docs/status.md)
- M0.01–M0.02 done: Unity 6000.7.0f1 + URP 17.7.0 project opened clean; no gameplay code or builds yet.

## Documentation

- [`plan.md`](plan.md) — full project plan, architecture, backlog and constraints
- [`AGENTS.md`](AGENTS.md) — rules for coding agents
- [`docs/adr/README.md`](docs/adr/README.md) — architecture decision record index
- [`ThirdPartyNotices.md`](ThirdPartyNotices.md) — third-party asset/SDK provenance

## Local setup notes

- Toolchain installed: Unity 6000.7.0f1 (Android + iOS modules) at `/Applications/Unity/Hub/Editor/6000.7.0f1`, Unity CLI 1.3.0 (`~/.unity/bin/unity`), git-lfs, Xcode 27.2, JDK 17. Unity project files (`Assets/`, `Packages/`, `ProjectSettings/`) are at repo root.
- Do not commit APK/AAB/IPA/xcarchive, keystores, signing certificates, provisioning profiles or secrets.
