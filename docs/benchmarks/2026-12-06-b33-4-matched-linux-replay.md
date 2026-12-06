# B33.4 · Matched Linux replay, capped vs uncapped (2026-12-06)

Review [2026-12-06 finding 2](../reviews/2026-12-06-claude-review-5d053c7-694b7eb.md). The earlier Render replays
used different client hosts and networks, so their gap sizes could not be compared. This replay holds everything
fixed except the server's CPU quota.

## Protocol (written and committed before the measured runs)

- **Host:** one Linux cloud VM, 2 vCPU (Intel Xeon @ 2.30 GHz), cgroup v1. Server and clients on the same host,
  loopback network.
- **Isolation:** the room server (`dist-server/index.js`, built from this commit) runs alone in cgroup
  `cpu/rr-replay`, pinned to CPU 0 (`taskset`). The four SDK clients (`tools/duel-audit/profile-duel-rooms.mjs`) run
  outside the group, pinned to CPU 1.
- **Arms:** capped = `cpu.cfs_quota_us 15000 / cpu.cfs_period_us 100000` (0.15 CPU, the Render `cpu.max`);
  uncapped = quota `-1`. Calibration on this host: a spin loop under the cap measured 150.8 CPU ms/s (31 of 33
  periods throttled); uncapped 934.4.
- **Workload:** Grand Canyon (`canyon-south-rim`), four seats, the dense practice strokes
  (`createPracticeSamples(track, 7 + seat × 0.15)`), Hop/Thrust presses every 210 ticks per seat, 3,300 ticks
  (55 s, about one lap). Fresh server process per run.
- **Order:** three repetitions, alternating which arm runs first (C,U / U,C / C,U).
- **Metrics per run:** discarded clock (race wall time beyond ticks/60 between a client's first and last snapshot;
  minimum over clients), largest shared snapshot gap (per tick, the smallest arrival gap across all four clients),
  server CPU ms/s from `cpuacct.usage` over the client run, throttled-period share from `cpu.stat`, logged
  `duel-steps` behind time and `duel-stall` records. One extra capped run under `--cpu-prof`, not counted.
- **Pass thresholds (both arms, every run):** discarded clock ≤ 100 ms per race and shared snapshot gap ≤ 150 ms.
  The capped arm passing means the 0.15-CPU quota alone does not explain the Render stalls; failing only capped means
  the quota is sufficient to cause them on this workload.
- **Runner:** `node tools/duel-audit/bench-cgroup-replay.mjs --reps 3 --ticks 3300 --out docs/benchmarks/results/2026-12-06-b33-4-cgroup-replay.jsonl`.

## Results

Build `d3c240a` (protocol 11). [Raw runs](results/2026-12-06-b33-4-cgroup-replay.jsonl); the uncounted profiled pair is
[here](results/2026-12-06-b33-4-cgroup-replay-profiled.jsonl).

| Run | Discarded clock | Largest shared gap | Receive gap p99 | Server CPU | Throttled periods | Step stalls ≥ 50 ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| capped r0 | 10.3 ms | 131.5 ms (tick 2532) | 88.9 ms | 63.4 ms/s | 18.5 % | 1 (tick 2532) |
| uncapped r0 | −3.8 ms | 76.1 ms | 64.9 ms | 50.5 ms/s | — | 0 |
| uncapped r1 | −3.0 ms | 67.7 ms | 65.0 ms | 49.4 ms/s | — | 0 |
| capped r1 | −3.8 ms | 99.6 ms | 77.8 ms | 55.7 ms/s | 16.7 % | 1 (tick 1130) |
| capped r2 | 6.0 ms | 141.3 ms (tick 2136) | 84.5 ms | 59.4 ms/s | 17.2 % | 1 (tick 2521) |
| uncapped r2 | 0.6 ms | 68.1 ms | 65.2 ms | 50.2 ms/s | — | 0 |

Negative discarded values are clock noise between client and server timestamps (under 8 ms). CPU is the server
process (main thread and line worker) over the whole client run, including drawing and staging.

**Verdict against the registered thresholds: all six runs pass** (discarded ≤ 100 ms, shared gap ≤ 150 ms). [V]

**What the quota changes.** Only capped runs show shared gaps above 99 ms and step stalls. Each stall has the Render
signature: the profiled capped run's stall at tick 2532 took **68.2 ms of wall time with 0.31 ms of thread CPU**, so
the room was descheduled, not computing. Uncapped runs never exceeded 76 ms. [V] On this host the quota alone produces
the stall shape but not the Render size (283–390 ms). [V for this host; the Render comparison is across hosts.]

**Mechanism (supported, not yet proven) [S].** Average race CPU is far under the quota: the profiled run spent about
0.5 s inclusive in `stepRace` over 55 s (≈ 9 ms/s). CFS throttles a whole period once 15 ms is used in it, so any
burst above 15 ms within 100 ms (a major GC, a catch-up of several steps) stops the process for the rest of that
period. The main thread spent 1.14 s in GC during the profiled run. Render's room uses roughly 1.3–2.8× this host's CPU
for the same workload (81–140 ms/s reported), which leaves less headroom in each period and lengthens throttling.
Next check: `--trace-gc` timestamps against `duel-stall` records on the capped arm.

**Cold start found.** Both the main thread and the line worker evaluate `src/content/circuits` at start-up, which
builds every circuit's terrain: about 5.7 s of main-thread CPU (Tahoe and Yosemite terrain alone 5.6 s of
`projectToPolyline`) and 5.0 s in the worker. At 0.15 CPU that is over a minute of wall time after a deploy (10.7 s ÷ 0.15 ≈ 71 s), and it explains
the 13.4 s first validation seen on Render. [V profile] This turn starts the worker at boot (review finding 1) so the
cost leaves the drawing deadline; loading only the needed circuit in the worker would remove most of it.

## Not covered

One host and one network path (loopback); no Render-hardware arm; four seats only, so six-seat Canyon qualification is
still open; physical devices not involved.
