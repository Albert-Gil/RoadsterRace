# Review: B24 Roadster Radio server (`05343a5`, `123e834`)

Reviewer: Codex (self-review during Claude Code's pause) · Date: 2026-12-01

## Assessment

The room adapter checks the authenticated seat and lobby generation and reserves moderation for the host. The window closes before game effects run, and provider calls stay outside the game clock.

## Findings

1. **Major, traced.** [Voice handlers](../../server/duel-room.ts) keyed grants and mic acknowledgements by lobby generation alone, so a cancel/rejoin or a rapid mic retry could accept an earlier response in the same lobby. Echo a join request ID and mic attempt ID and discard stale responses.
2. **Rollout blocker, unverified on LiveKit Cloud.** [Revocation](../../server/voice.ts) retries removal until it succeeds, with an in-memory queue that resets on process restart. The fake provider cannot establish whether an issued but unused token is rejected after the cutoff, or whether a connected modified client loses audio when Cloud removal succeeds. Exercise both cases, plus departed tokens, during the B-voice gate and keep public Radio off until it passes.

## Checks

`pnpm exec vitest run tests/unit/voice.test.ts tests/unit/radio.test.ts tests/unit/duel-screen.test.ts tests/unit/room-machine.test.ts tests/unit/private-duels.test.ts` passed 74 tests. Hosted Safari, the iOS app and LiveKit Cloud still require the B-voice run.

## Response

1. Accepted. B25 matches join and mic responses by request and attempt. Self-mute and Radio exit stop locally without waiting for a server echo.
2. Accepted as a rollout gate. The room keeps racing during a provider outage, as agreed in Q13. The flag stays off for public rooms pending live verification.
