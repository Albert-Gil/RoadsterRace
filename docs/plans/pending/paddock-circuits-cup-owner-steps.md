# Remaining owner checks — paddock, circuits and Weekend Cup

Status 2026-12-02: stages 1–5 released (run #110, 00939c4); seven extra online circuits enabled 2026-11-29. Earlier bundle push order is obsolete; [historical runbook](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/docs/plans/pending/paddock-circuits-cup-owner-steps.md). No new deployment or configuration changes are requested here.

**OI-3 passed (owner 2026-12-02, America/Los_Angeles).** The report did not include p50/p95 figures or the four B28b snapshots. B28b sometimes drops Auto to Low and the PC looked better. Online jumpiness is trajectory prediction and low server refresh, not client FPS. Auto may step down but not below Low, and iPhones must still be able to choose Medium or higher. Do not retune graphics tiers. Follow-up: [online prediction and server refresh](online-prediction-refresh.md) (approved, not in progress). Q11: keep `DUEL_CAPACITY` 9.2 and watch `behindMs`; do not set 6.

- **OI-3.1 — Private Race on iPhone:** run the hosted build through entry, invite, lobby, drawing, race, Results, Restart and Back to lobby. Record cold first load, portrait/landscape and the 30 s drawing cutoff. Close and reopen the app, rejoin the same seat and record the phase and network.
- **OI-3.2 — Fleet and Weekend Cup on iPhone:** complete a Fleet private race, then a counted Cup run and replay. Record draw/race layout, gameplay and whether the Cup recorded the result.
- **OI-3.3 — PC frame-time benchmark:** use `tools/benchmark-presentation.mjs` and record build, hardware, renderer and frame p50/p95 for the reference race. Attach the run output to the issue evidence.
- **B28b.1 — Graphics evidence:** capture online and local four-car races in Auto and fixed Medium on the same iPhone, build, circuit and orientation. Save all four Results snapshots with render size, selected/effective tier and frame p95. Repeat partial samples. Engineering uses the comparison to decide whether the [B29/B30 conditions](private-multiplayer-2.md#62-online-render-resolution-owner-report-2026-11-29-resolution-is-pretty-low-when-playing-online) are met.
- **OI-3.4 — Weekend Cup availability:** verify /health reports cup enabled; configuration and recovery guidance in [Weekend Cup](../../WEEKEND_CUP.md). Never share database credentials in logs.
- **B14.1 — Six-seat preflight evidence:** [B14 runbook](private-multiplayer-2-evidence/b14-gate-a-runbook.md); do not alter production flags outside the authorized test.

The owner reported OI-3 passed on 2026-12-02 (America/Los_Angeles). That report did not attach the numeric samples in the tasks above, and it does not close B26.2. Q11 is decided: keep 9.2. Current ordering is in [the master roadmap](../PROGRESS.md).
