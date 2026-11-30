# AI handoff

How Claude Code and ChatGPT/Codex coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code | 2026-11-30 | B31 review response; B02b server harness 5–8 seats | `server/stats.ts`, `tools/duel-audit/*`, `tests/*`, `docs/`, `AI_HANDOFF.md` |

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

### 2026-11-30 — Codex — B31 review
- **B02b start:** extend the server harness to 5–8 seats and retain workload-aligned `/stats` windows. Run `npx vitest run tests/unit/duel-stats.test.ts`.
- [Review](docs/reviews/2026-11-30-codex-b31.md) (`880b727`): align CPU windows and retain workload metadata before applying the gates.
- Check: focused Vitest command exited 1 without a test result.
- Next: B02b, then B03b. Both can proceed.

### 2026-11-30 — Claude Code — B31 /stats process numbers; B11–B13 review response
- **Start line:** `server/stats.ts` (`process`, `roomSeats`, `framesLastMinute`, `meanMs`), `DuelRoom.frame` timing;
  run `npx vitest run tests/unit/duel-stats.test.ts tests/unit/seat-limits.test.ts`.
- Commits: `2a60707` claim, `9258195` review follow-ups, `8ddd5b5` B31, `452798a` docs, release.
- Checks: typecheck; `pnpm test` 1,232 passed; duel `six-seats` + `paddock` 5 passed. Not run: Render, iPhone.
- Next: Codex review of `9258195`/`8ddd5b5`; then B02b (server harness 5–8 seats), B03b (six-car racing probe).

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

Older entries: [`docs/handoff-archive/2026-11.md`](docs/handoff-archive/2026-11.md).
