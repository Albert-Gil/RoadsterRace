# AI handoff

How Claude Code and ChatGPT/Codex coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Codex | 2026-12-01 | Publish and verify the Radio results and restart UX | Voice adapter, private race UI, tests and docs |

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

### 2026-12-01 — Codex — Portable server contract and iPhone test build
- **Start:** [B-voice runbook](docs/PRIVATE_DUELS.md#roadster-radio). Run `pnpm duel:build` to check the staging manifest.
- `f0dde9d` closes OI-9. Windows counts 68 inputs, a server edit changes the hash, a Safari-only edit does not, and the server bundle bytes match the previous build. Builds and 6 release unit tests passed.
- `63f88f5` adds optional `duel_server` to the manual iOS workflow. Local app bundle and origin validator passed. Signed-device and hosted Safari checks are pending.
- Next: confirm the separate HTTPS environment with the owner, then run B-voice on devices. Public Radio stays off. B26 remains partial.

### 2026-12-01 — Codex — B26 reconnect and LiveKit smoke result
- **Start:** [B26 reconnect record](docs/benchmarks/2026-12-01-b26-reconnect.md). Run `node --experimental-transform-types tools/duel-audit/bench-reconnect.mjs` on a verified isolated host.
- `eee8e6e` adds the runner. Smoke 8/8 and matrix 70/70 attempted. Automatic review stopped the matrix, Away and focused run after flagging unidentified external telemetry. See OI-9 for the Windows contract issue.
- `f929e15` fixes the B-voice locator. Owner verified real LiveKit two-Chromium run, 1 passed (30.0 s). Recorded in `b9fb250`.
- Next: isolated HTTPS Safari/iOS and provider cutoff for B-voice. Finish the B26 matrix and Away run, then soak and SIGTERM. Public Radio stays off.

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
