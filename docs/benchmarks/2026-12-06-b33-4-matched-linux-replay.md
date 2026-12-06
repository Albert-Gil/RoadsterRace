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

Pending: filled in from the committed JSONL after the runs.
