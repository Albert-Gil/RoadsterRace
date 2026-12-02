# RoadsterRace — roadmap and next queue

Canonical planning index for Claude Code, Codex and Cursor. Live ownership is in [AI_HANDOFF.md](../../AI_HANDOFF.md); technical defects in [OPEN_ISSUES.md](../OPEN_ISSUES.md). Update the relevant row and detailed plan together. Status terms: **proposed** (not approved for code), **approved**, **in progress**, **implemented**, **validated** (specified evidence obtained), **released** (confirmed deployment). Implementation alone is not release approval.

## Next queue

Do one item (or its published verification) per turn. The short-term scope is P0–P2. Priority and task IDs appear separately. Follow the links for task owners, dependencies and completion checks. Existing release flags and owner decisions remain unchanged.

| Order | Work | Status / exit gate |
| --- | --- | --- |
| P0 | Radio release evidence (B24.1, B25.1–B25.3) | Eight connected clients previously cut off in 155 ms (Start drawing) and 560 ms (Restart). **B25.2 passed** in isolated LiveKit staging. **B24.1 passed** under the revised requirement (owner 2026-12-02 America/Los_Angeles): HTTP 200 for `DeleteRoom` and unused/departed revocation on isolated LiveKit Cloud (`cffd014`, 1,390–1,434 ms); under-1 s ack gate dropped. **B25.1 partial:** owner confirmed Safari Bluetooth, cellular, and drawing voice cutoff (format unspecified), plus earlier mic cases. Remaining: Single Race + Grand Prix cutoff, installed-app. **B25.3** is the owner release decision. Public Radio off. [Evidence](../benchmarks/2026-12-01-b-voice-staging.md#b241-provider-revocation-acknowledgements), [release tasks](../PRIVATE_DUELS.md#remaining-radio-release-tasks). |
| P1 | Reliability and capacity (B26.1–B26.3, B14.1, B33) | Local token reconnect **200/200** + Away 1/1 ([reconnect](../benchmarks/2026-12-01-b26-reconnect.md), [matrix review](../reviews/2026-12-01-cursor-b26-matrix.md)); SIGTERM drain ([restart](../benchmarks/2026-12-02-b26-restart.md)); WAN latency profiles 0/50/150±40/250 with **200/200** at 150±40 ([WAN](../benchmarks/2026-12-02-b26-wan-reconnect.md)). Remaining B26: **4 h soak (owner-deferred)**, non-lobby Away rate / app-close, owner device (OI-3). B14 owner run reported 15 summaries; obtain/review raw evidence and formally judge Gate A, then Gate B. Production four seats; public Radio off. [Reliability and capacity tasks](pending/private-multiplayer-2.md#remaining-reliability-and-capacity-tasks). |
| P1 | Device and release checks (OI-3.1–OI-3.4, B28b.1, B31.1) | OI-3, B28b iPhone Auto/Medium, Q11 capacity setting; hosted tip Pages `public-smoke` green on `d4d2c3f`. Cursor review of Codex Claude-pause window landed ([review](../reviews/2026-12-01-cursor-codex-since-claude-pause.md)); [Claude pause review](../reviews/2026-12-01-codex-claude-pause-b18a-b22.md) recorded. Cover the late-idle All-Away retention boundary before closing OI-3. [Device tasks](pending/paddock-circuits-cup-owner-steps.md). |
| P2 | Lobby and game-mode UX (B32.1–B32.3, UX-01–UX-06) | B32 car previews and code/Join visibility; lobby racer name/paint editing and [UX-01/UX-02](pending/game-mode-consolidation.md#menu-navigation-and-phone-readability) cover consistent Home navigation and readable first-screen text in both phone orientations. [Setup/format, random circuit and audio design tasks](pending/game-mode-consolidation.md#related-p2-design-tasks) retain their decision gates. |
| P2 | Adaptive graphics (B29, B30) | Run the four matched B28b samples, then assess the B29 governor and B30 render scale criteria in the [graphics plan](pending/private-multiplayer-2.md#62-online-render-resolution-owner-report-2026-11-29-resolution-is-pretty-low-when-playing-online). Q14 only if the evidence triggers it. |
| P3 | Controlled rollout and expansion (B23.1, B25.3, B33.1–B33.3) | Public GP/Radio and six-seat flags only after their respective gates; seven/eight seats only after equivalent §12 gates; hosting/Redis/multi-process/regions only on measured §10 triggers. |
| Future | [Dynamic race camera](pending/race-camera-zoom.md) | CAM-01–CAM-05 proposed, pending camera design approval; no drawing-camera or physics changes. |
| Future | [Game-mode consolidation](pending/game-mode-consolidation.md) | Proposed; migrate applicable multiplayer UX into other modes; ORG/Valor identity and scope unresolved. |
| Future | [Unity native migration](pending/native-unity-migration.md) | Owner-approved product direction: iPhone/iPad first, Android export second; retire web/Capacitor after parity and cutover gates. Implementation plan approval still required. |
| Exploratory | [Commercial development](pending/commercial-development.md) | COM-01–COM-06 proposals. Implementation and spending require approval. |

Owner-only: B14 evidence, OI-3/B28b hardware checks, Q11, Radio device access, Q10/Q14 if triggered, camera design, migration targets and native scope/signing/budget.

## Active plans

| Plan | Status |
| --- | --- |
| [Private Multiplayer 2.0](pending/private-multiplayer-2.md) | Foundations, lifecycle, GP and Radio implemented; validation, rollout and B32/B29/B30 remain. §14 is the detailed B-ticket ledger; do not duplicate it here. |
| [Paddock, circuits and Weekend Cup](pending/paddock-circuits-cup.md) | Stages 1–5 released (#110, 00939c4); seven extra circuits enabled 2026-11-29. [Remaining owner checks](pending/paddock-circuits-cup-owner-steps.md). Existing Weekend Cup follow-ups are CUP-01 and CUP-02. |
| [Dynamic camera](pending/race-camera-zoom.md) | Draft. |
| [Mode consolidation](pending/game-mode-consolidation.md) | Draft. |
| [Native Unity migration](pending/native-unity-migration.md) | Direction approved; delivery design draft. |
| [Commercial development](pending/commercial-development.md) | Exploratory. |

## Historical plans

- [Multiplayer rematches / Fleet](archive/multiplayer-rematch-fleet.md), [release / input cleanup](archive/release-multiplayer-input.md): completed; owner checks carried forward.
- Superseded standalone plans removed from the active tree on 2026-12-01; immutable history remains available: [original roadmap](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/ROADSTER_RACE_PLAN.md), [original execution plan](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/ROADSTER_RACE_EXECUTION_PLAN.md), [next improvements](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/docs/NEXT_IMPROVEMENTS_PLAN.md), [Tahoe and online roadmap](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/docs/TAHOE_AND_ONLINE_ROADMAP.md). Historical requirements/estimates are not current authorization.
- Circuit/art/physics specifications, ADRs, reviews, benchmark data and verification records remain intact. Plans moved to docs/plans on 2026-11-28; archived paths may be historical.
