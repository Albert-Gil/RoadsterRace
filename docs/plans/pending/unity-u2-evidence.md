# U2 · verification and closure records

Evidence for the [U2 delivery plan](unity-u2-delivery.md) tasks, oldest first. Moved word for word from the plan on 2026-12-21 (DOC-04.2, Q167 A); links into the plan point back to it.

## NET-02.1 record (2026-12-17)

**Closed by the PM 2026-12-17.** Implementation `2915c5c`; hosted runs, all `success` on that commit: Linux .NET CI
[49942594926](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49942594926), GitHub Pages `49942594713`, Capacitor
IPA `49942594778`. Web unit tests 1777 passed, 19 skipped (151 files passed, 1 skipped).

- **Where:** top-level [`dotnet/`](../../../dotnet/README.md): `RoadsterRace.Core` (`netstandard2.1`, C# 9) compiles
  `unity/Assets/RoadsterRace/Core/**` in place, so Unity and CI share one source; `RoadsterRace.Core.Tests` (`net10.0`,
  xunit). Nothing under `unity/` changed.
- **Pin (ADR-0011, Q-NET-3):** .NET 10 LTS; CI `10.0.x`; NuGet versions pinned with lock files and a locked-mode
  restore; no `global.json` (explained in the README). Local SDK is 11.0.101 (runtime 10.0.16); CI SDK 10.0.x is the pin of record.
- **CI:** `.github/workflows/dotnet-core.yml` (restore locked, build with warnings as errors, test; no secrets, no
  deployment; runs on `dotnet/**`, the Core sources and the workflow file).
- **Tests (11 of 11):** library identity; no `UnityEngine` or `UnityEditor` reference in Core sources, and the asmdef keeps
  `noEngineReferences`; the math probe is repeatable in one process; probe hash order sensitivity; `DrawingTrace`
  encoding and invalid sequences; `Replay` interpolation and invalid columns. Negative controls (reverted): a `UnityEngine`
  string literal fails the guard test and a `using UnityEngine;` fails the `netstandard2.1` build.
- **Validation scope:** Linux x64 only. **Outstanding: ARM64 and cross-device validation** (NET-02.3.1 and NET-02.3.2); not run: duel suites, `pnpm test:legacy` (no core change).
- **Adding files (NET-02.2 onward):** new Core files go in `unity/Assets/RoadsterRace/Core/` with a Unity `.meta` file;
  they are compiled by Unity and by `dotnet/` automatically.


## U2.0 engineering closure (2026-12-17)

**Closed by PM, engineering scope only.** Code [`92ed083`](https://github.com/Albert-Gil/RoadsterRace/commit/92ed083), docs and F6 response [`c4c6a4a`](https://github.com/Albert-Gil/RoadsterRace/commit/c4c6a4a), Unity release [`42ea1eb`](https://github.com/Albert-Gil/RoadsterRace/commit/42ea1eb). Both commits verified in the release ancestry on main. F6 is **answered** by the [Unity author response](../../reviews/2026-12-16-claude-u1-8.md#response-by-the-authors-of-the-reviewed-work); no author response remains outstanding.

- Committed [Unity evidence](../../../unity/README.md#u20-evidence-2026-12-17-automated-only-no-device) and release handoff agree: exact-code-commit Windows clean export `hybrid-84jdjn_7`, 126/126 EditMode + 20/20 PlayMode = **146/146**, no skips, no project drift, BuildReport 0 errors/warnings; six negative controls caught. Export archive SHA-256 `e37a909f0cb3d85ce8c693645b8ef1c8bed557121427905fdf3db5dcedbfa395`. PM checked the committed evidence and arithmetic; original local NUnit XML/archive were not available in this GitHub evidence check and tests were not rerun. Schema 1 and U1.7 fields preserved; live Editor timing demonstrates instrumentation only.
- Independently verified GitHub Actions push run metadata and job success on `c4c6a4a`: [.NET Linux 50057626807](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50057626807) (locked restore, warnings-as-errors build and test), [Pages 50057626729](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50057626729) (unit shards, selected browser and duel jobs, verification, deploy and public-smoke), [Capacitor IPA 50057626809](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50057626809) (unsigned build/package). These are not hosted Unity compilation or physical presentation evidence.
- **Outstanding:** U2.0.1 hosted Unity Xcode compile and iPhone presentation timing, U2.0.2 first-stable-frame measurement readiness. Both gate U2.1-G only; CI-01 and simulation development proceed. U2.1-G still waits for NET-02.3.3 and U2.2.3, with owner disposition before U3. No new gameplay, device or release acceptance inferred.
- Next: CI-01, Developer, Codex GPT-6.2 Sol High (Q158 A); all other dependencies, decisions, audit triggers and OIs unchanged.


## CI-01 closure (2026-12-17)

**Engineering closed; CI-01.1 subsequently closed (see below).** Implementation `6860bc2` is on main. Verified hosted push runs on that SHA: [Pages 50072663082](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50072663082), all 26 jobs successful including deploy and public-smoke; [Capacitor IPA 50072662970](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50072662970), build successful. The published Developer handoff records 5 real tree comparisons, 9 simulated changes and an API-failure negative control, all as expected, plus typecheck, 1,777 web tests passed/19 skipped and build. PM verified GitHub metadata, not a local rerun. At engineering closure no qualifying C#-only push had been observed; CI-01.1 now records that observation without changing Q158.

## U2.R.0 closure (2026-12-17)

**Closed by PM** on `f170944` and release `62f9de8` (verified on main). [Published inventory and reproducible evidence](../../benchmarks/2026-12-17-u2-r0-math-inventory.md) report 625 Math sites in 64 core files, 641 including circuits/recorder, 527 reachable from the generator, and 1,623,288,017 dynamic calls across 46/46 matching corpus races. PM checked committed report, risk table and commit scope; no census rerun. `hypot` accounts for 16.1% of calls (all observed calls two-argument), `round` 5.1%; the six original functions cover 64.3%. Owner directed both additions under Q146 on 2026-12-17, with the original decision preserved in ADR-0011. Track construction must remain native V8, with lazy fields realized before twin injection; 90.2M build-phase calls motivate this boundary. U2.R.1–.3 updated; U2.R.4 has the identified generator and protected output scope; NET-02.2a.2 and CPU fixture preparation preserve canonical geometry. Historical fixtures and live web math unchanged. R9 snapshot encoding and R10 stable sort are later port considerations, not extra math functions. Next at that closure was U2.R.1 (Netcode, Claude Opus High), now closed below.


## CI-01.1 closure (2026-12-17)

**Closed by PM.** Verified the normal push from `80507b5` to `4c185f6` (not a skip-ci commit): five changed files, all in `dotnet/**` and `unity/Assets/RoadsterRace/Core/Determinism/**`. The [Linux .NET run 50094891853](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50094891853) is the sole push-triggered run for full SHA `4c185f6b966807714b5ed5d261de1b293617ea1a`; locked restore, warnings-as-errors build and test succeeded, and job log confirms 26 passed, zero failed/skipped. Pages and Capacitor IPA did not run. No dummy push, no expanded ignores, Q158 unchanged.

## U2.R.1 closure (2026-12-17)

**Closed by PM on published evidence.** Implementation `4c185f6`, release `0ccb013`, both verified in main ancestry. [SharedMath.cs and algorithm/accuracy record](../../../dotnet/README.md#shared-math-u2r1-q146) cover all eight Q146 functions and the required arities and edge cases. Published high-precision reference (256-bit integer arithmetic, one million samples per range, Windows x64) reports maximum errors of 0.78 ulp Sin, 0.77 Cos, 0.88 Exp, 1.17 Hypot, 1.43 Atan2 (measured maxima, not proven bounds). 92 special-case table rows match V8; the 2.4-million-output hash recorded on Windows passed on Linux. 15 new tests; Linux CI log independently confirms 26/26 total, zero warnings/errors; Windows tests, accuracy sweep and web checks (1,777 passed, 19 skipped, typecheck/build) accepted from the published engineering record, not rerun by PM. No source under `src/**`, `server/**` or historical fixtures changed in the implementation. Unity Editor/IL2CPP compilation and physical iPhone determinism not evidenced here; NET-02.3.2 and F10 remain required. U2.R.3 still owns shared vector validation; U2.R.2 owns probe extensions and the JavaScript twin, with canonical track/lazy-field realization before injection. Next U2.R.2, Developer, Codex Sol High.

## U2.R.2 verification (2026-12-18)

- [The JavaScript twin](../../../tools/determinism/shared-math.ts) implements the eight Q146 functions. The [Node 24
  harness](../../../tools/determinism/harness.ts) runs a module's default export in a fresh worker with
  `runDeterministicTask(moduleUrl, input)`. The callback receives the realized circuit registry and its checksum map.
  The worker uses native V8 Math to realize every track field, freezes the registry and track properties, and verifies
  the SHA-256 of all ten canonical JSON contracts and the index before installing the twin. After the task, it restores
  native Math to check the same objects and compute derived road edges under the fixture's original math. Fixture hashes
  use LF and preserve signed zero. The [integration test](../../../tests/unit/determinism-harness.test.ts) compiles
  routes, plans CPU lines and steps races on the same Tahoe and Yosemite objects. A deliberate Tahoe heightfield change
  causes the post-task checksum check to reject the result.
- The [JS probe](../../../tools/duel-audit/math-probe.mjs) and [C# probe](../../../unity/Assets/RoadsterRace/Core/Determinism/MathProbe.cs)
  write probe version 2. The comparer still accepts pairs of version 1 exports. On Windows x64, Node 24.20.0 and .NET 10.0.16
  agreed on every input hash, output block hash and sampled bit pattern over 3,145,728 Q146 outputs (12 rows × 262,144).
  They also agreed on the diagnostic comparing native JavaScript `Math.round` with C# `SharedMath.Round`. Native diagnostic
  discrepancies in hypot, sin, cos, atan2 and exp remain visible. Reproduce with the .NET Release math-probe project,
  `node tools/duel-audit/math-probe.mjs run v8.json`, and `node tools/duel-audit/math-probe.mjs compare v8.json dotnet.json`.
- `src/**`, `server/**` and all fixtures matched the claim baseline. All 30 legacy handling cases matched HEAD.
  The shared vectors and Linux JS/.NET validation belong to U2.R.3. Corpus-2 belongs to U2.R.4 and physical
  iPhone/IL2CPP validation to NET-02.3.2 and F10.

## U2.R.3 verification (2026-12-18)

- [Shared fixture and reproduction commands](../../../fixtures/net/math-vectors/README.md). Both runtimes evaluate the
  same 1,059,904 rows across all eight Q146 functions. There are 999 targeted edges, 10,329 sampled calls from four
  stored races, and 1,048,576 seeded sweep rows. Native V8 replay verified every tick hash and stored snapshot over
  8,005 ticks across Newport Island's hazard case, Golden Gate 4p, Snowy Tahoe 1p and Capitan Yosemite 1p. The recorder
  writes only the math vector file. Its gzip SHA-256 is `1abc337a7cfe34a35e279e37989efbee67e05bb394f9c5abbcc9da320b41dd06`.
- Node and .NET matched every result on Windows x64 (Node 24.20.0) and Linux x64 (Node 24.22.3). Both platforms ran
  .NET 10.0.16. The checkers compare NaN results by class. The Node checker rejected a one-bit mutation of the fixture.
  The .NET checker rejected a fused multiply-add in a captured `hypot` row, and both checkers rejected zero-sign and NaN-class
  changes. .NET also checked min/max span paths on the fixed 2-, 3- and 5-argument rows.
  [Linux Node vector log](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50193094239/job/154795148464) ·
  [Linux .NET locked restore, build and 28/28 tests](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50193094336/job/154795148535).
- Windows `pnpm typecheck`, `pnpm test` (1,786 passed, 19 skipped), `pnpm build`, `pnpm test:legacy` (30/30),
  and .NET locked restore, Release build and 28/28 tests passed. Standalone browser and duel suites were outside the
  offline vector changes. NET-02.3.2 and F10 retain the device/IL2CPP checks.
- All 127 tracked canonical and historical files under `fixtures/reference/` and `fixtures/net/corpus/` match the
  claim baseline. The offline U0.2 manifest scanner excludes the new U2 vector set so the historical manifest and
  its negative controls still cover the original fixture sets. Live application, server and Unity assets match the
  same baseline. Next is U2.R.4, recording the single-car corpus-2 to its separate fixture directory.

## U2.R.4 verification (2026-12-18)

- [Corpus-2 index](../../../fixtures/net/corpus-u2/index.json) records Q146 v1 and its eight functions, all ten canonical
  track SHA-256 digests from the harness, and ten single-car, one-lap races (407,227 compressed bytes). The harness verifies
  the track index and the same realized tracks before and after injecting the twin. All 22,793 ticks plus ten initial
  hashes and every stored snapshot replay exactly under the twin on Windows x64, Node 24.20.0.
- Run `node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/duel-audit/record-net-corpus.mjs --output <new-directory>`
  from the repository root. Supply a fresh path with an existing parent outside `fixtures` to reproduce a committed corpus.
  The second recording matched all 11 output files by raw SHA-256. The CLI rejects protected directories and existing
  output. All 127 historical and canonical files under `fixtures/net/corpus/` and `fixtures/reference/` matched their
  pre-recording raw SHA-256 digests. The U0.2 manifest test still checks its original fixture sets.
- Against the historical single-car recordings, drawn samples, ability schedules, versions, race lengths in ticks and
  event totals match. Seven finish times differ by at most `1.28e-13 s`. The twin changes 20,974 of 22,803 state hashes and
  68 of 82 stored snapshots. The first different hash for each circuit is listed here.

| Circuit ID | First different tick | Different hashes |
| --- | ---: | ---: |
| `canyon-south-rim` | 233 | 2,284 |
| `capitan-yosemite` | 1 | 2,212 |
| `coastal-launch` | 1 | 1,203 |
| `golden-gate` | 328 | 1,693 |
| `la-nights` | 153 | 2,651 |
| `lax` | 429 | 2,956 |
| `orbital-launchyard` | 315 | 1,241 |
| `san-diego-fleet` | 1 | 2,175 |
| `santa-monica` | 0 | 2,936 |
| `snowy-tahoe` | 1 | 1,623 |

- NET-02.2a.1 starts the single-car C# port. Multi-car recording waits for the Q149 ruleset decision and its implementation.
  NET-02.3.2 and F10 still govern iPhone IL2CPP verification. U2.1-G retains its device and presentation prerequisites.

## NET-02.2a.1 verification (2026-12-18)

- The engine-free [state model](../../../unity/Assets/RoadsterRace/Core/State/RaceState.cs) uses binary64 numbers and
  keeps the race, car checkpoint, point and contact state needed by
  [stateHash v1](../../NET_PROTOCOL_V1.md#8-state-hash-and-snapshot-statehash-1). The C# hash writes the same field
  order, byte tags and FNV-1a 64 digest as TypeScript. Contact keys sort by UTF-16 code unit. The checkpoint version
  stays in the version envelope.
- The [hash tests](../../../dotnet/RoadsterRace.Core.Tests/StateHashTests.cs) match all 82 stored snapshots from ten
  corpus-2 races and five separately generated [TypeScript vectors](../../../fixtures/net/hash-vectors/README.md).
  They cover signed zero, subnormal numbers, infinities, NaN payload canonicalization, optional point keys, contact
  sorting, seat order and null versus empty ghost pairs. A one-bit state mutation changes the digest. The new vectors
  regenerate byte-for-byte, and canonical tracks and historical fixtures match the claim baseline.
- NET-02.2a.2 takes track import next. Tick-by-tick simulation replay remains the NET-02.2a integration gate.
  Q149 and the NET-02.3.2/F10 device checks remain open.

## NET-02.2a.2 verification (2026-12-18)

- [TrackCatalog.Load](../../../unity/Assets/RoadsterRace/Core/Track/TrackCatalog.cs) reads the U0.5 registry in order
  and checks each contract's UTF-8 SHA-256 against [corpus-2](../../../fixtures/net/corpus-u2/index.json) after
  normalizing CRLF to LF. It imports the published geometry, including the 783 ordered barrier footprints, support
  and surface data, gate rules, and derived road and branch edges.
- [TrackCatalogTests](../../../dotnet/RoadsterRace.Core.Tests/TrackCatalogTests.cs) matched every imported field
  against a separate JSON reader for all ten circuits. The Tahoe and Yosemite heightfields matched cell by cell
  after little-endian float32 decoding and binary64 widening. A one-coordinate barrier mutation and a registry
  version mismatch were rejected. A CRLF checkout produced all ten expected digests.
- All 138 files under `fixtures/reference`, `fixtures/net/corpus` and `fixtures/net/corpus-u2` matched the claim
  baseline byte for byte. The full fixture trees and web and server sources also matched the baseline in Git.
- NET-02.2a retains tick-by-tick integration verification.
  Unity Editor, iPhone IL2CPP and physical devices were outside this check.

## NET-02.2a.3 verification (2026-12-18)

- [TrackQueries and SegmentGrid](../../../unity/Assets/RoadsterRace/Core/Geometry/) use the imported tracks and
  Q146 math. The 16 m grid resolves equal distances in course order. Hinted locations visit progress bins across
  the lap boundary. Physical terrain ignores progress. Deck flight guides contribute planning height only.
- [TypeScript probes](../../../tools/determinism/query-vectors.ts) ran in the isolated worker after native track
  realization. All ten track checksums passed before and after injection. Run
  `node --experimental-transform-types tools/determinism/record-query-vectors.mjs` to verify the checked-in
  [vectors](../../../fixtures/net/query-vectors/). Append `--write` only for intentional regeneration.
  The first web test run detected the new directory in the historical U0.2 manifest scan. Like the other
  U2 datasets it now has its own [reproduction test](../../../tests/unit/determinism-query-vectors.test.ts)
  and is excluded from that scan. The historical manifest and its existing sets are unchanged.
- [GeometryTests](../../../dotnet/RoadsterRace.Core.Tests/GeometryTests.cs) matched all 32 outputs per probe
  across 1,437 positions (855 contacts) and 88 pairs of road edge samples. The probes include every barrier,
  Hop branches, ramps, deck and terrain samples, and section transitions. Numeric comparison uses binary64 bits.
  Negative controls rejected a one-bit change and a zero sign change. An adjacent-cell tie selected the earlier segment.
- Windows locked restore from cached packages (NuGet audit disabled), Release build and all 37 .NET tests passed.
  The 138 canonical and corpus files matched the baseline after text line-ending normalization. No web or server
  sources changed. These are sampled queries. NET-02.2a retains full race replay and NET-02.3.2 retains iPhone IL2CPP.

## NET-02.2a.4 verification (2026-12-18)

- [DrawingCompiler.Prepare](../../../unity/Assets/RoadsterRace/Core/Route/DrawingCompiler.cs) takes the counted
  samples in gate-relative milliseconds. It bounds pauses, annotates connected roads, removes loops and backward
  corrections, then resamples at ≤1 m and computes 5 m radius gesture speeds. NET-02.2a.5 owns gate trimming,
  validation, joining, final route filtering and hazards. No rules, track, compiler or protocol version changed.
- [Replay and vector generator](../../../dotnet/RoadsterRace.Core.Tests/drawing-stage.mjs) reproduced all 163
  U0.4 traces exactly with native TypeScript. Of these, 10 stopped at begin and 30 stopped before preparation.
  The remaining 123 include all 103 accepted drawings and 20 later rejections. The test data contains counted
  inputs and per-stroke SHA-256 digests from the isolated Q146 worker, with native track checks before and after.
  Reproduce with `node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs dotnet/RoadsterRace.Core.Tests/drawing-stage.mjs`.
- [Windows .NET tests](../../../dotnet/RoadsterRace.Core.Tests/DrawingCompilerTests.cs) matched every Q146
  digest across ten circuits and 77,348 samples, including both clocks where present, position, elevation,
  section, progress, speed, duration and cleanup (64 repaired strokes). Locked restore, Release build and
  42/42 tests passed. Web typecheck, test (1,792 passed, 19 skipped), build and 30/30 legacy checks passed.
- [U0.2 manifest](../../../fixtures/reference/manifest.json) records hashes and versions without numeric
  tolerances. Against native V8, absolute differences were at most 2.28e-13 m per horizontal coordinate,
  1.07e-13 m elevation, 1.03e-12 m progress, 1.28e-11 ms gesture time, 1.02e-12 m/s speed and 1.78e-15 s
  removed time. Sample counts, section IDs, input timestamps, durations and removed point counts matched.
  The owner accepted exact Q146 agreement and these documented native differences as validation for
  NET-02.2a.4 on 2026-12-18. This decision sets no tolerance for later items.
- Owner-approved scope extension `051ba27` covers [SegmentGrid](../../../unity/Assets/RoadsterRace/Core/Geometry/SegmentGrid.cs).
  Recomputing native branch stations under Q146 shifted five Tahoe forestry progress values by one bit.
  The index now uses imported stations when the entire branch agrees with its distance mapping within 1e-9 m.
  LAX shares nine annotations with the main road, so its branch keeps the distance mapping. The focused
  test and Tahoe digest failed before the fix and passed afterward. Original tracks and fixtures are unchanged.

## NET-02.2a.5 verification (2026-12-18)

- [RouteCompiler.Compile](../../../unity/Assets/RoadsterRace/Core/Route/RouteCompiler.cs) ports `compileRoute`
  after the input checks: gate trimming and lap closure ([StartFinish](../../../unity/Assets/RoadsterRace/Core/Route/StartFinish.cs)),
  stage A, 72% lap validation, joining, seam blend, resampling, 0.8 m direction filter, gate-anchor lock, pace filter,
  curvature, supports and deck crossings, Hop lane approvals, route contacts and hazard spans. Owner decisions:
  D1 A (helpers stay in `Route/**`; no Geometry edits), D2 A (one item), D3 A (the .4 acceptance standard).
  Barrier checks on a filtered barrier set use a cached `TrackQueries` over a track copy, because only the
  existence of a contact matters there. No rules, track, compiler or protocol version changed.
- [drawing-route.mjs](../../../dotnet/RoadsterRace.Core.Tests/drawing-route.mjs) replays all 163 U0.4 traces with
  native Math and captures every compile request (153). The isolated Q146 worker compiles each request with
  `compileRoute` after native track realization and checks. It writes the outcome, message, trim, every route point field, jumps,
  crossings, Hop traversals and hazard spans into one SHA-256 digest per compile (`drawing-route.json.gz`, 1.09 MB).
  Reproduce with `node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs dotnet/RoadsterRace.Core.Tests/drawing-route.mjs`.
- [RouteCompilerTests](../../../dotnet/RoadsterRace.Core.Tests/RouteCompilerTests.cs) matched all 153 digests:
  103 accepted routes (103,849 points) and 50 rejections with identical messages. 18 routes carry hazards.
  Hazard counts, approved jumps and Hop lane IDs also match the [U0.4 index](../../../fixtures/reference/drawing/index.json)
  for each case's final route. Two negative controls fail as intended: a one-bit change to a route point or hazard
  in the digest, and a 1e-9 change to the hazard course value in the code (since reverted). Windows locked restore, Release build and 45/45 .NET tests
  passed. Web typecheck, test (1,792 passed, 19 skipped), build and 30/30 legacy checks passed. Fixtures, web and
  server sources are unchanged.
- **Native V8 differences (documented, no tolerance set).** Outcomes, messages and hazard, jump, crossing and
  Hop IDs and counts match native exactly. Numeric differences are at most 1.31e-12 m per coordinate,
  7.8e-13 m elevation, 1.48e-12 m distance, 1.36e-12 m route length, 1.19e-12 m/s speed, 5.9e-14 curvature,
  3.4e-13 m hazard spans and 6.8e-13 m Hop traversals. One exception: on San Diego Fleet, route points about
  9–21 m after the start take a different nearest-road position under the twin, so `courseProgress` differs
  by up to 2.55 m. Positions, elevations and section IDs agree there. The C# port matches the twin, which
  is the Q146 reference. NET-02.2a integration replays the Fleet race and will show whether this affects the race.
- NET-02.2a.8 consumes the hazard spans; NET-02.2a retains tick-by-tick replay. Unity Editor, iPhone IL2CPP and
  devices were not run (NET-02.3.2 retains the iPhone leg).
- **Reproduction 2026-12-18 (Claude Code, Netcode; not independent, owner D4 A).** On `06a60aa`,
  `drawing-route.mjs` without `--write` exited 0. Its staleness assertion and the canonical track checksums before
  and after the Q146 install both pass. It reports 153 compiles, 103 accepted, 18 hazard routes and 103,849 points.
  Windows locked restore, a Release build with 0 warnings and all 45 .NET tests passed. Negative control: one hex digit
  changed in the `coastal-launch/clean#0` digest failed `MatchesEveryU04CompileRequestUnderSharedMath` as intended. The
  original file was restored and passed again, unchanged in Git. The independent check stays with Codex (or U2.REV-1),
  so the row remains review pending.

## NET-02.2a.6 verification (2026-12-18)

- **Scope and owner decisions (2026-12-18).**
  - D1 A: the exit gate is every pure-ground substep, not per-tick hashes. Every corpus-2 race uses Hop and Thrust, and
    the hash also covers `commitMotion` progress, so tick hashes move to the NET-02.2a integration row.
  - D2 A: substeps with Thrust active are left out for NET-02.2a.7.
  - D3 A: the constants live in a new `VehicleRules`; `Geometry/**` is unchanged and a test keeps the copies equal.
  - D4 A: NET-02.2a.5 stays review pending.
- **What was ported.** [CarSimulation.Integrate](../../../unity/Assets/RoadsterRace/Core/Vehicle/CarSimulation.cs) ports the
  ground path of `integrate`: the road snap, surface, pace controller, gate aim and blocked-target search, steering,
  tire saturation (20% grip loss, 0.12 scrub), drag, the 43 m/s cap, the barrier sweep and grounded slope height.
  Supporting files: [BarrierSweep](../../../unity/Assets/RoadsterRace/Core/Vehicle/BarrierSweep.cs) (`sweepVehicle`,
  `blockedRouteSection`), [RouteSampler](../../../unity/Assets/RoadsterRace/Core/Vehicle/RouteSampler.cs) (`sampleRoute`)
  and [VehicleRules](../../../unity/Assets/RoadsterRace/Core/Vehicle/VehicleRules.cs) (RULES v22 and surface profiles).
  Takeoff and ski detection are ported only to confirm the car stays on the ground. A call that needs Hop, Thrust,
  flight, a launch or fall, or recovery throws `NotSupportedException` (NET-02.2a.7 and .8). `blockedRouteSection`
  tests the whole barrier set rather than TypeScript's nearby subset; every barrier outside that subset fails the
  capsule box test first, so the answer is the same. No rules, compiler, track or protocol version changed.
- **Vectors.** [vehicle-ground.mjs](../../../dotnet/RoadsterRace.Core.Tests/vehicle-ground.mjs) runs in the isolated
  Q146 worker after native track realization.
  - It replays the ten corpus-2 races; every tick hash must match the corpus.
  - It adds one barrier race per circuit, using the corpus recorder's inside-corner hazard search with a cheap contact
    pre-filter and no presses. San Diego Fleet has no such line. The six barrier races that hit a barrier keep every
    substep (review F1, 2026-12-20; the first cut kept only ±60 ticks around each contact, 1,706 of 29,694).
  - Read tracing on every recorded call finds 25 checkpoint fields that pure-ground substeps never read or write, such
    as flight, lap and recovery fields, `time`, `lineError` and `slipAngle`.
  - Each substep stores its input as a change from the previous result over the other fields. The result is a
    stateHash v1 digest: tick `2·tick+substep`, the excluded fields masked, and the returned point's height and progress
    as two named contact entries. Events are stored verbatim.
  - Output: `vehicle-ground.json.gz`, 1.69 MB (was 997 KB), 16 races, 63,029 substeps (33,335 corpus, 29,694 barrier),
    208 with barrier contact and 13 collision events. 23 substeps that launched or fell were left out.
  - Reproduce with `node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs dotnet/RoadsterRace.Core.Tests/vehicle-ground.mjs`
    (add `--write` only for regeneration).
- **Results.** [VehicleGroundTests](../../../dotnet/RoadsterRace.Core.Tests/VehicleGroundTests.cs) recompiles every line
  with the C# compiler and checks the route digest. It then runs every substep with the excluded fields set to junk
  values, requires them unchanged, and matches every digest and event bit for bit.
  - Negative controls: a one-bit input change fails its digest; `DriftGripLoss` raised by 1e-10 in the code fails at
    `canyon-south-rim-1p-1l` tick 654 (reverted).
  - A third test keeps the grip, response, drag and surface names of `SupportQueries.SampleSurface` equal to
    `VehicleRules` on all ten circuits.
  - Review F1/F2 (2026-12-20): the replay test pins the 16 race IDs, each race's substep count, 63,029 substeps and 13
    collision events; emptying only `lax-barrier` in an output copy fails it. A fourth test samples Newport Island's
    longest straight 0.6 m beyond the vehicle-clear edge on both sides and expects the blend
    excess / `VehicleRules.SurfaceTransition` (0.5); changing either 1.2 m copy alone fails it (both reverted).
    Geometry, physics and historical fixtures are unchanged.
- **Limits.** These are substep checks, not race replay: tick hashes stay with NET-02.2a, and native V8 was not
  compared. The NET-02.2a.7 row also gated on per-tick hashes, which need recovery and `commitMotion`; the owner
  restated it as for .6 on 2026-12-20 (see below). Unity Editor, iPhone IL2CPP and devices were not run (NET-02.3.2).

## NET-02.2a.7 verification (2026-12-20)

- **Scope and owner decision (2026-12-20).** "Approve checking every substep for the .7 gate, like .6": the exit gate
  is every recorded substep, not per-tick hashes, which stay with the NET-02.2a integration row (they also need
  recovery and `commitMotion`). Recovery stays with NET-02.2a.8. No rules, compiler, track or protocol version changed.
- **What was ported.** [CarSimulation](../../../unity/Assets/RoadsterRace/Core/Vehicle/CarSimulation.cs) now ports the rest
  of `integrate` and all of `integrateFlight` in `src/core/simulation.ts`.
  - Presses: Thrust and Hop with their outcomes (`fired`, `recharging`, `unavailable`, read once with `TakeOutcome`).
    The Hop needs a supported car or a Hop-activated ramp under it. Thrust burns on the ground and in flight.
  - Launches: ramp and crest takeoffs (`takeoffCrossing`), ski crests (`terrainTakeoffCrossing` with its minimum
    speed) and falls off support, each interpolated inside the substep as TypeScript does.
  - Flight: launch and in-flight guidance (`assistFlight`, `flightHeading`, `projectNear`), hop and ramp gravity
    (72 and 36 m/s²), a manual Hop entering an authored jump corridor, jump approval (including San Diego Fleet deck
    landings), landing at the interpolated crossing, the flight sweep with column protection, and the barriers a Hop
    may clear (`permittedHopBarriers` and the approved-crest cliff faces). Flight constants are in
    [VehicleRules](../../../unity/Assets/RoadsterRace/Core/Vehicle/VehicleRules.cs).
    [BarrierSweep.Sweep](../../../unity/Assets/RoadsterRace/Core/Vehicle/BarrierSweep.cs) gains the flight arguments.
  - A call that would recover the car (a crash, an unapproved landing or a splash, or a recovery hold) throws
    `NotSupportedException` naming NET-02.2a.8. `Geometry/**` and `Route/**` are unchanged. The lane projection and
    corridor test are a private copy in `CarSimulation`, because the compiler's copies are private to `RouteCompiler`.
- **Vectors.** [vehicle-flight.mjs](../../../dotnet/RoadsterRace.Core.Tests/vehicle-flight.mjs) runs in the isolated Q146
  worker after native track realization, with the same encoding as .6. It records 48 races (review F1/F2 response,
  2026-12-20; the first version recorded 45):
  - The ten corpus-2 races, replayed (every tick hash must match the corpus). Only the substeps .6 leaves out are
    recorded: a queued press, a Thrust burn, flight, or a launch or fall during the call.
  - Every substep of 19 jump and Hop races: seven jump races (one line through each jump branch on Santa Monica, LA
    nights, Grand Canyon and Capitan Yosemite, and the San Diego Fleet main line with its four deck crossings) and
    one race on each of the twelve Hop lanes. A lane race presses Hop at the
    first searched distance before the obstacle (or Fleet support ramp) that clears it, finishes and never recovers.
    On the ten obstacle lanes "clears" means every Hop flight takes off before the named obstacle, has it permitted,
    touches no barrier at all and lands inside the lane's width beyond it. A permitted sweep alone is not a clear
    (review F1). A Fleet support Hop must land on its deck crossing.
    Every race presses Thrust once per flight when it is ready. Each press repeats 30 ticks later, so the
    "recharging" outcome is covered. On LAX center-way and the Launchsite utility wing, no Hop with Thrust in its flight
    passes the clear test, so those races use Thrust only on their other flights.
  - The non-ground substeps of 19 further races: on all ten obstacle lanes, a late or early Hop whose flight hits the
    named obstacle (a collision event on that obstacle's footprint edge, within 1e-6 m, and on no other barrier's
    edge; short probes search the leads, then the kept race runs in full), four .6 barrier lines with a launch or
    fall, and a line that leaves support on five circuits. Collisions with other barriers, and collisions during falls,
    no longer count as a miss.
  - Pinned, observed totals (asserted by the generator before it writes or compares, and by VehicleFlightTests from
    the C# port's own transitions unless noted): 97,219 substeps, 97,201 digests and 18 substeps that start a recovery
    (the port must stop there); 15,518 airborne substeps; 3,556 sweeping with a permitted Hop obstacle or crest cliff
    face (generator only, since the port does not expose its permission list).
  - Events (C# pinned): 134 Thrust, 67 Hop, 69 takeoffs, 126 landings and 80 collisions.
  - Launches by origin and crossing (both pinned): every authored jump (Santa Monica, LA nights, the four Fleet deck
    crossings and both Fleet support Hops, which take off inside their ramp corridor, the Grand Canyon crest, the three
    Yosemite creek crests), 17 ski launches on LAX and Snowy Tahoe, 65 manual Hops and 11 falls. Landings by origin and
    crossing are pinned the same way.
  - Corridor entries (a manual Hop acquiring an authored jump in flight, pinned separately): two, valley-creek-crest
    and destroyer-b-return in the corpus races, and both end in recovery.
  - The clearing and hitting lanes are pinned too. Every per-race `stats` entry (airborne count, launches, entries,
    landings) must equal what the port did.
  - Read tracing leaves 13 fields excluded (lap, time and recovery bookkeeping such as `lastSafeDistance`, `lineError`
    and `recoveryCount`).
  - Output: `vehicle-flight.json.gz`, 3.23 MB. Reproduce with
    `node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs dotnet/RoadsterRace.Core.Tests/vehicle-flight.mjs`
    (about 4 minutes; add `--write` only for regeneration).
- **Results.** [VehicleFlightTests](../../../dotnet/RoadsterRace.Core.Tests/VehicleFlightTests.cs) recompiles every line
  with the C# compiler, checks each route digest and runs every substep with the excluded fields set to junk values.
  It matches every digest bit for bit, every event field (point with height, section and course progress, intensity,
  `crossingId`, `flightOrigin`) and every press outcome. Each of the 18 recovery substeps must throw. The 48 race
  IDs and per-race counts are pinned, and so are the totals above, as noted. The .6 ground tests still pass unchanged.
- **Negative controls.**
  - A one-bit change of the vertical velocity in the first Hop flight substep of the LA nights backlot race fails its
    digest (a test).
  - Temporary code changes, each reverted, fail the replay:
    - Hop gravity raised by 1e-9: `canyon-south-rim-1p-1l` tick 240.
    - No Hop permission in the flight sweep: the same race, tick 892 (the crest cliff faces).
    - Thrust in flight along the heading instead of the travel direction: tick 1200.
    - Splash threshold 0.1 m higher: an unexpected recovery stop.
  - Review F2 response: in a temporary copy of the test fixture, removing every race's `stats`, changing one launch
    label or adding one airborne substep each fails the replay.
- **Limits.** These are substep checks, not race replay: tick hashes, `commitMotion` and recovery stay with NET-02.2a.8
  and NET-02.2a, and native V8 was not compared. A manual Hop entering a jump corridor in flight occurs only twice, on
  a crest and an automatic ramp in the corpus races, and both end in recovery. No successful Hop over a crest or
  automatic ramp is recorded (the Fleet support Hops take off inside their ramp corridor). The Fleet support lanes have
  no miss race, since their Hop is a ramp landing. Unity Editor, iPhone IL2CPP and devices were not run (NET-02.3.2).
  The [Codex review](../../reviews/2026-12-20-codex-net-02-2a-7.md) reproduced the first version independently, and
  [round 2](../../reviews/2026-12-20-codex-net-02-2a-7-round-2.md) confirmed the F1/F2 changes. The recoveries the port
  stopped at are ported by [NET-02.2a.8](#net-022a8-verification-2026-12-20).

## NET-02.2a.8 verification (2026-12-20)

- **Scope.** The owner's .6 and .7 gate applies (every recorded substep or call; per-tick hashes stay with NET-02.2a,
  because crash detection by stuck ticks, the grid and lap crediting live in `commitMotion`). No rules, compiler, track or
  protocol version changed; no TypeScript or earlier fixture changed.
- **What was ported.** [CarRecovery.cs](../../../unity/Assets/RoadsterRace/Core/Recovery/CarRecovery.cs) (a `partial`
  `CarSimulation`) ports `recover`, `hazardAhead`, `clearAhead`, `settleAfterRecovery` and `dropCommands` from
  `src/core/simulation.ts`.
  - `Recover(now)` is public: `commitMotion` (NET-02.2a) will call it for a stuck car, and integrate calls it after a flight
    crash, an unapproved landing or a splash. It returns the branch it took (`LastRecoveryBranch`): hazard (a drawn hazard
    at or 12 m before the car: reset just past it, held for 1 s plus the skipped circuit distance / 20 m/s), repeat (a
    second recovery within 15 m of the previous one: reset to the next clear, supported point, held for the distance it
    skips), repeat-blocked (that search found no point) or back (the last safe position).
  - Ability refill: Thrust and Hop become ready exactly when the hold ends; queued presses are dropped with the outcome
    `unavailable`, in the hold too.
  - `CarSimulation`: the three recovery sites in flight and the hold branch of `Integrate` no longer throw
    `NotSupportedException`. `VehicleEvent` gains `Penalty` (the recovery event's hold penalty). `Geometry/**`, `Route/**`
    and the rules are unchanged.
  - [VehicleFlightTests](../../../dotnet/RoadsterRace.Core.Tests/VehicleFlightTests.cs): the 18 null-digest substeps now
    require that the port recovers (their digests are checked here); `SameEvent` and `OptionalString` became internal and
    `SameEvent` checks `penalty`.
- **Vectors.** [vehicle-recovery.mjs](../../../dotnet/RoadsterRace.Core.Tests/vehicle-recovery.mjs) runs in the isolated Q146
  worker after native track realization, with the .6/.7 encoding. Reads and writes of every field are traced (a write of the
  value a field already holds counts). It records 55 races, 21,929 calls, 1.32 MB gzip (`vehicle-recovery.json.gz`):
  - Four kinds of call: **i** 33 integrate substeps that recover (the whole substep, recovery included), **r** 166 direct
    `recover` calls (commitMotion's stuck-tick recovery and probes), **h** 18,639 integrate substeps during a hold and **p**
    3,091 substeps in the 0.25 s after one (the refill).
  - Races: the ten corpus-u2 races (five recover); per circuit a "crash" line (the corpus hazard search's first chord whose
    car is recovered with a hazard penalty; nine circuits, none for LAX within 60 candidates; found once with native Math and
    pinned, and the generator asserts the crash), the .6 barrier line (it only recovers on Canyon) and the .7 support-leaving
    "fall" line, the last two with presses mashed around every recovery ("mash"); an "edge" race calling `recover` with the
    route distance 0.5 m outside and inside the 12 m approach, mid-hazard, at the reset point, 0.01 m beyond it and one lap
    on; a "probe" race with direct calls at 20, 50 and 80 % of the lap with Thrust and Hop queued, a second a moment after the
    hold, then with the previous recovery 14.9, 15 and 15.1 m behind; and the three Hop-miss races that recover.
  - **Branches** (generator and C# both pin them, and each record names its branch): hazard 71 (20 in flight, 51 direct,
    7 of those commitMotion stuck-tick crashes on Newport, Launchsite, Golden Gate and Tahoe), repeat 42, back 86;
    repeat-blocked none. Events 199 recoveries, 15 collisions, 18 splashes. Press outcomes: Thrust fired 73, recharging 371,
    unavailable 6,130; Hop fired 74, recharging 371, unavailable 6,154. Every one of the ten circuits recovers (road, support,
    deck and section handling).
  - **The 18 .7 stops** (substeps `vehicle-flight.json.gz` records with a null digest) are all "i" calls here: the generator
    asserts it and `CoversEveryRecoveryTheFlightVectorsStopAt` checks it from the fixture files.
  - Reproduce with `node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs dotnet/RoadsterRace.Core.Tests/vehicle-recovery.mjs`
    (about 100 s; add `--write` only for regeneration).
- **Results.** [VehicleRecoveryTests](../../../dotnet/RoadsterRace.Core.Tests/VehicleRecoveryTests.cs) recompiles every
  line, checks the route digest and hazard count, runs every call with the excluded fields set to junk values and matches
  every digest, event (with `penalty`), press outcome and branch bit for bit. It pins the 55 race IDs with their call counts,
  and the kinds, branches, events and outcomes from the port's own calls.
- **Negative controls.** All fail the replay, each reverted:
  - Temporary code changes (15): approach 12 m to 11 m, repeat window 15 to 15.2 and `<` to `<=`, hold 1 to 1.0000001 s,
    penalty speed 20 to 21, the repeat search starting at +3 instead of +2, a clear window one metre shorter, a reset one
    centimetre early, a hazard window ending before its reset point, Thrust ready at the recovery instead of the hold end,
    Hop not refilled, queued Hop not dropped, the checkpoint index +1, the last safe distance not reset after a forward
    reset, and a hold that does not drop presses.
  - A one-bit change of the Thrust ready time in the first hold substep of the LAX probe race (a test).
  - In the output copy of the fixture: dropping one race, dropping one hold substep of a race, relabelling one branch.
- **Limits.** These are call checks, not race replay: tick hashes, `commitMotion` (stuck-tick detection, lap crediting after
  a reset) and the grid stay with NET-02.2a, which will call `Recover`. The "edge" and "probe" states set the car's route
  distance and previous recovery distance directly, then call `recover`; real driving reaches them only through
  `commitMotion`. Only seven stuck-tick hazard crashes are recorded in races (four circuits and their mash reruns: LAX has no
  crash line, the others crash through a flight and so are "i" calls). The repeat-blocked branch (no clear point found) and
  `recoveryWaiting` (an occupied respawn in a multi-car race, NET-02.2b) are not exercised: the hold branch tests
  `RecoveryWaiting` but no vector sets it. NET-02.2a.5 review F1 (a continuous Launchsite stroke lifted 36.46 m early) is
  still open; the hazard spans this port consumes come from that compiler. Native V8 was not compared. Unity Editor, iPhone
  IL2CPP and devices were not run (NET-02.3.2).

## NET-02.2a integration verification (2026-12-20)

- **Scope.** The integration row's own gate: per-tick stateHash v1 parity over the ten single-car corpus-2 races, and
  .NET µs per step recorded (not gated). No rules, compiler, track, contact or protocol version changed; no TypeScript,
  `src/**` or earlier fixture changed. The report tool lives in `dotnet/RoadsterRace.Divergence/` instead of `tools/`
  (a `tools/` change would rebuild Pages and the Capacitor IPA; `dotnet/**` stays C#-only under CI-01).
- **What was ported.**
  - [CarCommit.cs](../../../unity/Assets/RoadsterRace/Core/Simulation/CarCommit.cs) (a `partial` `CarSimulation`):
    the `RaceSimulation` constructor's start state (now set by every `CarSimulation` constructor; a lap count from 1
    to 6), `commitMotion` (road snap, drift, invalid-flight hold, the grid hold and its stuck-tick recovery, progress
    credit capped at 1.5 times the motion, checkpoints, last safe distance, stuck-tick `Recover`, laps and the finish
    with its interpolated crossing), `finishTick`, the presses and `markContact`, and one car's contact pass
    (`separateBody` with the pass's correction and Hop permission, then the 43 m/s cap). `VehicleEvent` gains `Lap`
    (the `lapSummary` of lap and finish events).
  - [SingleCarRace.cs](../../../unity/Assets/RoadsterRace/Core/Simulation/SingleCarRace.cs): a one-car `LocalRace` stepped by
    the single-car path of `stepRacersUsing` (respawn occupancy, integrate, four contact passes, `commitMotion`, ticks),
    its snapshot and hash, and `StartingGrid.Pose` (`gridPose`). A single car has no grid allocation: `startingGrid`,
    `rowLayout` and `staggeredGrid` run only for two or more cars and stay with NET-02.2b.2.
  - [FirstDivergence.cs](../../../unity/Assets/RoadsterRace/Core/Simulation/FirstDivergence.cs): the replay that stops at
    the first different tick hash (keeping the port's snapshots of that tick and the one before) and `SnapshotDiff`
    (every hashed field in hash order, doubles by bits, NaN as one class, absent equal to null).
- **Results** ([RaceReplayTests](../../../dotnet/RoadsterRace.Core.Tests/RaceReplayTests.cs)).
  - All ten corpus-2 races replay from their stored lines and presses only. All 22,803 tick hashes match (22,793 steps
    and the ten start hashes), and so do all 82 stored snapshots field by field. Each race ends at its recorded tick, and
    every finish time matches bit for bit. The event totals match: 10 recoveries, 1 hazard crash, 45 Hops and 69 Thrusts.
  - Extra per-tick vectors ([race-ticks.mjs](../../../dotnet/RoadsterRace.Core.Tests/race-ticks.mjs), isolated Q146 worker,
    `race-ticks.json.gz` 370 KB) cover code the corpus never reaches. All 41,528 further tick hashes match.
    - Grid: 30 races, where the corpus line's car starts at `gridPose` slots 0 and 1 with `gridPending`, as
      `LocalRace` places a multi-car grid. Every pose matches bit for bit. Every car leaves the grid at tick 81. Ten
      "held" races keep the car behind the line with a contact marked, and the grid hold's stuck-tick recovery runs at
      tick 120.
    - Line races: nine one-lap races on .6–.8 fixture lines (barrier, fall, jump and Hop lines on Capitan Yosemite, San
      Diego Fleet and Snowy Tahoe). They were chosen because the contact pass changes the car there. The change is only
      a speed recomputation after flight substeps (11 times), which `commitMotion` repeats at once. In no race does the
      pass move the car: with the pass removed, all 49 recorded races still match every tick. Across the 96 line
      variants measured, the pass changed only the speed.
    - Contact-pass vectors: 35 cars pushed 0.3 m into a barrier, with one substep run through the real `stepRacers`
      (`integrate` replaced by "no move" on that instance) and captured on entry to `commitMotion`. They are seven
      grounded states from the .6 barrier lines, each also over the speed cap and with a `-0` velocity, and seven
      Hop-lane states: in a permitted Hop above the obstacle (left in place, 7/7) and in a ramp flight (pushed out, 7/7).
      All 35 match field by field.
  - The report tool's own test: a changed recorded hash is reported at its tick (1234) with both snapshots. A one-bit
    heading flip at tick 700 is reported at 700, and the diff names only `cars[0].state.heading`.
  - The .NET suite passes 59/59 (54 earlier tests, whose `CarSimulation` now starts from the start state, plus 5).
- **Negative controls.** Temporary code changes, each reverted, fail the replay:
  - In the corpus: progress cap 1.5 to 1.49 (Capitan Yosemite tick 1325); checkpoint gate 0.8 to 0.5 road widths
    (Golden Gate 595); no lap-crossing interpolation (Canyon 2516, its finish); last safe distance never updated (Canyon
    1); no drift hysteresis (Canyon 610); an invalid flight crediting progress (Canyon 1900); no Hop permission in the
    contact pass (Canyon 893).
  - In the grid races: stuck threshold 120 to 119 (held race tick 119); the grid hold never released (tick 81).
  - In the pass vectors: no flight protection, no speed cap and no `-0 + 0` velocity add each fail. Dropping the pass
    fails the pinned speed-recomputation count.
  - Two changes cannot be told apart for one car and pass: three contact passes instead of four (the first pass already
    separates by depth + 2 mm), and a doubled motion budget (with no other car the budget equals the moved distance).
    Both matter only when another car's correction moves the car (NET-02.2b).
- **Report tool.** `dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- replay` reports every race
  ([usage](../../../dotnet/README.md#races-and-first-divergence-report-net-022a-net-022b)). End to end, with the drift
  hysteresis temporarily removed, it reported Snowy Tahoe at tick 480 (expected `75c9f677c9f5b652`, actual
  `b1bbc41727f375cd`) and wrote the port's snapshots of ticks 479 and 480.
  [reference.mjs](../../../dotnet/RoadsterRace.Divergence/reference.mjs) wrote the TypeScript snapshot of tick 480, which
  hashes to the recorded value. `compare` then named the one differing field, `cars[0].state.drifting`
  (expected true). Since the [U2.REV-1 response](../../reviews/2026-12-21-codex-u2-rev-1.md#response-by-the-author-of-the-reviewed-work)
  (2026-12-21) the tool also rejects incomplete recordings (F1), keeps the last two matched snapshots when a race ends
  at a different tick (F2), and the replay tests stop at an early finish (F3). The .NET suite passes 62/62.
- **.NET µs per step (evidence, not gated).** Measured on Windows 11 (10.0.26300) with an Intel Core i7-11800H (16
  logical processors), .NET 10.0.16 and SDK 11.0.101, Release, `replay --repeat 7`. The figure is
  `SingleCarRace.Step` alone (presses and hashing excluded), the fastest of seven runs after the verifying replay.
  The two runs gave 38.81 and 38.26 µs per step, step-weighted over the 22,793 steps.

  | Race | Run 1 | Run 2 |
  | --- | ---: | ---: |
  | Newport Island (`coastal-launch`) | 6.27 | 6.45 |
  | Golden Gate | 8.40 | 8.71 |
  | Launchsite (`orbital-launchyard`) | 11.41 | 11.79 |
  | LA nights | 11.57 | 11.60 |
  | Santa Monica | 29.04 | 28.47 |
  | Snowy Tahoe | 37.14 | 36.75 |
  | Grand Canyon (`canyon-south-rim`) | 38.61 | 37.35 |
  | San Diego Fleet | 41.73 | 42.04 |
  | LAX | 42.87 | 43.84 |
  | Capitan Yosemite | 133.27 | 128.24 |

  One car at 60 Hz needs 60 steps per second, so 38 µs per step is about 0.23% of one core (Capitan Yosemite about
  0.8%). This is a desktop JIT figure, not the iPhone IL2CPP figure that U2.1-G gates.
- **Limits.**
  - These are single-car races. Multi-car stepping, contacts, the grid allocation and the starting ghost period are
    NET-02.2b, blocked by Q149.
  - `recoveryWaiting` cannot occur with one car.
  - The pass vectors exercise the separation directly, not through a race.
  - Native V8 was not compared; the TypeScript reference runs under the Q146 twin.
  - NET-02.2a.5 review F1 is still open, and the routes come from that compiler.
  - Unity Editor, iPhone IL2CPP and devices were not run (NET-02.3.2). The new Unity `.meta` files were not opened in
    Unity.

## NET-02.5.1 verification 2026-12-21

- **Source and provenance.** `computerRoute` at `c4e43b8`, using computer v4, compiler v21 and rules v22. The
  isolated Q146 v1 worker realized all ten canonical tracks under native V8 Math and checked their contract SHA-256
  values before injection and after recording. The task checked all eight twin bindings. Native `sqrt` and JS
  32-bit `imul` remained in use. The baseline uses one fixed seed (`20261213`) for every case.
- **Coverage.** Ten canonical circuits × Easy, Normal and Hard × Apex, Vector and Pulse (`opponent` 0, 1 and 2)
  produced 90 full `CompiledRoute` records and 88,187 points. An independent read of the fixture files checked
  the complete matrix against the canonical track index, the track checksums and route versions, finite point fields,
  increasing route distances, matching seam pace and zero route hazards. There are 33 routes with approved jumps,
  including nine with deck crossings, and zero routes with approved Hop shortcuts.
- **Format.** The [fixture index](../../../fixtures/net/cpu/index.json) identifies each gzip JSON file and its track
  checksum. Each file repeats the circuit ID, track version and checksum and contains nine `cases` with planner
  inputs and the full route. JSON keeps round-trip decimals and signed zero. Unset optional fields are omitted.
  The index and ten gzip files total 4,834,678 bytes. The CPU set follows the other U2 fixture sets in using its own
  index and verification. Existing fixtures and the historical U0.2 manifest are byte-identical to the base revision.
- **Reproduction.** Two fresh recordings on Windows with Node 24.20.0 produced identical SHA-256 values for all
  eleven files. A separate read-only run matched every decompressed JSON payload and the index. The read-only
  check compares JSON bytes to allow gzip encoding differences between platforms. Add `--write` to regenerate the
  fixtures in `fixtures/net/cpu/`.

  ```sh
  node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/determinism/record-cpu-routes.mjs
  ```

- **Limits.** The corpus covers one seed on Windows. The C# CPU planner comparison belongs to NET-02.5.2.
  CPU decisions during races, tick parity and device execution belong to NET-02.5.3 and the later U2 gates.

## NET-02.2a.5.1.1 verification 2026-12-21

Fixes [OI-17](../../OPEN_ISSUES.md) as the [approved plan](early-lift-closure.md) sets (Q159 A, Q160 A, Q169–Q172 A).
Web compiler (`src/core/start-finish.ts`, `route.ts`; the room server bundles the same code) and C# port
(`Route/StartFinish.cs`, `RouteCompiler.cs`) changed together; `COMPILER_VERSION` stays 21.

- **Rule.** `trimDrawing` / `Trim` mark the synthetic early-lift closing step (`closing`). `continuityError` /
  `Compile` check only the recorded touch steps against the 32 m lost-contact limit, as before. A closing step over
  32 m closes the lap with at most 40 m of road left and is otherwise rejected with "Complete one lap and finish
  anywhere across the start/finish line."; a closing step within 32 m is unchanged.
- **Course position (documented at `roadLeftToLine`).** Road left is `track.length` minus the course progress of the
  last counted sample, modulo the lap. Progress comes from the lap-progress projection (`projectCourse` /
  `CourseProjection.Project`, authored branches included), followed along the stroke from its first sample as lap
  validation does (previous point and progress, no pace hint). A pace hint would bias a point 40 m out by tens of metres,
  so it is not used. Diagnostic on all ten circuits: for 292 real U0.4 `clean` prefixes ending 25–48 m before the
  gate, the nearest-only and continuity projections agree exactly; with a sideways off-road ending 20–30 m beside the
  gate, nearest-only jumps to another leg on LAX (247 m) and LA nights (87 m), while continuity keeps the approach leg
  (35 m). So the continuity form is unambiguous where the rule applies. On curved approaches (Launchsite, Santa Monica,
  San Diego Fleet, Golden Gate) a point beside the gate axis can really be on the road further back, and its road left
  is correspondingly larger.
- **Byte-identical gate (Q169 A holds).** A scratch harness compiled every input at `ae397ad` and again after the
  change: 153 U0.4 compile requests (103 accepted), 162 net-corpus and corpus-u2 lines and 20 duel-reference lines.
  332 of 335 results are identical, **no previously accepted line changed**, and the only differences are the three
  curved-gate `lift-too-early` messages (Launchsite, Santa Monica, San Diego Fleet: "Part of your line is missing" →
  "Complete one lap…", closes PAR-072). The 90 NET-02.5.1 CPU routes verify byte-identical
  (`tools/determinism/record-cpu-routes.mjs`, read-only). The 160 existing U0.4 traces keep identical events, notes and
  expected results; only those three expected results changed.
- **Expected effects reproduced.** Launchsite `clean#0` prefixes 440 / 444 / 448 / 451 / 452 (road left 47.09 /
  42.45 / 37.40 / 33.30 / 31.89 m, closing steps 40.225 / 39.192 / 36.460 / 33.127 / 31.818 m) now give
  "Complete one lap…" / "Complete one lap…" / accepted / accepted / accepted, identically in TypeScript
  (`tests/unit/early-lift.test.ts`) and C# (`RouteCompilerTests.EarlyLiftClosesWithFortyMetresOfRoadLeft`). All ten
  `lift-too-early` drawings say "Complete one lap…"; the ten `lift-before-line` routes and ten `lost-contact`
  rejections are unchanged; a recorded 40 m mid-lap gap stays "Part of your line is missing", also when the lap then
  lifts 33–40 m early.
- **Fixtures (Q170 A).** U0.4 adds `lift-road-35`, `-40` and `-41` on every circuit (193 cases; index, README and
  manifest regenerated). 35 and 40 m are accepted everywhere; 41 m is rejected everywhere except Golden Gate, whose
  41 m closing step is 29.79 m, within 32 m, so the unchanged condition applies. The closing step exceeds 32 m at 35 m
  of road left on eight circuits (not Newport Island 31.94 m or Golden Gate 28.31 m) and at 40 m on nine (not Golden
  Gate); per-circuit values are in the [U0.4 README](../../../fixtures/reference/drawing/README.md). The 40 m end point
  is the centerline point at 40 m, moved forward by whole half-millimetres until its millimetre-rounded position
  measures at most 40 m (rounding alone put five circuits at 40.0001–40.0002 m).
- **Parity.** Q146 vectors regenerated and verified: stage B `drawing-route` 193 traces, 183 compiles, 124 accepted,
  18 hazard routes, 124,156 points; stage A `drawing-stage` 144 prepared strokes, 91,569 samples, 65 repairs. The
  Release .NET tests match the twin on every compile and stage vector.
- **Limits.** Physical iPhone check (NET-02.2a.5.1.3) pending. Independent review is NET-02.2a.5.1.2.

## NET-02.2b.2–.4 verification 2026-12-21

One Netcode turn under Q174 A, contact v3 with the 3 s starting ghost (Q173 A). The owner approved the turn plan, a
one-off file scope (the C# core, `dotnet/**`, the corpus-2 recorder and fixtures, `tests/unit/net-corpus-u2.test.ts`), no
A-param loader and the shared stepper. No `src/**`, `server/**`, protocol, rules, compiler, contact or track version
changed. Commits are listed in the [handoff](../../../AI_HANDOFF.md).

- **What was ported** (all under `unity/Assets/RoadsterRace/Core/`).
  - [StartingGrid.cs](../../../unity/Assets/RoadsterRace/Core/Simulation/StartingGrid.cs): `gridPose`, `startingGrid`,
    `rowLayout`, `clearStart` and the `staggeredGrid` fallback. JavaScript's sort is stable, so both sorts are stable
    insertion sorts with the TypeScript comparators.
  - [VehicleContact.cs](../../../unity/Assets/RoadsterRace/Core/Vehicle/VehicleContact.cs): `CONTACT_RULES` v3,
    `vehicleContact` (including the terrain height check and the widened staggered-grid test), `sweptContact` and
    `contactImpulse`.
  - [LocalRace.cs](../../../unity/Assets/RoadsterRace/Core/Simulation/LocalRace.cs): `RaceStepper` is `stepRacersUsing`
    for one to eight cars (recovery occupancy, ghost-pair seeding and removal, integrate, four Jacobi passes with the
    swept first pass and the box broad phase, impact and scrape cooldowns, the "unmoved car skips its barrier sweep" rule,
    then `commitMotion`), with the optional solver counters; `LocalRace` keeps the clock as `tick * dt`, the contact log,
    snapshot, restore and hash. `SingleCarRace` is now a one-car `LocalRace` (one stepping path, as in TypeScript).
  - `ApplyContactPass` gains the skip-sweep flag; `FirstDivergence` replays any number of cars, with seats on presses.
- **Corpus-2** ([index](../../../fixtures/net/corpus-u2/index.json)): `record-corpus-u2.ts` now records every scenario,
  and `record-net-corpus.mjs` requires every coverage count to be non-zero. 46 races, 3.49 MB (limit 5 MB), coverage
  536 car impacts, 108 recoveries, 24 hazard crashes, 678 Hops, 1,114 Thrusts. The ten single-car files came out
  byte-identical to U2.R.4's. A second recording into a new directory matched all 47 files byte for byte. The 127
  historical `fixtures/net/corpus` files and the U0.2 manifest kept their SHA-256 digests. Recording took 57 s under the
  twin; `tests/unit/net-corpus-u2.test.ts` (now 46 races, the historical scenario list, contact 3) replays all of them in
  about 50 s.
- **Against the historical native-math corpus** (same 36 scenarios). Presses match in all 36; lines in 24, the other 12
  differ only in seat 1 on Capitan Yosemite, Launchsite, San Diego Fleet and Snowy Tahoe, by at most 1.8e-12 m (that
  seat's line is generated with trigonometry, now the shared math). Tick counts match in 35. The exception is Grand Canyon
  `canyon-south-rim-2p-1l` (3,929 to 3,978 ticks): seat 1 has one more recovery, one Hop fewer, one Thrust more and
  finishes 0.82 s later. Elsewhere finish times differ by at most 6.8e-10 s. Impacts match race by race (536). 96,516 of
  96,729 hashes differ, from tick 1 (tick 0 on Santa Monica), as U2.R.4 found for single-car races.
- **Results** (.NET suite 70/70; [MultiCarReplayTests](../../../dotnet/RoadsterRace.Core.Tests/MultiCarReplayTests.cs),
  [MultiCarVectorTests](../../../dotnet/RoadsterRace.Core.Tests/MultiCarVectorTests.cs)).
  - **NET-02.2b.4 gate.** All 36 multi-car races (142 cars, 96,693 ticks) match every tick hash from their stored lines
    and presses, end at their recorded tick with every car finished, and match every finish time bit for bit and their
    event counts. All 342 stored multi-car snapshots match field by field; `StateHashTests` hashes all 424 stored
    snapshots. The ten single-car races still match through the shared stepper. Solver coverage over the 36 races: 12,642
    resolved pair contacts (8 found only by the swept test), 22 pairs seeded as ghosted, 19,436 ghost skips, 135 recovery
    waits, 3,684,916 eligible pairs (3,415,617 rejected by the boxes).
  - **NET-02.2b.2 gate** ([multi-car.mjs](../../../dotnet/RoadsterRace.Core.Tests/multi-car.mjs), isolated Q146 worker,
    `multi-car.json.gz` 594 KB). Grid: 452 allocations match bit for bit or with the same error: every corpus line set
    at every rotation, two to six identical anchors at every rotation, and narrowed gates (two car widths plus 1 m: 40
    staggered placements; 0.4 m wider than a car: "no safe space"), 382 placed and 70 errors. Ghost: on every circuit a
    held pair seeded as ghosted in the step of tick 180 and an edge pair (the second car moved, at rest, just ahead of the
    first at the start of tick 180) whose first resolved contact is `3:0:0:1` (time 3, pass 0); every tick hash of the 20
    races matches. These ghost races need the contact resolution of .3 to show the boundary, so their test runs with it.
  - **NET-02.2b.3 gate.** 2,040 contact-function cases (200 seeded pairs per circuit plus coincident, parallel, crossing
    and nose-to-tail capsules): 702 overlaps with their impulses and 946 swept contacts match bit for bit. For every corpus
    race, all 12,642 resolved pairs (time, pass, i, j) in order, all 946 car-impact and scrape events (seats, time,
    intensity, point) and the solver counts match. The all-pairs reference replays the ten six-car races tick for tick.
- **Negative controls** (temporary changes, each reverted; the multi-car tests fail unless noted): the ghost ending one
  substep late (`now > 3`; the edge races at tick 181; the corpus alone does not detect it); three contact passes;
  a doubled motion budget; no ghost-pair seeding (tick 181); no scrape cooldown; the barrier sweep for unmoved cars
  (LAX 6-car tick 1887); no swept test; no recovery occupancy (San Diego Fleet 4-car tick 1633); row ties by player
  instead of rotated slot (tick 0). An accumulated clock instead of `tick * dt` fails all 36 corpus races at tick 47 or
  144. Not detected: an unstable staggered-grid sort. Distinct candidates tie only when an anchor lies exactly midway
  between two 0.25 m candidates, which no vector reaches; the port's sort is stable by construction.
- **.NET µs per step (evidence, not gated).** Windows 11 (10.0.26300), Intel Core i7-11800H (16 logical processors),
  .NET 10.0.16, Release, `replay --repeat 7`, `LocalRace.Step` alone, fastest of seven runs, step-weighted. Two clean
  runs (a first and a third run overlapped other work and are discarded):

  | Cars | Races | Steps | Run 2 | Run 4 |
  | ---: | ---: | ---: | ---: | ---: |
  | 1 | 10 | 22,793 | 28.95 | 29.00 |
  | 2 | 11 | 29,731 | 47.86 | 46.74 |
  | 3 | 2 | 4,014 | 22.84 | 22.49 |
  | 4 | 11 | 30,040 | 96.44 | 95.32 |
  | 5 | 2 | 4,939 | 31.29 | 30.15 |
  | 6 | 10 | 27,969 | 153.94 | 152.49 |

  Four-car races per circuit (run 2 / run 4): Newport Island 23.85 / 23.57 and 26.93 / 26.52 (two laps), Golden Gate
  32.29 / 31.47, Launchsite 37.00 / 36.02, LA nights 41.37 / 41.52, Santa Monica 79.86 / 77.28, Snowy Tahoe 108.51 /
  108.86, San Diego Fleet 120.80 / 117.83, Grand Canyon 124.63 / 123.38, LAX 155.87 / 154.77, Capitan Yosemite 202.99 /
  201.00. At 60 Hz, 96 µs per step is about 0.6% of one core (Capitan Yosemite about 1.2%). The single-car figure is lower
  than NET-02.2a's 38.3 µs on the same machine (2026-12-20); not investigated. Desktop JIT, not the iPhone IL2CPP figure
  that U2.1-G gates.
- **OI-12 cold page load (Q176 A; for the PM's OI-12 update).** Same PC, 58 GB free. A freshly started Vite 8.3.4 dev
  server (`node node_modules/vite/bin/vite.js --host 127.0.0.1 --port 5173 --strictPort`, ready in 272 ms, existing
  dependency cache) and one page load in headless Google Chrome through Playwright's `chrome` channel (the installed
  Playwright browsers are build 1228, this Playwright expects 1248, and nothing was installed): DOMContentLoaded 414.1 s,
  `load` 419.3 s, first canvas or button 419.4 s. A second load on the same server: DOMContentLoaded 5.1 s, `load`
  225.8 s. Vite logged a client error, "Failed to fetch dynamically imported module .../src/presentation/scene.ts", at the
  end. Free disk space does not explain the slow first load; the cause is still not established. No browser spec was run.
- **Reproduce.**

  ```powershell
  Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
  dotnet test dotnet/RoadsterRace.Core.Tests -c Release
  dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- replay --repeat 7
  node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs dotnet/RoadsterRace.Core.Tests/multi-car.mjs
  node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/duel-audit/record-net-corpus.mjs --output $env:TEMP\corpus2-check
  ```

  The generator without `--write` checks the stored vectors. The recorder needs a new directory outside `fixtures`;
  compare its files with `fixtures/net/corpus-u2` (the 47 files matched byte for byte).
- **Limits.** Native V8 was not compared (the reference is the Q146 twin). Unity Editor, iPhone IL2CPP and devices were
  not run (NET-02.3.2). The new Unity `.meta` files were written by hand and not opened in Unity. Multi-car races beyond
  six cars: seven and eight (allowed up to `ARCH_MAX_SEATS` 8) are not covered by any race or vector. Independent review: U2.REV-2 within AUD-01.1
  (Q175 A).

## NET-02.5.2–.3 verification 2026-12-21

One Netcode turn under Q174 A at contact v3 with the 3 s starting ghost (Q173 A). The owner approved the turn plan with
Q178 A (one-off scope: the C# core, `dotnet/**`, the Solo recorder in `tools/duel-audit/`, `fixtures/net/solo-u2/`,
`tests/unit/net-solo-u2.test.ts`), Q179 A (34 Solo races) and Q180 A (tick order: human presses, CPU controller, step).
No `src/**`, `server/**`, protocol, rules, compiler, contact, computer or track version changed. Commits are listed in
the [handoff](../../../AI_HANDOFF.md).

- **What was ported** (under `unity/Assets/RoadsterRace/Core/`).
  - [Computer/ComputerPlanner.cs](../../../unity/Assets/RoadsterRace/Core/Computer/ComputerPlanner.cs): `computerRoute`,
    meaning the lane offset, the seeded sine variation (`imul` as unchecked 32-bit multiplication), the two safe
    fallbacks, the corner-grip speed, the crest floor, jump and ski-takeoff approaches, and three braking passes across
    the seam. C# route points are immutable, so the planner returns a new `CompiledRoute` with the planned speeds.
  - [Computer/DriverProfiles.cs](../../../unity/Assets/RoadsterRace/Core/Computer/DriverProfiles.cs): `COMPUTER_VERSION` 4,
    `AI_TUNING`, the San Diego Fleet pace and Thrust share, `AI_DRIVING` and `CPU_DRIVERS`.
  - [Computer/PlannedGrip.cs](../../../unity/Assets/RoadsterRace/Core/Computer/PlannedGrip.cs): `plannedGrip`, one per car
    and route, built lazily. Only the Thrust decision reads it; `CarSimulation` keeps calling `TrackQueries.SampleSurface`.
    `ComputerTests.TheSimulationNeverReadsThePlannedGrip` fails if any simulation, vehicle, geometry, route, state or track
    source names it.
  - [Computer/ComputerController.cs](../../../unity/Assets/RoadsterRace/Core/Computer/ComputerController.cs): `stepComputers`,
    `computerTraffic`, `computerPaceLimit`, `shouldComputerThrust` and `shouldComputerHop`.
  - Small additions: `RouteCompiler.PracticeSamples` (`createPracticeSamples`), `DrawingPace.PaceMin`/`PaceMax`
    (`PACE_RANGE`), `BarrierSweep.Blocked(points)` (the many-point `blockedRouteSection`), `CarSimulation.Route`, and a
    per-tick hook on `FirstDivergence.Replay` and `ReplayFullRace`.
- **NET-02.5.2 gate** ([ComputerTests](../../../dotnet/RoadsterRace.Core.Tests/ComputerTests.cs)).
  - All 90 NET-02.5.1 routes (88,187 points) match their fixtures in every field bit for bit: header, cleanup, jumps,
    crossings, and every point's x, z, y, course progress, section, distance, planned speed and curvature.
  - [computer.mjs](../../../dotnet/RoadsterRace.Core.Tests/computer.mjs) (isolated Q146 worker, `computer.json.gz` 201 KB)
    covers three sets of lines: the 90 CPU routes, the 61 distinct drawn corpus-2 lines, and one line per circuit that
    weaves 12 m either side of the course. It matches the profiles, 27,690 planned-grip values and 55,152
    `shouldComputerThrust` decisions (6 m spacing, 12/22/32 m/s, one-car race, no traffic; 7,164 "yes").
  - The CPU routes never leave the road surface (0 grip transitions); the generator asserts this. The drawn lines have
    2 transitions and the weaving lines 265, which is what tests the lower-neighbour lookup.
- **NET-02.5.3 recording** ([index](../../../fixtures/net/solo-u2/index.json),
  [net-solo.ts](../../../tools/duel-audit/net-solo.ts)).
  - 34 races: ten circuits × easy, normal and hard (seeds as `tools/reference-races.ts`), plus the four tournament
    rounds (seed 777 + round, rotations 0–3). Seat 0 is the practice line with the fixed press schedule; seats 1–3 are the
    CPU drivers.
  - Each file stores the human line, a binary SHA-256 digest per route (unset fields as canonical NaN, as written by
    JavaScript), every press with its source, every tick hash and snapshots every 300 ticks.
  - Size and coverage: 1.41 MB (limit 5 MB); 160 car impacts, 22 recoveries, 150 Hops, 424 Thrusts, and 195 CPU presses
    (192 Thrust, 3 Hop). No hazard crashes: no practice or CPU line has hazards.
  - Recording took 36 s under the twin. A second recording into a new directory matched all 35 files byte for byte.
  - [net-solo-u2.test.ts](../../../tests/unit/net-solo-u2.test.ts) replays all races in TypeScript under Q146. It reports
    a changed seed, a changed difficulty and a flipped hash digit, and rejects protected output directories.
- **NET-02.5.3 gate** ([SoloReplayTests](../../../dotnet/RoadsterRace.Core.Tests/SoloReplayTests.cs); .NET suite 78/78).
  - Each race is replayed from its header and human line only.
  - All 34 races (75,049 ticks) match every tick hash, all 102 CPU route digests, all 195 CPU presses (tick, seat and
    ability, in order), all 274 stored snapshots field by field, every finish time bit for bit, and their event counts.
  - [controller.mjs](../../../dotnet/RoadsterRace.Core.Tests/controller.mjs) (`controller.json.gz` 5.6 KB) covers the
    controller beyond the CPU's own path. At each of 384,173 seat-ticks of the 36 multi-car corpus-2 races it asks every
    seat's `shouldComputerHop` (11 "yes"), `shouldComputerThrust` (7,657) and `computerPaceLimit` (SHA-256 of the
    doubles; 132,109 finite, 57,475 set by traffic), without changing the races. It also records 7,746 synthetic Hop
    predictions (2,666 "yes"). All of these match.
- **Negative controls** (temporary changes, each reverted).
  - Planner, caught by the 90 fixtures: phase modulus 627, ski-takeoff window 47 m, a crest floor of 29 m/s, one
    braking pass, and the seam copy dropped.
  - Planner, not caught: two braking passes instead of three, and no crest floor. Neither changes any fixture route,
    because the third pass and the 22 m/s floor are no-ops on these lines.
  - Planned grip and Thrust, caught by computer.mjs: the lower neighbour dropped, the higher neighbour, the Fleet Thrust
    share at 0.82, and no in-flight skip.
  - Controller, caught by the Solo races: decision offset +1 tick (tick 64), pace limit not applied (tick 181), traffic
    during the ghost (tick 13), traffic lane 1.10 car widths, no same-hillside rule, and CPU never Hops.
  - Live grip in the Thrust decision is not caught by the races (the CPU lines stay on asphalt); computer.mjs catches it.
  - Caught by controller.mjs: Hop closing speed 1 m/s, slide lift 17 m/s, Hop curvature limit 0.02, and no support check.
  - **Not detected by any set:** the Hop minimum flight (15 samples instead of 16), the Hop barrier sweep, the landing
    margin of 0.5 m, and the heading tolerance at 15°. On these lines the curvature and support checks decide first.
    These are recorded for U2.REV-2.
- **.NET µs per tick (evidence, not gated).** Windows 11 (10.0.26300), Intel Core i7-11800H (16 logical processors),
  .NET 10.0.16, Release, `solo --repeat 7`, fastest of seven runs, tick-weighted, `LocalRace.Step` and
  `ComputerController.Step` timed separately. Two clean runs: step 134.81 / 136.51 µs, CPU controller 0.64 / 0.66 µs.
  - Normal races (step / controller, run 1 then run 2):

    | Circuit | Step µs | Controller µs |
    | --- | --- | --- |
    | Newport Island | 21.96 / 22.39 | 0.27 / 0.27 |
    | Golden Gate | 28.39 / 27.77 | 0.30 / 0.32 |
    | LA nights | 35.68 / 36.11 | 0.42 / 0.42 |
    | Launchsite | 40.74 / 39.67 | 0.48 / 0.48 |
    | Santa Monica | 95.26 / 96.58 | 0.37 / 0.38 |
    | LAX | 137.80 / 136.56 | 0.40 / 0.39 |
    | Grand Canyon | 138.81 / 139.62 | 0.69 / 0.70 |
    | Snowy Tahoe | 142.16 / 144.66 | 0.77 / 0.78 |
    | San Diego Fleet | 149.55 / 146.94 | 0.69 / 0.69 |
    | Capitan Yosemite | 551.42 / 577.25 | 2.21 / 2.37 |

  - Capitan Yosemite Solo is the heaviest case: about 3.4% of one core at 60 Hz, against 202 µs for its four-car
    corpus-2 race. The cause is not investigated. This is desktop JIT, not the iPhone IL2CPP figure that U2.1-G gates.
- **Reproduce.**

  ```powershell
  Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
  dotnet test dotnet/RoadsterRace.Core.Tests -c Release
  dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- solo --repeat 7
  node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs dotnet/RoadsterRace.Core.Tests/computer.mjs
  node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs dotnet/RoadsterRace.Core.Tests/controller.mjs
  node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/duel-audit/record-solo-u2.mjs --output $env:TEMP\solo-check
  ```

  Without `--write` the generators check the stored vectors. Compare the recorder's new directory with
  `fixtures/net/solo-u2` (all 35 files matched byte for byte).
- **Limits.**
  - The reference is the Q146 twin; native V8 was not compared. Unity Editor, iPhone IL2CPP and devices were not run
    (NET-02.3.2), and the new `.meta` files were written by hand and not opened in Unity.
  - The Solo races are one lap with the practice line as the human. The CPU's own Hops are rare (3), and the four Hop
    details listed above are not discriminated.
  - The live web game runs `stepComputers` before cup-replay presses, and its human input arrives between steps. Both
    orders give identical results (by code reading): a press only queues a command that the controller does not read; the stored
    races follow Q180 A.
  - `fixtures/reference/races/README.md` (U0.3, not in this scope) still says the Solo races use five seconds of
    ghosting, while its index says contact v3. Left for the PM.
  - `fixtures/net/solo-u2` is excluded from the historical U0.2 manifest (`tools/reference-manifest.ts`, `f90fa73`, owner
    approval outside the Q178 scope), like `corpus-u2` and `cpu`.
  - Independent review: U2.REV-2 within AUD-01.1 (Q175 A).

## NET-02.2c.1–.2 and NET-02.4 verification 2026-12-21

One Netcode turn under Q174 A at contact v3 with the 3 s starting ghost (Q173 A). The owner approved the turn plan with
Q181 A (one-off scope: the C# core, `dotnet/**`, `tools/reference-manifest.ts` for the exclusion list only,
`fixtures/net/rules-u2/`, `tests/unit/net-rules-u2.test.ts`; `tools/duel-audit/` is already the role's) and Q182 A (the
1,500 byte gate covers every tick of the 80 recorded U2 races; a built worst case is reported, not gated). No `src/**`,
`server/**`, protocol, rules, compiler, contact, computer or track version changed. Commits are listed in the
[handoff](../../../AI_HANDOFF.md).

- **Ported.**
  - [Rules/RaceStandings.cs](../../../unity/Assets/RoadsterRace/Core/Rules/RaceStandings.cs): `courseProgress` and
    `standings`. Laps, lap times and finish times were already recorded by the fixed step.
  - [Rules/Points.cs](../../../unity/Assets/RoadsterRace/Core/Rules/Points.cs) and
    [Rules/Series.cs](../../../unity/Assets/RoadsterRace/Core/Rules/Series.cs): both points tables, `series.ts`, and the
    room's round ranks (`RankFinishes`).
  - [Simulation/CompactCheckpoint.cs](../../../unity/Assets/RoadsterRace/Core/Simulation/CompactCheckpoint.cs): encode
    and restore, [layout](../../../dotnet/README.md#compact-checkpoint-net-024).
  - Matching JavaScript needs the shared `Round` on hundredths (ties up) and stable sorts.
  - Not ported: saved-series versions and migration (saves are outside U2), the v1 `tournament.ts` (the series core
    replaced it) and the Speed Cup's millisecond ties (`src/cup`, not a tournament).
- **Vectors** ([net-rules.ts](../../../tools/duel-audit/net-rules.ts), `fixtures/net/rules-u2`, about 130 KB), built from
  the TypeScript code under the Q146 twin. Each replayed race must first match its recorded hashes. The room's ranks come
  from calling `RoomMachine`'s own `score`, not a copy of it. `net-rules-u2.test.ts` regenerates and compares them.
- **NET-02.2c.1 gate** ([RulesStandingsTests](../../../dotnet/RoadsterRace.Core.Tests/RulesStandingsTests.cs)): standings
  match at all 194,615 ticks of the 80 races (7,012 with a shared rank): order, rank, and progress and finish time bit for
  bit. Lap times match, as do 248 tie cases (90 of them where banker's rounding would differ).
- **NET-02.2c.2 gate** ([RulesSeriesTests](../../../dotnet/RoadsterRace.Core.Tests/RulesSeriesTests.cs)): 342 series and
  1,398 rounds match (140 of the series are the 70 multi-car and Solo races under both tables; 774 unfinished results,
  12 shared titles), as do 21 refusals with their messages. Independently of the new vectors, the four stored rounds and
  11 rule cases of `fixtures/reference/races/tournament.json` match (the twelfth is a save-version refusal).
- **NET-02.4 gate** ([CheckpointTests](../../../dotnet/RoadsterRace.Core.Tests/CheckpointTests.cs)).
  - 196,892 checkpoints over the 80 races: every round trip has the recorded hash and the same pace limits.
  - 5,509 restores then stepped by themselves against the recorded hashes (2,276 with a car airborne or falling, 330 in
    recovery, 1,064 with a finished car), 2,357 restores with queued presses, and one new race per recording restored
    mid-race and run to the end.
  - Size: mean 651 B. Largest by car count: 1: 242, 2: 467, 3: 640, 4: 936, 5: 1,085, **6: 1,391 B** (limit 1,500).
  - 2,173 truncated, altered or foreign checkpoints refused with the race unchanged, including one with a recomputed
    checksum and a wrong state hash.
  - **The CPU pace limit is needed.** It is in neither the NET-01.2 fields nor `stateHash`. Restored without it, all 34
    Solo races diverged.
- **Above the limit, not gated (Q182 A).** A built six-car, six-lap state with every continuous value a full float64 is
  **2,159 B** (the plan's estimate of 1.7 KB was too low). Two simulated six-car, six-lap races without presses peak at
  1,214 B (Newport Island) and 1,340 B (Golden Gate), the two circuits that offer six online seats. Anything that budgets
  1.5 KB per checkpoint for long six-car races should measure them with presses first.
- **Negative controls** (temporary changes, each reverted): banker's rounding in the tie rule fails the tie cases; dropping
  the online total-time tie-break fails the series vectors.
- **All gates, on `7926152`:** `pnpm typecheck`, `pnpm test` (1,815 passed, 19 skipped), `pnpm build`, `pnpm test:legacy`
  (30/30 match HEAD), `dotnet build -c Release` (0 warnings), `dotnet test -c Release` (86/86), the nine earlier vector
  generators and `record-rules-u2.mjs` in verify mode.
- **Reproduce.**

  ```powershell
  Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
  dotnet test dotnet/RoadsterRace.Core.Tests -c Release --filter "FullyQualifiedName~Rules|FullyQualifiedName~Checkpoint"
  node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/duel-audit/record-rules-u2.mjs
  ```

- **Limits.**
  - Unity Editor, iPhone IL2CPP and devices were not run (NET-02.3.2). The new `.meta` files were written by hand and not
    opened in Unity. Encode and restore time was not measured.
  - The checkpoint has no TypeScript implementation: it is checked against the TypeScript-recorded state hashes.
  - It does not carry the wire message's `acks` or `pending`, and the protocol still sends `state` as JSON. NET-03.1
    decides whether to carry the bytes. The checksum finds damage, not forgery.
  - Duel browser suites and `duel:build` were not run: `src/`, `server/` and the protocol did not change.
  - `fixtures/net/rules-u2` is excluded from the historical U0.2 manifest, like the other U2 fixtures.
  - Independent review: U2.REV-2 within AUD-01.1 (Q175 A).

## U2.2.1–.3 verification (2026-12-21)

Commits `e67de6d` (.1), `1038348` (.2), `d295d09` (.3), one turn under Q174 A. The owner approved the plan, the file scope and
keeping the turn for the hosted build. How it works and what it exports: [Unity README](../../../unity/README.md#u22-live-simulation-on-tahoe).
Everything below ran on the Windows Editor (Mono) or .NET. **No iPhone figure and no device hash exists yet.**

- **U2.2.1 gate: met.** One simulated car drives the Tahoe scene in PlayMode and finishes at tick 1,685 with the recorded finish time.
  EditMode covers the clock at 24 to 120 fps, dropped time, interpolation, the snap after a recovery and refusal of damaged data. The
  scene has no Rigidbody or Collider. The live tyre fit against the replay's web-baked fit, over all four cars: tilt p50 0.02°, p95 0.69°,
  max 3.6°; ground height p50 under 1 mm, p95 2.5 cm, max 16 cm. Images of the live race were looked at and not kept.
- **U2.2.2 gate: met.** Four cars run easy, normal and hard back to back in the Bootstrap scene at Medium, headless
  (`-nographics`), each at a different frame time (1/60, 1/24 and 1/13 s). All 12 finish times equal the recording exactly.
  - Step time, Editor Mono, four cars: 5,845 ticks, p50 1.57 ms, p95 1.92 ms, p99 2.48 ms, max 12.67 ms. This shows that the export
    works. **It is not a budget figure:** the phone runs IL2CPP, which is not measured.
  - Planning the nine CPU routes takes about 2.3 s in the Editor, once, when Live is tapped. The app does not respond meanwhile.
- **U2.2.3 gate: Editor part met; hosted build passed; the phone has not produced its hashes yet.** Every compared hash matches (30 + 32 + 35 + 35). Final hashes:

  | Race | Ticks | Final hash |
  | --- | ---: | --- |
  | `snowy-tahoe-1p-1l` | 1,685 | `d9ccc1e8744d8ed5` |
  | `solo-easy-snowy-tahoe-1l` | 1,858 | `0acb7ee8f47bf7f8` |
  | `solo-normal-snowy-tahoe-1l` | 1,996 | `c0badeaca5959dcf` |
  | `solo-hard-snowy-tahoe-1l` | 1,991 | `ea1b1d17980b9be7` |

  - One hash costs 73 µs at p50 and 0.68 ms at most in the Editor, outside `stepUs`.
  - A trial iOS export passed with 0 errors. Its generated IL2CPP code keeps SHA-256, the JSON reader and gzip, so no `link.xml` was added.
- **Negative controls** (kept as tests): one unit in the last place of one car's speed after tick 500 is reported at tick 540; a damaged
  recorded hash, a changed track digit, a wrong rules version, truncated data and a car that never finishes are all caught.
- **Gates on `d295d09`:** EditMode 137/137, PlayMode 22/22, `test_hybrid.py` 49/49, `race-script.mjs --check`, `pnpm typecheck`,
  `pnpm test` (1,815 passed, 19 skipped), `pnpm build`, `pnpm test:legacy` (30/30 match HEAD), `dotnet test -c Release` (86/86).
- **Hosted build passed** (owner dispatch, run
  [50924455370](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50924455370) on `a574848`; Xcode 26.6, SDK 26.5, all seven stages
  exit 0). The export it used came from a clean `export_ios.py` on the same commit (`hybrid-mq4cfw4c`, EditMode 137, PlayMode 22,
  archive SHA-256 `d5f3612debb69932c2441ed64c67cd250e55530a236543c54cb72e0a186fbfd1`).
  - Local check of the download: IPA SHA-256 `286af74dc154f9c0e5f0d8dae9caa5ad858d3fb83ce5bc5dcd7d540ee952b7a1` (matches
    `provenance.json`), ZIP intact, one app, nothing outside `Payload/`, bundle ID and iOS 26.0, UnityFramework ARM64, no signing files.
    `Tahoe.bytes` is inside, byte for byte, and the IL2CPP metadata names the hash check, CPU controller, SHA-256 and JSON reader.
  - Xcode compiled `RoadsterPresentProbe.mm` (its strings are in UnityFramework), the compile half of U2.0.1.
  - The temporary draft release is gone.
- **CI on `a574848`:** Pages `50919382908`, Capacitor IPA `50919383016` and .NET `50919383129`, all success.
- **Limits.**
  - The hosted build only shows that the app compiles and packages. The phone's hashes need the
    [owner check](../../../unity/README.md#u223-owner-check-iphone-16-pro-max), which can share the U2.0.1 session.
  - Four races on one circuit, one lap each. The full corpus on the phone is NET-02.3.2.
  - Pads do not control the scripted car. Input during a simulated race is not covered.
  - The live fit reads the simulation's ground, not the drawn snow triangles, hence the height differences above.

## NET-02.3.1 verification (2026-12-22)

**Gate "report per leg; 0 divergence or listed": met, 0 divergences on Linux x64 and arm64.** Netcode turn; runner
`8c235d3`, CI legs `0486ea5`. How to run it: [dotnet/README.md](../../../dotnet/README.md#full-corpus-run-net-0231).

- **Hosted run** [50956404364](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50956404364) on `0486ea5`, Ubuntu
  24.04.5 LTS, .NET 10.0.16, 4 logical processors on each leg:

  | Leg | Races matching | Tick hashes compared | CPU presses | Tests | Divergences | Report artifact digest (SHA-256) |
  | --- | ---: | ---: | ---: | ---: | ---: | --- |
  | x64 | 80 of 80 | 194,615 | 195 | 86/86 | 0 | `48cf2400be5207e01b212f227208aa0664c5ee28d9cd33c864c871e25ad8a9fd` |
  | arm64 | 80 of 80 | 194,615 | 195 | 86/86 | 0 | `6bac91562fc0988aed2a0fabf59bd3080a596e0201e617692574a6c5fff683c4` |

  The 80 races are 46 of `corpus-u2` (119,532 hashes) and 34 of `solo-u2` (75,083). The artifacts
  `net-02-3-report-x64` and `-arm64` expire on 2027-03-22; this table is the durable record.
- **Negative control**, on both legs: an altered hash at tick 100 in one race of each set, one removed CPU press and a
  missing recording. Each report listed exactly those four, and both altered hashes were reported at tick 100.
- **Local**, Windows x64: the same 80 of 80 and negative control; `--expect-arch Arm64` failed the run as intended.
  `replay` (46 races) and `solo` (34), which now share the runner's loader, still match every tick.
- **Gates:** `pnpm typecheck`, `pnpm test` (1,815 passed, 19 skipped), `pnpm build`, `dotnet test -c Release` (86/86).
  Not run locally: browser, duel and `test:legacy` suites (no `src/` or `server/` change).
- **Limits.**
  - Full corpus means the U2 sets, recorded with Q146 math. `fixtures/net/corpus` uses native browser math and is not
    replayed.
  - CPU routes, rules, checkpoints and the math and query vectors are checked by the tests on each leg, not listed race
    by race in the report.
  - The arm64 leg runs on the .NET runtime (RyuJIT). The iPhone compiles through IL2CPP and Clang, so NET-02.3.2 and the
    U2.2.3 iPhone hash run stay **pending**.

## NET-02.3.2 planning evidence (2026-12-22)

Unity planning turn; no code changed and nothing ran on a phone. The [plan](unity-u2-delivery.md#net-0232-full-corpus-run-on-the-iphone)
waits for the owner. Measured on `96c88e9`:

- **Fixture size.** `corpus-u2` 46 files, 3,659,987 bytes; `solo-u2` 34 files, 1,483,412 bytes (gzip). The ten track contracts are
  2,364,080 bytes, 691,402 as one gzip stream. Total as they are: about 5.8 MB.
- **Packed size.** Trial packing in memory (tracks, 61 different lines as float64, all hashes as 8 bytes, presses): 5,484,729 bytes,
  2,764,364 after gzip. The 194,615 hashes alone are 1,556,920 bytes and do not compress. The trial also held the race
  summaries and stored `sectionId` as a flag only, so the final size will differ slightly.
- **Format gap.** The current `RRS1` file has one line per race, no seat on presses, no `sectionId` and a hash each 60 ticks. The
  corpus needs all four. No sample has an `inputTime`.
- **Math vectors.** Edge section 999 rows, 4,219 bytes; corpus section 10,329 rows, 133,181; sweep 1,048,576 rows, 15,111,900 (gzip
  each). `MathProbe` v2 covers all eight Q146 functions with 64 blocks of 4,096 inputs each and needs no data.
- **Thread safety.** A search of `unity/Assets/RoadsterRace/Core` found no mutable static field. This is a text search, not a proof;
  the PlayMode gate covers the worker thread.
- **Run time.** The .NET `corpus` command took 34.7 s on the PC, start-up included: 80 of 80 races, 194,615 hashes, 195 CPU presses.
  The phone's time is not known. The Editor's Mono step was about 1.6 ms for four cars (U2.2.2), so a full Editor run may take
  roughly five to ten minutes (estimate). That is why it stays out of the exporter's test suites.
- **IPA baseline.** 47,468,740 bytes (`a574848`).

## NET-02.3.2.1 verification (2026-12-22)

Windows PC only: Unity 6000.3.30f1 Editor (Mono) and .NET. **Nothing here ran on an iPhone; the phone run stays pending physical
verification.**

**Finding: Unity reads some decimal numbers wrongly (Q185).** The first full Editor run matched 63 of 80 races. The other 17 were all on
Canyon South Rim, Snowy Tahoe or Santa Monica.

- The exported checkpoints showed equal state one tick before each decoded divergence, then one field a few units in the last place off
  (`courseProgress`, once `steeringRate`). The same run on the main thread gave the same hash, so the worker thread was not the cause.
- A trace of the same ticks on .NET and Mono showed that a centerline point itself differed. `double.Parse` of Unity's class library
  returned 13 of the contract numbers one unit off: Canyon 2, Yosemite 4, LAX 1, Fleet 1, Santa Monica 3, Tahoe 2. For example
  `-110.6081749676868` gave `c05ba6ec56b31d7c`, not `c05ba6ec56b31d7b`. .NET reads all of them correctly.
- The scripted Tahoe check of U2.2 compares one tick in 60 and the difference lasted a tick at a time, so it could not see this.
- Expected on the iPhone too, because IL2CPP uses the same class library. That is an assumption: no phone run without the fix exists.
- Fix: `TrackContractReader` corrects the parsed value to the nearest double with exact integer arithmetic. The contracts, fixtures and
  .NET results are unchanged. An EditMode test compares all 73,789 numbers of the ten contracts with a digest made by Node, and the
  short corpus test now includes a Tahoe race.

| Check | Result |
| --- | --- |
| Full corpus in the Editor, with the fix | 80 of 80, 194,615 hashes, 195 CPU presses, 435 s; the checker reports 0 divergences ([export](../../benchmarks/results/net-02-3-2/editor-mono-2026-12-22.json)) |
| `CorpusRun` on .NET | 80 of 80, 194,615 hashes, 195 CPU presses, 11,328 math rows, 0 mismatches |
| One flipped hash bit in a pack | Reported at its tick with both checkpoints; the run does not pass |
| `corpus-result.mjs` on ten altered exports | Rejects or reports nine; a changed native `sin` block is only a note, as intended |
| EditMode, PlayMode | 142/142, 24/24 |
| `dotnet test`, .NET `corpus` command | 86/86; 80 of 80 races |
| `race-script.mjs --check`, `test_hybrid.py` | pass; 49/49 |
| `pnpm typecheck`, `pnpm test`, `pnpm build` | pass; 1,815 passed, 19 skipped; pass |
| Packs | 11 files, 2,923,923 bytes; `Tahoe.bytes` 181,433 to 181,608 |
| Stats panel, Game View 1284 × 2778 and 2778 × 1284 | Button clear of the text and other buttons, progress counts while the scene runs |

In the Editor the probe's native `min`, `max` and `atan2` blocks differ from .NET. The simulation does not use them (Q146), so the
checker only notes them.

## NET-02.3.2.2 verification (2026-12-22)

**The hosted IPA is built and checked. It has not run on an iPhone; NET-02.3.2.3 stays pending physical verification.**

- **Export.** `export_ios.py` on `c3f929f` (`hybrid-knf3nggt`): EditMode 142/142, PlayMode 24/24, archive SHA-256
  `bdb5894a96bb454eeb22f528fafac6e1adc4a6ce30aa456b61fd6e6c1aa77443`. Two earlier exports did not finish: one failed because the
  new number test read `fixtures/`, which the exported copy does not have (fixed in `c3f929f`), and one was stopped for low PC memory.
- **Hosted build passed** (owner dispatch, run
  [50987389375](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50987389375) on `c3f929f`; Xcode 26.6, SDK 26.5, all seven
  stages exit 0). Commit and archive SHA-256 in `provenance.json` are the ones above.

| Local check of the download | Result |
| --- | --- |
| IPA SHA-256 | `0720b85d3126e3881eee3b4f67281c266f74100600081718efebf682f8e9d89e`, equal to `provenance.json` |
| Size | 50,588,665 bytes, 3,119,925 more than `a574848` (47,468,740); under the 6 MB limit |
| Bundle | ZIP intact, one app, `com.albertgil.roadsterrace.u1`, iOS 26.0, iPhoneOS |
| App and UnityFramework | ARM64, platform iOS, no code signature |
| Signing files, keys, logs | None |
| Packs | All 11 `Corpus/` packs and `Race/Tahoe.bytes` inside, byte for byte |
| IL2CPP metadata | Names `CorpusRunner`, `CorpusRun` and the Q185 number reader |

- **CI on `5269082`** (the last push that started it): Pages `50975350718`, .NET `50975350616`, Capacitor IPA `50975350605`, all success.
  `c3f929f` changed one Unity test and started none.
- **Not checked by the agent:** that the temporary draft release is gone. `probe_transfer.py` deletes it and confirms that in its last stage,
  which only the owner saw.
- **Next:** the [owner iPhone session](../../../unity/README.md#owner-iphone-session-u201-u223-net-0232).

## U2.0.2 engineering (2026-12-22)

**The capture and the extractor are built and tested on the PC. Xcode has not compiled the changed plugin and no iPhone has produced a
trace, so U2.0.2 is not closed.** Owner Q186 A: advance U2.0.2 while the physical iPhone verification is pending. Code `0329043`.
[How it works, rules and procedure](../../../unity/README.md#u202-first-stable-frame).

- **Why a capture was needed.** The U2.0 export holds totals and stalls only. No launch sequence, ready mark or drawable identity was kept.
- **Clock.** Process start (`sysctl`) is wall-clock time, so `t0` is converted to the display clock with a reading taken when UnityFramework
  loads, not read from a monotonic clock. The approved definition says monotonic: the owner accepts this or not when U2.0.2 closes. A second reading at the ready mark exposes a later clock adjustment.
- **Unity's order, read in the 6000.3.30f1 trampoline.** `repaint` runs the player loop, then `presentWith`, then `onFrameResolved`, on the main
  thread. So the drawable submitted after the ready mark is the frame that was just rendered.

| Check | Result |
| --- | --- |
| EditMode, PlayMode | 143/143, 26/26 (one and two new tests), in the project and again in the clean export |
| `node --test unity/Tools/first-stable-frame.test.mjs` | 8/8: steady launch, 300 ms stall, 25.000 and 25.001 ms, 59 intervals, full buffer, frame never shown, not reported or out of order, 14 broken launches each with the right reason, mixed or repeated files |
| Exporter to extractor, end to end | Three files written by the C# exporter give 2,529.9 ms, the value built into them. With one report missing the launch is `unavailable` |
| Plugin syntax | Parsed as Objective-C++ (ARC, arm64 iOS target) by `clang-tidy` with hand-written stub headers, no diagnostics; a misspelled name is caught. **Not a compile against the iOS SDK** |
| Clean export (`export_ios.py`, `hybrid-1h9rmzj6`) | 0 errors, 0 warnings, no project drift. The plugin is in the Xcode sources unchanged and the IL2CPP code declares its three new functions. Archive SHA-256 `23572ac23464c10b854a43c851fb8ea287ebf98516c1c8e0bcdfb563e17920d7` |
| Repo | `pnpm typecheck`, `pnpm test` (1,815 passed, 19 skipped), `pnpm build`, `dotnet test` 86/86 |

- **Assumed until a device shows it:** that `SplashScreen.isFinished` is true by the first scene frame, that iOS still has the prewarm variable
  when the framework loads, and that the capture costs nothing noticeable. It writes one array slot per frame and stops after 1,200 frames.
- **Focus rule checked against device data.** All seven U1.7 iPhone exports have 0 hidden intervals in every run, so a normal launch does not
  report a loss of focus that would make it `unavailable`.
- **Wording to correct with U2.0.2.2.** Comments in `RoadsterPresentProbe.mm` and `LaunchTrace.cs` and the definition text in the export say "before
  main". The generated app loads the framework inside `main()`, before `UIApplicationMain`. The conversion is not affected.
- **Not run:** browser, duel and `test:legacy` suites locally (no `src/` or `server/` change).
- **Unchanged:** Q157 thresholds, the cold-launch definition, every earlier export field and the present-to-present path that U2.0.1 checks.
  The [owner iPhone session](../../../unity/README.md#owner-iphone-session-u201-u223-net-0232) keeps the `c3f929f` IPA, which has no launch trace.
- **Hosted build.** `probe_transfer.py` accepts only an export of the current `main` commit, so the archive above cannot be used after the release
  commit. U2.0.2.2 starts with a new export.

## Queue row 3 verification (2026-12-22)

U2.0.2.2, U2.1-G.1 and GAME-06.3 in one turn (Q190 A). Code `84c8a58`, `904c4b0`, `335eb28`. **All of this is automated or build
evidence. No iPhone has run this build: U2.0.2.3 and U2.1-G stay open.**

- **U2.0.2.2.** The wording in two comments and in the export's definition text now says when the clocks are read: when the app loads
  UnityFramework, inside `main()` and before `UIApplicationMain`. No figure or behaviour changed. Xcode compiled the plugin in the
  [hosted run 51131003302](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51131003302) (owner dispatch).
- **U2.1-G.1.** [`gate-result.mjs`](../../../unity/Tools/gate-result.mjs) applies the Q157 limits and adds none; the
  [owner steps](../../../unity/README.md#u21-g-gate-run) say how to run the gate. A race that differs from its recording or does not finish always
  fails, also in a recording with other faults. A missing figure is never a pass. No app change was needed: 22 races are 778 s of
  gameplay in 842 s, so the owner stops by the race number on screen.
- **GAME-06.3.** No new fixture was needed. `MultiCarVectorTests.MatchesTheStartingGhostRaces` already replays 20 races, two on each circuit, with
  contact v3: a pair held together is seeded as ghosted at tick 180, and a pair that first touches in tick 180 collides there. Every
  tick hash matches. PAR-080, PAR-081, the mode table and the race fixture README now say contact v3 and three seconds.
- **Manifest.** The README is hashed with its folder, so `fixtures/reference/manifest.json` changed in one checksum (owner Q193 A). No race recording changed.

| Check | Result |
| --- | --- |
| `gate-result.test.mjs`, `first-stable-frame.test.mjs` | 15/15 and 8/8. One failing case per limit; 15 missing figures and 21 wrong setups refused |
| Gate checker, end to end | A throwaway .NET program ran the real race loop, session and exporter on a fake clock: 22 races, all limits met. The same with 554.7 s of gameplay is refused, and so are three U1 iPhone exports |
| Clean export (`export_ios.py`, `hybrid-non55v25`) | EditMode 143/143, PlayMode 26/26, 0 errors, 0 warnings; archive SHA-256 `d96020baa44e922ca5b900b48678dc7a53dfc9a150656bb0ebaab32de36ed252` |
| Repo | `dotnet test` 86/86, `test_hybrid.py` 49/49, `pnpm typecheck`, `pnpm build`. Full `pnpm test`: 1,812 passed, 19 skipped, 3 failed on the manifest checksum; after that one line the 10 fixture test files pass (204). The full suite was not repeated on this PC; it passed in the [Pages run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51128184732), 1,834 of 1,834 |

| Local check of the IPA | Result |
| --- | --- |
| SHA-256 | `ca4b3c373094aa0647942cff509cf1a0393138ab2a31c9bbe2013e0a16f5e50d`, equal to `provenance.json`; commit and archive digest there are the ones above |
| Size | 50,612,359 bytes, 23,694 more than `c3f929f` |
| Bundle | ZIP intact, one app, `com.albertgil.roadsterrace.u1`, iOS 26.0, iPhoneOS, build GUID `95cb5762f9c94fcd8201839ad716ec90` |
| App and UnityFramework | ARM64, platform iOS, no code signature; Xcode 26.6, SDK 26.5 |
| Launch capture | UnityFramework holds the capture's `ActivePrewarm` text; the `c3f929f` one does not. The metadata holds the corrected definition |
| Packs | All 11 `Corpus/` packs and `Race/Tahoe.bytes` inside, byte for byte |
| Signing files, keys, logs | None |
| Transfer cleanup | No draft release and no exchange artifact left on GitHub |

- **Not run:** browser, duel and `test:legacy` suites locally (no `src/` or `server/` change).

## Owner iPhone session verification (2026-12-22)

**U2.0.1, U2.2.3 and NET-02.3.2 are met on the iPhone 16 Pro Max. 80 of 80 races match with 0 divergences.** Recorded under
NET-02.3.2.4. This is not U2.1-G evidence. By owner instruction the raw exports are not committed: the owner keeps them, and the repository has the
[checker output](../../benchmarks/results/net-02-3-2/checker-output.txt) and their [SHA-256 values](../../benchmarks/results/net-02-3-2/exports.sha256).

**Owner observations** (no evidence of their own): 59.9 fps on screen, three four-car Live races and one single-car race with `hash OK`, Corpus PASS, no
operational problem. The files below agree with the hash and Corpus results.

| Export (renamed by the owner) | Bytes | Content |
| --- | ---: | --- |
| `tahoe_1.json` | 21,697 | Diagnostics from app start: Newport replay 72 s, Tahoe Medium four-car replay 154 s |
| `tahoe_2.json` | 41,806 | The same record later: the two runs above unchanged, 15 s more replay, Live four cars 107 s, Live one car 34 s |
| `corpus.json` | 64,435 | Corpus run, complete, not filtered, 116.3 s |

**Build identity.** All three carry `unity-0.1.0-eeaa8c91`, `iPhone17,2`, iOS 27.2.1, Unity 6000.3.30f1 and IL2CPP; the Corpus file adds Arm64. The local IPA of
`c3f929f` (SHA-256 `0720b85d…9d89e`, [run 50987389375](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50987389375)) holds build GUID
`eeaa8c9118674e9aa501741061c74958`. The `a574848` and `335eb28` IPAs hold others.

### Determinism

| Check | Result |
| --- | --- |
| `corpus-result.mjs` against `fixtures/` | **`0 DIVERGENCES`**: 80 of 80 races, 194,615 tick hashes, 195 CPU presses, all 11 packs equal to the checkout |
| Separate Python recomputation from the fixtures | Same 80 races and 194,615 hashes |
| Negative control on the phone | Exactly its four cases |
| Altered copies of the export | One changed race digest and one missing race: both `INVALID` |
| Math | 11,328 Q146 rows, 0 mismatches. All 20 gated probe operations equal .NET |
| Ungated probe operations | 11 equal. `min`, `max`, `sin`, `cos`, `atan2` and `exp` differ, the same six as in [U1.6](../../benchmarks/2026-12-15-u1-6-float-determinism.md); the simulation uses the Q146 versions |
| Live races (U2.2.3, main thread) | 4 of 4 match in length, final hash and the 132 sampled hashes (tick 0, each 60th, final). Final hashes also equal the fixtures |

### Performance (Medium, 60 fps cap, portrait, 660 x 1434)

Display figures are present-to-present (`MTLDrawable.presentedTime`). No report was lost or out of order. Times in ms.

| Run | Active s | Shown fps | p95 / p99 / max | Missed | Main thread p50 / p95 / p99 | Render thread p50 / p95 | GPU p50 / p95 / p99 |
| --- | ---: | ---: | --- | ---: | --- | --- | --- |
| Newport replay, 4 cars | 71.7 | 59.743 | 16.668 / 16.668 / 300.028 | 2 | 1.916 / 2.229 / 2.577 | 0.967 / 1.144 | 4.681 / 4.950 / 5.185 |
| Tahoe replay, 4 cars (U2.0.1) | 154.0 | **59.994** | 16.668 / 16.668 / 29.169 | 4 | 1.790 / 2.201 / 2.380 | 0.983 / 15.154 | 6.211 / 6.992 / 7.363 |
| Tahoe replay after the first export | 15.1 | 58.534 | 16.668 / 25.002 / 316.696 | 15 | 1.717 / 2.383 / 3.172 | 0.919 / 1.280 | 7.303 / 11.438 / 13.973 |
| **Tahoe Live, 4 cars** | 107.3 | **59.994** | 16.668 / 16.668 / 16.668 | 0 | 4.773 / 5.620 / 6.108 | 0.629 / 0.824 | 5.975 / 6.145 / 6.274 |
| Tahoe Live, 1 car | 34.4 | 59.994 | 16.668 / 16.668 / 16.668 | 0 | 2.582 / 3.427 / 3.707 | 0.766 / 0.958 | 5.562 / 6.692 / 6.966 |

- **Simulation step on the main thread.** Four cars: p50 2.939, p95 3.548, p99 3.950, max 6.670. One car: 0.846, 1.462, 1.508, 2.729.
- **Memory** (process footprint). Highest 15 s reading 311.0 MiB; highest one-second poll 351.5 MiB, in the Tahoe replay run; Live peaks 333.3 and 302.4 MiB. The
  only sustained figure is 307.1 MiB, from that replay. Corpus read 305.4 MiB at its start and 330.0 MiB at its end. No memory warning in the diagnostics exports.
- **Thermal state.** Nominal throughout both diagnostics exports and at both ends of Corpus. Low Power Mode was off.
- **Launch.** One cold launch, 2,470 ms from process start to scene ready.

**To watch at U2.1-G. Causes not established:**

1. The Newport replay stalled once for 300 ms, 3.3 s into the run. The main thread's longest frame was 296.7 ms.
2. The render thread's p95 was 15.154 ms (p99 15.494) in the 154 s Tahoe replay and at most 1.3 ms in every other run. It may include waiting. The display missed 4 frames in that run.
3. The 15 s replay after the first export opened with a 317 ms stall, missed 15 frames and had a higher GPU p95.
4. What caused the 351.5 MiB peak.

`droppedMs` was 233.333 in the four-car Live run although no shown frame was missed. Inferred: it is the first frame after the 1,001 ms Live load, because Unity's
333.3 ms frame limit less the six allowed ticks (100 ms) is exactly that. It does not change a result.

### What this does not show

- **Not the gate.** U2.1-G needs its own build, 720 s of gameplay and three cold launches. Here Live ran 107 s with four cars; there is no 12-minute memory growth figure.
- **No first stable frame.** This build has no `launchTrace`; U2.0.2.3 stays pending.
- **NET-02.2a.5.1.3** (optional early-lift check, web client) was not reported and stays pending physical verification. iPad stays deferred (Q154).
- **Floats or fixed-point and the F10 wording** are recorded by NET-02.3.3. The result meets the Q189 A condition of 0 divergences.

## NET-02.3.3 closure (2026-12-22)

**Ordinary floats are kept (Q-NET-4, Q189 A) and the F10 wording is confirmed.** All four platforms match 80 of 80 races with 0 divergences.
Results, what was checked, limits and risks: [determinism report](../../benchmarks/2026-12-22-net-02-3-3-determinism.md).
Documentation only; no code, fixture or earlier evidence changed.

## Queue row 1 verification (2026-12-23)

AUD-01.1.1.2, AUD-01.1.3 and U2.1-G.2 in one turn (Q215 A). Code `bdad9a6`, `38b5833`, clock rule `ef0d8e4`; build name `7aea31b`. **PC tools and written steps only.
The app did not change and no iPhone ran anything: U2.1-G and U2.0.2.3 stay open.**

- **AUD-01.1.1.2 (F1, F2).** Before the fix, nine of the audit's faulty cases returned 0 and a missed p99 next to a prewarmed launch returned 2. All are now
  tests. Each file is judged on its own, and a limit missed in a valid file is always `LIMIT MISSED` (Q217 A). What each rule does is in the
  [audit response](../../reviews/2026-12-22-codex-audit-01-1.md#response-by-the-authors-of-the-reviewed-work).
- **Found while testing.** A wall-clock adjustment during a launch changes its launch time: a clock set back by 2 s makes a 4.7 s launch read as 2.7 s. Q221 A does
  not name this case. The owner decided it the same day (Q223 A), before any gate run: the launch is invalid only if the adjustment could change whether it meets 3,000 ms.
  Otherwise its time counts with a `NOTE`. An adjustment before the first clock reading still cannot be seen (Q188 A).
- **AUD-01.1.3 (F5).** Only a whole number of zero or more is a mismatch count.
- **U2.1-G.2.** The gate build is the `335eb28` IPA. `git diff 335eb28..HEAD` shows no change under `unity/Assets`, `unity/Packages` or `unity/ProjectSettings`.

| Gate build | Value, checked on the owner's PC 2026-12-23 |
| --- | --- |
| Build ID | `unity-0.1.0-95cb5762`: version 0.1.0 from the IPA's `Info.plist`, then the first eight characters of build GUID `95cb5762f9c94fcd8201839ad716ec90`. No phone export has confirmed it yet; the `c3f929f` exports followed the same form |
| SHA-256 | `ca4b3c373094aa0647942cff509cf1a0393138ab2a31c9bbe2013e0a16f5e50d` |
| `evidence.txt` | `result: PASS` |
| ProMotion | `CADisableMinimumFrameDurationOnPhone` true in `Info.plist` |

| Check | Result |
| --- | --- |
| `node --test unity/Tools/*.test.mjs` | 42 of 42: gate 25, corpus 9, first stable frame 8 (41 before the Q223 rule) |
| Do the tests notice a broken rule? | 24 rules of the gate checker broken one at a time in a scratch copy: 23 noticed. The other still ended as INVALID through a second rule; its test now checks the reason. The old corpus checker fails 6 of the 9 new corpus tests |
| Real export format | A throwaway .NET program ran the app's own race loop, session and exporter on a fake 60 Hz clock: 22 races, 42,773 ticks, 746 compared hashes, 778.5 s, all limits met. 21 races and an unfinished one pass with a note; 15 races, a launch given twice and three U1 iPhone exports are refused |
| Owner commands | The README blocks run as written in Windows PowerShell 5.1 with a test profile: first check, replaced launch, second check, window details, IPA check |
| Committed Editor corpus export | `0 DIVERGENCES` against a fresh .NET math probe |
| Repo | `pnpm typecheck`, `pnpm build`, `test_hybrid.py` 49 of 49, `git diff --check`; `pnpm test` 1,815 passed, 19 skipped, 0 failed. After the Q223 rule: tool tests, typecheck, build and diff check again; the unit suite not again locally, because no test reads these files |

- **PC incident, not a repository fault.** During this turn a duplicate-file cleaner started by the owner moved project files to the Recycle Bin, among them 108 in
  `node_modules`, so typecheck and build failed. The owner stopped it at 01:03. All needed files were copied back from the bin except the old
  `unity/Builds/hybrid-*` copies; both IPAs match their SHA-256 and no tracked file was lost. After that ran: the tool tests, `test_hybrid.py`, the corpus export with a
  newly built and written math probe, typecheck, build and `pnpm test`. The broken-rule test, the real export format and the owner commands ran before, on the same checker code.
- **Not run:** browser, duel and `test:legacy` suites (no `src/` or `server/` change), Unity EditMode and PlayMode (no app change), any device check.

## U2.1-G.3 gate result (2026-12-23)

**The checker reports `ALL LIMITS MET` on four valid iPhone recordings; none has to be repeated. The gate is not accepted: the owner decides (Q227).**
Figures, limits and comparisons are in the [benchmark record](../../benchmarks/2026-12-23-u2-1-g-gate.md); this section says what was checked and how.

- **U2.1-G.** iPhone 16 Pro Max, iOS 27.2.1: 781.5 s of gameplay, 59.994 fps, p95 and p99 16.668 ms, 304.5 MiB sustained, nominal thermal state, no memory warning, cold launches
  of 2,447, 2,477 and 2,494 ms, and 22 of 22 races equal to their recordings.
- **U2.0.2.3 is met.** The first stable frame was measured in all three launches: 2,946.7, 2,976.5 and 2,993.0 ms. It has no limit.
- **Build ID confirmed by the phone.** All four exports carry `unity-0.1.0-95cb5762`, the form U2.1-G.2 had taken from the code. The local IPA still has its recorded SHA-256.
- **Q217, Q221 and Q223.** No file was invalid, no first stable frame was missing and no clock adjustment was detected (one before the first clock reading cannot be seen, Q188 A), so none of the three rules had to be used.

| Check | Result |
| --- | --- |
| Originals | Four files in the owner's Desktop folder, unchanged; the copies in `unity/Builds/u21g-gate` have the same SHA-256. No earlier export was in that folder, and `replaced/` is empty |
| App and recordings | `git diff 335eb28..HEAD` is empty for `unity/Assets`, `unity/Packages`, `unity/ProjectSettings` and `fixtures/net/solo-u2` |
| Checker | Unchanged since `ef0d8e4`. `node --test unity/Tools/*.test.mjs`: 42 of 42 |
| `gate-result.mjs` | Exit code 0, [complete output](../../benchmarks/results/u2-1-g/checker-output.txt) |
| `first-stable-frame.mjs` | Exit code 0, [complete output](../../benchmarks/results/u2-1-g/first-stable-frame-output.txt) |
| Recomputed from the raw file | Tick and hash totals, race order, one result per race type, both memory means (301.2 and 304.5 MiB) |

**Device evidence:** everything read from the four exports. **PC evidence:** the checks in this table and the Linux determinism runs. The phone preparation (battery, Do Not Disturb,
**Limit Frame Rate**, ten-second wait) cannot be read from the exports and is taken on trust.
