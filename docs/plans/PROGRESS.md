# RoadsterRace — roadmap and next queue

Canonical planning index for Claude Code, Codex and Cursor. Live ownership is in [AI_HANDOFF.md](../../AI_HANDOFF.md); technical defects in [OPEN_ISSUES.md](../OPEN_ISSUES.md). Update the relevant row and detailed plan together. Status terms: **proposed** (not approved for code), **approved**, **in progress**, **implemented**, **validated** (specified evidence obtained), **released** (confirmed deployment). Implementation alone is not release approval.

## Next queue

Do one item (or its published verification) per turn, top to bottom. Each row names its role ([roles](../roles/README.md)); **Owner** rows are physical checks, and any fix they need goes to the bracketed role. PM refresh 2026-12-10 (owner-approved): released rows were folded into the iPhone batch or closed below. Priority and task IDs appear separately.

| Order | ID | Work | Role | Exit gate |
| --- | --- | --- | --- | --- |
| 1 | — | [iPhone batch](pending/paddock-circuits-cup-owner-steps.md#iphone-batch-2026-12-10): B25.4, B32.3, B34.4/B34.5, B35.1/B35.4, B36, CUP-05–CUP-07, UX-13, RESP-11, CAM-05.3, SYNC-04.5, two-phone early submit. Runs alongside the agent queue | Owner (fixes: UX/UI for B32.3, RESP, CUP, UX-13; Developer for CAM; Netcode for B25, B34–B36, SYNC) | Pass/fail recorded per ID in the batch checklist |
| 2 | NET-01 | [Unity networking](pending/native-unity-migration.md#u4-networking-breakdown-net-owner-2026-12-09) (inputs plus checkpoints). Q-NET-1–5 answered 2026-12-10; PM writes the NET-01.1–01.3 plan (web project, no Unity) | PM, then Netcode | NET-01.1–01.3 implementation plan approved by the owner |

**OI-2 · Fixed and verified 2026-12-11.** Browser tests use the development race clock for slow render frames and measure perspective along the current camera axis. The four mode checks, perspective check and four effects-budget cases passed on Windows Chrome with SwiftShader. Launchsite peaked at 47/90 draw calls with one car and 73/150 with four cars. [Checks and evidence](../../AI_HANDOFF.md#2026-12-11--chatgptcodex-graphics--oi-2-launchsite-effects-budget).

**REV-01 / REV-01.1 · Closed 2026-12-10.** The follow-up accepted the original corrections. Netcode fixed and verified the remaining Hop trace and pre-confirmation visibility finding. [Review response and evidence](../reviews/2026-12-10-codex-rev-01-follow-up.md#response-by-the-author-of-the-reviewed-work).

**REV-01.2 · Fixed and verified locally 2026-12-10.** The owner Thrust assertion now uses the correct clock for each render opportunity. [CI finding and verification](../reviews/2026-12-10-codex-rev-01-follow-up.md#response-by-the-author-of-the-reviewed-work).

**B26.3 · Closed by owner disposition, 2026-12-11.** The owner withdrew the idle Node resource gate after attribution to a bounded Colyseus presence timer. The failed official qualification and raw measurements remain on record. [Decision and evidence](../benchmarks/b26-3-official-linux.md).

**B33.5 · Verified and closed 2026-12-11.** Three parser tests passed. One concurrent two-room run verified Golden Gate and Newport Island separately in authoritative server stats, with two active seats reaching tick 120 in each room. [Matrix evidence](../benchmarks/2026-12-06-gate-b-six-seat-render.md#b335-room-audit-circuit-verification--2026-12-11).

**B33.4 · Owner disposition, 2026-12-10.** [Four-seat Grand Canyon playability qualification failed on Render Free](../benchmarks/2026-12-03-grand-canyon-online.md#2026-12-10--b334-four-seat-grand-canyon-qualification): four finished at 60.05 Hz with 0 ms discarded, the shared gap reached 339.38–340.50 ms and completed-minute lag excess p99 reached 78.47 ms. The owner accepts the measured limits and retains four seats per room, two concurrent rooms and `DUEL_CAPACITY` 9.2 (Q10/Q11). Further capacity optimization is deferred until new evidence warrants it or the Unity migration reaches this work.

**Waiting on triggers (not queued):** B23.1 public Grand Prix, B33.2 seven/eight seats, B33.3 hosting expansion; they start only on owner approval or a measured §10 trigger. B33.1 six seats is closed for Free: Gate B failed on 2026-12-06 and the owner chose four seats (Q10); public `/health` reports `maxSeats` 4.

**Implemented, acceptance open (Netcode):** [SYNC-01.1b/c fallback lead](pending/online-prediction-refresh.md#follow-ups-after-prediction-became-the-default-2026-12-08) improved both measures. Gate bend is 0.048 m against 0.040 m and the four-car aligned replay has one reversal against zero. SYNC-01.7 contact stays opt-in (`?ownContact=1`).

**Closed in the 2026-12-10 refresh** (evidence stays in the linked plans): Radio release B24.1, B25.1–B25.4 ([evidence](../benchmarks/2026-12-01-b-voice-staging.md#b253-public-activation)); Speed Cup CUP-01–CUP-04; [responsive UI](pending/responsive-ui.md) RESP-01–RESP-10; [race camera](pending/race-camera-zoom.md); [B34–B36](pending/private-multiplayer-2.md#64-private-race-phase-flow-drawing-guidance-and-grand-prix-recap) (B35.3 withdrawn on the server 2026-12-09: every driver keeps 30 s + 5 s); OI-3 device checks (passed 2026-12-02). Their remaining iPhone checks are in the batch row. B29/B30 adaptive graphics and commercial development moved to the very long-term list (B29/B30 stay conditional on the low-resolution evidence; Q14 only if triggered).

Owner decisions 2026-12-10: the ~110° sand slide after repeated Thrusts into a hairpin is intended handling ([replay](../benchmarks/2026-12-09-latency-reversal-replay.md)); keep improving web netcode alongside NET-01; B26.3 follow-up approved; new prefixes `REV-` (reviews) and `DOC-` (documentation); Q-NET-1–5 answered (no cross-play, the web game stays live separately until cutover; the rest as recommended, see the [Unity plan](pending/native-unity-migration.md#decision-log)). Earlier: Q10 four seats on Free (2026-12-06); Q11 keep `DUEL_CAPACITY` 9.2 (2026-12-02). Owner-only: Q14 if triggered, native scope/signing/budget.

## Playtest backlog status

The 2026-12-03 playtest notes map to the tasks above. The first lobby changes are implemented in `dffd1e9` (UX-03.1, UX-04.1, B32.4). B32.3 awaits physical iPhone evidence. B34–B36 cover remaining private-room UX, and VEH-01–VEH-06 cover very long-term vehicles and cosmetics. Track new work in the linked plans. Use this queue and the plans for tracking instead of GitHub Issues.

**Released — [CUP-05–CUP-07 · Speed Cup mobile usability](pending/paddock-circuits-cup.md#speed-cup-mobile-usability-follow-up-owner-feedback-2026-12-03) and [UX-13 · Consistent Home navigation](pending/game-mode-consolidation.md#ux-13--consistent-home-navigation-across-menus):** Speed Cup has first-screen code entry, a responsive lobby and the same Home icon and position as Private Race. CUP-07 covers Speed Cup in browser CI. UX-13 adds the shared Home control across local menus while preserving exit safeguards. [Portrait and landscape browser checks](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47225568080) passed on `1cc3a98`. Physical iPhone verification is pending.

## Active plans

| Plan | Status |
| --- | --- |
| [Private Multiplayer 2.0](pending/private-multiplayer-2.md) | Foundations, lifecycle, GP and Radio implemented; validation, rollout, B32.3 phone verification and B29/B30 remain. §14 is the detailed B-ticket ledger; do not duplicate it here. |
| [Online prediction and server refresh](pending/online-prediction-refresh.md) | Client playback fixes implemented at 20 Hz. Rival handset acceptance is pending. The proposed driver-parity sequence starts with SYNC-04.3 and SYNC-01.1. |
| [Paddock, circuits and Weekend Cup](pending/paddock-circuits-cup.md) | Stages 1–5 released (#110, 00939c4). CUP-01–CUP-04 implemented 2026-12-02 (Speed Cup name, word-plus-digit codes, drawing recovery, 30 s drawing limit). [Owner checks](pending/paddock-circuits-cup-owner-steps.md). |
| [DOC-01 · Slim AGENTS.md](pending/agents-md-slimming.md) | Implemented 2026-12-10 (`AGENTS.md` 95,859 → 73,708 bytes); [Reviewer confirmation](../reviews/2026-12-10-codex-rev-01.md#checks) recorded, archive pending. |
| [Dynamic camera](pending/race-camera-zoom.md) | Implemented 2026-12-08; owner iPhone check CAM-05.3 in the iPhone batch. |
| [Native Unity migration](pending/native-unity-migration.md) | Direction approved; delivery design draft. |
| [Commercial development](pending/commercial-development.md) | Exploratory. |

## Very long-term plans

Deferred by the owner on 2026-12-03. Revisit when the owner schedules a group.

| Tasks | Plan |
| --- | --- |
| B29–B30 (conditional) | [Adaptive graphics](pending/private-multiplayer-2.md#62-online-render-resolution-owner-report-2026-11-29-resolution-is-pretty-low-when-playing-online) — only if low-resolution evidence triggers it (PM 2026-12-10) |
| COM-01–COM-06 | [Commercial development](pending/commercial-development.md) — exploratory; spending needs approval |
| UX-07–UX-12 | [Shared UX and migration](pending/game-mode-consolidation.md#mode-consolidation-and-migration-discovery) |
| VEH-01–VEH-06 | [Vehicle variety and cosmetics](pending/vehicle-variety.md) |
| GAME-01–GAME-05 | [Gameplay, sharing and venue ideas](pending/game-mode-consolidation.md#future-gameplay-and-content-exploration) |

## Historical plans

- [Multiplayer rematches / Fleet](archive/multiplayer-rematch-fleet.md), [release / input cleanup](archive/release-multiplayer-input.md): completed; owner checks carried forward.
- Superseded standalone plans removed from the active tree on 2026-12-01; immutable history remains available: [original roadmap](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/ROADSTER_RACE_PLAN.md), [original execution plan](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/ROADSTER_RACE_EXECUTION_PLAN.md), [next improvements](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/docs/NEXT_IMPROVEMENTS_PLAN.md), [Tahoe and online roadmap](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/docs/TAHOE_AND_ONLINE_ROADMAP.md). Historical requirements/estimates are not current authorization.
- Circuit/art/physics specifications, ADRs, reviews, benchmark data and verification records remain intact. Plans moved to docs/plans on 2026-11-28; archived paths may be historical.
