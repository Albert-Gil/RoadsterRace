# Private Duels performance audit

On Nov 28, 2026, four actual Chrome clients reproduced a countdown-clock defect. Server tick zero lasts throughout countdown. The first countdown packet seeded the race clock, so clients that observed the countdown treated fresh racing packets as nearly three seconds old. The opponent renderer reached its extrapolation cap and held between packets. Local prediction requested excess lead and hit its separate 200 ms cap. This happened with fewer drivers as well. Attribution of the reported intermittent hitch on Render remains open.

In the clean Newport four-driver replay, the original code reached the opponent extrapolation limit on **1946 of 1946** display samples after tick 12. On the exact same arrivals and presentation timestamps the revised code hit the limit **0** times. It interpolated on 1945 samples. The changed clock retains the existing 100 ms interpolation delay, 100 ms extrapolation cap and 200 ms local prediction cap.

## Conditions

Baseline commit `4f20d43913835894849a1367c73baf65f357a37a`. Windows 10.0.26300, Intel i7-11800H, 16 logical CPUs, 15.75 GiB RAM, Node 24.20.0, pnpm 11.25.0, Chrome 158.0.8127.37. ANGLE identified Intel UHD D3D11. Browser profile used 800 × 600 CSS pixels, DPR 1, normal Babylon FPS settings, a Vite-built diagnostics client, separate browser contexts and loopback Colyseus sockets. The separate latency spec caps Babylon at 15 FPS. Browser and service tests ran on the same laptop. Some runs overlapped other local verification jobs, making wall-time maxima and across-process comparisons load-sensitive. The same-arrival clock replay and alternating same-process simulation comparisons control for more of that variation.

Simulations used three laps and the centreline stroke with duration 7 + 0.15 × seat seconds. Simulated commands start at tick 121 + 9 × seat and alternate Hop and Thrust every 210 ticks. Lightweight SDK clients use the first received 20 Hz tick at or beyond each scheduled press. Browser profiles exercise both ability controls on the host after tick 90. Simulations ran to results. Socket profiles captured the first 720 ticks of racing, including ghosting and contact. Browser captures cover approximately 12–13 seconds of racing, with separate setup, countdown and command timestamps. The concurrent-room fixtures start both rooms together.

## Local results

### Three-lap simulation

Five measured repetitions per workload and revision after a warm-up matrix. Both revisions ran in one process with alternating order. Each sample is the summed step execution time across the listed rooms. Median, p95 and p99 are the median of the five per-run statistics. Max is the single largest wall-time observation. Units are ms. Workload labels give circuit / cars per room / rooms. The deterministic fixtures produced the same tick counts and race event totals across revisions.

| Workload | Ticks per revision | Median | p95 | p99 | Max |
| --- | --- | --- | --- | --- | --- |
| coastal-launch/2/1 | 19810 | 0.12 → 0.12 | 0.25 → 0.23 | 0.34 → 0.29 | 1.7 → 3.88 |
| coastal-launch/3/1 | 18625 | 0.22 → 0.2 | 0.4 → 0.4 | 0.59 → 0.59 | 1.88 → 9.42 |
| coastal-launch/4/1 | 20195 | 0.31 → 0.29 | 0.63 → 0.59 | 0.77 → 0.72 | 4.84 → 4.28 |
| golden-gate/4/1 | 32045 | 0.63 → 0.48 | 1.55 → 0.95 | 2.38 → 1.22 | 26.61 → 38.97 |
| santa-monica/4/1 | 40780 | 0.92 → 0.91 | 2.9 → 1.81 | 4.3 → 2.45 | 113.59 → 259.43 |
| coastal-launch/2/2 | 19810 | 0.27 → 0.26 | 0.6 → 0.51 | 0.94 → 0.66 | 12.05 → 19.79 |
| coastal-launch/4/2 | 20195 | 0.62 → 0.61 | 1.22 → 1.2 | 1.53 → 1.54 | 4.4 → 8.77 |

### Actual server with lightweight clients

Five repetitions of each condition per revision, 35 workload runs and 45 room traces each. NI, GG and SM mean Newport Island, Golden Gate and Santa Monica. Room and recipient observations are pooled within a condition. Step duration and start-to-start interval each have a 16.67 ms budget. Frame send and receive intervals target 50 ms. Times are ms. The follow-up socket set measured the geometry change before the later compilation optimization. These measurements include independent OS scheduling and load fluctuations.

| Workload | Room traces | Step samples before | Step p99 | Step interval p99 | Send gap p99 | Receive gap p99 | Longest receive gap |
| --- | --- | --- | --- | --- | --- | --- | --- |
| NI2 | 5 | 3598 | 1.93 → 5.88 | 33.43 → 41.38 | 73.77 → 99.1 | 74 → 96.05 | 132.94 → 229.08 |
| NI3 | 5 | 3599 | 1.74 → 5.01 | 34.26 → 37.24 | 75.75 → 77.23 | 75.28 → 77.82 | 281.98 → 252.39 |
| NI4 | 5 | 3598 | 1.61 → 7.04 | 33.39 → 40.22 | 72.39 → 81.88 | 72.3 → 82.2 | 111.62 → 226.1 |
| GG4 | 5 | 3599 | 3.46 → 9.45 | 31.85 → 45.87 | 69.3 → 97.63 | 69.29 → 100.33 | 77 → 251.95 |
| SM4 | 5 | 3600 | 10.04 → 15.83 | 31.79 → 40.86 | 70.92 → 91.49 | 71.48 → 91.67 | 105.63 → 365.67 |
| NI2+2 | 10 | 7196 | 1.75 → 2.82 | 36.13 → 43.96 | 76.64 → 103.19 | 76.97 → 103.93 | 430.74 → 303.25 |
| NI4+4 | 10 | 7196 | 3.17 → 3.4 | 36.93 → 37.96 | 80.35 → 84.92 | 79.53 → 84.95 | 402.87 → 253.77 |

For one four-seat Newport room, median frame construction was 0.04 → 0.05 ms and synchronous broadcast was 0.45 → 0.77 ms. The largest sampled socket queue immediately after a send was 0 → 0 bytes. The encoded simulated application frame had a median of 282 bytes. TLS and WebSocket headers are excluded. There were 716 → 788 callbacks that advanced multiple ticks and 0 → 0 ms dropped at the 250 ms accumulator limit. Other rooms and host load did produce late callbacks. Neither the network tail nor the worst browser frame improved consistently.

The socket logger collected /stats, per-callback dt and residual accumulator, per-step start intervals and duration, per-frame construction and synchronous fan-out, and per-seat receive times. The optional event-loop-delay maximum spans the service lifetime, including startup. Room scheduling attribution uses the callback dt for the measured race. The fifth seat, admission limit and network cadence were unchanged.

### Browser presentation

One paired run per condition. Every venue change or process restart starts a fresh fixture. Labels give circuit / connected drivers / rendered clients / requested RTT in ms. The 150 ms scenario adds ±40 ms configured jitter through the existing TCP proxy. Samples are pooled per-seat requestAnimationFrame intervals, not independent machines. Requested lead includes the round-trip estimate before the own-car cap. A draw-opportunity interval includes main-thread and graphics scheduling.

| Workload | Intervals | Median ms | p95 ms | p99 ms | Max ms | Median requested lead ms |
| --- | --- | --- | --- | --- | --- | --- |
| coastal-launch/4/4/0 | 1971 → 1098 | 25 → 41.8 | 33.3 → 58.3 | 41.6 → 74.9 | 83.5 → 112.6 | 2897.16 → 46.22 |
| coastal-launch/4/1/0 | 1257 → 1093 | 8.4 → 12.2 | 12.7 → 16.8 | 20.8 → 29.1 | 37.5 → 45.9 | 2984.12 → 72.26 |
| coastal-launch/2/2/0 | 1385 → 1806 | 16.7 → 12.5 | 25.1 → 16.8 | 37.5 → 24.8 | 70.8 → 62.6 | 2807.36 → 58.84 |
| coastal-launch/3/3/0 | 1531 → 1242 | 24.9 → 29.2 | 33.5 → 37.5 | 54.2 → 58.2 | 79.1 → 75 | 2903.46 → 48.32 |
| golden-gate/4/4/0 | 2476 → 2081 | 20.7 → 20.9 | 29.2 → 33.3 | 41.6 → 45.8 | 79.2 → 71 | 2825.86 → 48.54 |
| santa-monica/4/4/0 | 1481 → 1527 | 33.3 → 29.3 | 41.8 → 41.7 | 54.2 → 54.2 | 71.3 → 91.7 | 2870.16 → 48.9 |
| coastal-launch/4/4/150 | 2975 → 1829 | 13.4 → 25 | 26.7 → 41.7 | 26.9 → 54.2 | 66.8 → 87.6 | 96.7 → 79 |

In the paired clean four-client Newport baseline, the largest frame gap was 83.5 ms on seat 3 between ticks 105 and 111, during ghosting. Nearby server sends were at most 63.33 ms apart. The fixed build had a 112.6 ms gap on seat 2 between ticks 117 and 126. Matching server sends reached 75.41 ms. The single rendered-client control lowered baseline median frame time from 25.0 to 8.4 ms with four seats connected. The largest baseline presentation gap across the matrix was 83.5 ms (coastal-launch/4/4/0, seat 3, ticks 105–111). Seat indexes in the traces start at zero.

In the clean four-client Newport pair, the host Hop fired on tick 97 → 102. Press to private acknowledgement was 32.3 → 46.7 ms. Press to the first sampled rise of more than 1 cm was 175.5 → 134.3 ms. The command log measured position error at application as 7.9 → 1.1 equivalent movement ticks for Hop and 6.4 → 4.4 for Thrust. Each command fired exactly once. These are individual observations, not population estimates. The server application tick is compared by sequence. The durations are measured on the browser clock.

### Original benchmark

One invocation per revision in this pair. Each case measures 540 iterations after 60 warm-up ticks, with four cars per room and snapshots every third tick. Four or more rooms exceed the normal deployment cap and are synthetic CPU workloads. The first separate baseline-only run on this machine gave 0.30 ms median and 0.58 ms p95 for one room.

| Rooms | Median ms | p95 ms | Bytes per player-minute after |
| --- | --- | --- | --- |
| 1 | 0.45 → 0.4 | 1.14 → 1.02 | 330174 |
| 4 | 4.89 → 2.14 | 9.74 → 4.79 | 329883 |
| 8 | 11.97 → 4.16 | 19.31 → 7.91 | 329772 |
| 16 | 23.95 → 8.87 | 40.52 → 17.08 | 329810 |

## Changes and wider review

* **Client playback.** `src/duels/playback.ts`, `FramePlayback.push`, now anchors the clock to a racing frame, including GO when tick zero repeats. `tests/unit/duel-playback.test.ts` covers countdown and rematch. This affects all seats that received the countdown.

* **Contact geometry.** `src/core/barriers.ts`, `blockedRouteSection`, is called by `RaceSimulation.integrate` while steering for up to three seconds after contact, with additional probes if the first path is blocked. Its call tree accounted for 3,987 / 10,573 CPU-profile samples in the existing benchmark. Rejecting barriers outside the entire swept capsule rectangle eliminates repeated samples on clear road. Remaining barriers preserve their authored order, clearance, vertical checks, and exact narrow-phase geometry. The biggest p99 gains were on Golden Gate and Santa Monica. No direct trace establishes this as the reported hosted hitch.

* **Lock-in.** `src/core/route.ts`, `lapCoverage`, queried an entire drawn polyline for each of 40 stations even after finding a segment within the required radius. The direct `lapCoverage → projectToPolyline` path accounted for 694 CPU-profile samples. The new radius test rejects distant segments and stops at the first qualifying segment. A trial using a nearest-segment index increased median cost on two tracks and was discarded. The table measures 25 alternating four-seat batches per venue after two warm-ups, in ms. The harness deep-compares compiled results for each fixture. Samples include ordinary runtime noise.

| Four simultaneous compiles | Median ms | p95 ms | Max ms |
| --- | --- | --- | --- |
| coastal-launch | 31.69 → 29.26 | 50.97 → 60 | 52.41 → 67.17 |
| golden-gate | 60.97 → 57.55 | 93.85 → 81.36 | 94.33 → 106.28 |
| santa-monica | 259.3 → 253.48 | 388.81 → 418.1 | 678.85 → 644.05 |

* **Babylon rendering and assets.** Browser measurements include frame intervals, resource timing, active meshes, draw calls and textures. Clean Newport host observations were 99 → 98 draw calls, 91 → 90 active meshes and 25 → 25 textures. Resource Timing recorded 5,056,378 → 5,101,757 transferred bytes across the page lifetime. These figures describe venue loading as well as the page and are separate from racing snapshot bytes. No graphics-quality or renderer change was justified.

* **Input and resource lifetime.** Reviewed pointer ownership, coalesced drawing samples, the camera guard on first pointerdown, own-car prediction/recovery, scene disposal, and rematch resets. A test could draw before the camera accepted input. The input fixture now waits for the same readiness condition as the real canvas. Render/transport tracing covered the first race. A retained-heap series across repeated rematches and venue changes was not collected, so this audit makes no leak finding.

* **Hosted verification.** The public service observation window is unavailable. There is no linked Render /stats sample from an affected race or deployment of this branch. To separate lingering service and device stalls, capture one affected browser’s tick-tagged frame arrivals and render timestamps alongside the server’s tick-tagged sends and room count. Physical Safari, cellular and multi-device GPU verification remain pending.

## Reproduction

Run from the candidate repository root using Node 24 and the repository-pinned pnpm. The baseline checkout needs the same dependencies. Use fresh log filenames for each run because the harness appends JSON lines. The browser test build enables existing development diagnostics. All load goes to loopback.

```powershell
$sha = "4f20d43913835894849a1367c73baf65f357a37a"
git worktree add --detach ../RoadsterRace-base $sha
pnpm install --frozen-lockfile
pnpm --dir ../RoadsterRace-base install --frozen-lockfile
node --experimental-transform-types tools/benchmark-private-duels.mjs
node --experimental-transform-types tools/duel-audit/profile-duel-simulation.mjs ../RoadsterRace-base
node --experimental-transform-types tools/duel-audit/compare-duel-lock.mjs ../RoadsterRace-base
node --cpu-prof --experimental-transform-types tools/duel-audit/profile-duel-lock.mjs
$env:DUEL_AUDIT_REPS = "5"
$env:DUEL_AUDIT_SOURCE = (Resolve-Path ../RoadsterRace-base).Path
$env:DUEL_AUDIT_LOG = "baseline-server.jsonl"
$env:DUEL_CLIENT_LOG = "baseline-clients.jsonl"
node tools/duel-audit/run-duel-profile.mjs
Remove-Item Env:DUEL_AUDIT_SOURCE
$env:DUEL_AUDIT_LOG = "candidate-server.jsonl"
$env:DUEL_CLIENT_LOG = "candidate-clients.jsonl"
node tools/duel-audit/run-duel-profile.mjs
```

```powershell
$env:WEBGL_BACKEND = "d3d11"
$env:VITE_DUEL_SERVER = "http://127.0.0.1:2704"
pnpm exec vite build --config tests/duels/vite.config.ts
pnpm --dir ../RoadsterRace-base exec vite build --config tests/duels/vite.config.ts
$env:DUEL_AUDIT_SOURCE = (Resolve-Path ../RoadsterRace-base).Path
$env:DUEL_SITE = (Resolve-Path ../RoadsterRace-base/artifacts/duel-test-site).Path
$env:DUEL_BROWSER_LOG = "baseline-browser.jsonl"
$env:DUEL_AUDIT_LOG = "baseline-browser-server.jsonl"
node --experimental-transform-types tools/duel-audit/profile-duel-browser.mjs
Remove-Item Env:DUEL_AUDIT_SOURCE,Env:DUEL_SITE
$env:DUEL_BROWSER_LOG = "candidate-browser.jsonl"
$env:DUEL_AUDIT_LOG = "candidate-browser-server.jsonl"
node --experimental-transform-types tools/duel-audit/profile-duel-browser.mjs
$env:DUEL_CLOCK_SOURCE = (Resolve-Path ../RoadsterRace-base/src/duels/playback.ts).Path
node --experimental-transform-types tools/duel-audit/replay-duel-clock.mjs baseline-browser.jsonl
Remove-Item Env:DUEL_CLOCK_SOURCE
node --experimental-transform-types tools/duel-audit/replay-duel-clock.mjs baseline-browser.jsonl
```

To run the browser scenarios in fresh processes as in the paired matrix, set `DUEL_FROM` to the zero-based scenario and `DUEL_TO` to its exclusive end. The order is four Newport, four Newport with jitter, one rendered Newport plus three SDK peers, two Newport, three Newport, four Golden Gate, four Santa Monica.

```powershell
$env:LEGACY_BASELINE = "4f20d43913835894849a1367c73baf65f357a37a"
pnpm typecheck
pnpm test
pnpm test:legacy
pnpm build
pnpm duel:build
pnpm exec playwright test --config playwright.duels.config.ts
$env:DUEL_LATENCY = "all"
pnpm exec playwright test --config playwright.duels.config.ts tests/duels/latency.spec.ts
pnpm exec playwright test tests/browser/route-cleanup.spec.ts tests/browser/drawing-consistency.spec.ts
```

## Direct motion and verification

In a separate four-browser Newport run, we sampled vehicle mesh positions once per distinct Babylon frame between race ticks 60 and 269. Before the fix, opponent positions repeated on 2,271 of 3,099 observations (73.3%). The longest interval between different positions during one of those holds was 93.3 ms. After the fix, all 2,844 consecutive opponent observations advanced. Own-car repeated positions fell from 724/1,033 to 37/948. This comparison pools the three opponents on each of four devices during the ghost phase.

Typecheck, production build, room build and all 30 legacy handling fixtures passed against the original HEAD. The two additional geometry browser specs reported four passing cases. The extended latency matrix exposed a 250 ms RTT case with nine ticks of median local position error versus a three-tick assertion. Requested lead exceeded the 200 ms prediction cap. We retained that cap. The default jitter case passed an individual rerun. The full unit and room suites had no confirmed final passing result at the time of this commit.
