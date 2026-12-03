# B14.1 six-seat Render preflight review

**Verdict.** The historical Gate A workload is evidenced on Render Free. B14.1 review is complete, with release evidence gaps. The workload is short, predates the current release, and lacks a throttling time series and a saved post-restore health response. Gate B remains open and production admission stays at four seats.

## Provenance and workload

The 15 summaries match 15 raw room traces with 78 client-seat traces, including three repetitions of each solo case and three concurrent Newport 6+4 pairs. All runs reached the 720-tick workload target, about 12 s of simulation per room. The client tag is `pc-to-render`. It does not establish the controlled 150 ± 40 ms Gate B latency profile. No Golden Gate 6 + Newport 4 concurrent trial was in this Gate A matrix.

The summary and client files span 10:14:27–10:21:36 UTC on 2026-12-01. The final probe's process clock implies startup at 10:11:33.49 UTC. Its 14,984 ms ready time implies readiness at about 10:11:48.47, within a second of the Render service-update deployment finishing. Render records revision [`13a8bfe`](https://github.com/Albert-Gil/RoadsterRace/commit/13a8bfe7740a00a2825a131b19b98fa149f9bacf) for that deploy. This is strong time-based corroboration, with no workload `/health` payload to establish the contract hash or flags directly. The revision uses protocol 10 and its benchmark driver matches the current source. Render confirms the service plan is Free. [Preflight deployment](https://dashboard.render.com/web/srv-dc3ba41ksfps739k2770/deploys/dep-dc79q9mq1p3s73ef0kc0)

The two empty-room snapshots are from the preceding process and are 300.425 s apart. Idle process CPU was **3.489 ms/s**, with lag excess p99 at 0.99 and 1.73 ms. Do not subtract this older idle-process baseline from the workload gate. A second service-update deployment on the same revision finished at 10:29:08 UTC after the workload. The project recorded four seats on 2026-12-02, and Render currently lists `dd8b9c6` as live. A current direct `/health.maxSeats` read timed out. [Post-test deployment](https://dashboard.render.com/web/srv-dc3ba41ksfps739k2770/deploys/dep-dc7a2gs9v7es73as5sm0)

## Measured results

| Workload | Reps | Process CPU ms/s | Receive-gap p99 ms | Largest gap ms | Downstream kb/s per client |
| --- | ---: | ---: | ---: | ---: | ---: |
| Newport 4 solo | 3 | 35.8–65.5 | 71.48–93.33 | 175.61 | 47.2–47.6 |
| Newport 6 solo | 3 | 45.8–61.0 | 68.02–101.23 | 111.91 | 66.4–66.6 |
| Golden Gate 6 solo | 3 | 53.7–79.2 | 73.80–106.39 | 261.78 | 66.4–67.0 |
| Newport 6 + Newport 4 | 3 pairs | 66.3–78.3 | 65.68–102.00 | 126.90 | 66.6–66.8 for six seats, 47.7–47.8 for four |

The concurrent rows report overlapping **process** CPU windows. Treat each pair as one trial and use its larger endpoint estimate, yielding 78.0, 66.3 and 78.3 ms/s. The start counters were not retained, so the CPU figures are the original runner's estimates. Every receive-gap p99 was recomputed from the per-seat timestamps using the runner's quantile rule and matched its summary.

Backlog was 0 ms in every summary. Raw process lag p99 was 10.99–15.98 ms. Lag above the monitor's 10 ms resolution was 0.99–5.98 ms. Use the two fields explicitly when resolving the Gate B lag convention. The sole >250 ms incident was shared by five Golden Gate clients around tick 609, about 10 s into the run. It is one correlated event (260.11–261.78 ms per client), not five independent stalls. The logs do not identify the cause. Windowed step maxima reached 100.76 ms in Golden Gate and 80.47 ms in concurrent Newport. Stage-specific attribution is unavailable for these peaks.

Render's minute-level CPU usage during 10:15–10:21 UTC was **18.75–40.17 ms/s**, averaging 30.10 ms/s across those buckets. These buckets include the pauses between short races. The provider's `cpu_limit` was **0.15 CPU (150 ms/s)** on the tested instance, and the read-only current metric also reports 0.15 CPU. This yields **44.2–52.2%** for concurrent Newport under the provider's reported limit. The repo's established 0.10-CPU planning assumption yields **66.3–78.3%**, above its 60 ms/s target. Keep the documented threshold pending explicit reconciliation of quota semantics. Render's minute CPU series has no throttling counter and cannot rule out shorter throttling or network events.

## Gate disposition

- Gate A code prerequisites are recorded as merged. The six-device Newport browser case passed in the [B34.2 verification shard](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47145971325/job/144393963397).
- The historical flagged workload and one-instance baseline are now archived. A server revision is corroborated, the contemporaneous health payload is absent, and the provider offers CPU utilization and limits but no throttling metric in this export.
- Before a Gate B run, reconcile the 0.10 vs 0.15 CPU evidence and raw vs excess lag convention, verify live `/health` and the intended revision and cap, and choose circuit pairs. Newport and Golden Gate remain candidates. Golden Gate still needs the concurrent pairing and investigation of its shared stall. Gate B still requires the full one-hour target-host run, controlled WAN check, physical iPhone evidence, and B26.3 qualification. A replacement Gate A run should be considered only if the remaining evidence cannot be recovered and is needed for an approved release.

## Gate B measurement readiness

- Production `/health` on 2026-12-03 returned revision `b945e838`, contract `ec103cc1ba39c093a6176a1a36dabf41`, protocol 11 and `maxSeats: 4` for every offered circuit. The tested Gate B deployment must capture its own before, during and after health payloads. [Public health](https://roadster-race-duels.onrender.com/health)
- Render reports a 0.15 CPU plan limit (150 process CPU ms per wall second), while the project budgets 0.10 CPU. Under the provider metric, 60% is 90 ms/s. Use the existing conservative **60 ms/s** acceptance ceiling until the owner approves any change. Report both percentages. Read the effective Linux cgroup quota if the target host exposes it (check the process cgroup and any limiting ancestors), and capture `cpu.stat` throttling deltas if available. Treat unavailable quota or throttling counters as missing evidence. [Render metrics](https://render.com/docs/service-metrics) · [Linux cgroup v2](https://www.kernel.org/doc/html/latest/admin-guide/cgroup-v2.html#cpu)
- Use the existing B31 definition for the 10 ms lag limit. For each complete process minute with the monitor enabled, evaluate `lagExcessP99Ms = max(0, lagP99Ms - 10 ms)` and retain the raw p99 and sample count. `/stats` `lagP99MsLastHour` is the maximum of raw minute p99 values. Score using the `duel-process` minute logs for the steady workload, with a null or unsampled window marked as missing. [Node.js event-loop monitor](https://nodejs.org/docs/latest-v24.x/api/perf_hooks.html#perf_hooksmonitoreventloopdelayoptions)
- Score each circuit with one six-seat room and a second four-seat Newport room actively racing for at least one hour. Record process CPU counter deltas over the full measured interval and retain each minute for spike attribution. One process reading covers both rooms. Retain per-seat receive timestamps, startup boundaries, and line-lock, launch and send timing in the same window. The short preflight runner does not by itself establish that workload or a controlled 150 ± 40 ms WAN profile. Run Newport + Newport first and Golden Gate + Newport separately. Investigate any correlated steady-state gap above 250 ms. The historical Golden Gate stall has no established cause.

Gate B and B26.3 remain open. No load or configuration change was made during this review.

Evidence [summary JSONL](results/2026-12-01-b14-gate-a-summary.jsonl.gz) · [per-seat traces](results/2026-12-01-b14-gate-a-clients.jsonl.gz) · [idle before](results/2026-12-01-b14-gate-a-idle-before.json) · [idle after](results/2026-12-01-b14-gate-a-idle-after.json) · [Render metrics](results/2026-12-01-b14-gate-a-render-metrics.json).
