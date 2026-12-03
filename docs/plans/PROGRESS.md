# RoadsterRace — roadmap and next queue

Canonical planning index for Claude Code, Codex and Cursor. Live ownership is in [AI_HANDOFF.md](../../AI_HANDOFF.md); technical defects in [OPEN_ISSUES.md](../OPEN_ISSUES.md). Update the relevant row and detailed plan together. Status terms: **proposed** (not approved for code), **approved**, **in progress**, **implemented**, **validated** (specified evidence obtained), **released** (confirmed deployment). Implementation alone is not release approval.

## Next queue

Do one item (or its published verification) per turn. Read the table top to bottom. Owner order 2026-12-02 (America/Los_Angeles): remaining P1, then P2, then the approved online prediction plan. Speed Cup (CUP-01–CUP-04) was implemented on owner request the same day. SYNC-01 and SYNC-02 are implemented. SYNC-03 keeps 20 Hz after local trials. SYNC-04 handset acceptance is pending. Priority and task IDs appear separately. Follow the links for task owners, dependencies and completion checks. Existing release flags and owner decisions remain unchanged.

| Order | Work | Status / exit gate |
| --- | --- | --- |
| P0 | Radio release evidence (B24.1, B25.1–B25.3) | **B25.3 approved (owner 2026-12-02 America/Los_Angeles).** B24.1 passed on HTTP 200 `DeleteRoom` plus unused/departed revocation (`cffd014`; under-1 s ack gate dropped). B25.2 passed. **B25.1 passed:** owner confirmed Single Race cutoff, Grand Prix cutoff, and the installed app, plus earlier Safari Bluetooth, cellular, drawing cutoff, and mic checks. Public `VOICE_PROVIDER=livekit` is live: `https://roadster-race-duels.onrender.com/health` reported `voice: livekit`, revision `eb9fc7e`, `maxSeats` 4 (rechecked 2026-12-02 America/Los_Angeles). The earlier `a43a096` deploy had reported `off`. [Evidence](../benchmarks/2026-12-01-b-voice-staging.md#b253-public-activation), [release tasks](../PRIVATE_DUELS.md#remaining-radio-release-tasks). |
| P1 | Reliability and capacity (B26.1–B26.3, B14.1, B33) | Local token reconnect **200/200** + Away 1/1 ([reconnect](../benchmarks/2026-12-01-b26-reconnect.md), [matrix review](../reviews/2026-12-01-cursor-b26-matrix.md)); SIGTERM drain ([restart](../benchmarks/2026-12-02-b26-restart.md)); WAN latency profiles 0/50/150±40/250 with **200/200** at 150±40 ([WAN](../benchmarks/2026-12-02-b26-wan-reconnect.md)). B26.1 idle retention done. Non-lobby Away drawing 3/3, racing 3/3, results 1/1 ([Away](../benchmarks/2026-12-02-b26-away-nonlobby.md)); extra results trials not required. Phone app-close is the 2026-12-02 OI-3 owner confirmation. Remaining B26: **B26.3 acceptance open.** The four-hour Windows run completed with zero errors. Its prespecified RSS fit failed, and its protocol 10 bundle and runner differ from main. [Soak review](../benchmarks/2026-12-03-b26-soak-windows.md). The follow-up checklist is ready for owner approval. B14.1 historical review complete. [Gate A evidence](../benchmarks/2026-12-03-b14-gate-a-review.md) corroborates the deployment and flags a 0.10 vs 0.15 CPU discrepancy. Review quota/lag semantics and the current health cap before Gate B. Production four seats. Public `/health` reports `voice: livekit` on revision `eb9fc7e`. [Reliability and capacity tasks](pending/private-multiplayer-2.md#remaining-reliability-and-capacity-tasks). |
| P1 | Device and release checks (OI-3.1–OI-3.4, B28b.1, B31.1) | **OI-3 passed (owner 2026-12-02, America/Los_Angeles).** B28b sometimes dropped Auto to Low and the PC looked better; the owner reported trajectory-related jumpiness. Owner-car and rival timing are tracked in SYNC, with rendering gaps measured separately. Auto may step down but not below Low; iPhones must still choose Medium or higher. Do not retune graphics tiers. The [prediction and refresh plan](pending/online-prediction-refresh.md): SYNC-01 and SYNC-02 implemented 2026-12-02; SYNC-03 keeps 20 Hz after local trials. SYNC-04 handset acceptance is pending. **Q11 decided 2026-12-02 (America/Los_Angeles): keep `DUEL_CAPACITY` 9.2 and watch `/stats` `behindMs`.** Do not set it to 6. No Render change. Late-idle All-Away is B26.1, done. The earlier device check is complete. [Device tasks](pending/paddock-circuits-cup-owner-steps.md). |
| P2 | [B32.3 · iPhone lobby verification](pending/private-multiplayer-2.md#63-driver-car-previews-and-room-code-visibility) | **Physical iPhone pending.** UX-03.1, UX-04.1 and B32.4 are implemented. Verify first-screen Room code and Join, larger previews, and cross-device autosave in portrait and landscape after the lobby build is live. [Deployment evidence](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47068319512). |
| P2 | Adaptive graphics (B29, B30) | Not the 2026-12-02 jumpiness fix. The four matched B28b samples were not attached. Assess B29/B30 only for the separate [low-resolution report](pending/private-multiplayer-2.md#62-online-render-resolution-owner-report-2026-11-29-resolution-is-pretty-low-when-playing-online). Q14 only if that evidence triggers it. Do not retune tiers for online jumpiness. |
| After P2 | Speed Cup (CUP-01–CUP-04) | **Implemented 2026-12-02** on owner request, ahead of remaining P1/P2. CUP-01 drafts vs locked recovery, CUP-02 drawing limit (30 s default), CUP-03 Speed Cup name, CUP-04 word-plus-digit codes. SYNC-01 and SYNC-02 are implemented separately; SYNC-03 retains 20 Hz. SYNC-04 handset acceptance is pending. [Cup plan](pending/paddock-circuits-cup.md#weekend-cup-interrupted-drawing-recovery). |
| After P2 | Online prediction and server refresh (SYNC-01–SYNC-04) | **Client playback fixes implemented.** SYNC-03 retains 20 Hz after the [local trials](../benchmarks/2026-12-02-private-race-motion.md). SYNC-04 handset acceptance is pending. [Plan](pending/online-prediction-refresh.md). |
| After P2 | [Private driver feel compared with local racing](pending/online-prediction-refresh.md#private-driver-feel-compared-with-local-racing) | **Proposed.** SYNC-04.3 matched local baseline → SYNC-01.1 zero-lead fix. Reassess, then SYNC-01.2–SYNC-01.5 shared owner physics and reconciliation if needed. SYNC-04.4 measures performance and capacity. SYNC-04.5 gates the default on iPhone acceptance and a reversible rollout. [SYNC-05.1–SYNC-05.2](pending/online-prediction-refresh.md#conditional-contact-timing-investigation) stay conditional on a measured contact timing issue. |
| P3 | Controlled rollout and expansion (B23.1, B25.3, B33.1–B33.3) | **B25.3 live:** public `/health.voice` is `livekit` on revision `eb9fc7e`, `maxSeats` 4. Public GP and six-seat flags stay off until their gates; seven/eight seats only after equivalent §12 gates; hosting/Redis/multi-process/regions only on measured §10 triggers. |
| Proposed after the existing queue | [B34 · Private race phase flow](pending/private-multiplayer-2.md#64-private-race-phase-flow-drawing-guidance-and-grand-prix-recap) | **B34.1 measured and B34.2 implemented.** The preparation gate is opt-in per seat under protocol 11. Next is B34.3 fades, followed by B34.4 release and device verification. |
| With B34 | [B35 · Drawing timer and Done](pending/private-multiplayer-2.md#64-private-race-phase-flow-drawing-guidance-and-grand-prix-recap) | **Proposed.** B35.1 improves the timer UI. B35.2 records the Q15 decision about Done and the five-second window. B35.3 applies the agreed rule. |
| After B34 | [B36 · Optional Grand Prix recap](pending/private-multiplayer-2.md#64-private-race-phase-flow-drawing-guidance-and-grand-prix-recap) | **Proposed.** B36.1 chooses placement and skip behavior. B36.2 uses existing standings and verifies race advancement and device accessibility. |
| Future | [Dynamic race camera](pending/race-camera-zoom.md) | CAM-01–CAM-05 proposed, pending camera design approval; no drawing-camera or physics changes. |
| Future | [Unity native migration](pending/native-unity-migration.md) | Owner-approved product direction: iPhone/iPad first, Android export second; retire web/Capacitor after parity and cutover gates. Implementation plan approval still required. |
| Exploratory | [Commercial development](pending/commercial-development.md) | COM-01–COM-06 proposals. Implementation and spending require approval. |

Owner-only: B14 evidence, Q10/Q14 if triggered, camera design, Q15 drawing timing, and native scope/signing/budget. Q11 is decided (keep 9.2; do not set 6). Speed Cup (CUP-01–CUP-04) is implemented. SYNC-01 and SYNC-02 are implemented. SYNC-03 keeps 20 Hz after local trials. SYNC-04 handset acceptance is pending.

## Playtest backlog status

The 2026-12-03 playtest notes map to the tasks above. The first lobby changes are implemented in `dffd1e9` (UX-03.1, UX-04.1, B32.4). B32.3 awaits physical iPhone evidence. B34–B36 cover remaining private-room UX, and VEH-01–VEH-06 cover very long-term vehicles and cosmetics. Track new work in the linked plans. Use this queue and the plans for tracking instead of GitHub Issues.

## Active plans

| Plan | Status |
| --- | --- |
| [Private Multiplayer 2.0](pending/private-multiplayer-2.md) | Foundations, lifecycle, GP and Radio implemented; validation, rollout, B32.3 phone verification and B29/B30 remain. §14 is the detailed B-ticket ledger; do not duplicate it here. |
| [Online prediction and server refresh](pending/online-prediction-refresh.md) | Client playback fixes implemented at 20 Hz. Rival handset acceptance is pending. The proposed driver-parity sequence starts with SYNC-04.3 and SYNC-01.1. |
| [Paddock, circuits and Weekend Cup](pending/paddock-circuits-cup.md) | Stages 1–5 released (#110, 00939c4). CUP-01–CUP-04 implemented 2026-12-02 (Speed Cup name, word-plus-digit codes, drawing recovery, 30 s drawing limit). [Owner checks](pending/paddock-circuits-cup-owner-steps.md). |
| [Dynamic camera](pending/race-camera-zoom.md) | Draft. |
| [Native Unity migration](pending/native-unity-migration.md) | Direction approved; delivery design draft. |
| [Commercial development](pending/commercial-development.md) | Exploratory. |

## Very long-term plans

Deferred by the owner on 2026-12-03. Revisit when the owner schedules a group.

| Tasks | Plan |
| --- | --- |
| UX-07–UX-12 | [Shared UX and migration](pending/game-mode-consolidation.md#mode-consolidation-and-migration-discovery) |
| VEH-01–VEH-06 | [Vehicle variety and cosmetics](pending/vehicle-variety.md) |
| GAME-01–GAME-05 | [Gameplay, sharing and venue ideas](pending/game-mode-consolidation.md#future-gameplay-and-content-exploration) |

## Historical plans

- [Multiplayer rematches / Fleet](archive/multiplayer-rematch-fleet.md), [release / input cleanup](archive/release-multiplayer-input.md): completed; owner checks carried forward.
- Superseded standalone plans removed from the active tree on 2026-12-01; immutable history remains available: [original roadmap](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/ROADSTER_RACE_PLAN.md), [original execution plan](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/ROADSTER_RACE_EXECUTION_PLAN.md), [next improvements](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/docs/NEXT_IMPROVEMENTS_PLAN.md), [Tahoe and online roadmap](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/docs/TAHOE_AND_ONLINE_ROADMAP.md). Historical requirements/estimates are not current authorization.
- Circuit/art/physics specifications, ADRs, reviews, benchmark data and verification records remain intact. Plans moved to docs/plans on 2026-11-28; archived paths may be historical.
