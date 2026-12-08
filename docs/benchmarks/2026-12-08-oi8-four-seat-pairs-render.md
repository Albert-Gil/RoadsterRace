# OI-8: two four-seat rooms at once on the live Render service (owner run, 2026-12-08)

[OI-8](../OPEN_ISSUES.md) · Q11 (2026-12-02: keep `DUEL_CAPACITY` 9.2 and watch `behindMs`) · method as
[Gate B](2026-12-06-gate-b-six-seat-render.md).

**Outcome:** heavy four-seat pairs, which the default capacity admits, overload the Free instance:

- **San Diego Fleet + San Diego Fleet** (weight 9.2, the largest pair admitted): fell up to 3.6 s behind per minute,
  with gaps up to 0.9 s in every race.
- **Grand Canyon + Golden Gate** (6.4): fell up to 0.7 s behind.
- **Newport + Newport** (2): used about half the CPU, but still showed gaps of 250–570 ms in most races. The cause
  is not established.

**Owner decision (2026-12-08): keep the current limits** (`DUEL_CAPACITY` 9.2, `DUEL_MAX_ROOMS` 2). Results
recorded only.

## Run

- Owner, Windows PC, `artifacts\fourseat.ps1`, local clock 12:49–13:34; idle baseline 3.6 ms/s. The script and its
  data stayed on the owner's PC; the 6 MB per-frame client log is in `artifacts\fourseat\`.
- Server `d7f81f5`, protocol 12, `maxSeats` 4. The race tool ran from main `31e9b24`, which has per-room circuits.
  The script checked there was no `src`/`server` difference from the deployed revision.
- `DUEL_AUDIT_MATRIX=coastal-launch:4+coastal-launch:4,canyon-south-rim:4+golden-gate:4,san-diego-fleet:4+san-diego-fleet:4`,
  8 reps, 3,600 ticks (one 60 s race per room), lateral lines, `pc-to-render`. 48 of 48 room runs finished; no
  restart and no live players.
- Raw data:
  - [`results/2026-12-08-oi8-four-seat-pairs-summary.jsonl`](results/2026-12-08-oi8-four-seat-pairs-summary.jsonl);
  - [`results/2026-12-08-oi8-four-seat-pairs-minutes.jsonl`](results/2026-12-08-oi8-four-seat-pairs-minutes.jsonl):
    baselines, per-minute digest, `stepsLastHour`, and the deduplicated `duel-stall` events.

## Results (Gate B criteria used as the yardstick)

| Pair (sum of weights) | CPU while racing, median / max | `behindMs` | Runs with a gap > 250 ms (worst) | Receive-gap p99, median / max | Ability RTT p95 (median) |
| --- | --- | --- | --- | --- | --- |
| Newport + Newport (2.0) | 52 / 66 ms/s | `stepsLastHour` 442 ms; no minute sample above 0 | 14 / 16 (569 ms) | 76 / 272 ms | 198 ms |
| Grand Canyon + Golden Gate (6.4) | 89 / 109 ms/s | 5 minutes, 36–717 ms; `stepsLastHour` 3,571 (GG) + 2,161 (Canyon) ms | 16 / 16 (705 ms) | 105 / 262 ms | 205 ms |
| San Diego Fleet + San Diego Fleet (9.2) | 119 / 128 ms/s | 8 minutes, 51–3,589 ms; `stepsLastHour` 44,456 ms | 16 / 16 (901 ms) | 309 / 411 ms | 526 ms |

Further figures:

- Whole window: 65.9 ms/s over 38 min; per-minute median 55.9, max 127.6 ms/s. The pass line is 60 ms/s (0.10
  planning quota). The service's cgroup is 0.15 CPU.
- Event-loop lag excess p99 was above 10 ms in 12 minutes, up to 487 ms, all of them during or just after San Diego or
  Canyon + Golden Gate races.

## Cause

304 distinct stall events were captured; the ring holds 16 per minute, so this may undercount. By circuit:
San Diego Fleet 202, Grand Canyon 46, Golden Gate 37, Newport 19.

- **Off-CPU time.** The median stall lasted 96 ms of wall time (max 795 ms), with 0.7 ms of thread CPU (median).
- **Throttled.** 301 of 304 events fell in throttled windows (median: every period throttled).

As at Gate B, the stalls are the 0.15-CPU quota parking the process, not slow code. The San Diego pair needs about
120 ms/s while racing, close to the 150 ms/s cap, so it is throttled continuously.

**Newport + Newport:** most of its gap intervals were shared by every seat (156 of 225) and by the paired room
(200 of 225). But there were few Newport stall events, and CPU was 52 ms/s. Those gaps fit a process-wide pause
on either side: the server, or the single Node process on the owner's PC that drives all eight clients and shares
one home link. This run cannot tell them apart. A one-room four-seat run from the same PC would give the client-side
baseline.

## What this means for OI-8 and Q11

- **San Diego Fleet + San Diego Fleet** stutters badly on Free.
  - It is admitted because `DUEL_CAPACITY` 9.2 = 2 × San Diego Fleet's weight.
  - Q11's watch signal (`behindMs`) fired heavily.
  - The weight model holds up: the heavier pair needed more CPU. The budget sits above what Free sustains.
- **Grand Canyon + Golden Gate** misses `behindMs` and the gap criterion.
- **Options not taken (owner kept current limits, 2026-12-08):**
  - `DUEL_CAPACITY=2.7`: light pairs only.
  - `DUEL_MAX_ROOMS=1`: one room at a time.
  - A paid instance.

  All three are dashboard settings; no code change is needed.
