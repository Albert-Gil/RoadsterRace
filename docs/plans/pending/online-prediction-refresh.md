# Online prediction and server refresh

Status: **20 Hz playback fixes implemented**. [Rendering and cadence trials](../../benchmarks/2026-12-02-private-race-motion.md) support keeping 20 Hz and the own-stroke-only protocol for this iteration. SYNC-04 has partial owner acceptance. Online play is significantly smoother, with some jitter remaining.

Q11, the same day: keep `DUEL_CAPACITY` 9.2 and watch `/stats` `behindMs`. Do not set it to 6. No Render change. Baseline: `docs/benchmarks/2026-11-29-baseline.md` §4.

## Finding

OI-3 passed on Albert’s device the same day. B28b sometimes drops Auto to Low, and the PC looked better, but he attributes the online jumpiness to trajectory prediction and a low server refresh, not client frame rate. That cause was previously discussed with ChatGPT. Auto may step down, and not below Low. iPhones must still be able to choose Medium or higher. Do not retune graphics tiers, the frame governor, or render scale as this fix. B29, B30 and Q14 stay the separate resolution follow-up.

## What the code does now

Verified on `main`:

- The room simulates at 60 Hz and broadcasts a full quantized state every third tick, 20 Hz (`server/duel-room.ts`, `(countdown || race.tick) % 3 === 0`). [ADR 0002](../../adr/0002-keep-60-hz-simulation-and-20-hz-full-state-quantized-frames.md) keeps that rate and rejects delta frames and adaptive rates. The plan’s sizing table is about 22 KB/s for four seats and 81 KB/s for eight seats at 20 Hz.
- Other cars render from `FramePlayback`: a 100 ms buffer interpolated by server tick, then at most 50 ms of extrapolation along the last segment (`OTHER_EXTRAPOLATE_MS`), then a hold (`src/duels/playback.ts`). Recovery still snaps. The 50 ms limit bounds coast duration. A late stop or contact can still correct the displayed position abruptly.
- Your own car is moved along its line from the newest server pose by the frame age plus twice the measured one-way delay, capped at 200 ms (`OWN_AHEAD_CAP_MS` in `src/duels/own-car.ts`). Flight, recovery and the finish leave that lead. While the car is already grounded, a predicted distance the room has not reached is eased onto the next pose over that same 1.5× window. Landing back into the lead is still taken at once. A stopped target is waited for.
- Settings already offers Auto, Low, Medium, High and Ultra (`graphicsChoices`). `lowerLevel` stops at Low. Phone Auto still starts on Medium when the short side is under 600 CSS px. None of that changes in this plan.

## Tasks

### SYNC-01 — Own-car lead

**Follow-up implemented.** Cache route projection per snapshot and use an indexed local search. Keep normal travel while easing lead error. Blend ordinary lateral and heading corrections, sample confirmed flight near the head of the playback clock, and ease landing back into the ground lead. A stopped prediction converges to the confirmed pose.

**Implemented** 2026-12-02. The grounded lead eases a correction onto the next pose, starting with the first update after entering lead mode. A landing still takes the lead pose immediately. The server stays authoritative. The takeoff-lip hold, flight pose, recovery snap, finish buffer, section search, and 4 m lost-track rule are unchanged. No vehicle physics, pace, or results change.

### SYNC-02 — Other cars

**Follow-up implemented.** Advance one clock on render time, refill the buffer when sustained delay exhausts it, and reconcile a revised coast. Explicit recovery transitions retain the authoritative snap.

**Implemented** 2026-12-02. Tick interpolation and the recovery snap stay. The extrapolation cap is **50 ms** (`OTHER_EXTRAPOLATE_MS`), one 20 Hz broadcast, then a hold. The previous 100 ms cap continued the last segment for a second broadcast, and the next real pose pulled the car back across that coast. The 100 ms buffer still advances a late or bunched packet. A packet up to one extra broadcast late still coasts, so the field does not freeze. No snapshot-rate change. No physics, pace, or results change.

### SYNC-03 — Snapshot rate

**20 Hz retained.** Local 30 Hz adds about 46% in received WebSocket traffic per seat. A four-seat reconstruction trial found only millimetre-scale improvement with the higher rate or shared paths. Proceed to handset acceptance at 20 Hz. The rows below describe the trial and criteria for revisiting the decision.

Measure whether sending the same full-state frame more often improves visible motion after the playback fixes. Keep 20 Hz as the control and as the fallback if a higher rate has no measured benefit or exceeds the budget. Do not switch to delta frames or an adaptive rate. The candidate rates were sized for a four-seat Newport room, the current production limit.

| Candidate | Interval | Egress vs 20 Hz, from the published 22 / 81 KB/s table |
| --- | --- | --- |
| 30 Hz | every 2nd tick | 1.5× (about 33 KB/s at 4 seats, 122 KB/s at 8) |
| 60 Hz | every tick | 3× (about 66 KB/s at 4 seats, 243 KB/s at 8) |

Eight seats at 60 Hz passes the ADR 0002 150 KB/s line where delta encoding would be reconsidered. That is a reason to measure 30 Hz first, not a decision to ship it. Record step time, frame-build time, broadcast time, `behindMs`, and wire bytes. Stop if the Free CPU budget or `behindMs` moves. A same-shape frame needs no protocol-number bump if an older client still interpolates by tick; confirm that with a test rather than assuming a new contract.

### SYNC-04 — Checks

Owner playtest (2026-12-02): online play worked and felt significantly smoother, with some jitter remaining. The remaining jitter affects both the owner’s car and rivals. The report did not identify a maneuver or whether the cars paused together. Keep SYNC-04 open until the residual jump is isolated and the physical check passes.

A controlled Newport trace fed both display paths the same 20 Hz snapshots at 60 render FPS and 30 m/s, with 80 ms one-way delay. In the 0.95–1.70 s window, steady delivery had no steps under 5 cm on either car. Adding a sustained 200 ms at 1 s left 11 such steps on the own car and 12 on the rival, with about 0.50 m maximum travel per step. Repeating 0/37/0/16 ms of extra delay produced seven short steps on the own car and none on the rival. These controls can distinguish a shared delivery pause from ordinary own-car correction. They do not identify the cause of the handset report. The follow-up keeps 20 Hz. SYNC-01 estimates elapsed server ticks from recent arrival offsets and reserves 100 ms of the 200 ms own-car prediction horizon for packet age. SYNC-02 adjusts the target buffer between 100 and 160 ms and resumes after 50 ms of confirmed depth following starvation. SYNC-03 keeps the existing wire rate and payload.

SYNC-04 regression (`tests/unit/own-car.test.ts`, set `MOTION_BENCH=1` for numbers): with identical uneven arrivals, the original client had eight own-car steps under 5 cm and a 0.810 m maximum. The revised client had zero such steps on either car and a 0.501 m upper bound. With a sustained 200 ms delay increase both still had nine short steps. At 60 FPS the clean control had zero. The test covers one controlled straight and cannot predict handset frame pacing.

SYNC-04 device check: open the [motion-trace build](https://albert-gil.github.io/RoadsterRace/?motionTrace) in iPhone Safari, play a private race, and tap **Save motion trace** immediately after a hitch. The download contains the last 600 rendered race samples, own seat index, per-seat horizontal displacement in metres, render interval, latest snapshot gap and age, and actual/target buffer depth in milliseconds. The trace stays on the device until shared.

SYNC-04 ability timing: enable the trace on each device to compare perspectives. Version 2 exports `samples` (up to 600) and `events` (up to 512) for the current race. On the pressing device, match `press`, `sent`, and private `reply` by sequence. The reply includes the authoritative tick and outcome. A last-beat countdown press can wait until GO before being sent. On either device, `snapshot` marks receipt of a room Hop or Thrust event. `shown` marks the first rendered frame observed with Hop flight or active Thrust. `rise` marks the first observed vertical increase over 1 mm during that Hop. `speed-increase` marks the first observed increase over 0.05 m/s in horizontal mesh speed during that Thrust. Slope, steering and pose correction also affect these measurements. Use round, seat and ability to follow events and compare elapsed times within each device. Device clocks have different origins. A short action can fall entirely between drawn frames, in which case the trace has no visual marker.

Prediction-only and rate changes must not alter race results: `pnpm test:legacy`, plus `pnpm typecheck`, `pnpm test`, `pnpm build`, and the duel playback / own-car / latency tests. Acceptance on a physical iPhone is that online cars stop jumping while Auto is allowed to sit on Low. A smoother picture from a higher graphics tier does not pass SYNC-04.

## Coordinated implementation and verification

Reuse the same traces and measures across SYNC-01 through SYNC-04. Rows 1–4 have local evidence in the benchmark above. Row 5 tracks final browser and handset acceptance.

| Order | Work and acceptance |
| --- | --- |
| 1 · Capture the failing motion (SYNC-04 baseline) | Replay the [review fixtures](../../reviews/2026-12-02-codex-race-smoothing.md#reproducing-the-measurements) at 30/60/120 render FPS with independent 20 Hz snapshots. Add ordinary cornering, a sustained delay step and recovery, a late stop, a bunched delivery after a server stall, flight and landing, contact and rejoin. Use the same server truth and inputs for each variant. Include the first ability press before any RTT sample, then a changed RTT mid-race. Record the displayed own and rival poses, frame interval, newest tick, displayed tick, buffer depth, coast/hold and actual physics events. Keep recording bounded and test-only. |
| 2 · Fix the client at 20 Hz (SYNC-02 then SYNC-01) | Advance one playback clock per room display. Use elapsed render time and gradual rate correction toward the target buffer depth. Regain buffer depth with a bounded slowdown after a lasting delay change. Rebuffer deliberately on a long stall and re-anchor once on resume. Reconcile ordinary own and rival pose errors over elapsed time, including lateral position, elevation and shortest-angle heading. Keep countdown, recovery, new-round and reconnect boundaries explicit. For a confirmed flight, sample horizontal motion between packet ticks and use transmitted elevation and vertical velocity to interpolate height. At the leading edge, allow a bounded projection within the same flight. End it on confirmed landing or recovery. Verify convergence for a stopped car, correct contact direction and no extrapolation through a teleport. Reuse the previous segment index, cache each authoritative projection once, and preserve the 4 m fallback. |
| 3 · Evaluate shared trajectories (owner direction) | Compare the corrected snapshot-only renderer against a route-guided renderer at the **same** 20 Hz. Give each client each locked driver's server-compiled geometry once after all drawings close. Key it by round, seat and route revision, reuse across laps, and send missing paths on rejoin. Cache one encoded copy per car on the server. Use a bounded, quantized polyline indexed by cumulative distance and branch/elevation identity where needed. Sample between two authoritative anchors along this path on clean bends so the car follows the curve. Start with positions/speed from the existing frame. Advance along the nearby route while confidence is high, keeping the lateral offset. On a slide, contact, flight or ambiguous fork, follow authoritative motion and reacquire near the last confirmed section. Include Hop/Thrust from confirmed ticks/events; a driver's input may give immediate local button feedback. Other phones learn the outcome from the room. Keep lines off the race screen. |
| 4 · Compare cost and select rate (SYNC-03) | At four seats, run matched Newport races on the same machine, one room and two simultaneous rooms, same seeds/inputs, topology, load, warm-up and repeated observation windows. Reuse `tools/duel-audit/run-duel-profile.mjs`, its summaries and the ordered latency proxy. Compare corrected 20 Hz and 30 Hz with a harness-only cadence setting. Try 60 Hz only if 30 misses the motion target and budgets justify it. Tag topology separately. Record physics step, frame-build/enqueue p95/p99, process CPU ms/s, event-loop lag, send backlog, receive-gap p99, `behindMs`, framed bytes/client and bytes/room/s. Compare phone frame times and visual traces as well. Attribute join/reconnect path bytes, decode time and peak memory separately from steady-state frames. Two rooms sharing a process must retain headroom; a rate-only change must work with the prior client and server. |
| 5 · Verify the winner (SYNC-04) | Run the existing full checks, real two-browser latency test and fixed-race equivalence across candidates. Add a 60 FPS target browser measurement of both actual meshes, retaining the 15 FPS test for command handling. Check 0, 50, 150 ± 40 and 250 ms RTT, plus the ordered delay-step case. On a physical iPhone, drive and observe from the second phone, compare the same straight, corner, Hop, Thrust, contact and recovery scenarios. Record actual FPS, tier, build, RTT and any remaining jump. Gate publication on paired evidence and the physical assessment. |

**Decision rules.** For the synthetic 30 m/s straight at 60 FPS the reference moves 0.50 m each frame. Require the control to retain that cadence within quantization tolerance, the delay-step trace to regain continuous motion in a stated, measured rebuffer window, and the late-stop correction to converge without a one-frame 1.47 m rewind. Track p95/p99 and worst excess displacement over reference travel per render interval, heading error, holds while moving, correction settling time and displayed error at the server's ability-application tick. Score genuine physics impulses and recovery separately. Report any skipped latency assertion when the browser misses its FPS target. Prefer the least costly candidate that meets the motion and command checks. If client-only corrections meet them, retain 20 Hz.

**Scaling and contract.** For `N` cars and recipients, full-state room egress grows approximately with snapshot rate × `N²`. A shared path of `B` bytes per car costs roughly `N × (N−1) × B` additional room bytes once if each seat already has its own copy; measure framing and retransmission on rejoin. Do not transmit raw strokes, pace timestamps or route geometry in recurring snapshots. Receivers can inspect supplied geometry even while it is hidden. Document that change to the current own-stroke-only contract before shipping. If shared paths win, version the new message/capability and test missing paths, stale rounds, duplicate delivery, reconnect and mixed builds with snapshot-only fallback. If route anchors require a new packed car field, follow the protocol bump rule. Count CPU/bytes from a measured four-seat run. Six/eight-seat modelling informs design only. B14 evidence, the ADR's 150 KB/s review threshold and Q11's 9.2 capacity decision retain their existing scope.

## Out of scope

Graphics tier caps, governor windows, render scale, changing Q11 (`DUEL_CAPACITY` stays 9.2), the 4 h soak, B32, and the Speed Cup rename. No physics, compiler, or track-version change. Do not start this plan's code in the approval turn.


### SYNC-02.1 — Trial a shorter rival playback buffer at 20 Hz

Paired round 3 phone traces matched one fired Hop and one fired Thrust by server tick. The driver saw movement 91 and 93 ms after pressing. The observer saw movement 74 and 89 ms after receiving the corresponding snapshot. Frame samples covered a later window, so the exact buffer depth during those actions is unknown.

- **SYNC-04.1** Retain a short window of frame samples around each ability in trace mode. Record snapshot arrival, displayed tick, actual buffer depth, frame interval and first visible motion. Compare elapsed time on each phone separately.
- **SYNC-02.2** Compare the current 100 ms base with an opt-in 80 ms base during steady delivery. Apply the trial to rivals only. Keep own-car prediction and flight timing on the control timeline. Use arrival variation and buffer starvation to restore the standard target when the network worsens. Slew between targets without jumping the display clock.
- **SYNC-04.2** Replay steady, uneven, bunched and sustained-delay cases at both settings. Compare near-stops, longest hold and largest correction at matched speed. On the same phones run 100 → 80 → 100 ms on Newport, with at least ten fired samples per ability per setting. Include a corner, late stop and landing. Report median and 95th-percentile snapshot-to-visible delay separately for Hop and Thrust.
- **SYNC-03.1** Proposed adoption gate: improve median rival delay by at least one 60 FPS frame (about 17 ms) for both abilities, preserve driver timing, and show no increase in near-stops or worst corrections on matched replays. Check phone traces for new hitches. Keep 20 Hz throughout this trial. Consider a separate 30 Hz comparison if the shorter buffer fails this gate.

The opt-in build uses [100 ms control](https://albert-gil.github.io/RoadsterRace/?motionTrace) and [80 ms trial](https://albert-gil.github.io/RoadsterRace/?motionTrace&duelRivalBuffer=80). Use the selected link on each device before joining. The trace identifies the selected setting as `rivalBuffer`. Its `abilitySamples` retain up to 350 ms before and 500 ms after each ability snapshot, with room for up to 4,800 frames. Save before switching rounds.

The 80 ms base engages after eight regular snapshots and low measured arrival variation. The rival clock advances gradually to the shorter target. A late gap or higher variation starts a gradual fallback. Both timelines sample the same snapshot history.

At 60 render FPS on the scripted straight, the trial moved the Hop marker 17 ms earlier and the Thrust marker 33 ms earlier with steady arrivals. Uneven and bunched delivery gave equal delays. A sustained 200 ms delay step produced nine near-stopped frames and a 150 ms hold on each setting. The largest steady step was 0.55 m during the trial clock's speed-up and 0.50 m on the control at 30 m/s. The scripted figures use displayed ability state. The handset trial and the adoption gate remain open.

The first trial release stopped at the Private Duels browser gate. At roughly 4 FPS, the 100 ms host showed three backward steps of 2.5–3.8 m on the circuit projection. The newer B32 run passed the latency case and stopped after the shared test server refused a new room at its eight-room admission limit. Earlier intro tests had closed browsers without a consented leave. The affected tests now release connected seats before closing. The lobby test reports the connection notice if room creation fails.

A deterministic replay shows the stopped own-car pose could correct back by 3 m in a single draw after a 310 ms gap. The renderer now caps this settle at 1 m per draw and still converges to the confirmed stop. A local low-FPS replay also measured a 2.95 m backward step while the server car was moving. For grounded travel, the display now limits backward motion along the previous visible heading to 0.25 m per rendered frame, preserving lateral corrections and authoritative recovery resets. The browser check measures continuous centreline projection and records speed and movement if the 1.5 m bound fails again. Snapshot frequency stays at 20 Hz. Handset A/B acceptance and the production capacity benchmark remain open.
