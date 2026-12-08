# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| none | — | — | — |

Follow the [working agreement](AGENTS.md#working-agreement-for-every-coding-agent-claude-code-chatgptcodex) to claim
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

### 2026-12-08 — Claude Code — SYNC-01.7: predicted contact with the nearest drawn rival (opt-in)

- **Start line:** `contactRival`, `meetRival` and `rivalBody` in [`own-predictor.ts`](src/duels/own-predictor.ts); `ownContact`, `nearestRival` and the rivals-first render pass in `main.ts`; [plan row](docs/plans/pending/online-prediction-refresh.md).
- Range `d326ea8` · this release (claimed and released in one commit). Owner asked to proceed. Behind `?ownContact=1` (kept per browser; `?ownContact=0` off): your predicted car meets the nearest rival within 12 m where it is drawn, carried along its drawn motion to each predicted tick, with your half of the room's contact rules (half the overlap, shared impulse, barrier sweep, speed limit) and the ghost start. The rival never moves locally; room checkpoints still replace the prediction; the disagreement fallback stays quiet for 1 s around a predicted or room contact. Also removed the stale "Future: dynamic race camera" roadmap row.
- Checks: typecheck, `vitest` 1,390 (4 new; the quiet-window test fails without its fix), duel `latency` with `DUEL_OWN_CONTACT=1` (1 predicted contact, no reversal), `private` 9/9 with defaults.
- **Codex verify:** the drawn-rival time alignment (drawn pose vs room-time estimate) and the correction size after a contact the room did not see. **Owner:** race a friend on iPhone with and without `?ownContact=1`; say whether bumps feel better, then default on or drop.

### 2026-12-08 — Claude Code — Race camera: closest zoom 60 m (owner)

- **Start line:** `RACE_CAMERA.minSpanM` in [`race-camera.ts`](src/presentation/race-camera.ts); saved zoom load in `main.ts`.
- Range `2b4f941` · this release (claimed and released in one commit). Owner: zoom works well but went in too far. Closest view 30 m → 60 m across (default 70 m unchanged); a saved zoom below 60 m loads as 60 m. AGENTS.md and the CAM plan updated.
- Checks: typecheck, `vitest` 1,386, browser `race-camera` 3/3.
- **Codex verify:** pinch, wheel and +/- all stop at 60 m. **Owner:** say if the 70 m default should also open wider.

### 2026-12-08 — Claude Code — RESP-01–RESP-10: menus and screens fit every iPhone size

- **Start line:** [`tools/ui-audit/`](tools/ui-audit/) (`inspect.mjs` detector, `screens.mjs`, `responsive-audit.mjs`); RESP block at the end of [`style.css`](src/style.css); `standingsTable` in [`cup/client.ts`](src/cup/client.ts); [plan](docs/plans/pending/responsive-ui.md).
- Range `28584f8` (claim) · this release. Audit of 13 screens × iPhone SE/13/17 Pro/17 Pro Max, portrait and landscape: 55 findings on the small phone (split titles, wrapped buttons and circuit lengths, cup standings splitting words, small targets) → 0 of 104 checks, also with 20-character driver names. No word breaks mid-word (`overflow-wrap:break-word`); buttons and kickers stay on one line; circuit cards and challenge titles scale with their card; cup standings scroll sideways instead of clipping; room code drops under the title on narrow panels. New guards: browser `responsive.spec` (SE, 13) and duel `responsive.spec` (online screens).
- Checks: typecheck, `vitest` 1,386, browser `responsive`, `race-settings`, `drawing-layout` pass; duel `responsive`, `cup` pass (`CUP-05` caught a clipped standings table, fixed). Local `presentation-polish` race tests are paused by a window blur in this sandbox; they fail the same way on `84b38ae`, which passed CI #327 (environment, not this change).
- **Codex verify:** no clipped text (`overflow:hidden` on buttons only ellipsizes); landscape on small phones. **Owner:** RESP-11 check on a real iPhone 13/SE.

### 2026-12-08 — Claude Code — Phone sector drawing: a finished lap now always moves on

- **Start line:** `crossedFinish` in [`start-finish.ts`](src/core/start-finish.ts); `end()`/`accept()` in [`drawing/session.ts`](src/drawing/session.ts).
- Range `15182cc` (claim) · this release. Owner: on some circuits a lap finished at the right place never moved on. Cause (verified): phone sectors compiled only when course progress reached 90 %, and a compile failure below 100 % silently reopened the sector. Course progress under-counts some lines (Launchsite utility-wing Hop practice lap: 46 %), so a valid lap stayed open. Now a lift that the compiler's own finish rule closes (`trimDrawing`) is compiled, and a line that crossed the finish shows the compiler's reason instead of waiting.
- Probe: every circuit × branch practice lap in 3 and 4 sectors reaches preview (before: Launchsite utility-wing stuck). Checks: typecheck, `vitest` 1,386 (2 new), browser `sector-drawing` 5/5.
- **Codex verify:** a mid-lap lift near the gate still continues; desktop whole-lap drawing unchanged. Open question: `drawnProgress` itself under-counts that shortcut (sector boundaries only).
