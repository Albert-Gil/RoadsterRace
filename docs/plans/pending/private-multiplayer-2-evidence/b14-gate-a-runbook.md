# B14 gate A preflight: owner runbook (live service, quiet hours; Q9)

Plan [§12 gate A](../private-multiplayer-2.md). Owner runs these steps or explicitly authorizes an agent with verified staging/live access. The [2026-12-01 preflight review](../../../benchmarks/2026-12-03-b14-gate-a-review.md) records the 15 summaries and provider metrics. The [Gate B measurement notes](../../../benchmarks/2026-12-03-b14-gate-a-review.md#gate-b-measurement-readiness) specify the CPU ceiling, lag field and target-host evidence before scheduling another run. Production stays at four seats except during an approved preflight.

**Before:** gate A's code items are merged (B06, B07, B09, B10, B12, B13, B31, B02b, B03b) and the release is live
(`/health` shows the protocol of the deployed release and `maxSeats` 4). Pick a quiet hour; live rooms may be refused or slowed while it runs.

1. **Baseline (5 min, flag off).** Open `https://<room-service>/stats` twice, 5 minutes apart, with no rooms open and
   no restart in between (`uptimeSeconds` keeps rising). Idle CPU = Δ`process.cpuTotalMs` ÷ Δ`process.monotonicMs` × 1000
   (ms per s); also note `process.lagExcessP99MsNow`.
2. **Enable six seats.** In Render → the room service → Environment, set `DUEL_MAX_SEATS=6` (keep `DUEL_SEAT_BUDGET`
   and `DUEL_LARGE_ROOMS` unset). Save; Render restarts the service. **Before sending load**, check `/health`: `maxSeats` 6, `maxSeatsByCircuit` `coastal-launch` and `golden-gate` 6
   (`la-nights` 4 if offered), and the protocol noted under Before. If anything differs, go straight to step 5.
3. **Run the workload** from the PC (PowerShell, repository folder at the deployed commit — verify deployed revision and check out its matching harness so the client
   speaks the same protocol as `/health`; ≈ 5 minutes):
   ```
   $env:DUEL_AUDIT_ORIGIN="https://<room-service>"; $env:DUEL_AUDIT_LATENCY="pc-to-render"
   $env:DUEL_AUDIT_MATRIX="coastal-launch:4,coastal-launch:6,golden-gate:6,coastal-launch:6+coastal-launch:4"
   $env:DUEL_AUDIT_REPS="3"; $env:DUEL_SUMMARY_LOG="artifacts\b14-summary.jsonl"; $env:DUEL_CLIENT_LOG="artifacts\b14-clients.jsonl"
   node --experimental-transform-types tools/duel-audit/profile-duel-rooms.mjs
   ```
   (`profile-duel-rooms.mjs` drives the given service directly; `run-duel-profile.mjs` would start a local server.)
4. **Optional monitor cost:** set `DUEL_LAG_MONITOR=0`, repeat step 3 with one rep and
   `$env:DUEL_SUMMARY_LOG="artifacts\b14-summary-monitor-off.jsonl"` (a separate file), then remove it.
5. **Restore production — always, also after any error or an aborted run:** delete `DUEL_MAX_SEATS` (and
   `DUEL_LAG_MONITOR`); after the restart check `/health.maxSeats` is 4. Do not leave six seats on.
6. **Hand back** the two baseline `/stats` readings, `artifacts\b14-summary.jsonl` (and the monitor-off file if made) and the Render CPU/throttling graph screenshot for that hour. Claude
   records them in `docs/benchmarks/` and judges gate A; gate B (one hour with a second four-seat room racing) is a
   separate run.

Gate A reads: per row `serverCpuMsPerSecond` (documented Free baseline 100 ms/s, compare with the observed provider CPU limit), `runMeansMs`, `receiveGapMs`,
`raceKbpsEstimate`, `server.process.lagExcessP99MsNow`.
