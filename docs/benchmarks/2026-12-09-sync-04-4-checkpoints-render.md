# SYNC-04.4: the OI-8 four-seat pairs with every seat receiving owner checkpoints (owner run, 2026-12-09)

[Plan row](../plans/pending/online-prediction-refresh.md) · baseline [OI-8, 2026-12-08](2026-12-08-oi8-four-seat-pairs-render.md)
(same pairs, reps and method, before owner checkpoints existed).

**Outcome:** owner prediction's checkpoints (every 3rd frame, `OWN_CHECKPOINT_FRAMES` 3) double each seat's download and
add little or no server CPU. The overload of heavy pairs on the Free instance is unchanged: it was there before
checkpoints and it is still there.

- **Data:** race download per seat about 47 → 97–101 kbps (as measured locally on 2026-12-08: 47 → 96).
- **CPU:** Newport + Newport +5 ms/s (52 → 57 ms/s median while racing), Grand Canyon + Golden Gate +4 (89 → 93), San
  Diego Fleet + San Diego Fleet unchanged (119 → 118). Whole 38-minute window 65.8 → 67.6 ms/s. These differences are
  within the spread between two runs on a shared Free instance.
- **Smoothness:** the same share of races had a gap over 250 ms (14/16, 16/16, 16/16), and San Diego Fleet still fell
  behind (up to 1.6 s in a minute; 3.6 s on 2026-12-08).

## Run

- Owner, Windows PC, `artifacts\sync044.ps1`, local clock 09:44–10:30; idle baseline 3.4 ms/s (3.6 on 2026-12-08).
- Server `cf6b55a`, protocol 12, `maxSeats` 4; race tool from main `cf6b55a` (no `src`/`server` difference). Every
  simulated client sent `ownCheckpoint` (the default since 2026-12-08).
- `DUEL_AUDIT_MATRIX=coastal-launch:4+coastal-launch:4,canyon-south-rim:4+golden-gate:4,san-diego-fleet:4+san-diego-fleet:4`,
  8 reps, 3,600 ticks, lateral lines, `pc-to-render`. 48 of 48 room runs finished; no restart, no live players, no
  harness errors (only the SDK's harmless "onMessage() not registered for type 'seat'" notices).
- Raw data: [`results/2026-12-09-sync-04-4-checkpoints-summary.jsonl`](results/2026-12-09-sync-04-4-checkpoints-summary.jsonl);
  [`results/2026-12-09-sync-04-4-checkpoints-minutes.jsonl`](results/2026-12-09-sync-04-4-checkpoints-minutes.jsonl)
  (baselines, per-minute digest, `stepsLastHour`, deduplicated `duel-stall` events trimmed to timing and throttling). The 6 MB client log stayed in
  `artifacts\sync044\` on the owner's PC.

## Results (OI-8 → SYNC-04.4, computed the same way from both runs)

| Pair (sum of weights) | CPU while racing, median / max (ms/s) | Race download per seat (kbps) | `behindMs` minutes (worst) | Runs with a gap > 250 ms (worst) | Receive-gap p99, median / max (ms) | Ability RTT p95, median (ms) |
| --- | --- | --- | --- | --- | --- | --- |
| Newport + Newport (2.0) | 52 / 66 → 57 / 72 | 47 → 97 | 0 → 1 (109 ms) | 14 → 14 / 16 (569 → 434 ms) | 76 / 272 → 79 / 193 | 198 → 206 |
| Grand Canyon + Golden Gate (6.4) | 89 / 109 → 93 / 108 | 47 → 100 | 4 (1,118 ms) → 0 | 16 → 16 / 16 (705 → 556 ms) | 104 / 262 → 133 / 203 | 206 → 220 |
| San Diego Fleet + San Diego Fleet (9.2) | 119 / 128 → 118 / 125 | 47 → 101 | 8 (3,589 ms) → 6 (1,607 ms) | 16 → 16 / 16 (901 → 914 ms) | 309 / 411 → 308 / 403 | 526 → 510 |

- CPU while racing is the harness's per-room `serverCpuMsPerSecond`. `behindMs` minutes count per-minute `/stats`
  samples above 0. `stepsLastHour` at the end: San Diego Fleet 39,500 ms (44,456 on 2026-12-08), Golden Gate 1,523,
  Grand Canyon 962, Newport 109.
- 322 stall events (304 on 2026-12-08): San Diego Fleet 216, Grand Canyon 39, Newport 34, Golden Gate 33; median 100 ms
  of wall time (1.4 ms of thread CPU), max 513 ms; all 322 fell in throttled windows (301 of 304 before), so the stalls are
  still the 0.15-CPU quota parking the process, not slow code. Event-loop lag excess p99 was above 10 ms in 9 minutes (12 before), up to 777 ms.

## What this means

- **SYNC-04.4 passes on cost:** keeping checkpoints on for every seat (owner decision 2026-12-08) does not measurably
  change server CPU. The cost is bandwidth, about 50 kbps more per racing seat (about 22 MB per seat-hour).
- **OI-8 is unchanged:** San Diego Fleet pairs still overload the 0.15-CPU Free instance, as before. The owner's
  2026-12-08 decision (keep `DUEL_CAPACITY` 9.2 and `DUEL_MAX_ROOMS` 2) stands; the options remain a lower capacity,
  one room at a time, or a paid instance.
- **Six seats:** this run gives no reason to raise seats. Four-seat heavy pairs already exceed the Free CPU budget;
  six seats need more CPU, not less (Gate B, 2026-12-06).
