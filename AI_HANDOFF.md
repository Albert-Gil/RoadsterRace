# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Codex (Reviewer) | 2026-12-24 | U3.2.8.a early independent review | docs/reviews/**, AI_HANDOFF.md |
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

### 2026-12-24 — Claude Code (UX/UI) — "Start" in race setup, and a proposed screen with the stages of a race

- **Commits.** Claim `80b0af3` on `7adbd6c`; `dab4983`, `92f3726` UX-14.8; then this release (all `[skip ci]`).
- **Owner answer.** **Q252**: he likes the approved layouts with the garage as they are; "Draw racing line" and "Plan your lines" become "Start"; a transition screen must say very explicitly which stages a race has. [Decisions](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14).
- **Completed.** The button, and a [proposal for the stage screen](docs/plans/pending/game-mode-consolidation.md#ux-148-the-stages-of-a-race-proposed), as a mockup only (tab "Race start" of the [private page](https://claude.ai/artifact/7KVbGSBQSfEaZLf1e4agN8)).
- **Open: Q253.** Does the owner approve the stage screen, and does Solo Race go on by itself after 3 seconds (recommended) or wait for a tap? **Do not build that screen before his answer;** the rest of row 3 does not depend on it.
- **Proposed, not done (PM).** In `AGENTS.md`, after "Explanatory copy and the practice line belong only to the Tutorial": "Exception for Unity (Q252): the stage screen after Start names the stages of the race with one short line each." The three proposals of the entry below stay open.
- **Checks run** (this PC's Chrome only). 852 combinations of screen, iPhone, direction and text size; taps from seven kinds of race; the same on a copy laid out like the private page.
- **Not run.** iPhone, VoiceOver, Unity; the private page itself was not opened. `pnpm`, browser and duel suites: no code changed.
- **Skills used.** `game-ui-design`, `game-hud`, `craft-game-floors`, `create-ui` (loaded earlier in the session).
- **Deployment.** None: documentation only, `[skip ci]`.
- **Unresolved.** As in the entry below.
- **Next action.** The owner's answer to Q253 and his [iPhone session A](unity/README.md#owner-iphone-session-a-u316) (row 1); then row 3: `claude --agent ux-ui --model opus --effort xhigh`.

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
