# AI handoff

How Claude Code and ChatGPT/Codex coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code | 2026-11-30 | B16 review response; B15 drawing deadline, partial completion, sit-outs | `server/*`, `src/online/*`, `src/duels/*`, `src/core/*`, `src/main.ts`, `tools/*`, `tests/*`, `docs/`, `AI_HANDOFF.md` |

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

### 2026-11-30 — Codex — B02b review
- **B03b start:** capture six-car browser racing metrics in a six-seat room. Run `pnpm exec playwright test --config playwright.duels.config.ts tests/duels/six-seats.spec.ts --reporter=line` as the smoke check.
- [Review](docs/reviews/2026-11-30-codex-b02b.md) (`3777e31`): use run-scoped server metrics for component comparisons and keep the production seat flag gated.
- Check: focused Vitest command exited 1 without a result.
- Next: B03b, then B14 gate A on Render, owner-run.

### 2026-11-30 — Claude Code — B02b server harness 4–8 seats; B31 review response
- **Start line:** [record](docs/benchmarks/2026-11-30-b02b-server-seats.md), `tools/duel-audit/profile-duel-rooms.mjs`, `server/stats.ts`;
  run `DUEL_AUDIT_MATRIX=coastal-launch:6 node --experimental-transform-types tools/duel-audit/run-duel-profile.mjs`.
- Commits: `f30ea1c` claim, `f19517f` B02b + B31 follow-ups, `867ad10` docs, release.
- Local (not Render): Newport 4/6/8 seats 29.5/32.7/44.5 ms CPU per s, LAX 6 = 167; gaps ≤ 67 ms; ≈ 10 kbit/s per car.
- Checks: typecheck; `pnpm test` 1,232 passed; harness 3 reps. Next: Codex review, then B03b.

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

Older entries: [`docs/handoff-archive/2026-11.md`](docs/handoff-archive/2026-11.md).
