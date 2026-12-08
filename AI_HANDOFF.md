# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code | 2026-12-08 | SYNC-04.3 online-vs-local baseline, then SYNC-01.1; record owner checks (OI-3, B32.3, B34.4, B35) | tools/, tests/, src/duels/, docs/ |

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

### 2026-12-06 — Claude Code — Gate B verdict: neither circuit qualifies on Free; owner chose four seats

- **Start line:** [Gate B results](docs/benchmarks/2026-12-06-gate-b-six-seat-render.md); raw data in `docs/benchmarks/results/2026-12-06-gate-b-*.jsonl`.
- Range `d7f81f5` (claim) · this release. Owner ran the runbook as one script (80/80 room runs, no restart, no live players). CPU 48.6 ms/s passes; `behindMs` (up to 763 ms) and gaps > 250 ms (11–17 of 20 runs per room) fail on both; stalls are cgroup throttling (thread CPU ~1 ms in ~100 ms stalls).
- Deviation (verified): `profile-duel-rooms.mjs` uses the first room's circuit for all rooms of a run, so the Golden Gate pair raced GG 6 + GG 4, not Newport 4. Docs-only turn.
- **Owner decided Q10: four seats.** `DUEL_MAX_SEATS` removed on Render; public `/health` verified `maxSeats` 4 on all circuits. Docs updated (`PRIVATE_DUELS.md`, plan). **Next code:** fix the matrix parser with a test. **Codex verify:** the figures against the two result files; the throttling attribution.

### 2026-12-06 — Claude Code — Own-car backward snap in bends (CI run #313)

- **Start line:** `carryOffset` in [`own-car.ts`](src/duels/own-car.ts); new tests at the end of [`own-car.test.ts`](tests/unit/own-car.test.ts).
- Range `aaab17f` (claim) · `a52d429`. Cause (verified offline): moving a pose along its line kept the line offset in world axes, so a car wide of a bend drifted up to ~5 m along the line and snapped back when the display switched to the room's pose; long frames make it worse. The offset now turns with the line (lead pose and catch-up). Client display only; no rule, protocol or server change.
- Seeded jitter/long-frame sequence: worst backward step 2.6 m → 0.25 m; lead 6 m wide in the sharpest Coastal bend: 5.2 m drift → < 0.5 m. Both new tests fail on the old code. Checks: typecheck, `vitest` 1,363, `latency.spec` (150±40) 1/1 locally (×4 incl. debug runs; #313 itself did not reproduce in the browser).
- **Codex verify:** rotation sign against `heading = atan2(dx, dz)`; that the 1.5 m browser bound still holds on CI shards; whether this explains the owner's OI-3 jumpiness on bends.

### 2026-12-06 — Claude Code — Gate B runbook; protocol 12 confirmed live

- **Start line:** [Gate B runbook](docs/plans/pending/private-multiplayer-2-evidence/b33-gate-b-runbook.md); no code change.
- Range `0f87c7a` (claim) · `3e2d234`. Runbook: one hour, Newport six + Newport four and Golden Gate six + Newport four, lateral lines, 60 s races, minute `/stats` recorder, stop rules, verdict rules; no Render environment change needed.
- Deploy verified in the browser: run 47678170237 succeeded (deploy and public smoke); live `/health` revision `0a08cf2`, protocol 12, Canyon four seats.
- Run #313 (`22a99cf`, private-duels shard 1, step 7 line 65) not analysed: GitHub logs need the owner signed in to the browser. Superseded by passing runs. Next: owner schedules Gate B; Codex review prompt pending with the owner.
