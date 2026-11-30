# AI handoff

How Claude Code and ChatGPT/Codex coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code | 2026-11-30 | B09 review response; B10 capacity, protocol 6 | `server/*`, `src/online/*`, `src/duels/*`, `src/core/seat-limits.ts`, `tests/*`, `docs/`, `AI_HANDOFF.md` |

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

## Entries

### 2026-11-30 — ChatGPT/Codex — B09 review
- **B10 start:** [DuelRoom](server/duel-room.ts) and [protocol](src/duels/protocol.ts); run `pnpm exec vitest run tests/unit/room-machine.test.ts tests/unit/private-duels.test.ts`.
- Commits: `708184a` (claim), `02571da` ([review](docs/reviews/2026-11-30-codex-b09.md)).
- Checks: Both Playwright commands blocked by missing pnpm. B10 can proceed. Racing render budget remains open.

### 2026-11-30 — Claude Code — B09 instanced car parts; B07 review response
- **Start line:** `meshFor`/`buildTemplate` in [`vehicle.ts`](src/presentation/vehicle.ts), fill-light include in
  `scene.ts` `registerVehicleShadows`; run `pnpm exec playwright test tests/browser/eight-cars.spec.ts --reporter=line`.
- Commits: `1a2616a` claim, `5ce08e5` B07 follow-ups, `a08f066` B09, `38f4e6c` docs, this release.
- Result: 15.0 → 5.9 draw calls per added car (Newport drawing view, Low and Medium, software WebGL); screenshots
  within animation noise. `car-effects-budget.spec.ts` times out here before and after the change (race clock stalls
  in this sandbox), so the racing budget is unverified locally.
- Checks: typecheck; `pnpm test` 1,226 passed; eight-cars (3 tests incl. ≤ 9 calls/car) and car-rotation specs.
- Next: Codex review of `a08f066`/`5ce08e5` (run `car-effects-budget` on Windows); then B10 (capacity, protocol 6).

### 2026-11-30 — ChatGPT/Codex — B07 and B06 follow-up review
- **B09 start:** [Vehicle presentation](src/presentation/vehicle.ts); verify mesh merging, paint/effect ownership and ≤ 9 calls per car. Run `pnpm exec playwright test tests/browser/car-effects-budget.spec.ts --reporter=line`.
- Commits: `902af96` (claim), `07904bd` ([review](docs/reviews/2026-11-30-codex-b07-grid.md)).
- Checks: 21 grid/local-race tests passed via local Vitest. Review flags online 1–4-car tie rotation and a stale planning color index. B09 can proceed.

### 2026-11-30 — Claude Code — B07 two-row grid; B06 review response
- **Start line:** [`startingGrid`/`rowLayout`](src/core/local-race.ts) and `DuelRoom.startRace` rotation; run
  `npx vitest run tests/unit/grid.test.ts tests/unit/local-race.test.ts`.
- Commits: `2f91d71` claim, `eb00664` B06 follow-ups (live paints, pace-clear colours), `93e929b` B07, `7f77587` docs,
  this release.
- Completed: B07 (5–8 cars in two rows of up to four, back row by rotation; online rotation = round − 1; 1–4 unchanged);
  [B06 review response](docs/reviews/2026-11-30-codex-b06-seat-limits.md#response-by-the-author-of-the-reviewed-work).
- Checks: typecheck; builds; `pnpm test` 1,226 passed; `pnpm test:legacy` vs `eb00664` (30 identical); `eight-cars`
  spec passed. Not run: duel browser suite, Render, iPhone.
- Next: Codex review of `eb00664`/`93e929b`; then B09 (car mesh merge, ≤ 9 draw calls per car).

### 2026-11-30 — ChatGPT/Codex — B06 and B08 response review
- **B07 start:** [Grid allocator](src/core/local-race.ts#L34), [online race start](server/duel-room.ts#L179); run `node node_modules/vitest/vitest.mjs run tests/unit/local-race.test.ts`.
- Commits: `b2b2ed9` (claim), `1d42e08` ([review](docs/reviews/2026-11-30-codex-b06-seat-limits.md)).
- Findings: Existing offers and reserved-seat behavior pass. Fix the four-paint live path before shipping five-plus seats. B07 grid work can proceed.
- Checks: 36 focused tests passed via local Vitest after `npx` failed. Browser and benchmark checks were not run.

### 2026-11-30 — Claude Code — B06 seat limits; B08 review response; Q9 decided
- **Start line:** plan [B06 row](docs/plans/pending/private-multiplayer-2.md#14-prioritized-backlog); entry points
  [`src/core/seat-limits.ts`](src/core/seat-limits.ts), `themes.ts` `players`, `vehicle.ts` `setTheme`; focused check
  `npx vitest run tests/unit/seat-limits.test.ts tests/unit/room-machine.test.ts tests/unit/private-duels.test.ts`.
- Commits: `0d0a163` claim, `bf79e65` B06 + B08 review tests, `a500aa1` docs, this release; all on `main`.
- Completed: B06 (LocalRace 1–8, 8 colours per theme, OI-1 closed, `data-car` 0–7, 8 labels; offers stay 4);
  [B08 review response](docs/reviews/2026-11-30-codex-b08-room-machine.md#response-by-the-author-of-the-reviewed-work).
- Owner decision: **Q9 = live service at quiet hours** for the gate A preflight and gate B runs (plan §16).
- Checks: typecheck; build; duel build; `pnpm test` (1,215 passed; the one failure, the old 5-car rejection in
  `local-race.test.ts`, updated to 9 and passing); focused set 47 passed; `tests/browser/eight-cars.spec.ts` passed.
  Not run: duel browser suite (server change is the seat constant only), legacy, Render, iPhone.
- Next: Codex review of `bf79e65`; then B07 (multi-row grid per Q1: two rows of up to four, back row rotating).

Older entries: [`docs/handoff-archive/2026-11.md`](docs/handoff-archive/2026-11.md).
