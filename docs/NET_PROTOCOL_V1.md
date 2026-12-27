# Native room protocol, version 2 (Unity stack)

Status: **draft contract, review findings closed** (NET-01.2.5, 2026-12-12; owner Q36 A, no further check). The last review is
[NET-01.2.4](reviews/2026-12-12-codex-net-01-2-4.md). The timing values stay unqualified until NET-03.4 (section 6). Decision: [ADR-0011](adr/0011-unity-netcode-inputs-plus-checkpoints-bake-off-net-vs-photon.md).
Plans: [NET-01](plans/archive/net-01-contracts.md#tasks) (version 1), [NET-03.1](plans/pending/net-03-1-prototype-server.md) (version 2). Fixtures: section 9.

**Version 2 (NET-03.1.1, 2026-12-23, Q208 A, Q219 A).** Version 1 was never released, and the file keeps its name so that links hold. Version 2 changes the form of two fields, not the press, checksum or reconnect rules:

- `checkpoint.state` is the base64 text of the compact checkpoint instead of a JSON snapshot (section 8).
- Drawn lines (`line.samples`, `start.lines[].samples`) are one base64 text of exact float64 numbers instead of a JSON array (section 5.1).

It also writes down what version 1 took for granted: the seats of a race are numbered from 0 without gaps (section 5, `start`).
NET-03.1.2 (2026-12-23) added what the room needed and the text left open: section 5.2, `finish`, and where `line`, `leave` and `finish` fall in a tick boundary. No field changed.
NET-03.1.3 (2026-12-23) added section 5.3 and says what a `pong` between two boundaries means. No field changed.

The TypeScript reference server and client (`tools/duel-audit/net-trace.ts`) still build version 1's JSON forms, and `fixtures/net/protocol/` stays as their fixture set. Everything a
.NET or Unity program sends or reads is version 2. Sizes: [benchmark](benchmarks/2026-12-23-net-03-1-1-sizes.md).
The [reference manifest](../fixtures/reference/manifest.json) lists those version 1 fixtures, so its `net.v` stays 1.

This is the wire contract between the native (Unity) client and its room server. It is **not** the live web protocol:
the Babylon client keeps Colyseus protocol 13 (`src/duels/protocol.ts`) until cutover, and nothing here changes it.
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

- One WebSocket per device, UTF-8 JSON text frames; compact checkpoints and drawn lines travel inside them as base64 text. Binary frames would need a new protocol version.
- A **connection** is one WebSocket. Messages are ordered within a connection and direction, never across connections:
  after a reconnect, anything still arriving on the old connection belongs to it alone and is ignored by both sides
  (section 7.2).
- Every message is one JSON object with three envelope fields, then its own fields:

| Field | Type | Meaning |
| --- | --- | --- |
| `ns` | `"rr-native"` | Namespace. Anything else is rejected with `namespace`. The web protocol has no `ns`. |
| `v` | integer | Protocol version, `2` here. A mismatch is rejected with `version-mismatch`. |
| `t` | string | Message type (sections 4 and 5). Unknown types are rejected with `bad-message`. |

- Numbers are JSON numbers. Ticks, rounds, seats and sequences are non-negative integers (only `pong.tick` may be negative, during the countdown). Positions are metres,
  sample times milliseconds. Unknown extra fields are ignored (forward compatible within one version).
- Base64 is the standard alphabet (`+`, `/`) with `=` padding where the length needs it, and no line breaks. The length is checked before anything is decoded.

## 3. Version gate

`join` carries the full version set and the server compares every field **exactly** (as the web room does today,
`server/duel-room.ts` `compatible()`). Any difference answers `reject` with `version-mismatch` and the server's set,
so the client can say which side needs updating.

| Field | Source of truth (TypeScript reference) | Value on 2026-12-23 |
| --- | --- | --- |
| `protocol` | this document. A new compact checkpoint layout (`CompactCheckpoint.Version`) also needs a new protocol version | 2 |
| `rules` | `RULES.version` (`src/core/rules.ts`) | 22 |
| `compiler` | `COMPILER_VERSION` (`src/core/route.ts`) | 21 |
| `contact` | `CONTACT_RULES.version` (`src/core/vehicle-contact.ts`) | 3 |
| `track` | `{ id, version }` of the circuit (`src/content/circuits.ts`) | e.g. `coastal-launch` 8 |
| `stateHash` | section 8 | 1 |

## 4. Client to server

| `t` | Fields | Notes |
| --- | --- | --- |
| `join` | `versions`, `room` (code, or `null` to create), `name`, `paint`, optional `circuit`, `laps`, `seats` (create only), optional `seatId` + `seatKey` (reconnect) | Answered by `welcome` or `reject`. A reconnect is answered by the bootstrap in section 7.2 and keeps the seat and its cooldowns. A wrong `seatId` or `seatKey` gets `not-your-seat`; a new player gets `room-full` once the race has started. |
| `line` | `round`, `seat`, `samples` | `samples` is the drawn line (section 5.1), exactly as drawn (counted lap only, as in `DrawingPacket` today). A text that is not a line gets `bad-message`; a line that breaks the live room's bounds or that the shared compiler refuses gets `bad-line`, and the seat may resend. `round` is the round being drawn for, so 1 while `welcome.round` is 0; any other, or a line after `start`, gets `bad-line`. A newer line replaces the older one, accepted or not. |
| `press` | `round`, `seat`, `tick`, `ability` (`"hop"` or `"thrust"`), `sequence` | `tick` is the tick at which the client applied the press locally (before that step, section 1.1). `sequence` starts at 1 each round and increases by 1 per press of that seat; after a reconnect it continues from `welcome.lastSequence + 1`. Section 6 says how the server judges it. |
| `ping` | `id`, `clientMs` | Clock sample (section 6.1). `clientMs` is the client's monotonic clock in milliseconds, echoed back. Not answered before `start`: there is no race clock yet. |
| `resync` | `round`, `tick` | Sent when a settled checksum disagrees (section 7), a relay is older than the history kept or than the last adopted checkpoint, or a checkpoint fails verification (section 7.1). Answered by a `checkpoint` with `reason` `"resync"`. |
| `leave` | — | Releases the seat (section 5.2 before the start). During a race the car drives on without presses, because every phone simulates it, and its result counts; the seat cannot be taken again. |

`seat` in `line` and `press` must equal the seat the session was given; otherwise `reject` `not-your-seat` (the
message is ignored, the connection stays).

## 5. Server to client

| `t` | Fields | Notes |
| --- | --- | --- |
| `welcome` | `seat`, `seatId`, `seatKey`, `room`, `host` (seat), `round` (current round, 0 before the first), `lastSequence` (this seat's in that round, 0 if none), `versions` | `seatKey` is a reconnect secret for this seat only; never log it. A second `welcome` on the same connection, just before `start`, replaces the first (section 5.2). |
| `reject` | `reason`, optional `server` (version set), optional `detail` | Reasons: `namespace`, `version-mismatch`, `room-full`, `room-not-found`, `invite-expired`, `bad-message`, `bad-line`, `not-your-seat`. |
| `start` | `round`, `circuit`, `laps`, `countdownTicks`, `gridRotation`, `timing`, `lines` (`{ seat, samples }[]`) | Every racing seat's line, once each in seat order, seats 0 to n - 1 without gaps (as `acks` needs), with `samples` as uploaded (section 5.1: who receives them); each device compiles them with the same compiler version, so routes are identical. `timing` is `{ lateTicks, earlyTicks, checksumEvery, checkpointEvery, marginTicks }` (section 6), non-negative integers with `lateTicks`, `earlyTicks`, `checksumEvery`, `checkpointEvery` at least 1 and `marginTicks < earlyTicks`; a `start` that breaks this is malformed. Also re-sent in a reconnect bootstrap. |
| `pong` | `id`, `clientMs`, `tick`, `fraction` | Answer to `ping`, sent at once: `tick` + `fraction` is the race clock when the `ping` arrived. That clock is `S` at the boundary that simulates tick `S` (negative during the countdown, 0 at its end) and rises evenly to `S + 1` at the next one; `fraction` is 0 to below 1. |
| `relay` | `round`, `seat`, `ability`, `sequence`, `tick` | Sent to **every** seat, the presser included, once the server has accepted a press. `tick` is the effective tick (section 6), which may differ from the stamped tick. |
| `press-result` | `round`, `sequence`, `ability`, `outcome`, `tick` | To the presser only. Decided on receipt (the press never reaches a step and the client cancels it, section 6.2): `too-late`, `too-early`, `duplicate`, `not-racing`; `tick` is then the server's next tick at receipt, never an instruction to fire. Decided at the effective step, after the `relay`: `fired`, `recharging`, `unavailable`; `tick` is the effective tick. |
| `checksum` | `round`, `tick`, `hash` | Hash (section 8) of `H[tick]`, for every tick that is a multiple of `checksumEvery`. |
| `checkpoint` | `round`, `reason` (`"scheduled"`, `"resync"` or `"bootstrap"`), `tick`, `hash`, `state`, `acks` (`{ seat, sequence }[]`), `pending` (`{ seat, ability, sequence, tick }[]`) | `state` is `H[tick]` as compact checkpoint text (section 8). `acks` is every seat's last judged sequence, one entry per seat; `pending` lists the accepted presses with effective tick `>= tick`, in application order (tick, then section 6.2 order), each with `sequence <=` its seat's ack and at most one per seat and ability. `reason` says why it was sent: every `checkpointEvery` ticks, in reply to `resync`, or as a reconnect bootstrap. The client verifies it before use (section 7.1). |
| `finish` | `round`, `tick`, `standings` (`{ seat, rank, finishMs, progressCm }[]`) | Results decided by the server; `finishMs` is `null` for a car that did not finish. Ties share a rank. In order of rank; `finishMs` is the finish time and `progressCm` the course progress, each rounded to the nearest whole number as in the live room. Sent once, after the last tick's `checksum` and `checkpoint`. The server may end a race at a time limit (the prototype: 120 s per lap). |

### 5.1 Drawn lines

**Form.** `samples` is the base64 text of the line's samples in order. Each sample is three little-endian IEEE 754 float64 numbers: `x` and `z` in metres, then the time in
milliseconds. That is 24 bytes, so exactly 32 characters per sample and never any padding. The values are the drawn ones, **never rounded**: rounding can change the pace. The
server relays the uploaded text unchanged. Height, section and course position are not sent; the compiler finds them again (checked in TypeScript and in C#: all 46 `corpus-u2` races keep every hash).

**Checks, in this order.** Text of at most 16,384 samples (524,288 characters, the live room's limit), before decoding; a length that is a multiple of 32 and not zero; the base64
alphabet; every number finite. A failure is `bad-message`. The live room's bounds on values (`readStroke` in `server/duel-room.ts`: at least 4 samples, positions within 1,500 m, times from 0 to 3,600,000 ms that
never go back, and a path of at most six circuit lengths) and the compiler decide `bad-line`.

**Who receives them.** Opponents receive each other's complete timed lines, because every phone simulates every car. They receive them **only in `start`**: when the race begins, or
on a rejoin that `seatId` and `seatKey` authorize (section 7.2). While players draw, the server tells the others at most that a line is ready, as the web game does, and it never sends a
line to someone who has no seat in that race. Lines, like seat keys, stay out of logs and measurements.

Reference: [`net-lines.ts`](../tools/duel-audit/net-lines.ts) and [`DrawnLine.cs`](../dotnet/RoadsterRace.Room/DrawnLine.cs).

### 5.2 Before the start

There is no start message from a player. **The race starts by itself once every seat the room waits for is taken and has an accepted line.** At first the room waits for all its seats.

- **A player leaves, or stays disconnected for 30 seconds** (as in the live room): the room stops waiting for that player, but never starts with fewer than two. Until the start, a new player
  may take the free seat, always the lowest free number, and the room then waits for that seat again. A seat nobody has taken yet is still waited for.
- **After a rejoin before the start** (`welcome.round` 0) the client sends its line again. Lines are not acknowledged, so it cannot know whether the last one arrived or was refused.
- **Seat numbers stay fixed while players draw**, so a `line` under way never carries a wrong number. If there is a gap at the start, the seats close up in order: every player gets a second
  `welcome`, with the same `seatId` and `seatKey` and the new `seat` and `host`, directly followed by `start`. **A client always uses the seat of its newest `welcome`.**
- **The host** is the first player. When the host leaves, the role passes to the lowest seat. It has no powers in this version.

Owner Q226 A, 2026-12-23, for the prototype. NET-04.1 designs the real lobby.

### 5.3 Connections and limits

What the prototype server does outside a room. The numbers are [`ServerOptions`](../dotnet/RoadsterRace.Server/ServerOptions.cs), which also gives the reasons; they are not part of the protocol, and NET-03.4 or the hosting choice may change them.

- **Refused before the WebSocket opens,** by HTTP status: 400 for a request that is not a WebSocket; 403 for any request with an `Origin` header, which only browsers need, so a client library that adds one must not; 429 after too many
  wrong guesses (below); 503 above 200 connections.
- **A `reject` never closes the connection.** After a refused `join` the client may send another one on the same connection. Once it has a seat, or is waiting for the answer, another `join` gets `bad-message`.
- **Before a seat:** `line` and `press` get `not-your-seat`; `ping`, `resync` and `leave` get no answer. A connection without a seat closes after 30 to 60 seconds. Creating a room when the server has no space for one gets `room-full`.
- **Wrong room codes and seat keys:** ten in a minute from one address, as in the live server. Its connections are then closed at the next `join`, and new ones are refused with HTTP status 429 until the minute has passed.
- **Too much from a client** closes the connection: a message above 768 KiB (close code 1009, the live server's limit), more than 60 messages in a second (1008), or more than 1.5 MiB that its room has not taken yet (1008). The seat is kept, and the client may rejoin as after a lost network.
- **A client that reads too slowly** is disconnected once 64 KiB wait for it, and may rejoin the same way. The one `start` of a connection does not count: it can be 3.1 MB in a legal race. At the 2,000 bytes per second of Q220 A, 64 KiB is about 30 seconds of racing.
- **A room closes** when every player has left, after 30 seconds with nobody connected (so that all players can lose the network together), 60 seconds after `finish`, or 15 minutes after it opened without a start. If the server
  itself fails in a room, only that room closes (1011).
- **After a stall** the server catches up at most 250 ms, as the live server does. What is older is dropped, so the race clock pauses for that time and the clients' next `pong`s show it.

## 6. Press timing

Let `S` be the server's next tick to simulate when a `press` arrives (an accepted press at `S` acts in step `S`); during
the countdown `S` is 0. The server checks, in order:

1. `round` is the current round, which has started (`start` sent; the countdown counts) and not finished; otherwise
   `not-racing`. A client leads the server (section 6.1), so a press for tick 0 can arrive before the countdown ends.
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
Hop lane, stale delivery and a client clock running ahead. `marginTicks` must stay strictly below `earlyTicks`: a press
stamped `marginTicks` ahead must still be legal when it arrives a tick sooner than the clock sample implied.

**Server tick boundary.** At each boundary the server handles everything that arrived since the last one in this order:

1. `join`s: a reconnect fences the seat's old connection (section 7.2);
2. it drops every message from a fenced connection;
3. it judges the batch's presses, seat by seat (each connection's own order kept), and relays the accepted ones;
4. it sends each reconnect's bootstrap (section 7.2);
5. it answers `ping` and `resync` and handles `line`, `leave` and lost connections (only a `ping` that arrived before its connection had `start` waits for this step; later ones are answered at once); a `resync` reply is a checkpoint at this boundary. Nothing counts after a `leave` on the same connection;
6. once racing, it applies the presses due at this tick in section 6.2 order, steps, answers `fired`/`recharging`/`unavailable`,
   and sends the `checksum` and scheduled `checkpoint` for the new tick, then `finish` if the race is over. Before the race, it checks the start (section 5.2) here instead; the boundary after
   `start` is the first of the countdown. After the race it still does steps 1 to 5.

Judging the whole batch before building any checkpoint, and applying in one shared order, makes the result independent of
which connection's packet the server read first (trace [`15`](../fixtures/net/protocol/traces/15-reversed-arrival-simultaneous-abilities.json)).

### 6.1 Client clock and lead

The pressing client applies its own press at once (no input delay: the response objective is one rendered frame,
Q-NET-7) and the server should then apply it at the same tick. So the client simulates ahead of the server by the
upstream delay plus a margin:

- On each connection it sends a `ping` every 6 ticks until three `pong`s have arrived on that connection, then about
  every 30 ticks, and keeps the last eight samples, measured on its own monotonic clock. A new round's first pings go
  out with the countdown; a reconnect's with its `join`.
- **Startup.** It simulates nothing, and so presses nothing, before it holds the race state (`start` at tick 0, or a
  verified bootstrap) and three pongs from its current connection. It needs no knowledge of the server's time beyond
  its pongs: the target below crosses 0 about `upstream + marginTicks` ticks before the countdown ends, and the client
  starts stepping then, so its tick 0 press reaches the server in time for step 0 whatever the up/down split
  (trace [`16`](../fixtures/net/protocol/traces/16-first-press-asymmetric-delays.json)).
- Its **target tick** at client time `now` is `tick + fraction + (now - clientMs) / dt + marginTicks`, rounded down,
  from the sample with the smallest round trip. That is the server's tick when the ping arrived plus the time since
  the ping left: server tick + upstream delay + margin, whatever the up/down split. A press stamped then reaches the
  server about `marginTicks - 1` ticks before its stamped tick, so `E` equals the stamped tick unless jitter exceeds the
  margin; a press delayed more is retimed later and the client reconciles (section 6.2).
- **Pacing**, independent of the render rate: whenever it runs (any frame rate, uneven frames), it steps until its tick
  equals the target, at most twice the client time elapsed since the last time (a carried fractional credit keeps 30,
  60 and 120 Hz identical), and all at once when more than 30 ticks behind. At or ahead of the target it does not step:
  real time catches up. It never steps past the target.
- **Corrections.** On `too-early` or `too-late`, and when a `relay` places an own press later than its stamp, it sends a
  fresh `ping` and drops older samples once the answer arrives, so a clock that jumped (an app resume) or an upstream
  delay that grew re-estimates instead of waiting for the eight samples to age out. A re-estimate never stops a live
  client. Traces [`06-clock-ahead`](../fixtures/net/protocol/traces/06-clock-ahead.json) and
  [`20-clock-discontinuities`](../fixtures/net/protocol/traces/20-clock-discontinuities.json).
- The target estimates the upstream delay of its best sample; it is exact for stable delays and lags a changing one
  until a newer sample wins. The ping intervals, the three samples, the eight kept, the 30-tick snap and the double-speed
  catch-up are draft values like `start.timing`, unqualified until NET-03.4.

Retiming is a real game effect, not only a correction to hide: on Launchsite a Hop pressed at tick 463, three ticks
before the end of its 431–466 takeoff window, reaches the server seven ticks late and fires at 469; every device then
agrees that the car misses the lane ([`08-hop-lane-retimed-late`](../fixtures/net/protocol/traces/08-hop-lane-retimed-late.json),
against [`07-hop-lane-on-time`](../fixtures/net/protocol/traces/07-hop-lane-on-time.json)). The bake-off reports how
often that happens with the chosen margin.

### 6.2 Press lifecycle on the client

Each own press is keyed by round, seat and sequence and is **pending** until its first answer:

| Answer | Client action |
| --- | --- |
| `relay` for the pending sequence | Replace the speculative press at the tick `t` where it sits (its stamped tick, or a checkpoint's tick after section 7.1 moved it) with an authoritative one at `E`. If `E != t`, rewind to `min(t, E)` and replay. The press is now **settled (accepted)**. |
| `press-result` `too-late`, `too-early`, `duplicate` or `not-racing` for the pending sequence | Remove the speculative press, rewind to `t` and replay without it (its cooldown goes with it). **Settled (rejected).** |
| Any answer for a sequence already settled, and `fired`, `recharging`, `unavailable` | Ignored for the input history: the replayed step decides the same outcome. A `duplicate` therefore never cancels an accepted press. |
| `relay` for a rival | Add it at `E`; if already simulated past `E`, rewind to `E` and replay; if `E` is older than the history kept (at least `lateTicks` plus the round trip), send `resync`. |

Several presses on the same tick (Hop and Thrust, or several seats) apply in seat order, then `hop` before `thrust`, on
the server and on every client; their relays may arrive in any order. No rewind ever goes below the client's last
adopted checkpoint (section 7.1); a relay that would need one asks for `resync` instead. Traces [`03-rejected-hop`](../fixtures/net/protocol/traces/03-rejected-hop.json) and
[`04-simultaneous-abilities`](../fixtures/net/protocol/traces/04-simultaneous-abilities.json).

## 7. Checksums, checkpoints and resync

- **Settled comparison.** The server's hash of `H[k]` covers only presses it had received, while the client's history
  also holds its own speculative presses. A client therefore compares a `checksum` for tick `k` only once it has
  simulated tick `k` and every own press stamped at or before `k` is settled; until then it holds the checksum. That is
  sufficient on one ordered connection: a press that can change `H[k]` has `E < k`, so the server accepted it before
  stepping `k - 1` and its relay precedes the checksum (waiting for presses at `k` too is conservative). Rewinds and
  replays caused by relays and rejections are ordinary **reconciliation**; they are never counted or implemented as a
  resync.
- **Mismatch.** A settled checksum that differs means drift. The client sends `resync` (one at a time: no other until a
  checkpoint with `reason` `"resync"` arrives) and keeps running; the server answers with a checkpoint at its next
  boundary, `B`.
- **Every checkpoint is reconciled the same way**, whatever its `reason`, once verified (section 7.1). The client
  compares it with its **settled** `H[B]`: its own history replayed without any unsettled own press. When the
  checkpoint arrives, every press the server judged before `B` is already settled on that connection (its relay or
  rejection came first), and every unjudged one can only take effect at `B` or later, so this is exactly the state the
  server simulated. Equal hashes: nothing to correct. Different: the client classifies the difference and adopts the
  checkpoint. A scheduled checkpoint that arrives while a request is outstanding is therefore one more comparison, not
  the reply: the request stays open until its own reply, which then compares equal, so one drift counts once
  (traces [`09`](../fixtures/net/protocol/traces/09-settled-correction-excludes-speculation.json) and
  [`10`](../fixtures/net/protocol/traces/10-scheduled-checkpoint-during-correction.json)).
  - **Exact fields** (any difference is a **full resync**): race tick, contact count and ghost pairs; per car `tick`,
    `lap`, the number of `lapTimes`, `thrustUntil`, `thrustReadyAt`, `hopReadyAt`, `hopCount`, `flightOrigin`,
    `movement`, `activeJump`, `supportSectionId`, `checkpoint`, `thrustCount`, `finished`, whether `finishTime` is
    null, `collisionCount`, `recoveryCount`, `recoveryWaiting`, `queuedThrust`, `queuedHop`, `invalidFlight`,
    `gridPending`, whether `lastRecoveryDistance` is null and the three `lapIncidents` counts.
  - **Other fields** (position, speed, heading, times and the rest) may differ numerically. If every exact field
    matches and every car's position (x, z, elevation) is within **1 cm**, it is a **numeric correction**: the
    Q-NET-4 float rule allows these, and the bake-off reports their size at p99. Otherwise it is a **full resync**.
    Only full resyncs count against Q-NET-7's zero per 100 races (owner confirmation 2026-12-12).
  - Adopting (section 7.1) blends the visible car over a few frames.
  - **Settled state unavailable.** The replay to `B` stops as soon as a step does not advance the tick: every car of
    the client's race finished before `B`, so its race cannot reach the boundary. There is then no settled `H[B]`; the
    client counts a **full resync** (its race tick already differs, an exact field) and adopts the verified checkpoint.
    This applies to scheduled checkpoints and resync replies alike; a receiver must never wait for a finished race to
    reach `B` (traces [`24`](../fixtures/net/protocol/traces/24-early-finish-scheduled-checkpoint.json) and
    [`25`](../fixtures/net/protocol/traces/25-early-finish-resync-reply.json); NET-01.2.5, OI-9).
- The **corpus hash stays exact**: the C# port must reproduce every recorded hash bit for bit (ADR-0011 §6). Only the
  online drift policy above has a tolerance.

Reference: `classifyDrift`, `verifyCheckpoint`, `clientTarget` and `paceSteps` in [`tools/duel-audit/net-trace.ts`](../tools/duel-audit/net-trace.ts).

### 7.1 Adopting a checkpoint

**Verify first, then mutate.** Before anything live changes, the client checks, and discards the checkpoint and sends
`resync` again (once per outstanding request) if any check fails:

1. Envelope and fields (sections 2 and 5), `round` the current round, `reason` known, `tick` not below its floor (an
   older one is stale and ignored), `state` at most 8,192 characters of base64.
2. State header: the compact checkpoint's mark and layout version (1), one car per seat of the room, and the same state
   hash as `hash`.
3. Cursors and pending: exactly one ack per seat; every pending entry at `tick` or later, with `sequence` from 1 to its
   seat's ack, at most one per seat and ability, in application order.
4. Integrity: the state restored into **scratch** race state. `CompactCheckpoint.Restore` checks the circuit, laps, checksum,
   length and state hash before it changes that race; then its race tick equals `tick`, and no car holds a queued press
   (presses at `tick` or later are in `pending`).
5. Consistency with the connection (not for a bootstrap, which starts from nothing): no ack lower than an earlier
   checkpoint's or than a sequence already relayed or settled for that seat; every own unsettled press with
   `sequence <=` its ack, and every relayed press with `E >= tick`, appears in `pending` at the same tick **with the
   same ability**. The full command is compared: the hash excludes pending input, so nothing else catches a checkpoint
   that relabels a relayed Hop as Thrust (trace
   [`26`](../fixtures/net/protocol/traces/26-relayed-ability-mismatch.json); NET-01.2.5).

**Adopt.** Restore `H[tick]` from the verified state; drop authoritative presses at `tick` or later and add those in
`pending`; move each own unsettled press stamped before `tick` to `tick` (it was not judged before the boundary, so it
cannot take effect earlier); discard the history before `tick`, which becomes the **floor** no rewind goes below; drop
held checksums older than `tick`; replay to the current tick. A corrupted bootstrap therefore never becomes live state:
trace [`17-corrupted-bootstrap`](../fixtures/net/protocol/traces/17-corrupted-bootstrap.json) and the `invalid/checkpoint-*`
fixtures.

### 7.2 Reconnect

A dropped connection never pauses the room. Presses made while disconnected are not sent. To rejoin, the client
sends `join` with `seatId` and `seatKey`. The server then:

1. Fences the old connection at the boundary where the `join` arrives, before judging anything else in that batch: it
   closes it and ignores anything still arriving on it, presses included. Only one connection per seat. Each connection
   keeps its own order, so a packet delayed on the old socket can neither hold up the `join` nor act after it
   (trace [`11`](../fixtures/net/protocol/traces/11-old-socket-press-fenced.json)). If several `join`s for one seat
   arrive at the same boundary, the last one gets the seat; the others are fenced and closed too, without an answer.
2. Sends, in this order and built at that one tick boundary (section 6, step 4: after judging every press received,
   before applying those due at that tick): `welcome` with `round` and `lastSequence`, the current round's `start`
   (lines, laps, grid rotation and timing), and a `checkpoint` with `reason` `"bootstrap"` for that tick, whose
   `pending` holds every accepted press not yet applied, including one due at that very tick and one accepted in the
   same batch (traces [`13`](../fixtures/net/protocol/traces/13-join-and-rival-press-same-boundary.json),
   [`14`](../fixtures/net/protocol/traces/14-press-due-at-join-boundary.json)). Presses accepted in that batch are
   not relayed to the new connection: they are in `pending`. Every relay and checksum after it on the new connection
   is for later presses and ticks.

A rejoin before the start gets only the `welcome`. One after the end gets the same three messages, then `finish`.

The client is in an explicit **bootstrap** state from `join` until it has `welcome`, `start`, a verified checkpoint and
three pongs on the new connection; nothing it receives on the old connection counts, a bootstrap at tick 0 is handled
like any other (trace [`18`](../fixtures/net/protocol/traces/18-reconnect-at-tick-zero.json)), and a bad one is discarded
and asked for again. It discards its unsettled presses (each was either accepted, and is in the snapshot or in
`pending`, or was lost or fenced), sends **no press** until the bootstrap is complete, then continues sequences from
`lastSequence + 1`: the server judged nothing of this seat after `welcome`, so the next press can never be a duplicate
(trace [`12`](../fixtures/net/protocol/traces/12-rejoin-sequence-continuity.json)). A sequence sent on the old
connection but never judged may be used again: the old connection is fenced. Presses the player makes while not
bootstrapped are not sent. Trace [`05-reconnect-across-queued-press`](../fixtures/net/protocol/traces/05-reconnect-across-queued-press.json):
a Hop received at tick 299 for 304 loses its relay with the connection; the bootstrap at 303 carries it as pending and
the rejoined client fires it at 304. Traces 19, 22 and 23 repeat drops, drop during a correction and deliver old-connection
packets late in both directions.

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

**State (`checkpoint.state`, version 2).** The base64 text of the compact checkpoint, layout version 1: every field above, exactly, plus each car's CPU pace limit
([layout](../dotnet/README.md#compact-checkpoint-net-024), `CompactCheckpoint` in C#). The hash is the authority. The largest scheduled checkpoint measured in six-car, six-lap
races with presses is 1,714 bytes ([benchmark](benchmarks/2026-12-23-net-03-1-1-sizes.md)); a built worst case is 2,159 bytes. A receiver accepts up to 8,192 characters.

**JSON snapshot.** `{ tick, contacts: { count, lastImpact, lastScrape, ghostPairs }, cars: RacerCheckpoint[] }`, with `-0`, `Infinity`, `-Infinity` and `NaN` written as those
strings. It was version 1's `state`. It remains the form of the corpus files, the recorded server traces and first-divergence reports.

**Corpus.** 46 one-file races (gzipped JSON): every registered circuit at 1, 2, 4 and 6 seats, 3 and 5 seats on Newport
Island and Golden Gate, one 2-lap race and one line cut through a barrier. Each file holds the versions, drawn lines,
presses (`{ tick, seat, ability }`, applied before step `tick`), the hash before the first step and after every step,
and a snapshot every 300 ticks. `index.json` lists them with their coverage counts. Re-record after any rules,
compiler, contact, checkpoint or track version change (ADR-0011 consequences).

## 9. Fixtures

**Version 2** ([`fixtures/net/server/`](../fixtures/net/server/README.md), NET-03.1.1): valid and invalid message examples, and the 26 traces below as the server sees them, message by message, recorded under
the shared math. [`net-messages.ts`](../tools/duel-audit/net-messages.ts) holds the field checks, [`net-server.test.ts`](../tests/unit/net-server.test.ts) and
[`net-trace.test.ts`](../tests/unit/net-trace.test.ts) use them, and `ProtocolExampleTests` (C#) restores the checkpoint examples. [`RoadsterRace.Room.Tests`](../dotnet/RoadsterRace.Room.Tests) (C#, NET-03.1.2) holds the .NET room to the press cases, the 26 traces and
the 46 races.

**Version 1** ([`fixtures/net/protocol/`](../fixtures/net/protocol/)), the TypeScript reference; the press cases and traces apply to version 2 as they are:

- `fixtures/net/protocol/valid/*.json`: one example of each message. `valid/checkpoint.json` is the corpus snapshot of
  `capitan-yosemite-2p-1l` at tick 1800 (two cars and a contact entry; re-cut at 1800 for the 3 s ghost start, GAME-06) with its recorded hash and seat 0's
  Thrust pending at 1800.
- `invalid/*.json`: messages the receiver must reject, each with the expected reason and, for checkpoints and `start`,
  the failing check (`detail`). The server rejects client messages with `reject`; a `checkpoint` goes from server to
  client, so the **client** discards a bad one and sends `resync` (section 7.1). Checkpoint cases: empty or incomplete
  snapshot, a bad number, mismatched ticks, no `pending`, no `reason`, car checkpoint version 2, a queued Hop, empty or
  duplicate acks, a pending press beyond its seat's ack, two pending presses of one ability, and an altered state that
  keeps the original hash (caught only by the scratch restore). `start` with `marginTicks` equal to `earlyTicks`.
- `press-cases.json`: press-timing cases (server tick, last sequence, waiting presses, the press, the expected outcome
  and effective tick) for the section 6 judge.
- `traces/*.json`: message traces. Each names a corpus race, the ticks to play and each seat's client (upstream and
  downstream delay in ticks, scripted presses at client ticks, and optionally: a per-press delay, a window of upstream
  or downstream delay, one or more disconnects, a clock jump, a one-off float glitch, a corrupted n-th checkpoint, a
  resent press), and optionally the server's arrival order. It lists the server verdicts, server recoveries, client
  counters, server fencing counts and bootstrap contents it expects. `controls` switch off one rule (checksum
  deferral, rejection cancellation, bootstrap `pending`, settled comparison, per-connection order, the bootstrap
  input gate, the batch boundary, the shared application order, checkpoint verification, the startup lead, the stop
  of a settled replay at a finished race, the ability comparison) and state the failure that follows. Traces 09–23 are
  the round-2 regressions and their interactions. Traces 24–26 are the NET-01.2.5 regressions: an early client finish
  before a scheduled checkpoint (24) or a resync reply (25), one full resync each, whose control must fail fast rather
  than hang; and a live checkpoint relabelling a relayed Hop (26), rejected, whose control adopts it and diverges.

[`tests/unit/net-protocol.test.ts`](../tests/unit/net-protocol.test.ts) validates every fixture against the field
tables above (the checkpoint snapshot field by field, with the section 8 types), checks that JSON round-trips them
unchanged, runs the press cases through the reference judge, and decodes, restores and hashes the checkpoint, then
replays 60 ticks against the recording. [`tests/unit/net-trace.test.ts`](../tests/unit/net-trace.test.ts) plays each
trace through [`tools/duel-audit/net-trace.ts`](../tools/duel-audit/net-trace.ts): a reference server and one client per
seat running the real `LocalRace`, over one ordered channel per connection and direction. Every client must end on the
server's hash at every tick from its last adopted checkpoint, with no full resync (traces 24–25 state their one) and no rewind below that floor, apply
the same presses in the same order as the server (checked separately from the hash, which independent press flags can
hide), and keep sequences increasing per seat and continuous per connection. It is a specification check with exact
tick delays and no loss, not a latency or correction measurement; those belong to the NET-03.4 bake-off.

## 10. Not in version 2

Spectators, Radio voice, Grand Prix series, rematch votes and the lobby's circuit changes (the native client adds them
in later versions), binary frames, and any change to the web protocol or the Render service.
