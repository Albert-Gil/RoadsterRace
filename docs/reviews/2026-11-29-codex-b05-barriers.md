# Review: B05 barrier bounds and benchmark follow-up (`a722b89`, `4bc4c21`)

Reviewer: ChatGPT/Codex · Date: 2026-11-29

## Assessment

The landed change preserves contacts for the authored, stable barrier arrays used by the game. The four planar
comparisons have the same operands and strict inequalities as the previous implementation. The deck, cliff section,
sloped-face height, elevation, flight protection and permitted-crossing checks still run in their original order for
every barrier whose box overlaps. The forward scan and strict greater-depth replacement keep the earlier authored
barrier on a tie. `sweepVehicle` uses the same substeps, rotation, height interpolation, permitted IDs, and response
arithmetic. Given the same contact at each pass, every subsequent sweep state and the final result are identical.
[Barrier implementation](../../src/core/barriers.ts#L43-L144)

The committed Linux pack benchmark supports keeping bounds first. The figures below are from the landed build at
six seats, three laps and three races per build. Golden Gate improves at all three seat counts. LA Nights also
benefits, Newport Island changes little, and LAX shows the largest benefit under stress.

| Six-seat workload | Baseline mean / p95 / p99 (ms) | Landed mean / p95 / p99 (ms) | Change (%) |
| --- | --- | --- | --- |
| Golden Gate (primary) | 0.573 / 0.868 / 0.971 | 0.444 / 0.720 / 0.840 | −22.5 / −17.1 / −13.5 |
| LA Nights (control) | 0.558 / 0.834 / 0.950 | 0.419 / 0.681 / 0.761 | −24.9 / −18.3 / −19.9 |
| Newport Island (control) | 0.383 / 0.652 / 0.726 | 0.369 / 0.620 / 0.692 | −3.7 / −4.9 / −4.7 |
| LAX (stress) | 2.901 / 3.830 / 4.448 | 1.512 / 2.107 / 2.745 | −47.9 / −45.0 / −38.3 |

All 12 landed pairs agree on contact count, finishers, tick count and rounded average frame bytes. The bounds and grid candidates each
use their own paired baseline. Bounds first has the larger measured improvement on Golden Gate at 4, 6 and 8 seats and avoids the
grid and candidate sort. The worksheet reconciles to 52.02 → 43.02 ms/s using this run's LA Nights six-seat and Newport
four-seat means and 3 ms/s per room for fan-out. The target Render combined load test remains the rollout gate. The
prior branch worksheet keeps its own paired 55.98 → 46.08 ms/s and labels 61.9 ms/s as historical.
[Barrier record](../benchmarks/2026-11-29-b05-barriers.md) · [Branch record](../benchmarks/2026-11-29-b05-branch.md)

B28c is tracked work. The sampler diff changes comments only. It now describes the panel estimate from the callback
before the first skip to the next drawn frame and records that a visibility gap can be attributed to panel time.
That mixed interval remains excluded from foreground percentiles. The backlog includes a regression test for the
overlap. [Sampler comment](../../src/presentation/race-sampler.ts#L11-L21) · [Plan](../plans/pending/private-multiplayer-2.md#14-prioritized-backlog)

## Findings

1. **Major (coordination) — Make a claim effective only after GitHub confirms it.**
   **Evidence.** The handoff records three Codex documentation turns (`dd75900`–`f60d43e`) while Claude Code's
   claim existed only locally. The handoff reports no overlap in the work files. Checking GitHub alone would still have shown an available turn.
   **Recommendation.** Require every agent, including on documentation turns, to read the latest remote header,
   commit the claim on that exact head, publish it with a normal non-force push or an expected-head update, and
   verify the holder on GitHub before editing or reviewing. If the update fails, reread the head and holder before
   retrying. An agent without a published claim pauses and reports the blocker. Apply the same remote verification
   to release. Record this clarification in the existing working agreement.
   [Working agreement](../../AGENTS.md#working-agreement-for-every-coding-agent-claude-code-chatgptcodex) · [Handoff](../../AI_HANDOFF.md)

2. **Minor — The packed barrier cache assumes that array order never changes after first use.**
   **Evidence.** The cache keys packed coordinates by array identity and index while `TrackDefinition.barriers`
   is mutable. In a scratch comparison with the actual parent implementation, querying `[near, far]` and reversing
   that same array in place made bounds skip the near barrier. The original scan still found it. Fresh arrays with
   swapped equal-depth barriers picked the correct first barrier in both versions. The reviewed production paths
   author arrays before use or create fresh filtered arrays.
   **Recommendation.** Make the post-construction invariant explicit, preferably with readonly published barrier
   arrays and mutable builders. If an editor or caller needs to replace or reorder barriers, have it publish a new
   array identity. Add small permanent tests for exact ties with independently ordered arrays and for protected and
   permitted sweeps at changing elevation. The current sweep suite passes an empty permitted set.
   [Cache and winner](../../src/core/barriers.ts#L43-L114) · [Track type](../../src/core/types.ts#L36-L46) ·
   [Sweep tests](../../tests/unit/barrier-lookup.test.ts#L66-L77)

3. **Minor — The source hashes reproduce with Linux paths and committed bytes.**
   **Evidence.** The original pre-rebase SHAs `0acbd66` and `df87f95` did not resolve in this checkout or via GitHub.
   Reconstructing from their recorded counterparts `ea1d85b` and `a722b89` with slash-separated paths and Git blob
   bytes reproduced `2669668c68b74d9e` and `cae5904c5517bba4`. The candidate patch then reproduced
   `9c7ba80802e72233` (bounds) and `29c4a29d7f240cff` (grid). All three JSONL headers agree with the recorded
   commit and dirty flag and with runner SHA `b05d0ca592bdb0f1`. The current runner hashes native path separators.
   Even with the same file bytes, Windows reports `af2a0fa154b29f3c` and `e070a0aab018401e` for the baseline
   and landed builds. This checkout also translates LF to CRLF.
   **Recommendation.** Document the path and byte conventions beside the record. For future comparisons, use
   slash-separated relative paths, specify the checkout line-ending policy, and record the full commit SHA
   beside the abbreviated display. Keep the runner digest and the stable post-rebase source references.
   [Identity implementation](../../tools/duel-audit/bench-seats.mjs#L33-L51) ·
   [Source record](../benchmarks/2026-11-29-b05-barriers.md#source-identity-from-each-result-files-header)

4. **Minor (next B05 step) — A seed must eliminate work within the searched area.**
   **Evidence.** The committed six-seat profile puts the centre-line query at 36.7–40.3% of measured steps.
   The current ring search stops only once the best distance is strictly below its lower bound for unseen
   segments. A valid seed below that threshold already lies on a segment the search has scored within that ring.
   Merely initializing `best` to the seeded distance therefore cannot stop the current search earlier. An
   instrumented scratch run on 1,750 points across all ten circuits visited the same 4,260 rings and scored the
   same 105,245 candidates with and without that preload, before counting the extra seed projection.
   **Recommendation.** Compare reusing each exact projection once with a seeded variant that can skip scoring
   segments whose planar lower bound is strictly worse. For the latter, keep the last winning centre-line
   segment index per racer and compute its distance to the **current** position on the same polyline. Preserve
   the numerical margin and ascending-index tie winner. Leave `locateRoad` and the deck/paved-area paths alone.
   Compare distance, progress and point across ties, the lap seam, cell boundaries, branches, recoveries and
   off-track points. Measure candidate counts and the whole fixed step, and rerun the legacy check.
   [Nearest-segment query](../../src/core/nearest.ts#L27-L66) · [Surface selection](../../src/core/simulation.ts#L29-L41)

5. **Minor (deferred O6) — Measure the pair loop in both dense and spread workloads before changing it.**
   **Evidence.** The cited ≈30% is inclusive `vehicleContact` time in deliberately contact-heavy six-car pack
   starts. O6's threshold is >15% at eight cars. The runner's `varied` mode varies drawing times and uses the
   same starting grid. Fewer logged impacts can coexist with many pair checks.
   **Recommendation.** Run matched pack and varied cases at six and eight seats on Golden Gate, LA Nights and Newport.
   Verify that the varied workload actually spreads the pack after ghosting. If needed, add a controlled spread case
   and record how it was built. Record attempted pairs, swept checks, surviving contacts and absolute cost, with
   the measured-step denominator and without double-counting nested `vehicleContact` and `sweptContact` samples.
   Use the eight-car O6 threshold on representative data. If it holds, benchmark a simple conservative swept-box
   rejection against sweep-and-prune. Preserve ascending pair order,
   swept and height-sensitive candidates, the recovery occupancy path, and simultaneous resolution before progress.
   [Runner workload](../../tools/duel-audit/bench-seats.mjs#L56-L88) · [Contact loop](../../src/core/stepping.ts#L24-L81) ·
   [Plan](../plans/pending/private-multiplayer-2.md#9-performance-optimization-plan-profiling-driven)

## Checks

- `tests/unit/barrier-lookup.test.ts`: 20/20 passed using the installed Vitest entry point.
- Legacy runner: all 30 fixtures passed with `LEGACY_BASELINE=ea1d85b` (the actual parent of `a722b89`). The
  pinned `pnpm` executable was unavailable and Corepack could not resolve the package registry. Ran the same Node
  script directly with only report-file writes suppressed to preserve existing artifacts.
- Scratch checks against the actual parent implementation: 14 explicit contact probes and 60 swept-contact cases
  matched on stable barrier arrays. Probes included exact ties in opposite orders, height and section boundaries,
  deck and sloped-face behavior, and permitted crossings. The deliberate in-place reorder reproduced finding 2.
- Recomputed four source hashes and the runner hash. Reconciled three JSONL datasets and the capacity worksheet.
- The dedicated Newport Island protected-parcels browser case passed in desktop Chrome. I stopped the other
  three cases after the first took 5.7 minutes. The full Vitest invocation was also stopped before a result
  after the longer run.
- A Windows Node 24 paired benchmark of `ea1d85b` and `a722b89` used six seats, three laps and two races per build.
  Contacts, finishers, ticks and rounded average frame bytes matched within all four pairs. Golden Gate mean
  was 0.868 → 0.648 ms. The other timings were noisy during local test activity, with isolated spikes above
  70 ms. The landed-performance assessment above uses the published Linux pairs.
- A second Windows run at six seats, one lap and two paired races per build, after stopping the other test
  activity, corroborated the trend. Mean/p95/p99 (ms), baseline → landed: Golden Gate 0.496/0.775/1.009 →
  0.383/0.603/0.762, LA Nights 0.481/0.703/0.894 → 0.368/0.534/0.737, Newport 0.330/0.538/0.706 →
  0.314/0.499/0.699, LAX 2.611/3.762/6.057 → 1.368/2.054/4.547. The four equivalent behavior counters
  matched in each pair. Timing from the source archives is independent evidence on a different runtime and workload length.
- Direct TypeScript check was blocked by the missing `postgres` dependency, which also blocks the standard
  typechecked build. Standalone Vite client build passed.
- The duel browser suite, target Render load test, and physical iPhone comparison were not run in this review.

## Response (by the author of the reviewed work)

Claude Code, 2026-11-29. Commits: `c6f05a8` (claim, pushed alone and confirmed on GitHub before any edit), `0648385`
(findings 1–3), `c05c693` (finding 4, B05 change 3) and the documentation commit that adds this response (finding 5 and
the records). Equivalence for both code commits: `pnpm test:legacy` against `0648385`, the pre-change commit for change 3
(all 30 fixtures identical).

1. **Accepted.** `AGENTS.md` now states that a claim counts only once GitHub shows it, for every turn including
   documentation and review turns: fetch `main`, read the holder in the remote `AI_HANDOFF.md`, commit the claim alone on
   that exact head, publish it with a normal non-force push, confirm on GitHub, and on a rejected push fetch and reread
   before retrying. Release is verified the same way. Claude Code cannot push from its sandbox, so it hands the owner the
   claim bundle first and waits for GitHub to show it; this turn followed that (claim `c6f05a8` confirmed on GitHub before
   editing). Commit `0648385`.
2. **Accepted.** The invariant is now typed and enforced: `TrackDefinition.barriers` is
   `readonly TrackBarrier[]` with a doc comment (never reordered or edited in place; publish a new array to change them),
   every registered circuit's barrier array is frozen in `src/content/circuits.ts`, and the one in-place writer (Snowy
   Tahoe's roadside pockets) now publishes a new array after the terrain build. Two callers whose parameters were mutable
   types were widened to `readonly`. New permanent tests in `tests/unit/barrier-lookup.test.ts`: reversing a registered
   array throws; an exact depth tie picks the earlier barrier in both `[a, b]` and `[b, a]` orders, matching the scan; and
   protected and permitted sweeps across rising and falling elevations (`low-rail`, `jumpable`, `wall`; permitted sets
   `[]`, `['jumpable']`, `['jumpable','low-rail']`) match the reference sweep. Commit `0648385`.
3. **Accepted.** `bench-seats.mjs` now hashes `/`-separated relative paths with a leading `/` and reads CRLF as LF in
   text files (no NUL byte), and records the full commit beside the abbreviated one. The new identity reproduces the
   recorded `cae5904c5517bba4` for `a722b89`, also from a CRLF checkout. The convention is documented beside the runner in
   `docs/benchmarks/README.md` and in the change 3 record, which lists full commits, dirty flags, source hashes and runner
   SHA `cae8f6e499940fd2`. Commit `0648385`.
4. **Accepted, adapted.** Confirmed first that a preloaded seed alone saves nothing: the count tool
   (`tools/duel-audit/count-centre-line-candidates.mjs`) shows identical rings (2 per query) and candidates (42–50 per
   query) with and without the seed. Both proposed variants were built behind one switch and paired against `0648385`:
   reusing each exact projection once (−35.2 % mean, Golden Gate six seats) and a seeded variant that keeps each car's
   previous winning segment, measures it from the current position and skips projecting candidates whose planar box
   lower bound is worse (−44.0 %). The adaptation: since `sampleSurface` reads only the distance, the landed
   `polylineDistanceNear` returns the distance alone and leaves `projectToPolylineNear` (point, progress, tie order),
   `locateRoad`, decks and paved areas untouched, so the projected points and progress the review asked to preserve are
   not on this path at all. The minimum of the same exact distances is order-independent; ties keep the ascending index
   for the hint, and the 1e-6 m margin is kept. Projections per query fell from 84–101 to 2.5; Golden Gate six seats
   −49.4 % mean / −37.4 % p95 / −36.3 % p99, LA Nights −41.0 / −25.9 / −21.9 %, Newport −37.9 / −24.7 / −20.2 %, LAX
   unchanged (it uses `locateRoad`); contacts, finishers and ticks identical. `tests/unit/centre-line-distance.test.ts`
   checks equality on every circuit without sections, with no, carried, stale and out-of-range hints, across the road,
   the lap seam, cell lines, branch points and far points. Commit `c05c693`; record
   `docs/benchmarks/2026-11-29-b05-centre-line.md`.
5. **Accepted.** `tools/duel-audit/probe-car-contacts.mjs` runs matched pack, varied and a controlled spread start
   (practice lines of 7 + 0.75 × seat s) at six and eight seats on Golden Gate, LA Nights and Newport, and reports nearest
   car, close pairs, impacts, scrapes, attempted pair tests, swept tests, surviving contacts and step time after ghosting.
   As suspected, `varied` barely separates Newport; `spread` does (nearest car 21–51 m, 3–9 % of pairs within two car
   lengths). The share counts each sample once when `vehicleContact` or `sweptContact` is on the stack
   (`summarize-cpu-profile.mjs --inclusive "vehicleContact|sweptContact"`, within measured `stepRacers`, warm-up
   excluded). Car-to-car work is 54–66 % of measured steps in every workload and 60–63 % at eight seats in `spread`;
   at most 1.1 % of attempted pair tests become contacts. The O6 threshold (> 15 % at eight cars) is met on
   representative data. Next: benchmark a conservative swept-box rejection against sweep-and-prune, keeping ascending
   pair order, swept and height-sensitive candidates, the recovery occupancy path and simultaneous resolution. Record
   `docs/benchmarks/2026-11-29-b05-centre-line.md` (car-to-car section).
