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

The Mac script writes `unity/Builds/ios/RoadsterRaceU1-unsigned.ipa` and a sanitized `evidence.txt` (commit, tool
versions, disk, build result, bundle ID, minimum iOS, architectures, signature checks, IPA SHA-256). Share the
evidence file; keep the `.log` files private. Install the IPA with Sideloadly and a free Apple ID (seven-day refresh).
Raw Unity and Xcode output goes only to `unity/Builds/ios-diagnostics.log` and `unity/Builds/ios/*.log`. A failure
prints and records only `FAIL: stage=<id> exit=<code>`; read the private logs locally for details. `evidence.txt` is
rewritten after preflight passes, so a preflight failure (wrong `UNITY_EDITOR`, Xcode or SDK) keeps the previous file.

Hosted CI (`.github/workflows/unity-ios.yml`, manual, exact case-sensitive `refs/heads/main` only) stops at licence
activation until U1.2.1 has a supported unattended Personal activation provisioned by the owner. Never commit licence files, Hub sessions,
passwords or signing material.
