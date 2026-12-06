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

**Mechanism (supported, not yet proven) [S] — superseded: the follow-up below found no GC before the stalls.** Average race CPU is far under the quota: the profiled run spent about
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

## Follow-up (same day): line worker, GC trace, six seats

### Line worker loads only its circuit

`1fdf962`. The worker used to import the whole circuit registry, building every circuit's terrain before its first
line. It now loads one track module per circuit on demand. Cold first validation of a 721-point Canyon line, fresh
worker each time, same host [V]:

| Build | Uncapped | 0.15-CPU cap |
| --- | ---: | ---: |
| before (`7a14540`) | 1,106 / 1,059 / 1,183 ms | 10,096 / 9,995 / 10,506 ms |
| after (`1fdf962`) | 138 / 163 / 182 ms | 1,704 / 1,703 / 1,807 ms |

The 10 s capped cold start matches the ~13.4 s first validation seen on Render. Procedure: [`cold-line-worker.mjs`](../../tools/duel-audit/cold-line-worker.mjs), fresh worker per attempt, run in
the replay cgroup for the capped figure; [per-attempt timings](results/2026-12-06-b33-4-cold-line-worker.jsonl). The main thread still imports every
circuit at boot (outside any room); that is unchanged.

### GC against stalls (four seats, after `1fdf962`)

Diagnostic runs, `--trace-gc`, same protocol (3 per arm, alternating). [Raw](results/2026-12-06-b33-4-gc-trace.jsonl).
All six again pass the thresholds: discarded −4.3–15.1 ms; shared gap capped 98–135 ms, uncapped 67–69 ms.

- Both arms ran the same number of main-thread collections (420–421 per run). Under the cap their logged pause times
  rise (p99 86–89 ms vs 4–5 ms; total 0.8–2.6 s vs 0.16–0.18 s) because `--trace-gc` reports wall time, which includes
  time the throttled process spent descheduled. Logged GC pauses under a quota are therefore not CPU cost. [V]
- The only logged step stall ≥ 50 ms (capped r2, tick 1124, 56.6 ms wall, 0.32 ms thread CPU) had no main-isolate
  collection recorded in the 100 ms before it. [V] This does not support the GC mechanism proposed above for that
  stall. It does not exclude worker or off-thread collection, and stall logs are rate-limited, so it is not proof
  that GC never contributes (Codex review 2026-12-06 finding 2).

### Six seats on Grand Canyon (local preflight, not Gate B)

Same protocol with six seats. [Raw](results/2026-12-06-b33-4-six-seat.jsonl).

| Arm | Discarded | Largest shared gap | Server CPU | Throttled periods | Stall |
| --- | ---: | ---: | ---: | ---: | --- |
| capped r0 / r1 / r2 | −3.2 / −7.3 / 9.0 ms | **200.9 / 195.5 / 199.3 ms** (tick ~303–309) | 54.4–55.7 ms/s | 11–12 % | step at tick 301: 76–81 ms wall, 3.6–3.8 ms CPU; then a 195–200 ms tick gap |
| uncapped r0 / r1 / r2 | −1.7 / 6.7 / −0.4 ms | 67.2 / 68.7 / 68.7 ms | 55.8–60.6 ms/s | — | none |

- **Against the registered B33.4 thresholds, six-seat Canyon fails under the 0.15-CPU cap in 3/3 runs** (shared gap
  > 150 ms) and passes uncapped. [V]
- The capped stall is deterministic: the same tick in every run, a step that used 3.6–4.6 ms of main-thread CPU (normal
  steps use about 0.5 ms), with only 0.3–5.6 ms Scavenges nearby. Turning off concurrent recompilation and parallel GC
  (`--no-concurrent-recompilation --single-threaded-gc`, one run) left it in place (178.5 ms gap, step 71 ms wall /
  4.6 ms CPU). [V] Offline replays of the same routes did not reproduce a heavy step at that tick; the workload presses
  Hop/Thrust for all seats on a shared schedule, which the offline replay lacks. The cause of the heavy step is open. [S]
- Gate B's own criteria (frame gap ≤ 250 ms, behind 0, CPU ≤ 60 ms/s of the 0.10 planning quota) pass on this host,
  but this host needs 1.3–2.8× less CPU than Render for the same workload, so they are not evidence for Render. [V/H]
- Gate B is a different test (target host, one hour, a concurrent four-seat Newport room). Two uncapped six-seat
  readings here (60.6 and 60.4 ms/s) were already above its 60 ms/s CPU ceiling. All six seats raced in a re-check
  with the racer count recorded (`racers: 6`, capped, 198.2 ms gap). [V]
- **Verdict:** Canyon stays at four seats. Gate B target-host qualification was not run: it needs Canyon allowed six
  seats on a Render service and an owner-scheduled quiet-hour window (Q9).

### Contact start trace (Codex review finding 1)

[`trace-contact-start.mjs`](../../tools/duel-audit/trace-contact-start.mjs) times each simulation step around the end
of the five-second ghost start (six cars, the replay's strokes and press schedule), in the same cgroup.

| Process state | Ticks 300 / 301 / 302 / 303 / 304 (ms per step) |
| --- | --- |
| warm (20 races after 3 warm-ups), median | 0.30 / 0.55 / 0.46 / 0.46 / 0.46 (before 300: 0.24–0.26) |
| fresh process, uncapped (3 runs) | 2.2–5.8 / **5.7–8.9** / 1.5–4.0 / 1.3–5.9 / 1.3–9.0 |
| fresh process, 0.15 CPU (3 runs) | 0.4–5.3 / **90.7–96.9** / 4.3–9.2 / 1.0–90.9 / 0.8–5.2 |
| fresh process + boot warm-up, uncapped (3 runs) | 0.29–0.30 / **0.81–0.84** / 0.65–6.6 / 0.59–0.94 / 0.59–0.68 |
| fresh process + boot warm-up, 0.15 CPU (3 runs) | 0.28–0.29 / **0.83–0.85** / 0.65–4.8 / 0.96–94.4 / 0.56–0.65 |

Presses made no difference (warm medians with and without them match within 0.07 ms). [V] Tick 301 is the first step
in which the contact code runs; in a fresh process it runs cold (Codex counted 27 resolutions in that step). Contacts
also roughly double the warm step cost from then on (0.24 → 0.46–0.55 ms). [V]

**Mitigation, `server/contact-warmup.ts`:** one throwaway six-car race on Newport at boot, before `listen`, runs the
contact code (163 ms uncapped on this host). It changes no rule or room state; `DUEL_CONTACT_WARMUP=0` turns it off.
Six-seat Canyon A/B under the cap, alternating, 1,200 ticks ([raw](results/2026-12-06-b33-4-contact-warmup-ab.jsonl)):

| | Tick-301 step stall | Largest shared gap |
| --- | --- | --- |
| warm-up off (3 runs) | 3/3 (67–71 ms wall, 3.5–4.2 ms CPU) | 197.1 / 288.9 / 189.5 ms |
| warm-up on (3 runs) | 0/3 | 126.1 / 196.2 / 205.1 ms |

The warm-up removes the deterministic stall [V], but 2 of 3 runs still exceed 150 ms from other steps in the
contact-heavy pack phase (ticks 305–342, 0.8–2.7 ms CPU steps landing in throttled periods). **Six-seat Canyon still
fails under 0.15 CPU; it stays at four seats.** [V]

### Lazy circuit terrain (server start-up)

`src/core/lazy-track.ts` defers Tahoe's and Yosemite's terrain build and the values derived from it (barriers,
annotated centre line, start, jumps, Hop branch) until first read. Every circuit's track serialises to the identical
JSON before and after (SHA-256 per circuit, all ten equal). [V]

Measured directly from `/proc` (no profiler), built server from boot to `/health`, three runs each [V]:

| Build | Main thread | Whole process (incl. line worker and contact warm-up) |
| --- | ---: | ---: |
| before (`8ccc523`) | 1,110–1,160 ms | 1,520–1,610 ms |
| after | 760–820 ms | 1,090–1,200 ms |

**Correction.** The start-up figures above that came from `--cpu-prof` runs (about 5.7 s main thread, 5.0 s worker,
"≈ 71 s at 0.15 CPU") were inflated by the profiler's own sampling of these tight loops. Direct measurement gives
about 1.6 s of start-up CPU before this change and 1.1 s after (about 10 s and 7.5 s of wall time at 0.15 CPU). The
cold-worker timings were measured without the profiler and stand.

## Not covered

One host and one network path (loopback); no Render-hardware arm; four seats only, so six-seat Canyon qualification is
still open; physical devices not involved.
