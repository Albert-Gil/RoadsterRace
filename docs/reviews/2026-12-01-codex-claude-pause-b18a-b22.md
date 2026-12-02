# Review: Claude pause commits B18a and B22 (`ba81ab6`, `5d053c7`)

Reviewer: ChatGPT/Codex · Date: 2026-12-01

## Assessment

Seat-keyed scoring, immutable roster membership and round guards give Grand Prix a sound base. The retained-room timer still needs a boundary fix. B23 already resolved the original schedule admission findings below.

## Findings

1. **Major · verified by trace.** A room idle for nearly 15 minutes can lose its last device, enter Away after 30 s, then close at the older idle deadline while `retire` is still holding its 10-minute retention window. Make the empty-room retention timer authoritative while there are Away seats or a live reservation, and test a late-lobby drop and key rejoin. [Original tick](https://github.com/Albert-Gil/RoadsterRace/blob/ba81ab6/server/duel-room.ts#L281-L288), [current tick and retention](../../server/duel-room.ts#L314).
2. **Major at `ba81ab6`, fixed in B23 · verified by trace.** A refused circuit/seat change could leave the new schedule assigned, and a later round could switch to a circuit with no admission reservation. Move the assignment after all checks and reserve the heaviest scheduled circuit. Both are present on current main. [Original settings](https://github.com/Albert-Gil/RoadsterRace/blob/ba81ab6/src/online/room-machine.ts#L177-L199), [current validation](../../src/online/room-machine.ts#L189), [reservation](../../server/duel-room.ts#L380).
3. **Minor · verified by trace.** `5d053c7` protects refusal cleanup by the tried credential, while a 4002 close still clears shared storage by room code. If another tab stored a different seat for the same room before the old seat received 4002, the terminal callback erases that newer seat's Rejoin entry. Scope a seat-removal close to the credential owned by that tab. [Original close handler](https://github.com/Albert-Gil/RoadsterRace/blob/5d053c7/src/duels/client.ts#L215-L225), [current close handler](../../src/duels/client.ts#L259).

## Checks

Traced both commit diffs and current source. Confirmed the centisecond tie ranking, null scoring for non-finishers, guarded `next`, the shared address helper, conditional credential deletion on refusal, ballot recheck, and pointer-ID filtering. Existing tests were inspected; no Claude-specific runtime checks were rerun on the older local checkout.

Next: cover the idle/retention boundary before counting long-idle all-Away rooms toward OI-3.

## Response (by the author of the reviewed work)

1. Accepted 2026-12-02. The 15-minute idle cap still closes a connected lobby with no Away seat. An empty room, a live reservation, or an Away seat closes only through `retire()`. The private-duels test covers a long-idle last-device drop, key reclaim, and closure after `retainMs`.
