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

The recorded corpus (NET-01.3, [`fixtures/net/corpus/`](../fixtures/net/corpus/index.json)) is the test of this section:
the C# port must reproduce its hashes tick by tick (ADR-0011 §6). Reference implementation:
[`tools/duel-audit/net-corpus.ts`](../tools/duel-audit/net-corpus.ts) (`stateHash`, `raceSnapshot`).

**Hash.** FNV-1a 64 (offset basis `0xcbf29ce484222325`, prime `0x100000001b3`) over the byte encoding below, written as
16 lowercase hex characters. Each value is a one-byte tag and a payload:

| Tag | Value | Payload |
| --- | --- | --- |
| 0 | null, or an absent optional field | none |
| 1 | number | IEEE 754 float64 bits, little-endian. Every NaN is the canonical `0x7ff8000000000000`; `-0` and ±Infinity keep their own bits |
| 2 / 3 | false / true | none |
| 4 | string | UTF-8 byte count (u32 little-endian), then the bytes |
| 5 | array | item count (u32 LE), then each item |
| 6 | object | key count (u32 LE), then each key (as a string) and value, keys sorted by UTF-16 code unit; keys whose value is `undefined` are left out |

**Order.** The race tick; the contact log (`count`; `lastImpact` and `lastScrape` as arrays of `[pairKey, time]`
sorted by key; `ghostPairs` as a sorted array of keys, or null); the number of cars (u32 LE, no tag); then, for each car
in seat order:

1. The 40 `RaceState` fields in this order: `tick`, `time`, `distance`, `speed`, `lap`, `lapTimes`, `lapStartedAt`,
   `thrustUntil`, `thrustReadyAt`, `hopReadyAt`, `hopCount`, `flightOrigin`, `flightStartedAt`, `position`, `elevation`,
   `verticalVelocity`, `movement`, `activeJump`, `velocity`, `heading`, `steeringRate`, `acceleration`, `desiredSpeed`,
   `slipAngle`, `lineError`, `drifting`, `driftCount`, `sandAmount`, `surface`, `supportSectionId`, `supportSurfaceId`,
   `intendedLandingSurfaceId`, `checkpoint`, `thrustCount`, `finished`, `finishTime`, `collisionCount`, `recoveryCount`,
   `recoveringUntil`, `recoveryWaiting` (`position` and `velocity` are objects, `lapTimes` an array).
2. The car checkpoint fields (`RacerCheckpoint`, `CHECKPOINT_VERSION` 1): `queuedThrust`, `queuedHop`, `lastSafeDistance`,
   `stuckTicks`, `lastCollisionTick`, `collisionNearbyUntil`, `progressAnchor`, `invalidFlight`, `lastRecoveryDistance`
   (null while no recovery has happened), `gridPending`.
3. `lapIncidents.barrierContacts`, `lapIncidents.carContacts`, `lapIncidents.recoveries`.

A new `RaceState` field fails the corpus test until it is added here, to the reference list, and `stateHash` is bumped.

**Snapshot (`checkpoint.state`).** `{ tick, contacts: { count, lastImpact, lastScrape, ghostPairs }, cars: RacerCheckpoint[] }`
as JSON, with `-0`, `Infinity`, `-Infinity` and `NaN` written as those strings. It is for resync and first-divergence
reports; the hash is the authority.

**Corpus.** 46 one-file races (gzipped JSON): every registered circuit at 1, 2, 4 and 6 seats, 3 and 5 seats on Newport
Island and Golden Gate, one 2-lap race and one line cut through a barrier. Each file holds the versions, drawn lines,
presses (`{ tick, seat, ability }`, applied before step `tick`), the hash before the first step and after every step,
and a snapshot every 300 ticks. `index.json` lists them with their coverage counts. Re-record after any rules,
compiler, contact, checkpoint or track version change (ADR-0011 consequences).

## 9. Fixtures

`fixtures/net/protocol/valid/*.json` holds one example of each message; `invalid/*.json` holds messages the server must
reject, each with the expected reason; `press-cases.json` holds press-timing cases (server tick, last sequence,
waiting presses, the press, the expected outcome and effective tick). The Vitest suite validates every fixture against
the field tables above, checks that JSON round-trips them unchanged, and runs the press cases through a small
reference judge that implements section 6.

## 10. Not in v1

Spectators, Radio voice, Grand Prix series, rematch votes and the lobby's circuit changes (the native client adds them
in later versions), binary encoding, and any change to the web protocol or the Render service.
