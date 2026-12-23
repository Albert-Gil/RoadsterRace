# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (Graphics) | 2026-12-23 | U3.2.4 and GFX-01.1: Newport car, effects, light and sea in Unity | `unity/Assets/RoadsterRace/`: `Runtime/{Vehicles,Effects,Venues,Newport}/**`, `Art/{Venues,Resources/Newport}/**`, `Settings/**`, `Tests/**`; Q236 A: `RaceView.cs`, `TestScene.cs`, `CourseView.cs`, `RoadsterRace.Runtime.asmdef`; `unity/Tools/venue-bake.mjs`, `unity/Tools/visual-compare*`, `unity/README.md` (capture section), `docs/ART_DIRECTION.md`, `docs/ASSET_RIGHTS.md`, `docs/plans/**`, `AI_HANDOFF.md` |
Follow the [working agreement](AGENTS.md#working-agreement-for-every-coding-agent-claude-code-chatgptcodex-cursor) to claim
and release the turn on GitHub. Use the current row and newest relevant entries to resume work.

## Entry template

```
### YYYY-MM-DD — <agent> — <short title>
- Commits: <hash> <subject> (main)
- Completed: …
- In progress / not finished: …
- Findings: … (verified / assumed)
- Proposed changes (not done): …
- Review requests: … (link docs/reviews/… when written)
- Disagreements / alternatives: …
- Unresolved: … (link docs/OPEN_ISSUES.md ids)
- Checks run: … ; not run: …
- Next actions: …
```

Older entries are in the [December](docs/handoff-archive/2026-12.md) and [November](docs/handoff-archive/2026-11.md) handoff archives.

## Entries

### 2026-12-23 — Claude Code (PM) — Unity may look better than the web, new layouts for three screens, queue of eight rows

- **Commits.** Claim `2cede26` on `cc81cca`; `3f21d3f` records; then this release (`[skip ci]`).
- **Owner answers.** "I approve the changes" for the proposal: Q239 A, Q240 A, Q241 A. New direction: the look need not match the web, it should be "great/very professional". Then two choices: **Q242 A** Newport sets the look now, **Q243** redesign Home, race setup and results now. **Q244 A** correct three outdated files. [Decisions](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14).
- **Queue.** [Eight rows](docs/plans/PROGRESS.md#next-queue). Row 2 is U3.2.4 with a higher goal and the sea (GFX-01.1). New: row 3 layouts UX-14.1 to 14.3, row 4 early review U3.2.8.a, row 6 U3.2.7. The screens are row 5; NET-03.1.5 is row 7 and OI-12.1 + OI-14.2 row 8.
- **For Graphics.** Improve on top of the baked scenery, in shaders, materials, light and settings; `venue-bake.mjs --check` must still pass.
- **Plan.** [U3 plan](docs/plans/pending/unity-u3-delivery.md): new [visual acceptance](docs/plans/pending/unity-u3-delivery.md#visual-acceptance) (the web is a reference and the minimum, not the target), goal for U3.2.4, files for row 5, [findings carried into U3.2.7](docs/plans/pending/unity-u3-delivery.md#carried-into-u327), two scopes for the U3.2 review. GFX-01, UX-14 and the migration plan follow.
- **Findings (read in the code).** Deleting the framework test breaks `BootstrapInfo.cs`, so row 5 needs files outside the UX/UI folders. `visual-compare` reads the test scene by name, so the scene stays until U3.6.3. No turn was assigned to record session A; row 5 now does it.
- **Unchanged.** Track shape, collisions, race results, 60 fps limits, draw-call limits, binding venue rules, and new scenery models after U6.
- **Schedule.** The extra work comes before session B. The 2–3 January target may slip; no new forecast was made. The PM sets dates after U3.2.4.
- **Outside the PM's files, with the owner's permission (Q244 A).** The lines that still gave the old rule are corrected in `docs/roles/ux-ui.md`, `docs/ai/tool-routing.md` and `docs/unity/PARITY_MATRIX.md` (PAR-130, PAR-131).
- **Reviews and issues.** No new review. OI-19 and OI-20 did not return in the last three Pages runs. No issue changed.
- **Housekeeping.** Three older entries moved to the [December archive](docs/handoff-archive/2026-12.md).
- **Checks run.** Internal links and anchors in the changed files, `git diff --check`. **Not run:** `pnpm`, Unity, browser, duel and device checks (documentation only).
- **Skills used.** `unity:using-unity` (index only, to name the skills in the rows).
- **Deployment.** None: documentation only, `[skip ci]`.
- **Unresolved.** F6 and the heavy-room part of F8 (row 7); OI-8, OI-12 to OI-16, OI-19, OI-20.
- **Next action.** Graphics takes [row 2](docs/plans/PROGRESS.md#next-queue): `claude --agent graphics --model opus --effort xhigh`. The owner's [session A](unity/README.md#owner-iphone-session-a-u316) can be done any day up to 25 December.

### 2026-12-23 — Claude Code (PM) — U3.2.4 queued with its scope, U3.2.5 + U3.2.6 queued behind session A

- **Commits.** Claim `c587484` on `6ecd2fc`; `28ea72c` records; then this release (`[skip ci]`).
- **Owner answer.** "approve, recommended for all, record and push": [Q236 A, Q237 A, Q238 A](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14).
- **Queue.** [Five rows](docs/plans/PROGRESS.md#next-queue). New row 2, U3.2.4 (Graphics), can start now. New row 3, U3.2.5 + U3.2.6 (UX/UI), waits for iPhone session A. NET-03.1.5 is now row 4 and OI-12.1 + OI-14.2 row 5.
- **Plan.** [U3.2.4 in detail](docs/plans/pending/unity-u3-delivery.md#u324-in-detail): three commits, what the web does per tier, files, water scope and exit gate. The date table shows U3.1.4 to U3.2.3 as completed on 23 December.
- **Findings (read in the code).** The car code gets no thrust, Hop, slip or impact data, so Graphics may edit named Unity-role files in that turn (Q236 A). On the web, bloom and ambient occlusion run only on High and Ultra, and the colour grade needs no extra render pass. `visual-compare` refuses drawing and racing views until U3.2.4 adds them.
- **Assumed, not tried.** Post effects on High can be switched on while the app runs, without changing the start scene or its tests.
- **OI-22** is deferred: web only, and Unity does not copy it.
- **Reviews.** No new file in `docs/reviews/` since AUD-01.1. U3.2.8.a remains the next review of the U3 commits.
- **Housekeeping.** Two older entries moved to the [December archive](docs/handoff-archive/2026-12.md).
- **Checks run.** All 40 internal links in the changed lines, `git diff --check`. **Not run:** `pnpm`, Unity, browser, duel and device checks (documentation only).
- **Skills used.** `unity:using-unity` (index only, to name the skills in rows 2 and 3).
- **Deployment.** None: documentation only, `[skip ci]`.
- **Unresolved.** F6 and the heavy-room part of F8 (row 4); OI-8, OI-12 to OI-16, OI-19, OI-20. For the owner's picture check in U3.2.4: reflections on wet sand were not part of Q237 and will be listed as a difference.
- **Next action.** Graphics takes [row 2](docs/plans/PROGRESS.md#next-queue), U3.2.4: `claude --agent graphics --model opus --effort xhigh`. The owner's [session A](unity/README.md#owner-iphone-session-a-u316) stays planned for 25 December.
