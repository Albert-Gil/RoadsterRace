# SYNC-01.1b/c fallback own-car lead in bends and far off the line (2026-12-10)

[Plan](../plans/pending/online-prediction-refresh.md#private-driver-feel-compared-with-local-racing) ·
method and earlier numbers: [SYNC-04.3 baseline](2026-12-08-sync-04-3-parity-baseline.md) ·
harness [`own-car-parity.ts`](../../tools/duel-audit/own-car-parity.ts) ·
tests [`own-car.test.ts`](../../tests/unit/own-car.test.ts), [`own-car-parity.test.ts`](../../tests/unit/own-car-parity.test.ts).

## Scope

Owner prediction (`OwnPredictor`) has drawn your own car by default since 2026-12-08, and the baseline's findings 2
and 3 do not apply to it. This item fixes the **fallback** display (`OwnCarDisplay` in
[`src/duels/own-car.ts`](../../src/duels/own-car.ts)). It is still drawn when:

- the player turns prediction off (`?ownPredict=0`);
- no checkpoint has arrived yet;
- the target is more than 150 ticks (2.5 s) past the newest checkpoint;
- the predictor has switched itself off (six checkpoints in a row more than 0.5 m apart);
- the server sends no owner checkpoints.

The countdown, recovery and the finish keep their own paths. No race rules, wire protocol or server code changed.

## What changed

- **SYNC-01.1b, bends.** The lead used to move along the line at the car's speed. It now moves at the car's
  progress along its line, computed from the geometry at that moment rather than from frame-to-frame projection:
  - the velocity component along the line's direction (heading minus slip angle);
  - divided by 1 − κ·n (κ is the line's signed turn rate over ±2 m, n the car's offset towards the inside).

  On a straight, aligned with the line, this is exactly the car's speed.
- **SYNC-01.1c, far off the line.**
  - From 2 m off the line (`OFF_LINE_BLEND_M`) to 4 m (`OFF_LINE_WORLD_M`), the lead blends into a world-space lead:
    straight along the direction of travel, without the line's turn. A takeoff-lip hold still shortens it.
  - The easing between frames keeps its line-distance bookkeeping. Off the line, it turns a line distance into
    travel (× speed ÷ progress rate) from the newest lead target, instead of carrying the previous drawn pose
    along the line. Far from the line, that carry turned and slid the car.
  - The correction's expected pose uses the same mapping.
- **Harness.**
  - New per-frame `offLineM` (the local car's distance from its own line). Frames at least 3 m off the line are
    counted as off-line and left out of the straight and bend splits.
  - `reversalsWorld`: the drawn step against the local car's direction of motion. Far from the line a route
    distance is not well defined.
  - `offLine` totals.
  - The CLI guard now also runs on Windows (`pathToFileURL`).

## Results (offline harness, development PC, deterministic)

Same inputs as the SYNC-04.3 baseline (Newport, practice lines, own seat 0, 900 ticks, Hop 240, Thrust 480, Hop 720).
"Before" is `1d345f7` with only the harness metrics added. Raw summaries:

- [`results/2026-12-10-sync-01-1bc-parity-before.jsonl`](results/2026-12-10-sync-01-1bc-parity-before.jsonl)
- [`results/2026-12-10-sync-01-1bc-parity-after.jsonl`](results/2026-12-10-sync-01-1bc-parity-after.jsonl)

Fallback display, before → after. Travel error is in metres. "Off-line" is the travel error at least 3 m from the line.

| Scenario | Travel p95 | Straight | Bend | Off-line | Max step | Position p50 / p95 | Holds | Reversals (line / world) |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| gate, one car, aligned | 0.058 → **0.035** | 0.009 → 0.010 | 0.076 → **0.048** | — | 0.18 → 0.13 | 0.34/0.43 → 0.33/0.40 | 0 → 0 | 0/0 → 0/0 |
| four cars, aligned | 0.194 → **0.104** | 0.017 → 0.025 | 0.091 → 0.066 | 0.301 → 0.155 | 3.75 → **1.90** | 0.66/1.49 → 0.63/1.09 | 43 → 41 | 20/19 → **1/1** |
| four cars, 50 ms RTT | 0.198 → 0.117 | 0.039 → 0.040 | 0.113 → 0.103 | 0.323 → 0.170 | 3.33 → 1.28 | 0.73/2.06 → 0.65/1.64 | 46 → 43 | 20/14 → 1/2 |
| four cars, 150 ± 40 ms | 0.296 → 0.237 | 0.326 → 0.326 | 0.124 → 0.155 | 0.332 → 0.192 | 1.28 → 1.28 | 1.03/3.40 → 0.69/3.25 | 72 → 59 | 19/12 → 5/4 |
| four cars, 250 ms RTT | 0.200 → 0.152 | 0.131 → 0.099 | 0.078 → 0.111 | 0.337 → 0.191 | 1.27 → 1.27 | 2.68/5.58 → 2.70/5.58 | 47 → 39 | 22/11 → 5/4 |

- **Prediction path unchanged:** the five `predict-*` rows are byte-identical before and after.
- **Off-line reversals:** before, all 20 four-car reversals were off the line (10–11 m out after contacts near
  the tight bend, ticks 640–690). 19 of them were real backward steps in world space.
- **What remains:**
  - One world reversal at 0 ms (0.27 m, tick 656, 10.7 m off the line), and up to four at 150–250 ms
    (0.05–0.22 m). These are room corrections after contacts with rivals. Room truth wins, and the existing 0.25 m
    backward-step guard bounds them.
  - The 1.90 m maximum step at 0 ms is the landing at tick 775, in flight mode. The local car itself moves 2.9 m in
    that frame, so it is outside this item.
  - Higher bend errors at 150–250 ms: these splits now exclude off-line frames, so they are not directly comparable
    with the baseline's column. Overall travel p95, holds and reversals improve in every scenario.

## Exit gate (plan, owner-approved 2026-12-10)

| Gate | Target | Result |
| --- | --- | --- |
| Bend p95, gate | ≤ 0.04 m | **0.048 m, missed** (from 0.076 m) |
| Straight p95, gate | ≤ 0.02 m | 0.010 m ✓ |
| Reversals, four cars aligned | 0 | 1 (line), 1 (world), from 20/19 |
| Holds | not above before | ✓ in every scenario |
| Prediction path | identical | ✓ |
| Four-car straight p95, aligned | (not a gate) | 0.017 → 0.025 m: a mild rise within the contact race |

**Accepted 2026-12-12 (owner Q16 A)** at the measured values: gate bend p95 0.048 m and at most one aligned
reversal (line and world). SYNC-01.1d tightened [`own-car-parity.test.ts`](../../tests/unit/own-car-parity.test.ts)
to these bounds (from 0.050 m and two reversals); the harness rounds metrics to 3 decimals.

## Alternatives measured and not kept

Each was run on the gate, four-car aligned and 250 ms scenarios:

- **Curvature window ±1/±4/±6 m:** gate bend 0.046–0.050 m, no gain.
- **Offset turned by the car's yaw rate (`steeringRate`) instead of the line's turn:**
  - Gate bend 0.020 m, overall 0.015 m: this meets the original SYNC-01.1 target.
  - But four-car straights rose to 0.036 m and holds to 48 (more than before). In contact races the heading also
    changes on the slide path, outside `steeringRate`.
  - Hybrids did not resolve this:
    - yaw only when not drifting: gate bend 0.041 m;
    - the average of yaw and line turn: gate bend 0.027 m, but holds 46;
    - yaw only when close to the line turn: no gain.
- **No slip term:** off-line world reversals 4, holds lower, off-line error 0.278 m. **No curvature factor:** gate
  bend unchanged at 0.076 m, 13 world reversals. Both terms are needed.

The yaw-rate variant is the candidate if the owner wants the gate's bend target ahead of contact-race holds.

## Not measured

- Live browsers or phones on the fallback path. The duel suite's latency spec ran with prediction off and on; see
  the handoff for the results.
- Frame cost: three extra `sampleRoute` calls per update on one car. This was not profiled.
