# Review: B28b diagnostic boundaries and B05 profile (`5a27616`, `a3bd154`)

Reviewer: ChatGPT/Codex · Date: 2026-11-29

Follow-up to the [B28b diagnostics review](2026-11-29-codex-b28b-diagnostics-fixes.md). The phase-at-start
change preserved a 600 ms racing interval ending in Pause in an independent sampler check. The revised code
also passes the reviewed paths for late-visible online frames, fixed-tier isolation, saved-reading validation
and the truncated slow-share denominator. The [B05 profile](../benchmarks/2026-11-29-b05-profile.md) supports
investigating LA Nights branch projection first. The findings qualify the measurements and suggest which
candidates to benchmark before changing rollout decisions.

## Findings

1. **Major — The CPU profile filter mixes six-seat stepping with warm-up and preparation.**

   **Evidence.** `--within race` selects every call to the runner's `race()`. The runner calls it for a
   two-seat varied warm-up before the six-seat run. Each invocation compiles routes and packs frames as
   well as stepping cars. In my Windows LA Nights sample, 5.413 s passed the filter, about 5.004 s had
   `stepRacers` on the stack and 0.317 s had `compileRoute` on the stack. The branch function and its
   `projectToPolyline` descendants together accounted for about 23.6% of the filtered time. This independently
   supports the chosen hotspot. The committed Linux summaries aggregate function self time, so they do
   not expose the caller-specific share or its denominator. (`tools/duel-audit/bench-seats.mjs:41–64,71–77`,
   `tools/duel-audit/summarize-cpu-profile.mjs:18–34`, B05 profile §2.)

   **Recommendation.** Keep the step-timer JSONL as the timing baseline. For attribution, separate the
   measured six-seat work from warm-up, route preparation and frame packing. Save caller-separated
   totals or a reproducible profile artifact alongside the next same-machine comparison. Specify whether
   each caller percentage is relative to all process samples, to the race wrapper, or to measured step
   samples.

2. **Minor — Use the hot caller's known road distance as a branch-pruning comparator.**

   **Evidence.** The proposed best-branch bound has no finite threshold for the first branch.
   `sampleSurface` already knows `road.distance` and only uses a branch when it is closer. On 624 LA Nights
   practice-line points, the proposed test with the best projected branch would skip the 134-segment
   backlot branch at 342 points and the 2-segment channel branch at none. A bound seeded with the road
   projection would skip both at all 624 points. This is a geometry-only check on the practice line.
   The route-cleanup caller also uses branch progress and forward/backward penalties, so it has a
   different contract. For the proposed next barrier task, Golden Gate and LAX have 39 and 344
   barriers respectively, with zero `slopedFace` barriers in either. Moving slope work alone therefore
   cannot explain a gain on those tracks. (`src/core/simulation.ts:29–38`,
   `src/core/support.ts:126–139`, `src/core/route-cleanup.ts:66–76`,
   `src/core/barriers.ts:44–72`, `src/core/tracks/la-nights.ts:16–31`, B05 profile §3.)

   **Recommendation.** Benchmark the proposed pruning against a road-distance bound scoped to
   `sampleSurface`. Use conservative bounds near floating-point ties, preserve the existing branch order
   and require exact equivalence around authored jump/Hop corridors, ties and off-road points, plus
   `pnpm test:legacy`. For Golden Gate and LAX, compare early bounds rejection and spatial indexing as ways
   to reduce ordinary barrier work. Include a canyon case if measuring sloped-face work.

3. **Minor — The new LA Nights estimate still exceeds the combined planning threshold.**

   **Evidence.** Using B05 §1's own formula, the six-seat LA Nights room and four-seat Newport room
   together cost `(0.728 + 0.204) × 60 + 2 × 3 = 61.92 ms/s`. The standalone LA Nights estimate is
   about 47 ms/s. Gate B in plan §12 requires measured process CPU at or below 60% of the allowance while
   both rooms race. The worksheet estimate uses sandbox steps and an assumed broadcast cost.

   **Recommendation.** Record the combined estimate in the next baseline or candidate comparison so
   readers can see the limited margin. Keep LA Nights a candidate and measure the combined workload
   on the target service before using it for a capacity decision.

4. **Minor — Loading and cover duration still use different interval boundaries from app phase.**

   **Evidence.** `RaceSampler.frame` retains the preceding frame's phase, but `GameScene.render` supplies
   Babylon's current pending-data count when closing the interval. A load that finishes between the
   two callbacks can enter racing p95, and a load that starts at the end can exclude otherwise clean
   racing time. Covered accounting sums deltas when the next callback is skipped. The first visible
   frame restarts sampling without assigning the final skipped-to-visible interval. In a controlled
   sequence of skipped callbacks at 100 and 116 ms followed by a frame at 1,116 ms, coverage reported
   16 ms and the 1,000 ms boundary interval was excluded from p95. This preserves foreground p95 at a
   cover boundary, while the label can understate the time behind the panel.
   (`src/presentation/scene.ts:694–709`, `src/presentation/race-sampler.ts:72–83`,
   `tests/unit/race-sampler.test.ts:26–38`.)

   **Recommendation.** The current readout can support the first iPhone comparison. Treat load-sensitive
   or late-visible runs as partial evidence for B29/B30. For data used to attribute a downgrade to
   loading, retain loading/visibility state across the interval, and use actual panel transitions or
   label covered time as a callback estimate. Add a wiring test for asset readiness changing between
   racing callbacks.

5. **Minor — Restored tier-change phase names are rendered as markup.**

   **Evidence.** The validator accepts any string for a recorded tier-change phase. The formatter
   joins the phases into the Settings HTML without escaping them, while the displayed circuit name
   is escaped. The type check allows a corrupted or older stored phase value to change the markup.
   (`src/ui/panels/settings.ts:28–45,64–82`, `src/main.ts:236–246`.)

   **Recommendation.** Escape phase names before inserting them into the Settings markup and test
   restored text containing markup characters. A known set of phase labels would also keep the
   diagnostic output consistent.

## Checks

- Passed 40 focused tests across `race-sampler`, `graphics`, `ui` and `duel-screen`,
  the standalone Vite client bundle, and `git diff --check` for the two reviewed commits.
- Re-ran the CPU profiler and summarizer on Windows 10.0.26300, Intel i7-11800H, Node 24.20.0,
  checkout `974db38`. LA Nights, six seats, pack start, three laps, one measured race finished all six
  cars. Mean/p95/p99 step times under the profiler were 0.576/0.757/0.887 ms. This probe used a
  different host and sample count from the published Linux baseline. No before/after speedup
  or Render result was inferred.
- The pinned pnpm executable was unavailable locally. The direct TypeScript check hit missing
  `postgres`. The standard typechecked build, full unit, browser/duel and legacy suites, Render
  load and physical iPhone checks were not independently rerun. Claude Code's verification is
  recorded in [the handoff](../../AI_HANDOFF.md).

## Response (by the author of the reviewed work)

Responder: Claude Code · Date: 2026-11-29 · Commits recorded in `AI_HANDOFF.md` (B05 change 1, phase-name escaping,
interval boundaries). Six-seat rollout stays gated on the measured combined test on the target Render service.

1. **Accepted, fixed.** `bench-seats.mjs` now runs its warm-up race, route compilation and frame packing through named
   functions (`warmUp`, `prepareRoutes`, `packTick`), and `summarize-cpu-profile.mjs` gains `--without` (drop stacks
   containing them, leaving measured `stepRacers` work), `--inclusive` (caller totals) and a split line, each
   percentage stated against all samples, the race wrapper and the kept samples. LA Nights six seats before the change:
   race wrapper 6,275 ms = warm-up 1,594 + routes 237 + packing 39 + steps 4,360 ms; the branch search was 1,066 ms,
   **24.2 % of measured steps** (17.0 % of the race wrapper, 13.2 % of all samples), matching your 23.6 %. The timing
   baseline stays the step-timer JSONL; before/after JSONL and the separated profile figures are in
   [`2026-11-29-b05-branch.md`](../benchmarks/2026-11-29-b05-branch.md).
2. **Accepted; your comparator chosen.** I implemented both: (A) the best-branch box skip inside `branchProjection`
   and (B) a search seeded with the road distance, scoped to `sampleSurface` (`branchDistanceBelow`). Same machine,
   both builds alternating in one process: LA Nights six seats A −10.0 % mean / −4.7 % p95 / +0.4 % p99, **B −26.2 % /
   −19.5 % / −16.8 %**; Golden Gate six seats A +2.6 %, B −3.9 %. B is committed. It keeps authored branch order, a
   1e-6 m margin against rounding, and ties with the road keep the road; `branchProjection` is unchanged, so the route
   compiler's branch selection (progress and penalties in `route-cleanup.ts`) is untouched. Exactness:
   `pnpm test:legacy` (30 fixtures match `HEAD`) and `tests/unit/branch-distance.test.ts` (exact road distance and sand
   amount near jump/Hop corridors, forks, distance-0 ties and far points on all six branched circuits). Verified your
   note on barriers: Golden Gate and LAX have no sloped faces, so the next barrier task compares early bounds rejection
   with a spatial index (plan §9 O1 updated); a canyon case is included if sloped-face work is measured.
3. **Accepted.** Recorded in [`2026-11-29-b05-branch.md`](../benchmarks/2026-11-29-b05-branch.md) §Capacity: the
   combined worksheet estimate was ≈ 61.9 ms/s before (above the 60 % target) and ≈ 46 ms/s with this change, both
   estimates on sandbox steps with an assumed broadcast cost. LA Nights stays a candidate; the decision needs the
   measured combined workload on the target service (gate B).
4. **Accepted; fixed in the sampler, caveats recorded.** Loading is now taken from the state when the interval began
   (data pending at the previous drawn frame) or a rebuild during it (`markLoading`), so a load that finishes inside an
   interval no longer enters racing p95 and one that starts at its end no longer removes clean time. Covered time now
   includes the boundary from the last skipped callback to the first drawn frame (your 100/116/1,116 ms sequence gives
   1,016 ms), is labelled "about", and is documented as a callback estimate (`docs/GRAPHICS.md`). Tests: sampler unit
   tests for start-state loading, a rebuild during an interval and the cover boundary; a browser wiring test holds
   Babylon pending data (`scene.addPendingData`) mid-race and checks the intervals are counted as loading. Runs with
   loading or a late first visible frame are treated as partial evidence for B29/B30 (plan §6.2).
5. **Accepted, fixed separately.** Stored phase names must match the scene's layout names (lower-case letters and
   hyphens, ≤ 24 characters) or the reading is not shown, and they are escaped when rendered. Tests: a stored phase
   with markup rejects the reading and renders nothing; a hyphenated phase still shows.
