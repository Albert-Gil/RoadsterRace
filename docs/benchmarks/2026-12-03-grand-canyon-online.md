# B33.4 — Four-seat Grand Canyon incident and projection cost

The owner reported a four-player Private Race on Grand Canyon around 11:15 p.m. Pacific on 2026-12-03. Newport Island was playable. Render has a matching four-seat Canyon room at 11:17–11:28 p.m. with no other active room in the affected minute summaries. The service reached its reported 0.15 CPU limit. It fell from 60 expected simulation steps per second to about 8–12 in the worst windows. This establishes a server-side stall. The production data lack a CPU profile, host throttling counters and device traces.

| Minute ending (Pacific) | Process CPU (ms/s) | Steps | Step p95 (ms) | Clock time discarded (s) |
| --- | ---: | ---: | ---: | ---: |
| 11:19:04 p.m. | 147.09 | 480 | 94.38 | 43.800 |
| 11:20:04 p.m. | 148.06 | 701 | 94.78 | 49.099 |
| 11:21:05 p.m. | 137.23 | 3,067 | 87.61 | 9.282 |
| 11:22:05 p.m. | 116.80 | 3,462 | 81.44 | 2.696 |
| 11:23:05 p.m. | 11.65 | 287 | 0.80 | 0 |

`behindMs` sums discarded elapsed time beyond the 250 ms per-callback cap for the log window. It is not a live queue depth. The Render one-minute CPU metric reached 0.150 CPU at 11:21 p.m. [Provider and app log excerpts](results/2026-12-03-grand-canyon-render.jsonl).

## Same-machine before and after

A Windows i7-11800H and Node 24.20.0 ran two repetitions per circuit, seat count and start. The Canyon CPU profile attributed 71.8% of fixed-step self time to elevated-road search code. The patch caches horizontal segment bounds and uses their minimum possible gap to skip candidates that cannot beat the current score. It preserves scoring, traversal and ties. All 38,824 sampled projections across registered circuits matched exactly, including hints at lap seams and authored branches.

| Canyon seats and start | Mean step before → after (ms) | p95 before → after (ms) |
| --- | ---: | ---: |
| 4, pack | 0.727 → 0.542 | 1.093 → 0.794 |
| 4, varied | 0.763 → 0.587 | 1.135 → 0.825 |
| 6, pack | 1.109 → 0.804 | 1.701 → 1.136 |
| 6, varied | 0.919 → 0.707 | 1.607 → 1.146 |

Newport's mean changed by at most 0.003 ms. Every A/B pair matched its tick, contact, finisher and frame-byte counts. The bench result's Git fields belong to the enclosing checkout. The baseline and candidate are distinguished by source hashes `175b0d8aec3e9208` and `4ceb4cbed4ef4444`. The baseline elevation blob matches `main` at `58468f2`. [A/B output](results/2026-12-03-grand-canyon-projection-ab.jsonl).

The production room path also passed two local 720-tick runs per circuit and seat count. Mean server step for Canyon went from 1.025–1.066 to 0.725–0.730 ms with four seats, and from 1.437–1.543 to 1.000–1.033 ms with six. All 16 runs had zero discarded clock time. They used loopback Colyseus SDK clients, practice lines, and Radio off. The local harness allowed six Canyon seats. [Room summary](results/2026-12-03-grand-canyon-room-steps.jsonl).

```sh
node --experimental-transform-types tools/duel-audit/bench-seats.mjs --base <baseline-copy> --circuits coastal-launch,canyon-south-rim --seats 4,6 --start pack,varied --laps 1 --reps 2 --out canyon-ab.jsonl
DUEL_AUDIT_MATRIX=coastal-launch:4,canyon-south-rim:4,coastal-launch:6,canyon-south-rim:6 DUEL_AUDIT_REPS=2 VOICE_PROVIDER=off node tools/duel-audit/run-duel-profile.mjs
```

## Target-service validation

Repeat a four-seat Grand Canyon race in an approved quiet window and compare with a four-seat Newport run on the same deployed server. Capture the release revision, process CPU, step p95, elapsed time discarded and client snapshot gaps. Keep B33.4 open until that comparison runs. Canyon at six seats still needs its own capacity evidence and approval under B33. The local measurements do not establish capacity on Render Free.

### 2026-12-04 live result

Both matched one-lap races finished with four active SDK clients on Render revision `63c3e7d`, protocol 11, contract `db48b899227a361fa6f1c9804a91818f`. The runner used one room at a time from a Windows PC in a quiet window beginning just after midnight Pacific. It prevalidated and submitted every twelfth point of each practice stroke plus the endpoint (61 points on Canyon and 24 on Newport), then sent alternating Hop and Thrust commands. The first snapshot through Results sustained about 60 ticks per second, with zero clock time discarded in the sampled server windows.

| Four active racers | Race wall time (s) | Process CPU (ms/s) | Mean step (ms) | Highest seat p99 gap (ms) | Highest gap (ms) |
| --- | ---: | ---: | ---: | ---: | ---: |
| Grand Canyon | 42.30 | 103.11 | 2.376 | 96.38 | 191.15 |
| Newport Island | 22.58 | 40.82 | 0.226 | 67.73 | 94.81 |

Process CPU spans the period from before Start through Results, including drawing and countdown. Canyon used about 69% of Render's reported 0.15 CPU limit. Its highest sampled partial-window step p95 was 21.306 ms (465 steps, about eight seconds into the race). Render's two completed windows reported p95s of 2.442 and 2.916 ms, both with zero discarded time. The SDK clients measure network arrival rather than browser rendering and made no Radio requests. This checks only the matched, isolated workloads. [Live samples and client summaries](results/2026-12-04-grand-canyon-live.jsonl).

Two earlier attempts used the dense 721-point Canyon practice strokes. The first reached Results without four classified finishers. The second showed one connected driver marked sitting out in staging before the countdown, so it was stopped. All four dense strokes compiled locally. In the successful compact replay, the four clients sent their strokes within 10 ms of one another. Canyon's first published countdown had 3,663 ms remaining and its third accepted line had 761 ms remaining. Newport's corresponding values were 4,801 and 4,105 ms. The server compiles synchronously and bases the five-second deadline on the timestamp taken before compilation. These observations support contention between line compilation and deadline processing. The actual server receipt times of the dropped dense strokes were unavailable.

**Verdict.** The short four-active-racer replay passed the race-clock check. Keep B33.4 open for dense drawings and Canyon at six. Investigate B35.3's cutoff under compilation load before expanding Canyon capacity. The live caps were rechecked after cleanup. The live service offers four seats on Canyon and six on Newport and Golden Gate.

### 2026-12-04 drawing cutoff retest

**B35.3 passed the live drawing check in `1e5c87d`.** Four SDK clients submitted their full 721-point Canyon lines within 9 ms of one another. All four entered racing. The first published final window contained 5,000 ms. Cold worker startup and validation took about 13.4 s from first submission to first acceptance. The last line finished validating about 0.5 s after that published deadline, and its on-time submission still counted.

A local built-server replay also finished with four dense lines and zero discarded clock time. A separate local fixture delayed each worker validation by 2.4 s. All four raced and finished even though the last validation completed 2.57 s after the final window, beyond the normal 1.5 s partial-stroke grace. The delay was injected only in the test fixture. [Drawing and race samples](results/2026-12-04-b35-dense-line-replay.jsonl).

**B33.4 remains open.** The live race was stopped at its predeclared 1 s discarded-clock limit. It had discarded 1.093 s of simulation time and reported an 87.697 ms step p95 across 649 steps. The process used about 140 ms per wall second in the race interval leading to the stop, near Render's reported 150 ms/s limit. Samples showed only the test room. Cleanup restored an empty service. Prioritize dense-run race CPU profiling under the target quota before another six-seat assessment. The test used SDK clients, so it provides no physical iPhone result. [Release checks](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47299093719).

### 2026-12-04 projection profile and ordered-bin optimization

A CPU profile on the previous release's dense Canyon workload put 79.7% of sampled fixed-step time in `locateRoad` and its callees. The optimization bounds whole ordered progress bins by their horizontal extents, then seeds the prune score with an eligible segment near the progress hint. The final winner still follows the original scoring and scan order. All 38,824 exact projection comparisons matched, including lap seams, authored branches, and unhinted positions.

| Canyon seats and start | Mean step before → after (ms) | p95 before → after (ms) |
| --- | ---: | ---: |
| 4, pack | 0.547 → 0.205 | 0.787 → 0.318 |
| 4, varied | 0.586 → 0.244 | 0.824 → 0.347 |
| 6, pack | 0.814 → 0.319 | 1.157 → 0.480 |
| 6, varied | 0.701 → 0.285 | 1.131 → 0.491 |

Three alternating repetitions per case on the same Windows i7-11800H and Node 24.20.0. Each A/B pair matched the tick, contact, finisher and frame-byte counts. Newport means stayed within 0.007 ms. The runner's Git fields are inherited from the enclosing checkout. The source fingerprints distinguish the verified snapshots at `0a765737efd0f343` and `f0d4103b05c11704`. [A/B samples](results/2026-12-04-b33-projection-bins-ab.jsonl).

```sh
node --experimental-transform-types tools/duel-audit/bench-seats.mjs --base <baseline-copy> --circuits coastal-launch,canyon-south-rim --seats 4,6 --start pack,varied --laps 1 --reps 3 --out projection-ab.jsonl
```

The previous build completed a four-seat dense SDK race under the local Windows Job Object cap at 91.56 CPU ms/s and zero discarded time. Short spin calibrations at the selected hard-cap rate yielded 146.69 and 177.11 CPU ms/s. This is an approximate low-CPU test on the developer PC. The scheduler and hardware differ from Render's Linux service.

The matched Windows tests used four or six SDK clients in one room, dense practice lines and one lap. The full room-workload CPU interval includes drawing and countdown.

| Windows capped run | Process CPU (ms/s) | Mean step (ms) | Discarded clock (ms) | Largest update gap (ms) |
| --- | ---: | ---: | ---: | ---: |
| Previous release, four | 91.56 | 0.804 | 0 | 151.96 |
| Ordered bins, four | 67.02 | 0.374 | 0 | 79.33 |
| Ordered bins, six | 72.13 | 0.463 | 45 | 297.14 |
| Ordered bins, six repeat | 65.09 | 0.452 | 0 | 167.47 |

Both six-seat replays finished. The 297 ms gap in the first run affected all six clients at tick 339 and did not recur at that tick in the completed repeat. The transport workload sends abilities from received ticks, so exact physics equivalence is checked separately with fixed inputs and legacy fixtures. One additional local attempt was interrupted by the work session after staging and is excluded from the table.

### Four dense seats on Render after ordered-bin pruning

Release `d584071`, contract `c5dc55523c05208c251fcf0b23dddc54`, protocol 11. Four SDK seats completed a normal dense-line race in 54.41 s on the public service. The run averaged 59.94 Hz and used 81.37 process CPU ms/s from Start through Results. The highest sampled rolling step p95 was 1.535 ms. Render's completed window reported 1.097 ms across 3,194 steps. The previous dense attempt stopped at 1,093 ms of discarded simulation time. This replay completed with 56 ms discarded.

A shared 348.58–349.85 ms snapshot gap occurred between ticks 969 and 972, around 16.45 s into the race. The next server sample included the 56 ms discarded time and a wall-clock step maximum of 199.799 ms. The telemetry locates the stall and leaves its cause open. CPU quota throttling, garbage collection and host scheduling have separate measurements to gather before attributing it. Client p99 gaps were 94.84–97.05 ms. The post-run health and stats check confirmed cleanup and a four-seat Canyon cap. [Raw samples](results/2026-12-04-b33-capped-and-live-replay.jsonl).

**Verdict.** The optimization and full live four-racer finish are verified. B33.4 remains open for the shared stall, repeated target-service stability and six-seat qualification. The measured races used SDK clients. Device playback, concurrent load and a six-seat Render trial still need evidence. [Release checks](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47303696404).

### Shared-stall diagnostics

Instrument the room to distinguish slow simulation work, delayed tick callbacks, and frame build or enqueue stalls. The server logs at most one record per kind per second and retains 16 emitted records. The live check matches the event's circuit and tick with snapshot gaps. Compare the main thread's CPU time with the step's wall time. Look for overlapping garbage collection and cgroup counter increases in the reported sampling window. Group counters cover the named interval and visible scope. A hidden ancestor can still impose a quota. Treat an absent counter or an empty window as missing evidence.

`DUEL_LAG_MONITOR=0` disables the diagnostics for comparisons. The per-step thread CPU read measured 0.248 µs per call across 250,000 calls on the Windows PC. That isolates the CPU read and excludes observer and Linux sampling cost.

#### Render replay with stall diagnostics

The live server on `abe2b9c` reported `cpu.max` of **15,000 µs per 100,000 µs period**, or **0.15 CPU**, for its visible process cgroup. All four dense-line SDK racers finished in 54.37 s at 59.94–59.95 Hz. The room discarded 49 ms of simulation time. The highest sampled rolling step p95 was 1.766 ms, and process CPU from Start through Results was 92.25 ms/s. Three clients' largest gaps occurred at ticks 138→141 (282.89–284.09 ms). The fourth's largest gap was 296.64 ms at ticks 162→165.

| Nearby server record | Wall time (ms) | Main-thread CPU (ms) | Observed GC overlap (ms) | Throttled periods in the sampled window |
| --- | ---: | ---: | ---: | ---: |
| Step ending at tick 139 | 103.446 | 3.743 | 2.740 | 9/9 |
| Tick gap at tick 143 | 204.564 | — | 3.562 | 10/10 |
| Frame enqueue at tick 147 | 91.031 | — | 0 | 10/10 |
| Step ending at tick 1152 | 92.769 | 1.010 | 0 | 4/5 |

The tick 139 event falls inside the shared client gap. About 100 ms of its wall time elapsed off the main thread's CPU, with throttling in every sampled enforcement period. Nearby frame enqueue took 91 ms with no recorded GC overlap. Several other step records coincided with long GC wall times while the main thread used less than 1 ms of CPU. These observations identify quota throttling as a major contributor to stalls in this replay. The cgroup sample intervals bracket events but also contain other process work. Startup, scheduling and GC may overlap. The earlier 350 ms incident predates this instrumentation and remains unattributed at the individual-event level.

All 12 captured events had at least one throttled period in their bracket. The rate-limited event stream contained no separate clock-loss record for the 49 ms. That total comes from the cumulative server stats. The room was empty after teardown. The six-player capacity question remains open. Prioritize reducing peak CPU use within the 15 ms enforcement budget and repeat the four-seat target replay before Canyon six-seat qualification. [Event and replay samples](results/2026-12-04-b33-stall-attribution.jsonl).

The local forced-GC and 320 ms wait fixture verified that a `duel-stall` record associates step wall time (334.607 ms) with a much shorter observed GC (5.166 ms). It also recorded the following gap and 97 ms of discarded clock time. Parser and delta tests cover cgroup v2 counters and missing or reset data. [Release checks](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47340766129).

### WebSocket catch-up batching

A local Node Inspector sample of a dense four-seat replay on the `abe2b9c` server bundle attributed 249 ms of self samples to `writev`, 35 ms to GC and 14 ms inclusive to ordered road projection. The 56.4 s trace contained about 567 ms of non-idle samples, including profiler work and the Node runtime. These are relative samples from Windows, not Render CPU measurements.

Group WebSocket writes only when one callback has at least four simulation steps pending. A catch-up still runs the same steps, broadcasts each due snapshot and sends private replies in order. The simulation and snapshot rates stay at 60 and 20 Hz. The existing per-frame enqueue timer measures work up to socket buffering on the batched path. It does not include the batch's final socket flush.

In a Windows transport A/B, the same four SDK clients submitted dense Canyon lines against both server bundles. Injected 199 ms timer deltas at fixed ticks through the ordinary room adapter. A Thrust request for seat zero in each injected interval exercised private messages. Counted the underlying Node socket write calls and hashed the concatenated WebSocket bytes per recipient. Three matched intervals covered 35 simulation steps, 11 snapshots per seat and identical ordered payloads. Socket write calls dropped **50 → 12 (76%)**. A focused SDK regression also covered every due snapshot through catch-up and the final frame before Results. These tests establish less catch-up transport work. They leave the effect on the initiating Render stall and four-seat playability open. [Matched socket samples](results/2026-12-04-b33-catchup-writes.jsonl).

Released in `eeac5af`. The [26-job release](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47346577831), public Newport room smoke and [unsigned iOS build](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47346577868) passed. Render health returned this revision and contract `4665f7a8738c1604b8abb2c8b3f3fab0` at protocol 11. Canyon offers four seats. The live dense Canyon replay is pending. The Windows runner was interrupted on longer checks after automatic review blocked an unexpected external telemetry request. This prevents comparing production snapshot gaps or discarded clock time against the `abe2b9c` replay. Physical-device verification is also pending.

#### Four-seat Render replay after batching

One GitHub-hosted Linux runner sent four dense one-lap Canyon lines to production `eeac5af` at 06:12 PT. The runner verified the deployed revision, contract and protocol, checked for other rooms and capped the workload at four seats. All four drivers reached Results. The room was empty after teardown. [Replay run and full trace](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47351341623).

| Metric | `abe2b9c` Windows SDK runner | `eeac5af` GitHub-hosted Linux SDK runner |
| --- | ---: | ---: |
| Finishers | 4/4 | 4/4 |
| Discarded simulation time | 49 ms | 51 ms |
| Client snapshot gap p99 across seats | 98.48–100.75 ms | 99.94–113.13 ms |
| Largest shared snapshot gap | 282.89–284.09 ms across three clients | 389.87–390.45 ms across all four |
| Process CPU from before Start through Results | 92.25 ms/s | 89.35 ms/s |

All four clients also shared gaps of 296–297 ms (ticks 945–948) and 255–258 ms (ticks 2892–2895). The longest gap was at ticks 936–939, about 16 seconds into the race. The server logged a 154.265 ms tick callback gap at tick 938 and a 100.319 ms step at tick 939. That step used 2.847 ms of main-thread CPU with 1.875 ms of observed GC overlap. The visible 15 ms / 100 ms cgroup throttled in seven of eight sampled periods bracketing these events. The sample contains other process work, so it does not isolate the trigger for the quota spike.

**Verdict.** Four dense racers completed, and large shared stalls persist on the released build. The single runs used different clients and network paths. The difference in gap size does not measure the effect of batching. The controlled local A/B still verifies fewer catch-up socket writes. A four-seat playability pass and a six-seat target trial remain open. Next, reproduce the four-seat workload on one Linux host with and without a 15 ms / 100 ms cgroup limit. Profile the CPU bursts by phase before changing scheduling or capacity. Physical-device checks remain pending. [Recorded measurements](results/2026-12-04-b33-catchup-render.jsonl).

### 2026-12-10 · B33.4 four-seat Grand Canyon qualification

**Result: the race completed with four active cars and failed the playability gate.** One GitHub-hosted Ubuntu SDK runner used the live Oregon Render Free service on `d871689` (contract `10836fc1f810b7da1857d4e1b5199124`, protocol 12, Canyon v3) at 21:14–21:16 UTC. The service reported zero rooms before and after the run. Four clients sent all 721 samples each from the existing dense practice strokes, with draw times of 7.00, 7.15, 7.30 and 7.45 s. They alternated Hop and Thrust using the prior replay cadence, with owner checkpoints on and no Radio. All four were ready and connected at race start. Authoritative car IDs **0, 1, 2, 3** appeared at tick 3, each moved at least 5 m, and all four clients received Results. Finish times in order were 40.369, 41.229, 41.690 and 47.984 s. [Workflow](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48649011493) · [Recorded samples](results/2026-12-10-b33-4-four-seat-render.jsonl) · [Per-frame trace, available for 14 days](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48649011493/artifacts/16457985221).

| Metric | Measured | Criterion |
| --- | ---: | --- |
| Fixed-step rate across seats | 60.05 Hz over 47.91 s, 2,880 simulation steps | 60 Hz nominal |
| Step wall time | 1.173 ms mean · 1.760 ms highest sampled rolling p95 · 102.948 ms maximum | Completed server window p95 1.443 ms |
| Process CPU, before Start through Results | 89.78 CPU ms/s (0.08978 CPU, 59.9% of the visible 0.15 CPU limit) | Render one-minute CPU usage 0.09920 CPU against 0.15 CPU |
| Discarded simulation time | **0 ms** | Pass against the registered replay limit of ≤ 100 ms |
| Snapshot arrival gap p99 by seat | 99.39–100.79 ms | 960 unique racing snapshots per seat |
| Largest shared snapshot gap, ticks 951→954 | **339.38 ms** using the minimum across four seats (339.38–340.50 ms) | Fail against the registered ≤ 150 ms replay limit and the plan’s 250 ms gap ceiling |
| Event-loop excess lag p99 | **78.47 ms** in the completed minute spanning start-up, drawing and the first 36.5 s of racing · 90.07 ms highest partial-window sample | Above the plan’s 10 ms reference limit. The race tail after the minute reset sampled ≤ 1.58 ms |

The ten run-scoped stall records all show throttling in the bracketed cgroup samples. At tick 952 the step took 102.948 ms wall time and 3.395 ms of main-thread CPU, with 2.443 ms of GC overlap. The callback gap at tick 953 was 200.758 ms. Both observations overlap the same five of five throttled quota periods (15 ms per 100 ms). Tick 2428 also took 96.332 ms wall time and 1.012 ms thread CPU with no overlapping GC, followed by a 200.249 ms callback gap. The server stalls align with the shared gaps. The low on-CPU times and observed quota exhaustion account for the long waits. The cgroup counters include the whole process and leave the immediate source of each CPU burst undetermined. The [matched Linux runs](2026-12-06-b33-4-matched-linux-replay.md) isolate the effect of the cap on a different host. They and this single Render run do not measure the effect of any individual optimization.

This is one isolated SDK race. It establishes four-driver completion and a playability failure under the current Free configuration. The six-seat Gate B workload, browser rendering and physical iPhone checks are outside this result. B33.4 remains open for owner disposition of the measured Free-tier limit. The Q10 four-seat and Q11 capacity decisions still apply.
