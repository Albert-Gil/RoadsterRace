# RoadsterRace — roadmap and next queue

Canonical planning index for Claude Code, Codex and Cursor. Live ownership is in [AI_HANDOFF.md](../../AI_HANDOFF.md); technical defects in [OPEN_ISSUES.md](../OPEN_ISSUES.md). Update the relevant row and detailed plan together. Status terms: **proposed** (not approved for code), **approved**, **in progress**, **implemented**, **validated** (specified evidence obtained), **released** (confirmed deployment). Implementation alone is not release approval.

PM refresh 2026-12-23 (Q233, U3.0.3): **U2 is closed; U3.1.1 is implemented and verified.** Claude Code takes all non-review work through 4 January inclusive; ChatGPT/Codex models are reserved for reviews. The baseline Q20 routing resumes on 5 January. The Core turn (AUD-01.1.6, AUD-01.1.2) and U3.1.2 to U3.1.5 are done too ([evidence](pending/unity-u3-evidence.md)), and so are U3.2.1 to U3.2.3. **Third refresh the same day (Q236–Q238 A):** U3.2.4 is row 2 and can start now; U3.2.5 + U3.2.6 are row 3 and wait for the owner's iPhone session A, row 1. The [U3 acceleration window](pending/unity-u3-delivery.md#acceleration-window-through-2027-01-04-q228) (Q228) targets completion 2–3 January, with 4 January contingency; all quality gates remain. NET-03.1.5 and .6 remain and give way to U3 (Q209 A). Earlier refresh information is in the [Closed-items log](CLOSED_ITEMS.md#closed-items-log-since-2026-12-10).

**History is in two files (DOC-04.6, 2026-12-23):** owner decisions in [DECISIONS.md](DECISIONS.md), closed items in [CLOSED_ITEMS.md](CLOSED_ITEMS.md). Add new decisions and closures there, newest first, not here.

## Next queue

Do one item (or its published verification) per turn, top to bottom. Each row names its role ([roles](../roles/README.md)) and preferred agent (owner Q20, 2026-12-12: Claude Code for architecture, netcode and backend; ChatGPT/Codex for graphics and UX/UI; each reviews the other; any agent may still take a free seat; overridden temporarily by Q233 through 4 January). **Owner** rows are physical checks, and any fix they need goes to the bracketed role. Closures and status history are in the [Closed-items log](CLOSED_ITEMS.md#closed-items-log-since-2026-12-10); owner decisions since 2026-12-14 in the [recent Decision log](DECISIONS.md#decision-log-owner-decisions-from-2026-12-14).

| Order | ID | Work | Role | Preferred agent | Exit gate |
| --- | --- | --- | --- | --- | --- |
| 1 | [U3.1.6](pending/unity-u3-delivery.md#iphone-sessions) | iPhone session A, planned for 25 December, about 25 minutes. The app is ready on the owner's PC: [check and install it](../../unity/README.md#session-a-build), then [the steps](../../unity/README.md#owner-iphone-session-a-u316). **While it is pending, row 2 may go ahead (Q232 A);** row 3 waits for it. | Owner [Unity] | — | ADR-0013 accepted; pads hold two independent touches; a real race ends normally. |
| 2 | [U3.2.4](pending/unity-u3-delivery.md#u324-in-detail) | **Can start now; it need not wait for row 1 (Q232 A).** Car and look on Newport, one turn with three commits: **.1** roadster, paints, badges and route lines; **.2** tire marks, vapour, puffs and dust; **.3** shadows, sky, venue light, reflections on rails and glass, colour grade and vignette, and bloom and ambient occlusion on High. It may stop after any of them. Named Unity-role files may be edited to connect the new visuals (Q236 A). Water: only the too strong shallows and surf (Q237 A). Skills: `unity:using-unity`, `unity-cli`, `unity-pipeline`, `light-scene`, `craft-game-floors`, `urp-postprocessing`. | Graphics | Claude Code Opus 5.6 XHigh (Q228, Q233; until 4 Jan) | [Full gate](pending/unity-u3-delivery.md#u324-in-detail): web and Unity pictures at Medium with drawing and racing views, and one pair at High; at most 150 scene draw calls with four cars and 90 with one, effects running; 0 bytes per frame from effects; race hashes unchanged; clean import, EditMode, PlayMode and a completed iOS export. |
| 3 | [U3.2.5 + U3.2.6](pending/unity-u3-delivery.md#u32--complete-solo-race-on-newport-island) | **Waits for row 1:** the UI framework must be accepted first ([ADR-0013](../adr/0013-unity-ui-framework.md)). Queued now so that no extra PM turn is needed (Q238 A). One UX/UI turn, one commit each: **U3.2.5** shared UI kit, Home, Solo setup, Settings, Touch test and error screen; **U3.2.6** planning rail, preview, ready, countdown, race display, pads, pause and results. Before planning, check which Unity-role files the screens need and ask the owner about them, as Q236 did for row 2. Skills: `unity:using-unity`, `unity-cli`, `unity-pipeline`, `create-ui`, `craft-game-floors`. | UX/UI | Claude Code Opus 5.6 XHigh (Q228, Q233; until 4 Jan) | As in the [plan rows](pending/unity-u3-delivery.md#u32--complete-solo-race-on-newport-island): screens and copy match web captures in both orientations; every control has a spoken label and stays inside the safe area; pads are 73.6 and 66 px with one owner per touch. |
| 4 | [NET-03.1.5](pending/net-03-1-prototype-server.md#tasks) | Measure traffic by three windows and load, including the heaviest circuit, slow readers and simultaneous reconnects. **Only when no U3 row can start** (Q209 A). Also measure a six-car, six-lap race against 2,000 B/s: that limit decides for long races (Q231 A). | Netcode | Claude Code Opus 5.6 XHigh (Q228; until 4 Jan) | Plan's measurement gate, raw evidence and hashes of unaffected rooms; no Render claim. |
| 5 | OI-12.1 + OI-14.2 | **Can start whenever the turn is free (Q214, Q222 A).** One Developer turn: this order, one commit each, one push. If OI-12.1 misses its gate, stop and hand off without OI-14.2. **OI-12.1:** stop the Vite development server watching `unity/` and `artifacts/` (`server.watch` in `vite.config.ts`; only that file changes) ([OI-12](../OPEN_ISSUES.md)). It should not change the built site; confirm that. **OI-14.2:** make the held-thrust test use the test clock: load that one test in `tests/browser/prototype.spec.ts` with `REAL_SPEED` from `tests/browser/ui.ts` ([OI-14](../OPEN_ISSUES.md)). Only that file changes: no timeout change, and the other tests in it stay as they are, because the "foreground stall" test needs the automatic pause. | Developer | Claude Code, Sonnet High | **OI-12.1:** first page load on a new server with the normal command is under 180 s on this PC, with cold and warm times recorded; editing a file in `src/` still refreshes the page; the built output is unchanged. **OI-14.2:** the test passes twice with software rendering and once with `WEBGL_BACKEND=d3d11`, and the whole file is compared before and after. Typecheck, unit tests and build pass. OI-14 is then closed. |

**What can overlap.** No agent writes in parallel. The owner can do row 1 and the optional OI-14.1.1 check during any agent turn. Row 5 fills a free turn when no higher row can start; do not interrupt a live published claim.

**Temporary model routing (Q228 amended by Q233).** Through 4 January 2027 inclusive (Europe/Madrid), ChatGPT/Codex models (including helpers) are **review only**; Claude Code owns all other turns, including PM, Developer, Netcode, Unity, Graphics and UX/UI and author fixes. Prefer Claude Opus 5.6 often, XHigh for high-risk work, complex graphics, integration, optimisation and Claude reviews where independent; Opus 5.6 High for other substantial work; Sonnet High for routine tasks. Codex Astra 6.3 High for independent reviews (supported High/Medium only, never XHigh). Preserve independent coverage of both authors, roles, one-writer policy, acceptance gates, and all owner checks. This overrides Q20 and Q228's earlier platform recommendations only through 4 January; revert on 5 January unless extended. [Task-level U3 dates/routing and grouping](pending/unity-u3-delivery.md#acceleration-window-through-2027-01-04-q228).

### Audit findings (AUD-01.1)

From the [audit of 2026-12-22](../reviews/2026-12-22-codex-audit-01-1.md#findings), sorted in AUD-01.1.1.1. **F1 to F5 are closed (2026-12-23; F1, F2 and F5: [evidence](pending/unity-u2-evidence.md#queue-row-1-verification-2026-12-23); F3 and F4: [report](../benchmarks/2026-12-23-aud-01-1-6-allocations.md)) and so is F7 ([evidence](pending/unity-u3-evidence.md#u312-app-shell-and-phase-machine)); F6 and F8 are open.** A finding closes when its gate is met with evidence and it is answered in the report.

| Finding | What is wrong | Task | Role | Exit gate | Waits for |
| --- | --- | --- | --- | --- | --- |
| F1 · P1 | The gate checker passes a run with missing races or skipped comparisons | [AUD-01.1.1.2](pending/unity-u2-delivery.md#checker-fixes-from-the-audit-aud-01112-and-aud-0113) | Unity | Missing, duplicate and uncompared races are rejected; a complete run passes: **met 2026-12-23** | Closed |
| F2 · P1 | The checker accepts a missing build ID or a wrong setup, and can report a failed run as a bad recording | AUD-01.1.1.2 | Unity | Each faulty setup is rejected; a valid missed limit is always reported as missed: **met 2026-12-23** | Closed |
| F3 · P1 | U3 demands no memory allocation while racing, but the race step allocates on every tick and its files are closed | [AUD-01.1.1.3](pending/unity-u3-delivery.md#amendment-from-the-audit-aud-01113-and-aud-0115) set the boundary (done); [AUD-01.1.6](pending/unity-u3-delivery.md#core-turn-aud-0116-and-aud-0112) does the work | PM, then Netcode | Boundary decided and in the U3 plan: **met**. [Figures before and after](../benchmarks/2026-12-23-aud-01-1-6-allocations.md), a Unity Profiler check and all 80 races unchanged: **met 2026-12-23**. U3.2.7 proves the whole racing loop | Closed |
| F4 · P2 | A raw race snapshot leaves out CPU pace, so a restored Solo race drifts one tick later | [AUD-01.1.2](pending/unity-u3-delivery.md#core-turn-aud-0116-and-aud-0112) | Netcode | Three tick-202 continuations match; wording corrected; state hash version 1 unchanged: **met 2026-12-23** | Closed |
| F5 · P2 | The corpus checker reads a missing mismatch count as zero | AUD-01.1.3 | Unity | Missing, null and negative counts are invalid; the committed Editor export still passes: **met 2026-12-23** | Closed |
| F6 · P2 | The drawn lines sent at race start can alone exceed the 2 KB/s limit | [AUD-01.1.4](pending/net-03-1-prototype-server.md#amendment-from-the-audit-aud-0114) (done), then NET-03.1.1 (done: [start and rejoin sizes](../benchmarks/2026-12-23-net-03-1-1-sizes.md)) and .5 | PM, then Netcode | Steady, start or rejoin, and whole-session traffic reported separately in both directions | NET-03.1.5; start and rejoin limits before NET-03.4 |
| F7 · P2 | U3 names no owner for several files, and nobody may fix UI or Graphics findings | [AUD-01.1.5](pending/unity-u3-delivery.md#amendment-from-the-audit-aud-01113-and-aud-0115) (done), then U3.1.2 | PM, then the U3 roles | Every file has one owner and fixes go to the owning role: **met**. Clean build and test discovery in [U3.1.2](pending/unity-u3-evidence.md#u312-app-shell-and-phase-machine): **met 2026-12-23** | Closed |
| F8 · P2 | The server plan has no slow-reader test, no queue limits and no way to load heavy rooms | AUD-01.1.4 (done), NET-03.1.3 and .4 (done: [limits, slow reader, joint reconnect](pending/net-03-1-prototype-server.md#net-0313-and-net-0314-evidence-2026-12-23)), then .5 for heavy rooms | PM, then Netcode | Bounded queues; a slow reader or a mass reconnect leaves other rooms' hashes and ticks unaffected | NET-03.1.5 heavy-room measurements |

**Why F3 has two tasks.** U2.1-G.2, the gate and NET-03.1 all wait for AUD-01.1.1. The Core change must come after the gate, because changing the app now would need a new gate build. So AUD-01.1.1.3 answers F3 for Q191 A, and the work is AUD-01.1.6. **AUD-01.1.1 is complete since 2026-12-23:** the AUD-01.1.1.2 fixes are verified and AUD-01.1.1.3 is recorded (Q216 A). F3 closed the same day with AUD-01.1.6's evidence.

**Plan verdicts, both applied 2026-12-23.** [U3](pending/unity-u3-delivery.md): amended before implementation (F3, F7). [NET-03.1](pending/net-03-1-prototype-server.md): goes ahead in the Q209 A order, with F6 and F8 added. The milestones and approved limits are unchanged.

### Deferred, periodic and waiting work

GAME-06.5.3 (F4 of the GAME-06.5 review, sustained checkpoint traffic measurement) is deferred, not queued, until [OI-8](../OPEN_ISSUES.md) capacity or Render cost needs action again (Q164 A); it is web-only work the native cutover would retire.

**AUD-01 periodic audits.** AUD-01.1 was completed on 2026-12-22 ([report](../reviews/2026-12-22-codex-audit-01-1.md)). **Next: AUD-01.2, due 2027-01-06**, 15 calendar days later (Q156 A). Reviewer, preferably Codex GPT-6.3 Astra High. It blocks nothing while it waits; the PM queues it at a free turn when due. If no new milestone has been completed and evidenced by then, the [audit policy](../reviews/README.md#periodic-deep-audits) allows a light readiness check and a deferral. It also checks the closure of F1 to F8.

**Proposed Unity device lifecycle work:** [IOS-02 and IOS-02.1](pending/foreground-screen-awake.md#tasks) belong to U5 and IOS-02.2 to U7.

**NET-03.1.6, waiting for NET-03.1.5 (not queued, Q229 A).** Reviewer, Codex GPT-6.3 Astra High: [independent review](pending/net-03-1-prototype-server.md#tasks) of NET-03.1.1 to .5. Exit gate: report filed; every P0 and P1 answered before NET-03.2 relies on the server.

**OI-14.1.1, optional owner check, any time (not queued, Q229 A).** Hold a physical Space key for 10 seconds in a Time Trial race ([steps](../handoff-archive/2026-12.md#2026-12-22--claude-code-developer--oi-141-held-thrust-test-timeout-diagnosed-no-gameplay-defect-found)). OI-14.1 checked this in the owner's Chrome with a simulated hold and real taps, and it behaved correctly ([OI-14](../OPEN_ISSUES.md)); only a physically held key is untested, and nothing waits for it. Pass: one burst per press, Thrust ready again after about 5 s, and a new press fires again. A PAUSED screen or a crash is not a thrust fault: repeat the check. Any fix goes to the Developer.

**Waiting on triggers (not queued):** [U1.2.1](pending/unity-u0-u1-delivery.md#u1-tasks--feasibility) hosted Unity iOS CI green (Unity role; starts when a supported unattended Personal activation exists and the owner has provisioned it in GitHub Secrets, Q47 A); B23.1 public Grand Prix, B33.2 seven/eight seats, B33.3 hosting expansion; they start only on owner approval or a measured §10 trigger. B33.1 six seats is closed for Free: Gate B failed on 2026-12-06 and the owner chose four seats (Q10); public `/health` reports `maxSeats` 4. SYNC-01.7 contact stays opt-in (`?ownContact=1`). GFX-01 and all UX-14 screens (UX-14.1–14.4) are deferred until after U6 native cutover, for Unity implementation only (owner 2026-12-12, superseding Q18 A). See the [native migration plan](pending/native-unity-migration.md#rules-and-open-decisions).

## Playtest backlog status

The 2026-12-03 playtest notes map to the tasks above. The first lobby changes are implemented in `dffd1e9` (UX-03.1, UX-04.1, B32.4). B32.3 was accepted by the owner on 2026-12-15, without item-level device evidence. B34–B36 cover remaining private-room UX, and VEH-01–VEH-06 cover very long-term vehicles and cosmetics. Track new work in the linked plans. Use this queue and the plans for tracking instead of GitHub Issues.

**Released — [CUP-05–CUP-07 · Speed Cup mobile usability](pending/paddock-circuits-cup.md#speed-cup-mobile-usability-follow-up-owner-feedback-2026-12-03) and [UX-13 · Consistent Home navigation](pending/game-mode-consolidation.md#ux-13--consistent-home-navigation-across-menus):** Speed Cup has first-screen code entry, a responsive lobby and the same Home icon and position as Private Race. CUP-07 covers Speed Cup in browser CI. UX-13 adds the shared Home control across local menus while preserving exit safeguards. [Portrait and landscape browser checks](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47225568080) passed on `1cc3a98`. Physical iPhone verification is pending.

Owner disposition 2026-12-16: U1.4.2 accepted explicitly by the owner; no individual physical test results or exports supplied. U1.5 subsequently validated; U1.7 queued. See the [acceptance record](../../unity/README.md#u142-iphone-16-pro-max-acceptance).

## Active plans

| Plan | Status |
| --- | --- |
| [Private Multiplayer 2.0](pending/private-multiplayer-2.md) | Foundations, lifecycle, GP and Radio implemented; validation, rollout and B29/B30 remain. B32.3 was accepted by the owner on 2026-12-15, without item-level device evidence. §14 is the detailed B-ticket ledger; do not duplicate it here. |
| [Online prediction and server refresh](pending/online-prediction-refresh.md) | Client playback fixes implemented at 20 Hz. Rival handset acceptance is pending. SYNC-01.1b/c accepted 2026-12-12 (Q16 A) and closed by SYNC-01.1d. |
| [Paddock, circuits and Weekend Cup](pending/paddock-circuits-cup.md) | Stages 1–5 released (#110, 00939c4). CUP-01–CUP-04 implemented 2026-12-02 (Speed Cup name, word-plus-digit codes, drawing recovery, 30 s drawing limit). [Owner checks](pending/paddock-circuits-cup-owner-steps.md). |
| [U0.1 · Unity U0/U1 delivery](pending/unity-u0-u1-delivery.md) | U0 done; U1 closed by owner approval 2026-12-17 (Q152–Q155 A). U1.2.1 waits under Q45 A and Q47 A; U1.7.2 deferred. Status history in the [Closed-items log](CLOSED_ITEMS.md#closed-items-log-since-2026-12-10). |
| [U2 · Portable core](pending/unity-u2-delivery.md) | **Closed 2026-12-23 (Q229 A).** The iPhone gate U2.1-G [met every limit](../benchmarks/2026-12-23-u2-1-g-gate.md) and was accepted (Q227 A). F3 and F4 carried over to the Core turn and closed the same day. The plan stays in `pending/` while U3 uses its gate limits and F10 rule. |
| [U3 · Native presentation](pending/unity-u3-delivery.md) | **Approved 2026-12-22 (Q199–Q204 A).** Six milestones; **U3.1.1 to U3.1.5 and U3.2.1 to U3.2.3 implemented and verified ([evidence](pending/unity-u3-evidence.md)); iPhone session A (U3.1.6) and U3.2.4 next.** U3.2.4 need not wait for iPhone session A (Q232 A); its [scope and gate](pending/unity-u3-delivery.md#u324-in-detail) were set on 2026-12-23 (Q236 A, Q237 A). [Audit amendment](pending/unity-u3-delivery.md#amendment-from-the-audit-aud-01113-and-aud-0115) (Q216 A, Q218 A); [acceleration amendment](pending/unity-u3-delivery.md#acceleration-window-through-2027-01-04-q228) (Q228, U3.0.2), adds U3.1.4.1 and groups compatible turns, aims 2–3 January with 4 January contingency. |
| [NET-03.1 · Prototype race server](pending/net-03-1-prototype-server.md) | **Approved 2026-12-22 (Q208–Q211 A).** Six tasks; **NET-03.1.1 to NET-03.1.4 are done (2026-12-23), next is NET-03.1.5, when no U3 row can start.** [Amended](pending/net-03-1-prototype-server.md#amendment-from-the-audit-aud-0114) after the audit (Q219 A, Q220 A). |
| [GFX-01 · Newport Island visual pass](pending/newport-visual-pass.md) | Deferred until after U6; Unity only. Includes [GFX-01.1 · Sea and ocean rendering](pending/newport-visual-pass.md#gfx-011--sea-and-ocean-rendering), high priority within the graphics stage (Q235); no change to the migration queue. |
| [Dynamic camera](pending/race-camera-zoom.md) | Implemented 2026-12-08; owner iPhone check CAM-05.3 closed by owner approval 2026-12-15. |
| [Native Unity migration](pending/native-unity-migration.md) | Direction approved; delivery design draft. |
| [TOOL-02 · Claude Code may push `main`](pending/git-push-permission.md) | Implemented 2026-12-13 (Q103 B, TOOL-02.5 yes): hook, settings, `AGENTS.md`, `CLAUDE.md`, role files; only `git push origin main`, no prompt; effective in sessions only after the owner removes the matching user/org deny rules. All five tasks done. |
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
- [DOC-03 · Slim AGENTS.md below 32 KiB](archive/agents-md-slimming-doc-03.md): done and archived 2026-12-13 (`AGENTS.md` 30,661 bytes; review F1/F2 fixed, Q83–Q86 A).
- [TOOL-01 · AI tooling and skill routing](archive/ai-tool-routing.md): Approved 2026-12-13 (Q66–Q71 A); TOOL-01.2 done 2026-12-13 (Q72–Q74 A; [routing doc](../ai/tool-routing.md)); TOOL-01.3 and TOOL-01.5 done 2026-12-13; TOOL-01.4 queued 2026-12-15; [TOOL-01.6](archive/ai-tool-routing.md#tool-016--persistent-codex-specialists) implemented (Q78), TOOL-01.6.1 done 2026-12-13 ([review](../reviews/2026-12-13-codex-tool-01-6-1.md), no findings, Q98 A); TOOL-01.4 closed 2026-12-15 (Q138 A). All items done; archived 2026-12-15 (Q140 A; links fixed in `docs/ai/tool-routing.md` and the TOOL-01.6.1 review).
- **TOOL-03 · Load skills and plugins first**: done 2026-12-23 (owner request in the U3.1.4 session). One rule and a table by role in [`docs/ai/tool-routing.md`](../ai/tool-routing.md#load-skills-first), linked from `AGENTS.md`, `docs/roles/README.md` and the six Claude launchers; the Codex launchers already had it. No plugin was switched on or off.
- Superseded standalone plans removed from the active tree on 2026-12-01; immutable history remains available: [original roadmap](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/ROADSTER_RACE_PLAN.md), [original execution plan](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/ROADSTER_RACE_EXECUTION_PLAN.md), [next improvements](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/docs/NEXT_IMPROVEMENTS_PLAN.md), [Tahoe and online roadmap](https://github.com/Albert-Gil/RoadsterRace/blob/53628ae29498c31e0b54d0c582e465cc724ac748/docs/TAHOE_AND_ONLINE_ROADMAP.md). Historical requirements/estimates are not current authorization.
- Circuit/art/physics specifications, ADRs, reviews, benchmark data and verification records remain intact. Plans moved to docs/plans on 2026-11-28; archived paths may be historical.

## Decision log (owner decisions from 2026-12-14)

Moved to [DECISIONS.md](DECISIONS.md#decision-log-owner-decisions-from-2026-12-14). Search it by `Q` number; do not read it whole.

### Questions Q215–Q220 as asked

Moved to [DECISIONS.md](DECISIONS.md#questions-q215q220-as-asked).

## Decision log (owner decisions before 2026-12-14)

Moved to [DECISIONS.md](DECISIONS.md#decision-log-owner-decisions-before-2026-12-14).

## Closed-items log (since 2026-12-10)

Moved to [CLOSED_ITEMS.md](CLOSED_ITEMS.md#closed-items-log-since-2026-12-10). Search it by item ID; do not read it whole.
