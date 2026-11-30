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

Pending. Record Accepted, Adapted or Declined for each finding with evidence and any related change.
