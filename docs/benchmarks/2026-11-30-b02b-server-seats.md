# B02b, 2026-11-30: real room server with SDK clients at 4–8 seats

Plan [`private-multiplayer-2.md`](../plans/pending/private-multiplayer-2.md) §12 gate A (B02b); `/stats` fields from B31.
Tool: `node --experimental-transform-types tools/duel-audit/run-duel-profile.mjs` (forks a local room server with
`DUEL_MAX_SEATS=8` with `DUEL_ALLOW_EIGHT_SEATS=1`, an unlimited seat budget and room limit, then drives real Colyseus SDK clients; matrix via
`DUEL_AUDIT_MATRIX`, `DUEL_AUDIT_REPS=3`, 720 racing ticks, laps 3, practice lines 7 + 0.15 × seat s, alternating Hop
and Thrust presses). Raw per-room summaries: [`results/2026-11-30-b02b-server-seats.jsonl`](results/2026-11-30-b02b-server-seats.jsonl).

Machine: cloud sandbox, Intel Xeon @ 2.30 GHz, 2 vCPU, Node 22; server and clients on one host, loopback network
(`latency: local`). **Not Render**: Render Free gives 0.1 CPU (100 ms of CPU per second); absolute CPU here is only
comparable within this table. Server CPU is the server process's user + system CPU per wall second over each run's
window (from just before Start to the last frame: line compile, countdown and racing), from `/stats` cumulative counters.

| Circuit | Seats | Topology | Server CPU (ms/s) | Run means: step / frame build / enqueue (ms) | Receive gap p99 (median) / worst max (ms) | Est. race downstream kbit/s per client | Worst lag p99 over 10 ms resolution (ms) |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Newport Island | 4 | solo | 21.8 | 0.118 / 0.039 / 0.118 | 65.1 / 67.0 | 47.4 | 1.63 |
| Newport Island | 6 | solo | 34.5 | 0.158 / 0.032 / 0.132 | 65.2 / 65.9 | 66.7 | 1.11 |
| Newport Island | 8 | solo | 41.9 | 0.271 / 0.039 / 0.192 | 64.9 / **124.6** | 86.0 | 1.46 |
| Golden Gate | 6 | solo | 32.8 | 0.193 / 0.034 / 0.146 | 65.1 / 66.0 | 66.5 | 0.99 |
| LA Nights | 6 | solo | 50.1 | 0.191 / 0.032 / 0.111 | 64.8 / 66.4 | 67.8 | 0.91 |
| LAX (stress) | 6 | solo | 149.2 | 1.295 / 0.040 / 0.144 | 65.2 / 66.9 | 67.0 | 2.03 |
| Newport Island 6 + Newport Island 4 | 6 / 4 | concurrent | 44.0 (both rooms) | 0.124 / 0.026 / 0.096 (shared) | 65.0 / 65.8 | 66.8 / 47.5 | 1.75 |

Medians of three repetitions except the worst values. Revised after review
[`2026-11-30-codex-b02b.md`](../reviews/2026-11-30-codex-b02b.md): step, frame-build and enqueue are means over each
run's own samples (cumulative `/stats.totals` diffed across the run; concurrent rooms on one circuit share them);
bandwidth is an **estimate** of downstream WebSocket bytes (payload + frame header; no TCP/IP, compression or
fragmentation) over the racing window only; gaps report the worst raw maximum. Enqueue is the synchronous serialise
and send call, not delivery.

Findings (this machine only): Newport rises from 21.8 to 41.9 ms/s CPU from 4 to 8 seats; six-seat LAX is about 3×
six-seat LA Nights and 4× six-seat Newport. Receive gaps stay at the 50 ms frame interval plus timer granularity, but
one eight-seat repetition had a 125 ms gap, so eight seats need more runs before any conclusion. Race bandwidth is
≈ 10 kbit/s per added car per client. Not measured here: Render's CPU quota and throttling, real network latency
(`tests/duels/latency-proxy.ts` with `DUEL_AUDIT_LATENCY`), and the lag monitor's own cost on Render
(`DUEL_LAG_MONITOR=0`). Local data does not clear gate A or B.

Next: B03b (six-car racing probe in the client), then B14 (gate A preflight on the live service, owner-run).
