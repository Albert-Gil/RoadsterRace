# U2 · Portable core delivery plan (C# simulation, gameplay performance gate)

Status: **approved by the owner 2026-12-17 ("recommended": plan, Q157 A, Q158 A); NET-02.1 closed.** Written by Netcode in
the NET-02.1 turn, broken down by the PM on 2026-12-17. U2 started when the owner closed U1 (Q155 A). This plan does not
change rules, compiler, track versions, the live room protocol or `src/core`.
Parent: [native Unity migration](native-unity-migration.md#migration-packages-and-gates), package U2 and
[NET-02](native-unity-migration.md#net-02--deterministic-c-core-part-of-u2). Related:
[U0/U1 delivery](unity-u0-u1-delivery.md), [U1.8 review](../../reviews/2026-12-16-claude-u1-8.md),
[ADR-0011](../../adr/0011-unity-netcode-inputs-plus-checkpoints-bake-off-net-vs-photon.md),
[ADR-0012](../../adr/0012-unity-ios-baseline.md), [`dotnet/README.md`](../../../dotnet/README.md).

## Goal

Port the authoritative offline simulation to C# in the engine-free `RoadsterRace.Core` assembly so that Unity, the
.NET room server and Linux CI all run the same code, and prove on the iPhone that the real simulation fits the
performance budgets before any presentation work (U3) starts. Unity rigid-body behaviour is never substituted.

## Standing decisions (preserved, not reopened)

- **Q146 A (shared math).** Shared C# `sin`, `cos`, `atan2`, `exp`, `Min`, `Max` on phones and server; **2026-12-17 owner-directed scope update:** add two-argument `hypot` and JS-semantics `round` per [U2.R.0 inventory](../../benchmarks/2026-12-17-u2-r0-math-inventory.md) (owner notice under Q146, no new Q). JavaScript twins generate the re-recorded reference; historical `fixtures/net/corpus/`, canonical `fixtures/reference/tracks/` and other historical reference fixtures stay unmodified; the live web game keeps its own math. Use native V8 math for all canonical track construction and lazy field realization, then install the twin for route/race/CPU work; do not regenerate track geometry. `tan`/`sign` remain deferred (construction only); `sqrt`, `abs`, `floor`, `ceil` and integer `imul` use equivalent exact operations. **U2.R completes before NET-02.2a** (every NET-02.2a.* row waits for U2.R.4).
- **Q149 A (target contact ruleset).** Decided at NET-02.2b.1, not before. Neither contact v2 nor v3 is chosen here.
  Fact to start from: `fixtures/net/corpus` already carries `contact: 3`, `rules: 22`, `compiler: 21` (changed in GAME-06,
  `36e0c77`); `ref-u0` (`a5ec9a2`) keeps the five-second, contact v2 reference. Single-car races have no contact
  rule, so U2.R.4 re-records only the 1p races; multi-car re-recording waits for the Q149 decision.
- **Floats versus fixed-point (Q-NET-4).** Decided at NET-02.3.3 on the **full** corpus (single-car, multi-car, CPU,
  rules), so it depends on every port row, not only NET-02.2a.
- **F10 rule** (below) and the Android IL2CPP U7 entry criterion are preserved.

## Conventions

Agent codes: **Son-H** Claude Code Sonnet High (routine Netcode); **Opus-H** Claude Code Opus High (numerical,
physics, architecture, determinism); **Sol-H** Codex GPT-6.2 Sol High (standard Codex); **Astra-H** Codex GPT-6.3 Astra
High (independent deep review, per [tool routing](../../ai/tool-routing.md#choose-the-platform-model-and-effort)).
Graphics would use Astra Medium; U2 has no Graphics rows. File scopes are indicative; the turn's plan confirms them and
the PM names any scope outside the role file. Directories are under `unity/Assets/RoadsterRace/Core/` unless stated.
Compare against the U0.2 manifest tolerances for `fixtures/reference/**` (recorded with native math); the corpus-2
fixtures (see U2.R.4) are compared exactly.

## Tasks

IDs follow the existing codes; subtasks use dot numbers. Established IDs are kept.

### Foundations

| ID | Role · agent | Work and scope | Exit gate | Blocked by |
| --- | --- | --- | --- | --- |
| NET-02.1 | Netcode | **Closed 2026-12-17** ([record](#net-021-record-2026-12-17)). | CI `49942594926`, Pages `49942594713`, IPA `49942594778` green on `2915c5c` | U1 |
| U2.0 | Unity | **Engineering closed by PM 2026-12-17** ([record](#u20-engineering-closure-2026-12-17)). Instrumentation and U1.8 F6 answer, including Q157 fields. | 126 EditMode + 20 PlayMode passes reported; export and compatibility checks; F6 answered; hosted CI green | none |
| U2.0.1 | Unity builds · **Owner runs** · PM records | **Pending, pre-U2.1-G only.** Follow the [hosted build and iPhone check](../../../unity/README.md#u20-owner-check-hosted-build-then-iphone-16-pro-max); record Unity hybrid run, exact SHA/digest, Xcode compile success for the native plugin, and physical JSON from the short Tahoe Medium four-car run. May be combined with a later compatible Unity build if the evidence identifies the instrumentation revision. | Xcode compilation of `RoadsterPresentProbe.mm` succeeds; iPhone 16 Pro Max shows numeric `shown` near 60 and exports non-null, credible present-to-present timing (not Update cadence), or the approved same-build Metal trace fallback supplies actual presentation evidence. | U2.0 |
| U2.0.2 | Unity · Sol-H | **Pending, pre-U2.1-G only.** Prepare the reproducible [first-stable-frame measurement](#first-stable-frame-measurement-u202) for the gate build; reuse a suitable trace or add only the bounded diagnostic capture if needed in a later Unity turn. | Recomputable launch/ready/presentation timestamps and a documented extraction method, or an explicit owner-approved alternative if unavailable; no new performance threshold. | U2.0 |
| CI-01 | Developer · Sol-H (owner assigned Claude Opus High for implementation) | **Engineering closed 2026-12-17** ([record](#ci-01-closure-2026-12-17), Q158 A). `.github/workflows/pages.yml` and `.github/workflows/ios.yml` only: added `dotnet/**` and `unity/Assets/**` to push `paths-ignore` and aligned Pages release-tree filter. Do not ignore other Unity paths or fixtures; PR triggers and `dotnet-core.yml` unchanged. | Filter tests and hosted workflow-change runs passed; CI-01.1 subsequently closed | none |
| CI-01.1 | Developer / Netcode · PM records | **Closed 2026-12-17** ([record](#ci-011-closure-2026-12-17)). Qualifying normal C#-only push `80507b5..4c185f6`, five files under ignored paths. No dummy push or Q158 scope change. | .NET run 50094891853 green; only push run on that SHA, no Pages or Capacitor IPA runs | CI-01, first eligible push |

### U2.R · shared deterministic math (Q146 A)

| ID | Role · agent | Work and scope | Exit gate | Blocked by |
| --- | --- | --- | --- | --- |
| U2.R.0 | Netcode · Son-H | **Closed 2026-12-17** ([inventory](../../benchmarks/2026-12-17-u2-r0-math-inventory.md); [record](#u2r0-closure-2026-12-17)). Static and dynamic census; `hypot` and `round` added to Q146 with owner notice. | Published inventory, 46/46 matching corpus races, risk list and scope update | CI-01 recommended |
| U2.R.1 | Netcode · Opus-H | **Closed 2026-12-17** ([record](#u2r1-closure-2026-12-17)). Shared C# `Sin`, `Cos`, `Atan2`, `Exp`, two-argument `Hypot`, JS-semantics `Round`, `Min`/`Max` (2, 3, 5 and array/span forms, including empty identity) built from IEEE basic operations, no platform transcendental calls or FMA; `unity/Assets/RoadsterRace/Core/Determinism/**` (include .meta files), `dotnet/**` tests and algorithm spec in `dotnet/README.md` (update its Q146 list). R1–R6 in the inventory apply: JS ties toward +∞ and negative zero, signed-zero/NaN propagation, `atan2` branch cut, `Hypot` infinity takes precedence over NaN. `tan`/`sign` excluded; live web and canonical track fixtures untouched. | High-precision error over at least sin ±222 rad, cos ±11.3 rad, exp [-49.5, 0], actual hypot/atan2 domains (hypot args up to 413 m); edge cases ±0, subnormal, huge, NaN, infinities, exact round ties, empty/mixed-zero min/max and actual arities covered; .NET tests green on Linux CI | U2.R.0 |
| U2.R.2 | Developer · Sol-H | **Validated 2026-12-18** ([record](#u2r2-verification-2026-12-18)). JavaScript twin of all eight Q146 functions and isolated Math-injection harness in `tools/determinism/**`, `tests/unit/determinism-*`; extend `tools/duel-audit/math-probe.mjs` and the matching C# probe with two-arg hypot, actual JS round and array min/max coverage. Follow the [C# implementation and specification](../../../dotnet/README.md#shared-math-u2r1-q146) operation by operation: construct powers of two from exponent bits via typed arrays, not `**`; use multiplication and floor for shifts beyond 32 bits in `ReduceLarge` (values <2^53). Compare NaN by class, not payload/sign bits; preserve exact signed-zero and all other result bits. Load and fully realize all ten canonical circuits and every lazy field with native V8 Math **before** installing the twin; check canonical-content checksums against `fixtures/reference/tracks/` before/after, prevent any late lazy track construction under the twin, use the same realized tracks in route/race/CPU harnesses. No `src/**` or historical fixture changes. | Twin unit tests; all ten canonical track checksums match contract before and after injection; a premature-injection/geometry-drift negative control fails; `pnpm test` unchanged; no live-web math or historical-fixture diff | U2.R.1 |
| U2.R.3 | Netcode · Son-H | **Validated 2026-12-18** ([record](#u2r3-verification-2026-12-18)). Shared vectors `fixtures/net/math-vectors/`; .NET and Node tests read the same file for all eight functions, including captured corpus arguments and R1–R6 edge cases: mixed signed-zero min/max pairs, 2/3/5 and array/empty forms (spreads up to 626), atan2(±0, negative x), hypot zeros/large/small/infinity/NaN, round exact ties and [-0.5, 0). Preserve bit patterns including signed zero and explicit nonfinite encoding; NaN alone is compared by class (C# and V8 NaN sign/payload can differ), as specified by U2.R.1. | 0 bit mismatches (NaN class equivalence only) over at least 10^6 vectors including actual corpus arguments and targeted edges; negative control fails; no FMA-sensitive divergence on Linux x64 (iPhone leg NET-02.3.2); canonical track and historical fixtures unchanged | U2.R.2 |
| U2.R.4 | Netcode · Son-H | **Validated 2026-12-18** ([record](#u2r4-verification-2026-12-18)). The recorder's explicit `--output` mode uses native-realized canonical tracks and the Q146 twin to record the ten single-car races in `fixtures/net/corpus-u2/`. | Index records math set and canonical track checksums. Historical corpus and reference fixtures match their prior bytes. Differences against historical single-car races are recorded below. | U2.R.3 |

### NET-02.2a · single car

| ID | Role · agent | Work and scope | Exit gate | Blocked by |
| --- | --- | --- | --- | --- |
| NET-02.2a.1 | Netcode · Son-H | State model and `stateHash` v1 (moved here from NET-02.4: the hash is needed for every tick match). `State/**`, `fixtures/net/hash-vectors/`. | **Validated.** [TypeScript vectors and stored corpus-2 snapshots match](#net-022a1-verification-2026-12-18). | U2.R.4 |
| NET-02.2a.2 | Netcode · Son-H | Canonical track and collision-footprint import for all ten circuits (U0.5 contract, `fixtures/reference/tracks`). Preserve published geometry, float32 terrain height storage and widening on read (R8). `Track/**`. | **Validated.** [All ten canonical-content checksums match the corpus-2 index](#net-022a2-verification-2026-12-18). | NET-02.2a.1 |
| NET-02.2a.3 | Netcode · Opus-H | Geometry queries: exact nearest-segment grid, road edges, support, terrain, elevation, surface grip, capsule vs barrier. `Geometry/**`, `fixtures/net/query-vectors/`. | **Validated.** [Exact TypeScript twin query matches](#net-022a3-verification-2026-12-18). | NET-02.2a.2, U2.R.3 |
| NET-02.2a.4 | Netcode · Opus-H | Route compiler v21, stage A: at most 1 m resampling, backward-hook cleanup, timestamps, resting-finger bound, pace normalization. `Route/**`, shared branch index and .NET tests. | **Validated.** [Owner accepted exact Q146 match and documented native U0.4 differences](#net-022a4-verification-2026-12-18). | NET-02.2a.3 |
| NET-02.2a.5 | Netcode · Opus-H | Compiler v21, stage B: gate anchors, 72% lap validation, lap closure, hazards, authored jump and Hop approvals. `Route/**`. | **Closed 2026-12-21 (Q161 A: no Reviewer re-check of the F1 disposition).** [All 153 compile digests and the 18 hazard routes match the Q146 twin](#net-022a5-verification-2026-12-18); reproduced by the implementer 2026-12-18 and independently in the [review](../../reviews/2026-12-18-codex-net-02-2a-5.md), which passed parity; its F1 (inherited early-lift rejection) was reproduced in both compilers and [accepted, with the fix deferred to NET-02.2a.5.1](../../reviews/2026-12-18-codex-net-02-2a-5.md#response-by-the-author-of-the-reviewed-work) (owner Q159 A). | NET-02.2a.4 |
| NET-02.2a.5.1 | Netcode · Opus-H | **Proposed (Q159 A, 2026-12-21); needs an owner-approved plan before work. Scheduled after plan approval and before NET-02.2b.2 (Q162 A), so the compiler version changes once before the multi-car re-record; the PM drafts the plan next.** Fix [OI-17](../../OPEN_ISSUES.md): a lap lifted up to 40 m of road before the line closes even when the closure step exceeds 32 m (Q160 A: measured as road left to drive, not along the gate axis). Change the web compiler (`src/core/start-finish.ts`, `route.ts`), which the room server also runs, and `Route/**` together. The plan settles the compiler version, new 32–40 m and boundary fixtures, U0.4 fixture and Q146 vector regeneration, and the AGENTS.md wording. | Launchsite `clean#0` prefixes 448 and 452 accepted; the 40 m boundary tested; mid-lap gaps over 32 m and all ten `lift-too-early` drawings stay rejected, the three curved-gate ones with "Complete one lap…" (closes PAR-072); the ten `lift-before-line` routes are unchanged; C# matches the twin; duel suites and the Render deploy as the plan requires. | NET-02.2a.5, plan approval |
| NET-02.2a.6 | Netcode · Opus-H | 60 Hz ground dynamics, rules v22: grip, tire saturation, speed caps, surfaces, barriers, grounded slopes. `Vehicle/**`. | **Implemented; [review](../../reviews/2026-12-20-codex-net-02-2a-6.md) F1/F2 fixed and [confirmed closed in round 2](../../reviews/2026-12-20-codex-net-02-2a-6-round-2.md) 2026-12-20.** Gate changed by owner D1 A: [every pure-ground substep of the ten corpus-2 races and six barrier races matches the Q146 twin](#net-022a6-verification-2026-12-18); per-tick hashes move to NET-02.2a. | NET-02.2a.3 |
| NET-02.2a.7 | Netcode · Opus-H | Hop, Thrust, flight and gravity, authored jumps. `Vehicle/**`. | **Implemented 2026-12-20; [review](../../reviews/2026-12-20-codex-net-02-2a-7.md) F1/F2 fixed and [confirmed closed in round 2](../../reviews/2026-12-20-codex-net-02-2a-7-round-2.md) 2026-12-20.** Gate changed by owner 2026-12-20 (as .6 D1 A): [every recorded substep of the jump and Hop races, plus the corpus substeps .6 left out, matches the Q146 twin](#net-022a7-verification-2026-12-20); per-tick hashes move to NET-02.2a. | NET-02.2a.6 |
| NET-02.2a.8 | Netcode · Son-H | Recovery, hazard penalty hold, second-recovery rule, ability refill. `Recovery/**`. | **Implemented 2026-12-20; [review](../../reviews/2026-12-20-codex-net-02-2a-8.md) closed 2026-12-20 with no findings.** Gate as .6 and .7 (every recorded call): [every recovery call, hold substep and post-hold substep of the recovery and hazard races, and the 18 substeps .7 stopped at, matches the Q146 twin](#net-022a8-verification-2026-12-20). Per-tick hashes and `commitMotion`'s stuck-tick call stay with NET-02.2a. | NET-02.2a.7, NET-02.2a.5 |
| NET-02.2a | Netcode · Opus-H | Integration and the first-divergence report tool. `Simulation/**`, report tool in `dotnet/RoadsterRace.Divergence/` (not `tools/`, so the push stays C#-only under CI-01). | **Validated 2026-12-21 by the independent U2.REV-1 (parity passed; report-tool F1–F3 fixed and confirmed closed).** [All ten single-car corpus-2 races match tick by tick](#net-022a-integration-verification-2026-12-20): 22,803 hashes and 82 snapshots; 38.3 µs per step recorded (not gated). | NET-02.2a.1–.8, U2.R.4 |
| U2.REV-1 | Reviewer · Astra-H | Independent review of the single-car port in `docs/reviews/`. | Review filed; findings answered. **[Filed 2026-12-21](../../reviews/2026-12-21-codex-u2-rev-1.md): parity passed, three P2s on the report tool and test loops, all accepted and fixed 2026-12-21; [closed in round 2](../../reviews/2026-12-21-codex-u2-rev-1-round-2.md) 2026-12-21 with no new findings. Closed.** | NET-02.2a |

### NET-02.2b · multi-car, then CPU, rules, checkpoints

| ID | Role · agent | Work and scope | Exit gate | Blocked by |
| --- | --- | --- | --- | --- |
| NET-02.2b.1 | Netcode · Son-H, **owner decides** | Q149 decision memo: options for the target contact ruleset and ghost (3 s, [GAME-06.3](starting-ghost-duration.md)) with evidence. Chooses nothing. | Memo filed; owner decision recorded (next free Q number) | NET-02.2a |
| NET-02.2b.2 | Netcode · Son-H | Multi-car stepping order, grid allocation, ghost timer, finished and recovering occupancy. | Grid and ghost tests match TS | NET-02.2b.1 answered |
| NET-02.2b.3 | Netcode · Opus-H | Swept contacts, impulses and scrapes, overlap correction awards no distance. | Contact vectors match | NET-02.2b.2 |
| NET-02.2b.4 | Netcode · Son-H | Re-record multi-car corpus-2 at the Q149 ruleset (historical kept). | All 36 multi-car races match tick by tick; 4-car µs per step recorded | NET-02.2b.3 |
| NET-02.5.1 | Developer · Sol-H | CPU route fixtures from `src/core/computer.ts` under the twin after native canonical track realization (`COMPUTER_VERSION` 4; U2.R.0 confirms the existing corpus does not exercise CPU planning; preserve exact `sqrt` and JS 32-bit `imul` semantics). `tools/`, `fixtures/net/cpu/`. | Fixtures for all ten circuits and three drivers; historical files untouched | U2.R.2 |
| NET-02.5.2 | Netcode · Opus-H | CPU planner port, driver profiles, conservative planned-grip caches (actual forces use real surface queries). `Computer/**`. | CPU lines match the fixtures | NET-02.5.1, NET-02.2a |
| NET-02.5.3 | Netcode · Son-H | Solo parity: one human plus three CPU races at the Q149 ruleset. | Races match tick by tick | NET-02.5.2, NET-02.2b.4 |
| NET-02.2c.1 | Netcode · Son-H | Laps, finish, standings, shared ranks. `Rules/**`. | Corpus results match | NET-02.2b.4 |
| NET-02.2c.2 | Netcode · Son-H | Points 10/6/4/0, shared ranks, GP and tournament round scoring. `Rules/**`. | Corpus standings and points match | NET-02.2c.1 |
| NET-02.4 | Netcode · Son-H | Compact checkpoint format and restore per NET-01.2 (the hash is NET-02.2a.1). | Round-trip; a restored run keeps identical hashes; checkpoint under 1.5 KB | NET-02.2b.4 |
| U2.REV-2 | Reviewer · Astra-H | Independent review of multi-car, CPU and rules. | Review filed; findings answered | NET-02.2c.2, NET-02.5.3 |

### Determinism evidence, Unity integration, gate

| ID | Role · agent | Work and scope | Exit gate | Blocked by |
| --- | --- | --- | --- | --- |
| U2.2.1 | Unity · Sol-H | Host adapter: 60 Hz fixed-step accumulator, state to view interpolation, no Unity physics. `unity/**`. | One car runs in the Tahoe scene; EditMode tests | NET-02.2a |
| U2.2.2 | Unity · Sol-H | Four-car Tahoe Medium scenario: one scripted line plus three CPU drivers, back-to-back races (Unity confirms the arrangement). | Runs headless in the Editor; sim step time exported | U2.2.1, NET-02.5.3, NET-02.2c.1, U2.0 |
| U2.2.3 | Unity · Sol-H | On-device per-race hash self-check and export, in the hosted IPA. | Editor and hosted build produce the hashes | U2.2.2 |
| NET-02.3.1 | Netcode · Son-H | Full-corpus runner and divergence report: Linux x64 and **arm64** CI legs (NET-02.1 covered x64 only). | Report per leg; 0 divergence or listed | NET-02.4, NET-02.2c.2, NET-02.5.3 |
| NET-02.3.2 | Owner runs, Unity builds | iPhone IL2CPP ARM64 full-corpus run. iPad stays deferred (Q154). | Raw export per device | NET-02.3.1, U2.2.3 |
| NET-02.3.3 | Netcode · Opus-H, **owner decides** | Divergence report; floats vs fixed-point by Q-NET-4 (p99 correction under 1 cm); F10 wording confirmed. | Owner decision recorded | NET-02.3.2 |
| U2.1-G | Unity builds · **Owner runs** · PM records | [Gameplay gate](#u21-g-gate), Q157 thresholds. **Now waits for NET-02.3.3**: a fixed-point outcome would invalidate the measured performance. | Owner decision recorded; failure blocks U3 | U2.0, U2.0.1, U2.0.2, NET-02.3.3, U2.2.3 |

Outside U2 (not in the migration plan's U2 row, so not queued here): Time Trial ghosts and records, cups and progression, saves, drawing-sector UI (U3/U4 per the [parity matrix](../../unity/PARITY_MATRIX.md)).

**Owner involvement:** U2.0.1 (short iPhone presentation check, before U2.1-G only), NET-02.2b.1 (Q149), NET-02.3.2 (one iPhone run), NET-02.3.3 (floats or fixed-point), U2.1-G (run and decision), and the NET-02.2a.5.1 plan approval (Q162 A). GAME-06.5.1 and .2 were approved and .3 deferred on 2026-12-21 (Q164 A). Nothing else.

## U2.1-G gate

Carried from the migration plan, U1.8 F1 and F4; thresholds approved as **Q157 A (2026-12-17)**.

- **Setup.** iPhone 16 Pro Max, hosted `capped-60` IPA with ProMotion on and one IL2CPP build digest throughout; Snowy Tahoe, Medium, four cars; the ported C# simulation and CPU drivers move the cars, not replayed trajectories.
- **Pass (all required):** effective FPS at least 59; frame interval p95 at most 18 ms and p99 at most 20 ms; sustained process footprint at most 400 MiB; thermal state nominal throughout; zero memory warnings; cold launch at most 3000 ms in each of three launches; per-race state hash equal to the Linux hash, no divergence, all cars finish, no NaN.
- **Semantics.** Frame metrics cover 720 s of accumulated active gameplay (countdown and racing) over back-to-back races; menus and results are logged but excluded from the percentiles. Intervals are present-to-present from U2.0, not `deltaTime`. Effective FPS is presented frames over wall seconds in the window. Sustained footprint is the highest 60 s rolling mean after minute 1, same metric and sampler as U1.7; peak is reported, not gated; growth between the minute 2–4 and 10–12 means above 10 MiB is flagged as a leak check, not a gate. Cold launch uses the U1 field definition (U1 baseline 2609–2775 ms). Separately report first stable frame for the same three launches using U2.0.2 below; Q157 sets no numerical first-stable-frame pass threshold.
- **Memory allowance.** The U1 rendering-only range was 245–346 MiB. 400 MiB is about 54 MiB (16%) above its upper end, for the simulation: Tahoe track and geometry grids, compiled and CPU routes, managed heap, hash buffers and instrumentation. A budget, not an OS limit.
- **One run decides.** A re-run is allowed only for a recording fault, not a product failure. Compare with the U1 budgets and the U0.10 web Tahoe Medium figure (48.3 fps); record in `docs/benchmarks/`. **Failure blocks U3.** The gate passes only by an owner decision in the decision log.

## First stable frame measurement (U2.0.2)

Operational definition for F7/F1 reporting, not a new Q157 pass criterion: on the gate's `capped-60` IPA, record a monotonic process-start timestamp `t0`, a marker for submission of the first fully initialized, non-splash initial screen, and ordered actual presentation timestamps for that screen (including gaps). Cold-start from a terminated app, same device/build/settings and nominal thermal state, no touch until the window completes. Record the first presented frame at or after the readiness-marked submission as eligible; use frame identity to associate submission and presentation, not callback arrival time.

Find the earliest eligible presentation `p[i]` followed by **60 consecutive positive present-to-present intervals of at most 25 ms** (1.5 target periods at 60 fps; 61 presented frames total). The first stable frame latency is `1000 * (p[i] - t0)` ms when timestamps are in seconds. A gap over 25 ms resets the candidate; do not skip missing samples, splice windows or count splash frames. Record the qualifying start and end, first-visible-frame latency, and all three per-launch values (or `unavailable` with reason). Retain raw timestamps/marker, clock domain and alignment, build digest, device and refresh mode with the benchmark record.

Use an actual display-presentation trace with a common clock (the native Metal presentation hook with a bounded launch capture, or same-build Instruments Metal System Trace with identifiable launch/ready markers). The present U2.0 aggregate JSON does **not** contain the required launch sequence; it cannot establish this metric retrospectively. Neither first Update, frame submissions, the 100 ms stall list, nor Update cadence is a substitute. Unity prepares the capture/extraction before U2.1-G; if the available device/toolchain cannot supply the necessary timestamps and markers, PM proposes an explicit owner decision on an alternative or deferral before the gate. Preserve the existing cold-launch definition and 3000 ms criterion, all other Q157 thresholds, and the U5 reporting requirement.

## F10 determinism rule (U1.8, accepted by the PM 2026-12-16)

- NET-02.3 stays the simulation determinism gate.
- An Android IL2CPP probe run is a U7 entry criterion.
- Any Unity or Xcode version change reruns the iPhone math probe before it is accepted (the probe and its comparison
  tool are `unity-math-probe.yml` and `tools/duel-audit/math-probe.mjs`).
- Netcode confirms this wording at NET-02.3.3.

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
  ([usage](../../../dotnet/README.md#single-car-race-and-first-divergence-report-net-022a)). End to end, with the drift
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
