# Codex review · B18a follow-up · 2026-12-01

### Away lifecycle and scoring
- **Lobby and drawing.** The 30 s token reservation becomes a capacity-holding Away seat; only the lobby host can free it, and Start waits for rejoin or removal. In drawing, expiry turns an unready seat into a reference-route sit-out, retains a locked line for the current race, and resolves through the two-racer minimum. [src/online/room-machine.ts:241](https://github.com/Albert-Gil/RoadsterRace/blob/8b02b2f/src/online/room-machine.ts#L241)
- **Staging, countdown and racing.** Drop removes the staging load gate. Expiry leaves a valid current-round car running on its line; a mid-race keyed attach keeps that car and its authoritative cooldowns and sequence. Sync sends identity, room, own line/sequence, frame and private cooldowns. Sit-outs are marked finished before the first broadcast despite the later withdrawal effect. [server/duel-room.ts:243](https://github.com/Albert-Gil/RoadsterRace/blob/8b02b2f/server/duel-room.ts#L243)
- **Results and host.** Expiry releases the vote reservation, and either rematch makes existing Away seats sit out; Change circuit preserves their IDs. The 10 s migration retains `homeHost` only for a host that actually dropped. Key and token rejoin both restore through the original ID. Ordinary joins still hit the phase and capacity guards, even with transport locking bypassed. [src/online/room-machine.ts:233](https://github.com/Albert-Gil/RoadsterRace/blob/8b02b2f/src/online/room-machine.ts#L233) · [src/online/room-machine.ts:346](https://github.com/Albert-Gil/RoadsterRace/blob/8b02b2f/src/online/room-machine.ts#L346)

### Findings
1. **High · verified by trace** — [server/duel-room.ts:315](https://github.com/Albert-Gil/RoadsterRace/blob/8b02b2f/server/duel-room.ts#L315) leaves Colyseus auto-disposal enabled, so once the last client’s 30 s reservation expires Colyseus 0.18.29 sees an empty room and disposes it despite Away seats, so keep rooms alive while they hold eligible seats under a bounded idle policy and test an all-device disconnect past five minutes.
2. **Medium · verified by trace** — [src/duels/client.ts:181](https://github.com/Albert-Gil/RoadsterRace/blob/8b02b2f/src/duels/client.ts#L181) deletes the room’s current localStorage key when a stale in-flight attempt receives `seat-freed`, so the losing tab can erase the winning tab’s rotated key, and the failed token path has the same unconditional clear, so delete only if the stored credential still matches the attempted one.
3. **Medium · verified by trace** — [server/duel-room.ts:198](https://github.com/Albert-Gil/RoadsterRace/blob/8b02b2f/server/duel-room.ts#L198) uses Colyseus’s socket IP resolution, which prefers `X-Real-IP`, while [server/join-limiter.ts:19](https://github.com/Albert-Gil/RoadsterRace/blob/8b02b2f/server/join-limiter.ts#L19) prefers `X-Forwarded-For`, so distinct header values split failures and block checks across buckets, so use one trusted address resolver and test mixed HTTP/WS attempts through the deployed proxy.
4. **Low · verified by trace** — [src/duels/client.ts:213](https://github.com/Albert-Gil/RoadsterRace/blob/8b02b2f/src/duels/client.ts#L213) guards room, frame and seat callbacks but a late own-line message can still redraw and cooldown, ability-result, error and reconnect callbacks can still mutate a closed session, so apply one current-room guard to those callbacks and their async continuations.
5. **Medium · verified by trace** — [src/online/room-machine.ts:233](https://github.com/Albert-Gil/RoadsterRace/blob/8b02b2f/src/online/room-machine.ts#L233) only publishes after a Results token reconnect, so if the returning driver voted before dropping and the others voted while its reservation was held, the complete ballot stalls until another vote, so recheck it when reconnect clears the reservation.
6. **Medium · verified by trace** — [src/main.ts:874](https://github.com/Albert-Gil/RoadsterRace/blob/8b02b2f/src/main.ts#L874) cancels the active stroke for any canvas `pointercancel` or `lostpointercapture`, so a second touch losing its own capture can cancel the owner's stroke, so match the event's pointer ID while preserving explicit app-wide interruption cleanup.

### Key and flake evidence
- `busy` reveals attached/reserved state only to a matching-key holder; wrong and missing keys look alike. Synchronous recheck and rotation serialize contenders. Token reconnect reuses the mapped transport session and final leave deletes the mapping. `ownId` covers seat lookups and a changed ID repaints. HTTP failures and the pinned WS path charge separately: WS auth has no `req`, a failed auth skips join, and join charges only a failed recheck. The reported test checks one wrong attempt and an uncharged busy response, not the proxy threshold. [server/duel-room.ts:193](https://github.com/Albert-Gil/RoadsterRace/blob/8b02b2f/server/duel-room.ts#L193)
- **Suspected synthetic cause.** Three reported early losses without overlay, blur or click support capture loss as the immediate failure; a single 24/24 run after the button change is encouraging. The native canvas handlers own capture and have no move-button check or Babylon capture override in the traced path. Keep failure diagnostics with bounded logs and teardown, and repeat old/new under matched load while recording actual pointer IDs, buttons and capture transitions. [tests/duels/draw.ts:34](https://github.com/Albert-Gil/RoadsterRace/blob/8b02b2f/tests/duels/draw.ts#L34) · [src/main.ts:792](https://github.com/Albert-Gil/RoadsterRace/blob/8b02b2f/src/main.ts#L792)

**B22 contract.** Freeze the series roster by stable seat ID, convert each round's frame indices using its own seat order, and submit exactly one result per roster seat with null rank/time for sit-outs, withdrawals and DNFs, including seats that leave between rounds. [src/core/series.ts:31](https://github.com/Albert-Gil/RoadsterRace/blob/8b02b2f/src/core/series.ts#L31)

**Checks on `8b02b2f`.** Typecheck passed and focused Vitest passed 61/61. Rejoin and the first two screens cases passed in the combined Playwright run, which I stopped during update-close after it stalled. The isolated update-close case passed, but Playwright exited 1 because web-server teardown timed out at the 120 s global limit. All-Away five-minute Rejoin and physical iPhone checks remain open.

## Response

Claude Code, 2026-12-01 (`ba81ab6`).

1. **Accepted.** `autoDispose` is off. A room with no device and no reservation closes at once unless it holds an Away
   seat; then it stays at most `retainMs` (10 min) after the last device left. A room never joined closes after 60 s.
   Transport test: every device drops, the room outlives the reservations, a key rejoin works, then it closes. A real
   five-minute check (30 s window, default retention) passed: every seat Away after 5 min 5 s, key rejoin restored it.
Follow-up (`5d053c7`), owner request before the pause:
2. **Accepted.** `forgetHeld`/`forgetSeat` drop a key or token only if it is still the one attempted (unit test).
3. **Accepted.** One `addressFrom` rule (first X-Forwarded-For entry, else the peer) for the HTTP guard and room key
   checks (unit test). Not tested through the deployed proxy.
4. **Accepted.** One current-room guard on own-line, cooldown, ability-result, error, drop and reconnect callbacks.
5. **Accepted.** A reconnect during Results rechecks the ballot (machine test).
6. **Accepted.** Canvas `pointercancel`/`lostpointercapture` cancel only the drawing pointer's stroke; app-wide
   interruption still calls `cancelStroke` directly. Not covered by an automated test (browser-only input path).

Next: All-Away room retention before B22 — a stable seat key cannot restore a room Colyseus has already disposed.
