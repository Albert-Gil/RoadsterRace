# NET-02.3.3 · Determinism across Linux, the Unity Editor and iPhone: ordinary floats are kept

**Status: complete 2026-12-22. 80 of 80 recorded races match on every platform measured, with 0 divergences. The C# core keeps
ordinary 64-bit floats (Q-NET-4, under owner decision Q189 A).**
[Plan row](../plans/pending/unity-u2-delivery.md#determinism-evidence-unity-integration-gate) ·
[ADR-0011](../adr/0011-unity-netcode-inputs-plus-checkpoints-bake-off-net-vs-photon.md) · [U1.6 math probe](2026-12-15-u1-6-float-determinism.md)

## Results

Each platform replays the same 80 races: 46 of `corpus-u2` (119,532 tick hashes) and 34 of `solo-u2` (75,083, with CPU drivers).

| Platform | Runtime | Commit | Races | Tick hashes | CPU presses | Divergences |
| --- | --- | --- | ---: | ---: | ---: | ---: |
| Linux x64 | .NET 10.0.16, Ubuntu 24.04.5 | `335eb28` | 80 of 80 | 194,615 | 195 | 0 |
| Linux ARM64 | .NET 10.0.16, Ubuntu 24.04.5 | `335eb28` | 80 of 80 | 194,615 | 195 | 0 |
| Unity Editor, Windows x64 | Unity 6000.3.30f1, Mono | [NET-02.3.2.1](../plans/pending/unity-u2-evidence.md#net-02321-verification-2026-12-22) | 80 of 80 | 194,615 | 195 | 0 |
| iPhone 16 Pro Max, ARM64 | Unity 6000.3.30f1, IL2CPP, Xcode 26.6, iOS 27.2.1 | `c3f929f` | 80 of 80 | 194,615 | 195 | 0 |

- **Negative controls.** Each Linux leg and the iPhone run also replayed four broken cases (two altered hashes, one removed CPU press, one missing
  race) and listed exactly those four.
- **iPhone Live races.** Four races stepped on the main thread also matched, at 132 sampled ticks and at the end.

### What was checked in this turn

| Source | Check |
| --- | --- |
| Linux | Reports downloaded from [run 51128184947](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51128184947) and read. It is newer than the first run ([50956404364](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50956404364)), so it includes the number reader fixed since then |
| Editor | [Committed export](results/net-02-3-2/editor-mono-2026-12-22.json) checked again with `corpus-result.mjs` against `fixtures/`: 0 divergences |
| iPhone | **Read from the record, not recomputed.** The owner keeps the raw export; the repository has the [checker output](results/net-02-3-2/checker-output.txt) and [SHA-256 values](results/net-02-3-2/exports.sha256) from NET-02.3.2.4 |
| Code since the iPhone build | In `Core/`, only `Diagnostics/` changed between `c3f929f` and `335eb28`. In `fixtures/`, only the race README and its checksum changed |

## Divergence found and fixed on the way

The first full Editor run matched only 63 of 80 races. Unity's `double.Parse` read 13 numbers of the track contracts one unit off in the last
place. `TrackContractReader` now corrects them (Q185, [details](../plans/pending/unity-u2-evidence.md#net-02321-verification-2026-12-22)).
The arithmetic was not at fault, and the math probe could not have found this. Only the full corpus did.

## Decision: ordinary floats

- **Rule (Q-NET-4).** Keep floats if checkpoint corrections caused by device differences stay under 1 cm at p99.
- **Result.** `stateHash` covers every field of its version 1 snapshot as raw 64-bit values, without rounding ([contract](../NET_PROTOCOL_V1.md#8-state-hash-and-snapshot-statehash-1)).
  Equal hashes at all 194,615 ticks therefore mean a correction of 0 m at every percentile in these races.
- **Corrected 2026-12-23 (audit finding F4, AUD-01.1.2).** This report said the hash covers every state field. It leaves out the pace limit of each CPU driver, so one equal
  hash does not show that a Solo race can continue from that snapshot; `CompactCheckpoint` stores the pace and can. The decision stands: every tick was
  compared, so a pace difference that changed how a car drives would show in the hashes that follow.
- **Owner decision.** Q189 A keeps floats without another question when the iPhone shows 0 divergences. That condition is met. Fixed-point is not needed.
- **Condition.** This holds because the core uses the shared math of Q146 A. The iPhone's own `sin`, `cos`, `atan2`, `exp`, `min` and `max` still
  differ from .NET, so simulation state must never depend on them. A text search found one platform `Math.Min` on doubles that feeds the simulation, in
  [`PlannedGrip.At`](../../unity/Assets/RoadsterRace/Core/Computer/PlannedGrip.cs). It is harmless: the result only becomes a whole-number index. `FixedStepClock.Alpha`
  and `Replay.cs` also use them, but only for display.

## F10 wording, confirmed

The three obligations accepted on 2026-12-16 stand. The [rule](../plans/pending/unity-u2-delivery.md#f10-determinism-rule-u18-accepted-by-the-pm-2026-12-16)
now also says how to run the iPhone part, because the separate Math probe button of U1.6 is no longer in the app. **Stats › Corpus** runs the same
probe, and `corpus-result.mjs` checks it.

**Adopted by the owner the same day (Q194 A), after this report recommended it:** require all 80 races, not only the math probe, after a Unity or Xcode change and for
Android at U7. The number-reading fault above is the reason. On the iPhone it adds no work, because one button runs both (116 s).

## Limits and remaining risks

| Not shown | Why it matters | Covered next by |
| --- | --- | --- |
| iPad | ADR-0011 names it; deferred by the owner (Q154) | U1.7.2 or U5 |
| Android IL2CPP | Other compiler target and CPUs | F10, before U7 acceptance |
| The real server host | Linux was measured on GitHub runners, not on Render | NET-03 bake-off |
| Other iPhone models, repeat runs | One phone, one full Corpus run | Each later Corpus run |
| Other Unity, Xcode or .NET versions | A compiler may start to fuse multiply and add, or a library may change | F10 for Unity and Xcode; CI replays the corpus when the core, `dotnet/` or the fixtures change, but not on a .NET update alone |
| Longer races | The corpus has at most 2 laps, 6 cars and 4,424 ticks; the game allows 6 laps | Not planned; a longer race could be added to the corpus |
| Behavior outside the corpus | 696 contacts, 130 recoveries and 24 hazard crashes are recorded; the CPU set has no hazard crash | NET-03; new corpus recordings if a gap matters |
| Network play | Every platform replays the same inputs offline. Late or lost inputs still cause corrections, whatever the arithmetic | NET-03, Q-NET-7 thresholds |

- **Corpus used.** ADR-0011 names the NET-01.3 corpus. Its hashes come from the browser's own math, so Q146 A replaced it with the re-recorded sets above.
- **The gate build has not run on an iPhone.** The `335eb28` IPA is only a candidate. U2.1-G requires deterministic parity on its own build.
- **New risk to watch in code.** Any new decimal parsing, platform math call or 32-bit float in the core can break parity on one platform only.

## Reproduce

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
gh run download 51128184947 -D "$env:TEMP\net-02-3-3"
Get-Content "$env:TEMP\net-02-3-3\net-02-3-report-arm64\report.md"
dotnet run -c Release --project unity\Tools\MathProbe -- "$env:TEMP\probe.json"
node unity\Tools\corpus-result.mjs docs\benchmarks\results\net-02-3-2\editor-mono-2026-12-22.json "$env:TEMP\probe.json" --any-runtime
```

The last line must print `result: 0 DIVERGENCES`. For the iPhone, use the owner's `corpus.json` without `--any-runtime`.
