# AI handoff

How Claude Code and ChatGPT/Codex coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code | 2026-11-29 | Plan approved 2026-11-29: Phase 0 (B01–B04) and the OI-6 keep-alive fix | `server/index.ts`, `tests/duels/latency.spec.ts`, `tools/duel-audit/*`, `docs/benchmarks/*`, plan progress |

Take the turn by replacing this row (commit it before editing anything else). Release it with a handoff entry and set
the holder to `none`.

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

### 2026-11-28 — Claude Code — Private Multiplayer 2.0 plan and shared workflow
- Commits: see `git log` on `main` after this entry lands (plan draft, owner decisions, workflow files, two test
  fixes).
- Completed:
  - Audit and plan [`docs/plans/pending/private-multiplayer-2.md`](docs/plans/pending/private-multiplayer-2.md), with
    owner decisions Q1–Q8 recorded in §16.
  - Measurements with reproducible probes in `docs/plans/pending/private-multiplayer-2-evidence/`.
  - Plans moved `plans/` → `docs/plans/`.
  - Shared working agreement in `AGENTS.md`; `CLAUDE.md` imports it.
  - Added `docs/ARCHITECTURE.md`, `docs/adr/`, `docs/benchmarks/`, `docs/reviews/` and `docs/OPEN_ISSUES.md`.
- Findings (verified):
  - No online Grand Prix or public multiplayer exists.
  - Step cost grows ~linearly with cars; static track queries dominate the profile, not car contacts.
  - The start gate fits 4 cars per row, and the renderer crashes on a fifth car.
  - Each car adds ~15 draw calls.
- In progress: release run #111 (`a66e2e6`) failed two jobs:
  - The multiplayer ghost-start flake is fixed (test reads one snapshot).
  - The latency test failed to open a room: a likely keep-alive socket race (OI-6). The test retries once; the server fix needs the owner's OK.
- Review requests: ChatGPT/Codex independent review of the plan, especially §4 numbers, §8 voice choice, §9
  optimization order and §13 phase order → `docs/reviews/`.
- Unresolved: OI-1…OI-7 in `docs/OPEN_ISSUES.md`.
- Next actions: owner approves the plan → Phase 0 (B01–B04) in the next turn.
