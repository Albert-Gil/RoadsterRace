# RoadsterRace — roadmap and next queue

Canonical planning index for Claude Code, Codex and Cursor. Live ownership is in [AI_HANDOFF.md](../../AI_HANDOFF.md); technical defects in [OPEN_ISSUES.md](../OPEN_ISSUES.md). Update the relevant row and detailed plan together. Status terms: **proposed** (not approved for code), **approved**, **in progress**, **implemented**, **validated** (specified evidence obtained), **released** (confirmed deployment). Implementation alone is not release approval.

## Next queue

Do one item (or its published verification) per turn. The short-term scope is P0–P2. Priority and task IDs appear separately. Follow the links for task owners, dependencies and completion checks. Existing release flags and owner decisions remain unchanged.

| Order | Work | Status / exit gate |
| --- | --- | --- |
| P0 | Radio release evidence (B24.1, B25.1–B25.3) | **B25.3 approved (owner 2026-12-02 America/Los_Angeles).** B24.1 passed on HTTP 200 `DeleteRoom` plus unused/departed revocation (`cffd014`; under-1 s ack gate dropped). B25.2 passed. **B25.1 passed:** owner confirmed Single Race cutoff, Grand Prix cutoff, and the installed app, plus earlier Safari Bluetooth, cellular, drawing cutoff, and mic checks. Public flag `VOICE_PROVIDER=livekit` is set; live `/health.voice` stayed `off` on deploy `dep-dc7svqrlkjfs73bk8dj0` until the dashboard Cloud credentials are active on `roadster-race-duels`. [Evidence](../benchmarks/2026-12-01-b-voice-staging.md#b253-public-activation), [release tasks](../PRIVATE_DUELS.md#remaining-radio-release-tasks). |
| P1 | Reliability and capacity (B26.1–B26.3, B14.1, B33) | Local token reconnect **200/200** + Away 1/1 ([reconnect](../benchmarks/2026-12-01-b26-reconnect.md), [matrix review](../reviews/2026-12-01-cursor-b26-matrix.md)); SIGTERM drain ([restart](../benchmarks/2026-12-02-b26-restart.md)); WAN latency profiles 0/50/150±40/250 with **200/200** at 150±40 ([WAN](../benchmarks/2026-12-02-b26-wan-reconnect.md)). Remaining B26: **4 h soak (owner-deferred)**, non-lobby Away rate / app-close. OI-3 device checks passed 2026-12-02; that pass is not the B26.2 counts. B14 owner run reported 15 summaries; obtain/review raw evidence and formally judge Gate A, then Gate B. Production four seats. Public `VOICE_PROVIDER=livekit` is set; `/health.voice` stayed `off` until the dashboard Cloud credentials are on that service. [Reliability and capacity tasks](pending/private-multiplayer-2.md#remaining-reliability-and-capacity-tasks). |
| P1 | Device and release checks (OI-3.1–OI-3.4, B28b.1, B31.1) | **OI-3 passed (owner 2026-12-02, America/Los_Angeles).** B28b sometimes dropped Auto to Low and the PC looked better; jumpiness is trajectory prediction and low server refresh, not client FPS. Auto may step down but not below Low; iPhones must still choose Medium or higher. Do not retune graphics tiers. Follow-up [prediction and refresh plan](pending/online-prediction-refresh.md) is **approved, not in progress** (do not implement yet). **Q11 decided 2026-12-02 (America/Los_Angeles): keep `DUEL_CAPACITY` 9.2 and watch `/stats` `behindMs`.** Do not set it to 6. No Render change. Late-idle All-Away stays B26.1. Hosted tip Pages `public-smoke` green on `d4d2c3f`. [Device tasks](pending/paddock-circuits-cup-owner-steps.md). |
| P2 | Lobby and game-mode UX (B32.1–B32.3, UX-01–UX-06) | B32 car previews and code/Join visibility; lobby racer name/paint editing and [UX-01/UX-02](pending/game-mode-consolidation.md#menu-navigation-and-phone-readability) cover consistent Home navigation and readable first-screen text in both phone orientations. [Setup/format, random circuit and audio design tasks](pending/game-mode-consolidation.md#related-p2-design-tasks) retain their decision gates. |
| P2 | Adaptive graphics (B29, B30) | Not the 2026-12-02 jumpiness fix. The four matched B28b samples were not attached. Assess B29/B30 only for the separate [low-resolution report](pending/private-multiplayer-2.md#62-online-render-resolution-owner-report-2026-11-29-resolution-is-pretty-low-when-playing-online). Q14 only if that evidence triggers it. Do not retune tiers for online jumpiness. |
| P2 | Online prediction and server refresh (SYNC-01–SYNC-04) | **Approved, not in progress** (owner 2026-12-02, America/Los_Angeles). Do not implement yet. Q11 the same day: keep `DUEL_CAPACITY` 9.2 and watch `behindMs`; do not set 6. [Plan](pending/online-prediction-refresh.md). |
| P3 | Controlled rollout and expansion (B23.1, B25.3, B33.1–B33.3) | **B25.3 approved:** public `VOICE_PROVIDER=livekit` is set; grants wait on the dashboard Cloud credentials (`/health.voice` was still `off`). Public GP and six-seat flags stay off until their gates; seven/eight seats only after equivalent §12 gates; hosting/Redis/multi-process/regions only on measured §10 triggers. |
| Future | [Dynamic race camera](pending/race-camera-zoom.md) | CAM-01–CAM-05 proposed, pending camera design approval; no drawing-camera or physics changes. |
| Future | [Game-mode consolidation](pending/game-mode-consolidation.md) | Proposed; migrate applicable multiplayer UX into other modes; ORG/Valor identity and scope unresolved. |
| Future | [Unity native migration](pending/native-unity-migration.md) | Owner-approved product direction: iPhone/iPad first, Android export second; retire web/Capacitor after parity and cutover gates. Implementation plan approval still required. |
| Exploratory | [Commercial development](pending/commercial-development.md) | COM-01–COM-06 proposals. Implementation and spending require approval. |

Owner-only: B14 evidence, Radio dashboard credentials, Q10/Q14 if triggered, camera design, migration targets and native scope/signing/budget. Q11 is decided (keep 9.2; do not set 6). The prediction plan is approved and not in progress.

## Active plans

| Plan | Status |
| --- | --- |
| [Private Multiplayer 2.0](pending/private-multiplayer-2.md) | Foundations, lifecycle, GP and Radio implemented; validation, rollout and B32/B29/B30 remain. §14 is the detailed B-ticket ledger; do not duplicate it here. |
| [Online prediction and server refresh](pending/online-prediction-refresh.md) | Approved, not in progress (2026-12-02). Do not implement yet. |
| [Paddock, circuits and Weekend Cup](pending/paddock-circuits-cup.md) | Stages 1–5 released (#110, 00939c4); seven extra circuits enabled 2026-11-29. [Remaining owner checks](pending/paddock-circuits-cup-owner-steps.md). Existing Weekend Cup follow-ups are CUP-01 and CUP-02. |
| [Dynamic camera](pending/race-camera-zoom.md) | Draft. |
| [Mode consolidation](pending/game-mode-consolidation.md) | Draft. |
| [Native Unity migration](pending/native-unity-migration.md) | Direction approved; delivery design draft. |
| [Commercial development](pending/commercial-development.md) | Exploratory. |

## Historical plans

- [Multiplayer rematches / Fleet](archive/multiplayer-rematch-fleet.md), [release / input cleanup](archive/release-multiplayer-input.md): completed; owner checks carried forward.
- Superseded standalone plans removed from the active tree on 2026-12-01; immutable history remains available: [original roadmap](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/ROADSTER_RACE_PLAN.md), [original execution plan](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/ROADSTER_RACE_EXECUTION_PLAN.md), [next improvements](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/docs/NEXT_IMPROVEMENTS_PLAN.md), [Tahoe and online roadmap](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/docs/TAHOE_AND_ONLINE_ROADMAP.md). Historical requirements/estimates are not current authorization.
- Circuit/art/physics specifications, ADRs, reviews, benchmark data and verification records remain intact. Plans moved to docs/plans on 2026-11-28; archived paths may be historical.
