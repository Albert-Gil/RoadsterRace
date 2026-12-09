# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| none | — | — | — |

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

### 2026-12-09 — Claude Code — Unity networking plan: NET-01–NET-05 (inputs plus checkpoints)

- **Start line:** [U4 networking breakdown](docs/plans/pending/native-unity-migration.md#u4-networking-breakdown-net-owner-2026-12-09).
- Range `ecea5f6` · this release (docs only; claimed and released in one commit). Owner asked to plan the hybrid researched today: one deterministic C# simulation on phones and server, only lines and Hop/Thrust presses sent, local rewind/replay for late rival presses, server checksums/checkpoints as authority. 25 tasks in five phases (contracts and race corpus, C# core and cross-device determinism, bake-off against Photon Quantum, production netcode, transition) with sizes, verification and blockers; U4 row and roadmap updated. NET-01.1–01.3 need no Unity and can start in the web project.
- Checks: docs only.
- **Codex verify:** sizing and blockers; whether the corpus (NET-01.3) captures enough for contact parity. **Owner:** answer Q-NET-1–5.

### 2026-12-09 — Claude Code — SYNC-04.4 Render cost recorded (owner run)

- **Start line:** [record](docs/benchmarks/2026-12-09-sync-04-4-checkpoints-render.md); raw data in `docs/benchmarks/results/2026-12-09-sync-04-4-*`.
- Range `cf6b55a` · this release (docs only; claimed and released in one commit). Owner ran `artifacts\sync044.ps1` on `cf6b55a` (48/48 room runs, no stops). Against OI-8 (same pairs, before checkpoints): race download per seat 47 → about 100 kbps; CPU while racing +5 / +4 / −1 ms/s (Newport, Canyon + Golden Gate, San Diego Fleet), whole window 65.8 → 67.6 ms/s; gaps and San Diego Fleet `behindMs` overload unchanged; all 322 stalls throttled. Plan, roadmap and OI-8 rows updated.
- Checks: the comparison computed with the same script from both runs' summary and minute files.
- **Codex verify:** the comparison table against the two raw files. **Owner:** OI-8 limits stand (no new decision needed); six seats not supported by this data.

### 2026-12-08 — Claude Code — SYNC-01.7 predicted rival contact on by default (owner)

- **Start line:** `ownContact` in [`main.ts`](src/main.ts) (follows `predictOwn`).
- Range `dd1d471` · this release (claimed and released in one commit). Owner decision: predicted contact with the nearest drawn rival is on wherever owner prediction is on; `?ownContact=0` turns it off per browser, `?ownContact=1` back on. `DUEL_OWN_CONTACT=0` runs the latency spec without it.
- Checks: typecheck, duel `latency` with defaults (pass; no reversal).
- **Codex verify:** as the previous entry. **Owner:** report any bump that jumps or pulls the car back.

### 2026-12-08 — Claude Code — SYNC-01.7: predicted contact with the nearest drawn rival (opt-in)

- **Start line:** `contactRival`, `meetRival` and `rivalBody` in [`own-predictor.ts`](src/duels/own-predictor.ts); `ownContact`, `nearestRival` and the rivals-first render pass in `main.ts`; [plan row](docs/plans/pending/online-prediction-refresh.md).
- Range `d326ea8` · this release (claimed and released in one commit). Owner asked to proceed. Behind `?ownContact=1` (kept per browser; `?ownContact=0` off): your predicted car meets the nearest rival within 12 m where it is drawn, carried along its drawn motion to each predicted tick, with your half of the room's contact rules (half the overlap, shared impulse, barrier sweep, speed limit) and the ghost start. The rival never moves locally; room checkpoints still replace the prediction; the disagreement fallback stays quiet for 1 s around a predicted or room contact. Also removed the stale "Future: dynamic race camera" roadmap row.
- Checks: typecheck, `vitest` 1,390 (4 new; the quiet-window test fails without its fix), duel `latency` with `DUEL_OWN_CONTACT=1` (1 predicted contact, no reversal), `private` 9/9 with defaults.
- **Codex verify:** the drawn-rival time alignment (drawn pose vs room-time estimate) and the correction size after a contact the room did not see. **Owner:** race a friend on iPhone with and without `?ownContact=1`; say whether bumps feel better, then default on or drop.
