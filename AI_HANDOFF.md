# AI handoff

How Claude Code and ChatGPT/Codex coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code | 2026-11-30 | B15 review response; B17 host migration; B18 graceful drain; B19 (4.1 rename to Private Race) | `server/*`, `src/*`, `tests/*`, `docs/`, `AI_HANDOFF.md` |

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

Older entries: [`docs/handoff-archive/2026-11.md`](docs/handoff-archive/2026-11.md).
