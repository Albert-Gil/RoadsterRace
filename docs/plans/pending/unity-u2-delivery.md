# U2 · Portable core delivery plan (C# simulation, gameplay performance gate)

Status: **proposed, written by Netcode in the NET-02.1 turn (2026-12-17); the PM reviews and queues the rows.** U2 started
when the owner closed U1 (Q155 A, 2026-12-17). This plan does not change rules, compiler, track versions, the live room
protocol or `src/core`.
Parent: [native Unity migration](native-unity-migration.md#migration-packages-and-gates), package U2 and
[NET-02](native-unity-migration.md#net-02--deterministic-c-core-part-of-u2). Related:
[U0/U1 delivery](unity-u0-u1-delivery.md), [U1.8 review](../../reviews/2026-12-16-claude-u1-8.md),
[ADR-0011](../../adr/0011-unity-netcode-inputs-plus-checkpoints-bake-off-net-vs-photon.md),
[ADR-0012](../../adr/0012-unity-ios-baseline.md), [`dotnet/README.md`](../../../dotnet/README.md).

## Goal

Port the authoritative offline simulation to C# in the engine-free `RoadsterRace.Core` assembly so that Unity, the
.NET room server and Linux CI all run the same code, and prove on the iPhone that the real simulation fits the
performance budgets before any presentation work (U3) starts. Unity rigid-body behaviour is never substituted.

## Tasks

IDs follow the existing codes; rows already defined elsewhere are linked, not restated.

| ID | Role | Work | Verification | Blocked by |
| --- | --- | --- | --- | --- |
| NET-02.1 | Netcode | Pure C# library and .NET test project on Linux CI. **Implemented 2026-12-17** (see [NET-02.1 record](#net-021-record-2026-12-17)). | CI job `Core on Linux .NET (NET-02.1)` green | U1 |
| U2.0 | Unity | Instrumentation (U1.8 F6), [row in the U0/U1 plan](unity-u0-u1-delivery.md#u1-tasks--feasibility). Starts after NET-02.1 (Q155 A). | EditMode tests; exports carry the new fields | NET-02.1 |
| NET-02.2a | Netcode | Port one car ([migration plan row](native-unity-migration.md#net-02--deterministic-c-core-part-of-u2)). Needs the re-recorded corpus reference below. | Single-car corpus matches tick by tick | NET-01.3, NET-02.1, U2.R |
| NET-02.2b | Netcode | Multi-car stepping and contacts; decides contact v3 and the 3 s ghost for the corpus (Q149 A); carries [GAME-06.3](starting-ghost-duration.md). | Multi-car corpus matches | NET-02.2a |
| NET-02.2c | Netcode | Race rules: laps, finish, standings, points, GP rounds. | Corpus results and standings match | NET-02.2b |
| NET-02.4 | Netcode | State hash and compact checkpoint format per NET-01.2. | Round-trip and size tests (under 1.5 KB) | NET-02.2b |
| U2.R | Netcode (with Developer for the JavaScript twin) | Re-record the corpus reference from a JavaScript twin of the shared C# `sin`, `cos`, `atan2`, `exp`, `Min`, `Max` (Q146 A). The live web game keeps its own math. | Twin and C# agree bit for bit on the U1.6 probe; corpus committed under `fixtures/net/` | NET-02.1 |
| U2.1-G | PM + Owner (Unity runs) | Mandatory gameplay performance gate before U3, [row in the U0/U1 plan](unity-u0-u1-delivery.md#u1-tasks--feasibility). | Owner decision recorded; failure blocks U3 | U2.0, NET-02.2a–c |
| NET-02.3 | Netcode / Owner | Cross-device determinism probe; floats versus fixed-point by the Q-NET-4 rule; F10 wording below. | Divergence report per device; owner decision recorded | NET-02.2a, U1 |

**Not yet broken down (PM, before queuing):** the CPU drivers (`COMPUTER_VERSION` 4), route compilation (compiler 21),
track and collision-footprint data import, and recovery and hazards parity. The migration plan's U2 row includes them
but no NET-02 row covers them, so each needs its own ID, fixtures and parity-matrix rows before U2.1-G can claim "the
real simulation and CPU drivers".

## U2.1-G gate (carried from the migration plan, U1.8 F1 and F4)

- **Protocol:** the U1.7 protocol (12 minutes, Tahoe Medium, four cars, portrait, ProMotion-on `capped-60` build) with
  the ported C# simulation and CPU drivers moving the cars, not replayed trajectories.
- **Evidence:** frame timing, CPU and GPU timing (U2.0 instrumentation), ten-minute memory, thermal state, cold launch
  (U1 baseline 2609–2775 ms) and time to first stable frame. Compared with the U1 rendering budgets (Medium, 60 fps,
  245–346 MiB, nominal thermal) and the U0.10 web Tahoe Medium figure (48.3 fps). Record in `docs/benchmarks/`.
- **Failure blocks U3.** The gate is passed only by an owner decision recorded in the decision log.
- **Owner question (PM assigns the Q number):** the U1 budgets are rendering-only. State the gameplay pass thresholds
  before the run (for example "no worse than the U1 budgets"); Netcode proposes none and does not infer them.

## F10 determinism rule (U1.8, accepted by the PM 2026-12-16)

- NET-02.3 stays the simulation determinism gate.
- An Android IL2CPP probe run is a U7 entry criterion.
- Any Unity or Xcode version change reruns the iPhone math probe before it is accepted (the probe and its comparison
  tool are `unity-math-probe.yml` and `tools/duel-audit/math-probe.mjs`).
- Netcode confirms this wording when it takes NET-02.3.

## NET-02.1 record (2026-12-17)

- **Where:** top-level [`dotnet/`](../../../dotnet/README.md): `RoadsterRace.Core` (`netstandard2.1`, C# 9) compiles
  `unity/Assets/RoadsterRace/Core/**` in place, so Unity and CI share one source; `RoadsterRace.Core.Tests` (`net10.0`,
  xunit). Nothing under `unity/` changed.
- **Pin (ADR-0011, Q-NET-3):** .NET 10 LTS; CI `10.0.x`; NuGet versions pinned with lock files and a locked-mode
  restore; no `global.json` (explained in the README).
- **CI:** `.github/workflows/dotnet-core.yml` (restore locked, build with warnings as errors, test; no secrets, no
  deployment; runs on `dotnet/**`, the Core sources and the workflow file).
- **Tests (11):** library identity; no `UnityEngine` or `UnityEditor` reference in Core sources, and the asmdef keeps
  `noEngineReferences`; the math probe is repeatable in one process; probe hash order sensitivity; `DrawingTrace`
  encoding and invalid sequences; `Replay` interpolation and invalid columns. Negative controls: a `UnityEngine`
  string literal fails the guard test and a `using UnityEngine;` fails the `netstandard2.1` build.
- **Adding files (NET-02.2 onward):** new Core files go in `unity/Assets/RoadsterRace/Core/` with a Unity `.meta` file;
  they are compiled by Unity and by `dotnet/` automatically.
