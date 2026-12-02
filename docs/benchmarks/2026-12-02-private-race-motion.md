# Private Race motion and snapshot cadence

2026-12-02 · Windows development PC · 60 Hz authoritative simulation. See the [motion review](../reviews/2026-12-02-codex-race-smoothing.md) and [SYNC plan](../plans/pending/online-prediction-refresh.md).

## Rendering traces

The unit suite replays the delayed 30 m/s straight at 30, 60 and 120 FPS with a sustained 200 ms delay increase. A one-time buffer refill restores motion. From the second second onward, each sampled step stays within 11% of the reference speed in all three cases. The late stop initially changed the rendered rival position by 1.47 m in 1 ms. Reconciliation limits that initial step to under 0.07 m in the test and settles at the confirmed position. Recovery still snaps. Other fixtures cover lateral and heading corrections, low-FPS own-car lead, landing, and between-packet confirmed flight.

The two-browser 150 ±40 ms latency test completed a race and sampled both visible car meshes. Software rendering reached 5.3 FPS. The median displayed position error at ability application was 17.0 ticks, compared with 29.8 ticks for the buffered pose. The test’s ≤3-tick target only applies at ≥12 FPS, so this run did not exercise that assertion. The render-rate trace and physical device checks remain separate.

## Shared path trial

Replay a four-car, 900-tick `LocalRace` on Newport Island with practice strokes at 7.00, 7.15, 7.30 and 7.45 s. Issue Hop to seat index 1 at ticks 204 and 540, and Thrust to seat index 2 at 120 and 460. Save car poses before each step. Use every third or second tick as the authoritative anchors and judge reconstruction at omitted ticks from 180 onward. Exclude airborne samples, recoveries between anchors, endpoint drifting and endpoint path offsets above 2 m. The path variant projects anchors onto their own compiled route, linearly interpolates their distance (wrapping at the seam) and lateral offsets, then samples the corresponding curve. Coordinates are unquantized. This compares clean ground reconstruction once bracketing snapshots exist.

| Rate | Scored poses | Linear p95 / p99 / max | Path p95 / p99 / max |
| --- | ---: | ---: | ---: |
| 20 Hz | 1,254 | 8.7 / 10.7 / 24.0 mm | 6.3 / 9.6 / 20.4 mm |
| 30 Hz | 941 | 4.4 / 7.7 / 18.6 mm | 4.5 / 7.9 / 13.7 mm |

Keep the current own-stroke-only message contract for this change. The limited benefit on this fixture does not justify sending rival geometry yet. Revisit with a harder circuit or measured cornering error after handset testing.

## Snapshot cadence trial

Run the existing `tools/duel-audit/run-duel-profile.mjs` harness with `DUEL_AUDIT_MATRIX="coastal-launch:4,coastal-launch:4+coastal-launch:4"`, `DUEL_AUDIT_TICKS=420`, `DUEL_AUDIT_REPS=2`, and voice off. Use the normal cadence, then run a local server copy replacing the divisor in `(this.countdown||this.race.tick)%3===0` with 2. The same SDK workload records received message sizes plus WebSocket framing, excluding TCP/IP and compression. Local browser and unit processes competed for CPU, and process timings varied between repeats. Treat size as the comparison and timings as descriptive only.

| Cadence | Topology | Client downstream | Receive gap p99 across room samples | `behindMs` |
| --- | --- | ---: | ---: | ---: |
| 20 Hz | One room | 47.4–47.7 kbit/s | 99.82–113.12 ms | 0 |
| 20 Hz | Two rooms | 47.4–47.7 kbit/s | 75.12–88.91 ms | 0 |
| 30 Hz | One room | 69.3 kbit/s | 55.52–66.46 ms | 0 |
| 30 Hz | Two rooms | 69.3 kbit/s | 55.31–66.29 ms | 0 |

The four-seat 30 Hz trial adds about **46%** to client snapshot traffic. The render fix works at 20 Hz and the Newport reconstruction trial shows a small geometric change at 30 Hz. Retain 20 Hz. These short local runs do not establish Render Free headroom, WAN receive gaps, phone smoothness or higher-seat capacity.
