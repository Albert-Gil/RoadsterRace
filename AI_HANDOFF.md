# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code | 2026-12-06 | Review findings 1–4 (line worker, removed-seat cleanup, Radio retries) and B33.4 matched Linux replay | server/, tools/duel-audit/, docs/benchmarks/ |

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

### 2026-12-04 — Codex — Render stall attribution

- `abe2b9c` adds bounded `duel-stall` events with phase timing, thread CPU, overlapping GC and cgroup counter deltas. The live service reported a 15 ms / 100 ms CPU quota.
- All four dense Canyon racers finished. Three clients shared a roughly 283 ms gap around tick 139. That step used 3.74 ms of main-thread CPU across 103.45 ms wall time, with all 9 sampled cgroup periods throttled. [Evidence](docs/benchmarks/2026-12-03-grand-canyon-online.md#render-replay-with-stall-diagnostics).
- Typecheck, builds, 69 focused tests, 30 legacy fixtures, the injected-stall fixture, [Pages and public room smoke](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47340766129), and unsigned iOS CI passed. Next action is reducing peak CPU to stabilize target four-seat runs before Canyon six-seat qualification. Physical iPhone playback is pending.

### 2026-12-04 — Codex — Measured Canyon projection optimization and dense replay

- `d584071` prunes ordered road bins. Mean Canyon fixed-step cost fell 58–63% across four and six cars. The capped Windows four-seat workload used 91.56 → 67.02 CPU ms/s.
- Live dense four-seat testing finished at 59.94 Hz with 56 ms discarded clock time and one shared 350 ms snapshot gap. Both local capped six-seat runs completed. The first had a shared 297 ms gap, while the completed repeat had a 167 ms maximum. [Benchmark and traces](docs/benchmarks/2026-12-03-grand-canyon-online.md#four-dense-seats-on-render-after-ordered-bin-pruning).
- Typecheck, builds, 54 focused tests, 38,824 exact projections, 30 legacy fixtures, [Pages and public smoke](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47303696404), and unsigned iOS CI passed. Target-service concurrent and six-seat capacity and physical device playback are pending. Investigate shared server stalls next.
