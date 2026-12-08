# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code | 2026-12-08 | RESP-01–RESP-10 responsive menus and UI | src/style.css, src/ui/, src/presentation/, src/duels/, src/cup/, tools/ui-audit/, tests/, docs/ |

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

### 2026-12-08 — Claude Code — Phone sector drawing: a finished lap now always moves on

- **Start line:** `crossedFinish` in [`start-finish.ts`](src/core/start-finish.ts); `end()`/`accept()` in [`drawing/session.ts`](src/drawing/session.ts).
- Range `15182cc` (claim) · this release. Owner: on some circuits a lap finished at the right place never moved on. Cause (verified): phone sectors compiled only when course progress reached 90 %, and a compile failure below 100 % silently reopened the sector. Course progress under-counts some lines (Launchsite utility-wing Hop practice lap: 46 %), so a valid lap stayed open. Now a lift that the compiler's own finish rule closes (`trimDrawing`) is compiled, and a line that crossed the finish shows the compiler's reason instead of waiting.
- Probe: every circuit × branch practice lap in 3 and 4 sectors reaches preview (before: Launchsite utility-wing stuck). Checks: typecheck, `vitest` 1,386 (2 new), browser `sector-drawing` 5/5.
- **Codex verify:** a mid-lap lift near the gate still continues; desktop whole-lap drawing unchanged. Open question: `drawnProgress` itself under-counts that shortcut (sector boundaries only).

### 2026-12-08 — Claude Code — Fix CI run #325: predicted own car stepped back on fallback

- **Start line:** `target()`, `raw()` and `MAX_PREDICTION_TICKS` in [`own-predictor.ts`](src/duels/own-predictor.ts); callers in `main.ts` and `own-car-parity.ts`.
- Range `04602e7` (claim) · this release. Run #325 (`09c04cb`, private-duels shard 1, `latency.spec`) saw a 2.5 m backward step with `predicting` true → false. Reproduced on one CPU: a predicted finish (1-lap race) and a 0.75 s horizon during slow frames both fell back to the trailing drawn pose. A finished prediction now holds at the line, the horizon is 2.5 s, and the prediction clock never runs backwards (0.5–2× real time).
- Checks: typecheck, `vitest` 1,384, `latency.spec` 3/3 under `taskset -c 0` (failed 2/2 before), `private` + `grand-prix` 10/10; replay travel p95 ≤ 0.045 m, no reversals.
- **Codex verify:** the clock bounds against the replay; fallback only at recovery and countdown.

### 2026-12-08 — Claude Code — Dynamic race camera; SYNC-01.6/01.8; rival buffer 80 ms default; RESP plan and audit

- **Start line:** [`race-camera.ts`](src/presentation/race-camera.ts), `setRaceCamera` in [`scene.ts`](src/presentation/scene.ts), `updateRaceCamera` and zoom input in `main.ts`, Settings › Race camera; `takeCues`/`heardFromRoom` in [`own-predictor.ts`](src/duels/own-predictor.ts); `predictionLead` in [`playback.ts`](src/duels/playback.ts); [responsive plan](docs/plans/pending/responsive-ui.md) and `tools/ui-audit/responsive-audit.mjs`.
- Range `7df54f5` (claim) · this release. CAM: owner accepted Q-CAM-1…7; Follow default (one player, incl. online and Speed Cup Watch), shared view on one device, pinch/wheel/+−, zoom memory and Whole course setting; AGENTS.md racing exception; automated browsers default to Whole course. SYNC-01.6 ability sounds at the predicted press (room copy skipped once); SYNC-01.8 full round-trip prediction lead (250 ms: position p50 2.65 → 0.75 m); checkpoints every 3rd frame (local four-seat 47 → 96 kbps/seat); SYNC-02.1 adaptive 80 ms rival buffer default (`?duelRivalBuffer=100` control). SYNC-01.7 contact prediction proposed only.
- Checks: typecheck, `vitest` 1,383, browser `race-camera` 3/3, `hop` 7/8 (the 8th needs ffmpeg for video, environment), `multiplayer` 6/6, duel `latency` (×2), `private` 9/9, `grand-prix` 1/1.
- **Codex verify:** camera never reads race state; pinch never takes ability touches; cue de-duplication; rival default. **Owner:** iPhone check of camera (CAM-05.3); run `artifacts\sync044.ps1` (SYNC-04.4); RESP fixes next.

### 2026-12-08 — Claude Code — Owner prediction on by default; CAM task breakdown

- **Start line:** `predictOwn` in [`main.ts`](src/main.ts); `OWN_CHECKPOINT_FRAMES` in [`own-predictor.ts`](src/duels/own-predictor.ts) and `sendCheckpoints` in [`duel-room.ts`](server/duel-room.ts); [CAM breakdown](docs/plans/pending/race-camera-zoom.md#task-breakdown-2026-12-08).
- Range `ece5a59` (claim) · this release. Owner decision: prediction default on (`?ownPredict=0` rollback per browser); checkpoints every 2nd frame (replay unchanged at 1/2/3 frames; ~7.7 KB/s per seat). Dynamic zoom/camera split into CAM-01.1…CAM-05.3 with owner questions Q-CAM-1…7 (approval gate; no camera code yet).
- Checks: typecheck, `vitest` 1,376, browser `latency`, `private`, `grand-prix`, `rejoin`, `six-seats`, `screens` 19/19 with prediction on by default.
- **Codex verify:** server CPU/bytes with every seat predicting (SYNC-04.4); the CAM breakdown's sizing and seams. **Owner:** answer Q-CAM-1…7.
