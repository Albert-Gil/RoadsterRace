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

## U1.2.2 Windows export and private transfer preflight

[Q128 and acceptance criteria](../docs/plans/pending/unity-u0-u1-delivery.md#u122--hybrid-ios-build).
Use Windows PowerShell, Python 3.11+ with its standard library, Git and Unity CLI 1.3.0.
The pinned Editor with iOS Build Support must already be activated locally. The shell tests use Git Bash.
Run from a clean main checkout. Adjust the Python executable path for your installation.

```powershell
$python = "$env:LOCALAPPDATA\Programs\Python\Python312\python.exe"
git fetch origin main
& $python -B unity/Tools/test_hybrid.py
& $python -B unity/Tools/export_ios.py
```

The exporter accepts clean local main ahead of origin for pre-push checks. It imports the exact committed
Assets, Packages and ProjectSettings into a new ignored `unity/Builds/hybrid-*` directory. It compares all
project bytes after each Unity invocation except the ignored, machine-local PackageManager.policy.
A successful run ends with the archive size and SHA-256. Only that run's `export.zip` is eligible for
further verification. Never reuse an earlier run after a failure. Keep the entire folder private.
Each import retains a Library, raw logs, NUnit XML, build report, source and export. Allow 10 GiB free.
Only the generated Xcode tree (excluding the separate Burst debug output) and fixed provenance go in the
archive. Limits are 10,000 files, 512 MiB each, 2 GiB total and 1 GiB compressed. Windows checks ARM64
Mach-O headers for IL2CPP, its compiler and Bee. Execution and SDK compatibility still need macOS.

### U1.2.2 transfer gate

The public repository's default workflow token has read access. [Draft listings require push access](https://docs.github.com/en/rest/releases/releases#list-releases).
The [asset endpoint](https://docs.github.com/en/rest/releases/assets#get-a-release-asset) names Contents read,
which alone does not establish access to a draft. The [Actions artifact API](https://docs.github.com/en/rest/actions/artifacts)
does not accept an ordinary local upload. Test the actual combination with harmless text before considering any source transfer.

**Blocked at private transfer (2026-12-15).** The owner confirmed quota. [Run 49546643046](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49546643046)
at `a3b2dab` passed the exact owner and main checks on macos-26-arm64. Both anonymous download paths
returned 404 and the authenticated owner retrieved the exact 36 bytes. The runner received HTTP 403 with
`contents: read`. Deletion checks returned 404 for the draft and asset. No generated source was uploaded.
Keep this gate closed until an owner-approved transfer passes. Repeating the same read-only probe is useful
only if access changes. GitHub grants [token permissions at job or workflow scope](https://docs.github.com/en/actions/tutorials/authenticate-with-github_token).
Any proposed write permission needs owner approval and isolation from the build.

Only after the owner has checked quota and authorized the probe, from a clean, freshly fetched GitHub main
with the owner's existing GitHub CLI session, run

```powershell
& $python -B unity/Tools/probe_transfer.py --owner-quota-confirmed
```

This creates an unpublished, uniquely named draft with one fixed text file. It requires anonymous API and
browser requests to return 404, verifies the owner's download, then dispatches the read-only macOS probe.
The workflow accepts only the owner on exact main and compares the download with the known text.
The local command waits up to ten minutes, deletes only its matching draft and checks the draft and asset
are gone. GitHub provides no automatic expiry here. After interruption or a cleanup failure, check the
printed draft ID in Releases and remove only that unpublished probe. Never publish it. No export upload,
Xcode compile or IPA is enabled at this gate. A failed read requires owner disposition before widening access.

## Owner gate: Mac build and Sideloadly install (U1.2)

The full Mac build is optional under Q128. The owner install and launch check applies to either route.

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
