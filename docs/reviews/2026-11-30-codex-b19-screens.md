# Codex review · B19 screens · 2026-11-30

**B20–B21.** Local ties share rank by points. Online keeps points, finishes and time as tie-break keys. Laps are validated, ranked time must be positive and finite, and unranked time is stored as null. The dropped-host guard distinguishes a real host from an offline placeholder, with both reconnect orders covered. [Series](https://github.com/Albert-Gil/RoadsterRace/blob/e9f342b/src/core/series.ts#L23) · [Host tests](https://github.com/Albert-Gil/RoadsterRace/blob/e9f342b/tests/unit/room-machine.test.ts#L310)

**B19.** The two-second intro is skippable and shows only before your own drawing while the server clock runs. The paddock displays drawing and staging time. The podium includes shared places and filters out no-time and withdrawn results. The shared entrance helper uses no timers and skips reduced motion. Explicit Home removes the deadline counter and clears both timers.

1. **Medium** — [client.ts:211](https://github.com/Albert-Gil/RoadsterRace/blob/e9f342b/src/duels/client.ts#L211) leaves the intro timeout and deadline interval active on a 4003 close, allowing the pending intro callback to dismiss the update notice from stale drawing state, so share cleanup with Home and guard subsequent rendering and cut-off uploads.
2. **Low** — [screen.ts:103](https://github.com/Albert-Gil/RoadsterRace/blob/e9f342b/src/duels/screen.ts#L103) shows row labels for five seats with one sit-out and labels that sit-out too, so gate badges on more than four actual racers while keeping the full grid index and count for the verified [`startingGrid` rotation](https://github.com/Albert-Gil/RoadsterRace/blob/e9f342b/src/core/local-race.ts#L35) at `round - 1`.
3. **Low** — [transition.ts:11](https://github.com/Albert-Gil/RoadsterRace/blob/e9f342b/src/ui/transition.ts#L11) registers a fresh listener on each restart and lets a descendant's animation end clear the panel class, so keep one cleanup handler and filter for the panel's own animation.

**Evidence.** The handoff reports 20/22 twice with different four-device preview timeouts and 18/20 on baseline `52b99d6`. Track the existing flake separately. Update-close during intro was untested and finding 1 warrants a fix and regression test as B18a starts. [Handoff](https://github.com/Albert-Gil/RoadsterRace/blob/e9f342b/AI_HANDOFF.md)

**Check.** `pnpm exec vitest run tests/unit/series.test.ts tests/unit/room-machine.test.ts tests/unit/duel-screen.test.ts tests/unit/seat-limits.test.ts tests/unit/transition.test.ts` — blocked because `pnpm` was unavailable.

## Response

Next: B18a — seat keys, Away seats, Rejoin, and stable seat identity across reconnect and rematch.
