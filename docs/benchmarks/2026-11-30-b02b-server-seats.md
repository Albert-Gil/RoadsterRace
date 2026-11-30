# B02b, 2026-11-30: real room server with SDK clients at 4–8 seats

Plan [`private-multiplayer-2.md`](../plans/pending/private-multiplayer-2.md) §12 gate A (B02b); `/stats` fields from B31.
Tool: `node --experimental-transform-types tools/duel-audit/run-duel-profile.mjs` (forks a local room server with
`DUEL_MAX_SEATS=8`, an unlimited seat budget and room limit, then drives real Colyseus SDK clients; matrix via
`DUEL_AUDIT_MATRIX`, `DUEL_AUDIT_REPS=3`, 720 racing ticks, laps 3, practice lines 7 + 0.15 × seat s, alternating Hop
and Thrust presses). Raw per-room summaries: [`results/2026-11-30-b02b-server-seats.jsonl`](results/2026-11-30-b02b-server-seats.jsonl).

Machine: cloud sandbox, Intel Xeon @ 2.30 GHz, 2 vCPU, Node 22; server and clients on one host, loopback network
(`latency: local`). **Not Render**: Render Free gives 0.1 CPU (100 ms of CPU per second); absolute CPU here is only
comparable within this table. Server CPU is the server process's user + system CPU per wall second over each run's
window (from just before Start to the last frame: line compile, countdown and racing), from `/stats` cumulative counters.

| Circuit | Seats | Topology | Server CPU (ms/s) | Step mean / p95 (ms) | Frame build (ms) | Enqueue (ms) | Receive gap p99 / max (ms) | Client kbit/s (framing %) | Lag p99 over 10 ms resolution (ms) |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Newport Island | 4 | solo | 29.5 | 0.135 / 0.268 | 0.036 | 0.122 | 65.0 / 65.8 | 47.5 (1.4) | 1.00 |
| Newport Island | 6 | solo | 32.7 | 0.199 / 0.301 | 0.037 | 0.163 | 65.0 / 65.4 | 67.2 (1.0) | 0.96 |
| Newport Island | 8 | solo | 44.5 | 0.228 / 0.552 | 0.050 | 0.204 | 65.2 / 66.4 | 87.5 (0.8) | 1.00 |
| Golden Gate | 6 | solo | 32.9 | 0.273 / 0.378 | 0.038 | 0.159 | 65.1 / 65.6 | 66.9 (1.0) | 0.94 |
| LA Nights | 6 | solo | 61.5 | 0.242 / 0.469 | 0.043 | 0.159 | 65.0 / 65.8 | 67.3 (1.0) | 0.93 |
| LAX (stress) | 6 | solo | 167 | 1.397 / 1.966 | 0.047 | 0.170 | 65.2 / 66.8 | 62.2 (1.0) | 1.86 |
| Newport Island 6 + Newport Island 4 | 6 / 4 | concurrent | 59.5 (both rooms) | 0.143 / 0.282 | 0.027 | 0.111 | 64.9 / 65.6 | 67.2 / 47.5 (1.0 / 1.4) | 1.47 |

Medians of three repetitions. Frames are every third tick (50 ms); the 65 ms p99 receive gap is the room timer's
16.7 ms granularity plus scheduling, the same at every seat count. Bandwidth grows ≈ 10 kbit/s per added car per client.

Findings (verified on this machine): per-room step, frame build and enqueue grow modestly from 4 to 8 seats; no
frame gap exceeded 67 ms; lag stayed within 2 ms of the sampling interval. LAX is far heavier than the six-seat
candidates (≈ 5× Newport's CPU), consistent with its exclusion from the default seat budget. Not measured here:
Render's CPU quota and throttling, real network latency (run through `tests/duels/latency-proxy.ts` and set
`DUEL_AUDIT_LATENCY`), and the monitor's own cost on Render (`DUEL_LAG_MONITOR=0` turns it off for that comparison).

Next: B03b (six-car racing probe in the client), then B14 (gate A preflight on the live service, owner-run).
