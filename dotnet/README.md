# Pure C# Core and .NET tests (NET-02.1)

The Unity `RoadsterRace.Core` assembly (`unity/Assets/RoadsterRace/Core`, `noEngineReferences`) built and tested as a
plain .NET library on Linux x64 and arm64, with no Unity installed. This is the base for the deterministic simulation port
(NET-02.2a–c), the .NET room server (NET-03.1) and the cross-device probe (NET-02.3).

## Layout

| Path | What |
| --- | --- |
| `RoadsterRace.Core/` | `netstandard2.1` library. It compiles the Unity Core sources **in place** (one source of truth, no copies). `netstandard2.1` is the API level Unity uses on device ([ADR-0012](../docs/adr/0012-unity-ios-baseline.md)), so an API Unity lacks fails this build. |
| `RoadsterRace.Core.Tests/` | xunit tests on `net10.0`. |
| `RoadsterRace.Game/` | `netstandard2.1` library: the Unity Game sources (`unity/Assets/RoadsterRace/Game`, the offline game logic of U3), compiled in place. It depends only on Core. |
| `RoadsterRace.Game.Tests/` | xunit tests of Game and of the played race (`Core/Host/RaceSession.cs`, U3.1.3) on `net10.0`: all 34 Solo races through the press of a person. |
| `RoadsterRace.Divergence/` | The NET-02.2a [first-divergence report](#races-and-first-divergence-report-net-022a-net-022b) tool (`net10.0` console); `solo` replays and times the [Solo races](#cpu-drivers-and-solo-parity-net-0252-net-0253); `corpus` is the [full-corpus run](#full-corpus-run-net-0231); `allocations` [measures memory](#memory-allocated-while-racing-aud-0116) per tick. |
| `RoadsterRace.Room/` | `netstandard2.1` library: the [race room](#race-room-net-0312) and its message types. |
| `RoadsterRace.Server/` | `net10.0` program: the [prototype race server](#race-server-and-bots-net-0313-net-0314) around the room, for this PC only. |
| `RoadsterRace.Bots/` | `net10.0` program: headless players that race on that server and check it. |
| `RoadsterRace.Room.Tests/` | xunit tests of the room, the server and the bots on `net10.0`. |
| `Directory.Build.props` | C# 9 (Unity 6's level), warnings as errors, NuGet lock files. |
| `RoadsterRace.slnx` | All nine projects. |

New simulation files go in `unity/Assets/RoadsterRace/Core/` (with their Unity `.meta` files) and are picked up here
automatically. Tests, tools and anything that needs a .NET-only API stay outside `Assets/`.

## Version pin (ADR-0011, Q-NET-3)

- Runtime and test target: **.NET 10 (LTS)**, `net10.0`; CI installs `10.0.x` with `actions/setup-dotnet`.
- Library target: `netstandard2.1`; language: C# 9.
- NuGet packages are pinned in the project files and in `packages.lock.json`; CI restores with `--locked-mode`.
- There is no `global.json`: a strict 10.0 SDK pin would break machines that only have a newer SDK (the SDK builds
  `net10.0` and the 10.0 runtime runs it). Change the pin here, in the project files and in
  `.github/workflows/dotnet-core.yml` together.

## Run it

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace\dotnet
dotnet restore RoadsterRace.slnx --locked-mode
dotnet build RoadsterRace.slnx -c Release --no-restore
dotnet test RoadsterRace.slnx -c Release --no-build
```

Each test project reports its own total on its last line. A passing run has zero failures or skips.

## Rules for NET-02.2 onward

- **Determinism (F10, U1.8):** corpus hashes must match tick by tick. NET-02.3 is the simulation determinism gate. All 80
  corpus races and the math probe must match on the iPhone before any Unity or Xcode version change is accepted, and on
  Android IL2CPP before U7 acceptance (Q194 A, [rule](../docs/plans/pending/unity-u2-delivery.md#f10-determinism-rule-u18-accepted-by-the-pm-2026-12-16)). The cross-machine math probe stays in `unity-math-probe.yml`.
- Use [`SharedMath`](#shared-math-u2r1-q146) for `sin`, `cos`, `atan2`, `exp`, `hypot`, `round`, `min` and `max`, never the platform's
  (Q146 A, [why](../docs/benchmarks/2026-12-15-u1-6-float-determinism.md)). `Math.Sqrt`, `Abs`, `Floor` and `Ceiling` are exact
  and stay. `tan` and `sign` are used only to build tracks, which are imported, not rebuilt.
- Unity may be absent from CI forever: nothing here may reference `UnityEngine` (a test enforces it).

## Canonical tracks (NET-02.2a.2)

Pass `TrackCatalog.Load` the U0.5 track index JSON, the corpus-2 index's `trackChecksums` map and a reader for the
track filenames. The [importer](../unity/Assets/RoadsterRace/Core/Track/TrackCatalog.cs) verifies LF-normalized UTF-8
SHA-256 before decoding each contract. It exposes the published tracks in index order with their collision footprints,
gate rules and derived edges. Coordinates and profiles use binary64. Terrain heights use row-major float32 storage,
with `ReadHeight(col, row)` widening to binary64.

`dotnet test RoadsterRace.slnx -c Release --filter FullyQualifiedName~TrackCatalogTests` checks both indexes, every
imported field and all heightfield cells using the same fixture files as the TypeScript harness.

<a id="single-car-race-and-first-divergence-report-net-022a"></a>

## Races and first-divergence report (NET-02.2a, NET-02.2b)

[`LocalRace`](../unity/Assets/RoadsterRace/Core/Simulation/LocalRace.cs) runs one to eight cars through the only fixed
step, `RaceStepper` (`stepRacersUsing`): per half-tick substep, recovery occupancy, the starting ghost (contact v3: 3 s,
time = tick * dt, so contacts first apply at tick 180, substep 0; pairs overlapping then stay ghosted until they
separate), integrate, four Jacobi contact passes (swept on the first; [VehicleContact.cs](../unity/Assets/RoadsterRace/Core/Vehicle/VehicleContact.cs)),
`commitMotion` (in [CarCommit.cs](../unity/Assets/RoadsterRace/Core/Simulation/CarCommit.cs)) and the tick. Two or more
cars start on [`StartingGrid.Allocate`](../unity/Assets/RoadsterRace/Core/Simulation/StartingGrid.cs) (`startingGrid`).
[`SingleCarRace`](../unity/Assets/RoadsterRace/Core/Simulation/SingleCarRace.cs) is a one-car `LocalRace`. `Hash()` is
stateHash v1 of the race snapshot. [`FirstDivergence`](../unity/Assets/RoadsterRace/Core/Simulation/FirstDivergence.cs)
replays a recorded race and stops at the first tick whose hash differs; `SnapshotDiff` names the fields that differ
between two snapshots.

The report tool, from the repository root:

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- replay --repeat 7
```

It replays all 46 corpus-2 races, single- and multi-car (or `--race ID`), prints "N ticks match" or the first divergent
tick with both hashes, and with `--repeat N` the microseconds per step (Step alone, fastest of N runs), per race and per
car count. On a divergence it writes
the port's snapshots of that tick and the previous one (`--out DIR`) and prints two commands:
[`reference.mjs`](RoadsterRace.Divergence/reference.mjs) writes the TypeScript snapshot of the same tick from the isolated
Q146 worker, and `compare` lists the differing fields in hash order. When the race ends at a different tick than recorded,
the two snapshots are its last tick and the one before (U2.REV-1 F2). A race matches only as a complete recording
(`FirstDivergence.ReplayFullRace`, U2.REV-1 F1): ticks + 1 hashes, and every car finished at the last tick. Otherwise it
prints `INCOMPLETE RECORDING` with the condition that failed, and the `--json` entry has an `incomplete` reason.
`FirstDivergence.Replay` alone still checks a prefix of a race. Exit code 1 means a divergence or an incomplete recording.

[`race-ticks.mjs`](RoadsterRace.Core.Tests/race-ticks.mjs) records the extra per-tick vectors (grid starts, further
line races, direct contact-pass vectors); [`multi-car.mjs`](RoadsterRace.Core.Tests/multi-car.mjs) records the multi-car
vectors (grid allocations including the staggered fallback, the starting-ghost races, contact functions, and every
resolved pair and contact event of the corpus races). Run them like the other generators, adding `--write` only to
regenerate.

## CPU drivers and Solo parity (NET-02.5.2, NET-02.5.3)

[`Computer/`](../unity/Assets/RoadsterRace/Core/Computer) ports `src/core/computer.ts` (`COMPUTER_VERSION` 4):
`DriverProfiles` (tuning, `AI_DRIVING`, the three drivers), `ComputerPlanner.Plan` (`computerRoute`, on
`RouteCompiler.PracticeSamples`), `PlannedGrip` (the conservative per-route grip that only the Thrust decision reads;
the car always samples the real surface) and `ComputerController` (`stepComputers`: call `Step` each tick after the human
presses and before `LocalRace.Step`; `FirstDivergence.Replay` takes it as its per-tick hook). `ComputerTests` checks the
90 NET-02.5.1 routes in `fixtures/net/cpu`; [`computer.mjs`](RoadsterRace.Core.Tests/computer.mjs) records the planned-grip
and Thrust vectors and [`controller.mjs`](RoadsterRace.Core.Tests/controller.mjs) the controller decisions in the multi-car
corpus traffic and the synthetic Hop predictions. `SoloReplayTests` replays the 34 Solo races of
`fixtures/net/solo-u2` (recorder `tools/duel-audit/record-solo-u2.mjs`). The report tool replays and times them:

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- solo --repeat 7
```

## Full-corpus run (NET-02.3.1)

`corpus` replays all 80 recorded races, the 46 of `fixtures/net/corpus-u2` and the 34 of `fixtures/net/solo-u2`, and
compares every tick hash and, in Solo races, every CPU press. It goes on after a failing race and writes `report.json`
and `report.md` to `--out DIR` (default: `roadster-corpus` in the system temp folder). Each listed race has a status
(`divergence`, `incomplete`, `cpu-presses` or `error`, which includes a line that no longer compiles) and, where there is
one, its first differing tick. The run also fails when a set's index does not hold its expected race count, a recording
is missing from the index, or the process is not the `--expect-arch` architecture. Exit code 0 means no divergence.

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- corpus --negative-control
dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- corpus
```

`--negative-control` shows that the runner can fail: it alters one recorded hash in each set, removes one recorded CPU
press and names a missing recording, then requires the written report to list exactly those four.

[`dotnet-core.yml`](../.github/workflows/dotnet-core.yml) runs the tests, the negative control and the corpus on
`ubuntu-24.04` (x64) and `ubuntu-24.04-arm` (arm64). Each leg shows its report in the job summary and uploads
`net-02-3-report-x64` or `-arm64` (the report, the negative control's report, one test report (`.trx`) per test
project and, on a divergence, the port's snapshots). A test project that ran no test fails the run. CPU routes, rules,
checkpoints and the math and query vectors are checked by the tests, not by `corpus`. Out of scope:
`fixtures/net/corpus`, recorded with the browser's native math rather than Q146. The arm64 leg runs on the .NET
runtime, so it says nothing about the iPhone's IL2CPP build (NET-02.3.2).

## Memory allocated while racing (AUD-01.1.6)

A warmed tick allocates no managed memory: presses, CPU drivers, `LocalRace.Step` and `DrainEvents`
([figures](../docs/benchmarks/2026-12-23-aud-01-1-6-allocations.md)). `allocations` measures it per source for all 80 races, then for
`RaceHost` with the Tahoe pack, where the check against the recording on every 60th tick still allocates:

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- allocations
```

Exit code 0 means 0 B in every tick. `AllocationTests` checks the same in CI, and that two races on one circuit give their own hashes in turn
and on two threads. **A 0 here does not prove a 0 in Unity:** the .NET compiler removes some allocations that Unity's Mono makes, so
`RaceAllocationTests` (EditMode) repeats the check there. To keep it at 0 in code that runs during a race:

- Read an `IReadOnlyList` by index; `foreach` over it allocates an enumerator. `foreach` over an array or a `List` variable is fine.
- Return at most seven values in a tuple; the eighth is boxed in Unity.
- Working memory belongs to one race (`StepBuffers`) or one car, never to `TrackQueries` or a static field: rooms share those.
- `DrainEvents` returns a list the race reuses. Copy events to keep them past the next call.
- For places on a race screen use `RaceStandings.Fill` with an array you keep; `Standings()` makes a new one each time.

## Rules: standings, points and series (NET-02.2c)

[`Rules/`](../unity/Assets/RoadsterRace/Core/Rules) ports the race and tournament rules. Laps, lap times and finish
times are recorded by the fixed step itself; `RaceStandings` adds course progress, standings and shared ranks
(`LocalRace.standings()`), `Points` the two tables (local 10/6/4/0, online and Cup 10/6/4/3/2/1) and `Series` the round
ranks, one commit per round and the championship ties (`src/core/series.ts`, and the room's `score` for
`Series.RankFinishes`). Ties are JavaScript's: `SharedMath.Round` on hundredths (ties up, never banker's rounding) and
stable sorts. Saved-series versions and migration are not ported. `RulesStandingsTests` and `RulesSeriesTests` read
`fixtures/net/rules-u2`, recorded from the TypeScript code; rebuild it after corpus-u2 or solo-u2 change:

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/duel-audit/record-rules-u2.mjs --write
```

## Compact checkpoint (NET-02.4)

[`CompactCheckpoint`](../unity/Assets/RoadsterRace/Core/Simulation/CompactCheckpoint.cs) writes one race between two
ticks as bytes and restores it into a race built from the same lines, circuit, laps and grid rotation. It is lossless:
everything `stateHash` v1 covers ([protocol section 8](../docs/NET_PROTOCOL_V1.md#8-state-hash-and-snapshot-statehash-1)),
plus each car's CPU pace limit, which the hash leaves out but the next steps read. `Restore` checks length, version,
circuit, seats, laps, checksum, exact length and state hash before it changes anything, and throws `FormatException`
otherwise. The checksum finds damage, not forgery. It does not carry the wire message's `acks` or `pending`. Protocol
version 2 sends these bytes as the base64 text of [`checkpoint.state`](../docs/NET_PROTOCOL_V1.md#8-state-hash-and-snapshot-statehash-1) (NET-03.1.1).
A new layout therefore also needs a new protocol version.

**Layout, version 1** (little-endian):

| Part | Bytes |
| --- | --- |
| Header | `0xC1`, version, car count, lap count, `stateHash` (u64), FNV-1a 32 of `trackId@version` and every other byte (u32) |
| Race | tick and contact count, each a form byte and a number; then `lastImpact` and `lastScrape`: count, and per pair `i<<4 \| j` and a varint (substep index + 1, or 0 and a float64); then the ghost pairs: count (255 = none yet) and pair bytes |
| Car flags | 1 byte: drifting, finished, recovery waiting, queued Thrust, queued Hop, invalid flight, grid pending |
| Car strings | u16 mask over 9 string fields, then one table index each (255 = length byte and UTF-8). The table is the usual movement, origin and surface names, then the circuit's ids sorted ordinally |
| Car lap times | count, then float64 each |
| Car numbers | 45 two-bit forms (12 bytes), then the values: 0 = the field's usual value (none), 1 = zigzag varint integer, 2 = float32, 3 = float64 |

The usual value is what most cars hold, for example the car tick equals the race tick and `time` equals `tick * dt`. The
field order is the single list in `CompactCheckpoint.Car`, which both writes and reads; changing it, the table or a
usual value needs a new version.

**Sizes and examples (NET-03.1.1).** `checkpoints --in DIR` replays the six-lap races that `tools/duel-audit/measure-net-sizes.mjs` writes and reports every scheduled
checkpoint's size ([results](../docs/benchmarks/2026-12-23-net-03-1-1-sizes.md)). `checkpoints --race ID --tick N --out FILE` writes the state behind the protocol examples
([`fixtures/net/server`](../fixtures/net/server/README.md)), which `ProtocolExampleTests` restores.

## Race room (NET-03.1.2)

[`RaceRoom`](RoadsterRace.Room/RaceRoom.cs) holds the rules of [protocol version 2](../docs/NET_PROTOCOL_V1.md) for one race, from the first join to the result. It has no sockets, JSON, clock or
threads. The [host](#race-server-and-bots-net-0313-net-0314) calls `Advance` once per 60 Hz tick boundary with everything that arrived since the last one: messages, lost connections and checked lines. It then sends, closes and runs what comes back.

- **Lines** are decoded, checked and compiled by `LineJob.Run`, which may run on a worker thread. The room uses the result only once the host hands the job back, and only if it is still that seat's newest line.
- **Threads:** one at a time per room. Rooms share only the read-only `TrackDefinition`.
- **Setup:** a `join` can only create Newport Island with 2 to 6 seats (`RoomSetup.FromJoin`). Tests in this solution can set any circuit, seat count, rotation and timing through an `internal` constructor.

`dotnet test RoadsterRace.Room.Tests -c Release` runs, besides the tests of the server and the bots, the press cases, the 26 [server traces](../fixtures/net/server/README.md) message by message, the 46 races sent as `line` and
`press` messages, and the join, leave, line and finish rules. Four rooms with one rule removed show that the trace comparison finds the fault.

## Race server and bots (NET-03.1.3, NET-03.1.4)

A prototype for the bake-off, not the production server. It uses only what ships with .NET: ASP.NET Core is a framework reference, not a package. It listens on `127.0.0.1` and reads no environment variable, secret or setting; its one option is `--port`.

Start it in one window (Ctrl+C stops it):

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
dotnet run --project dotnet/RoadsterRace.Server -c Release
```

Play 100 races against it in a second window, about 7 minutes, and look at the server's numbers:

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
dotnet run --project dotnet/RoadsterRace.Bots -c Release -- --races 100 --parallel 10 --json artifacts/races.json
$LASTEXITCODE   # 0: every race finished without a problem
Invoke-RestMethod http://127.0.0.1:2568/stats | ConvertTo-Json -Depth 5
```

**Server.** [Section 5.3](../docs/NET_PROTOCOL_V1.md#53-connections-and-limits) of the protocol says how it treats connections; [`ServerOptions`](RoadsterRace.Server/ServerOptions.cs) holds the limits.

- **Threads:** each room has its own ([`RoomHost`](RoadsterRace.Server/RoomHost.cs)), so a slow or failing room affects no other. Sockets only queue what they receive. Each [`Connection`](RoadsterRace.Server/Connection.cs) has a task that sends, so a
  room never waits for a player's network.
- **Lines** are compiled by a few workers. A seat has at most one line running and one waiting; a newer line replaces the waiting one, and leaving cancels it.
- **Windows timer:** Windows wakes a sleeping thread only about every 16 ms, almost a whole tick. The server and the bots ask for 1 ms.
- **Logs, `/stats` and the bots' reports** hold no seat key or id, room code, name, address or drawn line. A test searches them.
- **Other circuits** run only through `RaceServer.Open`, which is `internal`: for tests and the NET-03.1.5 measurements.

**Bots.** [`BotClient`](RoadsterRace.Bots/BotClient.cs) keeps the client rules the server relies on: pings, the lead, sequences, and checking a `start` or checkpoint before using it. It does not simulate during the race; the
rewinding client is NET-03.2. Afterwards [`Replay`](RoadsterRace.Bots/Replay.cs) plays every connection's race again and compares each checksum, checkpoint, press result and the standings, and reports any that never came. The bots have their own JSON code, so
an error on one side cannot hide on the other. The race mix is in [`Program.cs`](RoadsterRace.Bots/Program.cs); a run that missed part of it also fails.

**Tests.** Where results must be exact, the test runs the boundaries itself, over real sockets, so nothing depends on the machine's speed. One test plays four races in real time.

**Load measurement.** `LoadTests.Measure` (NET-03.1.5) is skipped unless `NET_LOAD` is set: `pc` for everything (about an hour on a quiet machine), `ci` for one round without six laps, `costs` for the parts of a tick alone. `NET_LOAD_ONLY`
plays only the scenarios whose name starts with it, `NET_LOAD_OUT` names the result folder, and `NET_LOAD_SIX_LAPS` the six-lap races. A second run on the same folder plays only what is missing, but judges every
stored row again, so a stored failure keeps failing: use an empty folder to measure again. States given to returning players are also checked against a replay of the presses the room accepted. Commands and results are in the [report](../docs/benchmarks/2026-12-25-net-03-1-5-load.md).

## Shared math (U2.R.1, Q146)

[`SharedMath.cs`](../unity/Assets/RoadsterRace/Core/Determinism/SharedMath.cs) is the specification; this section explains it.
The JavaScript twin (U2.R.2) repeats it operation by operation. Reordering a sum or changing a constant changes results,
so it means new vectors and a new corpus. Only `+ - * /`, `sqrt`, `floor`, `abs`, comparisons and exact integer work are
used: no platform library function, no fused multiply-add. A test checks the source for other `Math` calls.

| Function | Method | Edge cases |
| --- | --- | --- |
| `Sin`, `Cos` | Up to π/4: fdlibm polynomials (`Sin` returns x below 2^-27). Up to 1,647,099: subtract n·π/2, with π/2 in three 33-bit parts plus a tail, keeping the rounding errors (TwoSum). Above: Payne–Hanek with 2/π in base 2^24 digits. `Sin` works on \|x\| and restores the sign. | `Sin(±0) = ±0`; ±∞ and NaN give NaN |
| `Atan2(y, x)` | fdlibm arctangent of \|y / x\| in five intervals; π − angle for x < 0; π/2 when the ratio passes 2^60. | y = ±0: ±0 for x > 0 or +0, ±π for x < 0 or -0; infinities as in ECMAScript; any NaN gives NaN |
| `Exp` | n = floor(x / ln 2 + 0.5), fdlibm rational form on the rest, scaled by an exact 2^n. | `Exp(±0) = 1`; overflow gives +∞, underflow 0; subnormal results round once more |
| `Hypot(x, z)` | `sqrt(x*x + z*z)`; rescaled by 2^±600 only when the sum of squares is outside [1e-270, 1e300]. | An infinity beats a NaN; zeros give +0 |
| `Round` | JavaScript `Math.round`: floor, plus 1 if the rest is at least 0.5; \|x\| ≥ 2^52 unchanged. | Ties go toward +∞; [-0.5, -0] gives -0 |
| `Min`, `Max` | Comparisons; 2, 3 and 5 arguments and `ReadOnlySpan<double>` (arrays convert), folded from the left. | -0 is below +0; any NaN gives NaN; no values give +∞ for `Min`, -∞ for `Max` |

Every NaN returned is `double.NaN`; compare NaNs as equal, not by their bits (.NET and V8 store different signs).

**Accuracy.** Largest error against a 256-bit integer reference (`HighPrecision.cs`), 1,000,000 random samples per row,
Windows x64, 2026-12-17. These are measured maxima, not proven bounds. The tests run 20,000 samples per row and fail at 1 ulp
(`Sin`, `Cos`, `Exp`), 1.25 ulp (`Hypot`) and 1.5 ulp (`Atan2`). Set `SHARED_MATH_SAMPLES` for a longer run.

| Function | Race range (U2.R.0) | Max error, ulp | Whole domain | Max error, ulp |
| --- | --- | ---: | --- | ---: |
| `Sin` | ±222 rad | 0.78 | up to 2^1023 | 0.77 |
| `Cos` | ±11.3 rad | 0.76 | up to 2^1023 | 0.77 |
| `Sin`, `Cos` within 3 ulp of n·π/2 | n up to 142 | 0.50 | n up to 1,100,000 | 0.50 |
| `Atan2` | both ±43 | 1.43 | both 2^-60 to 2^60 | 1.36 |
| `Exp` | -49.6 to 0 | 0.88 | -745.1 to 709.78 | 0.88 |
| `Hypot` | both ±421 m | 1.17 | 2^-1022 to 2^1022 | 1.17 |

`OutputBitsAreFixed` hashes 2,400,000 outputs against a value recorded on Windows, so a green Linux CI run shows both give
the same bits. The iPhone leg is NET-02.3.2; the full shared vectors are U2.R.3.
