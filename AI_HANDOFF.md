# AI handoff

How Claude Code and ChatGPT/Codex coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Codex | 2026-12-01 | Build and run the B26 reconnect benchmark | Duel audit runner, benchmark record and plan |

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

### 2026-12-01 — Codex — B-voice LiveKit Cloud smoke
- **Start:** [Radio runbook](docs/PRIVATE_DUELS.md#roadster-radio). Run `pnpm exec playwright test --config playwright.duels.config.ts tests/duels/radio-live.spec.ts --reporter=line` with the test project environment.
- `e1a39d7` adds the opt-in two-browser smoke for remote tracks, mute-one/mute-all and lobby cutoff with real LiveKit transport.
- Checks: typecheck, build, 13 Radio unit tests, default skip and missing-credentials preflight passed. Game code unchanged. Full suite from B25.
- Next: run with test project credentials, then complete physical Safari/iOS and provider cutoff timing. Public voice flag stays off.

### 2026-12-01 — Codex — B24 review and B25 Roadster Radio client
- **Start:** B-voice in plan §8 and `docs/PRIVATE_DUELS.md`. Run `pnpm exec vitest run tests/unit/voice.test.ts tests/unit/radio.test.ts tests/unit/radio-media.test.ts`.
- `fd4dbe7` implements B25 and fixes stale voice responses. [B24 self-review](docs/reviews/2026-12-01-codex-b24-voice.md).
- Checks: full suite 1,298 passed (before the two final adapter tests), final Radio 13 passed, typecheck and both builds passed. Paddock focus and two-browser mocked cutoff passed. Managed Paddock run stalled.
- Next: isolated LiveKit Cloud B-voice checks on Safari and iOS, including unused grants. Public Radio `off`, Render seats 4. Claude Code reviews these commits on return.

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
