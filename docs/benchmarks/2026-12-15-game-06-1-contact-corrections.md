# GAME-06.1 own-car smoothness with the three-second ghost start (2026-12-15)

[Plan](../plans/pending/starting-ghost-duration.md) · harness [`own-car-parity.ts`](../../tools/duel-audit/own-car-parity.ts) ·
earlier record: [SYNC-01.1b/c](2026-12-10-sync-01-1bc-fallback-lead.md)

Deterministic offline replay on the development PC: Newport, four cars, own seat 0, 900 ticks, Hop 240, Thrust 480,
Hop 720. "Before" is `7bc114f`. The owner chose to keep the accepted limits and improve the display (2026-12-15).

## Cause

The own car's first collision in this replay moves from tick 720 (five-second ghost) to tick 325 (three seconds).

- **Prediction.** The predictor learns of a contact only from the room's owner checkpoint, sent every third frame, so
  it drove on the old path for up to 150 ms more than the network delay.
- **Fallback display.** More than 4 m off its line it still eased by route distance. There that distance jumped by up
  to 1.4 m while the car moved 0.16 m, and the drawn car fell up to 2.8 m behind with no network delay.

## Changes

- `ownCheckpointDue` (`src/duels/own-predictor.ts`): the room also sends the owner checkpoint with every frame for
  0.25 s after that car touches a car or barrier. Windows of 0.1 to 3 s measured about the same.
- `OwnCarDisplay` (`src/duels/own-car.ts`): far off the line the drawn car follows the car itself, and may not step
  back along the line. A confirmed takeoff no longer freezes the car for one drawn frame.

## Results at three seconds, before → after

| Scenario | Travel error p95 (m) | Reversals, line / world | Holds |
| --- | --- | --- | --- |
| Predicted, aligned | 0.016 → 0.012 | 0/0 → 0/0 | 42 → 42 |
| Predicted, 50 ms | 0.023 → 0.016 | 0/0 → 0/0 | 49 → 49 |
| Predicted, 150 ± 40 ms | 0.050 → 0.039 | 0/0 → 0/0 | 45 → 43 |
| Predicted, 250 ms | **0.057 → 0.037** | 0/1 → 0/0 | 49 → 49 |
| Fallback, aligned | 0.116 → 0.071 | **6/6 → 0/0** | **45 → 42** |
| Fallback, 50 ms | 0.147 → 0.088 | 6/7 → 1/0 | 52 → 43 |
| Fallback, 150 ± 40 ms | 0.230 → 0.175 | 6/8 → 0/0 | 67 → 61 |
| Fallback, 250 ms | 0.159 → 0.106 | 6/5 → 1/0 | 53 → 49 |

Unchanged limits: predicted p95 0.050 m and 0 reversals; fallback aligned 1 reversal and 43 holds. The reference car
itself scores 42 holds in the aligned replay, because far off the line a hold is partly a projection effect.

## Cost

Four-car, three-lap races on Newport, Golden Gate and Santa Monica with Hop and Thrust presses (10–44 contacts): 8–29%
more owner checkpoints per race, and at most 15.2 per second over any 10 s (6.7 before). Building and judging them took
28–59 ms in total over races of 65–145 s.

Not measured: live bandwidth and CPU on Render, and phones.
