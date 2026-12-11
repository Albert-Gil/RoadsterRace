# Gate B: six-seat target-host qualification, owner runbook (live service, quiet hours; Q9)

Plan [§12 Gate B](../private-multiplayer-2.md) and backlog B33. Six seats are already public on Newport Island and
Golden Gate (owner approval 2026-12-03, before qualification); this run measures whether they qualify. Grand Canyon
stays at four seats (owner decision 2026-12-06) and is not part of this run. The owner runs these steps, or
explicitly authorizes an agent with verified access. Live rooms may be refused or slowed while it runs.

**Outcome 2026-12-06:** [results](../../../benchmarks/2026-12-06-gate-b-six-seat-render.md); neither circuit qualifies on Free. The owner then returned every circuit to four seats. The original matrix assigned the first circuit to every room. [B33.5 verified the correction](../../../benchmarks/2026-12-06-gate-b-six-seat-render.md#b335-room-audit-circuit-verification--2026-12-11) in a concurrent Golden Gate and Newport Island run.

**Criteria (plan §12), one hour of repeated races, each circuit's six-seat room racing beside a four-seat Newport room:**

| Measure | Pass | Where it comes from |
| --- | --- | --- |
| Process CPU (user + system over wall time) | ≤ 60 ms/s (60 % of the 0.10-CPU planning quota) | Δ`process.cpuTotalMs` ÷ Δ`process.monotonicMs` × 1000 over the hour (`gateb-stats.jsonl`); per run `serverCpuMsPerSecond` |
| Simulation behind | 0 ms | `stepsLastMinute.<circuit>.behindMs` each minute and `stepsLastHour.<circuit>.behindMs` at the end |
| Event-loop lag excess p99 (B31) | ≤ 10 ms | `process.lagExcessP99MsNow` per minute |
| Snapshot gaps | none > 250 ms outside start-up | `receiveGapMs.max` per run in the summary log |
| Launch and line-lock spikes | measured and explained | `duel-stall` lines in the Render log; per-minute step p95 |

The live service's cgroup reports 0.15 CPU (`cpu.max` 15000/100000). The pass line stays the 0.10 planning quota, as
the plan states; record the 0.15 figure beside it, not instead of it.

## Before

- Pick a quiet window of about 75 minutes (for example 00:30–01:45 America/Los_Angeles) and note it in the handoff.
- `https://roadster-race-duels.onrender.com/health` shows protocol 12 (or the current release),
  `maxSeatsByCircuit` 6 for `coastal-launch` and `golden-gate`, and the `revision` you have checked out. The harness
  must run from that same commit so it speaks the deployed protocol and compiles the same lines.
- `https://roadster-race-duels.onrender.com/stats` shows no open rooms (`roomSeats` empty). If players are on, wait or
  pick another night.
- No Render environment change is needed: six seats are already configured. Do not change `DUEL_MAX_SEATS`,
  `DUEL_SEAT_BUDGET` or `DUEL_LARGE_ROOMS` for this run.

## Run (PowerShell, repository folder at the deployed commit)

1. **Baseline (5 min, no rooms).** Read `/stats` twice, five minutes apart, with `uptimeSeconds` still rising. Idle CPU
   = Δ`process.cpuTotalMs` ÷ Δ`process.monotonicMs` × 1000.
2. **Start the minute recorder** in a second PowerShell window and leave it running for the whole hour:
   ```
   while ($true) { (Invoke-RestMethod https://roadster-race-duels.onrender.com/stats | ConvertTo-Json -Depth 10 -Compress) | Add-Content artifacts\gateb-stats.jsonl; Start-Sleep 60 }
   ```
3. **Run the workload** (about 60 minutes: 2 room pairs × 20 repetitions × about 90 s, one 60 s race each):
   ```
   $env:DUEL_AUDIT_ORIGIN="https://roadster-race-duels.onrender.com"; $env:DUEL_AUDIT_LATENCY="pc-to-render"
   $env:DUEL_AUDIT_MATRIX="coastal-launch:6+coastal-launch:4,golden-gate:6+coastal-launch:4"
   $env:DUEL_AUDIT_REPS="20"; $env:DUEL_AUDIT_TICKS="3600"; $env:DUEL_AUDIT_LINES="lateral"
   $env:DUEL_SUMMARY_LOG="artifacts\gateb-summary.jsonl"; $env:DUEL_CLIENT_LOG="artifacts\gateb-clients.jsonl"
   node --experimental-transform-types tools/duel-audit/profile-duel-rooms.mjs
   ```
   `lateral` gives each seat its own line (B33.4 harness option), closer to real players than one shared line.
4. **Stop rules** — stop the workload (Ctrl+C), keep the files, and note the time if any of these happen:
   - the harness prints an error (`Race timed out`, `server-full`, `room-full`, a connection error);
   - `/stats` shows rooms or seats that are not the harness's two rooms (live players arrived);
   - Render shows the service restarting.
   A stopped run still counts as evidence; do not restart it the same night without noting the gap.
5. **Stop the minute recorder** (Ctrl+C in the second window).
6. **Hand back:** the two baseline readings, `artifacts\gateb-summary.jsonl`, `artifacts\gateb-clients.jsonl`,
   `artifacts\gateb-stats.jsonl`, the Render CPU and throttling graph for the window (screenshot), and the Render log
   lines containing `duel-stall` or `duel-steps` for the window (copy or export). Claude records them under
   `docs/benchmarks/` and judges each circuit.

## Verdict rules

- A circuit qualifies when every criterion passes over the hour with its room pair. Circuits that fail stay at four
  seats (plan §12; ADR 0010) — that is an owner decision to act on, not a workaround. If neither qualifies on Free, it
  returns to the owner as Q10 (paid instance or four seats).
- If the run was stopped, the verdict covers only the measured part and says so; a stopped run never qualifies a
  circuit on its own.
- Known context: on a local 2-vCPU host the 0.15-CPU cap already produces off-CPU step stalls (B33.4 replay), so expect
  the snapshot-gap and spike criteria to be the hard ones.
