# Remaining owner checks — paddock, circuits and Weekend Cup

Status 2026-12-02: stages 1–5 released (run #110, 00939c4); seven extra online circuits enabled 2026-11-29. Earlier bundle push order is obsolete; [historical runbook](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/docs/plans/pending/paddock-circuits-cup-owner-steps.md). No new deployment or configuration changes are requested here.

**OI-3 passed (owner 2026-12-02, America/Los_Angeles).** The report did not include p50/p95 figures or the four B28b snapshots. B28b sometimes drops Auto to Low and the PC looked better. Online jumpiness is trajectory prediction and low server refresh, not client FPS. Auto may step down but not below Low, and iPhones must still be able to choose Medium or higher. Do not retune graphics tiers. Follow-up: [online prediction and server refresh](online-prediction-refresh.md) (SYNC-01 and SYNC-02 implemented 2026-12-02; SYNC-03–SYNC-04 not started). Q11: keep `DUEL_CAPACITY` 9.2 and watch `behindMs`; do not set 6.

**OI-3.1–OI-3.4 closed 2026-12-13 (owner Q53 A), superseded:** the phone checks by the [iPhone batch](#iphone-batch-2026-12-10) (B34–B36, CUP-05–CUP-07, SYNC-04.5) and the frame-time sample by the U0.10 device baseline in the [Next queue](../PROGRESS.md#next-queue). The OI-3 row is deleted from `docs/OPEN_ISSUES.md`. The task text below is kept for history; IDs are not reused.

- **OI-3.1 — Private Race on iPhone (closed, Q53 A):** run the hosted build through entry, invite, lobby, drawing, race, Results, Restart and Back to lobby. Record cold first load, portrait/landscape and the 30 s drawing cutoff. Close and reopen the app, rejoin the same seat and record the phase and network.
- **OI-3.2 — Fleet and Weekend Cup on iPhone (closed, Q53 A):** complete a Fleet private race, then a counted Cup run and replay. Record draw/race layout, gameplay and whether the Cup recorded the result.
- **OI-3.3 — PC frame-time benchmark (closed, Q53 A):** use `tools/benchmark-presentation.mjs` and record build, hardware, renderer and frame p50/p95 for the reference race. Attach the run output to the issue evidence.
- **B28b.1 — Graphics evidence:** capture online and local four-car races in Auto and fixed Medium on the same iPhone, build, circuit and orientation. Save all four Results snapshots with render size, selected/effective tier and frame p95. Repeat partial samples. Engineering uses the comparison to decide whether the [B29/B30 conditions](private-multiplayer-2.md#62-online-render-resolution-owner-report-2026-11-29-resolution-is-pretty-low-when-playing-online) are met.
- **OI-3.4 — Weekend Cup availability (closed, Q53 A):** verify /health reports cup enabled; configuration and recovery guidance in [Weekend Cup](../../WEEKEND_CUP.md). Never share database credentials in logs.
- **B14.1 — Six-seat preflight evidence:** [B14 runbook](private-multiplayer-2-evidence/b14-gate-a-runbook.md); do not alter production flags outside the authorized test.

The owner reported OI-3 passed on 2026-12-02 (America/Los_Angeles). That report did not attach the numeric samples in the tasks above, and it does not close B26.2. Q11 is decided: keep 9.2. Current ordering is in [the master roadmap](../PROGRESS.md).

## iPhone batch (2026-12-10)

The physical-iPhone batch was accepted in full by the owner on 2026-12-15 and removed from the [Next queue](../PROGRESS.md#next-queue). Original procedure follows. Use the live Pages build and the public room server; record pass/fail, build, iPhone model and orientation for each ID. A failure goes to the role in brackets as a new Next-queue item. The [U0.10](unity-u0-u1-delivery.md#u0-tasks--reference-baseline) web performance baseline (iPhone 15 and iPad Air) left this batch on 2026-12-12 (owner Q46 B) and is its own owner row ([Next queue](../PROGRESS.md#next-queue) row 2), so it can be recorded before the rest of the batch.

| ID | Check | Fix role | Result |
| --- | --- | --- | --- |
| B25.4 | After a private race, return to the lobby: no automatic microphone prompt; Mic tap still works ([plan](private-multiplayer-2.md)) | Netcode | Approved — owner closure |
| B32.3 | Lobby shows Room code and Join on the first screen; larger previews; autosave across devices, portrait and landscape ([plan](private-multiplayer-2.md#63-driver-car-previews-and-room-code-visibility)) | UX/UI | Approved — owner closure |
| B34.4 / B34.5 | Private race phases: loading/waiting screens, fades, preparation and staging waits ([plan](private-multiplayer-2.md#b344--release-and-device-verification)) | Netcode | Approved — owner closure |
| B35.1 / B35.4 | Drawing clock size, pulse under 10 s, ticks from 5 s while the line is unsent | Netcode | Approved — owner closure |
| — | Two phones: one submits early; the other keeps its full 30 s + 5 s and the race starts once both lines are in (2026-12-09 change) | Netcode | Approved — owner closure |
| B36 | Grand Prix recap between rounds and after the final race; Skip and standings always available | Netcode | Approved — owner closure |
| CUP-05–CUP-07 / UX-13 | Speed Cup first-screen code entry and lobby; Home icon in the same place on every menu ([plan](paddock-circuits-cup.md#speed-cup-mobile-usability-follow-up-owner-feedback-2026-12-03)) | UX/UI | Approved — owner closure |
| RESP-11 | Menus and screens fit without clipping on your iPhone, both orientations ([plan](responsive-ui.md)) | UX/UI | Approved — owner closure |
| CAM-05.3 | Race camera: Follow default, pinch and +/- zoom, Settings › Whole course ([plan](race-camera-zoom.md)) | Developer | Approved — owner closure |
| SYNC-04.5 | Own car and rivals look smooth online with prediction on (`?ownPredict=0` to compare) ([plan](online-prediction-refresh.md)) | Netcode | Approved — owner closure |

Owner approval, 2026-12-15: accepted for closure as part of the iPhone batch. No item-level device logs, tested revision, orientation details or measurements were supplied with this approval; this is owner disposition, not independently reproduced evidence. B28b.1 and B14.1 outside this batch are not closed by this decision.
