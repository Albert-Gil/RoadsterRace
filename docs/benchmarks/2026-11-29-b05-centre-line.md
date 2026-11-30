# B05 change 3, 2026-11-29: distance-only centre-line query for the surface; car-to-car workload before O6

Plan [`private-multiplayer-2.md`](../plans/pending/private-multiplayer-2.md) §9 O1/O6 and B05; previous steps
[`2026-11-29-b05-branch.md`](2026-11-29-b05-branch.md), [`2026-11-29-b05-barriers.md`](2026-11-29-b05-barriers.md);
review [`2026-11-29-codex-b05-barriers.md`](../reviews/2026-11-29-codex-b05-barriers.md) findings 4–5.

Machine: cloud sandbox, Intel Xeon @ 2.30 GHz, 2 vCPU, 7.8 GiB, Linux 6.18, Node 22.23.5. Workload for every timing
row: `bench-seats.mjs --circuits golden-gate,la-nights,coastal-launch,lax --seats 4,6,8 --start pack --laps 3 --reps 3
--base <baseline tree>`, both builds alternating in one process. Golden Gate, LA Nights and Newport Island are the
six-seat candidates; LAX (whose surface uses `locateRoad`, untouched) is the stress control.

## Source and runner identity (from each result file's header)

Source hashes use the portable convention (`/`-separated relative paths, CRLF read as LF; see `bench-seats.mjs`).
Runner `bench-seats.mjs` SHA-256 (first 16): `cae8f6e499940fd2` in all three files.

| Build | Commit (full) | Dirty `src/` | `src/` SHA-256 (16) | Result file |
| --- | --- | --- | --- | --- |
| Baseline (B05 changes 1–2) | `0648385ec52697802373a150bbb7005a09bd2205` | no | `bac18c858545d4d7` | all three |
| Candidate: reuse | `0648385` + `patches/2026-11-29-b05-centre-candidates.patch` with `DISTANCE_MODE = 'reuse'` | yes | `a1b772165288e9ce` | `results/2026-11-29-b05-centre-reuse.jsonl` |
| Candidate: seeded | `0648385` + the same patch as written (`'seeded'`) | yes | `dd7d100a7d909232` | `results/2026-11-29-b05-centre-seeded.jsonl` |
| **Landed: seeded** | **`c05c693ee5ff91361fc624c51764221a7de83cbe`** (switch removed) | no | `2b272596638b5995` | `results/2026-11-29-b05-centre-after.jsonl` |

## What changed

`sampleSurface` needs only the distance to the centre line, but called `projectToPolylineNear`: its ring search
(`nearbySegments`) projects every candidate to know when to stop, then the candidates were sorted and projected again to
build a point and progress the surface never read. `polylineDistanceNear` (`src/core/nearest.ts`) visits the same rings
and candidates and returns the minimum of the same exact distances (order-independent), projecting each candidate at
most once. With a per-car hint (`RaceSimulation.surfaceHint`) it starts from that car's previous winning segment,
measured from the **current** position on the same polyline, and skips projecting a candidate whose planar box is
farther than the best so far (box distance never exceeds segment distance; 1e-6 m margin). The seed cannot stop the
search earlier — as the review's 1,750-query probe found for a preloaded `best`, a segment closer than the ring radius
lies in a cell that ring has visited — so the gain is in projections skipped, not rings. `projectToPolylineNear`,
`locateRoad`, decks and paved areas are unchanged.

## Candidate counts (six seats, every tick of a pack race; `tools/duel-audit/count-centre-line-candidates.mjs`)

| Circuit | Queries | Rings per query | Candidates per query | Projections per query: original / reuse / seeded | Distance mismatches |
| --- | --- | --- | --- | --- | --- |
| Golden Gate | 10,022 | 2 | 50.37 | 100.73 / 50.37 / **2.46** | 0 |
| LA Nights | 14,085 | 2 | 46.25 | 92.49 / 46.25 / **2.45** | 0 |
| Newport Island | 7,239 | 2 | 41.95 | 83.90 / 41.95 / **2.56** | 0 |

Rings and candidates are identical with and without the seed on every query (checked by the tool). Raw:
`results/2026-11-29-b05-centre-counts.jsonl`.

## Candidates (change in mean / p95 / p99 against the baseline in the same process)

| Circuit, seats | Reuse | Seeded |
| --- | --- | --- |
| Golden Gate 4 / 6 / 8 | −40.6 / −35.2 / −29.7 % mean | **−49.6 / −44.0 / −38.3 % mean** |
| Golden Gate 6 (p95 / p99) | −24.7 / −23.6 % | **−31.3 / −30.6 %** |
| LA Nights 6 | −36.1 / −24.6 / −21.7 % | **−40.8 / −26.8 / −23.1 %** |
| Newport Island 6 | −34.9 / −20.1 / −15.4 % | **−46.5 / −33.6 / −27.2 %** |
| LAX 6 (control) | −0.3 / −0.9 / −2.4 % | +0.7 / −0.4 / −6.3 % |

Seeded wins on every six-seat candidate and was landed.

## Landed revision `c05c693` against `0648385` (ms per tick, mean / p95 / p99)

| Circuit, seats | Before | After | Change | Contacts, finishers, ticks |
| --- | --- | --- | --- | --- |
| Golden Gate 4 | 0.253 / 0.454 / 0.601 | 0.119 / 0.166 / 0.446 | −53.0 / −63.4 / −25.8 % | identical |
| **Golden Gate 6** | 0.462 / 0.787 / 0.952 | 0.234 / 0.493 / 0.606 | **−49.4 / −37.4 / −36.3 %** | identical |
| Golden Gate 8 | 0.706 / 1.049 / 1.211 | 0.387 / 0.683 / 0.756 | −45.2 / −34.9 / −37.6 % | identical |
| LA Nights 4 | 0.236 / 0.439 / 0.572 | 0.122 / 0.176 / 0.426 | −48.3 / −59.9 / −25.5 % | identical |
| **LA Nights 6** | 0.451 / 0.756 / 0.882 | 0.266 / 0.560 / 0.689 | **−41.0 / −25.9 / −21.9 %** | identical |
| LA Nights 8 | 0.722 / 1.043 / 1.238 | 0.471 / 0.796 / 0.924 | −34.8 / −23.7 / −25.4 % | identical |
| Newport Island 4 | 0.247 / 0.509 / 0.628 | 0.138 / 0.198 / 0.509 | −44.1 / −61.1 / −18.9 % | identical |
| **Newport Island 6** | 0.422 / 0.736 / 0.841 | 0.262 / 0.554 / 0.671 | **−37.9 / −24.7 / −20.2 %** | identical |
| Newport Island 8 | 0.601 / 0.949 / 1.131 | 0.388 / 0.717 / 0.815 | −35.4 / −24.4 / −27.9 % | identical |
| LAX 4 / 6 / 8 (control) | 0.931 / 1.560 / 2.190 mean | 0.938 / 1.545 / 2.118 mean | +0.8 / −1.0 / −3.3 % mean | identical |

This run's baseline is slower than the previous record's on the same machine (e.g. Golden Gate six seats 0.462 vs
0.444 ms): compare within a pair.

## Equivalence

- `pnpm test:legacy`: all 30 handling fixtures match `0648385` (the pre-change commit).
- `tests/unit/centre-line-distance.test.ts`: on every circuit without sections, `polylineDistanceNear` equals
  `projectToPolylineNear(...).distance` (and the full scan's on a subset) with no hint, a carried hint (as a moving or
  recovering car would carry), a stale hint and an out-of-range hint, for points across and beyond the road, the lap
  seam, 16 m cell lines, jump/Hop branch points and far points.
- `tests/unit/branch-distance.test.ts` (B05 change 1) still passes on the new distance.
- Contacts, finishers and ticks are identical in every benchmark row.

## Car-to-car workload before O6 (`tools/duel-audit/probe-car-contacts.mjs`, on `c05c693`)

Starts: `pack` (all cars on one practice line, four-abreast grid), `varied` (the benchmark's lines of 7 + 0.15 × seat s),
and a controlled `spread` (lines of 7 + 0.75 × seat s; the pace gap grows each lap). After the five-second ghost:

| Circuit | Seats | Start | Mean nearest other car (m) | Pairs within 2 car lengths | Impacts / scrapes | Car-to-car share of measured steps |
| --- | --- | --- | --- | --- | --- | --- |
| Golden Gate | 6 / 8 | pack | 9.7 / 8.2 | 37.2 / 30.1 % | 78/52, 96/77 | 52.3 / 61.3 % |
| Golden Gate | 6 / 8 | varied | 15.2 / 15.5 | 18.9 / 12.4 % | 50/38, 59/54 | 55.0 / 63.0 % |
| Golden Gate | 6 / 8 | spread | **38.4 / 30.2** | **4.2 / 4.9 %** | 4/11, 25/26 | **55.8 / 62.2 %** |
| LA Nights | 6 / 8 | pack | 11.8 / 8.7 | 24.6 / 26.1 % | 46/38, 171/101 | 58.1 / 60.0 % |
| LA Nights | 6 / 8 | varied | 24.2 / 17.6 | 14.3 / 13.0 % | 41/32, 74/53 | 53.8 / 58.5 % |
| LA Nights | 6 / 8 | spread | **51.2 / 34.6** | **3.3 / 4.5 %** | 5/9, 28/28 | **54.8 / 60.3 %** |
| Newport Island | 6 / 8 | pack | 7.9 / 12.5 | 37.0 / 27.9 % | 65/40, 71/55 | 60.2 / 66.1 % |
| Newport Island | 6 / 8 | varied | 9.5 / 8.0 | 31.9 / 28.7 % | 52/45, 102/121 | 59.3 / 61.9 % |
| Newport Island | 6 / 8 | spread | **26.5 / 21.5** | **7.5 / 9.3 %** | 30/7, 46/29 | **53.9 / 62.8 %** |

The car-to-car share counts a sample once when `vehicleContact` or `sweptContact` is on the stack
(`summarize-cpu-profile.mjs --within stepRacers --without warmUp --inclusive "vehicleContact|sweptContact"`); the swept
test alone is 26–33 %. Raw: `results/2026-11-29-o6-car-contact-probe.jsonl`, `…-profile.jsonl`.

Pair counts over the whole race — **estimates**, superseded by the solver's own counters in
[`2026-11-30-o6-car-pairs.md`](2026-11-30-o6-car-pairs.md) (review 2026-11-30, finding 1: attempts were computed before each
tick from start-of-substep state and overcount by up to 96 per race; contacts came from `markContact`, which an airborne
barrier impact also calls, so that numerator is workload-specific). Same probe, rerun with counters; the distances, impacts and scrapes above
reproduced exactly, so the counters do not change the race). Attempted = enabled pairs × 4 contact passes per substep
after ghosting; swept tests = enabled pairs on pass 0; contacts = resolved pair contacts (`markContact` calls ÷ 2), with
their share of attempted tests. The car-to-car cost per tick is a profile-based estimate: the profiled share × the
unprofiled mean step from this run. Pair counts say how often pairs touch, not how CPU splits between rejected and
accepted pairs.

| Circuit | Seats | Start | Attempted pair tests per tick | Swept tests per tick | Contacts (of attempted) | Mean step (ms) | Car-to-car (ms per tick, est.) |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Golden Gate | 6 | pack | 108 | 27 | 2,696 (0.52 %) | 0.233 | 0.122 |
| Golden Gate | 8 | pack | 201 | 50 | 5,560 (0.57 %) | 0.416 | 0.255 |
| Golden Gate | 6 | varied | 103 | 26 | 2,553 (0.48 %) | 0.221 | 0.122 |
| Golden Gate | 8 | varied | 187 | 47 | 4,083 (0.4 %) | 0.372 | 0.234 |
| Golden Gate | 6 | spread | 87 | 22 | 557 (0.1 %) | 0.182 | 0.102 |
| Golden Gate | 8 | spread | 165 | 41 | 1,824 (0.16 %) | 0.313 | 0.195 |
| LA Nights | 6 | pack | 110 | 28 | 3,755 (0.49 %) | 0.228 | 0.132 |
| LA Nights | 8 | pack | 206 | 51 | 10,842 (0.76 %) | 0.389 | 0.233 |
| LA Nights | 6 | varied | 105 | 26 | 2,839 (0.36 %) | 0.213 | 0.115 |
| LA Nights | 8 | varied | 191 | 48 | 6,736 (0.45 %) | 0.360 | 0.211 |
| LA Nights | 6 | spread | 89 | 22 | 1,789 (0.21 %) | 0.185 | 0.101 |
| LA Nights | 8 | spread | 167 | 42 | 2,334 (0.14 %) | 0.314 | 0.189 |
| Newport Island | 6 | pack | 104 | 26 | 3,959 (1.12 %) | 0.200 | 0.120 |
| Newport Island | 8 | pack | 186 | 46 | 5,966 (0.9 %) | 0.332 | 0.219 |
| Newport Island | 6 | varied | 105 | 26 | 3,020 (0.8 %) | 0.196 | 0.116 |
| Newport Island | 8 | varied | 194 | 48 | 6,301 (0.88 %) | 0.336 | 0.208 |
| Newport Island | 6 | spread | 86 | 22 | 448 (0.11 %) | 0.160 | 0.086 |
| Newport Island | 8 | spread | 162 | 41 | 1,623 (0.2 %) | 0.279 | 0.175 |

At most 1.1 % of attempted pair tests become contacts; in `spread` at eight seats, 0.14–0.20 %. Nearly all of the
0.17–0.26 ms per tick spent on car pairs at eight seats goes to rejecting pairs that do not touch.

Findings: `varied` barely separates the pack on Newport and only partly elsewhere; the controlled `spread` does
(nearest car 21–51 m, 3–9 % of pairs close). Yet car-to-car work stays 54–63 % of measured steps in `spread`: the
all-pairs loop copies both bodies and runs the swept test for every enabled pair on the first pass, whether or not the
cars are near. With changes 1–3 removing most track-query work, **the plan's O6 trigger (> 15 % at eight cars) is met
on representative, spread-out data (60.3–62.8 % at eight seats; 52.3–66.1 % across all recorded workloads)**. The
`ofRace` column in the profile JSONL is meaningless for this probe (its wrapper is `contactRace`; the summarizer now
reports null there, or takes `--wrapper`); use `ofKept`.

## Next B05 step (O6, now justified)

Benchmark a conservative swept-box rejection (skip a pair when the two cars' swept boxes from `before` to the current
position, each expanded by half a car length plus a margin, do not overlap, before copying bodies or running the swept
test) against sweep-and-prune, preserving ascending pair order, the swept and height-sensitive candidates, the recovery
occupancy path and simultaneous resolution before progress; same equivalence and legacy checks.
