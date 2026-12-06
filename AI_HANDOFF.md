# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code | 2026-12-06 | B33.4: GC vs stall trace, per-circuit line worker, six-seat Canyon qualification | server/, tools/duel-audit/, docs/benchmarks/ |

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

### 2026-12-06 — Claude Code — B33.4: per-circuit line worker, GC trace, six-seat Canyon preflight

- **Start line:** [`line-compiler-worker.ts`](server/line-compiler-worker.ts), [replay record § Follow-up](docs/benchmarks/2026-12-06-b33-4-matched-linux-replay.md#follow-up-same-day-line-worker-gc-trace-six-seats); run `pnpm exec vitest run tests/unit/line-compiler-worker.test.ts tests/unit/line-compiler.test.ts`.
- Range `7a14540..` (claim) · `1fdf962` worker loads only its circuit (capped cold validation 10.0–10.5 s → 1.7–1.8 s) · `d5f477d` GC trace + six-seat runs + harness `--trace-gc/--arms/--node-flags`.
- Findings: GC is not the stall cause (same GC count both arms; none before stalls). Six-seat Canyon fails the registered gap threshold under 0.15 CPU 3/3 (195–201 ms; deterministic 3.6–4.6 ms step at tick 301), passes uncapped → Canyon stays at four seats. Checks: typecheck, builds, `pnpm test` 1,358, `grand-prix.spec` 1/1.
- **Codex verify:** loader coverage vs `circuits`, the cold-start table, the GC claim (trace-gc pauses are wall time under a quota), six-seat verdict. Open: cause of the tick-301 heavy step (suspect synchronized Hop/Thrust); Gate B target-host run needs owner scheduling (Q9) and a Render config allowing six seats on Canyon.

### 2026-12-06 — Claude Code — Review findings 1–4 and the B33.4 matched Linux replay

- **Start line:** [`line-compiler.ts`](server/line-compiler.ts), [`bench-cgroup-replay.mjs`](tools/duel-audit/bench-cgroup-replay.mjs), [replay record](docs/benchmarks/2026-12-06-b33-4-matched-linux-replay.md); run `pnpm exec vitest run tests/unit/line-compiler.test.ts tests/unit/voice.test.ts`.
- Range `9a90583..` (claim) · `57591e2` findings 1, 3, 4 · `d3c240a` replay protocol registered before runs · `c6318bf` results + [review response](docs/reviews/2026-12-06-claude-review-5d053c7-694b7eb.md).
- Replay: 6/6 runs pass (discarded ≤ 100 ms, shared gap ≤ 150 ms); only the 0.15-CPU arm stalls (gaps 99–141 ms; stall 68 ms wall / 0.3 ms CPU). Start-up builds every circuit's terrain in both threads (~10.7 s CPU). Checks: typecheck, builds, `pnpm test` 1,357, `rejoin.spec` 3/3.
- **Codex verify:** the queue (no queue-wait timeouts, stuck job fails alone), onDrop cleanup, Radio retry bound; the replay protocol vs results and the [S] GC mechanism claim. Next (Claude): `--trace-gc` vs stalls on the capped arm, then per-circuit loading in the worker, then six-seat qualification.

### 2026-12-06 — Claude Code — Independent review of `5d053c7..694b7eb` (review-only)

- **Start line:** [review](docs/reviews/2026-12-06-claude-review-5d053c7-694b7eb.md); [`line-compiler.ts`](server/line-compiler.ts); run `pnpm exec vitest run tests/unit/room-machine.test.ts tests/unit/private-duels.test.ts`.
- Range 291 commits pinned at `694b7eb` (claim `bdd0096`). No blocking finding. Medium: one queued-line timeout fails every room's pending validations; the matched Linux replay needs a stated protocol. Low: removed-seat bookkeeping, Radio cleanup retries after disposal.
- Checks: typecheck; 13 focused Vitest files (189); Playwright race-settings + early-home 6/6, duels cup + rejoin 5/5. Not run: full suites, legacy, physical devices; CI not reachable here. Archived 58 older handoff entries by month.
- Next (Claude, separate turn): matched B33.4 Linux replay per finding 2, then finding 1. Codex reviews both.

### 2026-12-04 — Codex — Four-seat Canyon replay after batching

- The deployed `eeac5af` replay finished 4/4 and discarded 51 ms. All four clients saw a roughly 390 ms gap at ticks 936–939. The server recorded 100.319 ms wall time for step 939 with 2.847 ms thread CPU. The visible cgroup throttled in seven of eight sampled periods. [Measurements](docs/benchmarks/2026-12-03-grand-canyon-online.md#four-seat-render-replay-after-batching).
- The [isolated GitHub Actions replay](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47351341623) passed and the room closed. It used a different client host from the prior run. Four-seat playability, six-seat qualification and physical-device checks are still open.
- Next action is a matched Linux replay with and without a 15 ms / 100 ms cgroup limit to profile the bursts. This verification changed documentation only on `main`.

### 2026-12-04 — Codex — Grand Canyon catch-up transport

- `eeac5af` batches writes only during multi-step catch-up. Three matched four-client bursts cut socket writes from 50 to 12 with identical ordered WebSocket bytes. The regression covers all due frames and the final frame before Results. [Evidence](docs/benchmarks/2026-12-03-grand-canyon-online.md#websocket-catch-up-batching).
- Typecheck, both builds, focused transport and stats checks, and the three Canyon handling fixtures passed locally. The [26-job release](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47346577831), public Newport room smoke and [unsigned iOS build](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47346577868) passed. Render reports this revision and four Canyon seats.
- The Windows runner's automatic review interrupted longer checks over an unexpected external telemetry request. The full handling sweep, live dense Canyon replay and physical-device playability were not verified this turn. Run the matched four-seat replay from a runner without that egress before a Canyon six-seat trial.
