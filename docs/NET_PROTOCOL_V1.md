# Native room protocol v1 (Unity stack)

Status: **draft, round 2** (NET-01.2.1, 2026-12-12, answering the [round-1 review](reviews/2026-12-12-codex-net-01-2.md); Codex re-review NET-01.2.2 pending). Decision: [ADR-0011](adr/0011-unity-netcode-inputs-plus-checkpoints-bake-off-net-vs-photon.md).
Plan: [NET-01](plans/pending/net-01-contracts.md#tasks). Fixtures: [`fixtures/net/protocol/`](../fixtures/net/protocol/),
checked by [`tests/unit/net-protocol.test.ts`](../tests/unit/net-protocol.test.ts).

This is the wire contract between the native (Unity) client and its room server. It is **not** the live web protocol:
the Babylon client keeps Colyseus protocol 12 (`src/duels/protocol.ts`) until cutover, and nothing here changes it.
The two use separate version namespaces, so neither client can join the other's rooms (Q-NET-2, no cross-play).

## 1. Model

Inputs plus checkpoints (ADR-0011): every device and the server run the same fixed-step simulation (60 Hz, rules
`RULES.dt`). Drawn lines upload before the race. During the race only ability presses travel; the server orders them,
relays them, sends periodic state hashes and checkpoints, and decides results. Each phone simulates every car a little
ahead of the server (section 6.1) and rewinds and replays when a press lands at a different tick than it had assumed.
The server never rewinds.

### 1.1 Tick numbering

One convention everywhere: in messages, in the corpus and in the rewind rule.

- `H[0]` is the state before the first step: race tick 0, the first tick after the countdown.
- `H[k+1] = step(H[k], presses[k])`, where `presses[k]` are the presses whose (effective) tick is `k`. A press "at tick
  `k`" is applied before step `k`, as `pressHop`/`pressThrust` queue for the next step in `src/core/local-race.ts`.
- "The state at tick `k`" is `H[k]`, after `k` steps. A `checksum` or `checkpoint` for tick `k` carries `H[k]`; a
  checkpoint's car state never holds a queued press: presses at tick `k` or later are in its `pending` list. Restoring
  tick `k` resumes with `presses[k]`, then step `k`.
- Corpus index `k` (hash string position `16k`, snapshot `tick`) is `H[k]`, so the first state a press at tick `k` can
  change is `H[k+1]`.

Example: a client applies a Hop at tick 239, so its `H[240]` already differs. The server receives it while about to
simulate tick 246 and relays effective tick 246. The client restores its `H[239]`, replays step 239 without the Hop and
applies it before step 246; its first affected state is now `H[247]`. The server's checksum for tick 240 (`H[240]`,
without the Hop) is compared only after that relay (section 7), so it matches. Trace
[`02-checksum-before-relay`](../fixtures/net/protocol/traces/02-checksum-before-relay.json) plays this exchange.

## 2. Transport and envelope

- One WebSocket per device, UTF-8 JSON text frames. A binary encoding may come later under a new protocol version.
- Every message is one JSON object with three envelope fields, then its own fields:

| Field | Type | Meaning |
| --- | --- | --- |
| `ns` | `"rr-native"` | Namespace. Anything else is rejected with `namespace`. The web protocol has no `ns`. |
| `v` | integer | Protocol version, `1` here. A mismatch is rejected with `version-mismatch`. |
| `t` | string | Message type (sections 4 and 5). Unknown types are rejected with `bad-message`. |

- Numbers are JSON numbers. Ticks, rounds, seats and sequences are non-negative integers (only `pong.tick` may be negative, during the countdown). Positions are metres,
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
| `join` | `versions`, `room` (code, or `null` to create), `name`, `paint`, optional `circuit`, `laps`, `seats` (create only), optional `seatId` + `seatKey` (reconnect) | Answered by `welcome` or `reject`. A reconnect is answered by the bootstrap in section 7.2 and keeps the seat and its cooldowns. |
| `line` | `round`, `seat`, `samples` | `samples` is `[x, z, ms][]` exactly as drawn (counted lap only, as in `DrawingPacket` today). The server compiles it with the shared compiler; an invalid line gets `reject` `bad-line` and the seat may resend. |
| `press` | `round`, `seat`, `tick`, `ability` (`"hop"` or `"thrust"`), `sequence` | `tick` is the tick at which the client applied the press locally (before that step, section 1.1). `sequence` starts at 1 each round and increases by 1 per press of that seat; after a reconnect it continues from `welcome.lastSequence + 1`. Section 6 says how the server judges it. |
| `ping` | `id`, `clientMs` | Clock sample (section 6.1). `clientMs` is the client's monotonic clock in milliseconds, echoed back. |
| `resync` | `round`, `tick` | Sent when a settled checksum disagrees (section 7) or a relay is older than the history kept. Answered by `checkpoint`. |
| `leave` | — | Releases the seat. |

`seat` in `line` and `press` must equal the seat the session was given; otherwise `reject` `not-your-seat` (the
message is ignored, the connection stays).

## 5. Server to client

| `t` | Fields | Notes |
| --- | --- | --- |
| `welcome` | `seat`, `seatId`, `seatKey`, `room`, `host` (seat), `round` (current round, 0 before the first), `lastSequence` (this seat's in that round, 0 if none), `versions` | `seatKey` is a reconnect secret for this seat only; never log it. |
| `reject` | `reason`, optional `server` (version set), optional `detail` | Reasons: `namespace`, `version-mismatch`, `room-full`, `room-not-found`, `invite-expired`, `bad-message`, `bad-line`, `not-your-seat`. |
| `start` | `round`, `circuit`, `laps`, `countdownTicks`, `gridRotation`, `timing`, `lines` (`{ seat, samples }[]`) | Every line, as uploaded; each device compiles them with the same compiler version, so routes are identical. `timing` is `{ lateTicks, earlyTicks, checksumEvery, checkpointEvery, marginTicks }` (section 6). Also re-sent in a reconnect bootstrap. |
| `pong` | `id`, `clientMs`, `tick`, `fraction` | Answer to `ping`, sent at once: `tick` is the server's next tick to simulate (negative during the countdown, 0 at its end), `fraction` the elapsed part of that tick, 0 to below 1. |
| `relay` | `round`, `seat`, `ability`, `sequence`, `tick` | Sent to **every** seat, the presser included, once the server has accepted a press. `tick` is the effective tick (section 6), which may differ from the stamped tick. |
| `press-result` | `round`, `sequence`, `ability`, `outcome`, `tick` | To the presser only. Decided on receipt (the press never reaches a step and the client cancels it, section 6.2): `too-late`, `too-early`, `duplicate`, `not-racing`; `tick` is then the server's next tick at receipt, never an instruction to fire. Decided at the effective step, after the `relay`: `fired`, `recharging`, `unavailable`; `tick` is the effective tick. |
| `checksum` | `round`, `tick`, `hash` | Hash (section 8) of `H[tick]`, for every tick that is a multiple of `checksumEvery`. |
| `checkpoint` | `round`, `tick`, `hash`, `state`, `acks` (`{ seat, sequence }[]`), `pending` (`{ seat, ability, sequence, tick }[]`) | `state` is `H[tick]` (section 8). `acks` is every seat's last judged sequence; `pending` lists the accepted presses with effective tick `>= tick` in server order (already relayed). Every `checkpointEvery` ticks, in reply to `resync`, and in a reconnect bootstrap. |
| `finish` | `round`, `tick`, `standings` (`{ seat, rank, finishMs, progressCm }[]`) | Results decided by the server; `finishMs` is `null` for a car that did not finish. Ties share a rank. |

## 6. Press timing

Let `S` be the server's next tick to simulate when a `press` arrives (an accepted press at `S` acts in step `S`). The
server checks, in order:

1. `round` is the current round and the room is racing; otherwise `not-racing`.
2. `sequence > lastSequence` for that seat in this round; otherwise `duplicate`. Presses are never reordered: a press
   that arrives after a higher sequence counts as a duplicate. A rejected press still advances `lastSequence`
   (as the web room does), so a client never reuses a sequence.
3. `tick >= S - lateTicks`; otherwise `too-late`.
4. `tick <= S + earlyTicks`; otherwise `too-early`. This bounds a client clock running ahead.
5. The same seat has no press of the same ability already waiting for a step; otherwise `duplicate`.

An accepted press takes effect at the **effective tick** `E = max(tick, S)`. The server queues it, relays it with
`E`, and answers `fired`, `recharging` or `unavailable` once step `E` applies the normal ability rules.

**Timing values are a draft.** `start.timing` carries them so the NET-03.4 bake-off (150 ± 40 ms round trip, 1 % loss,
also 50 and 250 ms) can tune them without a protocol version. The draft values are `lateTicks` 60 (1 s, the web room's
`ABILITY_WINDOW_TICKS`), `earlyTicks` 6, `checksumEvery` 30, `checkpointEvery` 300 and `marginTicks` 2. They are
**unqualified** until the bake-off measures retiming, corrections and the Q-NET-7 metrics with them, including a legal
Hop lane, stale delivery and a client clock running ahead. A client must keep its margin below `earlyTicks`.

### 6.1 Client clock and lead

The pressing client applies its own press at once (no input delay: the response objective is one rendered frame,
Q-NET-7) and the server should then apply it at the same tick. So the client simulates ahead of the server by the
upstream delay plus a margin:

- It sends `ping` during the countdown (at least three) and about every 30 ticks while racing, and keeps the last
  eight `pong` samples, measured on its own monotonic clock.
- Its **target tick** at client time `now` is `tick + fraction + (now - clientMs) / dt + marginTicks`, rounded down,
  from the sample with the smallest round trip. That is the server's tick when the ping arrived plus the time since
  the ping left: server tick + upstream delay + margin, whatever the up/down split. A press stamped then reaches the
  server about `marginTicks - 1` ticks before its stamped tick, so `E` equals the stamped tick unless jitter exceeds the
  margin; a press delayed more is retimed later and the client reconciles (section 6.2).
- Each rendered frame it steps toward the target: one step when on target, two when behind, every other frame when
  ahead (at most half speed), all at once when more than 30 ticks behind, and none when more than 30 ticks ahead.
- On `too-early` or `too-late` it sends a fresh `ping` and drops older samples once the answer arrives, so a clock that
  jumped (an app resume) re-estimates. Trace [`06-clock-ahead`](../fixtures/net/protocol/traces/06-clock-ahead.json).

Retiming is a real game effect, not only a correction to hide: on Launchsite a Hop pressed at tick 463, three ticks
before the end of its 431–466 takeoff window, reaches the server seven ticks late and fires at 469; every device then
agrees that the car misses the lane ([`08-hop-lane-retimed-late`](../fixtures/net/protocol/traces/08-hop-lane-retimed-late.json),
against [`07-hop-lane-on-time`](../fixtures/net/protocol/traces/07-hop-lane-on-time.json)). The bake-off reports how
often that happens with the chosen margin.

### 6.2 Press lifecycle on the client

Each own press is keyed by round, seat and sequence and is **pending** until its first answer:

| Answer | Client action |
| --- | --- |
| `relay` for the pending sequence | Replace the speculative press at its stamped tick `t` with an authoritative one at `E`. If `E != t`, rewind to `min(t, E)` and replay. The press is now **settled (accepted)**. |
| `press-result` `too-late`, `too-early`, `duplicate` or `not-racing` for the pending sequence | Remove the speculative press, rewind to `t` and replay without it (its cooldown goes with it). **Settled (rejected).** |
| Any answer for a sequence already settled, and `fired`, `recharging`, `unavailable` | Ignored for the input history: the replayed step decides the same outcome. A `duplicate` therefore never cancels an accepted press. |
| `relay` for a rival | Add it at `E`; if already simulated past `E`, rewind to `E` and replay; if `E` is older than the history kept (at least `lateTicks` plus the round trip), send `resync`. |

Several presses on the same tick (Hop and Thrust, or several seats) apply in seat order, then ability order; their
relays may arrive in any order. Traces [`03-rejected-hop`](../fixtures/net/protocol/traces/03-rejected-hop.json) and
[`04-simultaneous-abilities`](../fixtures/net/protocol/traces/04-simultaneous-abilities.json).

## 7. Checksums, checkpoints and resync

- **Settled comparison.** The server's hash of `H[k]` covers only presses it had received, while the client's history
  also holds its own speculative presses. A client therefore compares a `checksum` for tick `k` only once it has
  simulated tick `k` and every own press stamped at or before `k` is settled; until then it holds the checksum. That is
  sufficient on one ordered WebSocket: a press with `E <= k` was relayed before the server stepped `k`, so its relay
  precedes the checksum. Rewinds and replays caused by relays and rejections are ordinary **reconciliation**; they are
  never counted or implemented as a resync.
- **Mismatch.** A settled checksum that differs means drift. The client sends `resync` and keeps running; the server
  answers with a `checkpoint` for its next boundary. The client compares the checkpoint with its own `H[tick]`:
  - **Exact fields** (any difference is a **full resync**): race tick, contact count and ghost pairs; per car `tick`,
    `lap`, the number of `lapTimes`, `thrustUntil`, `thrustReadyAt`, `hopReadyAt`, `hopCount`, `flightOrigin`,
    `movement`, `activeJump`, `supportSectionId`, `checkpoint`, `thrustCount`, `finished`, whether `finishTime` is
    null, `collisionCount`, `recoveryCount`, `recoveryWaiting`, `queuedThrust`, `queuedHop`, `invalidFlight`,
    `gridPending`, whether `lastRecoveryDistance` is null and the three `lapIncidents` counts.
  - **Other fields** (position, speed, heading, times and the rest) may differ numerically. If every exact field
    matches and every car's position (x, z, elevation) is within **1 cm**, it is a **numeric correction**: the
    Q-NET-4 float rule allows these, and the bake-off reports their size at p99. Otherwise it is a **full resync**.
    Only full resyncs count against Q-NET-7's zero per 100 races (owner confirmation 2026-12-12).
  - Either way the client adopts the checkpoint (section 7.1) and blends the visible car over a few frames.
- **Scheduled checkpoints** every `checkpointEvery` ticks need no comparison of their own (the checksum for the same
  tick covers it); a client may use them to trim its history.
- The **corpus hash stays exact**: the C# port must reproduce every recorded hash bit for bit (ADR-0011 §6). Only the
  online drift policy above has a tolerance.

Reference: `classifyDrift` in [`tools/duel-audit/net-trace.ts`](../tools/duel-audit/net-trace.ts).

### 7.1 Adopting a checkpoint

Restore `H[tick]` from `state`; drop authoritative presses at `tick` or later and add those in `pending`; keep own
pending (unsettled) presses as speculation; replay to the current tick. A checkpoint whose `state` does not hash to its
`hash` is discarded and `resync` sent again.

### 7.2 Reconnect

A dropped connection never pauses the room. Presses made while disconnected are not sent. To rejoin, the client
sends `join` with `seatId` and `seatKey`. The server then:

1. Fences the old connection: it closes it and ignores anything still arriving on it. Only one connection per seat.
2. Sends, in this order and built at one tick boundary (after judging the presses received, before applying those due
   at that tick): `welcome` with `round` and `lastSequence`, the current round's `start` (lines, laps, grid rotation and
   timing), and a `checkpoint` for that tick, whose `pending` holds every accepted press not yet applied. Every relay
   and checksum after it on the new connection is for later presses and ticks.

The client discards its unsettled presses (each was either accepted, and is in the snapshot or in `pending`, or was
lost), continues sequences from `lastSequence + 1`, compiles the lines, adopts the checkpoint as in 7.1 with an empty
history, pings to set its target and resumes. Trace [`05-reconnect-across-queued-press`](../fixtures/net/protocol/traces/05-reconnect-across-queued-press.json):
a Hop received at tick 300 for 305 loses its relay with the connection; the bootstrap at 303 carries it as pending and
the rejoined client fires it at 305.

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

- `fixtures/net/protocol/valid/*.json`: one example of each message. `valid/checkpoint.json` is the corpus snapshot of
  `capitan-yosemite-2p-1l` at tick 2100 (two cars, one airborne, a contact entry) with its recorded hash and seat 0's
  Thrust pending at 2100.
- `invalid/*.json`: messages the server must reject, each with the expected reason, including checkpoints with an empty
  or incomplete snapshot, mismatched ticks or no `pending`.
- `press-cases.json`: press-timing cases (server tick, last sequence, waiting presses, the press, the expected outcome
  and effective tick) for the section 6 judge.
- `traces/*.json`: message traces. Each names a corpus race, the ticks to play and each seat's client (upstream and
  downstream delay in ticks, scripted presses at client ticks, optional per-press delay, disconnect or clock jump). It
  also lists the server verdicts, server recoveries and client counters it expects. `controls` switch off one rule
  (checksum deferral, rejection cancellation, bootstrap `pending`) and state the failure that follows.

[`tests/unit/net-protocol.test.ts`](../tests/unit/net-protocol.test.ts) validates every fixture against the field
tables above (the checkpoint snapshot field by field, with the section 8 types), checks that JSON round-trips them
unchanged, runs the press cases through the reference judge, and decodes, restores and hashes the checkpoint, then
replays 60 ticks against the recording. [`tests/unit/net-trace.test.ts`](../tests/unit/net-trace.test.ts) plays each
trace through [`tools/duel-audit/net-trace.ts`](../tools/duel-audit/net-trace.ts): a reference server and one client per
seat running the real `LocalRace`, over one ordered channel per direction. Every client must end on the server's hash
at every tick both hold, with no full resync. It is a specification check with exact tick delays and no loss, not a
latency or correction measurement; those belong to the NET-03.4 bake-off.

## 10. Not in v1

Spectators, Radio voice, Grand Prix series, rematch votes and the lobby's circuit changes (the native client adds them
in later versions), binary encoding, and any change to the web protocol or the Render service.
