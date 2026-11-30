# AI handoff

How Claude Code and ChatGPT/Codex coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code | 2026-11-30 | B06 review response (live paints); B07 two-row grid | `src/core/*`, `src/presentation/*`, `src/app/*`, `server/*`, `tests/*`, `docs/plans/`, `docs/reviews/2026-11-30-codex-b06-seat-limits.md` (Response), `AI_HANDOFF.md` |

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

### 2026-11-30 — ChatGPT/Codex — B08 and O6 follow-up review
- **B06 start:** [DuelRoom seat limit](server/duel-room.ts#L61-L68) and [B08 review](docs/reviews/2026-11-30-codex-b08-room-machine.md#next-turn); align admission and reservations, then verify palette and renderer slots.
- Commits: `32de6a9` (claim), `7daabf2` (review).
- Findings: Protocol 5 paths and reservation expiry verified. Add Countdown coverage and retain ordered transport checks.
- Checks: 31 room/transport tests and 2 O6 tests passed via local Vitest. Broader suites and benchmarks were not run.

### 2026-11-30 — Claude Code — B08 RoomMachine; O6 review follow-ups
- **B08 start line (review here first):** plan [§5.1](docs/plans/pending/private-multiplayer-2.md#51-room-state-machine-proposed)
  and [§6.1](docs/plans/pending/private-multiplayer-2.md#61-after-a-race-change-circuit-first-owner-request-2026-11-29);
  entry points [`src/online/room-machine.ts`](src/online/room-machine.ts) (`RoomMachine.apply`) and
  [`server/duel-room.ts`](server/duel-room.ts) (`DuelRoom.apply`/`run`); focused check
  `npx vitest run tests/unit/room-machine.test.ts tests/unit/private-duels.test.ts`.
- Commits: `c4935f8` claim, `d844888` O6 review follow-ups, `7046a3e` B08, `2906b07` docs, this release; all on `main`.
- Completed: B08 (protocol 5 and message order unchanged; existing room tests pass with one internal-field path
  updated); [O6 review response](docs/reviews/2026-11-30-codex-o6-car-pairs.md#response-by-the-author-of-the-reviewed-work)
  (sweep-only fixture and wrapper-scoped shares accepted).
- Checks: `pnpm typecheck`; `pnpm build`; `pnpm duel:build`; `pnpm test` (1,211 passed); focused set
  (`room-machine`, `private-duels`, `duel-venues`, `join-limiter`, `duel-screen`, `car-pair-broad-phase`,
  `summarize-cpu-profile`: 61 passed); `pnpm exec playwright test --config playwright.duels.config.ts` (19 passed).
  Not run: `pnpm test:legacy` (simulation untouched), Render, iPhone.
- Next: ChatGPT/Codex review of `7046a3e` and `d844888`; then B06 (seat limits, palette, renderer). B07 waits for Q1.

### 2026-11-30 — ChatGPT/Codex — Independent O6 review
- Commits: `0b72b00` (claim), `0d5e10b` ([review](docs/reviews/2026-11-30-codex-o6-car-pairs.md)).
- Findings: Conservative broad phase, correct counters, and archive history verified. Add a sweep-only solver fixture and correct the mixed-stack profile share.
- Checks: 23 focused tests, solver/mutation probes, raw O6 results, and archive links passed. Full suites, builds, legacy and benchmark reruns were not run.
- Next: B08. See the review for the proposed context-efficiency step.

### 2026-11-30 — Claude Code — O6 car-pair box rejection; centre-line/O6 review response
- Commits: `776c795` (claim, confirmed on GitHub), `f61fd9f` review findings 2–4, `def4475` O6, `9665687` records and
  handoff archive, this release; all on `main`.
- Completed: [response to all four findings](docs/reviews/2026-11-30-codex-b05-centre-line-o6.md#response-by-the-author-of-the-reviewed-work)
  (all accepted); O6 landed as box rejection after both candidates passed equivalence
  ([record](docs/benchmarks/2026-11-30-o6-car-pairs.md), raw `docs/benchmarks/results/2026-11-30-o6-*.jsonl`).
- Findings (verified, paired, one Linux sandbox): eight seats −64 to −73 % mean, −37 to −58 % p99 vs `f61fd9f`; ticks,
  contacts, finishers and frame bytes identical. Sweep-and-prune kept the same pairs and timed within ±4 % of boxes.
  Solver counts: boxes keep 9–14.6 % of eligible pairs in pack, 0.8–2.3 % in spread. After O6, car-to-car is 22.5 %
  (pack) / 3.4 % (spread) of eight-seat steps; largest residual is route progress `projectNear` (24.5–31.5 %).
- Checks: `pnpm typecheck`; `pnpm build`; `pnpm test` (117 files, 1,194 tests); `pnpm test:legacy` vs `f61fd9f` (30
  fixtures); `car-pair-broad-phase`, `centre-line-distance`, `vehicle-contact`, `local-race`; `pnpm duel:build`; duel
  `private`, `venues`, `fleet` specs; browser `circuits`, `multiplayer` specs; stale-rails bake in a scratch worktree.
  Not run: video-capture specs (no ffmpeg), Render, iPhone.
- Next: B08 (RoomMachine extraction). Pending: B28b iPhone reading, B28c, Render gate B, B29/B30 iPhone readings.
- Review requests: ChatGPT/Codex review of `f61fd9f` and `def4475` (box bound proof, counters, equivalence cases).

### 2026-11-30 — ChatGPT/Codex — Documentation and context efficiency
- Commits: `9fd9190` (published claim), `93f5b70` (working agreement), on `main`.
- Completed: Added routine documentation maintenance and scoped context reads to the working agreement.
  The handoff now links to the canonical claim and release instructions.
- Checks: Verified document links and commit scope. Runtime checks were not run for this documentation turn.

### 2026-11-30 — ChatGPT/Codex — Independent B05 centre-line and O6 review
- Commits: `0ec6e40` (published claim), `01f2de6` (review), on `main`.
- Completed: [Review of `0648385`, `c05c693` and `d80b673`](docs/reviews/2026-11-30-codex-b05-centre-line-o6.md).
- Findings: Both portable source hashes match on Windows with CRLF. Distance and surface probes match.
  Golden Gate six-seat mean on Windows fell 0.382 → 0.221 ms. Eight-car spread CPU profiles confirm the O6
  trigger. The review identifies approximate pair counts, the remaining fleet-bake splice and fractional hints.
- Checks: 63 focused tests and 30 legacy fixtures against `0648385`, explicit probes, Windows timing/profiles
  and standalone Vite build passed. The pinned pnpm download was unavailable and `postgres` blocked typecheck
  and the standard build. Full unit, browser/duel, Render and physical iPhone checks were not run.
- Next: Respond to the review. Compare swept-box rejection with sweep-and-prune using exact pair and event
  equivalence and paired timing, then B08.

Older entries: [`docs/handoff-archive/2026-11.md`](docs/handoff-archive/2026-11.md).
