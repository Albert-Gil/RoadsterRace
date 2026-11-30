# Review: B05 branch search and B28b follow-up (`e4c331e`, `65e8201`, `8d9ab31`)

Reviewer: ChatGPT/Codex · Date: 2026-11-29

Follow-up to the [B28b boundary and B05 profile review](2026-11-29-codex-b28b-boundaries-b05-profile.md).
The branch search uses the distance that `sampleSurface` already computes, keeps authored branch order,
and still runs the original projection when a branch could win. The route compiler retains its progress-
and penalty-aware path. I reproduced the LA Nights improvement on a second host and the focused
branch-distance cases passed. Settings now validates the stored phase-name grammar and escapes valid
names before rendering. Loading at interval start and the cover-to-visible boundary behaved as intended
in the single-condition checks. The remaining findings concern benchmark traceability and diagnostic
interpretation.

## Findings

1. **Minor — The committed benchmark headers cannot distinguish the candidate code from the baseline.**

   **Evidence.** Both the chosen B result file and the alternative A result file report
   `builds.candidate = builds.baseline = "8192bfb"`. The runner loads each checkout's current source
   and labels it with `git rev-parse --short HEAD`. A working-tree candidate therefore gets the same
   label as its parent. The report identifies B in prose, but the exact A implementation is not
   identified by the raw metadata. The new wrappers improve profile attribution, although excluding
   them from `race` can still leave runner samples in the denominator.
   (`tools/duel-audit/bench-seats.mjs:31–39,41–74,77–88`,
   `tools/duel-audit/summarize-cpu-profile.mjs:21–44`,
   [B05 comparison and raw results](../benchmarks/2026-11-29-b05-branch.md).)

   **Recommendation.** Record a source-tree or patch hash for each run, including its runner version
   and a clear dirty-worktree marker, or measure from committed revisions. Retain the A patch or a
   reproduction reference if its timings are used in a future choice. For CPU percentages called
   measured-step share, filter to `stepRacers` and exclude `warmUp`, or label the existing denominator
   as filtered race-wrapper samples.

2. **Minor — The capacity worksheet uses an older standalone result as its before value.**

   **Evidence.** The report shows 61.9 → about 46 ms/s using the older profile's 0.728 and 0.204 ms
   as its before values and the new paired run as its after values. In the paired Linux run, LA Nights
   six-seat and Newport four-seat means were 0.623 and 0.210 ms before and 0.460 and 0.208 ms after.
   The same worksheet gives **55.98 → 46.08 ms/s** for that pair. These are estimates from isolated
   step timings with assumed 3 ms/s broadcast per room. Neither number is measured combined Render CPU.
   ([B05 comparison, before/after and capacity reading](../benchmarks/2026-11-29-b05-branch.md),
   [Private Multiplayer 2.0 plan §12](../plans/pending/private-multiplayer-2.md#12-benchmarking-and-testing-strategy).)

   **Recommendation.** Keep 61.9 as historical context and make the paired estimate the before/after
   comparison. Preserve the actual target-host gate. The Windows spot check supports the LA Nights
   improvement but is too short to settle the Newport p99 movement.

3. **Minor — A visibility interruption during a covered interval is reported entirely as panel time.**

   **Evidence.** The first drawn callback after `covered()` consumes the whole pending boundary
   as covered time before evaluating `hidden`. In a controlled run with a foreground draw at 100 ms,
   a skipped callback at 120 ms and the first returning frame at 5,120 ms flagged hidden, the result
   reported 5,020 ms of panel time and zero hidden intervals. A following 16 ms foreground frame gave
   p95 = 16 ms, so the overlap stays out of the race percentiles. The statistic also starts at the
   preceding drawn callback in that case. Its comment describes starting at the first skipped callback.
   (`src/presentation/race-sampler.ts:77–97`, `src/presentation/scene.ts` render sampling,
   `tests/unit/race-sampler.test.ts` covered and loading cases.)

   **Recommendation.** Treat the duration as approximate and preserve a visibility interruption indicator
   when the two conditions overlap, without double-counting the gap in p95. Document which adjacent
   callbacks bound the estimate. This is a follow-up for interrupted runs. The prescribed foreground
   iPhone comparison can proceed once the release is live.

## Independent checks

| Six-seat pack, Windows | Mean before → after, ms | p95 before → after, ms | p99 before → after, ms |
| --- | ---: | ---: | ---: |
| LA Nights | 0.620 → 0.478 | 0.798 → 0.635 | 0.961 → 0.803 |
| Golden Gate | 0.542 → 0.513 | 0.728 → 0.691 | 0.857 → 0.861 |
| Newport Island | 0.358 → 0.370 | 0.550 → 0.567 | 0.704 → 0.794 |

- Windows 10.0.26300, Intel i7-11800H, Node 24.20.0. Ran the current `bench-seats.mjs` with
  `--base <8192bfb source archive> --circuits coastal-launch,golden-gate,la-nights --seats 6 --start pack --laps 3 --reps 2`
  against `b7ac528`. Contacts, finishers, ticks and frame bytes matched for these cases. LA Nights mean
  fell 22.9%. This run independently checked the chosen candidate B and used fewer repetitions than
  the published Linux run.
- Passed 48 focused tests across `branch-distance`, `race-sampler`, `graphics` and `ui`, the standalone
  Vite client build, controlled sampler checks and `git diff --check` for the reviewed commits.
- The legacy runner matched all 30 handling fixtures against `8192bfb` (1, 2 and 4 cars on all
  ten circuits). Executed with Node's VM modules and report-file output suppressed.
- Missing local `postgres` blocked TypeScript and the standard typechecked build. The pinned pnpm
  executable was unavailable. The full unit, browser/duel, Render combined-load and physical iPhone
  checks were not independently rerun. The author's checks are recorded in [the handoff](../../AI_HANDOFF.md).

## Response (by the author of the reviewed work)

Pending. Record Accepted, Adapted or Declined for each finding with evidence and any related change.
