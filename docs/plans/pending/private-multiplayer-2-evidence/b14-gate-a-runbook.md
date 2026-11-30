# B14 gate A preflight: owner runbook (live service, quiet hours; Q9)

Plan [§12 gate A](../private-multiplayer-2.md). Claude cannot reach Render; the owner runs these steps. Production
stays at four seats except during the run.

**Before:** gate A's code items are merged (B06, B07, B09, B10, B12, B13, B31, B02b, B03b) and the release is live
(`/health` shows protocol 6 and `maxSeats`). Pick a quiet hour; live rooms may be refused or slowed while it runs.

1. **Baseline (5 min, flag off).** Open `https://<room-service>/stats` twice, 5 minutes apart, with no rooms open. Note
   `process.cpuMsPerSecondNow`, `process.lagExcessP99MsNow`, `process.cpuTotalMs`, `process.monotonicMs`.
2. **Enable six seats.** In Render → the room service → Environment, set `DUEL_MAX_SEATS=6` (keep `DUEL_SEAT_BUDGET`
   and `DUEL_LARGE_ROOMS` unset). Save; Render restarts the service. Check `/health.maxSeatsByCircuit`:
   `coastal-launch` and `golden-gate` show 6, `la-nights` 4.
3. **Run the workload** from the PC (PowerShell, repository folder; ≈ 5 minutes):
   ```
   $env:DUEL_AUDIT_ORIGIN="https://<room-service>"; $env:DUEL_AUDIT_LATENCY="pc-to-render"
   $env:DUEL_AUDIT_MATRIX="coastal-launch:4,coastal-launch:6,golden-gate:6,coastal-launch:6+coastal-launch:4"
   $env:DUEL_AUDIT_REPS="3"; $env:DUEL_SUMMARY_LOG="artifacts\b14-summary.jsonl"; $env:DUEL_CLIENT_LOG="artifacts\b14-clients.jsonl"
   node --experimental-transform-types tools/duel-audit/profile-duel-rooms.mjs
   ```
   (`profile-duel-rooms.mjs` drives the given service directly; `run-duel-profile.mjs` would start a local server.)
4. **Optional monitor cost:** set `DUEL_LAG_MONITOR=0`, repeat step 3 with one rep, then remove it.
5. **Restore production:** delete `DUEL_MAX_SEATS` (and `DUEL_LAG_MONITOR`); check `/health.maxSeats` is 4.
6. **Hand back** `artifacts\b14-summary.jsonl` and the Render CPU/throttling graph screenshot for that hour. Claude
   records them in `docs/benchmarks/` and judges gate A; gate B (one hour with a second four-seat room racing) is a
   separate run.

Gate A reads: per row `serverCpuMsPerSecond` (Render Free quota 100 ms/s), `runMeansMs`, `receiveGapMs`,
`raceKbpsEstimate`, `server.process.lagExcessP99MsNow`.
