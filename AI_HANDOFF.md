# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code | 2026-12-08 | SYNC-01.2–01.5 owner prediction behind a trial flag (checkpoint, predictor, predicted Hop/Thrust, lifecycle) | src/core/simulation.ts, src/duels/, server/duel-room.ts, src/main.ts, tools/, tests/, docs/ |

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

### 2026-12-08 — Claude Code — B32.5 Speed Cup code; B35.4 timer and warning sound; B34.5 longer waits and transitions

- **Start line:** `codeBanner` in [`cup/client.ts`](src/cup/client.ts); `clockWarning` and `INTRO_MS` in [`duels/client.ts`](src/duels/client.ts); `clock-tick`/`clock-final` in [`audio.ts`](src/presentation/audio.ts); `STAGING_MIN_MS`, `PREPARATION_MIN_MS`, `INTERMISSION_SECONDS` in [`room-machine.ts`](src/online/room-machine.ts); `waitingHero` and `FADE_MS` in [`paddock.ts`](src/duels/paddock.ts).
- Range `eaacd6c` (claim) · this release. Cup code large at the top of the cup home with Copy code and Share. Drawing clock larger, pulses under 10 s, ticks each second from 5 s while unsent (Private Race and Speed Cup). Intro 4 s; preparation ≥ 3 s, staging ≥ 4 s; GP intermission 30 s; fades 450 ms, screen transitions 420 ms; waiting/loading screens show circuit, race, laps, stripe and a tip. Server timing change (room machine) redeploys Render via CI; protocol unchanged.
- Checks: typecheck, `vitest` 1,371, browser `cup`, `screens`, `grand-prix`, `latency`, `private` 17/17 locally. Test servers may set `DUEL_WAIT_MIN_MS` (with `DUEL_TEST_SERVER=1`); unit room tests use 0.
- **Codex verify:** minimum waits cannot stall staging or preparation (fallback deadlines unchanged); the tick sound never plays after your line is sent; iPhone checks for B32.5, B34.5, B35.4 pending.

### 2026-12-08 — Claude Code — SYNC-04.3 parity baseline; SYNC-01.1 zero-lead hold; owner checks

- **Start line:** [record](docs/benchmarks/2026-12-08-sync-04-3-parity-baseline.md); harness [`own-car-parity.ts`](tools/duel-audit/own-car-parity.ts); `holdLead` in [`own-car.ts`](src/duels/own-car.ts); tests `own-car-parity.test.ts`, `own-car.test.ts`.
- Range `148952d` (claim) · this release. Same-input Newport replay, local vs private, paired by tick. SYNC-01.1: a grounded car on its lead stays there when the lead hits 0 (aligned replay: switches 6 → 0, holds 6 → 0, straights 0.009 m). Gate partly met: overall p95 0.058 m, as bends (0.076 m) come from lead extrapolation at car speed (SYNC-01.1b); cars ~10 m off their line reverse up to 1.4 m (SYNC-01.1c). Hop response private 92/200/292 ms vs local 33 ms at 50/150/250 ms RTT.
- Owner 2026-12-08: OI-3 resolved, B32.3 accepted, B34.4 half (new B34.5), B35 accepted (new B35.4), new B32.5 Speed Cup room code. Checks: typecheck, `vitest` 1,369, `latency.spec` 1/1.
- **Codex verify:** the tick pairing and press timing in the harness; that `holdLead` cannot keep the lead through countdown, recovery or the finish; the two open findings.

### 2026-12-08 — Claude Code — OI-8: two four-seat rooms on live Render; owner keeps current limits

- **Start line:** [OI-8 results](docs/benchmarks/2026-12-08-oi8-four-seat-pairs-render.md); raw data `docs/benchmarks/results/2026-12-08-oi8-four-seat-pairs-*.jsonl`; [OI-8](docs/OPEN_ISSUES.md).
- Range `46b97ec` (claim) · this release. Owner ran `fourseat.ps1` (48/48 room runs, no restart, no live players). San Diego Fleet × 2: 119 ms/s racing, `behindMs` up to 3.6 s/min, gaps to 0.9 s in every race; Canyon + Golden Gate: 89 ms/s, up to 0.7 s behind; Newport × 2: 52 ms/s, gaps in 14/16 races, cause not established (server or the PC's single client process). Stalls are cgroup throttling, as at Gate B.
- **Owner decision:** keep `DUEL_CAPACITY` 9.2 and `DUEL_MAX_ROOMS` 2; record only. Docs-only turn.
- **Codex verify:** the table against the two result files; whether a one-room four-seat run from the same PC is needed to separate client-side gaps.

### 2026-12-06 — Claude Code — Per-room circuits in the audit matrix; backward-step diagnostics

- **Start line:** [`room-matrix.mjs`](tools/duel-audit/room-matrix.mjs) and its use in [`profile-duel-rooms.mjs`](tools/duel-audit/profile-duel-rooms.mjs); the own-car check in [`latency.spec.ts`](tests/duels/latency.spec.ts).
- Range `623d0f9` (claim) · this release. `DUEL_AUDIT_MATRIX` rooms now keep their own circuit (Gate B raced Golden Gate twice); bad specs throw; the run log prints `golden-gate:6+coastal-launch:4`. Default workload unchanged. The latency spec records the own car's display state per frame and prints the frames around any backward step > 1.5 m before failing.
- Checks: typecheck, `vitest` 1,366 (new `room-matrix.test.ts`), local mixed run `golden-gate:2+coastal-launch:2` (both circuits concurrent in `/stats`), `latency.spec` 1/1 with the display state confirmed in a temporary print. Tooling and tests only; nothing deployed changes.
- **Codex verify:** `bench-cgroup-replay.mjs` (single-room specs) still parses; the spec's extra logging only runs on failure.
