# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (UX/UI) | 2026-12-24 | UX-14.8: "Start" in race setup and a transition screen with the stages of a race (owner, Q252); layouts only, no code | `docs/plans/pending/ux-14-layouts/**`, the UX-14 section of `docs/plans/pending/game-mode-consolidation.md`; records only: `docs/plans/PROGRESS.md`, `docs/plans/CLOSED_ITEMS.md`, `docs/plans/DECISIONS.md`, UX-14 references in `docs/plans/pending/unity-u3-delivery.md`; `AI_HANDOFF.md`, `docs/handoff-archive/2026-12.md` |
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

### 2026-12-24 — Claude Code (UX/UI) — Layouts for Home, race setup with a garage, and results approved

- **Commits.** Claim `74ed835` on `092d81c`; `c2227a7` Home and style; `d1bde00` logo and icon; `5b3c361` setup; `578d767` results; `6219861`, `b4ab7ac`, `b508f87`, `bdc20dc` UX-14.5; `cdbeab7`, `f3609df`, `3f90f02` UX-14.6; `d5de18b`, `54c364aa` garage and records; then this release (all `[skip ci]`).
- **Completed.** The former row 2. [Spec](docs/plans/pending/game-mode-consolidation.md#ux-14--screen-redesigns-owner-2026-12-12); mockups in `docs/plans/pending/ux-14-layouts/index.html` ([private page of the owner](https://claude.ai/artifact/7KVbGSBQSfEaZLf1e4agN8)). Layouts only: nothing is built in Unity.
- **Owner answers.** Q245 to Q248 approve Home, icon, race setup and results. Q249 and Q250 asked for two other designs of the whole app; **Q251** keeps the approved one and takes only the garage of the combined one. [Decisions](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14).
- **For row 3.** Build from `ux-14-layouts/`, **not** from its folders `redesign/` and `blend/`. U3.2.5 needs Home, Solo setup, the first garage and typing a name; it also adds the Bold Italic font, larger circuit pictures, the car pictures, the logo and the app icon, with their `ASSET_RIGHTS.md` entries.
- **Rule that changes in Unity.** The garage shows locked paints with a lock; until now they were visible only in the Collection.
- **Proposed, not done (PM).** (1) Say so in `docs/PROGRESSION.md`, "locked previews are in Collection". (2) Decide whether the saved-tournament card on Home belongs to U3.3.4 or U3.5.2; the plan names both. (3) Decide when [UX-14.7](docs/plans/pending/game-mode-consolidation.md#ux-147-home-once-the-tutorial-starts-by-itself-deferred) starts: tutorial at first launch, its tile becomes Garage or Online, Multiplayer says that it is local.
- **Checks run** (this PC's Chrome only). Approved mockup: 720 combinations of screen, iPhone, direction and text size; taps through the garage and the Collection, also on a copy laid out like the private page. Combined mockup: 696 layouts, walk-through and every button. Links in the changed files.
- **Not run.** iPhone, VoiceOver, Unity. The private pages themselves were not opened (Chrome was not connected). `pnpm`, browser and duel suites: no code changed.
- **Skills used.** `game-ui-design`, `game-hud`, `craft-game-floors`, `create-ui`, `unity:using-unity`. Subframe did not connect; Canva image generation is switched off for the owner's team.
- **Review requests.** None; U3.2.8.b covers the screens once they are built.
- **Deployment.** None: documentation only, `[skip ci]`.
- **Unresolved.** U3.2.4.4 (owner's judgement of Newport); F6 and the heavy-room part of F8 (row 5); OI-8, OI-12 to OI-16, OI-19, OI-20, OI-22.
- **Next action.** The owner's [iPhone session A](unity/README.md#owner-iphone-session-a-u316) (row 1), then row 3: `claude --agent ux-ui --model opus --effort xhigh`. The review in row 2 can run at any time.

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
