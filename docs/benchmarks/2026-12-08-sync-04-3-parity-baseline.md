# SYNC-04.3 local parity baseline and SYNC-01.1 zero-lead hold (2026-12-08)

[Plan](../plans/pending/online-prediction-refresh.md#private-driver-feel-compared-with-local-racing) ·
harness [`own-car-parity.ts`](../../tools/duel-audit/own-car-parity.ts) ·
tests [`own-car-parity.test.ts`](../../tests/unit/own-car-parity.test.ts).

## Method (offline, deterministic; verified by running it)

The harness runs one Newport (`coastal-launch`) race twice on the same inputs.

- **Inputs:** practice lines, four cars (own seat 0, grid rotation 0), 900 ticks (15 s). Hop at tick 240, Thrust
  at 480, Hop at 720; the race includes straights, bends and two landings.
- **Local:** the game's loop. 60 Hz steps; the drawn frame interpolates previous → current, so it shows one tick
  behind; a press applies at the next step.
- **Private:** a room running the same rules (the same simulation, since inputs are equal).
  - Frames go out every 3 ticks, packed and unpacked as on the wire, over one in-order link with a fixed one-way
    delay and optional jitter.
  - The client draws your car exactly as `main.ts` does: `FramePlayback`, `sampleCarPose`, `sampleFlight`,
    `OwnCarDisplay` with `aheadOf`, and the one-way time measured from ability replies (0 until the first reply).
  - The private driver presses one nominal one-way time earlier, so the room applies the press at the same tick.
- **Pairing by simulation tick.** At client time t, local shows tick t − 1. The private display aims at the room
  tick where a press sent now lands, so its ideal is the local pose one nominal one-way time later. At 0 ms the two
  are identical.
- **Frames:** 60 FPS on exact timestamps, so there is no trace-sampling jitter. Frame intervals are saved per frame
  (`--frames out.jsonl`).
- **Metrics:**
  - per-frame travel error: |drawn step − ideal step|, split by straight or bend (route curvature > 0.01 /m);
  - position and heading error;
  - holds (drawn step < 25 % of local while local moves ≥ 5 cm);
  - reversals (drawn route distance falls > 5 cm);
  - display mode switches;
  - press-to-first-drawn Hop rise (+5 cm) or Thrust speed-up (+3 % per-frame travel), on each driver's own clock.

Run: `node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/duel-audit/own-car-parity.ts`.
Raw summaries:
- before: [`results/2026-12-08-sync-04-3-parity-before.jsonl`](results/2026-12-08-sync-04-3-parity-before.jsonl), current main;
- after: [`results/2026-12-08-sync-01-1-parity-after.jsonl`](results/2026-12-08-sync-01-1-parity-after.jsonl), with SYNC-01.1.

## Results

Travel error is in metres; responses are in ms, local / private. "gate" is one grounded car with no presses and
aligned arrivals: the SYNC-01.1 replay, matching the earlier Codex experiment.

| Scenario | Version | Travel p95 | Straight / bend p95 | Travel max | Position p50 / p95 | Holds / reversals | Mode switches | Hop, Thrust, Hop |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| gate, aligned 0 ms | before | 0.075 | 0.023 / 0.083 | 0.335 | 0.34 / 0.81 | 6 / 0 | 6 (lead ↔ buffer) | — |
| gate, aligned 0 ms | **after** | **0.058** | **0.009** / 0.076 | 0.183 | 0.34 / 0.43 | **0 / 0** | **0** | — |
| four cars, aligned 0 ms | before | 0.203 | 0.050 / 0.257 | 3.75 | 0.66 / 1.49 | 45 / 20 | 8 | 33/33, 50/17, 33/50 |
| four cars, aligned 0 ms | after | 0.194 | 0.029 / 0.260 | 3.75 | 0.66 / 1.49 | 43 / 20 | 4 (flights only) | 33/33, 50/17, 33/50 |
| four cars, 50 ms RTT | both | 0.198 | 0.045 / 0.260 | 3.33 | 0.73 / 2.06 | 46 / 20 | 4 | 33/92, 50/42, 33/92 |
| four cars, 150 ± 40 ms | both | 0.296 | 0.282 / 0.296 | 1.28 | 1.03 / 3.40 | 72 / 19 | 4 | 33/208, 50/8, 33/192 |
| four cars, 250 ms RTT | both | 0.200 | 0.129 / 0.275 | 1.28 | 2.68 / 5.58 | 47 / 22 | 4 | 33/292, 50/58, 33/292 |

At non-zero delay, SYNC-01.1 changes nothing: the lead never reaches exactly zero there.

## Findings

1. **Zero-lead switching (fixed by SYNC-01.1).** With aligned arrivals, the frame drawn exactly at an arrival had
   lead 0. The display dropped to the buffered pose for one frame and returned: 6 switches and 6 holds in 15 s.
   It now holds the lead at the newest confirmed pose. The countdown, which never starts on the lead, flight,
   recovery and the finish are unchanged.
2. **Bends: the lead extrapolates at car speed, not route progress (open).**
   - Off-line or in a bend, the car's progress along its line differs from its speed. Example: 0.92 m per 50 ms at
     20.07 m/s.
   - Each new frame therefore corrects the lead by about 0.08 m: a 3-frame saw-tooth, bend p95 0.076 m.
   - **This is why the SYNC-01.1 gate is only partly met.** Switches are 0 ✓ and straights 0.009 m ✓, but the
     overall p95 is 0.058 m, against a target of ≤ 0.02 m.
   - A trial extrapolating at the observed progress rate (blended over two frames) cut bends to 0.050 m. It also
     raised straights to 0.024 m (projection noise), so it was not kept.
3. **Car far from its own line (open).** With four cars on near-identical lines, contacts pushed the own car about
   10 m off its line near a tight bend (ticks 640–670). Route distance then advances 3–5× faster than speed, and
   moving the pose along the line with a 10 m offset produces drawn reversals of up to 1.4 m (about 20 per race),
   while the local car moves forward. The route-distance display assumes the car is near its line.
4. **Response on the driver's clock.**
   - Hop: local 33 ms in every case. Private: 33–50 ms aligned, 92 ms at 50 ms RTT, about 200 ms at 150 ms, 292 ms
     at 250 ms. The private display waits for the room's confirmed flight. This is the gap SYNC-01.3/01.4 (shared
     owner physics, predicted Hop) would close.
   - Thrust: private 8–58 ms against local 50 ms. Not comparable yet: lead corrections trigger the 3 % speed-up
     threshold early.
5. **Simulation-tick pairing confirms identical inputs:** both runs are one simulation. Remaining errors are display
   choices, not divergence.

## Next (proposed, not done)

- **SYNC-01.1b:** a smoother progress estimate for the lead in bends, without adding straight-line noise. For example,
  use route geometry (curvature and lateral offset), not frame-to-frame projection.
- **SYNC-01.1c:** when the car is far from its own line (more than a few metres), lead in world space along its heading,
  not by route distance.
- Then reassess against the plan's decision point before SYNC-01.2–01.5. The Hop response gap (finding 4) is the
  case for predicting the owner's own physics.

## SYNC-01.2–01.5 owner prediction (trial flag, same day)

**What was built (verified by tests and the harness):**

- **01.2 Owner checkpoint.** `RaceSimulation.checkpoint()` / `restore()` (`CHECKPOINT_VERSION` 1) carries:
  - the full `RaceState`;
  - queued presses;
  - safe-distance, stuck, collision, progress, flight and recovery history;
  - grid and lap-incident state.

  Restored after a JSON round trip mid-flight (tick 250), mid-corner, under Thrust and after the second Hop, it
  matches uninterrupted physics **bit-exactly through the finish** (`own-predictor.test.ts`). One message is about
  770 bytes in MessagePack (993 bytes JSON). At one per frame (20 Hz) that is about 15 KB/s per opted-in seat; the
  frames themselves are about 6 KB/s. SYNC-04.4 can reduce this rate if needed.
- **01.3 Shared owner physics.**
  - [`OwnPredictor`](../../src/duels/own-predictor.ts) steps your car with the shared 60 Hz rules beside a finished
    stand-in, so it uses the multi-car rules without resolving contacts.
  - It draws from the room's newest checkpoint at the lead's target tick, interpolating previous → current as the
    local game does.
  - The room opts a client in by the join option `ownCheckpoint` and sends `own` after each frame
    (`server/duel-room.ts`). Older clients and servers fall back to the existing display.
- **01.4 Predicted Hop and Thrust.**
  - A press applies at the next predicted step and the sequenced command is sent once, as before.
  - Each new checkpoint restores and replays outstanding presses once. A press the room confirms moves to the tick
    it applied; one the room refuses is dropped.
  - The client sends no duplicate commands. Abilities' sounds still come from room events.
- **01.5 Boundaries.**
  - The room's countdown, recovery and finish keep the existing display, and so does prediction more than 45 ticks
    past the newest checkpoint (150 ticks, 2.5 s, since the CI run #325 fix the same day).
  - Corrections up to 3 m blend over about 80 ms; larger ones snap.
  - The predictor resets on a round change, a rejoin or a new route.
  - It turns itself off if six checkpoints in a row disagree by more than 0.5 m (for example, a line compiled
    differently).
- **Trial switch:** `?ownPredict=1` turns it on for that browser (`?ownPredict=0` turns it off); off by default.

**Matched replay, candidate vs current** (raw: [`results/2026-12-08-sync-01-predict-parity.jsonl`](results/2026-12-08-sync-01-predict-parity.jsonl)):

| Scenario | Travel p95, current → predicted | Reversals | Hop response, local / current / predicted (ms) |
| --- | --- | --- | --- |
| gate, aligned, one car | 0.058 → **0.002** m | 0 → 0 | — |
| four cars, aligned 0 ms | 0.194 → **0.012** m | 20 → **0** | 33 / 33–50 / 17 |
| four cars, 50 ms RTT | 0.198 → **0.013** m | 20 → **0** | 33 / 92 / 8 |
| four cars, 150 ± 40 ms | 0.296 → **0.042** m | 19 → **0** | 33 / 192–208 / 8–25 |
| four cars, 250 ms RTT | 0.200 → **0.048** m | 22 → **0** | 33 / 292 / 8 |

- **Gates met in the replay:** SYNC-01.1's gate (zero switches, travel p95 ≤ 0.02 m) is met by the candidate.
  Eligible Hops begin within one rendered frame of local. Findings 2 and 3 (bends and far-off-line reversals) no
  longer apply on the candidate path.
- **Remaining:**
  - About 30 holds and a 1.3–2.7 m maximum step, where room contacts correct the prediction (truth wins).
  - At 250 ms the position lags the ideal by about 2.6 m, because `aheadOf` caps the extra lead at 100 ms.
- **Browser:** `latency.spec` with `DUEL_OWN_PREDICT=1` passed with prediction active on every press and no
  backward step above 1.5 m.
- **Not done:** SYNC-04.4 (cost and two-room profiling) and SYNC-04.5 (iPhone comparison, ten Hops and ten Thrusts
  per variant, owner acceptance before any default change).

**Default on (owner decision, 2026-12-08).** Owner prediction is on by default; `?ownPredict=0` turns it off per browser.
Checkpoints now go out every 2nd frame (10 Hz, `OWN_CHECKPOINT_FRAMES`, about 7.7 KB/s per seat). In the matched
replay, every 1st, 2nd or 3rd frame measured the same: travel p95 0.013/0.040–0.042/0.048 m at 50/150 ± 40/250 ms,
no reversals, and the same Hop response. SYNC-04.5's iPhone acceptance was waived by the owner's decision.
SYNC-04.4 (cost on the live server) remains.
