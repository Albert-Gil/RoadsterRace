# Remaining owner checks — paddock, circuits and Weekend Cup

Status 2026-12-01: stages 1–5 released (run #110, 00939c4); seven extra online circuits enabled 2026-11-29. Earlier bundle push order is obsolete; [historical runbook](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/docs/plans/pending/paddock-circuits-cup-owner-steps.md). No new deployment or configuration changes are requested here.

- **Private Race on iPhone (OI-3):** run the hosted build through entry, invite, lobby, drawing, race, Results, Restart and Back to lobby. Record cold first load, portrait/landscape and the 30 s drawing cutoff. Close and reopen the app, rejoin the same seat and record the phase and network.
- **Fleet and Weekend Cup on iPhone (OI-3):** complete a Fleet private race, then a counted Cup run and replay. Record draw/race layout, gameplay and whether the Cup recorded the result.
- **PC frame-time benchmark (OI-3):** record build, hardware, renderer and frame p50/p95 for the reference race. Attach the run output to the issue evidence.
- PC: frame-time benchmark (tools/benchmark-presentation.mjs).
- **B28b graphics evidence:** capture online and local four-car races in Auto and fixed Medium on the same iPhone, build, circuit and orientation. Save all four Results snapshots with render size, selected/effective tier and frame p95. Repeat partial samples. Engineering uses the comparison to decide whether the [B29/B30 conditions](private-multiplayer-2.md#62-online-render-resolution-owner-report-2026-11-29-resolution-is-pretty-low-when-playing-online) are met.
- Weekend Cup availability: verify /health reports cup enabled; configuration and recovery guidance in [Weekend Cup](../../WEEKEND_CUP.md). Never share database credentials in logs.
- Six-seat preflight: [B14 runbook](private-multiplayer-2-evidence/b14-gate-a-runbook.md); do not alter production flags outside the authorized test.

Close OI-3 only with recorded hardware evidence. Current ordering is in [the master roadmap](../PROGRESS.md).
