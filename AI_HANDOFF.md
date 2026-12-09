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

### 2026-12-09 — Claude Code — Roadster Radio on for the whole private room, races included (owner)

- **Start line:** `radioAvailableIn` in [`protocol.ts`](src/duels/protocol.ts); `allowed` window in [`voice.ts`](server/voice.ts); `RADIO_PUBLISH` in [`radio-media.ts`](src/duels/radio-media.ts); `renderRadioHud` in [`client.ts`](src/duels/client.ts); `setVoiceDuck` in [`audio.ts`](src/presentation/audio.ts).
- Range `22539e5` · this release (claimed and released in one commit). Owner: live voice the entire time, lower quality allowed. One voice window now lasts the whole open room (replaces Q12's lobby/Results), so phase changes keep connections and mic choices; mono speech at up to 24 kbps with DTX and no RED; a 44 px mic button top-right during drawing/staging/countdown/racing (ring while another driver talks); the game mix ducks about 7 dB under another driver's voice. Server bundle changed, so CI redeploys Render (live rooms end once). Docs: PRIVATE_DUELS, ARCHITECTURE, Q12 marked superseded.
- Checks: typecheck, `vitest` 1,390 (voice tests rewritten for the persistent window; publish-options test), duel `radio-outage` fixture 2/2 with `ROADSTER_RADIO_OUTAGE_TEST=1` (new: Radio live through drawing and racing on a 375×667 guest; outage path now triggered by a failed revocation). `radio-live` (real LiveKit) updated expectations not run here.
- **Codex verify:** no phase change closes the window; HUD never hides ability touches. **Owner:** two iPhones in a private race with Radio on: speech clarity over the engine, and whether game sound drops or moves to the earpiece when a mic is live (iOS audio session).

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
