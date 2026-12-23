# AUD-01.1.6 · Memory allocated while racing, before and after

2026-12-23, Claude Code (Netcode), for audit finding [F3](../reviews/2026-12-22-codex-audit-01-1.md#findings) and the
[Core turn](../plans/pending/unity-u3-delivery.md#core-turn-aud-0116-and-aud-0112). Before: `51d7899`. After: `6419e0d`, `3c93bb8`, `aef37e7`.

**Result: a warmed racing tick allocates 0 B** on .NET and in the Unity Editor, in all 80 recorded races. It was 1.4 to 10.5 KB on .NET, depending on the circuit.
All 80 races still match and the step takes the same time. **Not yet measured on an iPhone.**

"Tick" means presses, CPU drivers, `LocalRace.Step` and `DrainEvents`. "Warmed" means the same race ran once before.

## .NET

Owner's PC (i7-11800H, 8 cores, 16 threads, Windows 11 26300), .NET 10.0.16 x64, `GC.GetAllocatedBytesForCurrentThread`. Average bytes per tick over all races of a circuit:

| Circuit | Races | Ticks | Before, all | CPU drivers | Step | Events | Largest tick | After, all |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| `canyon-south-rim` | 7 | 20,903 | 9,309 | 45 | 9,230 | 35 | 36,312 | 0 |
| `capitan-yosemite` | 7 | 16,808 | 4,804 | 64 | 4,704 | 36 | 21,040 | 0 |
| `coastal-launch` | 12 | 19,294 | 1,393 | 5 | 1,353 | 35 | 8,664 | 0 |
| `golden-gate` | 10 | 21,725 | 1,848 | 3 | 1,809 | 36 | 8,984 | 0 |
| `la-nights` | 7 | 19,775 | 4,533 | 7 | 4,491 | 35 | 22,544 | 0 |
| `lax` | 7 | 26,659 | 9,007 | 31 | 8,941 | 35 | 38,832 | 0 |
| `orbital-launchyard` | 7 | 14,046 | 1,822 | 16 | 1,771 | 35 | 9,232 | 0 |
| `san-diego-fleet` | 8 | 18,654 | 10,478 | 133 | 10,310 | 36 | 30,680 | 0 |
| `santa-monica` | 8 | 21,725 | 4,171 | 15 | 4,121 | 35 | 23,608 | 0 |
| `snowy-tahoe` | 7 | 14,946 | 2,943 | 15 | 2,893 | 36 | 15,320 | 0 |
| **All** | **80** | **194,535** | 1,027,789,568 B in total | | | | | **0 B in total** |

**By the audit's method** (`RaceHost` with the Tahoe pack, bytes per warmed race). The before figures equal the audit's exactly.

| Solo race | Before | of which race ticks | After | of which race ticks | Left: recording check |
| --- | ---: | ---: | ---: | ---: | ---: |
| Easy | 6,646,024 | 6,377,272 | 161,600 | 0 | 161,600 in 31 ticks |
| Normal | 6,833,104 | 6,547,824 | 175,352 | 0 | 175,352 in 34 ticks |
| Hard | 6,779,608 | 6,494,416 | 175,360 | 0 | 175,360 in 34 ticks |

## Unity Editor

Unity 6000.3.30f1 (Mono), Profiler capture of the three Tahoe Solo races with four cars, `GC.Alloc` samples under each marker:

| Marker | Bytes | Calls |
| --- | ---: | ---: |
| Race tick | **0** | 5,746 |
| Race tick with a recording check (diagnostic) | 545,696 | 99 |
| Warm-up race | 719,936 | 3 |
| Control: one deliberate array | 96 | 1 |

A second test counts allocations over whole warmed races: 0 in the 194,535 ticks of all 80 races. In every EditMode run it covers one Solo race per circuit
(22,469 ticks) and also calls `RaceStandings.Fill` on each tick, as a race screen does (AUD-01.1.6.1): 0 as well. The 80-race Editor run was made before that call was added.

**Not counted, by the [plan's rule](../plans/pending/unity-u3-delivery.md#memory-allocation-while-racing-f3-q216-a):** line compiling and CPU planning, creating a race, the
warm-up, and the check against the recording on every 60th tick and the last. A normal race in U3 makes no recording check.

## What allocated

1. **`foreach` over `IReadOnlyList`** in the road, support and barrier queries: an enumerator each time. The largest source on most circuits, and why Fleet and Canyon were highest.
2. **14 scratch arrays** per step, plus lists and pair-key strings in the contact code. They now belong to one race (`StepBuffers`).
3. **Events:** classes and a new list per tick. They are now structs in a list the race reuses.
4. **Work left until mid-race:** CPU grip tables, distances to branches, lap-time arrays, growing dictionaries. It now happens before the start.
5. **An eight-value tuple, in Unity only.** After 1 to 4, .NET showed 0 B while the Editor still showed about 1,760 B per tick: Mono boxed the eighth value (24 B) on
   each `LocateRoad` call. A named struct removed it. **So a 0 on .NET does not prove a 0 in Unity;** `RaceAllocationTests` checks the Editor.

## Results and speed

- **Same races.** 80 of 80, all 194,615 tick hashes and 195 CPU presses: Windows x64, Linux x64 and arm64 ([run 51297011234](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51297011234)), and the Editor.
- **0 B in CI too.** `AllocationTests` passes on Linux x64 and arm64 in the same run.
- **Races at once.** Two races on one circuit, in turn on one thread and on two threads, give the hashes they give alone (ten circuits).
- **Step time is level.** Eight runs in balanced order (before, after, after, before, twice), fastest of four repeats, µs per step:

| | Before | After |
| --- | --- | --- |
| Solo step, 34 races | 145.90, 145.49, 146.01, 146.96 (mean 146.1) | 143.45, 146.64, 145.34, 148.88 (mean 146.1) |
| Replay, 46 races | 88.16, 87.04, 86.48, 86.09 (mean 86.9) | 88.09, 87.15, 87.31, 87.13 (mean 87.4) |
| CPU drivers, 34 races | 0.76, 0.72, 0.86, 0.72 | 0.40, 0.43, 0.42, 0.42 |

  An earlier, unbalanced comparison had suggested a Solo step about 4% slower (148.2 and 151.5 against 139.9 to 146.7). The balanced runs do not show it. The 0.5% on the replay is
  smaller than the spread between runs.

## Limits

- **iPhone (IL2CPP) not measured** with this Core, neither memory nor the 80 races. The iPhone results of 2026-12-22 and 2026-12-23 are for the Core before this change. IPA A
  (U3.1.5) is the first iPhone build with it. U3.2.7 measures the whole racing loop in Unity, and session E (U3.6.4) runs the full Corpus on the phone.
- The .NET counter can add the unused rest of an allocation block (up to 8 KB) to a tick when the background collector runs. The tool and the test close the block first; without
  that, some runs showed one or two stray ticks.
- No "before" was taken in the Editor on the old code. All before figures here, like the audit's, are from .NET.
- **How the before figures were made.** The old commit has no `allocations` command. The table is from a build of the first version of the tool with the old Core, which did not yet
  close the allocation block. Repeated with the final tool on the old Core (second block below): 1,027,780,680 B in total, 0.001% less, and the same three `RaceHost` totals.

## Commands

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- allocations
dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- solo --repeat 4
dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- replay --repeat 4
$env:ROADSTER_PROFILE_OUT = "$PWD\unity\Builds\aud-01-1-6-profile.data"
unity test unity --editor-version 6000.3.30f1 --timeout 3000 --non-interactive --mode EditMode --filter RaceAllocationTests --output unity\Builds\alloc.xml -- -nographics
Remove-Item Env:ROADSTER_PROFILE_OUT
Get-Content unity\Builds\aud-01-1-6-profile.json
```

To repeat the before figures, put the final tool on the old Core in a separate folder:

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
$old = Join-Path $env:TEMP 'roadster-old-core'
New-Item -ItemType Directory -Force $old | Out-Null
git archive --output "$old\old.tar" 51d7899 dotnet unity/Assets/RoadsterRace fixtures
tar -xf "$old\old.tar" -C $old
git archive --output "$old\tool.tar" aef37e7 dotnet/RoadsterRace.Divergence/Allocations.cs dotnet/RoadsterRace.Divergence/Program.cs
tar -xf "$old\tool.tar" -C $old
Set-Location $old
dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- allocations
```

With `ROADSTER_PROFILE_OUT` set, the test covers all 80 races and writes the capture (about 12 minutes); without it, one race per circuit (about 105 s).
