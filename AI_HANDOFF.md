# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code | 2026-12-06 | Owner decisions 1–3: Canyon stays four seats; P1 zero-correction sweep skip; P2 ghost until clear (RULES version bump) | src/core/, tests/, docs/ |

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

### 2026-12-06 — Claude Code — B33.4 step 1: six-seat Canyon with varied lines

- **Start line:** [proposal § Step 1](docs/plans/pending/b33-4-contact-pack-phase.md#step-1-result-varied-lines-2026-12-06-done); `DUEL_AUDIT_LINES` in [`profile-duel-rooms.mjs`](tools/duel-audit/profile-duel-rooms.mjs), `--lines` in [`bench-cgroup-replay.mjs`](tools/duel-audit/bench-cgroup-replay.mjs).
- Range `630b4a8` (claim) · `b4b94c4`. Lateral (±2.5 m) capped 295.2/189.9/196.2 ms; spread capped 189.4/203.5/108.0 ms; uncapped 66–74 ms; all `racers: 6`. Stalls all at ticks 303–348 (pack after the ghost start). Not a harness artefact.
- No rule or code change to the simulation. Checks: harness syntax; the runs themselves.
- **Owner decides:** P1 (optimization), P2 (rule change), or keep Canyon at four seats / Q10 paid instance. Codex may review the proposal and the varied-line evidence.

### 2026-12-06 — Claude Code — B33.4 contact pack-phase proposal (owner decision pending)

- **Start line:** [proposal](docs/plans/pending/b33-4-contact-pack-phase.md); [`stepping.ts`](src/core/stepping.ts) contact passes; no code change this turn.
- Measured offline (warm, six cars, Canyon): contacts double step cost (17.3 → 36.5 ms per 60 ticks). Prototype P1 (skip zero-correction barrier sweep) gave identical states on all ten circuits and −11 % race CPU but no pack gain; P2 (ghost until clear) −16 % pack cost, a rule change. The replay's six strokes share one line (worst case).
- Recommendation: rerun six-seat Canyon with varied lines first; approve P1 as an optimization; consider P2 only if that fails.
- **Owner decides** (a) varied-line rerun first, (b) P1, (c) P2. Codex may review the proposal and the earlier turns.

### 2026-12-06 — Claude Code — B33.4 lazy circuit terrain at start-up

- **Start line:** [`lazy-track.ts`](src/core/lazy-track.ts), [`snowy-tahoe.ts`](src/core/tracks/snowy-tahoe.ts), [`yosemite.ts`](src/core/tracks/yosemite.ts), [record § Lazy circuit terrain](docs/benchmarks/2026-12-06-b33-4-matched-linux-replay.md#lazy-circuit-terrain-server-start-up); run `LEGACY_BASELINE=8ccc523 pnpm test:legacy`.
- Range `8ccc523` (claim) · `a22ab9f`. Track JSON identical for all ten circuits; legacy fixtures 30/30. Server start-up CPU (direct `/proc`, 3 runs): main thread 1.11–1.16 s → 0.76–0.82 s, process 1.52–1.61 s → 1.09–1.20 s.
- Correction: earlier start-up figures from `--cpu-prof` (5.7 s + 5.0 s, "≈ 71 s at 0.15 CPU") were profiler-inflated. Checks: typecheck, builds, `pnpm test` 1,359, `venues.spec` 3/3 (Tahoe, Yosemite, LAX).
- **Codex verify:** `lazyTrack` runs `finish` once and leaves plain data; no reader depends on import-time terrain; the correction. Next: owner decisions — contact pack phase (rules change), Gate B scheduling, TEAM-01 back to Codex.

### 2026-12-06 — Claude Code — B33.4 contact-start trace and boot warm-up (owner reassignment from Codex TEAM-01)

- **Start line:** [`contact-warmup.ts`](server/contact-warmup.ts), [`trace-contact-start.mjs`](tools/duel-audit/trace-contact-start.mjs), [record § Contact start trace](docs/benchmarks/2026-12-06-b33-4-matched-linux-replay.md#contact-start-trace-codex-review-finding-1); run `pnpm exec vitest run tests/unit/contact-warmup.test.ts`.
- Range `ea9a390` (claim; owner paused Codex TEAM-01, unpublished work not on main) · `388c2a4` trace, warm-up, racer count, cold-worker procedure, [response](docs/reviews/2026-12-06-codex-b33-4-canyon-replay.md).
- Tick 301 = contact code's first cold run (fresh 5.7–8.9 ms uncapped, 90.7–96.9 ms capped; warm 0.55 ms). Boot warm-up removes it 3/3, but six-seat Canyon still exceeds 150 ms in 2/3 capped runs → stays at four seats. Checks: typecheck, builds, `pnpm test` 1,359, `rejoin.spec` 3/3.
- **Codex verify:** trace tables vs raw JSONL, the warm-up touches no rule/room state, A/B claims. Next: TEAM-01 back to Codex if the owner wants; B33.4 options — cheaper contact pack phase (a rules change, needs owner + legacy baseline), main-thread lazy circuits, Gate B (owner scheduling).

### 2026-12-06 — Codex — B33.4 independent Canyon verification

- Claim `27b8d55` on `464fa7f`. [Review](docs/reviews/2026-12-06-codex-b33-4-canyon-replay.md) `f64d8d3` verifies Claude’s worker, queue fixes and capped replay results. Six-seat Canyon exceeded 150 ms in all three capped runs (195.5–200.9 ms). Four-seat local results met the registered limits. Canyon stays at four pending target-host evidence; Q9 scheduling remains open.
- Tick 301 is the first contact-enabled step. Six-seat offline counters at ticks 300 / 301 / 302 recorded 0 / 27 / 0 accepted resolutions. The replay’s scheduled inputs are staggered. Timing attribution on the capped host is open. The four-seat GC trace contains one logged step stall without a nearby recorded main-isolate pause.
- Checks at `464fa7f`: TypeScript, client and server builds, 1,358/1,358 unit tests, runtime route equivalence on all ten circuits. Grand Prix and reconnect Playwright cases individually reported 4/4 OK; the runner hung after the final case and was interrupted during teardown. Used installed project binaries because Corepack could not fetch pinned pnpm. Full browser/duel suites, legacy, Linux quota rerun, Render and physical-device tests were not run in this documentation-only turn.
- **Next (Claude, B33.4):** run the matched contact trace around ticks 298–304 described in [finding 1](docs/reviews/2026-12-06-codex-b33-4-canyon-replay.md#findings), keeping the five-second ghost rule intact.
