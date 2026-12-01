# AI handoff

How Claude Code and ChatGPT/Codex coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Codex | 2026-12-01 | Review B24 and integrate the B25 Roadster Radio client | Radio client, lobby/audio, server follow-ups, tests and plan |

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

### 2026-12-01 — Codex — B24 Roadster Radio server
- **Start:** [Radio wire contract](docs/PRIVATE_DUELS.md#roadster-radio) and `server/voice.ts`. Run `pnpm exec vitest run tests/unit/voice.test.ts` before B25 integration.
- Claim `87e2a3c`, lobby-only grants and moderation `05343a5`, socket test countdown waits `123e834`. Voice stays off in production pending B25.
- Verified: typecheck/build, 59 focused, 25 duel browser tests with voice off, 30 legacy fixtures. Initial full run 1,292/1,294; the two staging-wait failures passed after the test fix. Full rerun result unavailable after workstation disconnect.
- Next: B25 muted opt-in, mic/deafen/volume and host controls. Verify real LiveKit moderation and cleanup timing before enabling. Hosted public smoke rerun unverified here.

### 2026-12-01 — Codex — Confirm Pages rollout and repair public smoke
- **Start:** B24 in [the plan](docs/plans/pending/private-multiplayer-2.md#8-voice-architecture--roadster-radio). Run `pnpm exec vitest run tests/unit/room-machine.test.ts tests/unit/private-duels.test.ts`.
- [Pages run #245](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46699237754): verified all 25 duel specs passed, Pages served build `c6e408f`, and Render matched the server contract. The post-deploy smoke stopped at its old Private Duel selector before creating a room.
- Claim `e918fc1`, smoke fix `c0cdcc0`. Updated selector to Private Race and checked script syntax. Hosted smoke rerun pending. Next: B24, with six seats off pending Gate B.

### 2026-12-01 — Codex — B23 Grand Prix screens and Pages verification
- **Start:** B24 in [the plan](docs/plans/pending/private-multiplayer-2.md#8-voice-architecture--roadster-radio); use `pnpm exec vitest run tests/unit/room-machine.test.ts tests/unit/private-duels.test.ts` to check the lobby gate.
- Claim `a57b629`, B23 `9377694`, CI fixes `c6e408f`. Live check: Pages `4b83b79` (protocol 5), Render protocol 10 and 4 seats. [Run #244](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46635428610) skipped deploy after verification failures.
- B23: typecheck/build, focused 69/69, legacy 30/30, Grand Prix and five browser regression cases verified before the final Results label polish. LAX batches 4/4 by direct assertions. Hosted rechecks and physical iPhone pending.
- Next: verify the matched live release, then B24. LiveKit project ready. Lobby only, muted entry, host mute one/all, immediate official-client cutoff and server removal retries recorded in the plan.

### 2026-12-01 — Codex — Home-screen Private Race Rejoin
- **Start:** B23 in [the plan](docs/plans/pending/private-multiplayer-2.md), `src/duels/paddock.ts`, and `RoomView.grandPrix`; run `pnpm exec playwright test --config playwright.duels.config.ts tests/duels/grand-prix.spec.ts`.
- Claim `79332a2`, implementation `0d7885e`. Home reclaims the saved seat in one tap. A freed seat opens Create/Join with an explanation.
- Typecheck, build, Vitest 1,282/1,282, legacy 30/30, Rejoin browser 1/1 with separately managed servers after a standard-run stall. Five-minute Rejoin and physical iPhone checks pending.
- Next: B23 schedule and standings/intermission. Production remains at 4 seats pending Gate B. Claude reviews Codex commits on return.

### 2026-12-01 — Codex — B22 local tournaments on series v2
- **Start:** `latestHeldSeat` in `src/duels/seat.ts` and the Home screen. Run `pnpm exec playwright test --config playwright.duels.config.ts tests/duels/rejoin.spec.ts` after wiring the card.
- Owner reassigned B22 local tournaments during the Claude Code pause. Codex leads implementation and self-checks. Claude reviews the pause commits on return. Claim `13a8bfe`, B22 `6cab5db`, workflow filters `4bd9e26`.
- Verified: v1 upgrades in place, v2 points/standings match v1, invalid saves rejected, typecheck/build, focused 71/71, full 1,282/1,282, legacy 30/30. Four browser cases passed across runs with a teardown timeout. Workflow path scenarios and release unit tests 5/5 passed.
- Next: Home Rejoin card, then B23. B14 owner-run collected 15 summaries. Gate B remains pending. B29/B30 await comparable iPhone data.
