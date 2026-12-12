# Native room protocol v1 (Unity stack)

Status: **draft for review** (NET-01.2, 2026-12-12; Codex review pending). Decision: [ADR-0011](adr/0011-unity-netcode-inputs-plus-checkpoints-bake-off-net-vs-photon.md).
Plan: [NET-01](plans/pending/net-01-contracts.md#tasks). Fixtures: [`fixtures/net/protocol/`](../fixtures/net/protocol/),
checked by [`tests/unit/net-protocol.test.ts`](../tests/unit/net-protocol.test.ts).

This is the wire contract between the native (Unity) client and its room server. It is **not** the live web protocol:
the Babylon client keeps Colyseus protocol 12 (`src/duels/protocol.ts`) until cutover, and nothing here changes it.
The two use separate version namespaces, so neither client can join the other's rooms (Q-NET-2, no cross-play).

## 1. Model

Inputs plus checkpoints (ADR-0011): every device and the server run the same fixed-step simulation (60 Hz, rules
`RULES.dt`). Drawn lines upload before the race. During the race only ability presses travel; the server orders them,
relays them, sends periodic state hashes and checkpoints, and decides results. Each phone simulates every car and
rewinds and replays when a press lands at an earlier tick than it had assumed. The server never rewinds.

## 2. Transport and envelope

- One WebSocket per device, UTF-8 JSON text frames. A binary encoding may come later under a new protocol version.
- Every message is one JSON object with three envelope fields, then its own fields:

| Field | Type | Meaning |
| --- | --- | --- |
| `ns` | `"rr-native"` | Namespace. Anything else is rejected with `namespace`. The web protocol has no `ns`. |
| `v` | integer | Protocol version, `1` here. A mismatch is rejected with `version-mismatch`. |
| `t` | string | Message type (sections 4 and 5). Unknown types are rejected with `bad-message`. |

- Numbers are JSON numbers. Ticks, rounds, seats and sequences are non-negative integers. Positions are metres,
  sample times milliseconds. Unknown extra fields are ignored (forward compatible within v1).

## 3. Version gate

`join` carries the full version set and the server compares every field **exactly** (as the web room does today,
`server/duel-room.ts` `compatible()`). Any difference answers `reject` with `version-mismatch` and the server's set,
so the client can say which side needs updating.

| Field | Source of truth (TypeScript reference) | Value at drafting |
| --- | --- | --- |
| `protocol` | this document | 1 |
| `rules` | `RULES.version` (`src/core/rules.ts`) | 22 |
| `compiler` | `COMPILER_VERSION` (`src/core/route.ts`) | 21 |
| `contact` | `CONTACT_RULES.version` (`src/core/vehicle-contact.ts`) | 2 |
| `track` | `{ id, version }` of the circuit (`src/content/circuits.ts`) | e.g. `coastal-launch` 8 |
| `stateHash` | section 8 | 1 |

## 4. Client to server

| `t` | Fields | Notes |
| --- | --- | --- |
| `join` | `versions`, `room` (code, or `null` to create), `name`, `paint`, optional `circuit`, `laps`, `seats` (create only), optional `seatId` + `seatKey` (reconnect) | Answered by `welcome` or `reject`. Reconnect keeps the seat and its cooldowns. |
| `line` | `round`, `seat`, `samples` | `samples` is `[x, z, ms][]` exactly as drawn (counted lap only, as in `DrawingPacket` today). The server compiles it with the shared compiler; an invalid line gets `reject` `bad-line` and the seat may resend. |
| `press` | `round`, `seat`, `tick`, `ability` (`"hop"` or `"thrust"`), `sequence` | `tick` is the race tick at which the client applied the press locally. `sequence` starts at 1 each round and increases by 1 per press of that seat. Section 6 says how the server judges it. |
| `resync` | `round`, `tick` | Sent when the client's state hash differs from the server's at `tick`. Answered by `checkpoint`. |
| `leave` | — | Releases the seat. |

`seat` in `line` and `press` must equal the seat the session was given; otherwise `reject` `not-your-seat` (the
message is ignored, the connection stays).

## 5. Server to client

| `t` | Fields | Notes |
| --- | --- | --- |
| `welcome` | `seat`, `seatId`, `seatKey`, `room`, `host` (seat), `versions` | `seatKey` is a reconnect secret for this seat only; never log it. |
| `reject` | `reason`, optional `server` (version set), optional `detail` | Reasons: `namespace`, `version-mismatch`, `room-full`, `room-not-found`, `invite-expired`, `bad-message`, `bad-line`, `not-your-seat`. |
| `start` | `round`, `circuit`, `laps`, `countdownTicks`, `gridRotation`, `lines` (`{ seat, samples }[]`) | Every line, as uploaded; each device compiles them with the same compiler version, so routes are identical. Race tick 0 is the first simulated tick after the countdown. |
| `relay` | `round`, `seat`, `ability`, `sequence`, `tick` | Sent to **every** seat, the presser included, once the server has accepted a press. `tick` is the effective tick (section 6), which may differ from the stamped tick. |
| `press-result` | `round`, `sequence`, `ability`, `outcome`, `tick` | To the presser only. `outcome`: `fired`, `recharging`, `unavailable` (decided at the effective step) or `too-late`, `too-early`, `duplicate` (decided on receipt). `tick` is the effective tick, or the server tick at receipt for rejected presses. |
| `checksum` | `round`, `tick`, `hash` | State hash (section 8) after the server stepped `tick`. Every 30 ticks. |
| `checkpoint` | `round`, `tick`, `hash`, `state` | Full snapshot after `tick` (section 8). Every 300 ticks, and in reply to `resync`. A client replaces its state with it and replays later presses it holds. |
| `finish` | `round`, `tick`, `standings` (`{ seat, rank, finishMs, progressCm }[]`) | Results decided by the server; `finishMs` is `null` for a car that did not finish. Ties share a rank. |

## 6. Press timing

Let `S` be the server's next tick to simulate when a `press` arrives (a press applied at `S` acts in step `S`, as
`pressHop`/`pressThrust` queue for the next step in `src/core/local-race.ts`). The server checks, in order:

1. `round` is the current round and the room is racing; otherwise `press-result` `unavailable`.
2. `sequence > lastSequence` for that seat in this round; otherwise `duplicate`. Presses are never reordered: a press
   that arrives after a higher sequence counts as a duplicate. A rejected press still advances `lastSequence`
   (as the web room does), so a client never reuses a sequence.
3. `tick >= S - 60` (the late window, `LATE_WINDOW_TICKS` = 60, 1 s, the web room's `ABILITY_WINDOW_TICKS`);
   otherwise `too-late`.
4. `tick <= S + 6` (`EARLY_WINDOW_TICKS` = 6); otherwise `too-early`. This bounds a client clock running ahead.
5. The same seat has no press of the same ability already waiting for a step; otherwise `duplicate`.

An accepted press takes effect at the **effective tick** `E = max(tick, S)`. The server queues it, relays it with
`E`, and answers `fired`, `recharging` or `unavailable` once step `E` applies the normal ability rules.

- **Input delay:** 0 ticks. The pressing client applies the press locally at its own tick `t` straight away. If the
  relayed `E` differs from `t` it rewinds to `min(t, E)` and replays.
- **Rivals' presses:** a client that has already simulated past `E` rewinds to `E` and replays. If `E` is older than
  the history it keeps (at least 60 ticks plus its measured round trip), it sends `resync` instead.
- **Interruptions:** a menu, a phone call or a dropped connection never pauses the room (product rule). Presses made
  while disconnected are not sent; on reconnect the client takes the next `checkpoint`.

## 7. Checksums, checkpoints and resync

- After every 30th tick (`tick % 30 == 0`) the server sends `checksum`. A client compares it with its own hash for the
  same tick; on mismatch it sends `resync` and keeps running until the `checkpoint` arrives.
- After every 300th tick the server sends `checkpoint` unprompted; a `resync` gets the next one immediately.
- The bake-off counts full resyncs per race (Q-NET-7: zero per 100 races) and the visible correction they cause.

## 8. State hash and snapshot (`stateHash` 1)

The hash and snapshot formats are defined with the recorded corpus (NET-01.3), which is their test: the C# port must
reproduce the corpus hashes tick by tick (ADR-0011 §6). Until NET-01.3 lands, `hash` is a 16-character lowercase hex
string (64 bits) and `state` is an object; their exact contents are specified in this section by NET-01.3.

## 9. Fixtures

`fixtures/net/protocol/valid/*.json` holds one example of each message; `invalid/*.json` holds messages the server must
reject, each with the expected reason; `press-cases.json` holds press-timing cases (server tick, last sequence,
waiting presses, the press, the expected outcome and effective tick). The Vitest suite validates every fixture against
the field tables above, checks that JSON round-trips them unchanged, and runs the press cases through a small
reference judge that implements section 6.

## 10. Not in v1

Spectators, Radio voice, Grand Prix series, rematch votes and the lobby's circuit changes (the native client adds them
in later versions), binary encoding, and any change to the web protocol or the Render service.
