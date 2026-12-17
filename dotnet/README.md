# Pure C# Core and .NET tests (NET-02.1)

The Unity `RoadsterRace.Core` assembly (`unity/Assets/RoadsterRace/Core`, `noEngineReferences`) built and tested as a
plain .NET library on Linux, with no Unity installed. This is the base for the deterministic simulation port
(NET-02.2a–c), the .NET room server (NET-03.1) and the cross-device probe (NET-02.3).

## Layout

| Path | What |
| --- | --- |
| `RoadsterRace.Core/` | `netstandard2.1` library. It compiles the Unity Core sources **in place** (one source of truth, no copies). `netstandard2.1` is the API level Unity uses on device ([ADR-0012](../docs/adr/0012-unity-ios-baseline.md)), so an API Unity lacks fails this build. |
| `RoadsterRace.Core.Tests/` | xunit tests on `net10.0`. |
| `Directory.Build.props` | C# 9 (Unity 6's level), warnings as errors, NuGet lock files. |
| `RoadsterRace.slnx` | Both projects. |

New simulation files go in `unity/Assets/RoadsterRace/Core/` (with their Unity `.meta` files) and are picked up here
automatically. Tests, tools and anything that needs a .NET-only API stay outside `Assets/`.

## Version pin (ADR-0011, Q-NET-3)

- Runtime and test target: **.NET 10 (LTS)**, `net10.0`; CI installs `10.0.x` with `actions/setup-dotnet`.
- Library target: `netstandard2.1`; language: C# 9.
- NuGet packages are pinned in the project files and in `packages.lock.json`; CI restores with `--locked-mode`.
- There is no `global.json`: a strict 10.0 SDK pin would break machines that only have a newer SDK (the SDK builds
  `net10.0` and the 10.0 runtime runs it). Change the pin here, in the two project files and in
  `.github/workflows/dotnet-core.yml` together.

## Run it

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace\dotnet
dotnet restore RoadsterRace.slnx --locked-mode
dotnet build RoadsterRace.slnx -c Release --no-restore
dotnet test RoadsterRace.slnx -c Release --no-build
```

Expected last line: `Passed!  - Failed: 0, Passed: 11 ...`.

## Rules for NET-02.2 onward

- **Determinism (F10, U1.8):** corpus hashes must match tick by tick. NET-02.3 is the simulation determinism gate. An
  Android IL2CPP probe run is a U7 entry criterion, and any Unity or Xcode version change reruns the iPhone math probe
  before it is accepted. The cross-machine math probe stays in `unity-math-probe.yml`.
- Use the shared C# `sin`, `cos`, `atan2`, `exp`, `Min` and `Max` from the
  [U1.6 report](../docs/benchmarks/2026-12-15-u1-6-float-determinism.md) (Q146 A), never the platform's.
- Unity may be absent from CI forever: nothing here may reference `UnityEngine` (a test enforces it).
