# Project Plan — Mobile Vehicular Combat Game (Android & iOS)

**Working title:** Project Road Combat (placeholder; belum merupakan nama publik)  
**Version:** 1.2 — Mobile-only (Android & iOS)  
**Date:** 2026-12-16  
**Status:** Proposed architecture and implementation specification; belum ada implementasi atau benchmark  
**Primary audience:** Project owner, Codex, Claude Code, Unity developers  
**Reference:** Vigilante 8: 2nd Offense sebagai inspirasi genre, bukan remake resmi.

---

## 0. Executive summary

Bangun game 3D vehicular combat untuk Android dan iOS yang dapat dimainkan offline, dengan arena tertutup, arcade driving, berbagai pickup senjata, kendaraan berkarakter unik, musuh AI, kerusakan lingkungan dan progresi. Pengembangan menggunakan Unity dengan pendekatan code-first, modular, mobile-first dan AI-assisted. Android dan iOS adalah satu-satunya platform game, termasuk prototype, MVP, expansion dan rilis. Gunakan satu Unity project dan shared gameplay code. Workstation Windows/macOS dan macOS build runner hanya untuk development, testing dan mobile build pipeline. Tidak ada standalone PC, browser/WebGL, console atau platform game lainnya.

Fokus utama adalah rasa berkendara dan combat yang menyenangkan, performa konsisten pada smartphone kelas menengah, serta alur pengembangan yang dapat dijalankan dan diverifikasi oleh coding agent. Jangan mengembangkan multiplayer, layanan cloud, campaign panjang, atau kerusakan fisika kompleks sebelum vertical slice terbukti menyenangkan.

### 0.1 Keputusan awal

| Keputusan | Baseline |
|---|---|
| Platform | Mobile-only: Android + iOS, landscape, phone-first; Android tablet dan iPad sebagai target kompatibilitas yang wajib diuji jika didistribusikan |
| Engine | Unity 6.7 LTS, patch stabil yang lolos compatibility spike |
| Fallback | Unity 6.3 LTS bila terdapat blocker kompatibilitas yang tidak dapat ditangani |
| Graphics | URP Forward; stylized semi-realistic; bukan HDRP |
| Bahasa | C# |
| Pengembangan | Codex atau Claude Code + official Unity agent plugin/CLI/MCP |
| Gameplay | Single-player offline arena deathmatch |
| Vehicle controller | Rigidbody + raycast suspension setelah spike pembanding WheelCollider |
| Enemy AI | Utility AI + state machine + vehicle navigation |
| Rendering target | 30 FPS baseline; 60 FPS pada perangkat yang lolos profiling |
| Content | Original IP, aset original atau berlisensi |
| Backend | Tidak diperlukan MVP |
| Monetization | Belum dipilih; tidak dimasukkan MVP |
| Development workflow | Git, tests, device profiling, evidence-based agent tasks |

Semua angka performa, kapasitas, ukuran arena, dan konten di dokumen ini adalah target sementara yang dapat direvisi berdasarkan pengujian. Versi package dikunci setelah compatibility spike; jangan mengarang versi package atau menganggap semua API tersedia.

## 1. Product vision and design pillars

### 1.1 Vision

Pemain memilih kendaraan dengan karakteristik berbeda, masuk arena, mencari senjata, menyerang kendaraan musuh sambil memanfaatkan terrain, objek yang bisa dihancurkan, lompatan dan kesempatan melakukan special attack. Pertandingan berdurasi pendek dan dapat dimainkan kembali tanpa koneksi internet. Tema: rustic post-apocalyptic wasteland — kendaraan salvage di jalan raya gurun yang retak dan scrapyard (§12.1).

### 1.2 Design pillars

1. **Drive first:** steering responsif, grip yang dapat diprediksi, drifting menyenangkan, lompatan terkendali, recovery mudah. Jangan mengejar realisme simulasi balap.
2. **Combat readability:** target, arah serangan, status senjata, cooldown, damage dan ancaman mudah dipahami di layar kecil.
3. **Arena as gameplay:** rute alternatif, pickup, obstacle, ramps dan objek interaktif mengubah keputusan pemain.
4. **Vehicle identity:** tiap kendaraan punya kekuatan, kelemahan dan special ability yang berbeda; tidak ada satu pilihan dominan.
5. **Mobile-first:** nyaman dengan dua jempol, session pendek, performa stabil, konsumsi baterai terkontrol.
6. **Offline ownership:** seluruh gameplay inti berjalan lokal; tidak ada login wajib atau server wajib.

### 1.3 IP dan lisensi

- Gunakan referensi Vigilante 8 untuk menganalisis konsep dan mekanisme umum, bukan untuk menyalin implementasi, karakter, nama, logo, model, musik, dialog, map layout, atau special attack yang khas secara identik.
- Nama proyek sementara tidak boleh dipublikasikan tanpa clearance merek.
- Jangan menggunakan ripped assets, ROM extraction, atau konten tanpa izin.
- Referensi mood (termasuk key art/gambar pihak ketiga, mis. suasana jalan raya gurun dan junk truck) hanya untuk arah suasana; jangan menyalin kendaraan, logo, nama, karakter, key art, atau desain yang dapat dikenali dari game/film mana pun (mis. Apocalypter, Mad Max franchise, Vigilante 8, Twisted Metal).
- Gambar referensi pihak ketiga tidak di-commit ke repo; simpan tautan/catatan saja di moodboard (mis. `docs/design/art-bible.md`) dengan provenance. Semua asset yang dirilis harus original atau berlisensi dan tercatat di `ThirdPartyNotices.md`.
- Simpan `ThirdPartyNotices.md` dan asset provenance (URL sumber, pembuat, lisensi, receipt jika relevan, modifikasi, tanggal).
- Periksa syarat komersial Unity, package, asset store dan generator AI sebelum release; keputusan lisensi final perlu owner review.

### 1.4 Komposisi referensi: Vigilante 8 vs Twisted Metal (TODO — belum dieksekusi)

Dua referensi genre dipakai dengan porsi berbeda. Seluruh penilaian di bawah adalah opini desain subjektif owner, bukan benchmark teknis atau angka performa; jangan dikutip sebagai hasil pengukuran.

| Aspek | Vigilante 8: 2nd Offense | Twisted Metal 2 |
|---|---|---|
| Gameplay | Taktis, eksploratif | Cepat, agresif |
| Fisika mobil | Natural, terasa berat dan bermomentum | Arcade ekstrem |
| Handling | Berat, suspensi terasa | Cepat dan responsif |
| Arena | Luas dan interaktif | Berorientasi pertempuran |
| Destruction | Interaksi arena penting | Destruction + area rahasia |
| Senjata | Pickup, special weapon, combo | Pickup, special weapon, energy attack |
| Progresi | Salvage system | Tidak ada salvage |
| Transformasi | Hover, air, medan khusus | Tidak ada |
| Campaign | Quest dengan objektif | Turnamen |
| Suasana | Retro 1970-an, sci-fi | Dark, dystopian |
| Musik | Funk dan disco | Rock dan metal |

Penilaian desain subjektif (V8 / TM2): vehicle physics 9/6, combat intensity 8/10, environment interaction 10/8, vehicle progression 9/5, character & lore 8/9, accessibility 7/9, tactical 9/8, variety 9/8.

Target komposisi: **60% Vigilante 8** (fondasi core gameplay), **25% Twisted Metal** (pengalaman combat), **15% inovasi dan identitas original**.

Prioritas tertinggi: **mekanika fisika kendaraan**. Urutan kerja: berat & suspensi → traksi/grip permukaan → momentum, drift, recovery → respons terhadap medan/lereng → interaksi arena. Detail teknis di §8; fisika tidak dikorbankan demi combat atau polish.

| Fitur | Sumber referensi |
|---|---|
| Vehicle physics, suspension system, destructible environment, interactive arena, vehicle upgrade | Vigilante 8 |
| Combat mechanics, match pacing | Twisted Metal |
| Character identity | Keduanya |
| Mobile controls | Desain baru (§11.1) |
| Multiplayer | Desain baru; tetap di luar MVP (§2.2, §17 expansion) |

Pekerjaan turunan (TODO, gate: porsi ini tidak boleh menambah scope MVP):

- [ ] **(prioritas 1)** Terjemahkan pilar Vigilante 8 (berat, traksi, suspensi, momentum, medan) menjadi parameter handling pada M1.04–M1.05; gate utamanya rasa berkendara di perangkat fisik, jangan mengejar realisme balap.
- [ ] Tambahkan respons permukaan/lereng dan body roll/weight transfer yang terasa ke §8.2–8.3; cek biaya CPU per wheel di M1.04.
- [ ] Pertahankan interaksi arena dan destruction sebagai pembeda utama pada M4.01–M4.02.
- [ ] Pakai Twisted Metal hanya sebagai acuan pacing/responsivitas combat pada M2.02–M2.04 dan tuning M4.04; jangan menyalin karakter, nama, arena, atau special attack.
- [ ] Catat rasio 60/25/15 dan hasil tuning di `docs/design/` atau ADR setelah playtest; bila bertentangan dengan pilar §1.2, pilar yang menang sampai ada revisi owner.
- [ ] Salvage/upgrade, hover/amphibious, dan multiplayer tetap di expansion P2 (§2.1) atau setelah approval owner.

## 2. Scope, priorities and assumptions

### 2.1 Milestone scope

| Fitur | Prototype P0 | MVP P1 | Expansion P2 |
|---|---|---|---|
| Arena | 1 graybox 250–350 m | 1 original arena, hingga sekitar 500 m bila lolos budget | 3+ arena |
| Kendaraan | 1 chassis | 3 kendaraan | 8+ |
| Total kendaraan aktif | 1 player + 1 bot | 1 player + 3 bot | 6–8 total bila profiling lolos |
| Weapon | 1 basic machine gun | 6 weapon types termasuk basic (1 basic + 5 pickup) | Weapon combo / advanced variants |
| Special | 1 sederhana | 1 per kendaraan | Advanced / combo abilities |
| Destruction | 1 breakable prop | 3 kelas props + 1 scripted event | Larger structures / arena changes |
| Modes | Sandbox | Deathmatch offline | Survival, challenge, campaign |
| Movement | Drive, reverse, jump via ramps | Drift, recovery, airborne handling | Hover / amphibious / terrain modes |
| Progression | Tidak ada | Unlock lokal sederhana, post-match results | Salvage, upgrades, quest |
| Network | Tidak ada | Tidak ada | Multiplayer spike; separate project gate |
| Input | Touch basic | Touch, adjustable layout | Advanced touch remapping; mobile gamepad optional only after approval |
| UI | Debug HUD | Menus, HUD, settings, results | Garage, collection, tutorials expanded |

P1 bukan komitmen jumlah final; apabila frame budget gagal, turunkan debris, AI count, arena complexity atau visual fidelity sebelum menambah fitur.

### 2.2 Out of scope MVP

PC standalone, browser/WebGL, console, general-purpose multi-platform framework di luar Android/iOS, online multiplayer, matchmaking, backend accounts, payments, ads, analytics SDK, IAP, live service, cloud saves, LLM/NPC generative dialogue, soft-body deformation, fully destructible terrain, procedural city, large open world, licensed car replicas, copied reference assets, full vehicle transformation and a multi-map campaign.

### 2.3 Owner approval gates

Android dan iOS saja adalah constraint dari owner; jangan membuka target platform lain sebagai fallback. Owner menentukan art direction final, nama game, target negara/usia, monetisasi, release channel, budget aset, jumlah konten dan kapan multiplayer dimulai. Agent boleh memakai default teknis reversible dan mencatatnya di ADR; jangan membeli aset atau mempublikasikan build tanpa approval.

## 3. Hardware and workstation (development only)

### 3.1 Development PC (estimasi praktis, bukan syarat resmi)

| Part | Minimum praktis | Recommended | Ideal / heavy assets |
|---|---|---|---|
| CPU | Ryzen 5 3600 / 6 core | Ryzen 7 5700X atau 7700 / 8 core | Ryzen 9 9900X atau setara |
| GPU | GTX 1660 Super 6 GB | RTX 3060 12 GB | RTX 5070 Ti 16 GB atau setara |
| RAM | 16 GB | 32 GB | 64 GB |
| Storage | SSD 512 GB | NVMe 1 TB | NVMe 2 TB |
| OS | Windows 11 yang kompatibel | Windows 11 | Windows 11 |
| PSU | Sesuai sistem dan vendor | 650 W quality untuk konfigurasi RTX 3060 umum | Sesuai kebutuhan sistem; bukan angka wajib |

RTX 3060 12 GB yang sebelumnya tersedia pada owner memadai sebagai baseline workstation. Tidak perlu mengganti GPU sebelum profiling membuktikan bottleneck. CPU/RAM owner aktual belum diketahui. Prioritaskan kapasitas RAM, SSD dan cooling bila perlu. Model cloud untuk agent tidak membutuhkan GPU inference lokal. Jangan menjalankan LLM atau asset generator lokal bersamaan dengan profiling game bila mengganggu hasil.

### 3.2 Android device matrix (iOS matrix below)

| Tier | Contoh kelas SoC (indikatif) | RAM | Target | Render scale awal |
|---|---|---:|---|---|
| Low | Snapdragon 680 / setara | 4 GB | 30 FPS | 0.65–0.75 |
| Mid | Snapdragon 778G / setara | 6 GB | 30 FPS, mode 60 opsional | 0.8–0.9 |
| High | Snapdragon 8 Gen 2 / setara | 8 GB+ | 60 FPS | 0.9–1.0 |

Wajib uji minimal tiga device fisik, mencakup Adreno dan Mali bila memungkinkan. Sisakan kapasitas penyimpanan dan uji RAM pressure. Emulator membantu smoke tests, tetapi tidak menggantikan GPU, touch, thermal dan battery profiling di hardware asli. Catat model, OS, driver, refresh rate, RAM, temperatur sekitar, versi build dan quality tier. Jangan menjanjikan chipset tertentu kompatibel sebelum diuji.

### 3.3 iOS/iPadOS device matrix (proposed, not benchmarked)

| Tier | Representative physical device | Target |
|---|---|---|
| Low | iPhone 11 (A13, 4 GB) / iPhone SE 2 (A13, 3 GB) as stress test | 30 FPS, Low |
| Mid | iPhone 13 (A15) | Sustained 30 FPS; qualify 60 separately |
| High | iPhone 15 Pro (A17 Pro) or newer | 60 FPS if sustained |
| Tablet | iPad 10th generation or newer representative | 30/60 FPS according to device profile; safe-area/layout validation |

Proposed minimum iOS/iPadOS 16; confirm Unity 6.7 patch support, Apple SDK requirements and actual target audience before locking. iPhone 11 is the baseline performance device; SE 2 is an additional memory/small-screen stress case, not a guaranteed support commitment. iPad distribution only after tablet QA; if owner chooses iPhone-only store configuration, verify actual compatibility behavior rather than assume all iPads excluded. Test at least a baseline and a newer iPhone physically; add an iPad if listed as universal. Simulator is not evidence of Metal GPU, thermal, memory, haptics or real touch performance.

### 3.4 Mac build workstation / runner (development only)

RTX 3060 Windows workstation remains useful for Unity authoring, Blender and Android builds. Final iOS compilation, signing, archive and physical-device debugging need a macOS/Xcode environment, local or authorized hosted Mac. Suggested Apple Silicon Mac mini with 16 GB RAM / 512 GB SSD minimum practical, 24–32 GB RAM and 1 TB SSD preferable for frequent Unity work; existing compatible Mac is enough to start. Verify supported macOS/Xcode/Unity combination before purchase. Do not purchase hardware without owner approval. A hosted Mac can handle CI/signing, but arrange physical iPhone access for development and performance profiling. Android and iOS share repository, content, engine version and gameplay; no separate game fork. Keep separate build outputs and platform-specific caches.

## 4. Toolchain and project bootstrap

### 4.1 Unity setup

- Install Unity Hub, Unity 6.7 LTS patch stabil, Android Build Support, Android SDK & NDK Tools, OpenJDK dan iOS Build Support dari Hub pada host yang didukung. Dokumentasi 6.7 mencantumkan SDK Android 16/API 36, NDK r27c dan JDK 17; gunakan versi yang benar-benar dipaketkan editor terpilih.
- Buat Universal 3D project. Gunakan satu URP asset baseline dan quality assets low/medium/high.
- Pin `ProjectSettings/ProjectVersion.txt`, `Packages/manifest.json` dan `Packages/packages-lock.json`.
- Version control metadata: Visible Meta Files dan Force Text untuk aset yang mendukungnya. Jangan edit serialized scene/prefab YAML secara manual jika editor automation lebih aman.
- Pasang Git, Git LFS, Blender, IDE C#, Android platform tools (`adb`), Unity Profiler dan Memory Profiler yang kompatibel.
- Jalankan empty scene di Editor, buat development APK, install pada Android fisik, periksa input, log dan lifecycle. Export Xcode project, build/sign/install pada iPhone fisik dari Mac dan ulangi smoke test. Jangan menandai M0 lulus sampai kedua platform terverifikasi.

### 4.1a iOS setup and compatibility spike

- Install Unity iOS Build Support and compatible Xcode on authorized macOS host; initialize command line tools and check `xcodebuild -version`, SDK list, device pairing and free storage. Verify exact Unity patch/Xcode compatibility, including IL2CPP toolchain and any native plugin. Use Xcode 27 + iOS 27 SDK if validated; see section 15 for submission policy.
- Configure temporary bundle ID and signing team for local development (no production secrets in repo). Enable Developer Mode and trust/pair physical iPhone as required. Generate Xcode project from Unity, build and install through Xcode, capture log and initial Metal profile. Use Apple Developer Program membership for TestFlight/App Store distribution; free local signing has limitations and does not substitute for distribution signing.
- One project with Android and iOS build profiles; use target-specific PlayerSettings, texture overrides and shader variants only where necessary. No desktop or web game profiles. Keep shared scenes, prefabs and ScriptableObjects; no platform duplication. Conditional compilation only in platform adapters/editor build tools, not combat rules. Verify ARM64 IL2CPP and AOT behavior on both. Do not introduce CocoaPods/SPM/native packages unless required and reviewed.

### 4.2 Packages (validate compatibility first)

| Capability | Package / approach | Decision |
|---|---|---|
| Rendering | Universal Render Pipeline | Required |
| Input | Input System | Required |
| Camera | Cinemachine | Recommended, validate version |
| Test | Unity Test Framework | Required |
| Profiling | Memory Profiler | Recommended |
| Road/waypoint tooling | Splines | Optional; jangan jika graph sederhana cukup |
| Navigation | AI Navigation | Optional for path hints; kendaraan tidak menggunakan NavMeshAgent untuk menggerakkan Rigidbody |
| Content streaming | Addressables | Defer unless build/content pressure justifies |
| VFX | Particle System | Default mobile; VFX Graph hanya bila device support dan benchmark baik |
| Audio | Unity AudioMixer | Default |
| Multiplayer | Netcode for GameObjects or alternative | Deferred; benchmark before adoption |
| Thermal | Adaptive Performance / Android thermal APIs / iOS ProcessInfo thermalState | Optional spike, verify provider support |
| UI | uGUI + TextMeshPro atau UI Toolkit setelah spike | Baseline uGUI untuk touch/game HUD |

Hindari ECS/DOTS, custom engine, dependency injection framework berat, dan banyak package sebelum ada kebutuhan terukur. Jangan mengimpor package dengan lisensi yang belum ditinjau.

### 4.3 Repository layout

```text
road-combat/
  AGENTS.md
  plan.md
  README.md
  ThirdPartyNotices.md
  docs/
    adr/
    design/
    performance/
    playtests/
    QA/
  Assets/
    _Game/
      Art/{Vehicles,Arenas,Props,Materials,Textures,VFX,UI}/
      Audio/{SFX,Music,Mixers}/
      Content/{Vehicles,Weapons,Abilities,Arenas,Quality}/
      Prefabs/{Vehicles,Combat,World,UI}/
      Scenes/{Bootstrap,MainMenu,Garage,Arena_01,Dev}/
      Scripts/
        Core/
        Input/
        Vehicles/
        Combat/
        AI/
        Arena/
        Match/
        Progression/
        Persistence/
        UI/
        Audio/
        VFX/
        Performance/
        Platform/
      Editor/{Build,Validation,ContentTools}/
      Tests/{EditMode,PlayMode}/
  Packages/
  ProjectSettings/
  scripts/
```

Gunakan folder fisik sesuai kebutuhan; tidak perlu membuat puluhan folder kosong. Git ignore `Library/`, `Temp/`, `Obj/`, `Logs/`, build output, IDE caches, local settings, keystore, provisioning profiles, signing certificates/private keys, generated Xcode projects, dan secrets. Git LFS untuk source art besar, audio besar dan binary assets sesuai kebijakan repo. Commit `.meta` bersama aset; hindari GUID churn. Jangan commit APK/AAB/IPA atau xcarchive besar kecuali melalui artifact storage yang disepakati.

## 5. AI-agent development operating model

### 5.1 Integration

Gunakan official Unity agent plugin: https://github.com/Unity-Technologies/unity-agent-plugin . Plugin resmi menggabungkan Unity CLI, skills dan MCP. CLI menyediakan jalur integrasi editor dan menggantikan MCP lama dalam paket AI Assistant. Ikuti instruksi README yang sesuai client dan versi; jangan menebak command install. Verifikasi agent dapat membaca project, scene hierarchy, console dan menjalankan tindakan editor yang didukung. Bila MCP tidak mendukung operasi tertentu, buat C# Editor tool yang idempotent atau gunakan Unity batchmode; jangan mengklaim operasi berhasil tanpa bukti.

```mermaid
flowchart TD
  O[Owner / Game Designer] --> A[Codex / Claude Code]
  A --> G[Git + scoped file edits]
  A --> M[Unity CLI / MCP]
  M --> U[Unity Editor]
  G --> U
  U --> T[EditMode / PlayMode tests]
  U --> B[Android APK / AAB]
  U --> I[iOS Xcode export / archive]
  B --> D[Android device / adb]
  I --> J[iPhone / Xcode]
  J --> E
  T --> E[Logs / metrics / screenshots]
  D --> E
  E --> A
  A --> R[Diff and evidence for owner]
```

### 5.2 Agent task loop

1. Read `AGENTS.md`, this plan, relevant ADR and existing code; inspect Git status.
2. Select one issue with measurable acceptance criteria, dependencies and explicit scope.
3. Establish baseline (compile, test, screenshot or performance capture as applicable).
4. Implement minimal coherent change; use Editor API to create assets and wire dependencies where feasible.
5. Compile; run relevant EditMode/PlayMode tests; inspect Console and actual play session.
6. For mobile-sensitive tasks, build/install on available physical device and collect evidence; if none, mark device validation pending.
7. Review diff, asset metadata, performance and regression risk. Keep unrelated changes untouched.
8. Report outcome, changed files, commands actually run, result, known limits, and next task. Commit only if repo workflow authorizes it.

### 5.3 Agent permissions

Allowed: scoped project reads/writes, local tests, compile, editor automation, debug APK and iOS development build creation and installation to explicitly authorized test device. Ask approval for destructive operations, bulk asset imports, external paid APIs, publishing, credentials, production signing, license acceptance, deleting owner work, or purchases. Never expose secrets; use environment/secret manager. Never reset dirty owner changes or force push. Never disable tests or weaken acceptance criteria merely to pass. Avoid parallel agents writing the same scene, prefab or project settings.

### 5.4 Suggested AGENTS.md rules

```markdown
# Agent instructions
- Android and iOS only; no standalone PC, WebGL or console builds; offline single-player; Unity URP; C# code-first.
- Read plan.md and relevant ADRs before editing.
- Use Unity tools to inspect scene/console and verify changes when available.
- Use small, testable changes; do not touch unrelated files.
- Do not invent APIs, package versions, test results or performance numbers.
- Preserve .meta GUIDs. Use editor tools for prefab/scene edits when practical.
- Keep gameplay independent of backend, cloud AI, rendering and UI.
- No per-frame managed allocation in hot gameplay loops after warmup unless measured and justified.
- No new runtime dependency without reason and compatibility/license review.
- Respect mobile frame/memory budgets; profile on physical devices.
- Report failed commands and pending manual checks explicitly.
- Never publish, buy assets, reveal secrets, or perform destructive Git actions without approval.
```

### 5.5 Definition of done per task

Compile succeeds, relevant tests pass, no new unexplained error logs, assets and GUIDs valid, code reviewed, acceptance criteria demonstrated, device verification done when applicable or explicitly pending, and documentation updated for architectural changes. Agent output is not proof unless logs or observed results support it.

## 6. Game design specification

### 6.1 Core loop

```mermaid
flowchart LR
  A[Select vehicle] --> B[Enter arena]
  B --> C[Drive and collect weapons]
  C --> D[Engage opponents]
  D --> E{Still active?}
  E -->|Yes| C
  E -->|Match ended| F[Results and rewards]
  F --> G[Unlock / select next challenge]
  G --> A
```

Match length initial 3–5 minutes, configurable. MVP default: deathmatch score by eliminations; respawn after 3 seconds, with short spawn protection that ends on attack; tie-break rule score then fewer deaths, otherwise draw. Tune via playtest. Training sandbox uses unlimited retries. All rules are data-driven, not hard-coded to one map.

### 6.2 Example original vehicle roster

Semua kendaraan adalah hasil salvage/scrap-built (las, pelat bekas, roll bar); flavor di bawah hanya presentasi, ID dan mekanik tetap.

| ID | Archetype | Traits | Special (original concept) |
|---|---|---|---|
| V01 | Roadster | Agile, light, moderate speed, lower health; stripped-down salvaged coupe | Pulse Dash: short controlled acceleration with cooldown |
| V02 | Utility truck | Heavy, stable, high durability, wide turn; welded-plate utility truck | Impact Guard: temporary frontal damage reduction |
| V03 | Rally wagon | Balanced, good off-road grip; scrap-built rally wagon | Traction Surge: temporary grip and acceleration boost |

Prototype tuning ranges (illustrative): mass 900–1800 kg, speed 80–120 km/h, HP 90–150, turning radius 5–12 m depending on speed. Real values only after testing. Different mass must affect handling without making lightweight vehicles unplayable. All ability names temporary, subject to IP clearance.

### 6.3 Combat design

| ID | Weapon | Behavior | Balancing knobs |
|---|---|---|---|
| W00 | Machine gun (basic) | Low damage hitscan, infinite ammo, always mounted on every vehicle, never a pickup | Fire interval, spread, range, heat optional |
| W01 | Pulse projectile | Visible straight-moving arcade projectile | Speed, ammo, damage, lifetime |
| W02 | Guided orb | Soft lock and limited steering projectile | Turn rate, lock cone, range, damage |
| W03 | Ground shock | Area effect at a selected location or nearby radius | Radius, telegraph, cooldown, falloff |
| W04 | Scatter burst | Short-range multi-pellet attack | Cone, pellet count, spread, ammo |
| W05 | Proximity mine | Deployed stationary trap, arms after delay, triggers on approaching enemy vehicle | Arm delay, trigger radius, damage, lifetime, active world cap |

Game weapons are fictional abstract arcade mechanics, not realistic weapon simulations. Use configurable damage/ammo/cooldown. In MVP free-for-all, all other vehicles are opponents; self-damage only if explicitly enabled for a weapon. Every hit has source, team, weapon ID, damage type, contact point, impulse and simulation tick. Separate damage calculation from effect rendering.

Pickup flow: detect eligible vehicle; add ammo or replace according to selected loadout rules; play feedback; disable object; respawn after configurable delay using the randomized placement in §6.3.1. Duplicate pickups refill to cap. The machine gun (W00) is always mounted and is never placed as a pickup. Vehicle special ability has independent cooldown and is a separate system from pickup weapons — keep the two names apart in code and docs. Default loadout 1 basic + 1 pickup slot + 1 special ability; additional slots optional after touch usability test.

### 6.3.1 Weapon pickup placement (randomized per match)

Pickups are placed by an algorithm, not fixed authoring, so players cannot learn a static layout.

- **Candidate slot pool:** arena data holds a validated slot pool (`pickupSlots`) — points with verified ground, clearance, reachability and no overlap with obstacle geometry. Generated at authoring time by the arena tool (grid sample + validation) or authored by hand; runtime never spawns a pickup outside this pool. Raw random coordinates are rejected: they land in geometry or unreachable spots.
- **Selection at match start:** pick `activePickupCount` slots from the pool with weighted random without replacement (weights in `ArenaDefinition`, default equal). Constraints: min spacing 25 m between active slots, min 30 m from any vehicle spawn, and at least one slot within 40 m of the arena center so there is always a contested pickup.
- **Type assignment:** each active slot draws a pickup weapon type (W01–W05) from a weighted table. W00 is never assigned. Avoid repeating the same type on adjacent active slots while an alternative type exists.
- **Respawn migration:** when a pickup is collected, do not blindly restore the same slot and type. After the respawn delay, re-run selection among currently free slots and reroll the type; the same slot/type pair must not repeat twice in a row if an alternative exists. A slow pickup therefore cannot be camped for the same weapon.
- **Determinism and tests:** one RNG stream seeded from the match seed, sub-stream for placements. Same seed reproduces the same layout; seed is recorded in match logs/results. Bots query the active pickup registry only, never hardcoded positions.
- **Fallback:** if constraints cannot be satisfied for `activePickupCount`, relax min spacing first, then fall back to pool order. Never emit an invalid slot or fewer pickups than a fixed minimum.

### 6.4 Arena design

Original prototype arena: wasteland desert highway / scrapyard — cracked highway with guardrails, abandoned gas station and scrapyard, sandstone mesas — with central objective-like pickup, perimeter loop, alternate routes, ramps, cover, breakable props and recovery zones. Avoid copying reference maps. MVP size initially 250–350 m square; expand toward 500 m only if encounter density and device budgets justify it. Ensure meaningful combat encounter every 10–20 seconds on average (tuning target). No long dead ends unless reward; clear silhouettes and navigation cues.

Arena contains spawn points, weapon nodes, health nodes (optional), waypoints and links, obstacle tags, off-road zones, bounds, out-of-bounds recovery and authored environmental event trigger. Each spawn validates ground, clearance and distance/visibility from threats. Maintain safe fallback spawn.

### 6.5 Destruction tiers

- Tier 0: visual only (decals, sparks, small dust) — no gameplay collision change.
- Tier 1: breakable prop — intact collider swaps to simplified broken state; pooled fragments with lifetime.
- Tier 2: scripted structure — health threshold triggers authored state and collider/nav graph update; use a few major pieces, not arbitrary fracture.
- Tier 3: large dynamic destruction / deformation deferred.

Debris is cosmetic unless explicitly designated; use separate collision layer, disable collision or sleep/return to pool. Keep gameplay-authoritative collider transitions deterministic enough for local testing. Update route availability only when navigable geometry changes.

### 6.5.1 Vehicle damage presentation

Vehicle health drives visible damage: the lower the health, the more wrecked the car looks and the more it smokes. Presentation only — it never changes handling, damage taken or match rules.

| Stage | Health ratio | Visual |
|---|---|---|
| Intact | > 0.75 | Clean body (light rust/grime allowed), no smoke |
| Damaged | 0.75–0.50 | Scuffs, chipped paint and darkened panels, first thin smoke wisps |
| Wrecked | 0.50–0.25 | Heavier body tint, loose scrap panels/trim hanging or falling off, steady engine smoke, occasional sparks |
| Critical | < 0.25 | Thick dark smoke, flame at the engine, HUD low-health warning and audio cue |

- One pure function maps health ratio to stage (`DamageStage.FromHealth`), unit tested at each threshold boundary. Presentation reacts to the health-change event and caches the stage; no per-frame polling allocation.
- Effects are per-vehicle and pooled: one smoke system and one flame toggle per vehicle, rate/colour switched by stage, disabled at Intact. Never instantiate a particle system per hit.
- Body tint uses `MaterialPropertyBlock` or a pre-authored damage mask, so no material instances are cloned at runtime.
- No mesh deformation and no decal spam: the wrecked look comes from staged tint plus smoke, matching the tier 0 / tier 3 exclusions in §6.5.
- Quality profiles may lower smoke rate and particle count; they never change the stage, health or combat behaviour.
- Respawn and pool reset return the vehicle to Intact and clear residual smoke, fire and tint.

### 6.6 Progression

P1 rewards local vehicle unlocks or cosmetic progression through match completion. Basic selection unlocked by default. No currency economy or monetization dependency. Store progression version, unlocked IDs and basic statistics locally. Salvage system in P2: collect or earn original components; validate upgrade stat bounds and avoid dominant power creep. No grind or paid advantages without owner review.

## 7. Software architecture

### 7.1 Module relationships

```mermaid
flowchart TD
  Bootstrap --> Match
  Bootstrap --> Persistence
  Bootstrap --> Platform
  Match --> Vehicle
  Match --> Arena
  Match --> AI
  Input --> Vehicle
  Input --> Combat
  AI --> Vehicle
  AI --> Combat
  Vehicle --> Damage
  Combat --> Damage
  Arena --> Damage
  Damage --> Match
  Damage --> Presentation
  Match --> Presentation
  Arena --> Presentation
  Match --> Progression
  Progression --> Persistence
  Platform --> Quality
  Quality --> Presentation
```

The diagram shows runtime interaction, not assembly dependency direction; use narrow contracts or event notifications to avoid compile-time cycles. Match owns match rules, not physics implementation. Presentation observes gameplay; it does not modify authoritative damage or score directly.

### 7.2 Module contracts

| Module | Responsibilities | Key candidates |
|---|---|---|
| Core | IDs, time contracts, common value types, event contracts | EntityId, TickContext, GameEvent |
| Input | Normalize touch, bots; optional editor-only debug input | IDriverInput, VehicleInputFrame |
| Vehicles | Rigidbody handling, suspension, surface grip, recovery | VehicleMotor, SuspensionSolver, SurfaceProfile |
| Combat | Equip, fire, cooldown, targeting, projectiles, damage rules | WeaponController, TargetingService, DamageResolver |
| AI | Sensing, target scoring, navigation, action selection | BotBrain, RoutePlanner, DrivingController |
| Arena | Spawn graph, pickups, hazard/structure state, bounds | ArenaRuntime, SpawnSelector, DestructibleProp |
| Match | State machine, scoreboard, spawn lifecycle, result | MatchDirector, MatchRules, Scoreboard |
| Progression | Unlock rules and post-match reward | ProgressionService |
| Persistence | Versioned settings and local save | SaveRepository, SaveMigrator |
| Presentation | HUD, camera, animation, audio, VFX | HudPresenter, CameraRig, AudioRouter |
| Performance | Quality policy, counters, adaptive limits | QualityController, PerformanceSampler |
| Platform | Pause/resume, safe area, Android/iOS device services | LifecycleAdapter, DeviceCapabilities |

Use ScriptableObjects for read-only authoring data, immutable IDs, runtime state stored separately. Use explicit composition at Bootstrap/scene installer rather than pervasive service locator or singleton. Keep domain rules in plain C# when practical; MonoBehaviour adapters for engine calls. Start with a handful of asmdefs (Core, Gameplay, Presentation, Platform, Editor, Tests) and split when compile-time dependencies warrant. Editor-only code never referenced by runtime assemblies.

Platform boundary: define small interfaces for lifecycle, haptics, thermal state, memory warning and device capability queries. Shared fallback implementations must remain functional without native plugins. Android and iOS adapters normalize signals (not raw severity values), with native calls guarded by platform symbols and availability checks. Keep platform APIs outside gameplay assemblies. Test fake adapters in EditMode; use device tests for real OS interactions. Never use operating-system identity as a substitute for measured performance.

### 7.3 Data definitions

| Asset | Fields (initial) |
|---|---|
| VehicleDefinition | id, displayNameKey, prefab (built by the §12.3.1 vehicle importer, not hand-assembled per model), handlingProfile ref (§8.7), maxHealth, damageStageThresholds, abilityId |
| VehicleHandlingProfile | mass & inertia scale, COM offset, top/reverse speed, engine/accel curve, brake force, steering (max lock, speed-steer curve, ramp rates), lateral grip front/rear, slip curve, drift params, suspension (stiffness, bump/rebound damping, travel, bump stop), anti-roll, air control & gravity multiplier, landing params, optional damage-to-handling modifiers (§8.7) |
| WeaponDefinition | id, type, ammoCap, fireInterval, damage, speed, lifetime, range, spread, lockCone, VFX/SFX refs |
| AbilityDefinition | id, duration, cooldown, effect type, magnitude, activation constraints, feedback |
| ArenaDefinition | id, scene reference, bounds, spawn groups, pickup slot pool, placement weights and limits, match defaults |
| SurfaceProfile | id, longitudinal/lateral grip, rolling drag, effect/audio refs |
| QualityProfile | targetFPS, renderScale, shadows, particle/debris caps, LOD bias, audio voice cap |
| MatchRules | duration, score limit, respawn delay, spawn protection, victory/tie policy |
| SaveData | schemaVersion, unlock IDs, stats, settings, completed match IDs for idempotent rewards |

Validate stable unique IDs, positive ranges, non-null required refs, no illegal scene refs, collider layers and pooled prefab reset contract. Create Editor validator callable manually and CI. Do not serialize direct instance references into persistent saves.

### 7.4 Suggested C# contracts (design sketch, not compiled code)

```csharp
public readonly struct VehicleInputFrame
{
    public readonly float Steer;      // -1..1
    public readonly float Throttle;   // -1..1
    public readonly float Brake;      // 0..1
    public readonly bool FireHeld;
    public readonly bool SpecialPressed;
    public readonly bool RecoverPressed;
    // Constructor omitted in this design sketch.
}
public interface IDriverInput
{
    VehicleInputFrame Sample();
}
public interface IDamageable
{
    void ApplyDamage(in DamageRequest request);
}
```

Implement edge-trigger buffering so input press in Update is not lost between FixedUpdate ticks or consumed more than once. Player and bot produce same normalized intent. Physics applies in FixedUpdate; visuals interpolate in render update. Use explicit pause handling. Do not require deterministic cross-platform physics; replay/debug records input and key state but exact replay is not guaranteed.

### 7.5 Runtime state machine

`Bootstrap -> MainMenu -> VehicleSelect -> Loading -> Countdown -> Playing -> Ending -> Results -> MainMenu/Retry`.

Pause is an overlay/substate only where valid. On mobile interruption, clear input, pause match and audio, save durable progression/settings safely, and display resume overlay. Match restart destroys or returns all runtime objects to pools; reset static state where domain reload is disabled. No state transition twice due to UI repeated tap.

## 8. Vehicle physics design

Prioritas #1 produk (lihat §1.4). Gate: rasa berat, suspensi, traksi, momentum, drift dan respons medan harus terasa di perangkat fisik sebelum combat dituning.

### 8.1 Spike: WheelCollider vs custom raycast

Implement one graybox vehicle using both approaches in isolated scenes. Measure stability, CPU cost, slope, uneven ground, drift, collision, airborne landing, handling feel and code complexity on physical device. Baseline preference custom raycast for arcade flexibility; choose WheelCollider if it achieves feel with less risk and better performance. Record ADR before committing.

### 8.2 Raycast architecture

Use a single main Rigidbody with simple compound colliders, four suspension probes, visual wheels separate. Cast along suspension direction; compute compression from rest length and hit distance, spring and damping forces at wheel contact; cap forces and avoid pulling ground. Use local contact basis to compute longitudinal and lateral velocity and friction-limited drive/steer/brake forces. Respect slope/contact normals and configure surface grip. Add modest anti-roll and speed-dependent steering; tune center of mass and inertia. Avoid forcing transform positions each frame. Manage wheel lift and body collision; test suspension at variable timestep and FPS.

Starting model for each grounded wheel: `F_spring = max(0, k*x - c*v_extension)` using consistent sign convention; clamp total normal load. Lateral force opposes lateral contact velocity with bounded grip; drive/brake force uses contact longitudinal axis; limit combined traction. Values are tuning parameters, not physically exact tire simulation. Avoid unsafe NaN/divide-by-zero and normalize vectors safely.

### 8.3 Handling states

- Grounded: acceleration, braking, reversing, speed-dependent steering.
- Drift: reduced lateral grip when intentional input/conditions qualify, recover smoothly.
- Airborne: limited angular torque and camera stabilization; no artificial full control; jump/landing detail in §8.6.
- Upside-down/stuck: show recover button after configurable time; reset at validated safe surface/position; add cooldown; avoid abuse during combat.
- Disabled: cut drive/fire, play feedback, hand control to match lifecycle.
- Future transformed locomotion: `ILocomotionMode` adapter for ground/hover/amphibious; preserve shared combat and health. Defer until ground control stable.

### 8.4 Physics budget

Start with `fixedDeltaTime = 1/30 s` as mobile experiment, compare to 50/60 Hz if suspension/contacts unstable. 30 Hz is not guaranteed sufficient for high-speed collisions; use interpolation and selective continuous collision detection for critical bodies, ray/sphere sweep fast projectiles, cap max speed and avoid excessive catch-up. Layer matrix isolates gameplay collisions, pickup triggers, projectiles, visual debris and sensors. Keep Rigidbody solver settings conservative and profile; use simple colliders for dynamic vehicles, avoid dynamic non-convex mesh colliders.

### 8.5 Acceptance tests

Vehicle drives forward/reverse, steers at low/high speed, brakes predictably, crosses slopes/bumps, drifts and regains grip, jumps and lands without persistent NaN or runaway force, recovers safely, responds to touch and bot inputs consistently (editor debug input is not a shipped control). Run repeated lap/recovery scenarios, capture video and device profiler traces. Owner playtest approves feel before Combat milestone proceeds.

### 8.6 Airborne and landing feel

Spec only; the M1.04 spike has hard-coded airborne/landing fields, this pass closes in M1.07 (see §17). All values below are initial/illustrative, not measured.

- **Weight in the air:** no floaty jumps. Airborne gravity multiplier (initial illustrative 1.3–2.0×) plus optional fall-speed clamp/downforce so the car comes down with weight. Take-off from a ramp lip is consistent: damp suspension extension at the lip so the car does not randomly nose-dive, kick or pop; preserve horizontal velocity and heading.
- **Air control:** limited pitch/roll assist only, strength per vehicle profile (§8.7); no full yaw or drive authority in air; upright assist recovers without snapping.
- **Landing:** progressive suspension compression with a hard bump stop that engages before the body collider can touch the ground; asymmetric damping (firmer bump, softer rebound) to prevent pogo/endless bounce; brief touchdown grip dip (or short reduced lateral grip window) that recovers quickly; landing impulse distributed across contacting wheels so one-side/slope landings do not flip the car; body squash and visual suspension travel; horizontal momentum preserved (no sticky stop or artificial brake on touchdown); flat landings settle upright without flipping.
- **Presentation:** camera landing dip/shake scaled by impact, respecting reduce-shake (§11.1); dust/spark VFX at contact per surface; landing thud SFX scaled by vertical speed (pooled, §12.4); haptic landing event via §11.5 (lowest-priority trigger); wheel visual travel matches suspension compression.
- **Telemetry/debug:** debug HUD shows airtime, peak fall speed and landing impulse per wheel and total; editor gizmos draw suspension ray, rest/compressed length, contact point and bump-stop engagement. Debug-only, excluded from shipped HUD.
- **Acceptance:** PlayMode scenario tests for ramp jump straight, ramp jump angled, one-side/off-center landing, drop from height H (illustrative 2–6 m) and landing on a slope assert: settles upright within settle time, no bounce beyond configured cycles (illustrative 1–2 rebounds), no NaN or runaway force, safe recovery if it settles wrong. Record device capture; owner physical-device playtest approves feel before M1.07 closes.

### 8.7 Per-vehicle handling profiles

Spec only (M1.08). Handling is data-driven; MonoBehaviours read the profile and hold no hard-coded tuning values.

- **Asset:** `VehicleHandlingProfile` ScriptableObject referenced by `VehicleDefinition` (§7.3). Covers mass & inertia scale, COM offset, top/reverse speed, engine/accel curve, brake force, steering (max lock, speed-steer curve, ramp rates), lateral grip front/rear, slip curve, drift params, suspension (stiffness, bump/rebound damping, travel, bump stop), anti-roll, air control & gravity multiplier, landing params, and optional damage-to-handling modifiers.
- **Model coupling:** the profile owns suspension travel and every handling/speed value. Geometry that used to be hard-coded per model (wheel radius, rest ride height, mount points, arch clamp) is derived by the §12.3.1 import pipeline from the model sidecar; no tuning value may live in a scene builder or MonoBehaviour.
- **Tyre relaxation (round 12, standard for all raycast vehicles):** every raycast vehicle keeps per-wheel persistent lateral and longitudinal tyre force memory and moves it toward the slip/grip-limited target at a contact-speed relaxation rate, `alpha = clamp01((|v_contact| + relaxationMinSpeed) * dt / relaxationLength)`; each handling profile exposes `useTyreRelaxation`, `lateralRelaxationLength`, `longitudinalRelaxationLength` and `relaxationMinSpeed` per vehicle. Acceptance tests cover parked-on-slope (inside grip stays put without jitter; steeper than grip slides smoothly) and low-speed stop-and-go jitter against the legacy instant-force baseline (`useTyreRelaxation=false`). Applies to the raycast controller (ADR-002 recommended controller); `WheelColliderVehicle` keeps PhysX tyres and is not ported.
- **Validation:** runtime-safe validation on load/apply (positive ranges, sane clamps, required curves non-null, safe fallbacks) with failures surfaced by the §7.3 editor validator and EditMode tests. Editor live-tuning in Play Mode with "save back to asset"; optional dev-only on-device tuning panel behind a development flag, stripped from release builds.
- **Vehicle character (§6.2):** V01 Roadster light/agile — low mass, quick turn-in, more sensitive to airtime; V02 Utility truck heavy/stable — high mass/momentum, pushes lighter cars in collisions, longer braking, wide turning circle, planted landings; V03 Rally wagon balanced — mid mass with stronger off-road grip. Illustrative ranges from §6.2 still apply (mass 900–1800 kg, top speed 80–120 km/h). Heavier must feel weighty without becoming sluggish; every profile stays playable with touch controls (§11.1).
- **Metrics:** measured per-profile values recorded in `docs/design/` (not estimates): 0–60 km/h time, top speed, turn radius at two speeds, braking distance, jump/landing result.
- **Acceptance:** shared handling scenario suite (§8.5 + §8.6) runs against every profile; profile validation tests pass; import visual checks pass per vehicle (§12.3.1); metrics table in `docs/design/`; owner playtest confirms the vehicles feel distinct and each is playable on touch.

## 9. AI opponent system

### 9.1 Decision architecture

No LLM in runtime. Use local Utility AI to rank DriveToPickup, Chase, Attack, Evade, Recover and Patrol. Inputs: HP, target distance/visibility, ammo, cooldown, relative velocity, route reachability, nearby hazard, stuck score. Use hysteresis, minimum action duration and deterministic tie-break to avoid rapid switching. Difficulty changes perception range, decision delay, aim noise, steering aggression and risk tolerance; avoid arbitrary damage cheats by default.

### 9.2 Navigation and steering

Author waypoint graph with directed edges, speed hints, clearance, surface, jump links and destruction-controlled edge state. A* for route planning when target/node changes or route blocked. Local steering uses look-ahead point and obstacle probes, with speed reduction before corners, reverse/retry and stuck timeout. Do not move vehicle transform using NavMeshAgent; path solver only supplies target points. Stagger bot updates to avoid synchronized spikes. Path requests have queue/budget and cached results keyed by graph revision.

### 9.3 Update cadence (initial)

| Work | Rate |
|---|---|
| Vehicle control application | Physics tick |
| Bot steering | Physics tick or cached input interpolation |
| Perception | 5–10 Hz, staggered |
| Utility decision | 3–5 Hz, staggered |
| Route replanning | On invalidation/target change, throttled |
| HUD state | Event-driven; timers 5–10 Hz where sufficient |

Use non-allocating queries with bounded buffers; handle overflow explicitly. Never scan entire scene each frame. Build simple debug overlays for current intent, target, route, utility scores and stuck timer; development build only.

### 9.4 AI acceptance

In 10 seeded test matches, bots can reach pickups, select targets, fire under valid conditions, evade obstacles, recover when stuck and complete matches without permanent lockup. Seed controls scenario/pickup randomness, not guarantee identical physics across devices. Track route failures and idle time. Owner playtest validates fairness; adjust targets and thresholds based on baseline.

## 10. Combat implementation specification

### 10.1 Runtime firing flow

1. Touch input updates intent; selected weapon and ability state are queried from runtime inventory.
2. `WeaponController` validates match state, owner health, ammo, cooldown and fire mode. Use simulation time rather than system clock. Reject firing during pause/countdown/death.
3. `TargetingService` resolves candidates from bounded overlap queries or active vehicle registry; filter by alive state, range, field of view and line of sight; preserve a selected target with hysteresis. The lock-on is for homing specials only (prototype rocket); the machine gun never auto-targets — it fires straight along the vehicle's fixed gun line (vehicle forward pitched down 1.5° about the vehicle's right axis, so it follows vehicle pitch/roll and meets ground targets) from the measured barrel-tip socket with tiny spread (owner decision, round 13, gun pitch round 13-fix).
4. Successful fire consumes ammunition exactly once, starts cooldown, emits gameplay event and creates a pooled projectile or resolves hitscan. Failed validation must not consume ammo.
5. Projectile records shooter ID and generation token, damage config snapshot, lifetime and collision mask; resolve first valid hit via sweep between positions to avoid tunneling. Ignore shooter where required. Return to pool exactly once on hit/timeout.
6. `DamageResolver` calculates shield/armor, damage falloff, invulnerability and death. Clamp health, emit event once, separate physical impulse from HP. Do not use VFX callbacks to trigger damage.
7. Presentation consumes fire/hit/death events for audio, HUD, camera impulse, particle and haptics (optional; see §11.5). No presentation callback modifies authoritative score.

### 10.2 Damage and special effects

- Collision damage optional after weapon damage works; use relative velocity/impulse threshold, capped damage and per-pair cooldown to avoid infinite contact damage. Test against static terrain and moving cars.
- Area attacks use one hit per target per attack instance; deduplicate multiple colliders; separate line-of-sight rule from damage distance; cap query results and log overflow in development.
- Implement effects with explicit source, duration, stacking policy (`Refresh`, `Replace`, `Independent` only when justified), removal on death/restart and no mutation of ScriptableObject data.
- Special ability baseline: one per vehicle, one active duration at most; show ready indicator, cooldown and clear feedback. Ability cannot bypass match state or spawn rules.
- Enemy aim uses same target validity and weapon constraints as player, but difficulty can change aim accuracy and reaction delay. No instant hits through walls.
- Pool resets Rigidbody velocity/angular velocity, damage token, owner, timer, collider state, audio and particle state. Stale coroutine/events must not affect reused object.

### 10.3 Initial tuning sheet (not final balance)

| Parameter | Starting hypothesis |
|---|---|
| Vehicle max health | 100 standard; 90 light, 150 heavy |
| Machine gun attack | 0.95 damage per shot; 0.083 s interval (12 rounds/s at 60 Hz); 35 m range; 0.8° spread; fixed forward aim pitched down 1.5° about vehicle right (config `gunPitchDegrees`); hold-to-fire with no overheat lockout (owner round 13, DPS ≈ legacy 4 dmg / 0.35 s = 11.4) |
| Pulse pickup | 18 damage; 6 ammo; 0.8 s interval |
| Guided pickup | 24 damage; 3 ammo; 1.5 s interval |
| Ground shock | 16 damage max; 3 ammo; visible area telegraph |
| Scatter | 5 pellets x 3 damage max; 5 ammo |
| Proximity mine | 30 damage; 3 ammo; 0.75 s arm delay; 3 m trigger radius; 45 s lifetime; 6 active world-wide |
| Pickup respawn | 12–20 s per slot, slot and type reselected from pool |
| Active pickup slots | 5 for a 4-vehicle match; scale with vehicle count |
| Pickup placement | 25 m min slot spacing; 30 m min from spawns; 1 slot within 40 m of center |
| Damage stages | Intact > 0.75; Damaged 0.75–0.50; Wrecked 0.50–0.25; Critical < 0.25 |
| Damage smoke budget | 1 pooled smoke system per vehicle, max 4 concurrent; rate capped by quality profile |
| Special cooldown | 15–25 s; data-driven |
| Spawn invulnerability | 2 s or until attack |

Treat all values as game tuning, not promises. Evaluate time-to-elimination, weapon pick rate, wasted shots and player perception. Change one group of variables per playtest; keep balance config under Git.

**Owner decision, round 13 (2026-12-16) — machine gun:** fixed forward aim (no auto-aim, no bending toward a lock; the gun line is vehicle forward pitched down a fixed `gunPitchDegrees` = 1.5° about the vehicle's right axis so the 1.133 m barrel tip meets 0..1.12 m ground targets at 6–30 m and the pitch follows vehicle pitch/roll; the crosshair is the truthful screen projection of the gun line's first hit, else the max-range point, from the barrel tip; shot direction and crosshair aim point share one `AimMath.GunDirection` function); hold-to-fire forever with no overheat lockout (heat is cosmetic only: barrel smoke + HUD bar); 12 rounds/s (0.083 s interval) at 0.95 damage per shot so DPS stays near the original 4 / 0.35 s; muzzle flash, tracer start and hit ray all originate at the measured minigun barrel-tip socket on the hood. The rocket special keeps its homing lock-on and its own roof socket; the HUD lock ring is the rocket's (violet, "RKT LOCK").

### 10.4 Combat acceptance

Machine gun can fire on hold continuously (60 s with no lockout), fires straight along the fixed gun line (vehicle forward pitched down 1.5° about the vehicle's right axis) from the barrel-tip socket (no auto-aim toward a locked target), hits a dummy straight ahead at 6, 15 and 30 m from the real 1.133 m muzzle height, the crosshair projects the actual gun-line aim point (first hit else max range, hidden behind camera, tinted on an enemy, on the shot line), pickup grants ammo, zero ammo falls back to machine gun without softlock, attacks cannot happen after death or pause, dead vehicle increments score once, special ability cannot be spammed, duplicate collision callbacks do not duplicate damage, pooling survives repeated use, and the rocket lock does not lock through obstacles. Pickup placement tests: same seed yields the same layout, constraints (spacing, spawn distance, center slot) hold, no slot repeats twice in a row, every active slot is reachable, and the empty-pool fallback never emits invalid slots. Damage presentation tests: stage changes exactly at its threshold, stage is presentation-only (handling and damage numbers unchanged), pool reset returns the vehicle to Intact, and smoke stays inside the quality particle cap. Verify on Android and iOS with simultaneous steering and fire. Add automated tests for cooldown, ammo cap, falloff, immunity and kill attribution.

## 11. Mobile input, camera and UX

### 11.1 Touch-only shipped gameplay

Use Input System + uGUI touch controls. Two-thumb layout: left steering (left/right buttons or virtual axis), right fire, accelerator, brake/reverse and special. Offer optional auto acceleration to reduce finger load; brake overrides auto acceleration. Weapon selector near right thumb without covering target. Recovery button contextual; pause in safe region. No desktop keyboard prompts in release. Editor debug controls may simulate input for authoring but are excluded from shipped UI and are not an alternate platform target.

| Action | Default interaction | Edge case |
|---|---|---|
| Steer | Hold left/right, smooth normalized axis | Both pressed -> neutral; release cancels |
| Accelerate | Auto optional; manual hold available | Brake overrides throttle |
| Brake / reverse | Hold brake, reverse once nearly stationary | No immediate direction flip at high speed |
| Fire | Hold basic/selected fire button | No shot if UI lost focus or match paused |
| Weapon selection | Tap slot; show ammo | Auto fallback if empty |
| Special | Tap, cooldown overlay | One activation per press |
| Recover | Contextual tap | Validate safe location, cooldown |
| Pause | Tap safe-area button / Android Back where available | Resume overlay, clear held controls |

Use independent pointer IDs, support at least 3 simultaneous touches, clear stuck input when a touch cancels, focus is lost, pause or screen rotation occurs. Prevent UI touches from leaking into gameplay. Design touch target at least 48 dp equivalent after scaling; test real screen physical size rather than only canvas reference pixels. Offer sensitivity, control layout preset, left-handed mirror, haptic toggle, auto acceleration, aim assistance toggle and optional button scale. Accessibility: color-independent health/team indicators, scalable text, reduce camera shake and flashes, separate sound levels. All settings saved locally.

### 11.2 HUD and screen flow

- Bootstrap: brief loading, local save migration, quality selection; no login or internet checks.
- Main menu: Play, Garage, Settings, optional How to Play. Android Back navigates or pauses; at root optionally confirm exit. iOS uses in-app back navigation and never programmatically exits. Avoid accidental exits.
- Vehicle selection: large cards, HP/speed/grip comparisons and ability preview; clear locked/unlocked status.
- Match HUD: health, score/time, small minimap, selected weapon/ammo, target indicator, special cooldown, touch controls, incoming damage direction. Avoid excessive text and full-screen effects.
- Pause: Resume, Restart, Settings, Quit to menu; confirmation for destructive match abandonment.
- Results: score, eliminations/deaths, rewards, Retry and Home; apply reward idempotently before presenting success.
- Loading: responsive progress indicator with real scene load state, not fake percentage. If failure, return to a safe menu with understandable error.

Use `Screen.safeArea` and anchor-based layout; test 16:9, 18:9, 20:9, tall phones, cutouts, gesture nav, Android tablets, iPhone notches/Dynamic Island, home indicator, iPad aspect ratios and system bars. Prefer landscape left/right as supported by device; preserve HUD on resize. Ensure main actions visible without scrolling during play.

### 11.3 Camera

Third-person chase camera with configurable distance, pitch, look-ahead and damping. Follow interpolated chassis target, not suspension wheel transforms. Sphere cast between target and desired position to avoid wall clipping; recover smoothly and ignore self colliders. Reduce roll and head bob. Dynamic FOV optional, modest; disable strong effects in settings. Keep vehicle and forward route readable during drifting, jumps and close combat. Camera must recover after respawn/teleport with no long interpolation across arena. Cinemachine version validated in bootstrap, use simple custom rig if dependency fails.

### 11.4 Input acceptance

On physical Android and iOS: drive + steer + fire simultaneously; no stuck input after notification shade/Control Center, home/resume, incoming call simulation, Android Back where available, edge gestures or canceled gestures. Test with two hand sizes, left/right orientations and minimum/mid-tier screen. Owner approves control feel. No feature requiring external keyboard/controller to complete core loop.

### 11.5 Dynamic impact haptics

Vibration strength follows impact severity, not a fixed buzz. Local player only; events for bots, off-screen or distant vehicles are discarded.

| Trigger | Source | Notes |
|---|---|---|
| Vehicle vs world / vehicle collision | Physics contact: relative velocity or impulse along contact normal | Ignore low-energy scrapes and suspension bumps |
| Weapon hit / explosion | Damage events from `DamageResolver` | Per-event-type multiplier |
| Hard landing after jump | Landing event (vertical speed / impulse) | Lowest priority |

- **Severity mapping:** normalize impulse or damage to 0..1 with a minimum threshold, response curve and clamp. Severity drives amplitude and duration: ~10–60 ms light, up to ~150 ms heavy. Data-driven ScriptableObject config: thresholds, curve, per-event-type multipliers, min/max amplitude and duration.
- **Rate limit and coalescing:** per-event cooldown plus a short coalescing window where the strongest event wins, so continuous scraping or multi-hit bursts do not buzz constantly. Priority: death/explosion > heavy hit > collision > landing.
- **Architecture:** gameplay emits plain impact events (data only, no platform calls); Presentation `HapticsService` maps events to `IHapticsAdapter` across the §7.2 platform boundary. Gameplay assemblies never reference platform or native APIs.
- **Adapters:** iOS native (Core Haptics / `UIImpactFeedbackGenerator` with intensity), Android native (`VibrationEffect` one-shot with amplitude where the device reports amplitude control, duration-only fallback otherwise), and a null/fallback adapter (Unity `Handheld.Vibrate()` is fixed-duration only, at best a coarse fallback). Exact native APIs, minimum OS levels and the Unity plugin/bridge approach must be verified against current Apple, Android and Unity documentation at implementation time; do not assume API names from this plan.
- **Settings and accessibility:** haptic toggle plus intensity (off/low/medium/high), saved locally (§11.1); respect OS-level haptics/vibration settings where available; never required for play; cancel pending or active feedback on pause, focus loss or scene change.
- **Performance:** no per-frame allocation; impact events processed at most once per frame; no main-thread blocking native calls.
- **Platform and privacy:** Android `VIBRATE` permission added deliberately and included in the §15.1 manifest/permission review; no new third-party plugin or dependency without license review and a `ThirdPartyNotices.md` entry.
- **Acceptance:** EditMode tests with a fake adapter cover severity mapping, threshold, cooldown/coalescing and toggle; physical-device check on an iPhone and an Android device (editor and simulator are not evidence) confirms light vs heavy impacts feel distinct and scraping does not buzz continuously; owner approves feel.

## 12. Art direction, asset pipeline, audio

### 12.1 Visual language

**Theme: rustic post-apocalyptic wasteland (owner-chosen).** Detail art di bawah masih proposed, belum dikunci owner.

- **Palette:** warm sun-bleached orange/ochre/rust untuk tanah dan batu, kontras dengan langit teal-blue. Aksen jenuh high-contrast hanya untuk pickup, indikator team/health dan telegraph bahaya, supaya readability tetap kuat di atas palette cokelat; warna kendaraan pemain harus terpisah dari warna terrain.
- **Materials:** rust, chipped paint, welded scrap plates, rivets, bolted armor, sand/dust grime, worn tyres. Stylized semi-realistic, lewat texture atlas dan trim sheet bersama, bukan map unik per asset.
- **Vehicle silhouettes:** salvaged muscle cars, pickups dan trucks dengan roll cages, ram plates, spikes, exhaust stacks, roof racks, jerry cans, crates. Proporsi dan siluet harus terbaca di skala mobile; hindari greeble detail high-frequency yang bising.
- **Environment:** cracked desert highways dengan guardrails, abandoned gas stations, billboards, scrapyards, sandstone mesas, dust haze; arena MVP pertama = wasteland desert highway / scrapyard (§6.4).
- **Lighting and post:** warm low sun, atmospheric haze/fog (murah di mobile), restrained bloom; tanpa tumpukan post-processing berat (§13.2).
- **VFX:** dust plumes dari roda, sparks saat impact logam, black smoke dan fire pada kendaraan wrecked; pooled dan short-lived, impact feedback jelas dan danger ter-telegraph, tanpa particle yang memenuhi layar.
- **UI tone:** stencil/grunge tapi tetap legible dan scalable (§11.1, §11.2).
- **Mobile constraints:** stylized semi-realistic, texture atlas/trim sheet, hindari detail high-frequency yang merusak readability dan membebani memori (§12.2).
- **IP guardrails:** gambar referensi mood hanya arah suasana; dilarang menyalin kendaraan, logo, nama, karakter, key art atau desain yang dapat dikenali dari game/film lain (Apocalypter, Mad Max, Vigilante 8, Twisted Metal); gambar pihak ketiga tidak di-commit — hanya tautan/provenance di moodboard (§1.3). Tidak ada imitasi branding atau map geometry game sumber.

### 12.2 Mobile asset budgets (initial per asset/tier, adjust from captures)

| Asset | LOD0 target | Texture guideline |
|---|---:|---|
| Hero vehicle | 12–25k triangles | 1024–2048 atlas; shared material when practical |
| Other vehicle | 8–18k triangles | 1024 atlas |
| Large building | 2–8k triangles per module | Shared 1024–2048 atlas |
| Small prop | 100–1500 triangles | 256–512 or atlas |
| Debris | 50–400 triangles | Reuse existing atlas |
| UI | Sprite atlas | Device-appropriate density, no huge uncompressed sprites |

Use LOD1 approx 40–60% of LOD0, LOD2 15–30% where visible benefit; cull small props by distance. These are authoring guidelines, not additive hard guarantees. Texture import: ASTC preferred on both platforms where supported, ETC2 Android fallback / Play texture targeting after compatibility test; use iOS ASTC overrides and verify actual device format, mipmaps for world textures, disable read/write unless required, sensible sRGB/normal import flags. Use baked normals/AO where needed. Avoid huge materials count; separate transparent layers sparingly.

### 12.3 Blender-to-Unity workflow

Maintain licensed source files and exported runtime assets separately. Author meters, correct axes, applied scale, consistent pivots, separate wheel meshes, named attachment sockets (weapon, VFX, camera target), simple collider markers and LOD groups. Export FBX or verified glTF pipeline, import through validated presets. Use one meter = one Unity unit. Check model orientation/scale in graybox vehicle before generating variations. Do not rely on generated mesh topology for collision. Validate normals, UVs, material count, draw call cost and Android/iOS texture imports. Record provenance for each generated or purchased asset. Owner approval needed before buying packs or uploading proprietary data to third-party tools. Vehicle models go through the repeatable pipeline in §12.3.1 (authoring contract → Blender prep/export → Unity importer), so adopting a new car needs no code change.

### 12.3.1 Vehicle model import pipeline

Spec only (M1.09); belum ada tool yang di-commit. Tujuan: setiap model kendaraan Blender baru bisa diadopsi tanpa ubah kode — satu alur `.blend` → kendaraan yang bisa dikendarai di scene. Alur ini menggantikan kerja ad hoc M1.04 (konversi `.blend` owner oleh skrip Blender sekali pakai di luar repo, lalu mount point, wheel radius, ride height, fender line dan collider di-hard-code di scene builder). Semua angka di bawah target/ilustrasi, belum diukur.

**Kontrak authoring Blender** — dokumen `docs/design/vehicle-model-contract.md` (ditulis nanti), dicek otomatis oleh tool:

- Meter, satu meter = satu Unity unit; transform di-apply sebelum export (scale 1, rotasi 0). Axis mengikuti exporter (+Y up; forward -Z di FBX Unity, +Z di glTF) dan arah hadap konsisten antar model.
- Origin body di titik tengah tanah antara kedua axle (bukan di tengah bodi atau di lampu), supaya offset import sama untuk semua mobil.
- Nama objek tetap: `Body`, `Wheel_FL/FR/RL/RR` (origin di pusat hub), opsional `Socket_Weapon_*`, `Socket_VFX_*`, `Socket_CameraTarget`, `Collider_*` (box sederhana per bagian), `LOD1`/`LOD2`. Nama lain = violation, bukan auto-rename diam-diam.
- Slot material kanonik: `CarPaint`, `Chrome`, `DarkMetal`, `Rubber`, `Glass`, `RearLights`. Material URP di-assign importer, bukan disimpan di FBX.
- Budget tri dan jumlah material per §12.2 (hero 12–25k, other 8–18k; LOD1/2 mengikuti §12.2).
- Stance desain dipertahankan: **jangan** menaikkan body relatif terhadap roda untuk membuat ruang suspensi. Travel suspensi milik profile (§8.7); ruang kompresi visual ditentukan wheel arch di model. Menggeser body hanya kalau stance di desain memang salah, dan itu perubahan desain — dilaporkan, bukan diperbaiki silent.
- Provenance (sumber, lisensi, modifikasi) dicatat di `ThirdPartyNotices.md` sebelum import (§1.3).

**Tool Blender di repo** — `Tools/Blender/prepare_vehicle.py`, headless:

```bash
blender -b car.blend -P Tools/Blender/prepare_vehicle.py -- --out Assets/_Game/Art/Vehicles/V04
```

- Validasi kontrak dulu: nama objek, origin, applied transform, slot material, tri count. Pelanggaran → laporan + exit non-zero; tool tidak memperbaiki hal yang mengubah desain (stance, proporsi, arch).
- Perbaikan otomatis hanya yang tidak mengubah desain: hapus objek referensi (reference plane, camera, lampu bantu), apply mirror modifier, buang subdivision/subsurf, decimate ke budget tri (rasio dilaporkan), normalisasi 4 roda (radius sama, align ke hub, skala seragam), remap material ke slot kanonik, scale ke wheelbase target (opsional, lewat argumen).
- Output: `*.fbx`, sidecar `*.vehicle.json` (wheel centres, radius, wheelbase, track, body bounds, arch heights, socket transforms, tri/material count), dan preview render untuk cek visual.

**Importer Unity** — `AssetPostprocessor` + window Editor *Vehicle Import* (`Assets/_Game/Editor/ContentTools`):

- Baca FBX + sidecar; terapkan preset import; assign material URP kanonik ke slot kanonik; build prefab kendaraan (visual body + 4 wheel visual, socket, collider sederhana dari `Collider_*` atau bounds, LOD group kalau ada).
- Derivasi dari sidecar, tanpa hard-code per model di scene builder: mount point roda, wheel radius, rest ride height, fender/arch clamp, posisi socket senjata/VFX/camera target, ukuran collider.
- Buat/link asset `VehicleDefinition` (§7.3) dan `VehicleHandlingProfile` (§8.7). Preset per archetype (§6.2) dipakai sebagai titik awal (copy preset → tweak), bukan nilai per model yang ditulis di script.
- Re-import idempoten: GUID prefab/material dipertahankan, nilai profile yang sudah dituning tidak ditimpa; konflik dilaporkan.
- Validator §7.3 diperluas untuk kendaraan: sidecar ada dan cocok dengan prefab, wheel count 4, radius > 0, socket wajib ada, budget tri. Bisa dipanggil manual dan CI.

**Tuning handling dan speed** — semua angka kendaraan hidup di `VehicleHandlingProfile`, tidak ada nilai tuning di MonoBehaviour atau scene: mass/inertia, COM, top speed, engine/accel curve, brake, steering, grip front/rear, drift, suspension, anti-roll, air control, landing (§8.7). Alurnya: pilih preset archetype → live tune di Play Mode (Editor, save back ke asset) → verifikasi di perangkat dengan panel dev-only (prototipe M1.04 r7, di balik development flag, di-strip dari build release) → nilai yang disetujui owner dicatat sebagai default profile. Panel bisa export nilai (log/JSON) supaya angka dari perangkat bisa di-lock ke asset tanpa salah ketik.

**Acceptance (M1.09):**

- Dua model `.blend` berbeda masuk lewat alur yang sama tanpa ubah kode; dokumen alur satu halaman di `docs/design/` diikuti apa adanya.
- Target waktu: `.blend` → kendaraan bisa dikendarai di scene ~15 menit atau kurang (target alur, bukan jaminan terukur).
- Scenario suite handling (§8.5/§8.6) lulus untuk setiap kendaraan hasil import.
- Cek visual: roda di dalam arch pada kompresi penuh dan rebound, ride height terhadap desain ±2 cm, tidak ada roda menembus bodi.
- Validator kendaraan lulus di CI/editor; provenance tercatat sebelum import.

### 12.4 Audio

Audio mood: gritty salvaged engines, metal clanks/scrapes, wind and desert ambience. AudioMixer groups Music, Engine, Combat, World, UI. Engine loop pitch/load changes from normalized speed/throttle; skid feedback from lateral slip. Spatialized impacts and weapon cues, distinct target lock and low health sounds. Use pooled sources and voice limits; prioritize local player and nearby threats. Compress longer music, stream only when beneficial; short frequently used effects import based on memory profiling. Pause/resume handles audio focus; persist volume controls. Use original or licensed audio only. Haptics optional, short, configurable and never required for play; dynamic impact haptics in §11.5.

## 13. Mobile performance engineering

### 13.1 Frame and resource budgets

All budgets below are provisional internal gates to be calibrated in M0/M1 on physical Android and iOS devices. Measure release-equivalent IL2CPP builds; Editor FPS is not an acceptance metric. Development profiler overhead must be noted. CPU and GPU frame times overlap; do not sum them as independent serial costs.

| Metric | Low / baseline | Mid | High / optional |
|---|---:|---:|---:|
| Sustained FPS | 30 | 30, 60 if qualified | 60 if qualified |
| Frame duration | 33.3 ms | 33.3 / 16.7 ms | 16.7 ms |
| Main CPU p95 initial goal | <= 26 ms | <= 24 / 13 ms | <= 13 ms |
| GPU p95 initial goal | <= 28 ms | <= 25 / 14 ms | <= 14 ms |
| Android process PSS target (iOS footprint separate) | <= 850 MB | <= 1100 MB | <= 1400 MB |
| Visible triangles (guideline) | 150–300k | 300–500k | 500–800k |
| Draw calls (guideline) | <= 150 | <= 220 | <= 300 |
| Active vehicles | 4 | 4–6 | up to 8 after proof |
| Active cosmetic debris | 16 | 32 | 48 |
| Active projectile cap | 48 | 64 | 64 |
| Render scale | 0.65–0.75 | 0.8–0.9 | 0.9–1.0 |
| Package download initial goal | 150–300 MB compressed; aim <= 200 MB base where feasible | same | same |

Measure actual download size via bundletool / Play Console device configuration; AAB file size is not identical to delivered download. Budget installed storage and extracted content separately. No mandatory cloud download to play initial game. If Play limits require asset packs, review install-time delivery and offline-first behavior before adoption.

### 13.2 URP quality policy

Baseline URP Forward, one main directional light, baked static lighting/light probes where helpful, simple Lit/Simple Lit shaders, SRP Batcher, GPU instancing when appropriate. Limit realtime shadows distance/cascades and per-object additional lights. Disable expensive SSAO, screen-space reflections, volumetric fog, motion blur and HDR unless verified per tier. Prefer baked or blob shadows for distant vehicles. Use minimal postprocessing; bloom restrained and optional. Tune MSAA, render scale and transparencies based on GPU capture. Android: Vulkan primary candidate; OpenGL ES 3 fallback only if validated and worth supporting. iOS: Metal. Test shader variants on all enabled backends; strip unused variants and ensure runtime shaders not missing. Never assume one API wins on all devices.

### 13.3 Simulation and allocations

Prewarm pools during loading, size from stress scenario and bounded fallback; cosmetic effects drop first, gameplay objects must not silently disappear when cap reached. Prefer bounded arrays or preallocated lists, avoid LINQ and repeated `GetComponent` in hot loops, cache references, stagger expensive AI and raycasts, use appropriate collision matrix. No object instantiate/destroy churn during sustained combat except explicitly budgeted events. Avoid manual GC in active combat. Profile `GC.Alloc`, managed heap, native memory, graphics memory and Android PSS / iOS physical memory footprint separately; investigate monotonic growth over repeated matches. Jobs/Burst only after profiling shows worthwhile CPU hotspot, not as initial architecture.

### 13.4 Thermal and battery

Provide Low/Medium/High and Auto quality, default 30 FPS until sustained 60 qualifies. Observe Android thermal status and iOS ProcessInfo.thermalState where supported and actual rolling frame times; change one quality rung after sustained degradation and use hysteresis/cooldown before increasing. Order: cosmetic particles/debris, shadow distance, render scale, FPS target; do not change authoritative combat, vehicle health or match rules based on device quality. Adapt cosmetic audio voice cap if needed. Maintain touch responsiveness and readable HUD. Stop high-load work while backgrounded. No guaranteed temperature threshold across devices. Record battery % delta, ambient conditions, screen brightness and charge state for comparable tests.

### 13.5 Profiling protocol

Run 5 min warmup then 20 min continuous representative matches on each device tier, plus stress case with all vehicles shooting and multiple structure events. Record build commit, device/OS/GPU API, quality, frame time histogram/p95/p99, jank count, Android PSS or iOS physical footprint, thermal status, GC, physics, AI, draw calls and battery change. Use Unity Profiler, Frame Debugger, Memory Profiler, Android GPU Inspector or Perfetto when available, and `adb shell dumpsys meminfo` on Android; Xcode Instruments (Time Profiler, Allocations, Metal System Trace as appropriate), device logs and Xcode memory gauge on iOS. Capture beginning/end snapshots and compare. Target p95 frame duration <= 36 ms at 30 FPS / <= 19 ms at 60 FPS as an initial pacing gate; investigate missed frames and regressions. No OOM, Android ANR, iOS jetsam/watchdog termination, crash or persistent thermal collapse. If no device is connected, mark gate pending, never mark green from editor data.

### 13.6 iOS performance specifics

Use Metal with URP Forward; test ASTC block size, render scale, shader variants, pipeline warmup and GPU bandwidth on Apple GPUs. Avoid overdraw, large render targets and excessive transparent particles; measure on actual display resolution (especially iPad). Use `Application.targetFrameRate` plus validated frame pacing; qualify 30/60 across refresh-rate classes instead of forcing 120 FPS. Use iOS memory footprint / high-water mark and jetsam logs rather than comparing numerically with Android PSS. Initial low-tier footprint goal <= 700 MB, mid <= 950 MB, high <= 1200 MB; tune from real captures, not fixed OS limits. On memory warning, trim safe cosmetic caches at controlled boundaries; never unload assets still in active use. Respect thermal serious/critical by reducing cosmetic quality and FPS through shared policy; no gameplay differences. Run 20-minute sessions unplugged when feasible, test Low Power Mode and repeated foreground/background, and compare Xcode Instruments traces. Do not claim universal performance until each device tier passes.

## 14. Local persistence and mobile lifecycle

- Store data in `Application.persistentDataPath`, use versioned JSON with stable IDs and bounded input size. No credentials, PII, user accounts or cloud dependency in MVP. PlayerPrefs only for simple non-critical preferences if justified.
- Write temporary file on same filesystem, flush and replace with platform-tested atomic pattern; keep last-known-good backup. Handle low storage, interrupted write, malformed JSON, unsupported schema and missing fields. Preserve backup before migration; do not silently overwrite corrupt user progression.
- Save after settings change (debounced), confirmed match result/reward, unlock, app pause if pending; avoid writes every frame. Reward application idempotent by match ID. Keep save operations serialized. Do not promise anti-cheat for offline editable local save.
- `OnApplicationPause` and focus callbacks may arrive in different order; use idempotent lifecycle state machine. On pause clear touch state, pause gameplay/time-dependent systems, audio and pending vibration, save durable state. On resume show explicit tap-to-resume and validate surface/input state. Android/iOS process can be killed without callback; maintain durable save on key transactions.
- MVP does not restore a battle after OS kills process: resume at main menu, preserve completed rewards and preferences. Tell player before abandoning match if appropriate. No background service, wake lock or unnecessary permission.
- Test cold start, app switching, rotation/cutout, notification interruption, audio focus, low storage, forced process stop, reinstall (save may be lost), app update and migration. Verify airplane mode from first launch through full match and unlock.

### 14.1 iOS-specific lifecycle and saves

Handle Control Center, notification overlays, interruption by call/audio route change, lock screen, home gesture, app suspension and OS termination. On resume clear all held input, restore audio only after interruption ends, show pause overlay, and avoid delta-time catch-up. Use persistentDataPath within app sandbox; avoid unnecessary iCloud backup or sync behavior, review appropriate backup exclusions for disposable caches versus user progress, and verify no cloud dependency. Do not request background execution, tracking, notifications, microphone, location or photo access for MVP. Native haptics optional and must degrade gracefully on unsupported devices; expose off switch. Test update migration via TestFlight and clean install; explicitly document uninstall may remove local data. iOS app must not call exit/quit as a UI action.

## 15. Mobile build, delivery and release

### 15.1 Android player settings baseline

| Setting | Proposed |
|---|---|
| Build target | Android (one of two supported mobile targets) |
| Minimum SDK | Android 10 / API 29 |
| Target SDK | API 36 as of 2026-12-16; re-check before release |
| Architecture | ARM64 (arm64-v8a); ARMv7 out of scope unless owner approves device expansion |
| Backend | IL2CPP; verify stripping, reflection/serialization and native plugins |
| Graphics APIs | Vulkan + tested GLES3 fallback, final order based on device matrix |
| Orientation | Landscape; support both landscape directions if safe-area tests pass |
| Color space | Linear candidate, verify GPU cost and visuals |
| Package ID | `com.example.roadcombat` placeholder only; owner decides permanent ID |
| Version | semantic display version + monotonically increasing Android versionCode |
| Debug | Development APK, profiling/log options on demand |
| Release | Signed AAB, no development flags/debug menu, release stripping validated |

Google Play API 36 is a target SDK policy, not the minimum Android version supported by the game. Verify Android 16 edge-to-edge/insets, native libraries' 16 KB page-size support and AAB alignment. Do not add native SDKs without checking ABI, privacy, page-size compatibility and manifest merge. Verify final merged manifest permissions; do not request location, contacts, microphone, storage-wide access, ad ID or internet for offline game unless a future approved feature needs it. Verify actual package manifest instead of assuming Unity/package defaults.

### 15.2 Android build automation

Implement `Assets/_Game/Editor/Build/AndroidBuild.cs` with callable entry points for debug APK and release AAB. Set Android active target; verify scenes, project/package versions, PlayerSettings, output path, asset validation and required Android modules; run `BuildPipeline.BuildPlayer` and fail on unsuccessful report. Release requires explicit opt-in and signing secret injection; never use debug key for production. Pin engine patch and package lock. Save build report, commit SHA, artifact checksum and test logs.

Illustrative commands (adapt editor path, namespace and installed SDK; scripts not implemented yet):

```powershell
& $env:UNITY_EDITOR -batchmode -nographics -quit -projectPath $PWD `
  -buildTarget Android -executeMethod RoadCombat.Editor.AndroidBuild.BuildDebug `
  -logFile Logs/android-build.log
adb devices -l
adb -s <authorized-serial> install -r Builds/Android/road-combat-debug.apk
adb -s <authorized-serial> logcat -d -s Unity AndroidRuntime
adb -s <authorized-serial> shell dumpsys meminfo com.example.roadcombat
```

For PlayMode tests, use Unity Test Framework supported CLI for the pinned version, including XML output and correct process completion; do not assume `-quit` safe with asynchronous test runs. Run graphical Editor integration tests when needed, Android and iOS player tests for device-sensitive code. Never report example commands as already executed. CI should run EditMode, supported PlayMode and Android debug APK build on changes; add iOS Xcode export/build job on macOS for changes and run physical-device smoke on both platforms before milestone exit. Release AAB and iOS archive are protected workflows. Unity license activation and CI runner setup must follow current Unity terms.

### 15.3 Signing, distribution and Google Play gates

- Owner creates Play Console account and confirms identity/organization requirements; verify applicable testing/production access policies for account type before planning release.
- Use Play App Signing where appropriate, protect upload key, store backups securely, restrict access. No signing files/password in Git, plan, screenshots or agent prompt. Release signing and publishing require owner approval.
- Validate AAB using bundletool, generate device-targeted APKs, install on test devices, check ABI/page alignment and target SDK. Inspect actual downloaded/installed size; test split delivery, clean install and update path.
- Internal testing first, then closed testing if applicable, production only after quality and policy gate. Test Play-installed bundle, not only sideloaded APK. Confirm offline first launch after installation, no crash/ANR and no debug menus.
- Store assets: original icon, feature graphic, screenshots captured from actual Android build, short/long descriptions, content rating questionnaire (vehicular combat), audience selection, Data safety and privacy disclosures based on actual SDK behavior, support contact and privacy policy as applicable. Do not claim no collection until dependencies inspected.
- Verify current policy at time of release: target SDK, 64-bit native code, page size, app size, testing requirement, permissions, advertising/children policies if relevant. No ads, IAP or analytics SDK in MVP. Monetization deferred pending owner decision.

### 15.4 iOS player settings baseline

| Setting | Proposed |
|---|---|
| Build target | iOS (iPhone; iPadOS compatibility subject to device QA) |
| Minimum deployment target | iOS/iPadOS 16, proposed; verify against engine patch and device matrix |
| Build SDK | iOS 27 SDK with Xcode 27 if compatible; re-check current store rules at release |
| Architecture / scripting | ARM64, IL2CPP, AOT-safe serialization and stripping |
| Graphics / textures | Metal, ASTC device-tested overrides |
| Orientation | Landscape left/right; safe area and home indicator tested |
| Bundle ID | `com.example.roadcombat` placeholder; owner confirms permanent ID and App Store record |
| Version | Shared semantic release version; unique increasing iOS build number per upload |
| Debug | Xcode development build with development signing, optional profiler |
| Release | Signed Xcode archive, App Store distribution export/upload; retain dSYM |
| Capabilities | Minimal; no tracking, background modes, push, iCloud, Game Center or IAP unless approved |

Apple requires Xcode 26+ and iOS 26+ SDK for uploads since April 28, 2026; Apple has announced iOS 27 SDK and minimum deployment target iOS 15 from April 2027. These are different from this project's proposed minimum runtime iOS 16. Target the newer supported SDK proactively, validate exact compatibility, and re-check official requirements immediately before upload. Do not substitute Android target API settings for iOS deployment/SDK settings.

### 15.5 iOS build automation and shared CI

Implement shared `MobileBuild` validation and target-specific `AndroidBuild.cs` / `IosBuild.cs` under `Assets/_Game/Editor/Build/`. iOS export sets target, scenes, signing configuration placeholders and output path; call `BuildPipeline.BuildPlayer`, fail on unsuccessful report. Use deterministic, idempotent post-build processing for Xcode project/Info.plist and privacy manifests if needed; never hand-edit generated Xcode projects as the source of truth. Preserve Unity-generated settings, check both Unity-iPhone and UnityFramework targets where applicable. Keep output outside source tracking. Build from clean export for release; do not reuse stale Xcode output across commits.

Illustrative macOS commands (entry point not yet implemented; adapt paths and signing settings):

```bash
"$UNITY_EDITOR" -batchmode -nographics -quit -projectPath "$PWD" \
  -buildTarget iOS -executeMethod RoadCombat.Editor.IosBuild.ExportDevelopment \
  -logFile Logs/ios-export.log
xcodebuild -version
xcodebuild -list -project Builds/iOS/Unity-iPhone.xcodeproj
xcodebuild -project Builds/iOS/Unity-iPhone.xcodeproj \
  -scheme Unity-iPhone -configuration Release -destination 'generic/platform=iOS' \
  -archivePath Builds/iOS/RoadCombat.xcarchive archive
# After authorized signing and distribution configuration:
xcodebuild -exportArchive -archivePath Builds/iOS/RoadCombat.xcarchive \
  -exportPath Builds/iOS/Export -exportOptionsPlist /secure/ExportOptions.plist
```

Use actual generated project/workspace and scheme, configure signing via secure runner/keychain, and verify export options against installed Xcode. Development install via Xcode or supported devicectl commands after pairing and authorization. No automatic upload or production signing without owner approval. CI matrix: shared compile/EditMode/PlayMode, Android ARM64 debug APK, iOS Xcode build on macOS; keep artifact logs, engine/package versions, git SHA, build reports, checksums, symbols (Android native symbols and iOS dSYM). Protect release jobs, credentials and runner permissions; no secret values in console logs. If Mac runner unavailable, mark iOS CI blocked. Do not reduce release scope to Android silently.

### 15.6 iOS signing, TestFlight and App Store gates

1. Owner enrolls in Apple Developer Program and creates App Store Connect record, confirms account/team roles, bundle ID, legal entity and agreements. Verify current eligibility and fees separately; no account creation/purchase without approval.
2. Configure distribution certificate/provisioning or managed signing on secure Mac runner; store private keys and App Store Connect API credentials securely, limited roles, revoke/rotate as needed. Never commit secrets, profiles containing device identifiers or private signing material.
3. Validate archive architecture, deployment target, SDK, entitlements, privacy manifest `PrivacyInfo.xcprivacy`, required-reason API declarations and third-party SDK privacy/signature requirements. Audit actual SDK behavior and network traffic before declaring data collection. No ATT prompt if no tracking; no unnecessary permissions or native capabilities.
4. Test clean install/update, airplane mode, cold start, full match, save migration, audio interruptions, safe areas and thermal performance from actual TestFlight-distributed build. Start internal TestFlight; external beta only when approved and after applicable beta review. Retain dSYM for crash symbolication; inspect crash/jetsam reports.
5. Prepare original app icon, actual iPhone screenshots and iPad screenshots if supported, localized description, support URL, privacy policy URL and in-app privacy policy access. Complete App Privacy disclosures and age rating reflecting fictional vehicular combat; determine encryption export compliance based on actual implementation, not guesses. Supply review notes explaining offline gameplay and how to start a match. Review current App Review Guidelines and store metadata requirements.
6. App Review submission, release timing and rollout strategy require owner approval. No IAP/ads/analytics in MVP. If monetization added, review Apple and Google billing and privacy policies separately. Disable automatic availability on additional device families where store controls allow and confirm effective availability. No macOS/visionOS game target.

### 15.7 Dual-platform release parity

Both stores use same gameplay content, rules, feature set, save schema and semantic version; build numbers may differ. Cross-platform save sync is out of scope (local saves independent). Release matrix must identify Android and iOS build IDs, store test evidence and platform-specific known issues. A failure on one platform blocks joint MVP release until resolved or explicit owner decision on staggered launch; never infer permission to remove iOS. Test release-installed builds, not just development sideloads. All gameplay remains offline after installation.

## 16. Test strategy and QA matrix

| Layer | Required verification |
|---|---|
| EditMode unit | Damage math, ammo/cooldown, match scoring/tie, AI utility selection, save migrations/idempotency, quality profile validation |
| PlayMode integration | Spawn/recover, collision, hit/pool reset, pickup, death/respawn, menu transitions, pause, destructible graph edge |
| Android + iOS device smoke | Install, cold start, touch, play one match, results, save, relaunch, offline |
| Device functional | Simultaneous touches, screen aspect/cutout, background/resume, audio interruptions/focus, Android Back, iOS system gestures, graphics API, low storage, update |
| Performance | 20-min sessions, stress match, repeated match loop, CPU/GPU/GC/Android PSS/iOS footprint/thermal |
| Art/content | LOD, collision, missing materials, UI legibility, license inventory, original IP |
| Release | Signed AAB, manifest, native ABI/page-size, Play delivery; signed iOS archive, TestFlight delivery, privacy manifest, App Store compliance; no debug flags |

Test naming `Subject_WhenCondition_ExpectedOutcome`. Use test scene builders and fake clock/random for plain C# logic. Physics assertions should use tolerances and bounds, not exact world coordinates across devices. Add regression test for every reproducible gameplay bug where practical. Collect screenshots/video and XML reports per build. Manual touch and feel approval cannot be replaced by unit tests.

Bug severity: P0 crash/data loss/cannot start or finish match; P1 core control/combat broken, major performance failure or save migration issue; P2 visual/gameplay defect with workaround; P3 polish. Release requires no open P0/P1, all device baseline gates passed, P2 explicitly triaged and approved. Never suppress errors or change gates to mask failures.

### 16.1 Cross-platform regression checklist

- Shared deterministic rules and config validation: same vehicle stats, weapon damage, reward logic and arena events on both; do not require bit-identical PhysX simulation.
- Android: Adreno/Mali, Vulkan/GLES3 if enabled, Back behavior, activity recreation, gesture navigation, page-size/native library checks, Play update.
- iOS: Metal on physical iPhone, safe-area/home gestures, interruptions and backgrounding, memory warnings, jetsam/thermal, signing, TestFlight update; iPad layout if distributed.
- Test first boot offline, low storage, repeated 10-match loop, 20-minute thermal session, cold relaunch, three concurrent touches, haptics off, audio off, and quality transitions on both.
- Capture platform-specific evidence per milestone. No iOS simulator/editor-only substitute for actual physical-device sign-off. If device or signing unavailable, record pending with blocker in QA matrix.

## 17. Implementation backlog and dependency gates

This is an ordered execution plan, not an elapsed-time promise. One agent task should be a small testable change. IDs stable; mark status in issue tracker or `docs/status.md` only after evidence. All items start TODO; no game code is delivered by this plan.

| ID | Task / deliverable | Depends | Acceptance evidence |
|---|---|---|---|
| M0.01 | Create repo, AGENTS.md, ignore/LFS, pin Unity + URP | — | clean project open, manifest committed |
| M0.02 | Install official agent plugin, inspect editor and console | M0.01 | observed tool interaction and logs |
| M0.03 | Android player settings + debug APK, iOS settings + Xcode export/build tools | M0.01 | ARM64 APK + signed iOS development build, both build reports |
| M0.04 | Install on Android and iPhone, lifecycle/touch smoke scene | M0.03 | video/log from each physical platform |
| M0.05 | Baseline quality assets, profiler captures, device registry | M0.04 | initial CPU/GPU/PSS report |
| M1.01 | Core IDs/time/events and test assembly | M0 | EditMode tests pass |
| M1.02 | Touch input and debug HUD | M1.01 | 3-touch Android and iOS test |
| M1.03 | Graybox arena + camera | M1.01 | no major clipping, Android/iOS screenshots |
| M1.04 | WheelCollider vs raycast suspension spike | M1.02–03 | comparative capture + ADR |
| M1.05 | Final vehicle motor, grip, jump, drift, recovery | M1.04 | handling scenario tests + owner playtest |
| M1.06 | Terapkan komposisi referensi §1.4 ke tuning handling & combat; catat di `docs/design/` | M1.05, M2.02 | catatan tuning + konfirmasi owner |
| M1.07 | Airborne/landing feel pass (§8.6) | M1.05 | landing scenario PlayMode tests + device capture + owner playtest |
| M1.08 | VehicleHandlingProfile data-driven tuning + per-vehicle presets (§8.7) | M1.05 | profile validation tests, scenario suite per profile, metrics table, owner playtest |
| M1.09 | Blender vehicle import pipeline: authoring contract, Blender prep/export script + sidecar, Unity importer → prefab + VehicleDefinition/HandlingProfile (§12.3.1) | M1.08 | 2 different `.blend` cars imported via the flow without code changes; validator + scenario suite pass per car; ride height vs design ±2 cm; doc + owner check |
| M2.01 | Health, damage resolver, match clock, inventory | M1 | damage/cooldown tests |
| M2.02 | Basic fire, targeting and impact feedback | M2.01 | touch combat on physical device; damage stage transitions verified |
| M2.03 | Pooled projectile and pickup spawn lifecycle | M2.02 | ammo/pool/reuse tests |
| M2.04 | Death, respawn, score and match end | M2.03 | repeatable full deathmatch |
| M2.05 | Dynamic impact haptics: severity-scaled events, iOS + Android adapters, settings toggle/intensity | M1.05, M2.02 | severity/threshold/cooldown/coalescing EditMode tests with fake adapter + physical iOS/Android feel check + owner approval |
| M3.01 | Waypoint editor, graph/path solver | M1 | route and blocked edge tests |
| M3.02 | Bot steering/perception/recovery | M3.01 | bot navigation video, stuck metrics |
| M3.03 | Utility AI attack/evasion/pickup | M2, M3.02 | 10 scenario matches, no softlock |
| M4.00 | Art bible: rustic post-apocalyptic style guide + moodboard (links only), palette, material/trim sheet rules, vehicle silhouette sheet (§12.1) | — | `docs/design/art-bible.md` + owner approval; no third-party images committed |
| M4.01 | Original arena layout, 4 spawn points + pickups | M3 | encounter density playtest |
| M4.02 | Breakable props + authored structure event | M4.01 | graph update + debris cap tests |
| M4.03 | Three original vehicles and abilities | M2, M1.09, M4.00, M4.01 | valid configs, selection, balance pass; three vehicles use distinct §8.7 handling profiles and are imported via §12.3.1 |
| M4.04 | Remaining weapon types and HUD feedback | M2, M4.03 | six types usable, ammo/cooldown and pickup placement tests |
| M5.01 | Main menu, garage, pause, results, tutorial | M4 | full touch-only flow |
| M5.02 | Versioned save/settings/unlocks | M5.01 | migration/corruption/offline tests |
| M5.03 | Art/audio polish, LOD, safe area, accessibility | M4–5, M4.00 | Android/iOS screenshots and UX check |
| M6.01 | Profiling and optimization pass | M5 | device matrix and 20-min runs |
| M6.02 | Lifecycle and device regression | M6.01 | QA matrix complete |
| M6.03 | Release AAB and iOS archive pipeline, native/plugin and privacy validation | M6.02 | signed candidates for both stores after owner approval |
| M6.04 | Play internal testing, TestFlight and dual-store release review | M6.03 | Play-installed and TestFlight-installed builds + owner approval |

### Milestone exit gates

- M0: Android and iOS builds install on physical devices; agent tool access confirmed; no PC/WebGL/console build profiles introduced.
- M1: vehicle handling enjoyable and responsive on physical Android phone and iPhone; owner explicitly accepts; no compile errors or unstable physics.
- M2: drive, aim, fire, collect, damage, death, respawn and result loop works; no combat softlock.
- M3: 1 player + 3 bots can complete representative matches; AI fair and CPU within budget.
- M4: vertical slice with original arena, three vehicles, five weapons and basic destruction; playtest confirms arena flow.
- M5: complete offline user journey with durable settings and unlocks; no keyboard dependency.
- M6: physical-device QA, release compliance and owner approval. Only Android and iOS game artifacts are produced; both store gates must pass.

### Expansion after MVP, separate approval

Survival/challenge modes, additional arenas, salvage/upgrade progression, hover and amphibious locomotion, deeper destructibility, more vehicle archetypes, mobile controller support. Online multiplayer between Android and iOS only if owner approves architecture, budget, backend and security scope; server authority/prediction, replication and matchmaking require separate design and are not silently added to offline MVP. No other game platforms even in expansion.

## 18. Risk register and architecture decisions

| Risk | Impact | Mitigation / decision trigger |
|---|---|---|
| Custom suspension instability | High | compare WheelCollider before lock; measured handling gate |
| Touch controls too crowded | High | auto acceleration, one pickup slot, early phone playtest |
| Mobile thermal throttling | High | 30 FPS baseline, quality policy and 20-min device runs |
| Destruction CPU spikes | High | authored swaps and capped debris, no real-time fracture |
| AI cannot navigate dynamic arena | High | vehicle waypoint graph, edge invalidation and recovery |
| Agent generates unverified scene/API | High | editor tooling, compile/test evidence, smaller diffs |
| GPU driver/texture format issues | High | Adreno + Mali + Apple GPU, Vulkan/GLES3/Metal, actual device validation |
| Build/signing/Play and App Store policy changes | High | current docs check, locked toolchain, owner release gate |
| IP/licensing issues | High | original content, asset provenance and clearance |
| Save corruption / process kill | High | transaction boundaries, backups, migration tests |
| Scope creep / multiplayer | High | strict MVP and owner approval for expansion |
| Unknown actual workstation/mobile specs | Medium | inventory in M0; avoid purchases until measured |
| Missing Mac/Xcode/iPhone access | High | provision authorized Mac runner and physical devices in M0; mark iOS gate blocked if unavailable |
| iOS memory pressure / signing / SDK compatibility | High | Metal and Instruments testing, verify Unity/Xcode compatibility early, secure signing and TestFlight |

Create ADRs in `docs/adr/` with context, options, decision, rationale, consequences, evidence and reversal conditions: ADR-001 mobile-only/engine, 002 suspension, 003 input UX, 004 asset/quality, 005 rendering API, 006 persistence, 007 build/release. Android + iOS only is fixed by owner; other architecture decisions can be revised with evidence and owner impact noted.

## 19. First coding-agent task (copyable)

```text
Read plan.md and existing repo files. Implement M0.01–M0.02 only, then report evidence.
Android and iOS are the only game targets, now and in all milestones. Do not create Windows/macOS/Linux standalone, WebGL/browser or console builds. Validate both mobile targets from M0; if macOS/Xcode or iPhone is missing, report the iOS gate as blocked, not out of scope. Unity Editor is only a development tool.
Inspect current repo and installed Unity/agent versions; do not overwrite existing work. Use Unity 6.7 LTS + URP when compatible; propose a documented fallback if blocked. Pin actual compatible versions, establish AGENTS.md and Git hygiene, and validate agent-to-editor access via the official Unity plugin/CLI/MCP. Do not invent package versions or command syntax. No asset purchases, no network service, no gameplay feature yet. Run available checks and show exact results. If Unity, SDK, license or device is unavailable, state the blocker and which checks are pending. Do not claim build or device tests that were not performed.
After M0.01–M0.02 are verified, take M0.03 as the next separate task.
```

## 20. Sources and verification baseline

Official sources checked 2026-12-16; verify again at toolchain lock and production release. Dates and versions are time-sensitive. Other numerical targets in this document are engineering estimates/proposals, not official requirements or measured results.

- Unity 6.7 LTS official announcement (9 Dec 2026): https://unity.com/blog/unity-6.7-lts-is-now-available
- Unity editor archive / patch selection: https://unity.com/releases/editor/archive
- Unity 6.7 system requirements and Android toolchain: https://docs.unity.com/en-us/engine/6000.7/manual/get-started/install-and-upgrade/getting-started-installing-unity/system-requirements
- Unity LTS support: https://unity.com/releases/unity-6/support
- Official Unity agent plugin and installation instructions: https://github.com/Unity-Technologies/unity-agent-plugin
- Unity CLI migration for legacy MCP: https://docs.unity.com/en-us/unity-cli/replace-mcp-server-unity-cli
- Google Play target API requirements (API 36 for new apps/updates as of this plan): https://developer.android.com/google/play/requirements/target-sdk
- Android 16 KB page size support / verification guidance: https://developer.android.com/guide/practices/page-sizes
- Android App Bundle documentation: https://developer.android.com/guide/app-bundle

- Apple SDK minimum requirements since April 2026: https://developer.apple.com/support/upcoming-requirements/requirement-20260428a/
- Apple submission requirements including announced April 2027 transition: https://developer.apple.com/app-store/submitting/
- Apple App Review Guidelines: https://developer.apple.com/app-store/review/guidelines/
- Apple TestFlight overview: https://developer.apple.com/help/app-store-connect/test-a-beta-version/testflight-overview/
- Apple privacy manifests: https://developer.apple.com/documentation/bundleresources/adding-a-privacy-manifest-to-your-app-or-third-party-sdk
- Apple export compliance: https://developer.apple.com/help/app-store-connect/manage-app-information/overview-of-export-compliance
- Apple Xcode distribution: https://developer.apple.com/documentation/xcode/distributing-your-app-for-beta-testing-and-releases/

Revision 1.2: Apple submission policy checked 2026-12-16. Existing Unity/Android baseline retained from 1.1, must be revalidated during M0; no build, device benchmark or signing was performed in preparing this document.

## 21. Final project constraints

1. Android + iOS only, touch-first, landscape; no PC game, browser or console build.
2. Unity 6 LTS + URP + C#, modular code-first development, agent-assisted and verified by real Android and iOS testing.
3. Offline playable, no backend/account/LLM required for shipped gameplay.
4. Original IP inspired by the genre of Vigilante 8: 2nd Offense, not a direct clone using protected assets.
5. MVP before multiplayer, advanced transformation, large destruction or monetization.
6. Stable performance and enjoyable driving/combat over visual complexity.
7. Owner decides commercial name, art approval, business model and publication. All technical performance estimates remain unverified until M0–M6 evidence is collected.
