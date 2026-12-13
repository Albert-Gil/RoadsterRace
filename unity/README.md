# Roadster Race — Unity client (U1)

Native iPhone/iPad feasibility project. Configuration and rules: [ADR-0012](../docs/adr/0012-unity-ios-baseline.md),
[Unity role](../docs/roles/unity.md), [U0/U1 plan](../docs/plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility).
The web client in `src/` stays the reference until native cutover.

## Layout

| Path | Contents |
| --- | --- |
| `Assets/RoadsterRace/Core/` | `RoadsterRace.Core`: pure C#, `noEngineReferences: true`, no package references. Future NET-02 library; no game logic yet |
| `Assets/RoadsterRace/Runtime/` | `RoadsterRace.Runtime`: Unity adapters; depends on Core only. `BootstrapInfo` labels the build and outlines the safe area |
| `Assets/RoadsterRace/Editor/` | Editor only. `ProjectSetup.Apply` applies the ADR-0012 baseline; `BuildIOS.Build` exports the Xcode project |
| `Assets/RoadsterRace/Tests/` | EditMode (configuration and assembly boundaries) and PlayMode (bootstrap scene) tests |
| `Assets/RoadsterRace/Scenes/Bootstrap.unity` | The only scene in the build |
| `Assets/RoadsterRace/Settings/` | URP asset (Forward, LDR, no post effects), renderer, global settings |
| `Tools/build-ios-mac.sh` | Unsigned iOS build on a Mac: Unity export, `xcodebuild`, app checks, IPA, evidence |

Pinned Editor: **6000.3.30f1** (`ProjectSettings/ProjectVersion.txt`) with iOS Build Support. Packages are exact
versions in `Packages/manifest.json`, resolved in `Packages/packages-lock.json`. Text serialization, visible meta
files; move assets with their `.meta` files. `Library/`, `Builds/`, IDE files and `PackageManager.policy` are ignored.

## Commands

Run from the repository root. `UNITY` is the Editor executable, for example
`/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity` on a Mac or
`C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe` on Windows.

```sh
# Tests (results are NUnit XML)
"$UNITY" -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults unity/Builds/editmode.xml
"$UNITY" -batchmode -nographics -projectPath unity -runTests -testPlatform PlayMode -testResults unity/Builds/playmode.xml

# Xcode project export only (works on Windows with iOS Build Support; no app binary)
"$UNITY" -batchmode -nographics -quit -projectPath unity -buildTarget iOS \
  -executeMethod RoadsterRace.EditorTools.BuildIOS.Build -buildOutput Builds/ios/xcode -buildSummary Builds/ios/unity-build.json

# Full unsigned build on a Mac (Xcode 26, iPhoneOS 26 SDK); add --with-tests to run both test suites first
unity/Tools/build-ios-mac.sh --with-tests
```

The Mac script writes `unity/Builds/ios/RoadsterRaceU1-unsigned.ipa`. Install it with Sideloadly
and a free Apple ID (seven-day refresh). Only share `unity/Builds/ios/evidence.txt`, which records
fixed stage names, exit codes and the final result. Check that the current run passed before using it.
Preflight failures leave the previous report untouched. A bootstrap failure may have no log.

Keep `unity/Builds/ios-diagnostics.log`, `unity/Builds/ios/*.log`, XML and JSON private. Read the
diagnostics log locally for versions, commit, test counts, disk usage, app checks and IPA SHA-256.
It is overwritten when the next run opens it, even if preflight later fails.

## Owner gate: Mac build and Sideloadly install (U1.2)

Windows can import, test and export but cannot compile the app. On the Mac, use a fresh clone of `main`;
never copy a Windows checkout (CRLF scripts fail in bash; `.gitattributes` keeps `*.sh` LF in new checkouts).

1. Once: Unity Hub signed in with the Personal licence, Editor 6000.3.30f1 with iOS Build Support, Xcode 26
   with the iPhoneOS 26 SDK (`xcodebuild -runFirstLaunch` after installing Xcode). Have about 20 GB of free disk.
2. Build in Terminal:

   ```sh
   git clone https://github.com/Albert-Gil/RoadsterRace.git ~/RoadsterRace 2>/dev/null || git -C ~/RoadsterRace pull --ff-only
   cd ~/RoadsterRace && git status --short -- unity && git log -1 --oneline
   unity/Tools/build-ios-mac.sh --with-tests
   cat unity/Builds/ios/evidence.txt        # last line must be: result: PASS
   shasum -a 256 unity/Builds/ios/RoadsterRaceU1-unsigned.ipa
   ```

3. Sideloadly: connect the iPhone 16 Pro Max by cable, choose `RoadsterRaceU1-unsigned.ipa`, sign with a free Apple ID.
   On the iPhone allow the profile (Settings › General › VPN & Device Management) and turn on Developer Mode if
   asked (Settings › Privacy & Security, then restart). Launch Roadster Race U1: the bootstrap scene shows the
   build label and safe-area outline in portrait and both landscapes.
4. Report to the agents: commit, `evidence.txt` contents, IPA SHA-256, device model and iOS version, installed
   (yes/no), launched (yes/no), and any crash. Keep logs, the Apple ID and Sideloadly details private.

Hosted CI (`.github/workflows/unity-ios.yml`, manual, exact case-sensitive `refs/heads/main` only) stops at licence
activation until U1.2.1 has a supported unattended Personal activation provisioned by the owner. Never commit licence files, Hub sessions,
passwords or signing material.
