# Gate B: six seats on the live Render service (owner run, 2026-12-06)

Plan [§12 Gate B](../plans/pending/private-multiplayer-2.md) · backlog B33 ·
[runbook](../plans/pending/private-multiplayer-2-evidence/b33-gate-b-runbook.md).

**Verdict: neither circuit qualifies for six seats on the Free instance (0.15 CPU).** Newport Island fails `behindMs` and snapshot gaps
under the workload as specified, and lag only in its start-up minute. Golden Gate fails the same criteria, and by more, but its run did
not match the specification (see *Deviation*). Per the plan, this goes back to the owner as **Q10**: a paid instance,
or both circuits back to four seats. Both circuits are currently public at six seats (owner approval 2026-12-03,
before qualification).

## Run

- The owner ran it from a Windows PC with `artifacts\gateb.ps1`, the runbook as one script. Local clock
  20:59–22:08. No restart and no live players: `/stats` only ever showed the harness's rooms.
- Server `0a08cf2`, protocol 12, `maxSeatsByCircuit` 6 for `coastal-launch` and `golden-gate`. The harness ran
  from the same commit.
- Workload: `DUEL_AUDIT_MATRIX=coastal-launch:6+coastal-launch:4,golden-gate:6+coastal-launch:4`, 20 reps,
  3,600 ticks (one 60 s race per room), lateral lines, `pc-to-render` latency. 80 of 80 room runs finished.
- Raw data:
  - [`results/2026-12-06-gate-b-summary.jsonl`](results/2026-12-06-gate-b-summary.jsonl): one line per room run;
  - [`results/2026-12-06-gate-b-minutes.jsonl`](results/2026-12-06-gate-b-minutes.jsonl): baselines, per-minute
    `/stats` digest, `stepsLastHour`, and the deduplicated `duel-stall` events.

  The 12 MB per-frame client log stays on the owner's PC (`artifacts\gateb\`).

## Deviation (verified in the harness source)

[`profile-duel-rooms.mjs`](../../tools/duel-audit/profile-duel-rooms.mjs) takes the circuit of a run from its
**first** room only (`rooms[0][0]`). So the Golden Gate pair ran **Golden Gate 6 + Golden Gate 4**, not Golden Gate 6
plus a four-seat Newport room. `harness.log` and the summary's `circuit` field confirm this. The runbook
assumed per-room circuits; that was my error.

The Newport pair ran as specified: Newport 6 + Newport 4.

## Results against the criteria

| Criterion | Pass line | Newport pair (as specified) | Golden Gate pair (GG 6 + GG 4) |
| --- | --- | --- | --- |
| Process CPU over the run window | ≤ 60 ms/s | **48.6 ms/s, whole process, both pairs, 62 min: pass** | (same process figure) |
| CPU while racing (`serverCpuMsPerSecond`, per run) | (context) | median 61, max 81 ms/s | median 69, max 86 ms/s |
| `behindMs` | 0 | **fail**: 5 minutes with 49–111 ms; `stepsLastHour` 995 ms | **fail**: 5 minutes with 51–763 ms; `stepsLastHour` 900 ms |
| Event-loop lag excess p99, per minute | ≤ 10 ms | **fail as written**: 61.4 ms, only in the first race minute (start-up); otherwise ≤ 10 ms | **fail**: 90.0 and 80.8 ms |
| Snapshot gap > 250 ms | none outside start-up | **fail**: 6-seat 13/20 runs (worst 525 ms), 4-seat 11/20 (worst 701 ms) | **fail**: 6-seat 17/20 (worst 506 ms), 4-seat 13/20 (worst 495 ms) |
| Launch and line-lock spikes | measured and explained | explained below | explained below |

The idle baseline was 3.9 ms/s. One further minute had lag excess 11.8 ms while no rooms were open, between runs.

The gap failures are not start-up artefacts. Stall events are spread across the race: by race second, 4 in 0–5 s,
39 in 5–10 s, and 101 after 10 s.

For reference only (this path is not the B-server 150 ± 40 ms check): receive-gap p99 had a median of 69–72 ms per
room type and a worst case of 112–154 ms. The p50 was 48 ms, and ability round-trip p95 was 196 ms.

## Why: cgroup throttling, not computation

`/stats` `stallDiagnostics` captured 144 distinct stall events. The ring holds 16 events per minute, so this may
undercount. By kind: 66 step, 57 tick-gap, 11 enqueue, 10 frame.

- **Off-CPU time.** The median stall lasted 100 ms of wall time (max 505 ms), but the thread used only 1.1 ms of CPU
  (median; max 4.8 ms).
- **Throttled every time.** Every event fell in a cgroup window with at least half its periods throttled (median:
  all of them) under `cpu.max` 15000/100000.
- **GC is not the cause.** Large GC durations, up to 98 ms each in the worst Golden Gate event, are wall times
  stretched by the same throttling.

This matches the B33.4 matched replay: bursts above the 0.15-CPU quota are parked by the kernel, and the room
misses ticks and frames. Contact rules v2 reduced the pack-phase burst (the 5–10 s cluster) but not enough.

Of 196 gap intervals, 152 coincided with a gap in the paired room. That fits a process-wide stall. The other 44 did
not coincide, so part of the gap count is path- or client-side (the PC's own link). Excluding them would not change
any verdict.

## Owner decision (Q10)

**Decided 2026-12-06: four seats.** `DUEL_MAX_SEATS` was removed on Render; public `/health` then showed `maxSeats` 4
and four seats on all seven circuits (revision `d7f81f5`). The options were:

1. **Paid instance.** More CPU removes the throttling that causes every failure. Re-run Gate B on it, with the
   harness fixed.
2. **Four seats.** Return Newport Island and Golden Gate to four seats. On Free, six-seat races currently show
   250–700 ms snapshot gaps in most races, seen as jumps.

## Follow-ups (not done this turn)

- B33.5 verified the matrix correction. [Local unit and mixed-circuit race evidence](#b335-room-audit-circuit-verification--2026-12-11).
- Have `gateb.ps1` ignore known-harmless stderr lines. The SDK's `onMessage() not registered for type 'seat'`
  appeared 400 times; it caused no stop.

## B33.5 room-audit circuit verification — 2026-12-11

[`31e9b24`](https://github.com/Albert-Gil/RoadsterRace/commit/31e9b24) passes each parsed room's circuit to the room create/join options and uses the same circuit to generate that room's driving lines. The three parser tests passed, including the original six-seat Golden Gate plus four-seat Newport configuration. The live-server check used two seats per room, the minimum for a race.

Ran one local repetition of `DUEL_AUDIT_MATRIX=golden-gate:2+coastal-launch:2` with `DUEL_AUDIT_TICKS=120` using `node --experimental-transform-types tools/duel-audit/profile-duel-rooms.mjs` on [`aa6c4e7`](https://github.com/Albert-Gil/RoadsterRace/commit/aa6c4e7). The built server reported contract `10836fc1f810b7da1857d4e1b5199124`, protocol 12, physics 22 and compiler 21. Radio was off and Cup was in memory.

| Circuit (version) | Seats racing | Client frames per seat | Last client tick per seat | Server steps |
| --- | ---: | ---: | ---: | ---: |
| Golden Gate (`golden-gate` v8) | 2 | 40 / 40 | 120 / 120 | 122 |
| Newport Island (`coastal-launch` v8) | 2 | 40 / 40 | 120 / 120 | 122 |

The clients received race frames for both distinct room IDs over the same 1.884 s interval. One server `/stats` sample showed one room and two seats per circuit, with 122 Golden Gate steps and 119 Newport steps already recorded. After both rooms closed, `/stats` showed zero open rooms and 122 steps per circuit. B33.5 is verified. The historical Gate B qualification above retains its original result.
