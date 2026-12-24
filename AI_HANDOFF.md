# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (UX/UI) | 2026-12-24 | UX-14.1 to 14.3: layouts (all three approved); UX-14.5 new design (Q249) and UX-14.6 combined design (Q250), no code; the owner chooses one of the three (Q251). Do not build any of them yet | `docs/plans/pending/ux-14-layouts/**`, the UX-14 section of `docs/plans/pending/game-mode-consolidation.md`; owner permission 2026-12-24, only to record approvals and close the row: `docs/plans/PROGRESS.md`, `docs/plans/CLOSED_ITEMS.md`, `docs/plans/DECISIONS.md`, UX-14 status in `docs/plans/pending/unity-u3-delivery.md`; `AI_HANDOFF.md`, `docs/handoff-archive/2026-12.md` |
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

### 2026-12-24 — Claude Code (Graphics) — U3.2.4 + GFX-01.1: Newport's new look and its sea, in Unity

- **Commits.** Claim `c9172a6` on `9e6523e`; `91d3708` .1 car and lines; `00a21f7` .2 effects; `08b457a` .3 light and High; `1faf6d8`, `54ad814` the sea; `ecf889a`, `62e1951`, `b2f7439`, `c266da6` corrections; `d57f586`, `deff7cf`, `3c11f9b` records; then this release (`[skip ci]`).
- **Completed.** The whole of the former row 2. [What changed, costs, findings](docs/plans/pending/unity-u3-evidence.md#u324-and-gfx-011-newports-look-and-the-sea). Owner's choices: all four parts in one turn; no number badge on the 3D car, as on the web.
- **Open: U3.2.4.4, the owner's judgement.** Pictures on the owner's PC in `artifacts/visual-compare/u324-sea/` (`*-pair.png` is web beside Unity). Changes would be a second Graphics turn.
- **Cost on this PC.** Medium: 84 draw calls with four cars and 78 with one (limits 150 and 90), CPU time about the same, **graphics time 21 to 33 % higher at Newport**. High: about three times as high, because it had no post effects before. **Nothing here has run on an iPhone.**
- **Still worse than the web.** Jagged edges at Medium, darker wheel spokes, fainter shadows on the water. [List](docs/plans/pending/unity-u3-evidence.md#where-unity-still-looks-worse-than-the-web).
- **Findings.** Unity pictures before `08b457a` were sharper than a phone's. A build rewrites two URP settings files when effects change, and the export refuses that; both are committed now. Claude Code stops the export on this PC when memory is low; the owner's own PowerShell window finished it.
- **Proposed, not done (PM).** Put the [text for ADR-0012](docs/plans/pending/unity-u3-evidence.md#proposed-text-for-adr-0012) and the [parity rows](docs/plans/pending/unity-u3-evidence.md#parity-rows) into their files. Let session B compare Medium with and without 4× MSAA; U3.2.9 has to build that switch.
- **Checks run.** Clean import, EditMode 200, PlayMode 55 and a complete iOS export on `c266da6`, run by the owner (`hybrid-dt5j03u5`, [SHA-256](docs/plans/pending/unity-u3-evidence.md#checks)). A Windows player at Low, Medium and High on the content of `b2f7439`. On `deff7cf`: 72 tool tests, both bake checks, `pnpm typecheck`, `pnpm test` (1,950 passed, 19 skipped), `pnpm build`.
- **Not run.** iPhone. Browser, duel and legacy suites: no web, Core, Game, .NET or server file changed.
- **Skills used.** `unity:using-unity`, `unity-cli`, `unity-pipeline`, `light-scene`, `craft-game-floors`, `urp-postprocessing`.
- **Review requests.** U3.2.8.b covers the nine code commits, the sea included.
- **Deployment.** The push of `3c11f9b` started [Pages run 51494114217](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51494114217) and the [web test IPA 51494114233](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51494114233), because it changes files in `unity/Tools`. **Both were still running at this release**; read the results with `gh run view 51494114217` and `gh run view 51494114233`. The web game did not change. No Render deployment.
- **Unresolved.** F6 and the heavy-room part of F8 (row 6); OI-8, OI-12 to OI-16, OI-19, OI-20, OI-22.
- **Next action.** UX/UI takes [row 2](docs/plans/PROGRESS.md#next-queue), the new layouts UX-14.1 to 14.3: `claude --agent ux-ui --model opus --effort xhigh`.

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
