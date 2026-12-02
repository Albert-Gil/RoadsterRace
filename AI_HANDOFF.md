# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| ChatGPT/Codex | 2026-12-01 | Restore Radio mic preference | Radio client, tests, plan and staging |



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

### 2026-12-02 — Cursor — B26 WAN/latency reconnect profiles
- Commits: `93e7546` claim; evidence+docs+release (this commit) (main).
- Completed: Latency-proxy reconnect profiles **0 / 50 / 150±40 / 250 ms** via `bench-reconnect.mjs`; primary 150±40 **200/200** all phases; companions 100/100 each ([WAN record](docs/benchmarks/2026-12-02-b26-wan-reconnect.md)). Next queue P1 and B26/Phase 7 updated. Flags untouched (`VOICE_PROVIDER` off, four seats). Skipped B32 and 4 h soak (deferred).
- In progress / not finished: 4 h B-soak (owner-deferred), owner physical Safari/cellular/app-close (OI-3).
- Findings: Resume medians ~3–4× injected RTT; no phase needed a widened pass floor (verified). Wait budgets scaled with RTT only.
- Proposed changes (not done): none.
- Review requests: none for this evidence turn.
- Disagreements / alternatives: none.
- Unresolved: B26 soak/OI-3; B14 Gate A formal judgment; Radio P0 leftovers; B32 still Next-queue P2.
- Checks run: `pnpm typecheck`; `pnpm duel:build`; reconnect runner profiles exit 0. Not run: full `pnpm test`/`pnpm build`, Playwright duels, soak, physical WAN/cellular.
- Next actions: Owner-scheduled 4 h soak via `bench-soak.mjs`; OI-3 remains owner. Public Radio stays off. B32 not started this turn.

### 2026-12-02 — Cursor — B26 SIGTERM drain; soak deferred
- Commits: `f982945` claim; `09ae420` Add B26 SIGTERM drain and soak audit runners; evidence+docs+release (this commit) (main).
- Completed: Process SIGTERM B-restart bench exit 0 — lobby `4003`/`server-updating`, creates refused, racing finished then `4003` within 25 s, process exit 0 ([record](docs/benchmarks/2026-12-02-b26-restart.md)). Runners on main. Owner stopped in-progress 4 h soak; **full soak deferred** (no Gate B soak JSONL published). Next queue P1 and B26/Phase 7 updated. Flags untouched (`VOICE_PROVIDER` off, four seats).
- In progress / not finished: 4 h B-soak (deferred), WAN/latency reconnect profiles, owner physical Safari/cellular/app-close (OI-3).
- Findings: Colyseus matchmaking refuses creates with `server is shutting down` after real SIGTERM; in-room clients still get `server-updating`/4003 (verified).
- Proposed changes (not done): none; soak run later when owner schedules it.
- Review requests: none for this evidence turn.
- Disagreements / alternatives: none.
- Unresolved: B26 soak/WAN/OI-3; B14 Gate A formal judgment; Radio P0 leftovers.
- Checks run: `pnpm typecheck`; `pnpm duel:build`; focused `vitest` B18 drain; `bench-restart.mjs` exit 0. Not run: full `pnpm test`/`pnpm build`, Playwright duels, completed 4 h soak, WAN.
- Next actions: Owner-scheduled 4 h soak via `bench-soak.mjs`; then WAN/latency reconnect; OI-3 remains owner. Public Radio stays off.
