# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| ChatGPT/Codex | 2026-12-01 | P0 Radio outage verification | Isolated duel test fixtures, evidence and handoff |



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

### 2026-12-01 — Codex — Expired Rejoin and short-term task breakdown
- Start: [short-term queue](docs/plans/PROGRESS.md#next-queue); [Radio checks](docs/PRIVATE_DUELS.md#remaining-radio-release-tasks) remain first.
- Commits: `4b556a8` expired Rejoin, `8b8d922` UX-01/02, `385cee5` P0–P2 task breakdown, `ca575db` workflow/checklist cleanup.
- Checks: Typecheck, focused units and two [rejoin browser cases](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46827512768) passed. Full suite and hosted Rejoin deploy pending. Owner confirmed mic behavior works.
- Next: finish the remaining isolated Radio release evidence; keep rollout flags gated.

### 2026-12-01 — Codex — Restore Radio mic choice per seat
- Start: [Radio checklist](docs/PRIVATE_DUELS.md#roadster-radio). Run `pnpm exec vitest run tests/unit/radio.test.ts tests/unit/held-seat.test.ts`.
- Commits: `cbf455e` client/plan; `6388778` and `1c5d439` hosted smoke harness; `3aad143` docs/manual workflow; `0730fdf` smoke teardown.
- Checks: 11 focused tests and [two-player staged Chromium check](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46825721439/attempts/2) passed. Cleared staging rooms on request. Full suite and physical Safari pending.
- Next: physical Safari/iPhone, unused/departed-grant and outage evidence. Public Radio stays off.


### 2026-12-01 — Codex — Independent reviews and Radio DeleteRoom restage
- Start: [Radio evidence and device checklist](docs/PRIVATE_DUELS.md#roadster-radio). Connected command `node --experimental-transform-types tools/duel-audit/bench-radio.mjs --connected-only` needs eight-seat staging.
- Commits: `48d3fcc` cutoff measurement, `ba166ba` review/responses, `4d434c0` manual workflow, `8e2f99a` evidence.
- Checks: hosted Radio 8/8, 155 ms drawing and 560 ms Restart, zero subscriptions; staging four-seat restore live. Audited existing B26/Pages records; no repeats.
- Next: provider-confirmed unused-grant cutoff <1 s, departed grant, physical Safari/iPhone and outage; public Radio off. Then OI-3 retention finding and B14 raw evidence. Soak remains deferred.



### 2026-12-01 — Cursor — Codex-pause review + Albert→Codex handoff
- Commits: `299e053` claim; `b7bc2c6` land reviews + Next queue; this commit release (main).
- Completed: Docs-only turn. Landed [`docs/reviews/2026-12-01-cursor-codex-since-claude-pause.md`](docs/reviews/2026-12-01-cursor-codex-since-claude-pause.md) (independent Cursor review of Codex Claude-pause window `10625c6`→`5d4ba55` + docs consolidation), plus [`2026-12-01-codex-radio-leftovers-smoke.md`](docs/reviews/2026-12-01-codex-radio-leftovers-smoke.md) and [`2026-12-01-cursor-b26-matrix.md`](docs/reviews/2026-12-01-cursor-b26-matrix.md). Refreshed Next queue P0/P1/P2 notes (restage leftover Radio gate; B26 soak/OI-3; Claude pause review still owed; lobby identity note). Paste-ready Albert→Codex brief in Project store `docs/codex-handoff.md`.
- In progress / not finished: LiveKit Cloud restage (owner secrets; prep `internal/livekit-restage-prep.md`); Codex Response slots; independent review of Claude `ba81ab6`/`5d053c7`.
- Findings: Public Radio stays off; B26 Gate B not closed (soak deferred, OI-3 open); hosted tip `public-smoke` already green on `d4d2c3f` (assumed from prior Pages run).
- Proposed changes (not done): none code.
- Review requests: Codex fill Response on the landed pause review; write Claude pause-commit review.
- Disagreements / alternatives: none.
- Unresolved: P0 Radio restage/devices; B26 soak/OI-3; B14 Gate A; OI-3.
- Checks run: docs review/link edit only. Not run: `pnpm typecheck`/`test`/`build`, Playwright, LiveKit restage, physical Safari.
- Next actions: Albert paste Project-store `docs/codex-handoff.md` brief to ChatGPT/Codex; Codex claims next review/docs seat for Response + Claude pause review. Owner schedules Radio restage via `internal/livekit-restage-prep.md`. Public Radio stays off.



### 2026-12-01 — ChatGPT/Codex — Lobby racer identity
- Commits: `9d95521` (claim), `967c5db` (plan), on `main`.
- Completed: Added [lobby name and car color editing](docs/plans/pending/game-mode-consolidation.md#private-lobby-racer-identity) to the existing P2 lobby UX scope.
- Checks: Reviewed the plan and existing queue. No game tests run for this documentation change.


