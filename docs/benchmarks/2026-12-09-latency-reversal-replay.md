# Why the host's car went backwards in CI run #333 (offline replay, 2026-12-09)

Open question from [CI run #333](../../AI_HANDOFF.md): in the duel latency spec the room's own car moved back about
9 m along its line over 1.5 s (no recovery, no predicted contact), and the display followed it.

**Answer (verified offline):** a spin into the sand after back-to-back Thrusts, not a car contact or a netcode fault.

## Method

[`tools/duel-audit/replay-latency-reversal.mjs`](../../tools/duel-audit/replay-latency-reversal.mjs) replays the spec's
race in the room's own `LocalRace`: both seats on the coastal-launch centreline line (55 points over 6 s, as
`tests/duels/draw.ts` draws it), one lap, the host pressing Hop + Thrust about 1.5 s in and then Thrust six times
400 ms apart, over 40 press timings (± 12 ticks).

## Results

- Across 40 replays, 15 contain one or more reversals, for 20 episodes in total. The host's distance along its own
  line falls by more than 1.5 m within 1.5 s around 165-210 m (the hairpin), with **zero car contacts** in the episodes.
- One replay traced tick by tick: after the six Thrusts the car reaches the hairpin too fast, slides with a slip angle
  of 1.6–1.9 rad (about 95–110°) on sand for about 5 s at 6–14 m/s. While it slides across the inside of the hairpin,
  its nearest point on its own line jumps to the far side of the hairpin (170 → 208 m) and then slides back along it,
  which reads as travelling backwards.
- The same race with no presses, or with only the first Hop + Thrust, never slides (maximum slip 0.31–0.37 rad, no sand)
  and finishes in 17.0–17.9 s; with all the test's presses it finishes in 21.7 s.

| Presses | Maximum slip | Ticks on sand | Finish |
| --- | --- | --- | --- |
| None | 0.31 rad | 0 | 17.92 s |
| Hop + Thrust once | 0.37 rad | 0 | 16.95 s |
| The spec's eight presses | 1.91 rad | 287 | 21.70 s |

## What this means

- The replay establishes a reversal in the room car's projected line distance. The browser check measures the mesh
  and room displacements along the same world-space axis and bounds any extra backward travel in the display.
- No netcode change is needed. Whether a roughly 110° slide into the sand after repeated Thrusts into a hairpin is the
  intended handling is a game-design question for the owner (handling rules unchanged here).
