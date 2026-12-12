# RoadsterRace — roadmap and next queue

Canonical planning index for Claude Code, Codex and Cursor. Live ownership is in [AI_HANDOFF.md](../../AI_HANDOFF.md); technical defects in [OPEN_ISSUES.md](../OPEN_ISSUES.md). Update the relevant row and detailed plan together. Status terms: **proposed** (not approved for code), **approved**, **in progress**, **implemented**, **validated** (specified evidence obtained), **released** (confirmed deployment). Implementation alone is not release approval.

## Next queue

Do one item (or its published verification) per turn, top to bottom. Each row names its role ([roles](../roles/README.md)) and preferred agent (owner Q20, 2026-12-12: Claude Code for architecture, netcode and backend; ChatGPT/Codex for graphics and UX/UI; each reviews the other; any agent may still take a free seat). **Owner** rows are physical checks, and any fix they need goes to the bracketed role. PM refresh 2026-12-12, after NET-01.2.5 (Q36–Q38, owner-approved). Priority and task IDs appear separately.

| Order | ID | Work | Role | Preferred agent | Exit gate |
| --- | --- | --- | --- | --- | --- |
| 1 | — | [iPhone batch](pending/paddock-circuits-cup-owner-steps.md#iphone-batch-2026-12-10): B25.4, B32.3, B34.4/B34.5, B35.1/B35.4, B36, CUP-05–CUP-07, UX-13, RESP-11, CAM-05.3, SYNC-04.5, two-phone early submit. Runs alongside the agent queue. A failed graphics or UX/UI check gets a defect or regression fix in the web client, never a redesign (owner Q21a A, 2026-12-12); improvements are recorded for Unity | Owner (fixes: UX/UI for B32.3, RESP, CUP, UX-13; Developer for CAM; Netcode for B25, B34–B36, SYNC) | Owner | Pass/fail recorded per ID in the batch checklist |
| 2 | U0.2 | [Reference manifest](pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline): every version, circuit, save key and protocol in `fixtures/reference/manifest.json`, checked by a test | Developer | Claude Code | Test green and fails on a deliberately bumped version; `pnpm typecheck`, `pnpm test`, `pnpm build` |
| 3 | U1.1 | [ADR-0012 Unity project configuration and the Unity role](pending/unity-u0-u1-delivery.md#u1-tasks--feasibility) (Q28–Q33 A) | PM | Claude Code | Owner accepts the ADR and the role files |
| 4 | U0.5 | [Track contract export](pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline): per-circuit JSON and schema | Developer | Claude Code | Round-trip equals the registered tracks; schema validates all 10 |
| 5 | U0.4 | [Drawing traces and compiler fixtures](pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline) | Developer | Claude Code | Compiler v21 reproduces every fixture exactly |
| 6 | U0.8 | [Feature inventory and parity matrix](pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline) (absorbs UX-08.1) | PM | Claude Code | Owner approves every "drop" and "after U6" row |
| 7 | U0.7 | [Save schema reference](pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline): every localStorage key and IndexedDB store with version, fields and an example fixture (Q38 A) | Developer | Claude Code | Example fixtures load through the current readers in Vitest; migration scope follows Q34; `pnpm typecheck`, `pnpm test`, `pnpm build` |

**Closed since 2026-12-10** (evidence linked): [OI-2](../../AI_HANDOFF.md#2026-12-11--chatgptcodex-graphics--oi-2-launchsite-effects-budget) fixed and verified 2026-12-11 (Launchsite 47/90 and 73/150 draw calls) · [REV-01, REV-01.1, REV-01.2](../reviews/2026-12-10-codex-rev-01-follow-up.md#response-by-the-author-of-the-reviewed-work) closed 2026-12-10 · [B26.3](../benchmarks/b26-3-official-linux.md) closed by owner disposition 2026-12-11 (idle resource gate withdrawn; failed qualification kept on record) · [B33.5](../benchmarks/2026-12-06-gate-b-six-seat-render.md#b335-room-audit-circuit-verification--2026-12-11) verified 2026-12-11 · [B33.4](../benchmarks/2026-12-03-grand-canyon-online.md#2026-12-10--b334-four-seat-grand-canyon-qualification) failed on Render Free, owner keeps four seats, two rooms, `DUEL_CAPACITY` 9.2 (2026-12-10) · [DOC-01](archive/agents-md-slimming.md) archived 2026-12-12 · [NET-01.1](../adr/0011-unity-netcode-inputs-plus-checkpoints-bake-off-net-vs-photon.md) ADR-0011 accepted 2026-12-12 (Q-NET-9, Q-NET-10) · [NET-01.3](../NET_PROTOCOL_V1.md#8-state-hash-and-snapshot-statehash-1) race corpus recorded 2026-12-12 (46 races, bit-exact replay) · SYNC-01.1b/c accepted at gate bend 0.048 m and one aligned reversal (Q16 A, 2026-12-12) · SYNC-01.1d closed 2026-12-12 (parity test tightened to the accepted values) · [NET-01.2](../reviews/2026-12-12-codex-net-01-2.md#response-round-2-by-the-author) wire contract settled by the owner 2026-12-12 after NET-01.2.1–NET-01.2.3 (Q25 B) · U0.1 [U0/U1 delivery plan](pending/unity-u0-u1-delivery.md) approved 2026-12-12 (Q27–Q35) · [NET-01.2.4](../reviews/2026-12-12-codex-net-01-2-4.md) check done 2026-12-12 (`6f2de49`): R2.1–R2.5 pass; new P1/P2 go to NET-01.2.5 (Q26) · [NET-01.2.5](../reviews/2026-12-12-codex-net-01-2-4.md#response-by-the-author-of-the-reviewed-work) done 2026-12-12 (`9d67324`, traces 24–26, OI-9 closed); no further Codex check (Q36 A); [NET-01 plan](archive/net-01-contracts.md) archived 2026-12-12 (Q37 A).

**Waiting on triggers (not queued):** B23.1 public Grand Prix, B33.2 seven/eight seats, B33.3 hosting expansion; they start only on owner approval or a measured §10 trigger. B33.1 six seats is closed for Free: Gate B failed on 2026-12-06 and the owner chose four seats (Q10); public `/health` reports `maxSeats` 4. SYNC-01.7 contact stays opt-in (`?ownContact=1`). GFX-01 and all UX-14 screens (UX-14.1–14.4) are deferred until after U6 native cutover, for Unity implementation only (owner 2026-12-12, superseding Q18 A). See the [native migration plan](pending/native-unity-migration.md#rules-and-open-decisions).

**Closed in the 2026-12-10 refresh** (evidence stays in the linked plans): Radio release B24.1, B25.1–B25.4 ([evidence](../benchmarks/2026-12-01-b-voice-staging.md#b253-public-activation)); Speed Cup CUP-01–CUP-04; [responsive UI](pending/responsive-ui.md) RESP-01–RESP-10; [race camera](pending/race-camera-zoom.md); [B34–B36](pending/private-multiplayer-2.md#64-private-race-phase-flow-drawing-guidance-and-grand-prix-recap) (B35.3 withdrawn on the server 2026-12-09: every driver keeps 30 s + 5 s); OI-3 device checks (passed 2026-12-02). Their remaining iPhone checks are in the batch row. B29/B30 adaptive graphics and commercial development moved to the very long-term list (B29/B30 stay conditional on the low-resolution evidence; Q14 only if triggered).

Owner decisions 2026-12-12 (Q36–Q38, latest): Q36 A no further Codex check of NET-01.2.5 (Q26 stands); Q37 A archive the NET-01 plan, with the PM fixing its links in ADR-0011, `NET_PROTOCOL_V1.md` and the NET-01.2 review (links only); Q38 A add U0.7 to the Next queue.

Owner decisions 2026-12-12 (Q27–Q35): [U0/U1 delivery plan](pending/unity-u0-u1-delivery.md) approved; Q27 A (write U0.1 in the queue-review session); Q28–Q35 all A: GitHub-hosted macOS builds, Apple Developer Program at U5, Unity 6 LTS Personal, reference devices iPhone 15 and iPad Air on iOS 26 (floor at U5), Unity project in `unity/`, new Unity role written by the PM in U1.1, web saves documented only (transfer at U5), ORG/Valor deferred.

Owner decision 2026-12-12 (Q26): Q26 the NET-01.2.4 findings get one targeted Netcode fix (NET-01.2.5) after U0.1, with no Codex recheck.

Owner decision 2026-12-12 (Q25): Q25 B settle NET-01.2 as corrected by NET-01.2.3, with one non-blocking Codex check (NET-01.2.4) after U0.1.

Owner decisions 2026-12-12 (later): Q21 all new graphics and UX/UI work after U6 in Unity (supersedes Q18 A); Q21a A failed iPhone checks get web defect or regression fixes, never redesigns; Q22 A the PM plans U0/U1 (U0.1).

Owner decisions 2026-12-12: NET-01 plan approved with Q-NET-6 A (Netcode may edit `fixtures/net/**`, `tools/duel-audit/`, `tests/unit/net-*.test.ts`), Q-NET-7 bake-off thresholds and Q-NET-8 A (corpus ≤ 5 MB); Q-NET-9 A wins the bake-off if both A and B pass, unless the owner prefers B on feel; Q-NET-10 ADR-0011 supersedes no ADR (the NET-03.4 ADR supersedes 0001/0002 for Unity only); Q16 A accept SYNC-01.1b/c as measured; Q17 new prefix `GFX-` (Graphics); Q18 A originally scheduled GFX-01 and UX-14 in the web client; superseded later 2026-12-12 by the owner: all new graphics and UX/UI improvements are deferred until after U6, implemented only in Unity; Q19 redesign all four screens, one per turn (UX-14.1–14.4); Q20 preferred agent per role (above, [decision log](pending/native-unity-migration.md#decision-log)).

Owner decisions 2026-12-10: the ~110° sand slide after repeated Thrusts into a hairpin is intended handling ([replay](../benchmarks/2026-12-09-latency-reversal-replay.md)); keep improving web netcode alongside NET-01; B26.3 follow-up approved; new prefixes `REV-` (reviews) and `DOC-` (documentation); Q-NET-1–5 answered (no cross-play, the web game stays live separately until cutover; the rest as recommended, see the [Unity plan](pending/native-unity-migration.md#decision-log)). Earlier: Q10 four seats on Free (2026-12-06); Q11 keep `DUEL_CAPACITY` 9.2 (2026-12-02). Owner-only: Q14 if triggered, native scope/signing/budget.

## Playtest backlog status

The 2026-12-03 playtest notes map to the tasks above. The first lobby changes are implemented in `dffd1e9` (UX-03.1, UX-04.1, B32.4). B32.3 awaits physical iPhone evidence. B34–B36 cover remaining private-room UX, and VEH-01–VEH-06 cover very long-term vehicles and cosmetics. Track new work in the linked plans. Use this queue and the plans for tracking instead of GitHub Issues.

**Released — [CUP-05–CUP-07 · Speed Cup mobile usability](pending/paddock-circuits-cup.md#speed-cup-mobile-usability-follow-up-owner-feedback-2026-12-03) and [UX-13 · Consistent Home navigation](pending/game-mode-consolidation.md#ux-13--consistent-home-navigation-across-menus):** Speed Cup has first-screen code entry, a responsive lobby and the same Home icon and position as Private Race. CUP-07 covers Speed Cup in browser CI. UX-13 adds the shared Home control across local menus while preserving exit safeguards. [Portrait and landscape browser checks](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47225568080) passed on `1cc3a98`. Physical iPhone verification is pending.

## Active plans

| Plan | Status |
| --- | --- |
| [Private Multiplayer 2.0](pending/private-multiplayer-2.md) | Foundations, lifecycle, GP and Radio implemented; validation, rollout, B32.3 phone verification and B29/B30 remain. §14 is the detailed B-ticket ledger; do not duplicate it here. |
| [Online prediction and server refresh](pending/online-prediction-refresh.md) | Client playback fixes implemented at 20 Hz. Rival handset acceptance is pending. SYNC-01.1b/c accepted 2026-12-12 (Q16 A) and closed by SYNC-01.1d. |
| [Paddock, circuits and Weekend Cup](pending/paddock-circuits-cup.md) | Stages 1–5 released (#110, 00939c4). CUP-01–CUP-04 implemented 2026-12-02 (Speed Cup name, word-plus-digit codes, drawing recovery, 30 s drawing limit). [Owner checks](pending/paddock-circuits-cup-owner-steps.md). |
| [U0.1 · Unity U0/U1 delivery](pending/unity-u0-u1-delivery.md) | Approved 2026-12-12 (Q28–Q35 A); U0.1 done; U0.2 done 2026-12-12 (`0dbbc54`, [manifest](../../fixtures/reference/manifest.json)); U0.3–U0.12 and U1.1–U1.9 open. Absorbs UX-08.1 as U0.8. |
| [GFX-01 · Newport Island visual pass](pending/newport-visual-pass.md) | Deferred until after U6; Unity only. |
| [Dynamic camera](pending/race-camera-zoom.md) | Implemented 2026-12-08; owner iPhone check CAM-05.3 in the iPhone batch. |
| [Native Unity migration](pending/native-unity-migration.md) | Direction approved; delivery design draft. |
| [Commercial development](pending/commercial-development.md) | Exploratory. |

## Post-migration presentation work

Owner 2026-12-12: prioritize the native migration. U0–U6 preserve existing presentation and usability for parity and required verification; no new graphics or UX/UI improvements in the temporary web client. After U6, replan and implement [GFX-01](pending/newport-visual-pass.md), [UX-14.1–14.4](pending/game-mode-consolidation.md#ux-14--screen-redesigns-owner-2026-12-12) and other presentation enhancements in Unity. Preserve IDs and existing design notes; define Unity-specific file ownership and measured device exit gates before implementation. Failed physical checks get defect or regression fixes in the web client, never redesigns (Q21a A); escalate any parity or critical web maintenance blocker to the owner rather than starting a redesign. U0/U1 planning is queued as U0.1 (Q22 A).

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
- [NET-01 · Unity networking contracts](archive/net-01-contracts.md): done and archived 2026-12-12 (ADR-0011, `NET_PROTOCOL_V1.md`, 46-race corpus; NET-01.2.5 closed the last findings, Q36 A).
- Superseded standalone plans removed from the active tree on 2026-12-01; immutable history remains available: [original roadmap](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/ROADSTER_RACE_PLAN.md), [original execution plan](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/ROADSTER_RACE_EXECUTION_PLAN.md), [next improvements](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/docs/NEXT_IMPROVEMENTS_PLAN.md), [Tahoe and online roadmap](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/docs/TAHOE_AND_ONLINE_ROADMAP.md). Historical requirements/estimates are not current authorization.
- Circuit/art/physics specifications, ADRs, reviews, benchmark data and verification records remain intact. Plans moved to docs/plans on 2026-11-28; archived paths may be historical.
