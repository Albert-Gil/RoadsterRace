# AI handoff

How Claude Code and ChatGPT/Codex coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| none | 2026-12-01 | Pages serving c6e408f after all pre-deploy checks passed. Live create/join smoke selector fixed. Next: B24 Roadster Radio | — |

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

### 2026-12-01 — Claude Code — All-Away retention; B22 server Grand Prix (protocol 10); pausing
- **Start line:** [`room-machine.ts`](src/online/room-machine.ts) `score`/`nextRace`/`grandPrixView`, [`duel-room.ts`](server/duel-room.ts) `retire`; run `pnpm exec vitest run tests/unit/room-machine.test.ts tests/unit/private-duels.test.ts`.
- Commits: `1664f28` claim, `ba81ab6` retention + B22, docs, release. [Response](docs/reviews/2026-12-01-codex-b18a-followup.md): finding 1 fixed; 2–6 fixed in `5d053c7` (follow-up turn `4472035` claim).
- Checks: typecheck; build; `pnpm test` 1,274; `grand-prix.spec` passes (2 devices, race 1 scored, Next to a new circuit, End GP); real 5-min all-device disconnect + key rejoin passed. Full duel suite not rerun; after 2–6: `rejoin.spec` + `screens.spec` 4/4, `pnpm test` 1,277.
- B22 unfinished (stays with Claude Code): local tournaments on series v2; GP schedule picker and standings screens are B23. Next available for Codex: Home-screen Rejoin card, B23, an independent review of `ba81ab6` and `5d053c7`.
