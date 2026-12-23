# U2 · Portable core delivery plan (C# simulation, gameplay performance gate)

**Closed 2026-12-23 (Q229 A).** Every task is done and the owner accepted the iPhone gate (Q227 A). Carried over: F3 and F4 to the [Core turn](unity-u3-delivery.md#core-turn-aud-0116-and-aud-0112), the physical iPad check to U5.
This file stays in `pending/` while U3 uses its [gate limits](#u21-g-gate) and [F10 rule](#f10-determinism-rule-u18-accepted-by-the-pm-2026-12-16). **Keep the four raw gate exports and the `unity/Builds/u202-hosted` IPA folder:** they are the only copies behind the accepted result.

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
- **Q149 A (target contact ruleset), decided 2026-12-21 as Q173 A: Option A, contact v3 with the 3 s (180-tick) starting
  ghost, as shipped** ([memo](../../benchmarks/2026-12-21-net-02-2b-1-q149-memo.md)). NET-02.2b.2 to .4 and NET-02.5.3 target
  `CONTACT_RULES` `version 3`, `ghostStartSeconds 3`, with the ghost clock computed as `tick * dt` (contacts first apply at
  tick 180, substep 0). No web, room, protocol or save change follows; `ref-u0` stays a historical v2 reference. The memo's
  optional "A-param" loader (version and ghost seconds as data, to replay the `ref-u0` v2 corpus) was not part of the answer
  and is not adopted; NET-02.2b.2 may ask the owner if it wants it. Facts the decision rested on: `fixtures/net/corpus` already carries `contact: 3`, `rules: 22`, `compiler: 21` (changed in GAME-06,
  `36e0c77`); `ref-u0` (`a5ec9a2`) keeps the five-second, contact v2 reference. Single-car races have no contact
  rule, so U2.R.4 re-records only the 1p races; multi-car re-recording waits for the Q149 decision.
- **Floats versus fixed-point (Q-NET-4). Decided 2026-12-22: ordinary floats are kept** (Q189 A, [report](../../benchmarks/2026-12-22-net-02-3-3-determinism.md)).
  Decided at NET-02.3.3 on the **full** corpus (single-car, multi-car, CPU,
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
| NET-02.1 | Netcode | **Closed 2026-12-17** ([record](unity-u2-evidence.md#net-021-record-2026-12-17)). | CI `49942594926`, Pages `49942594713`, IPA `49942594778` green on `2915c5c` | U1 |
| U2.0 | Unity | **Engineering closed by PM 2026-12-17** ([record](unity-u2-evidence.md#u20-engineering-closure-2026-12-17)). Instrumentation and U1.8 F6 answer, including Q157 fields. | 126 EditMode + 20 PlayMode passes reported; export and compatibility checks; F6 answered; hosted CI green | none |
| U2.0.1 | Unity builds · **Owner runs** · PM records | **Met 2026-12-22** on the iPhone 16 Pro Max with the `c3f929f` IPA ([evidence](unity-u2-evidence.md#owner-iphone-session-verification-2026-12-22)). Scope: follow the [owner iPhone session](../../../unity/README.md#owner-iphone-session-u201-u223-net-0232); record Unity hybrid run, exact SHA/digest, Xcode compile success for the native plugin, and physical JSON from the short Tahoe Medium four-car run. May be combined with a later compatible Unity build if the evidence identifies the instrumentation revision. | Xcode compilation of `RoadsterPresentProbe.mm` succeeds; iPhone 16 Pro Max shows numeric `shown` near 60 and exports non-null, credible present-to-present timing (not Update cadence), or the approved same-build Metal trace fallback supplies actual presentation evidence. | U2.0 |
| U2.0.2 | Unity builds · **Owner runs** | **Met 2026-12-23** (Q186 A). Prepare the reproducible [first-stable-frame measurement](#first-stable-frame-measurement-u202) for the gate build. **U2.0.2.1** bounded launch capture, PC extractor and procedure: engineering done ([evidence](unity-u2-evidence.md#u202-engineering-2026-12-22)). **U2.0.2.2** hosted Xcode compile and IPA check of the changed plugin, with the "before main" wording fix: done 2026-12-22 ([evidence](unity-u2-evidence.md#queue-row-3-verification-2026-12-22)). **U2.0.2.3** [three cold launches](../../../unity/README.md#u202-first-stable-frame) on the iPhone 16 Pro Max with the gate build: **met 2026-12-23**, 2,946.7, 2,976.5 and 2,993.0 ms ([record](../../benchmarks/2026-12-23-u2-1-g-gate.md#cold-launches)). | Recomputable launch/ready/presentation timestamps and a documented extraction method, or an explicit owner-approved alternative if unavailable; no new performance threshold. | U2.0 |
| CI-01 | Developer · Sol-H (owner assigned Claude Opus High for implementation) | **Engineering closed 2026-12-17** ([record](unity-u2-evidence.md#ci-01-closure-2026-12-17), Q158 A). `.github/workflows/pages.yml` and `.github/workflows/ios.yml` only: added `dotnet/**` and `unity/Assets/**` to push `paths-ignore` and aligned Pages release-tree filter. Do not ignore other Unity paths or fixtures; PR triggers and `dotnet-core.yml` unchanged. | Filter tests and hosted workflow-change runs passed; CI-01.1 subsequently closed | none |
| CI-01.1 | Developer / Netcode · PM records | **Closed 2026-12-17** ([record](unity-u2-evidence.md#ci-011-closure-2026-12-17)). Qualifying normal C#-only push `80507b5..4c185f6`, five files under ignored paths. No dummy push or Q158 scope change. | .NET run 50094891853 green; only push run on that SHA, no Pages or Capacitor IPA runs | CI-01, first eligible push |

### U2.R · shared deterministic math (Q146 A)

| ID | Role · agent | Work and scope | Exit gate | Blocked by |
| --- | --- | --- | --- | --- |
| U2.R.0 | Netcode · Son-H | **Closed 2026-12-17** ([inventory](../../benchmarks/2026-12-17-u2-r0-math-inventory.md); [record](unity-u2-evidence.md#u2r0-closure-2026-12-17)). Static and dynamic census; `hypot` and `round` added to Q146 with owner notice. | Published inventory, 46/46 matching corpus races, risk list and scope update | CI-01 recommended |
| U2.R.1 | Netcode · Opus-H | **Closed 2026-12-17** ([record](unity-u2-evidence.md#u2r1-closure-2026-12-17)). Shared C# `Sin`, `Cos`, `Atan2`, `Exp`, two-argument `Hypot`, JS-semantics `Round`, `Min`/`Max` (2, 3, 5 and array/span forms, including empty identity) built from IEEE basic operations, no platform transcendental calls or FMA; `unity/Assets/RoadsterRace/Core/Determinism/**` (include .meta files), `dotnet/**` tests and algorithm spec in `dotnet/README.md` (update its Q146 list). R1–R6 in the inventory apply: JS ties toward +∞ and negative zero, signed-zero/NaN propagation, `atan2` branch cut, `Hypot` infinity takes precedence over NaN. `tan`/`sign` excluded; live web and canonical track fixtures untouched. | High-precision error over at least sin ±222 rad, cos ±11.3 rad, exp [-49.5, 0], actual hypot/atan2 domains (hypot args up to 413 m); edge cases ±0, subnormal, huge, NaN, infinities, exact round ties, empty/mixed-zero min/max and actual arities covered; .NET tests green on Linux CI | U2.R.0 |
| U2.R.2 | Developer · Sol-H | **Validated 2026-12-18** ([record](unity-u2-evidence.md#u2r2-verification-2026-12-18)). JavaScript twin of all eight Q146 functions and isolated Math-injection harness in `tools/determinism/**`, `tests/unit/determinism-*`; extend `tools/duel-audit/math-probe.mjs` and the matching C# probe with two-arg hypot, actual JS round and array min/max coverage. Follow the [C# implementation and specification](../../../dotnet/README.md#shared-math-u2r1-q146) operation by operation: construct powers of two from exponent bits via typed arrays, not `**`; use multiplication and floor for shifts beyond 32 bits in `ReduceLarge` (values <2^53). Compare NaN by class, not payload/sign bits; preserve exact signed-zero and all other result bits. Load and fully realize all ten canonical circuits and every lazy field with native V8 Math **before** installing the twin; check canonical-content checksums against `fixtures/reference/tracks/` before/after, prevent any late lazy track construction under the twin, use the same realized tracks in route/race/CPU harnesses. No `src/**` or historical fixture changes. | Twin unit tests; all ten canonical track checksums match contract before and after injection; a premature-injection/geometry-drift negative control fails; `pnpm test` unchanged; no live-web math or historical-fixture diff | U2.R.1 |
| U2.R.3 | Netcode · Son-H | **Validated 2026-12-18** ([record](unity-u2-evidence.md#u2r3-verification-2026-12-18)). Shared vectors `fixtures/net/math-vectors/`; .NET and Node tests read the same file for all eight functions, including captured corpus arguments and R1–R6 edge cases: mixed signed-zero min/max pairs, 2/3/5 and array/empty forms (spreads up to 626), atan2(±0, negative x), hypot zeros/large/small/infinity/NaN, round exact ties and [-0.5, 0). Preserve bit patterns including signed zero and explicit nonfinite encoding; NaN alone is compared by class (C# and V8 NaN sign/payload can differ), as specified by U2.R.1. | 0 bit mismatches (NaN class equivalence only) over at least 10^6 vectors including actual corpus arguments and targeted edges; negative control fails; no FMA-sensitive divergence on Linux x64 (iPhone leg NET-02.3.2); canonical track and historical fixtures unchanged | U2.R.2 |
| U2.R.4 | Netcode · Son-H | **Validated 2026-12-18** ([record](unity-u2-evidence.md#u2r4-verification-2026-12-18)). The recorder's explicit `--output` mode uses native-realized canonical tracks and the Q146 twin to record the ten single-car races in `fixtures/net/corpus-u2/`. | Index records math set and canonical track checksums. Historical corpus and reference fixtures match their prior bytes. Differences against historical single-car races are recorded below. | U2.R.3 |

### NET-02.2a · single car

| ID | Role · agent | Work and scope | Exit gate | Blocked by |
| --- | --- | --- | --- | --- |
| NET-02.2a.1 | Netcode · Son-H | State model and `stateHash` v1 (moved here from NET-02.4: the hash is needed for every tick match). `State/**`, `fixtures/net/hash-vectors/`. | **Validated.** [TypeScript vectors and stored corpus-2 snapshots match](unity-u2-evidence.md#net-022a1-verification-2026-12-18). | U2.R.4 |
| NET-02.2a.2 | Netcode · Son-H | Canonical track and collision-footprint import for all ten circuits (U0.5 contract, `fixtures/reference/tracks`). Preserve published geometry, float32 terrain height storage and widening on read (R8). `Track/**`. | **Validated.** [All ten canonical-content checksums match the corpus-2 index](unity-u2-evidence.md#net-022a2-verification-2026-12-18). | NET-02.2a.1 |
| NET-02.2a.3 | Netcode · Opus-H | Geometry queries: exact nearest-segment grid, road edges, support, terrain, elevation, surface grip, capsule vs barrier. `Geometry/**`, `fixtures/net/query-vectors/`. | **Validated.** [Exact TypeScript twin query matches](unity-u2-evidence.md#net-022a3-verification-2026-12-18). | NET-02.2a.2, U2.R.3 |
| NET-02.2a.4 | Netcode · Opus-H | Route compiler v21, stage A: at most 1 m resampling, backward-hook cleanup, timestamps, resting-finger bound, pace normalization. `Route/**`, shared branch index and .NET tests. | **Validated.** [Owner accepted exact Q146 match and documented native U0.4 differences](unity-u2-evidence.md#net-022a4-verification-2026-12-18). | NET-02.2a.3 |
| NET-02.2a.5 | Netcode · Opus-H | Compiler v21, stage B: gate anchors, 72% lap validation, lap closure, hazards, authored jump and Hop approvals. `Route/**`. | **Closed 2026-12-21 (Q161 A: no Reviewer re-check of the F1 disposition).** [All 153 compile digests and the 18 hazard routes match the Q146 twin](unity-u2-evidence.md#net-022a5-verification-2026-12-18); reproduced by the implementer 2026-12-18 and independently in the [review](../../reviews/2026-12-18-codex-net-02-2a-5.md), which passed parity; its F1 (inherited early-lift rejection) was reproduced in both compilers and [accepted, with the fix deferred to NET-02.2a.5.1](../../reviews/2026-12-18-codex-net-02-2a-5.md#response-by-the-author-of-the-reviewed-work) (owner Q159 A). | NET-02.2a.4 |
| NET-02.2a.5.1 | Netcode · Opus-H | **[Plan](early-lift-closure.md) approved 2026-12-21 (Q159 A, Q169–Q172 A): keep compiler 21; tasks NET-02.2a.5.1.1–.3. NET-02.2a.5.1.1 implemented 2026-12-21 ([evidence](unity-u2-evidence.md#net-022a511-verification-2026-12-21)); review .2 next.** Scheduled after plan approval and before NET-02.2b.2 (Q162 A), so the compiler version changes once before the multi-car re-record; the PM drafts the plan next.** Fix [OI-17](../../OPEN_ISSUES.md): a lap lifted up to 40 m of road before the line closes even when the closure step exceeds 32 m (Q160 A: measured as road left to drive, not along the gate axis). Change the web compiler (`src/core/start-finish.ts`, `route.ts`), which the room server also runs, and `Route/**` together. The plan settles the compiler version, new 32–40 m and boundary fixtures, U0.4 fixture and Q146 vector regeneration, and the AGENTS.md wording. | Launchsite `clean#0` prefixes 448 and 452 accepted; the 40 m boundary tested; mid-lap gaps over 32 m and all ten `lift-too-early` drawings stay rejected, the three curved-gate ones with "Complete one lap…" (closes PAR-072); the ten `lift-before-line` routes are unchanged; C# matches the twin; duel suites and the Render deploy as the plan requires. | NET-02.2a.5, plan approval |
| NET-02.2a.6 | Netcode · Opus-H | 60 Hz ground dynamics, rules v22: grip, tire saturation, speed caps, surfaces, barriers, grounded slopes. `Vehicle/**`. | **Implemented; [review](../../reviews/2026-12-20-codex-net-02-2a-6.md) F1/F2 fixed and [confirmed closed in round 2](../../reviews/2026-12-20-codex-net-02-2a-6-round-2.md) 2026-12-20.** Gate changed by owner D1 A: [every pure-ground substep of the ten corpus-2 races and six barrier races matches the Q146 twin](unity-u2-evidence.md#net-022a6-verification-2026-12-18); per-tick hashes move to NET-02.2a. | NET-02.2a.3 |
| NET-02.2a.7 | Netcode · Opus-H | Hop, Thrust, flight and gravity, authored jumps. `Vehicle/**`. | **Implemented 2026-12-20; [review](../../reviews/2026-12-20-codex-net-02-2a-7.md) F1/F2 fixed and [confirmed closed in round 2](../../reviews/2026-12-20-codex-net-02-2a-7-round-2.md) 2026-12-20.** Gate changed by owner 2026-12-20 (as .6 D1 A): [every recorded substep of the jump and Hop races, plus the corpus substeps .6 left out, matches the Q146 twin](unity-u2-evidence.md#net-022a7-verification-2026-12-20); per-tick hashes move to NET-02.2a. | NET-02.2a.6 |
| NET-02.2a.8 | Netcode · Son-H | Recovery, hazard penalty hold, second-recovery rule, ability refill. `Recovery/**`. | **Implemented 2026-12-20; [review](../../reviews/2026-12-20-codex-net-02-2a-8.md) closed 2026-12-20 with no findings.** Gate as .6 and .7 (every recorded call): [every recovery call, hold substep and post-hold substep of the recovery and hazard races, and the 18 substeps .7 stopped at, matches the Q146 twin](unity-u2-evidence.md#net-022a8-verification-2026-12-20). Per-tick hashes and `commitMotion`'s stuck-tick call stay with NET-02.2a. | NET-02.2a.7, NET-02.2a.5 |
| NET-02.2a | Netcode · Opus-H | Integration and the first-divergence report tool. `Simulation/**`, report tool in `dotnet/RoadsterRace.Divergence/` (not `tools/`, so the push stays C#-only under CI-01). | **Validated 2026-12-21 by the independent U2.REV-1 (parity passed; report-tool F1–F3 fixed and confirmed closed).** [All ten single-car corpus-2 races match tick by tick](unity-u2-evidence.md#net-022a-integration-verification-2026-12-20): 22,803 hashes and 82 snapshots; 38.3 µs per step recorded (not gated). | NET-02.2a.1–.8, U2.R.4 |
| U2.REV-1 | Reviewer · Astra-H | Independent review of the single-car port in `docs/reviews/`. | Review filed; findings answered. **[Filed 2026-12-21](../../reviews/2026-12-21-codex-u2-rev-1.md): parity passed, three P2s on the report tool and test loops, all accepted and fixed 2026-12-21; [closed in round 2](../../reviews/2026-12-21-codex-u2-rev-1-round-2.md) 2026-12-21 with no new findings. Closed.** | NET-02.2a |

### NET-02.2b · multi-car, then CPU, rules, checkpoints

| ID | Role · agent | Work and scope | Exit gate | Blocked by |
| --- | --- | --- | --- | --- |
| NET-02.2b.1 | Netcode · Son-H, **owner decides** | **Closed 2026-12-21: memo filed and the owner chose Option A, contact v3 with 3 s (Q173 A).** Q149 decision memo: options for the target contact ruleset and ghost (3 s, [GAME-06.3](starting-ghost-duration.md)) with evidence: [memo](../../benchmarks/2026-12-21-net-02-2b-1-q149-memo.md). The memo chose nothing; the owner decided. | Memo filed; owner decision recorded as Q173 A | NET-02.2a |
| NET-02.2b.2 | Netcode · Son-H | **Implemented 2026-12-21** ([evidence](unity-u2-evidence.md#net-022b24-verification-2026-12-21)). Multi-car stepping order, grid allocation, ghost timer, finished and recovering occupancy. | Grid and ghost tests match TS (contact v3, 180 ticks, Q173 A): **met**, 452 grid allocations and 20 ghost races | NET-02.2b.1 (closed, Q173 A) |
| NET-02.2b.3 | Netcode · Opus-H | **Implemented 2026-12-21** ([evidence](unity-u2-evidence.md#net-022b24-verification-2026-12-21)). Swept contacts, impulses and scrapes, overlap correction awards no distance. | Contact vectors match: **met**, 2,040 function cases, 12,642 resolved pairs, 946 contact events | NET-02.2b.2 |
| NET-02.2b.4 | Netcode · Son-H | **Implemented 2026-12-21** ([evidence](unity-u2-evidence.md#net-022b24-verification-2026-12-21)). Re-record multi-car corpus-2 at the Q149 ruleset (historical kept). | All 36 multi-car races match tick by tick; 4-car µs per step recorded: **met**, 96,693 ticks; 4 cars 95–96 µs per step | NET-02.2b.3 |
| NET-02.5.1 | Developer · Sol-H | **Validated 2026-12-21.** CPU route fixtures from `src/core/computer.ts` under the twin after native canonical track realization (`COMPUTER_VERSION` 4). [Verification and recorder](unity-u2-evidence.md#net-0251-verification-2026-12-21). | 90 reproducible routes across all ten circuits, three drivers and three difficulties. Historical fixtures preserved. | U2.R.2 |
| NET-02.5.2 | Netcode · Opus-H | **Implemented 2026-12-21** ([evidence](unity-u2-evidence.md#net-02523-verification-2026-12-21)). CPU planner port, driver profiles, conservative planned-grip caches (actual forces use real surface queries). `Computer/**`. | CPU lines match the fixtures: **met**, all 90 routes (88,187 points) bit for bit | NET-02.5.1, NET-02.2a |
| NET-02.5.3 | Netcode · Son-H | **Implemented 2026-12-21** ([evidence](unity-u2-evidence.md#net-02523-verification-2026-12-21)). Solo parity: one human plus three CPU races at the Q149 ruleset (34 races, Q179 A, `fixtures/net/solo-u2`). | Races match tick by tick: **met**, 75,049 ticks and every CPU press | NET-02.5.2, NET-02.2b.4 |
| NET-02.2c.1 | Netcode · Son-H | **Implemented 2026-12-21** ([evidence](unity-u2-evidence.md#net-022c12-and-net-024-verification-2026-12-21)). Laps, finish, standings, shared ranks. `Rules/**`. | Corpus results match: **met**, standings at all 194,615 ticks of the 80 races | NET-02.2b.4 |
| NET-02.2c.2 | Netcode · Son-H | **Implemented 2026-12-21** ([evidence](unity-u2-evidence.md#net-022c12-and-net-024-verification-2026-12-21)). Points 10/6/4/0, shared ranks, GP and tournament round scoring. `Rules/**`. | Corpus standings and points match: **met**, 342 series and the stored tournament results | NET-02.2c.1 |
| NET-02.4 | Netcode · Son-H | **Implemented 2026-12-21** ([evidence](unity-u2-evidence.md#net-022c12-and-net-024-verification-2026-12-21)). Compact checkpoint format and restore per NET-01.2 (the hash is NET-02.2a.1). | Round-trip; a restored run keeps identical hashes; checkpoint under 1.5 KB: **met** on every recorded tick, largest 1,391 B (Q182 A); a built six-car, six-lap worst case is 2,159 B, not gated | NET-02.2b.4 |
| U2.REV-2 | Reviewer · Astra-H | Independent review of multi-car, CPU and rules, and since 2026-12-22 (Q187 A) of the NET-02.3.1 runner, the U2.2 live host, the NET-02.3.2.1 corpus run with its checker and `TrackContractReader`, and the U2.0.2.1 launch capture and extractor. Added by Q195 A: the U2.1-G.1 gate checker (`gate-result.mjs`), the NET-02.3.3 conclusion, and the [unexplained iPhone readings](unity-u2-evidence.md#owner-iphone-session-verification-2026-12-22) (300 ms stall, 15.154 ms render thread p95, slow replay after the first export, 351.5 MiB footprint peak). **Merged into AUD-01.1 (Q175 A, 2026-12-21):** one deep pass whose scope includes this review. **Done 2026-12-22:** [report](../../reviews/2026-12-22-codex-audit-01-1.md), three P1 and five P2 findings, sorted in [PROGRESS](../PROGRESS.md#audit-findings-aud-011). | Review filed: **met**; findings answered: open | NET-02.2c.2, NET-02.5.3 |

### Determinism evidence, Unity integration, gate

| ID | Role · agent | Work and scope | Exit gate | Blocked by |
| --- | --- | --- | --- | --- |
| U2.2.1 | Unity · Sol-H | **Implemented 2026-12-21** ([evidence](unity-u2-evidence.md#u2213-verification-2026-12-21)). Host adapter: 60 Hz fixed-step accumulator, state to view interpolation, no Unity physics. `unity/**`. | One car runs in the Tahoe scene; EditMode tests: **met** | NET-02.2a |
| U2.2.2 | Unity · Sol-H | **Implemented 2026-12-21** ([evidence](unity-u2-evidence.md#u2213-verification-2026-12-21)). Four-car Tahoe Medium scenario: one scripted line plus three CPU drivers, back-to-back races (arrangement: the recorded easy, normal and hard Solo races in a loop). | Runs headless in the Editor; sim step time exported: **met** (Editor figures only) | U2.2.1, NET-02.5.3, NET-02.2c.1, U2.0 |
| U2.2.3 | Unity · Sol-H | **Met 2026-12-22** ([iPhone evidence](unity-u2-evidence.md#owner-iphone-session-verification-2026-12-22), [Editor evidence](unity-u2-evidence.md#u2213-verification-2026-12-21)). On-device per-race hash self-check and export, in the hosted IPA. | Editor and hosted build produce the hashes: **Editor met**; **hosted build met** on the iPhone, 4 of 4 Live races | U2.2.2 |
| NET-02.3.1 | Netcode · Son-H | **Implemented 2026-12-22** ([evidence](unity-u2-evidence.md#net-0231-verification-2026-12-22)). Full-corpus runner and divergence report: Linux x64 and **arm64** CI legs (NET-02.1 covered x64 only). | Report per leg; 0 divergence or listed: **met**, 0 divergences on both legs, 80 races, 194,615 tick hashes | NET-02.4, NET-02.2c.2, NET-02.5.3 |
| NET-02.3.2 | Owner runs, Unity builds | **[Plan](#net-0232-full-corpus-run-on-the-iphone) approved 2026-12-22 (Q183 A, Q184 A); .1 done the same day with the Q185 number fix ([evidence](unity-u2-evidence.md#net-02321-verification-2026-12-22)), the hosted IPA .2 is built and verified ([evidence](unity-u2-evidence.md#net-02322-verification-2026-12-22)); the iPhone run .3 and its record .4 are done: 80 of 80 races, 0 divergences ([evidence](unity-u2-evidence.md#owner-iphone-session-verification-2026-12-22)).** iPhone IL2CPP ARM64 full-corpus run, tasks NET-02.3.2.1–.4. iPad stays deferred (Q154). | Checker output and export SHA-256 per device (owner instruction 2026-12-22: raw exports are not committed) | NET-02.3.1, U2.2.3 |
| NET-02.3.3 | Netcode · Opus-H, **owner decides** | **Done 2026-12-22: ordinary floats kept, F10 wording confirmed** ([report](../../benchmarks/2026-12-22-net-02-3-3-determinism.md)). Divergence report; floats vs fixed-point by Q-NET-4 (p99 correction under 1 cm); F10 wording confirmed. With 0 divergences on the iPhone, ordinary floats are kept without another question (Q189 A). | Owner decision recorded: **met** (Q189 A) | NET-02.3.2 |
| U2.1-G.1 | Unity · Opus-H | **Done 2026-12-22** ([evidence](unity-u2-evidence.md#queue-row-3-verification-2026-12-22)). [Gate preparation](#u21-g1-gate-preparation): PC checker for the Q157 limits and the written owner steps. One turn and one hosted build with U2.0.2.2 and GAME-06.3 (Q190 A). | Checker tests pass, with a failing case per limit; owner steps in `unity/README.md` | U2.0, U2.2.2 |
| AUD-01.1.1.2 | Unity · Opus-H | **Done 2026-12-23 (Q215 A, Q217 A)** ([evidence](unity-u2-evidence.md#queue-row-1-verification-2026-12-23)). [Fix the gate checker](#checker-fixes-from-the-audit-aud-01112-and-aud-0113) (F1, F2, P1). | Every faulty case is rejected, a valid set passes; F1 and F2 answered in the report | U2.1-G.1 |
| AUD-01.1.3 | Unity · Opus-H | **Done 2026-12-23 (Q215 A)** ([evidence](unity-u2-evidence.md#queue-row-1-verification-2026-12-23)). [Fix the corpus checker](#checker-fixes-from-the-audit-aud-01112-and-aud-0113) (F5, P2). | Missing, null and negative mismatch counts are invalid; F5 answered in the report | NET-02.3.2 |
| U2.1-G.2 | Unity · Opus-H | **Done 2026-12-23: the gate build is the `335eb28` IPA, build ID `unity-0.1.0-95cb5762`** ([evidence](unity-u2-evidence.md#queue-row-1-verification-2026-12-23)). Name the gate build (Q195 A): confirm the `335eb28` candidate, or build a new IPA if the audit answers change the app. Correct the outdated NET-02.3.3 wait in `unity/README.md`. | Build ID in the exported form (`unity-0.1.0-95cb5762` for the candidate) and SHA-256 recorded; IPA evidence `result: PASS`; owner steps name that build | U2.1-G.1, AUD-01.1.1 |
| U2.1-G | **Owner runs** | [Gameplay gate](#u21-g-gate), Q157 thresholds, with the three cold launches of U2.0.2.3. **Run 2026-12-23: all limits met, all four recordings valid ([result](../../benchmarks/2026-12-23-u2-1-g-gate.md)). Accepted by the owner the same day:** Q227 A. | Four exports handed over; the gate passes only by the owner decision recorded in U2.1-G.3; failure blocks U3 | U2.0, U2.0.1, U2.0.2, U2.1-G.1, U2.1-G.2, NET-02.3.3, U2.2.3, AUD-01.1.1 |
| U2.1-G.3 | Unity · Opus-H, **owner decides** | **Done 2026-12-23 ([record](../../benchmarks/2026-12-23-u2-1-g-gate.md), [evidence](unity-u2-evidence.md#u21-g3-gate-result-2026-12-23)); the owner accepted the gate the same day, [Q227 A](../../benchmarks/2026-12-23-u2-1-g-gate.md#owner-decision-q227).** Record the gate result, whatever it is (Q195 A): checker output, export SHA-256 values, and comparison with the U1 budgets and the U0.10 web figure. No raw exports. | Record in `docs/benchmarks/`; owner decision in the decision log | U2.1-G |

Outside U2 (not in the migration plan's U2 row, so not queued here): Time Trial ghosts and records, cups and progression, saves, drawing-sector UI (U3/U4 per the [parity matrix](../../unity/PARITY_MATRIX.md)).

**Turn grouping (Q174 A, 2026-12-21).** To run checks, reviews and deployments less often, the remaining rows are taken in
grouped turns. Every ID and exit gate above is unchanged; only the turn boundary moves. Each group is one claim with one
commit per sub-task, the full gates (typecheck, test, build, `test:legacy`, `dotnet test`, and the duel suites when
`src/core` changes) once at the end, and one push. If a sub-task's gate fails the turn stops and hands off the partial
state without pushing. Groups: NET-02.2b.2–.4; NET-02.5.2–.3; NET-02.2c.1–.2 with NET-02.4; U2.2.1–.3 (U2.2.2 needs the
CPU and rules groups); AUD-01.1 with U2.REV-2. The optional NET-02.2a.5.1.3 iPhone check joins one owner device session
with U2.0.1 and NET-02.3.2. See the [Next queue](../PROGRESS.md#next-queue).

**Owner involvement:** U2.0.1 (short iPhone presentation check, before U2.1-G only), NET-02.2b.1 (Q149), NET-02.3.2 (one iPhone run), NET-02.3.3 (floats or fixed-point), U2.1-G (run and decision), and the NET-02.2a.5.1 plan approval (Q162 A). GAME-06.5.1 and .2 were approved and .3 deferred on 2026-12-21 (Q164 A). Nothing else.

## NET-02.3.2 full-corpus run on the iPhone

**Status: approved by the owner 2026-12-22 (Q183 A, Q184 A). All four tasks are done: 0 divergences on the iPhone ([evidence](unity-u2-evidence.md#owner-iphone-session-verification-2026-12-22)). NET-02.3.3 followed the same day ([report](../../benchmarks/2026-12-22-net-02-3-3-determinism.md)).**
Goal: the hosted IPA replays the same 80 races as [NET-02.3.1](unity-u2-evidence.md#net-0231-verification-2026-12-22) on
the iPhone's IL2CPP ARM64 build and exports the raw result. Sizes and timings behind the choices:
[planning evidence](unity-u2-evidence.md#net-0232-planning-evidence-2026-12-22).

### Tasks

| ID | Role | Work | Exit gate |
| --- | --- | --- | --- |
| NET-02.3.2.1 | Unity | Fixture packs, app-side loader, runner, export, button, PC checker, tests. | [Editor gates](#verification-gates) pass |
| NET-02.3.2.2 | Unity builds, **owner dispatches** | Clean export, hosted Xcode build, IPA check. Same turn as .1. | Hosted run green; IPA verified; owner steps with the exact SHA-256 in `unity/README.md` |
| NET-02.3.2.3 | **Owner** | **Done 2026-12-22.** One run on the iPhone 16 Pro Max, in the joint device session. | Raw export handed over |
| NET-02.3.2.4 | Unity records | **Done 2026-12-22** ([evidence](unity-u2-evidence.md#owner-iphone-session-verification-2026-12-22)). Check the export on the PC and record the result. | Checker output and export SHA-256 under `docs/benchmarks/results/net-02-3-2/`, whatever the result. The raw exports stay with the owner (owner instruction 2026-12-22) |

A divergence on the phone is a valid result of this item. It goes to NET-02.3.3 with its data and is not fixed here.

### Design

- **Packaging.** Extend `unity/Tools/race-script.mjs` and its binary format (to `RRS2`) instead of adding a second one. It
  writes one gzip file per circuit to `Art/Resources/Corpus/`: the track contract with its checksum, then each race's
  lines, presses, recorded CPU presses and **every** tick hash. New in the format: a line per seat, the seat of each
  press, and `sectionId` on line samples (18 section names occur, and the current format refuses them). Snapshots,
  summaries and route digests stay out. `Tahoe.bytes` is baked again in the same format. `--check` compares every file with
  `fixtures/` and requires 46 + 34 races. The packs are committed, because the exporter imports only committed files.
- **Loader.** `RaceScript.Read` stays the only reader. It already refuses wrong rule versions, a changed track contract and
  truncated data. `System.Text.Json`, which the .NET runner uses, does not exist in Unity.
- **Runner.** A new engine-free `Core/Host/CorpusRun.cs` compiles the lines, plans the CPU routes and calls the same
  `FirstDivergence.ReplayFullRace` as the CI legs, then compares the CPU press log. It applies the recorded presses in the
  per-tick hook, because the hash for the export has to be taken before them; the order of Q180 A is unchanged. Statuses are those of NET-02.3.1. One
  failing race never stops the others.
- **Thread.** The run uses one worker thread with an explicit stack size, so the screen keeps responding and iOS does not end
  the app for a blocked main thread. Core has no mutable static field (searched 2026-12-22), and each circuit gets its own
  objects. Main-thread hashes are covered by U2.2.3 in the same session.
- **Negative control on the phone.** Before the real run: one altered hash per set, one removed CPU press and one missing
  race. The export must list exactly these four, or the run counts as failed.
- **Math leg (U2.R.3 assigned it to this item).** The run also executes the existing `MathProbe` v2 (262,144 inputs for each
  Q146 function, no data file) and, under Q184 A, the edge and corpus sections of the Q146 vectors (11,328 rows, 137 KB).
- **Not on the phone.** The separate CPU-route, rules, checkpoint and query vectors. The CI legs test them, and the Solo races
  already use the planner, controller and queries.
- **Button.** **Corpus** in the Stats panel, with progress such as `23/80`. It stops Live and marks the time as not
  gameplay, so it does not enter the frame figures. Until the run ends, only Stats and Sound answer. Drawing, Replay and Live
  are otherwise unchanged.

### Result export

One JSON file, `roadster-net0232-<machine>-<UTC time>.json`, saved in the app's documents folder and offered through the
share sheet. It is rewritten after every circuit with `complete: false` until the end, so a stopped run leaves usable data.
A stopped run starts again from the beginning.

- Header: schema, build ID, device, iOS, scripting backend, architecture, pack SHA-256 values, start and end time, thermal
  state and memory at both ends.
- Per race: set, ID, status, ticks, hashes compared, CPU presses, first differing tick with both hashes, final hash, and a
  **SHA-256 of all computed tick hashes**. Step time is included as information only, not as a budget figure.
- On a divergence, for the first five races: the compact checkpoints (NET-02.4) of the differing tick and the one before, so
  the PC can name the differing fields.
- The negative control and math results, in their own sections.

`unity/Tools/corpus-result.mjs` checks the file on the PC. It recomputes each race's SHA-256 from `fixtures/`, so a fault in
the app's own comparison cannot pass, and it requires 80 races, 194,615 hashes, 195 CPU presses, `il2cpp` and `Arm64`.
Math results are compared with a .NET run of the same probe.

### Size impact

| Option | Added to the repository and IPA |
| --- | ---: |
| Fixture files as they are, plus the ten tracks | about 5.8 MB |
| **Packed (chosen)** | **about 2.8 MB** (measured as one stream; per-circuit files will differ slightly) |
| Edge and corpus math vectors (Q184 A) | 0.14 MB |
| Full math vector sweep (Q184 B) | 15.1 MB more |

The chosen set adds about 6% to the 47.5 MB IPA. Of the 2.8 MB, 1.6 MB is hashes, which do not compress. If the IPA grows by
more than 6 MB, the turn stops and explains it before the owner installs anything. The packs load only when Corpus is
tapped. They are test data: the PM schedules their removal before U5.

### Verification gates

**Editor (.1), all required before any export:**

1. `race-script.mjs --check` passes. The rebaked Tahoe races keep their four final hashes from U2.2.3.
2. EditMode: a damaged, truncated or wrong-version pack is refused; a small set of races from both sets matches; the negative
   control lists exactly its four cases; the button does not overlap others in portrait or landscape.
3. PlayMode: the button runs a short set on the worker thread, the screen keeps updating, and the file is written.
4. One full 80-race run in the Editor, outside the exporter's test suites. The checker passes on its file, and fails on a
   copy with one changed digit.
5. `dotnet test`, the .NET `corpus` run, `test_hybrid.py`, `pnpm typecheck`, `pnpm test` and `pnpm build` pass.

**Hosted build (.2):** `export_ios.py` on the pushed commit, hosted run green, then the usual IPA checks (SHA-256 against
`provenance.json`, bundle ID, iOS 26.0, ARM64, no signing files). Every pack is found in the app byte for byte, and the size
is recorded against 47,468,740 bytes.

**iPhone (.3 and .4):** the file is complete, the checker accepts its structure, and the negative control passed. The result is
then either 0 divergences or a list. Until then the phone run is **pending physical verification**; Editor and CI results do
not replace it. iPad stays deferred (Q154).

### Owner session

Keep the single session (Q174 A) and use the new IPA for all of it; the `a574848` IPA is then not needed. Order, with a
fresh app start: U2.0.1, then the U2.2.3 Live races and their export, then **Corpus** last, because it warms the phone. Keep
the app open and in front. How long the run takes on the phone is unknown until it runs. NET-02.2a.5.1.3 uses the web client
and can be done at any point.

### File scope (approved with Q183)

- `unity/Tools/race-script.mjs`, new `unity/Tools/corpus-result.mjs`
- `unity/Assets/RoadsterRace/Core/Host/**` (`RaceScript.cs`, new `CorpusRun.cs` and its export; `RaceHost.cs` only where the format needs it)
- `unity/Assets/RoadsterRace/Runtime/`: `BootstrapInfo.cs`, `Newport/Controls.cs`, `Newport/ReplayHud.cs`, new `Determinism/CorpusRunner.cs`
- `unity/Assets/RoadsterRace/Art/Resources/Race/Tahoe.bytes`, new `Art/Resources/Corpus/**`, `Tests/**`, and the `.meta` files
- `unity/README.md`, this plan, the evidence file, `docs/benchmarks/results/net-02-3-2/`, `PROGRESS.md`, `AI_HANDOFF.md`

No change to `src/`, `server/`, `fixtures/`, `dotnet/`, workflows, or the simulation, state and vehicle code in Core. If one
turns out to be needed, the turn stops and asks. The push redeploys Pages (the tools and README are not in its ignore list)
and runs the .NET and Capacitor builds. Render does not redeploy.

### Decision during the turn (answered A by the owner, 2026-12-22)

- **Q185. May this turn also change how the track contract's numbers are read (`Core/Track/TrackContractReader.cs`)?** The file was
  outside the approved scope. Unity's `double.Parse` returns 13 of the 73,821 contract numbers one unit in the last place off, so
  races on Canyon South Rim, Snowy Tahoe and Santa Monica differ from the recordings in the Editor. The iPhone uses the same
  class library and is expected to differ too (assumed, not measured). A (recommended): parse to the nearest double in that
  file, with a test over every contract number. B: ship the corpus app unchanged and let the phone show whether it differs.
  [Evidence](unity-u2-evidence.md#net-02321-verification-2026-12-22).

### Decisions (Q183 and Q184 answered A by the owner, 2026-12-22)

- **Q183. Approve this plan, its file scope, and one Unity turn for .1 and .2?** A (recommended): yes. B: yes, with changes.
- **Q184. Which math vectors go into the app?** A (recommended): the probe plus the edge and corpus vectors, 0.14 MB. That is
  over two million checked evaluations, including real race arguments. B: also the full sweep of 1,048,576 rows, 15.1 MB more.

## U2.1-G gate

Carried from the migration plan, U1.8 F1 and F4; thresholds approved as **Q157 A (2026-12-17)**.

- **Setup.** iPhone 16 Pro Max, hosted `capped-60` IPA with ProMotion on and one IL2CPP build digest throughout; Snowy Tahoe, Medium, four cars; the ported C# simulation and CPU drivers move the cars, not replayed trajectories.
- **Pass (all required):** effective FPS at least 59; frame interval p95 at most 18 ms and p99 at most 20 ms; sustained process footprint at most 400 MiB; thermal state nominal throughout; zero memory warnings; cold launch at most 3000 ms in each of three launches; per-race state hash equal to the Linux hash, no divergence, all cars finish, no NaN.
- **Semantics.** Frame metrics cover 720 s of accumulated active gameplay (countdown and racing) over back-to-back races; menus and results are logged but excluded from the percentiles. Intervals are present-to-present from U2.0, not `deltaTime`. Effective FPS is presented frames over wall seconds in the window. Sustained footprint is the highest 60 s rolling mean after minute 1, same metric and sampler as U1.7; peak is reported, not gated; growth between the minute 2–4 and 10–12 means above 10 MiB is flagged as a leak check, not a gate. Cold launch uses the U1 field definition (U1 baseline 2609–2775 ms). Separately report first stable frame for the same three launches using U2.0.2 below; Q157 sets no numerical first-stable-frame pass threshold.
- **Memory allowance.** The U1 rendering-only range was 245–346 MiB. 400 MiB is about 54 MiB (16%) above its upper end, for the simulation: Tahoe track and geometry grids, compiled and CPU routes, managed heap, hash buffers and instrumentation. A budget, not an OS limit.
- **One run decides.** A re-run is allowed only for a recording fault, not a product failure. **Q217 A (2026-12-23):** if one of the four recordings is invalid, only that one is repeated, on the same build and iOS version. Every valid result stands, including a missed limit. **Q221 A (2026-12-23):** a cold launch with a valid launch time stands even if its first stable frame is unavailable; it is repeated only if the recording itself is invalid, which includes a wrong setup from the start: app prewarmed, wrong refresh mode or phone not at nominal thermal state. **Q223 A (2026-12-23):** it is also invalid if iOS adjusted the clock during the launch and that could change whether it meets 3000 ms. Compare with the U1 budgets and the U0.10 web Tahoe Medium figure (48.3 fps); record in `docs/benchmarks/`. **Failure blocks U3.** The gate passes only by an owner decision in the decision log.

### U2.1-G.1 gate preparation

Added 2026-12-22 (Q190 A). The app already exports the figures the gate needs and compares each Live race with its recorded hash.
A search found no PC tool that applies the Q157 limits, no written steps for the gate run and no timed stop. This task adds, with no new threshold:

- **PC checker** in `unity/Tools/`, with tests. It reads the gate export and the three cold-launch exports and prints each Q157 limit with its
  value and pass or fail. It refuses a run that is not Live with four cars on Tahoe Medium in `capped-60`, has under 720 s of active
  gameplay, has no present-to-present data, or mixes builds or devices. It reports peak footprint, the growth flag and the first stable frame without gating them.
- **Owner steps** in `unity/README.md`: phone preparation, how long to run (720 s of gameplay excludes the results pauses, so the
  wall time is longer), export, the three cold launches and the PowerShell check.
- **App change only if the steps need one**, for example to see the active time. It goes into the same hosted build.

**Result:** [`gate-result.mjs`](../../../unity/Tools/gate-result.mjs), the [owner steps](../../../unity/README.md#u21-g-gate-run) and the `335eb28` IPA. The app did not change for them.

**Named the gate build on 2026-12-23 (U2.1-G.2).** The resulting IPA was the candidate gate build. If NET-02.3.3 or the audit changes the app, the gate needs a new build.
Checked 2026-12-23: NET-02.3.3 changed nothing in the app, and none of the audit's findings needs an app change before the gate.

### Checker fixes from the audit (AUD-01.1.1.2 and AUD-01.1.3)

**Approved by the owner 2026-12-23 (Q215 A, Q217 A; [questions as asked](../PROGRESS.md#questions-q215q220-as-asked)).** No separate Codex re-check: the audit's faulty cases become tests, and the checker can run again on the kept files. Source: findings F1, F2 and F5 of the [audit](../../reviews/2026-12-22-codex-audit-01-1.md#findings). One Unity turn with U2.1-G.2, one commit per
sub-task. If a sub-task's gate fails, the turn stops and hands off without pushing, as under Q174 A.

- **Files:** `unity/Tools/gate-result.mjs`, `unity/Tools/gate-result.test.mjs`, `unity/Tools/corpus-result.mjs`, a new `unity/Tools/corpus-result.test.mjs`, and the gate, corpus and
  first-stable-frame (U2.0.2) steps in `unity/README.md`. The F1, F2 and F5 answers go into the report's response section.
- **The app does not change,** so the `335eb28` candidate stays valid. If a check needs data that the export does not carry, stop and return to the PM.
- **No Q157 limit changes,** and no new limit is added.

| Finding | The checker must | Tests to add |
| --- | --- | --- |
| F1 | Follow the easy, normal, hard cycle from the first race, without a gap or a repeat. Require 32, 35 and 35 compared hashes per race. Add up the ticks of the finished races and compare them with `simulation.ticks`; accept a difference only as one unfinished race at the end, and print it. Report missing evidence as INVALID and a real difference as DIFFERENT. Keep the 720 s rule separate from the race count. | Complete run; missing middle race; missing last race; repeated race; zero or skipped comparisons; unfinished race at the end; real mismatch. Example of a complete run at the Race 22 results: 42,773 ticks and 746 comparisons (an example, not a required length). |
| F2 | Take the **expected build ID as a required input** and reject any file without it; U2.1-G.2 writes the named ID into the owner steps. Reject impossible launch times, a Live run that is not portrait, and any of the four files that is not `capped-60`. Report window resizes, lost focus and unordered samples. **Cold launches (Q221 A):** a launch is INVALID if its setup was wrong from the start: app prewarmed, not `capped-60`, or the phone not at nominal thermal state at the start. Otherwise its launch time counts, and an unavailable first stable frame is only reported, with the reason. Judge each file separately: **a valid missed limit is always LIMIT MISSED**, even when another file is invalid, and the output names the file to record again (Q217 A). | All four build IDs missing; launch time of −1 ms; landscape; one launch in native refresh mode; cold launch that starts above nominal (INVALID); cold launch touched before the stable window ends, once under and once over 3,000 ms (the launch time counts both times); Live p99 of 21 ms together with one prewarmed launch. |
| F5 | Require `vectors.mismatches` to be a whole number of zero or more. | Absent, null and negative give INVALID; zero passes; positive gives DIFFERENCES; the committed Editor export still gives 0 divergences. |

- **Known limit, to be written in the owner steps:** the Live run compares its state once a second and at the start and end. The checker therefore cannot prove that every tick was finite. A direct
  proof needs a new flag in the app and a new gate build, so it is only done if the owner asks for it.
- **Owner steps:** the IPA SHA-256 and the ProMotion setting stay separate checks before the run, as the audit recommends.
- **When to repeat a launch (Q221 A):** the U2.0.2 steps say "Repeat a launch that says `unavailable`" and expect `3 of 3 launches measured`. Both change to the F2 rule above.
- **Clock adjustments (Q223 A, 2026-12-23, added after the first fix):** the launch time is a wall-clock difference. If the launch trace shows that iOS adjusted the clock (over the existing 5 ms), the checker
  prints the shortest and longest time the launch can have taken. The launch is INVALID only if 3,000 ms lies between them; otherwise its time counts.
- **Files after a repeat:** the steps check the newest four files (three for U2.0.2). After one repeated launch that takes the rejected file and leaves out a good one. The steps must
  check the four intended files. Test the checker with a set in which one file was replaced.
- **Build ID:** the app exports `unity-<version>-<first 8 characters of the build GUID>`, so `unity-0.1.0-95cb5762` for the candidate (from the code and the project version; no phone has run
  it yet). The records shorten it to `95cb5762`. The checker must expect the full form, or it would reject four valid files.
- **Checks:** all `node --test unity/Tools/*.test.mjs` suites, `pnpm typecheck`, `pnpm test`, `pnpm build`, `git diff --check`. A push that changes `unity/Tools/` rebuilds GitHub Pages with an unchanged game.

## First stable frame measurement (U2.0.2)

**Q188 A (owner, 2026-12-22):** the process start may be read on the wall clock and converted to the display clock, in place of the monotonic timestamp below. A clock adjustment before the first reading cannot be detected.

**Q221 A (owner, 2026-12-23):** this figure has no pass limit, so a launch is not repeated only to obtain it. It is then recorded as `unavailable` with the reason, and the launch time still counts for the [gate](#u21-g-gate).

Operational definition for F7/F1 reporting, not a new Q157 pass criterion: on the gate's `capped-60` IPA, record a monotonic process-start timestamp `t0`, a marker for submission of the first fully initialized, non-splash initial screen, and ordered actual presentation timestamps for that screen (including gaps). Cold-start from a terminated app, same device/build/settings and nominal thermal state, no touch until the window completes. Record the first presented frame at or after the readiness-marked submission as eligible; use frame identity to associate submission and presentation, not callback arrival time.

Find the earliest eligible presentation `p[i]` followed by **60 consecutive positive present-to-present intervals of at most 25 ms** (1.5 target periods at 60 fps; 61 presented frames total). The first stable frame latency is `1000 * (p[i] - t0)` ms when timestamps are in seconds. A gap over 25 ms resets the candidate; do not skip missing samples, splice windows or count splash frames. Record the qualifying start and end, first-visible-frame latency, and all three per-launch values (or `unavailable` with reason). Retain raw timestamps/marker, clock domain and alignment, build digest, device and refresh mode with the benchmark record.

Use an actual display-presentation trace with a common clock (the native Metal presentation hook with a bounded launch capture, or same-build Instruments Metal System Trace with identifiable launch/ready markers). The U2.0 aggregate figures do **not** contain the required launch sequence and cannot establish this metric retrospectively; since U2.0.2.1 the export also carries the raw `launchTrace`, and [`first-stable-frame.mjs`](../../../unity/README.md#u202-first-stable-frame) computes the metric from it. Neither first Update, frame submissions, the 100 ms stall list, nor Update cadence is a substitute. Unity prepares the capture/extraction before U2.1-G; if the available device/toolchain cannot supply the necessary timestamps and markers, PM proposes an explicit owner decision on an alternative or deferral before the gate. Preserve the existing cold-launch definition and 3000 ms criterion, all other Q157 thresholds, and the U5 reporting requirement.

## F10 determinism rule (U1.8, accepted by the PM 2026-12-16)

- NET-02.3 stays the simulation determinism gate.
- **All 80 corpus races, with the math probe, must match (owner Q194 A, 2026-12-22; before that, the math probe alone):**
  - on the iPhone, before any Unity or Xcode version change is accepted;
  - on Android IL2CPP, as a U7 entry criterion.
- **Pass:** `corpus-result.mjs` prints `result: 0 DIVERGENCES`. `DIFFERENCES` blocks acceptance and returns to Netcode; `INVALID` means repeat the run.
- **Confirmed by Netcode 2026-12-22 (NET-02.3.3, [report](../../benchmarks/2026-12-22-net-02-3-3-determinism.md#f10-wording-confirmed)).** It kept the three obligations of 2026-12-16; Q194 A then widened two of them.
  How to run it on the iPhone: the U1.6 Math probe button is no longer in the app, so use **Stats › Corpus** and check the export with
  [`corpus-result.mjs`](../../../unity/README.md#owner-iphone-session-u201-u223-net-0232). `unity-math-probe.yml` covers the Linux side.
- **Why all 80 races:** the math probe alone would have missed the Q185 number fault.

## Verification and closure records

Moved word for word to [unity-u2-evidence.md](unity-u2-evidence.md) on 2026-12-21 (DOC-04.2, Q167 A), so task turns read the plan without the evidence. Add new records there.
