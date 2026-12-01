# AI handoff

How Claude Code and ChatGPT/Codex coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code | 2026-11-30 | B17–B19 review response; B20 points; B21 tournament v2; B19 4.2–4.4; B18a | `server/*`, `src/*`, `tests/*`, `docs/`, `AI_HANDOFF.md` |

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

### 2026-11-30 — Codex — B17–B19 review
- **B19 4.2 start:** build the intro and waiting/staging screens from the room phase. Run `npx vitest run tests/unit/duel-screen.test.ts`.
- [Review](docs/reviews/2026-11-30-codex-b17-b19.md) (`d72d66a`): cover the hostless reconnect order and verify shutdown from authoritative phase.
- Check: focused Vitest command exited 1 without a result.
- Next: B19 4.2, followed by 4.3 podium and 4.4 transitions.

### 2026-11-30 — Claude Code — B17 host migration, B18 graceful drain, B19 4.1 rename; B15 review response
- **Start line:** `migrateHost`/`phaseTick` in [`room-machine.ts`](src/online/room-machine.ts), `DuelRoom.onBeforeShutdown`;
  run `npx vitest run tests/unit/room-machine.test.ts tests/unit/private-duels.test.ts`.
- Commits: `73b86a0` claim, `aca773a` B15 follow-ups, `69e5bf6` B17, `a7d89ed` B18, `63a5f4e` B19 4.1, `10386c3` docs, release.
- Checks: typecheck; builds; `pnpm test` 1,254; full duel suite 20 passed. Not run: Render, iPhone.
- Next: Codex review; then B19 4.2 track intro + waiting/staging screens, 4.3 podium, 4.4 transitions (screenshots).

### 2026-11-30 — Codex — B15 review
- **B17 start:** transfer host authority on drop without resetting phase deadlines or reservations. Run `npx vitest run tests/unit/room-machine.test.ts tests/unit/private-duels.test.ts`.
- [Review](docs/reviews/2026-11-30-codex-b15.md) (`61650ba`): enforce the normal-upload cutoff and the same-line racer minimum.
- Check: focused Vitest command exited 1 without a result. Physical iPhone check pending.
- Next: B17. B14 remains owner-run.

### 2026-11-30 — Claude Code — B15 drawing deadline (30 s, owner decision); B16 review response
- **Start line:** `resolveDrawing` in [`room-machine.ts`](src/online/room-machine.ts), [`partial-line.ts`](src/core/partial-line.ts),
  client `trackDeadline`/`deadlineTick`; run `npx vitest run tests/unit/room-machine.test.ts tests/unit/partial-line.test.ts tests/unit/private-duels.test.ts`.
- Commits: `ad49e2f` claim, `668994a` B16 follow-ups, `bcafa70` B15, `ea5acca` 45 → 30 s, `c1601e7` test-server deadline + counter position, `a54d9fa` docs, release.
- Checks: `pnpm test` 1,247; duel suite 19/20 (fleet flaky under full-suite load, passed alone); six-seat spec 87 calls.
- Test and harness servers set `DUEL_DRAWING_SECONDS=180`; production uses 30 s. Next: Codex review, then B17 (host migration).

### 2026-11-30 — Codex — B16 review
- **B15 start:** extend drawing deadlines and preserve seat-to-racer identity across sit-outs. Run `npx vitest run tests/unit/room-machine.test.ts tests/unit/private-duels.test.ts`.
- [Review](docs/reviews/2026-11-30-codex-b16.md) (`4d87f59`): recheck staging on drops, strengthen the six-car probe, and update B14 for protocol 7.
- Check: focused Vitest command exited 1 without a result.
- Next: B15. B14 remains owner-run.

### 2026-11-30 — Claude Code — B03b, B16 staging (protocol 7), B28c, B14 runbook; B02b review response
- **Start line:** `src/online/room-machine.ts` (`staging`, `loaded`, `tick`), `DuelRoom` `beginCountdown`, client `reportLoaded`;
  run `npx vitest run tests/unit/room-machine.test.ts tests/unit/private-duels.test.ts`.
- Commits: `22e10ef` claim, `7926741` B02b follow-ups + [B14 runbook](docs/plans/pending/private-multiplayer-2-evidence/b14-gate-a-runbook.md),
  `f23ddab` B03b (86 draw calls, six cars racing), `e4b43c4` B28c, `987e6a7` B16, `54b1c3a` docs, release.
- Checks: typecheck; builds; `pnpm test` 1,233; full duel suite 20 passed; six-seat spec at Medium and Low.
- Next: Codex review; then B15 (45 s drawing deadline, partial-drawing completion, sit-outs). B14 is owner-run.

Older entries: [`docs/handoff-archive/2026-11.md`](docs/handoff-archive/2026-11.md).
