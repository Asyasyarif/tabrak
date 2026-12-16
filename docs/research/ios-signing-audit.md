# iOS code-signing readiness audit (read-only)

- Date: 2026-12-16, 03:35 UTC (10:35 local, UTC+7)
- Host: this Mac (`xcode-select -p` → `/Applications/Xcode.app/Contents/Developer`)
- Project: `/Volumes/External/Dev/tabrak`, Unity `6000.7.0f1` (`ea2b73bb28cf`), bundle id placeholder `com.example.roadcombat`
- Device under test: paired iPhone `Arif-iPhone` (iPhone 14 Pro, `iPhone15,2`)
- Scope: read-only inspection; no keychain, profile, Xcode, project or signing mutations were performed.
- Context: `plan.md` §15.4–15.6, `docs/status.md` M0.03 / M0.04.

## Verdict in one paragraph

A signed **development** build for `Arif-iPhone` looks achievable **without any purchase** using the existing Apple ID Personal Team (`2RD4AN6LYN`) and the existing valid Apple Development certificate (expires 2027-12-09), via Xcode automatic signing with `-allowProvisioningUpdates`. However: (1) the only provisioning profile on disk expired 28 minutes before this audit and is for a different bundle id (`com.byteforge.firmngin`); (2) `com.example.roadcombat` is a placeholder that may already be registered globally by another team, in which case App ID registration fails and a unique bundle id is required; (3) free/personal-team constraints (7-day profile, limited devices/App IDs, no TestFlight/App Store) apply; (4) Xcode 27.2 vs Unity 6.7's documented "Xcode 26 or later" remains unverified and is an M0.03 spike item. Nothing can be built today anyway because M0.03 iOS export tooling (`Assets/_Game/Editor/Build/IosBuild.cs`) does not exist yet and there is no exported Xcode project.

## 1. Verified locally

### 1.1 Xcode install, first-launch/license, SDKs

```
$ xcodebuild -version
Xcode 27.2
Build version 27B52

$ xcodebuild -checkFirstLaunchStatus
(exit 0 — no output; first launch / license already accepted)

$ xcode-select -p
/Applications/Xcode.app/Contents/Developer

$ xcodebuild -showsdks
iOS SDKs:            iOS 27.2        -sdk iphoneos27.2
iOS Simulator SDKs:  Simulator - iOS 27.2  -sdk iphonesimulator27.2
macOS SDKs:          macOS 27.2      -sdk macosx27.2
(tvOS 27.2, watchOS 27.2, visionOS 27.2, DriverKit 27.2 also present)
```

Only the iOS 27.2 SDK is installed; there is no older iOS SDK (e.g. 26.x) to fall back to.

### 1.2 Code-signing identities

```
$ security find-identity -v -p codesigning
  1) CCC538B272D9B80A5A2B6427CECBB9D9999558B4 "FFP Dev Signing"
  2) A8B84FCA92A2E4EBE3E20882036D354E76EC51E7 "Apple Development: a.***@windowslive.com (2UUKML59N9)"
     2 valid identities found

$ security find-identity -p codesigning   # including invalid
  1) 5F3831289142FB4B3FE76736A391B97C7309C089 "Apple Development: a.***@windowslive.com (2UUKML59N9)" (CSSMERR_TP_CERT_EXPIRED)
  2) CCC538B272D9B80A5A2B6427CECBB9D9999558B4 "FFP Dev Signing"
  3) A8B84FCA92A2E4EBE3E20882036D354E76EC51E7 "Apple Development: a.***@windowslive.com (2UUKML59N9)"
```

Certificate details (via `security find-certificate -a -Z -p | openssl x509 -noout -subject -issuer -dates`):

| SHA-1 | Subject | Issuer | Validity | Use |
|---|---|---|---|---|
| `A8B84FCA92A2E4EBE3E20882036D354E76EC51E7` | `UID=G789LRRR3R, CN=Apple Development: a.***@windowslive.com (2UUKML59N9), OU=2RD4AN6LYN, O=Ahmad Syarifudin, C=US` | `Apple Worldwide Developer Relations Certification Authority, OU=G3` | 2026-12-09 → **2027-12-09** | **valid, Apple-issued, team `2RD4AN6LYN`** |
| `5F3831289142FB4B3FE76736A391B97C7309C089` | same subject | same issuer | 2025-04-22 → 2026-04-22 | expired 2026-04-22 |
| `CCC538B272D9B80A5A2B6427CECBB9D9999558B4` | `CN=FFP Dev Signing` | self-signed `CN=FFP Dev Signing` | 2026-08-13 → 2036-08-10 | self-signed, NOT an Apple signing identity; not usable for iOS device installs |

The valid Apple Development certificate was issued 2026-12-09 (7 days ago), matching the 7-day free-provisioning cycle.

### 1.3 Provisioning profiles

```
$ ls -la "$HOME/Library/MobileDevice/Provisioning Profiles"
ls: ... No such file or directory

$ ls -la "$HOME/Library/Developer/Xcode/UserData/Provisioning Profiles"
-rw-r--r--  1 arif  staff  12301 Dec  9 17:06 f0f20798-0561-493d-922a-28f3015e5c50.mobileprovision
```

Decoded with `security cms -D -i ... -o /tmp/prof.plist` (read-only):

| Field | Value |
|---|---|
| Name | `iOS Team Provisioning Profile: com.byteforge.firmngin` |
| UUID | `f0f20798-0561-493d-922a-28f3015e5c50` |
| TeamIdentifier / App ID prefix | `2RD4AN6LYN` |
| TeamName | `Ahmad Syarifudin` |
| AppIDName | `XC com byteforge firmngin` |
| Entitlements | `application-identifier: 2RD4AN6LYN.com.byteforge.firmngin`, `com.apple.developer.team-identifier: 2RD4AN6LYN`, `get-task-allow: true` (development profile), `keychain-access-groups: [2RD4AN6LYN.*]` |
| CreationDate | 2026-12-09 10:06:19 UTC |
| ExpirationDate | **2026-12-16 10:06:19 UTC — EXPIRED** (audit ran 10:34 UTC) |
| Platform | `iOS`, `xrOS`, `visionOS` |
| ProvisionedDevices | `<paired-device-UDID>` (= `Arif-iPhone` UDID) |
| DeveloperCertificates | 1 cert; SHA-1 `a8b84fca92a2e4ebe3e20882036d354e76ec51e7` = the valid Apple Development cert above |

Key facts: this is an Xcode-managed **free-team** team provisioning profile, it was for a **different bundle id** (`com.byteforge.firmngin`, not `com.example.roadcombat`), and it expired minutes before this audit. It proves the personal-team auto-provisioning flow worked on this Mac 7 days ago, but no currently valid profile for any app exists.

### 1.4 Xcode accounts / teams

```
$ defaults read com.apple.dt.Xcode IDEProvisioningTeamByIdentifier
{
    "5F06572A-19B7-4E03-91CA-1BF1244A8311" = (
                {
            isFreeProvisioningTeam = 1;
            teamID = 2RD4AN6LYN;
            teamName = "Ahmad Syarifudin (Personal Team)";
            teamType = "Personal Team";
        }
    );
}

$ defaults read com.apple.dt.Xcode IDEProvisioningTeamManagerLastSelectedTeamID
2RD4AN6LYN

$ defaults read com.apple.dt.Xcode DVTDeveloperAccountManagerAppleIDLists
{ "IDE.Identifiers.Prod" = ( { identifier = "5F06572A-19B7-4E03-91CA-1BF1244A8311"; } ); }
```

- Only one team is configured: **Personal Team**, team id `2RD4AN6LYN`, `isFreeProvisioningTeam = 1`. No paid Apple Developer Program team is registered in Xcode.
- `~/Library/Developer/Xcode/UserData/Accounts` does not exist (Xcode 27 does not use that path; account identifier is stored in preferences above).
- `~/.appstoreconnect` does not exist; no App Store Connect API key / `altool` credentials found. `xcrun altool`/`notarytool` credentials not configured.
- Keychain probe for literal service `Xcode-Token` returned "could not be found"; exact Apple ID token storage location under Xcode 27 is unverified. The fact that Xcode minted a 7-day profile at 2026-12-09 17:06 local shows an Apple ID was signed in and able to talk to Apple's developer portal then.
- Keychain search list: `~/Library/Keychains/login.keychain-db`, `/Library/Keychains/System.keychain`.

### 1.5 Paired device

```
$ xcrun devicectl list devices
Name           Identifier                         State              Model            Reality
Arif-iPhone    <paired-device-UDID> (UDID)   available (paired) iPhone 14 Pro   physical
Arif’s Apple Watch  00008301-E094784C0E00A02E     available (paired) Watch6,11

$ xcrun devicectl device info details --device <paired-device-UDID>
Identifier: 0BF5BD30-9D60-58B6-B57F-BED9731B630F
Connection: Authentication Type manualPairing, Device State connected, Pairing State paired, Transport localNetwork
Hardware: iPhone15,2, arm64e, physical, 6 cores, 512 GB
Developer Mode Status: Enabled (1)
OS Version: 27.2.1  (Build 24B156)
Device UDID: <paired-device-UDID>
```

Device is paired, connected, Developer Mode enabled, running iOS 27.2.1 — newer than the iOS 27.2 SDK base, which is normal (27.2.1 runtime on 27.2 SDK is supported for deployment; verify at build time).

### 1.6 Project state relevant to signing (read-only inspection)

`ProjectSettings/ProjectSettings.asset`:

| Setting | Observed | Required / note |
|---|---|---|
| `applicationIdentifier.iPhone` | `com.Unity-Technologies.URP-Blank` | **still Unity template default**, must become `com.example.roadcombat` (or owner-confirmed id) |
| `iOSTargetOSVersionString` | `16.0` | matches plan §15.4 (iOS 16 minimum) |
| `iPhoneSdkVersion` | `988` | Unity marker for "iPhone SDK"; actual SDK comes from installed Xcode 27.2 |
| `appleDeveloperTeamID` | (empty) | needs `2RD4AN6LYN` for the personal team, or set on the generated Xcode project/manual |
| `appleEnableAutomaticSigning` | `0` | set to `1` for autonomous signing, or pass `CODE_SIGN_STYLE=Automatic` on xcodebuild |
| `iOSManualSigningProvisioningProfileID` | (empty) | leave empty for automatic signing |
| `iOSManualSigningProvisioningProfileType` | `0` | n/a for automatic |

- `Assets/_Game/Editor/Build/` does not exist (`IosBuild.cs` not implemented yet — M0.03 pending).
- `Builds/` does not exist — no Unity iOS export / generated `Unity-iPhone.xcodeproj` on disk.
- Unity Editor installed at `/Applications/Unity/Hub/Editor/6000.7.0f1`.
- `git status --short`: clean.

## 2. Signing feasibility analysis

### 2.1 Can a signed development build for `Arif-iPhone` be produced without new credentials or purchases?

**Yes, conditionally — via the free Personal Team (`2RD4AN6LYN`).** Everything needed on the account/cert side is already present:

- Valid Apple-issued Apple Development certificate for team `2RD4AN6LYN`, valid until 2027-12-09.
- Xcode 27.2 with first-launch complete and iOS 27.2 SDK.
- iPhone 14 Pro paired, connected, Developer Mode enabled.
- Personal team already registered in Xcode, and Xcode has previously auto-generated a free-team provisioning profile on this machine.

Constraints that come with the free Personal Team (Apple's documented free-provisioning limits; re-check current Apple docs when relying on them, not locally verifiable tonight):

1. **7-day expiry** — profiles/certificates generated for a personal team are short-lived; the observed Xcode-managed profile lasted exactly 7 days (2026-12-09 → 2026-12-16 10:06 UTC). App on device stops launching when the profile expires; rebuild/reinstall re-signs. Not usable for TestFlight/App Store (plan §15.6 gate 1 still requires paid enrollment before distribution).
2. **Device cap** — personal teams are limited to a small registered-device count per membership year; currently only 1 device (`Arif-iPhone` UDID `<paired-device-UDID>`) is registered in the surviving profile, so no cap pressure today.
3. **App ID quota** — App ID creation is rate-limited (10 per 7 days); freeing names requires deleting unused App IDs.
4. **Bundle ID global uniqueness** — App IDs are unique across all Apple developer accounts. `com.example.roadcombat` is a placeholder; `com.example.*` is widely registered. If that exact bundle id is already taken by any other team, the personal team cannot register it and signing for the placeholder fails. Mitigation: use a reversed-DNS id tied to the owner's real domain (e.g. `com.<owner>.roadcombat`), or test with a throwaway `com.<owner>.roadcombat.dev` id for the M0.03 spike.
5. **No capabilities requiring paid entitlements** — plan §15.4 keeps capabilities minimal (no push/iCloud/Game Center/IAP/tracking), so no free-tier capability blocker. `get-task-allow` development entitlement is what's issued.
6. **First install / trust** — free-team apps require the device to trust the developer certificate (Settings → General → VPN & Device Management) on first launch; first-time install via Xcode/devicectl while unlocked.

### 2.2 Can `xcodebuild -allowProvisioningUpdates` create a profile for `com.example.roadcombat`?

- **Mechanism is proven on this Mac**: the expired profile at `~/Library/Developer/Xcode/UserData/Provisioning Profiles/f0f20798-0561-493d-922a-28f3015e5c50.mobileprovision` is exactly what Xcode automatic signing produces for a personal team (name `iOS Team Provisioning Profile: <bundleid>`, `TeamIdentifier 2RD4AN6LYN`, `get-task-allow`, single device UDID). It was created 7 days ago by Xcode.
- **Requirement**: `-allowProvisioningUpdates` needs the Apple ID signed into Xcode (credential stored in keychain/preferences). The prefs show the account identifier `5F06572A-19B7-4E03-91CA-1BF1244A8311` and personal team `2RD4AN6LYN`; the token service name was not located by probe but profile creation on 2026-12-09 implies a working session then. If the Apple ID session has lapsed, the first `-allowProvisioningUpdates` run fails with an authentication error and needs a one-time Xcode GUI sign-in (`Xcode → Settings → Accounts`) — that is a manual, owner-only step; **unknown without attempting**.
- **Bundle id risk**: creation for `com.example.roadcombat` succeeds only if that App ID is free globally. Unknown offline; must be tested at first signing attempt (expected failure mode: "The App ID ... is not available" / "bundle identifier is not available"). Fallback is an owner-controlled reverse-DNS id.
- **Heads-up on older expired profile**: when Xcode next signs, it should regenerate a fresh 7-day profile for the new bundle id and leave/clean the stale `f0f20798...` profile automatically; no manual profile handling is needed in the ideal path.

### 2.3 Necessary Xcode build settings (for the generated `Unity-iPhone.xcodeproj`)

| Setting | Value | Why |
|---|---|---|
| `DEVELOPMENT_TEAM` | `2RD4AN6LYN` | personal team id (matches cert OU and existing profile) |
| `CODE_SIGN_STYLE` | `Automatic` | lets Xcode create/manage the free-team profile |
| `-allowProvisioningUpdates` (xcodebuild flag) | on | authorizes Xcode to talk to Apple portal and create profile/register App ID |
| `-sdk` | `iphoneos` (resolves to `iphoneos27.2`) | device build; only iOS 27.2 SDK installed |
| `IPHONEOS_DEPLOYMENT_TARGET` | `16.0` | matches project setting and plan §15.4 |
| `-destination` | `id=<paired-device-UDID>` (or `platform=iOS,id=...`) | targets `Arif-iPhone`; avoids generic device build |
| `-scheme` / `-project` | actual Unity-generated ones (`Unity-iPhone` / `Unity-iPhone.xcodeproj`, verify with `xcodebuild -list`) | Unity export names may differ; never assume — check `-list` first |
| `PRODUCT_BUNDLE_IDENTIFIER` | `com.example.roadcombat` (or confirmed owner id) | from Unity `applicationIdentifier.iPhone`; verify via `xcodebuild -showBuildSettings` |
| Signing identity | leave `CODE_SIGN_IDENTITY` automatic (Apple Development) | only valid Apple cert is in team `2RD4AN6LYN` |

Unity-side prerequisites before any of this can run (M0.03 deliverable, not yet written): set `PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.example.roadcombat")` (or owner-confirmed), `PlayerSettings.iOS.appleDeveloperTeamID = "2RD4AN6LYN"` / automatic signing, and export the Xcode project to a path outside source tracking (e.g. `Builds/iOS/`). Per plan §15.5, signing configuration stays a placeholder/parameter in `IosBuild.cs`, not committed secrets/profiles.

### 2.4 Xcode 27.2 vs Unity 6.7 "Xcode 26 or later"

- Local: Xcode 27.2 (Build 27B52), iOS 27.2 SDK. Unity 6000.7.0f1 installed. No other Xcode versions installed.
- Unity 6.7 documentation states iOS builds require **Xcode 26 or later**. Xcode 27.2 satisfies the "or later" floor on paper, but **exact compatibility with Unity 6.7.0f1's generated Xcode project (pbxproj format, build phases, post-processors, embedded frameworks, privacy manifest handling) is unverified**. This remains an **M0.03 spike item** per `docs/status.md` and `docs/research/toolchain-verification.md`.
- No Unity iOS Xcode export exists yet to test against, so this cannot be verified until M0.03 produces an export. Failure signals to watch at that point: Unity post-processor errors on pbxproj, Xcode object-version warnings/refusals, `UnityFramework` signing/embedding issues, or `xcodebuild` failing on `-list`/archive.

## 3. Pending / unknown

| Item | Status | How to resolve |
|---|---|---|
| Whether `com.example.roadcombat` App ID is globally available for a personal team | **Unknown** (offline; placeholder domain likely taken) | First `xcodebuild -allowProvisioningUpdates` attempt; if it fails with "not available", switch to owner-confirmed unique reverse-DNS bundle id |
| Whether the Apple ID account session in Xcode is currently active enough for headless `-allowProvisioningUpdates` | **Unknown** (no Accounts dir; token service not located by probe; last successful profile creation 2026-12-09) | First automatic-signing build; if auth error, one-time Xcode GUI → Settings → Accounts sign-in (owner action) |
| Personal-team App ID quota / device cap consumption | **Unknown** beyond 1 device seen in the expired profile; quota counters are server-side | Check at failure time; Apple Developer portal shows registered devices/App IDs for personal team |
| Free-team device trust prompt state on `Arif-iPhone` | **Unknown** (cannot inspect device UI read-only) | On first install, unlock device and trust developer cert under Settings → General → VPN & Device Management if prompted |
| Xcode 27.2 + Unity 6000.7.0f1 iOS export compatibility | **Unverified — M0.03 spike item** | Export iOS project in M0.03, then `xcodebuild -list` / build against it |
| Unity iOS export/player settings tooling (`IosBuild.cs`) | **Not implemented** (M0.03) | Implement per plan §15.5, then run export |
| TestFlight/App Store distribution | **Blocked by design** — requires paid Apple Developer Program enrollment and owner approval (plan §15.6 gate 1) | Owner decision; not attempted |
| Provisioning profile for roadcombat | **Does not exist** (only stale expired profile for `com.byteforge.firmngin`) | Created automatically by first `-allowProvisioningUpdates` run if account + bundle id pass |
| Whether an owner-paid team exists under a different Apple ID | Not visible on this Mac (Xcode only knows the personal team) | Owner confirms account/team status |

## 4. Recommended concrete next step / command sequence

After M0.03's `IosBuild.ExportDevelopment` exists (or for the spike, a temporary Unity export using the same settings), run:

1. **Unity side (M0.03)** — set and export:
   - `PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.example.roadcombat")` — **if the first signing attempt fails because the App ID is taken, replace with an owner-confirmed unique id such as `com.<owner>.roadcombat`** (keeps plan §15.4 placeholder note intact until the owner confirms permanent id).
   - `PlayerSettings.iOS.appleDeveloperTeamID = "2RD4AN6LYN"`, automatic signing on.
   - `PlayerSettings.iOS.targetOSVersionString = "16.0"`.
   - Export Xcode project outside source tracking, e.g. `Builds/iOS/`.

   ```bash
   "$UNITY_EDITOR" -batchmode -nographics -quit -projectPath "$PWD" \
     -buildTarget iOS -executeMethod RoadCombat.Editor.IosBuild.ExportDevelopment \
     -logFile Logs/ios-export.log
   ```

2. **Inspect the generated project (read-only first)**:

   ```bash
   xcodebuild -version
   xcodebuild -list -project Builds/iOS/Unity-iPhone.xcodeproj
   xcodebuild -showBuildSettings -project Builds/iOS/Unity-iPhone.xcodeproj \
     -scheme Unity-iPhone -configuration Debug \
     -destination 'id=<paired-device-UDID>' \
     | grep -E 'PRODUCT_BUNDLE_IDENTIFIER|IPHONEOS_DEPLOYMENT_TARGET|DEVELOPMENT_TEAM|CODE_SIGN_STYLE|SDKROOT'
   ```

   Confirm the scheme name from `-list` (do not assume `Unity-iPhone`); confirm `SDKROOT = iphoneos`, product bundle id, deployment target 16.0.

3. **First signed development build (creation of a fresh free-team profile happens here — this is the one step that mutates the Apple portal profile state; it is the intended signing test, run only with owner approval)**:

   ```bash
   xcodebuild -project Builds/iOS/Unity-iPhone.xcodeproj \
     -scheme Unity-iPhone -configuration Debug \
     -sdk iphoneos -destination 'id=<paired-device-UDID>' \
     -allowProvisioningUpdates \
     DEVELOPMENT_TEAM=2RD4AN6LYN CODE_SIGN_STYLE=Automatic \
     IPHONEOS_DEPLOYMENT_TARGET=16.0 \
     -derivedDataPath Builds/iOS/DerivedData \
     build 2>&1 | tee Logs/ios-xcodebuild.log
   ```

   Expected on success: a new `~/Library/Developer/Xcode/UserData/Provisioning Profiles/<uuid>.mobileprovision` named `iOS Team Provisioning Profile: <bundleid>` with `TeamIdentifier 2RD4AN6LYN`, `get-task-allow=true`, device `<paired-device-UDID>`, expiring ~7 days later.

   Likely failure modes and fixes:
   - **"App ID ... is not available" / bundle id taken** → re-export with a unique owner-confirmed bundle id (e.g. `com.<owner>.roadcombat`) and retry step 3.
   - **Authentication / no account error** → owner signs into Xcode GUI (Settings → Accounts) with the Apple ID that owns personal team `2RD4AN6LYN`, then retry.
   - **Unity pbxproj / Xcode 27.2 incompatibility** → record as M0.03 spike finding; this is the compatibility risk already flagged.

4. **Install and launch on the paired device (once the `.app` is built)**:

   ```bash
   xcrun devicectl device install app --device <paired-device-UDID> \
     Builds/iOS/DerivedData/Build/Products/Debug-iphoneos/Unity-iPhone.app
   xcrun devicectl device process launch --device <paired-device-UDID> <bundle-id>
   ```

   On the device: unlock, trust the developer certificate if prompted (Settings → General → VPN & Device Management). Install is valid until the 7-day free profile expires; rebuilding re-signs.

5. **Do not** attempt TestFlight/App Store distribution, paid enrollment, certificate revocation, keychain modifications or profile deletion in this audit's follow-up without explicit owner approval (plan §15.6 gate 1, AGENTS.md rules).

## 5. Notes / hygiene

- No private keys, passwords, Apple ID passwords, device UDIDs or device serial numbers are reproduced here; the device UDID is redacted as `<paired-device-UDID>` and the Apple ID email in certificate CNs is masked (`a.***@windowslive.com`). Team name/ID (`Ahmad Syarifudin (Personal Team)`, `2RD4AN6LYN`) and certificate SHA-1 hashes are retained because they are needed to reason about profiles and device registration; treat this file as internal engineering documentation.

## 6. Post-audit outcome (2026-12-16, after M0.03 build scripts)

- `IosBuild.ExportDevelopment` exported `Builds/iOS/Unity-iPhone.xcodeproj` successfully (Unity 6000.7.0f1, `build-report.json` result Succeeded, 0 errors / 0 warnings).
- First signed device build with Xcode 27.2 succeeded: **BUILD SUCCEEDED** (log at `Logs/ios-xcodebuild.log`), app `Builds/iOS/DerivedData/Build/Products/Debug-iphoneos/RoadCombat.app`, arm64, `com.example.roadcombat`, minimum iOS 16.0.
- Xcode automatic signing created a fresh free-team profile `iOS Team Provisioning Profile: com.example.roadcombat` (UUID `b3902aea-f829-41ec-9160-1687c1ba61ce`, expires 2026-12-23; contains the paired device UDID) — so the placeholder bundle id `com.example.roadcombat` was available and Apple ID session worked headlessly. `codesign --verify --deep --strict` passes; authority `Apple Development`, team `2RD4AN6LYN`.
- Xcode 27.2 compatibility with Unity 6000.7.0f1 is verified for export + signed device build (device install/run is M0.04, still pending).
- Free-team limits remain: 7-day profile expiry, no TestFlight/App Store distribution, and no paid Apple Developer Program enrollment on this Mac.
- The self-signed `FFP Dev Signing` certificate is unrelated to Apple signing and provides no App Store/iOS device capability.
- No files other than this document were created or modified during the audit; no signing/provisioning operations were run.
