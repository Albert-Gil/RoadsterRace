# Private Race motion between server updates

Reviewed `f1ad9ea` on 2026-12-02. The owner reports repeated position jumps in ordinary online races. These traces reproduce ways the shipped display code can generate them. We have no capture from the reported phone that identifies which occurred there.

## Findings

| Priority | What happens | Evidence and action |
| --- | --- | --- |
| High | A lasting increase in delivery delay can leave the opponent display advancing only on packet arrival. A faster arrival can also advance the playback clock abruptly. | `src/duels/playback.ts:34` moves the clock origin later by at most 0.02 ms per packet, or 0.4 ms per second at 20 Hz. At a constant 30 m/s the delay-step trace held **40 of 60 render frames**, then advanced up to **1.50 m** at once. The control advanced **0.50 m on every frame**. Drive a monotonic render clock from elapsed time and regulate its distance behind the newest tick. Refill after starvation and reset on rejoin. |
| High | An opponent can step backwards when a late update contradicts the last coast. | `src/duels/playback.ts:56`, `src/main.ts:639`. A late braking snapshot moved the drawn car from **7.47 m to 6.00 m in 1 ms**. The existing coast test asserts tick continuity with empty car arrays. Reconcile the rendered position and heading on ordinary corrections, with explicit breakpoints for recovery, new rounds and other teleports. Keep a bounded coast. |
| High | SYNC-01 eases distance along the line. Sideways and angular corrections can still appear in a single frame. Confirmed flight uses the newest packet pose on every render. | `src/duels/own-car.ts:113–139`. A 3 m cross-track correction produced a **2.98 m** position change in 16 ms. With 20 Hz flight snapshots and 60 Hz rendering, six successive horizontal steps were **0, 0, 1.498, 0, 0, 1.498 m**. Retain the grounded route lead and takeoff guard. Smooth ordinary residual position and shortest-angle heading. Sample confirmed flight continuously and reconcile at landing. Keep recoveries authoritative. |
| Medium | Repeated route searches spend client work at render frequency and would multiply if applied to every rival. | `src/duels/own-car.ts:16–28,78–82,109–117`. Steady own-car lead invokes four full segment loops per render, including for an unchanged authoritative position. The Newport fixture has 503 route points. Cache the server projection per new pose/tick, search a bounded range around its segment, and fall back to the global search when the existing 4 m rule could change the result. Benchmark before claiming a speedup. |
| Medium | The current latency suite can pass while the field visibly steps. | `tests/duels/latency.spec.ts:23–92` caps rendering at 15 FPS, checks own-car error around presses, and polls own progress at 100 ms. That misses much of the 50 ms packet cycle and never scores a rival's displayed pose. Keep the existing command/finish coverage. Add deterministic render-rate traces and a browser check of the actual own and rival meshes. |

The own-car buffered pose in `src/main.ts:1128–1134` also bypasses the rival path's recovery-count guard. Cover the first **visible** post-recovery frame and a rejoin in the browser test. Hidden cars during recovery make the arithmetic alone insufficient to establish a visible defect.

## Reproducing the measurements

The probes imported the real `FramePlayback` and `OwnCarDisplay`. Their source, the render entry point and both unit suites matched the GitHub blob IDs. Coordinates below are in metres, times in milliseconds.

- Feed ticks `3*k` at `50*k` with x equal to half the tick. Sample from t=0 at 60 FPS using the renderer's linear position interpolation. Starting at k=20, add 200 ms to every arrival. Count the 60 steps ending on render indices 121–180. Removing that delay change produces the control.
- For the brake, deliver ticks 0, 3, 6, 9, 12 at t=1000 through 1200 with x equal to half the tick. Sample at 1349, then deliver tick 15 at 1350 with x still 6. Sample again. Both traces preserve transport order. A late packet can be obsolete for rendering even over a reliable WebSocket.
- For lateral motion, compile Newport's 7 s practice line. Update the grounded display at route distances 100 and 100.48 at t=0 and 16, with speed 30 and lead 50. Offset the second position 3 m along the route normal. For flight, use the same route and speed with one confirmed airborne pose every third render, advanced 1.5 m each broadcast. These are controlled inputs, not measured frequencies in a live room.
- The existing own-car and playback suites passed all **15 tests** on this source. Their coverage and the reported defect are compatible.

## What to keep and what to change

Keep the authoritative 60 Hz room, full quantized snapshots, confirmed ability outcomes and tick-based interpolation. The 50 ms coast bounds the time spent guessing. It does not bound the discrepancy with an unexpected contact or stop. The useful online-game pattern is to draw continuously on the client's clock and reconcile with authority. For this game, a pre-drawn path is an inexpensive predictor of direction between authoritative anchors. It cannot determine the result of a Hop, Thrust, skid or contact. [Snapshot interpolation](https://www.gafferongames.com/post/snapshot_interpolation/) · [Mirror's tested playback approach](https://mirror-networking.gitbook.io/docs/manual/components/network-transform/snapshot-interpolation) · [Client prediction and server reconciliation](https://www.gabrielgambetta.com/client-side-prediction-server-reconciliation.html)

The server currently retains everyone's route and sends only the seat's own stroke on sync (`server/duel-room.ts:294`, [Private Duels](../PRIVATE_DUELS.md)). The owner's shared-trajectory idea fits after drawing locks. Compare ordinary pose interpolation against a one-time compiled racing path per car on identical traces. The latter discloses the planned geometry to the receiving client even if the line is hidden. A short future segment exposes less but adds repeated sends. The [implementation sequence and decision gates](../plans/pending/online-prediction-refresh.md#coordinated-implementation-and-verification) cover this trade-off, compatibility and cost.

## Review disposition

The playback change addresses the clock, late-coast correction, own-car movement and route-search findings. The latency suite samples both actual meshes and checks continuity across visible frames with recovery markers. The [paired trials](../benchmarks/2026-12-02-private-race-motion.md) support keeping 20 Hz and the current own-stroke contract. Handset acceptance is pending.
