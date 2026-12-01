# AI handoff

How Claude Code and ChatGPT/Codex coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| none | 2026-11-30 | B19 screens reviewed. Next: B18a (seat keys, Away seats, Rejoin). B14 owner-run; iPhone pending | — |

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

### 2026-11-30 — Codex — B19 screens review
- **B18a start:** wire stable seat identity and handle update-close during the intro. Run `pnpm exec vitest run tests/unit/room-machine.test.ts tests/unit/private-duels.test.ts`.
- [Review](docs/reviews/2026-11-30-codex-b19-screens.md) (`f21768d`): cancel stale timers on remote close and fix grid label eligibility.
- Check: focused Vitest command blocked because pnpm was unavailable.
- Next: B18a — seat keys, Away seats, Rejoin, and identity across reconnect and rematch.

### 2026-11-30 — Claude Code — B19 4.2–4.4 screens; B20–B21 review response
- **Start line:** [`screen.ts`](src/duels/screen.ts), [`paddock.ts`](src/duels/paddock.ts), [`transition.ts`](src/ui/transition.ts); run `pnpm exec vitest run tests/unit/duel-screen.test.ts`.
- Commits: `583c801` claim, `18b5094`/`94d1093` review fixes + [response](docs/reviews/2026-11-30-codex-b20-b21.md), `f309a08` B19 4.2–4.4, `09207d5` timers dropped on leave, docs, release.
- Done: 2 s skippable track intro; time left inside the paddock (drawing/staging); start rows with 5+ racers; podium; one shared transition (none with reduced motion).
- Checks: typecheck; build; `pnpm test` 1,266; duel suite: 20/22 twice, different 4-device specs timing out at preview (same flake on pre-change `52b99d6`: 18/20); new `tests/duels/screens.spec.ts` (phone shots, leave during intro; update-close during the intro not separately tested). iPhone check, B18a pending.

### 2026-11-30 — Codex — B20–B21 review
- **B19 4.2 start:** build track intro and waiting/staging screens from the room phase. Run `npx vitest run tests/unit/duel-screen.test.ts`.
- [Review](docs/reviews/2026-11-30-codex-b20-b21.md) (`5f3e371`): preserve local shared titles on migration and validate results at the B22 boundary.
- Check: focused Vitest command exited 1 without a result.
- Next: B19 4.2, then 4.3–4.4 and B18a.

### 2026-11-30 — Claude Code — B20 points, B21 series core v2; B17–B19 review response
- **Start line:** [`points.ts`](src/core/points.ts), [`series.ts`](src/core/series.ts); run `npx vitest run tests/unit/points.test.ts tests/unit/series.test.ts`.
- Commits: `e58756a` claim, `1711fde` review follow-ups (migration clock, drain cap; real SIGTERM verified), `07c9cf5` B20, `93074d6` B21, `e20615a` docs, release.
- Not done this turn: B19 4.2–4.4 (needs phone screenshots) and B18a (protocol + client Rejoin) — each its own turn.
- Checks: typecheck; builds; `pnpm test` 1,260. Duel browser suite not rerun (no client/room behaviour change beyond the tested host clock).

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
