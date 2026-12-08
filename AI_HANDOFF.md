# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code | 2026-12-08 | Owner prediction on by default (owner decision); checkpoints every 2nd frame; CAM task breakdown | src/main.ts, server/duel-room.ts, src/duels/own-predictor.ts, docs/ |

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

### 2026-12-08 — Claude Code — SYNC-01.2–01.5 owner prediction behind `?ownPredict=1`

- **Start line:** [`own-predictor.ts`](src/duels/own-predictor.ts); `checkpoint()`/`restore()` in [`simulation.ts`](src/core/simulation.ts); `sendCheckpoints` in [`duel-room.ts`](server/duel-room.ts); trial wiring in `main.ts`/`duels/client.ts`; [record § SYNC-01](docs/benchmarks/2026-12-08-sync-04-3-parity-baseline.md).
- Range `a9dc7ea` (claim) · this release. Bit-exact owner checkpoint (~770 B MessagePack) sent after each frame only to clients that join with `ownCheckpoint`; the client steps its own car with the shared rules, replays presses once per checkpoint, uses room truth for contacts/recovery/finish (blend ≤ 3 m), and disables itself on sustained mismatch. Off by default; no protocol bump (opt-in option, older clients/servers fall back). Server change redeploys Render via CI.
- Replay: travel p95 0.19–0.30 → 0.012–0.048 m, reversals ~20 → 0, Hop 92/200/292 ms → 8–25 ms (local 33). Checks: typecheck, `vitest` 1,376, `latency.spec` with and without `DUEL_OWN_PREDICT=1`, `six-seats.spec`.
- **Codex verify:** checkpoint field inventory against `RaceSimulation`; replay/confirm semantics against the room's `ability` handling (press applies at the step after arrival); fallback conditions. **Owner:** iPhone trial with `?ownPredict=1` (SYNC-04.5); SYNC-04.4 cost next.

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
