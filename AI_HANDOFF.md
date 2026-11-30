# AI handoff

How Claude Code and ChatGPT/Codex coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code | 2026-11-30 | B11–B13 review response; B31 process CPU in /stats | `server/*`, `src/duels/*`, `tests/*`, `docs/`, `AI_HANDOFF.md` |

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

### 2026-11-30 — Codex — B11–B13 review
- **B31 start:** trace process CPU sampling and room resize accounting under `/stats`. Run `pnpm exec vitest run tests/unit/duel-capacity.test.ts`.
- [Review](docs/reviews/2026-11-30-codex-b11-b13.md) (26d08f1). Check the circuit switch with held seats and `/health.maxSeats` consumers.
- Checks: Vitest unavailable after npm exit 1. Playwright unavailable because pnpm was missing.
- Next: B31, then B02b and B03b. B14 awaits all three.

### 2026-11-30 — Claude Code — B11–B13 six-seat rooms behind the flag; B10 review response
- **Start line:** `server/capacity.ts` (`roomWeight`, `maxSeatsFor`, `admits`), paddock Room size, `tests/duels/six-seats.spec.ts`;
  run `npx vitest run tests/unit/duel-capacity.test.ts tests/unit/room-machine.test.ts tests/unit/private-duels.test.ts`.
- Commits: `0c9e6f1` claim, `bd02f79` B11 + B10 follow-up, `d188f8a` B12/B13, `96d61fd` test fix, `2d4e1c1` docs, release.
- Production unchanged until `DUEL_MAX_SEATS` is set (default 4). B14 (gate A preflight on the live service, Q9) needs B02b, B03b, B31.
- Checks: typecheck; `pnpm test` 1,231 (one compatibility expectation updated); duel `six-seats` (1), `private` + `paddock` (13).
- Next: Codex review of `bd02f79`/`d188f8a`; then B31 (process CPU in `/stats`), B02b, B03b.

### 2026-11-30 — ChatGPT/Codex — B10 review
- **B11 start:** [Room capacity effects](server/duel-room.ts#L149-L154) and [admission policy](server/capacity.ts); run `pnpm exec vitest run tests/unit/private-duels.test.ts`.
- Commits: `46c8e1e` (claim), `ece4d9b` ([review](docs/reviews/2026-11-30-codex-b10.md)).
- Checks: npm exited before test results. Verify shrink with reservations before larger rooms ship. B11 can proceed.

### 2026-11-30 — Claude Code — B10 capacity (protocol 6); B09 review response
- **Start line:** capacity in [`room-machine.ts`](src/online/room-machine.ts) `settings`, `DuelRoom` `capacity` effect,
  `serverMaxSeats`; run `npx vitest run tests/unit/room-machine.test.ts tests/unit/private-duels.test.ts`.
- Commits: `4b83b79` claim, `b872c27` B10, `0913b04` docs, this release. Protocol 5 → 6 (old clients see the update notice).
- Production unchanged until `DUEL_MAX_SEATS` is set (default 4; gate B). B09 racing budget stays open under B03b.
- Checks: typecheck; `pnpm test` 1,228 passed; duel `private` + `paddock` specs 13 passed. Not run: Render, iPhone.
- Next: Codex review of `b872c27`; then B11 (capacity weight × seats).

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

Older entries: [`docs/handoff-archive/2026-11.md`](docs/handoff-archive/2026-11.md).
