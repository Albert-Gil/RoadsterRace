# Remaining owner checks — paddock, circuits and Weekend Cup

Status 2026-12-01: stages 1–5 released (run #110, 00939c4); seven extra online circuits enabled 2026-11-29. Earlier bundle push order is obsolete; [historical runbook](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/docs/plans/pending/paddock-circuits-cup-owner-steps.md). No new deployment or configuration changes are requested here.

- Physical iPhone: Private Race (paddock, invite, drawing, race, Results, Restart/Back to lobby), Fleet race, Weekend Cup counted run and replay. Check actual hosted release, reconnect, first load, layout and 30 s drawing cutoff. Record device/build and outcomes.
- PC: frame-time benchmark (tools/benchmark-presentation.mjs).
- B28b: comparable online/local Auto versus Medium snapshots on the same iPhone/circuit. See [multiplayer plan](private-multiplayer-2.md).
- Weekend Cup availability: verify /health reports cup enabled; configuration and recovery guidance in [Weekend Cup](../../WEEKEND_CUP.md). Never share database credentials in logs.
- Six-seat preflight: [B14 runbook](private-multiplayer-2-evidence/b14-gate-a-runbook.md); do not alter production flags outside the authorized test.

Close OI-3 only with recorded hardware evidence. Current ordering is in [the master roadmap](../PROGRESS.md).
