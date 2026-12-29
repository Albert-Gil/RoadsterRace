# NET-03.1 · Prototype race server (candidate A)

Status: **approved by the owner 2026-12-22 ([Q208–Q211](#owner-decisions), all A).** Written in NET-03.0 (Q198 A, Q205 A). The Q209 A condition was met on 2026-12-23. **NET-03.1.1 ([evidence](#net-0311-evidence-2026-12-23)), NET-03.1.2 ([evidence](#net-0312-evidence-2026-12-23)), NET-03.1.3 and NET-03.1.4 ([evidence](#net-0313-and-net-0314-evidence-2026-12-23)) and NET-03.1.5 ([evidence](#net-0315-evidence-2026-12-25)) are done, the review NET-03.1.6 is filed, and its five findings are fixed in [NET-03.1.6.1 to .5](#review-fixes-net-03161-to-5) ([evidence](#net-0316-fixes-evidence-2026-12-27)).**
**Amended 2026-12-23 after the audit (Q219 A, Q220 A):** see the [amendment](#amendment-from-the-audit-aud-0114); the text below includes it.
Parent: [NET-03](native-unity-migration.md#net-03--prototypes-and-bake-off). Decision: [ADR-0011](../../adr/0011-unity-netcode-inputs-plus-checkpoints-bake-off-net-vs-photon.md).
Contract: [NET_PROTOCOL_V1](../../NET_PROTOCOL_V1.md).

## Goal and limits

A small .NET race room that runs the shared C# simulation, relays presses and decides results. It must be correct enough for the Unity client (NET-03.2) and the
bake-off (NET-03.4) to rely on it. It is a prototype, not the production server.

- **In:** rooms by code, 2–6 seats, one race on Newport Island, line upload, countdown, press relay, checksums, checkpoints, reconnect, results, headless bots, measurements.
- **Out:** the client's clock lead, rewind and smoothing (NET-03.2); packet loss tests (NET-03.4); Grand Prix, rematch, Speed Cup, Radio, CPU drivers and accounts (NET-04);
  hosting and deployment (Q210 A).
- **Unchanged:** the live web game, `src/**`, `server/**`, `render.yaml`, `Core/**`, rules, compiler, contact and track versions, and all existing fixtures.
- **"2–6 seats, one circuit"** limits live rooms. The room library also accepts one seat, any circuit, lap count and grid rotation through a test-only setup, which no network message can reach.
  The recorded races need it: ten have one car, they cover all ten circuits, and some start from a rotated grid.

## What exists

Read from the code on 2026-12-22.

| Area | Ready to use | Missing |
| --- | --- | --- |
| Simulation | `Core/**` compiles as a plain .NET library: track loading, line compiler, `LocalRace`, state hash, compact checkpoint, standings | Nothing |
| Press results | `PressHop`/`PressThrust` before a step, then `CarSimulation.TakeOutcome` gives `fired`, `recharging` or `unavailable` | Judging, ordering and relaying |
| Restore | A race restored from a checkpoint continues with identical hashes (NET-02.4) | – |
| Several rooms at once | No writable static state found in `Core` | `RouteCompiler` and each car keep private caches that are not thread-safe: never share a compiler, race or `TrackQueries` between threads |
| Protocol | Specification, 19 valid and 25 invalid messages, press cases and 26 traces. The TypeScript reference server and client are in `tools/duel-audit/net-trace.ts` | Everything in C#: messages, JSON, judge, room |
| Tests | `dotnet-core.yml` runs on x64 and arm64 for every `dotnet/**` push | – |
| Bots, delay | `tests/duels/latency-proxy.ts` adds delay and jitter to a TCP connection | C# bots. No tool drops packets |

## Measured for this plan

PM measurement, 2026-12-22, on the owner's PC with temporary scripts (not committed). NET-03.1.1 repeats it in the repository.

**1. Drawn lines survive the wire format.** The recordings of some circuits carry height, section and course position, but a `line` message carries only `[x, z, ms]`.
All 46 races of `fixtures/net/corpus`, replayed in TypeScript from lines cut to those three values, match every recorded hash. The C# compiler still has to show the same (NET-03.1.2).

**2. JSON checkpoints are too large for six seats.** Messages rebuilt from the 46 `corpus-u2` races (45 one-lap, one two-lap) at the draft timing: checksum every 0.5 s,
checkpoint every 5 s, one `pong` every 0.5 s. Bytes per second sent to one seat, WebSocket headers included, TCP and TLS overhead not:

| Seats | Races | Mean | Worst race | Of that, checkpoints |
| ---: | ---: | ---: | ---: | ---: |
| 2 | 11 | 992 | 1,059 | 588 |
| 4 | 11 | 1,580 | 1,683 | 1,146 |
| 6 | 10 | **2,178** | **2,363** | 1,759 |

The Q-NET-7 limit is 2 KB/s per seat. The largest JSON checkpoint is 9,084 B. The largest recorded compact checkpoint is 1,391 B
([NET-02.4](unity-u2-evidence.md#net-022c12-and-net-024-verification-2026-12-21)), or 1,856 B as base64 text: about 0.37 KB/s, and about 1 KB/s for the whole six-seat stream (calculated, not
measured). The table leaves out `start`, sent once per race and again after a reconnect: up to 301,927 B, for six LAX lines. The built worst case of 2,159 B is 2,880 B as base64, about 0.6 KB/s. So passing the 1.5 KB target is not a bandwidth problem once the compact form is sent.

**3. Simulation cost is small on a PC.** Four cars take about 96 µs per step and six about 152 µs on an i7-11800H ([evidence](unity-u2-evidence.md)): under 1% of one core per room.
Hashing, encoding, JSON and sockets are not in that figure, and nothing is measured on Render.

## Engineering decisions

Approved together with the plan (Q208 A).

1. **Two new projects, outside Unity.** `dotnet/RoadsterRace.Room` (`netstandard2.1`, uses `Core`, no sockets, no JSON, no clock) holds the room rules. `dotnet/RoadsterRace.Server`
   (`net10.0`) holds the web host, JSON and timers. The room can then be tested in virtual time, and NET-03.2 can reuse its message types in Unity.
2. **No new packages.** The WebSocket server and JSON reader ship with .NET (`Microsoft.AspNetCore.App`, `System.Text.Json`). If one proves insufficient, the turn stops and asks.
3. **Compact checkpoints, as protocol version 2.** `state` becomes the base64 text of the NET-02.4 bytes. Drawn lines become base64 text too, as exact float64 numbers (Q224 A); everything else stays JSON text. The contract says that a binary encoding needs a new
   version, and no version 1 client was ever released. Compressing the WebSocket was considered: JSON checkpoints shrink to 2,293 B, but both ends must support it and Unity's client is not
   known to. Version 1 fixtures stay as the TypeScript reference.
4. **One thread per room at a time.** Sockets only queue messages. The room handles them at the tick boundary in the contract's six steps. Lines compile on a worker, one compiler per job.
5. **The room never reads a clock.** The host tells it which tick to run. After a stall the host catches up, with the live server's 250 ms limit, and reports how far behind it was.
6. **A race always ends.** The contract has no time limit, although `finish` allows unfinished cars. The prototype stops at a configurable limit, by default 120 s per lap, and reports `finishMs: null`.
   The production limit is a product decision for NET-04.1.
7. **Safe by default.** The server listens on this PC only. The live limits on message size, stroke points and join attempts apply. `seatKey` is random and never logged. No secret or setting from Render is used.
8. **Timing stays as drafted.** `start.timing` keeps the contract's values; NET-03.4 tunes them.

## File ownership

Role: **Netcode** (Claude Code, Opus High), as Q20 prefers. Q208 A grants these files for NET-03.1 only.

| Files | Tasks |
| --- | --- |
| `dotnet/RoadsterRace.Room/**`, `dotnet/RoadsterRace.Server/**`, `dotnet/RoadsterRace.Bots/**`, `dotnet/RoadsterRace.Room.Tests/**`, `dotnet/RoadsterRace.slnx`, `dotnet/README.md` | .2 to .4 |
| `dotnet/RoadsterRace.Bots/**`, `dotnet/RoadsterRace.Room.Tests/**`: the load test (Q219 A) | .5 |
| `tools/duel-audit/**`, `fixtures/net/server/**` (new), `tests/unit/net-*.test.ts` | .1 |
| `dotnet/RoadsterRace.Divergence/**`: a command that reports checkpoint sizes and exports checkpoint bytes, because only C# can encode them | .1 |
| One test file in `dotnet/RoadsterRace.Core.Tests/` (`ProtocolExampleTests.cs`) and a few lines in `dotnet/README.md` (Q225 A) | .1 |
| `tools/reference-manifest.ts`: one entry, so the new fixture folder stays out of the historical manifest (Developer file, one-off) | .1 |
| `.github/workflows/dotnet-core.yml`: one benchmark step, run only when started by hand | .5 |
| `docs/NET_PROTOCOL_V1.md` | .1; later corrections found by .2 or .3 |
| `docs/benchmarks/**`, this plan | Evidence |

`Core/**` stays closed. If the server needs a change there, the turn stops and hands off, because it would affect the determinism evidence and possibly the gate build.

## Tasks

| ID | Work | Size | Exit gate | Needs |
| --- | --- | --- | --- | --- |
| NET-03.1.1 | **Measure first, then fix the contract.** (a) Checkpoint sizes, compact and JSON, every 300 ticks of six-car, six-lap races with presses on all ten circuits. (b) Protocol version 2 text and examples (decision 3), with contact version 3 in its version table, which still shows 2. (c) A recorder for the 26 traces: every message reaching the reference server at each boundary and every message it sends, under the shared math (Q146). (d) Size of `lines` at start and at rejoin for all 46 races, as JSON and in an exact compact form. **No rounding**, because it can change the pace. If the compact form is chosen, it goes into protocol version 2 now, with a limit on the decoded size. (e) The protocol text states that opponents receive timed drawn lines, and only at `start` or an authorized rejoin; the web game shares only readiness while drawing. | M | Size table with p50 and maximum. Recorder output is byte-identical on a second run. Each trace still meets its own expectations; if the shared math changes one, stop and report it. The version 2 checkpoint example restores in C# to its hash. Line sizes per seat count, and all 46 races still match every hash with the chosen form. `pnpm typecheck`, `pnpm test`, `pnpm build`, `pnpm test:legacy`, `dotnet test` | AUD-01.1.1, U2.1-G.2 |
| NET-03.1.2 | **Room rules in virtual time:** messages, seats, judge, relay, results, checksums, checkpoints, resync, reconnect, finish. | M | All press cases pass. All 26 traces give the recorded server messages, [compared as below](#how-messages-are-compared). **All 46 `corpus-u2` races, sent as `line` and `press` messages, match every recorded hash.** Every sent checkpoint restores to its hash. One failing control each for batch order, fencing and pending presses | .1 |
| NET-03.1.3 | **Server host:** WebSocket, JSON, room codes, limits, line worker, `/health` and `/stats` on this PC. **Bounded work:** one waiting compile job per seat, where a newer line replaces the older one and a change of seat or round cancels it; a byte limit on unsent data per seat, where a seat over the limit is disconnected and may rejoin. Sending never delays the tick. Seat keys, raw lines and identifying data stay out of logs, `/stats` and benchmark files. | M | Every valid and invalid **client** message example behaves as listed, and every server message it writes has the contract's fields. Oversized, malformed and wrong-seat messages never stop a room. Two rooms at once give the same hashes as alone. A blocked receiver does not change the ticks or hashes of its own room or another; stale compile jobs never reach a race; only joined racers receive lines | .2 |
| NET-03.1.4 | **Headless bots:** join, upload a recorded line, press on schedule, optionally drop and return, with optional added delay. After the race each bot replays the relayed presses and checks every checksum and checkpoint. The bot rejects bad `start` and `checkpoint` messages. Bots can also read slowly and reconnect together. | S | **100 Newport races in real time, 2 to 6 seats, at least 20 with a reconnect: all finish, 0 mismatches.** Unrotated races whose presses all landed on time also equal the recording. The invalid `start` and `checkpoint` examples are rejected. Slow reading and a joint reconnect are each used in at least one automated race | .3 |
| NET-03.1.5 | **Done 2026-12-25 ([evidence](#net-0315-evidence-2026-12-25)).** **Measurements:** server time per tick (step, hash, checkpoint, JSON, send), memory growth and pauses; one to four rooms; four and six seats; Newport and the heaviest circuit; PC and GitHub's Linux x64. **Traffic in three separate windows, each in both directions:** steady racing, start or rejoin (size and time), whole session; bytes per second with 1 KB = 1,000 B, mean and worst seat, message bytes and bytes on the socket. Include a six-car, six-lap race, judged by the 2,000 B/s racing limit and not by checkpoint size (Q231 A). **Load:** one to four rooms with one slow reader and simultaneous reconnects, with synchronized and staggered starts. Heavy circuits run through a test setup inside the process, which no network message or server option can select. | S | Benchmark record with raw results and commands, including the largest queue, late ticks, compile backlog, reconnect time and disconnects. Unaffected rooms keep equal hashes. Says plainly that Render is not measured | .4 |
| NET-03.1.6 | **Filed 2026-12-25 ([report](../../reviews/2026-12-25-codex-net-03-1-6.md)): one P1, four P2; [answered and fixed](#net-0316-fixes-evidence-2026-12-27) 2026-12-27.** **Independent review** of .1 to .5, [scope](#scope-of-the-review-net-0316) (Reviewer: Codex, GPT-6.3 Astra High). | S | Review filed; every P0 and P1 answered before NET-03.2 relies on the server | .5 |
| NET-03.1.7 | **Done 2026-12-28 ([round 2](../../reviews/2026-12-28-codex-net-03-1-6-round-2.md)): F1, F3 and F4 closed, F2 and F5 reopened at P2.** **[Independent recheck](#recheck-net-0317)** of the fixes NET-03.1.6.1 to .5 (Reviewer: Codex, GPT-6.3 Astra High). | S | Round 2 filed; each finding closed or reopened with evidence, before NET-03.2 starts | .6 and its fixes |
| NET-03.1.8 to .10 | **[Fixes after round 2](#fixes-after-round-2-net-0318-to-10)** and their recheck. Approved by the owner 2026-12-29. | S | As in their table, before NET-03.4 | .7 |

### How messages are compared

**Corrected in NET-03.1.1:** the first text allowed only `v` and `state` to differ, but the reference server leaves out more than that. The recorder now writes the version 2 envelope and line form, so
`ns`, `v` and `start.lines` compare exactly, like every other field, `hash`, `acks` and `pending` included. The exceptions:

- `state` must restore to a race whose hash equals the recorded one.
- `welcome` compares `seat`, `round` and `lastSequence`; the reference sends no other field.
- The `welcome` and `start` of each seat's first connection, and `finish`, are not in the traces. **NET-03.1.2 tests them itself**; the 46 races give the finish times.
- Order is compared within each connection, not across connections.

The recording format is in the [fixture README](../../../fixtures/net/server/README.md).

**Why two kinds of race check.** In real time a press can arrive late and legally move to a later tick, so a socket race need not equal its recording. Exact equality is therefore required in virtual time
(.2), and in real time every bot must agree with the server (.4).

**Checks per turn:** `dotnet build` with warnings as errors, all `dotnet test` suites, and the existing 80-race corpus run on x64 and arm64 in CI. Task .1 also runs the `pnpm` gates. Tasks .2 to .5 touch no web
code and skip them (Q208 A), as Q200 A does for U3.

### NET-03.1.1 evidence (2026-12-23)

- **(a) Checkpoint sizes** ([benchmark](../../benchmarks/2026-12-23-net-03-1-1-sizes.md)): compact 1,412 bytes p50 and 1,714 maximum, JSON messages 8,993 and 9,975, over 518 checkpoints of ten six-car,
  six-lap races. C# matches all 156,598 ticks. **The 1,500-byte target of NET-02.4 does not hold in long six-car races** (157 of 518 are larger); traffic stays far below the limit. **Settled by Q231 A (2026-12-23):** 1,500 bytes stays the test limit for the recorded races; 2,000 B/s per seat decides for longer ones.
- **(b) Protocol version 2** is in the [contract](../../NET_PROTOCOL_V1.md), with contact version 3, and has 19 valid and 33 invalid [examples](../../../fixtures/net/server/README.md). The checkpoint example restores in C#
  to its hash and runs on to the finish as recorded.
- **(c) Server traces:** 26 recorded, byte-identical on a second run. Every trace and every negative control keeps its expectations under the shared math, so the stop rule did not apply. One fix was
  needed first: the reference client called `Math.hypot` with three arguments, which the shared math refuses.
- **(d) Drawn lines:** plain float64 as base64 text (Q224 A), at most 16,384 samples per line. The largest start falls from 302,013 to 210,281 bytes. All 46 races match every hash in this form, **checked in TypeScript**. C# has
  replayed such lines only in the ten six-lap races; its check of all 46 stays in the NET-03.1.2 gate.
- **(e)** Section 5.1 of the contract says who receives drawn lines, and when.
- **Seat gaps** (`start` and `acks` need seats without gaps) were left open here and settled by Q226 A in NET-03.1.2.
- **Limits chosen here (Q219 A):** `state` at most 8,192 characters, more than twice the built worst case of 2,880.

### NET-03.1.2 evidence (2026-12-23)

[`dotnet/RoadsterRace.Room`](../../../dotnet/README.md#race-room-net-0312) runs one room in virtual time. `Core/**`, the fixtures and every version did not change. 122 room tests pass:

| Gate | Result |
| --- | --- |
| Press cases | All 16. The room itself, not the judge, refuses a press for another seat |
| 26 server traces | Every message on every connection as recorded, [compared as above](#how-messages-are-compared), silent boundaries included. Every tick hash matches |
| 46 `corpus-u2` races as `line` and `press` messages | All 119,486 ticks, 2,177 presses and finish results match. Presses arrived 1 to 6 ticks early, so they waited in the room and still acted at their recorded tick |
| Checkpoints | Each one sent restores to its hash: 378 in the races, which carried 428 waiting presses, and all in the traces |
| Drawn lines in C# | The C# text equals the TypeScript text for the trace races, unusual numbers keep every bit, and the 46 races start from this form |
| Failing controls | A bootstrap built before the batch is judged (trace 13), a batch judged in arrival order (15), no fencing (11), no pending presses (05). Each is caught at the message that rule decides |
| First `welcome` and `start`, `finish` | Own tests: the contract's fields and values; standings against `rules-u2`; a race ended by the time limit; a rejoin after the end |

- **Seat gaps (Q226 A):** the race goes on without a player who leaves. The rule is [section 5.2](../../NET_PROTOCOL_V1.md#52-before-the-start) of the contract, which also states other things the text left open. No message field changed.
- **Found in review and fixed before the push:** each leave shrank the room for good, so one player leaving and returning could have started a race without players still on their way. A test covers it.
- **Values chosen here:** a dropped player keeps the seat for 30 s before the start, as in the live room, and the countdown is 3 s, as in the contract's example.
- **A player who leaves during the race:** the car drives on without presses and its result counts, because every phone simulates it. Whether the final game should show it that way is a question for NET-04.1.
- **For NET-03.1.3:** the host must drop a room that every player has disconnected from, because `RaceRoom.Empty` covers only players who left. If a room throws, the host closes that room alone. The room answers pings
  at a tick boundary with `fraction` 0; the contract asks for "at once", which only the host can do. JSON reading and writing exist only as a test helper.
- **Not shown:** real time, sockets, several rooms at once, the cost per tick, and any device. The 1,500-byte checkpoint target is unchanged; Q231 A settled its scope.

### NET-03.1.3 and NET-03.1.4 evidence (2026-12-23)

[`RoadsterRace.Server` and `RoadsterRace.Bots`](../../../dotnet/README.md#race-server-and-bots-net-0313-net-0314). `Core/**`, the fixtures, the versions and the message fields did not change, and no package was added. 176 tests pass: the room tests plus those of the server and the bots.

**Server gate.** These tests use real sockets, and most run the tick boundaries themselves, so the result does not depend on the machine's speed.

| Gate | Result |
| --- | --- |
| Client message examples | Every valid and invalid one behaves as listed while a race runs, and the race keeps its recorded hashes |
| Server messages | The 26 traces now pass through the server's own JSON code. The bots' separate reader accepts every valid server example, and writing it again gives the same JSON |
| Oversized, malformed, too many, wrong seat | The room goes on. Too large or too many closes that connection only; the player may rejoin |
| Two rooms at once | The same hashes as each recording |
| A receiver that reads nothing | Cut at 64 KiB unsent. Its room keeps every tick and hash of the race without that player's presses, the other room matches its recording, and the player rejoins |
| Line jobs | One running and one waiting per seat. A replaced or cancelled one never reaches the race |
| Lines and private data | Only racers with a seat receive lines. No seat key or id, room code, name, address or line appears in logs, `/stats` or bot reports |

**Bot gate: 100 Newport races in real time,** ten at once, server and bots as two programs on the owner's PC (i7-11800H, Windows 11, .NET 10.0.16), on `cb0292d`. The one later change to the server is a counter that only the tests read:

| | Result |
| --- | --- |
| Finished, mismatches | **100 of 100, 0 mismatches** in 23,783 checksums, 2,238 checkpoints and 3,639 press results |
| Seats | 20 races each with 2, 3, 4, 5 and 6 |
| Reconnects | 40 races, 95 returns, among them 15 races where everybody dropped together. A bot was racing again at most 227 ms after it started to reconnect, most of that three pings 100 ms apart |
| States given to returning bots | All 95 confirmed by another bot, the recording or a replay of the whole race |
| Equal to the recording at every tick | 41 races: 12, 12, 11 and 6 with 2, 3, 5 and 6 seats |
| Not compared with a recording | 28 with mixed lines, 16 with presses not sent while away, 15 with four seats: both four-seat recordings start from a rotated grid, which a live room never does |
| Presses | 3,884 planned: 3,643 sent, 36 due while away, 205 due only after the race was over, none missed. Of those sent, 3,635 acted on their tick, 4 were moved to a later one, 3 came after the end (`not-racing`), 1 was unanswered when the race ended. All 8 exceptions were in races with 20 to 200 ms of added delay |
| Server | 197,264 boundaries: 54 µs on average to run, 0.14 ms at the 99th percentile, 17 ms at most. Furthest behind 59 ms, no time discarded, no room failed |

- **Falsified messages:** in eight tests one message to a bot is changed or dropped (checksum, press result, standings, a relay lost, relabelled or moved, pending presses, acks). The bots report each one. A checkpoint with one wrong bit is dropped and asked for again.
- **Limits:** [section 5.3](../../NET_PROTOCOL_V1.md#53-connections-and-limits) of the contract, with the reasons in `ServerOptions`. The costliest line found, 16,384 samples, takes about 0.25 s to check, so the limit of one job per seat matters.
- **Found in review and fixed before the push:** a join for a new room that brought a seat left an empty room open for 30 s, and a client that retried at once after a refusal could be told `already joined`. The second is a matter of
  microseconds and has no test of its own.
- **First CI run failed on arm64, and why:** the test with the stuck player took the notice of the lost connection for a press that was still on its way, so it ran a boundary too early (x64 passed). The fault was in the
  test, not in the server. A new test forces that order; it failed at the same tick 175 before the fix and passes after it.
- **What the 100 races do not show:** the ten slow readers paused 200 ms per message, and never had more than 2.8 KB waiting, so nobody was cut; only the test above shows the cut. Server and bots shared one PC without a real network. Render, Linux in real time and any device are not measured.
- **For NET-03.1.5:** `/stats` has the time to run and send a boundary, lateness, discarded time, the largest unsent queue, the line backlog and collection pauses. Bytes per player and per window are not there yet. Heavy circuits open through `RaceServer.Open`.
- **For NET-03.2:** the server listens on this PC only, so an iPhone cannot reach it yet. A client library must not send an `Origin` header.

### NET-03.1.5 evidence (2026-12-25)

[Full report](../../benchmarks/2026-12-25-net-03-1-5-load.md): 253 races in real time on the owner's PC and on GitHub's Linux x64. `Server`, `Room` and `Core` did not change; the measurement lives in the bots and the room tests.

| Gate | Result |
| --- | --- |
| Every race finishes; bots and server agree | 253 of 253, 0 problems, no room failed |
| Racing traffic, limit 2,000 B/s (Q220 A, Q231 A) | At most 1,001 B/s in one lap and **1,086 B/s in six laps with six cars** |
| Start or rejoin | At most 210,578 and 212,724 bytes, both LAX. Without network delay: a checked state within 0.12 s, racing again within 0.22 s |
| Four rooms of six cars, the heaviest circuit | 14% of one core on the PC, 23% on Linux. No race time discarded |
| Slow reader, joint reconnect, both | Rooms without a problem player stay equal to their recordings |
| Blocked player | Cut at 65,959 unsent bytes; came back; the other room unaffected |
| Memory | Level within a six-lap race; longest pause seen 11.4 ms. Not shown: one server over many races |

- **Deviation from the row:** the slow-reader and reconnect scenarios ran with four rooms, the hardest case, and not with one to three. Normal races ran with one to four.
- **Exception:** on Linux two Newport rooms had one press each that arrived too late and was moved, so they differ from their recordings. Bots and server agreed.
- **Found, not changed (`Core` is closed here):** `RaceStandings` takes 53 ms on Capitan Yosemite with six cars, once, in the tick that sends the result. It very likely explains the longest tick there (71 ms on the PC, 126 ms on Linux). Driving is not affected; the result leaves that much later.
- **For NET-03.2:** a slow reader finished 42 s behind while the server's own queue stayed below 2.4 KB, because the system's buffers hold the rest. The limit on unsent bytes does not catch such a player. The time an iPhone needs to prepare six lines is not known.
- **Limits for the start and a rejoin:** set in [Q257 A](#what-net-032-receives).
- **Not measured:** Render, a real network, TLS, an iPhone, hand-drawn lines.

### Scope of the review NET-03.1.6

Queued 2026-12-25. Commits `d22f4d0a`, `fd578766` (.1), `b49debe1` (.2), `45b863ff`, `b548e8cc`, `1ac8edea`, `cb0292db`, `dbf8a7ce` (.3 and .4) and `35ca9667`, `5aa3a0ad`, `a1aac4b9`, `438aa018` (.5). Look also at:

- **The accepted deviation** (owner, 2026-12-25): the slow-reader and reconnect scenarios ran with four rooms only. Is that enough for F8?
- **The slow reader** that finished 42 s behind without reaching the limit on unsent bytes.
- **Two late presses** on Linux, one in each of two Newport rooms.
- **The standings:** `RaceRoom.cs` creates `RaceStandings` in the tick that sends the result (53 ms on Capitan Yosemite on the PC). Would creating it with the race be safe, without a change in `Core`?

Accepted fixes are Netcode turns, NET-03.1.6.1 onward. The first of them also mentions `NET_LOAD` in `dotnet/README.md`.

### Review fixes NET-03.1.6.1 to .5

**Allocated 2026-12-27** from the [review](../../reviews/2026-12-25-codex-net-03-1-6.md#findings). **Done 2026-12-27, all five accepted ([evidence](#net-0316-fixes-evidence-2026-12-27)).** The first step of the turn was to reproduce each one and to accept, adapt or decline it with evidence in the review's response section. A declined finding closes its ID with that answer.
Role: Netcode, one turn (may be split after .1), one commit per ID, whenever no U3 row can start (Q209 A). **F1 must be fixed before NET-03.2 starts; .2 to .5 before NET-03.4 relies on the bots and load figures.**

| ID | Finding · Pri | Files | Exit gate |
| --- | --- | --- | --- |
| NET-03.1.6.1 | F1 · P1. A superseded reconnect gets no reply and is not closed | `dotnet/RoadsterRace.Server/**`, `Room/**` if needed, `Room.Tests/**`; `dotnet/README.md` (mention `NET_LOAD`) | Socket test, in a running race and while drawing: two returns for one seat at the same boundary give both closes (original and superseded), one winner and one bootstrap. A really refused return can still retry at once |
| NET-03.1.6.2 | F2 · P2. The bots pass although mandatory messages are missing | `dotnet/RoadsterRace.Bots/**`, `Room.Tests/**` | Each of the review's four controls (a press result dropped, one replaced by `too-late`, all scheduled checkpoints dropped, all checksums dropped) fails; a normal race and one with a reconnect pass |
| NET-03.1.6.3 | F3 · P2. The load summary hides 18 unconfirmed reconnect states | `dotnet/RoadsterRace.Bots/**`, `Room.Tests/**`, `docs/benchmarks/**` | Confirmed and unconfirmed counts are printed and the claim in the report is corrected. Each resumed tick and hash is compared with an independent replay of the accepted presses, or one controlled drop has no press under way. The stress case stays |
| NET-03.1.6.4 | F4 · P2. The replay rejects a legal result at the time limit | `dotnet/RoadsterRace.Bots/**`, `Room.Tests/**` | A race ended at the limit with unfinished cars passes; the same result one tick earlier fails |
| NET-03.1.6.5 | F5 · P2. Resuming a measurement can turn a failed run green | `dotnet/RoadsterRace.Room.Tests/**` | Resuming a folder that holds a finished row with one bot problem fails, and so does a missing selected case |

**Checks:** Release build with warnings as errors, `dotnet test`, all 26 traces and 46 races unchanged, `git diff --check`; no `pnpm` checks (Q208 A). `Core/**` stays closed. The review's advice for later is in the [rows](native-unity-migration.md#net-03--prototypes-and-bake-off) of NET-03.2 (slow readers) and NET-03.4 (press timing, standings, checkpoint overlap).

### NET-03.1.6 fixes: evidence (2026-12-27)

Answers to the reviewer are in the [review](../../reviews/2026-12-25-codex-net-03-1-6.md#response-by-the-author). `Core/**`, `Room/**`, fixtures, tracks, messages and every version did not change. The server changed in one place, `RoomHost.RunBoundary`.

| ID | Commit | Before | After |
| --- | --- | --- | --- |
| .1 (F1) | `52997dc3` | Socket test: the superseded return waits 20 s without a word, while drawing and while racing | Both closes, one winner, one bootstrap; the race then matches its recording. A refused return retries on the same connection and gets in |
| .2 (F2) | `36e49f51` | All of the review's four controls pass | They fail, and so do six more. A normal race and races with a reconnect pass, in virtual and real time |
| .3 (F3) | `99c82f91` | 18 unconfirmed states not mentioned | Both counts printed, report corrected. In a [repeat on the PC](../../benchmarks/2026-12-25-net-03-1-5-load.md#states-after-a-reconnect) 12 of 18 states were unconfirmed again, and all 18 equal the replay of the accepted presses |
| .4 (F4) | `375d7bc5` | A legal end at the limit is called a problem | It passes at the limit and fails one tick earlier |
| .5 (F5) | `0ef400a6` | A resumed folder hides a stored failure | A stored failure, a missing case and an empty selection fail |

- **Checks:** Release build with warnings as errors; `dotnet test` 95 Core, 68 Game and 196 Room tests, with the 26 traces and 46 races unchanged; only the measurement is skipped there, and it ran by itself (6 load scenarios, 24 races, 0 problems).

- **Not shown:** Render, a real network, an iPhone, and Linux for the repeated joint returns. A slow reader still gets old states (NET-03.2).

### Recheck NET-03.1.7

Queued 2026-12-27. Reviewer turn, no code. Commits `52997dc3` (F1), `36e49f51` (F2), `99c82f91` (F3), `375d7bc5` (F4), `0ef400a6` (F5); the author's [answers](../../reviews/2026-12-25-codex-net-03-1-6.md#response-by-the-author) and [evidence](#net-0316-fixes-evidence-2026-12-27). Report: `docs/reviews/<date>-codex-net-03-1-6-round-2.md`, linked from the [index](../../reviews/README.md), whose line on round 1 still says that the answer is pending.

1. **F1 first:** repeat the original reproduction over sockets, while drawing and in a running race, also with three returns at one boundary, which the author did not test. A real refusal must still retry at once.
2. **F2 and F4:** the four original controls and the time-limit case; look for legal races that the stricter check would now call wrong.
3. **F3:** whether the noted presses are independent enough of what the room sent, and whether the corrected claim matches the published rows.
4. **F5:** a resumed folder with a stored failure and with a missing case.

An open P0 or P1 stops NET-03.2 and becomes a Netcode item. The 12-minute load repeat is optional.

### Fixes after round 2 (NET-03.1.8 to .10)

Approved 2026-12-29 from [round 2](../../reviews/2026-12-28-codex-net-03-1-6-round-2.md#findings), whenever no U3 row can start (Q209 A). They do not block NET-03.2; **all three close before NET-03.4 relies on the bots and load figures.** The first step is to reproduce each finding and to answer it in the response section of round 2.

| ID | Role | Work and files | Exit gate |
| --- | --- | --- | --- |
| NET-03.1.8 | Netcode | F2 · P2. A checksum missed before a disconnect goes unnoticed, although a later relay proves that it was due. `dotnet/RoadsterRace.Bots/**`, `Room.Tests/**` | The review's case (break after 142 and 144, checksum 120 removed) is reported. The same race intact, an early relay across a due tick and the unknowable end of a broken connection still pass |
| NET-03.1.9 | Netcode | F5 · P2. Resuming a load run measures the slowest circuit again, which can change the rows that count. `dotnet/RoadsterRace.Room.Tests/**` | The first choice is kept on resume, or a change is refused with a reason. Both choices are tested on one folder with a stored failure, and `NET_LOAD_ONLY` still filters |
| NET-03.1.10 | Reviewer (Codex) | Short recheck of .8 and .9 only. Report, no code | Both closed, or the owner decides |

**Checks:** as for [NET-03.1.6.1 to .5](#review-fixes-net-03161-to-5).

## Sequence and economy

1. NET-03.1.1, one turn.
2. NET-03.1.2, one turn.
3. NET-03.1.3 with NET-03.1.4, one turn. A failed .3 stops the group.
4. NET-03.1.5, one turn.
5. NET-03.1.6, one review turn (done).
6. NET-03.1.6.1 to .5, one Netcode turn (done).
7. NET-03.1.7, one review turn, before NET-03.2 (done).
8. NET-03.1.8 with .9, one Netcode turn, then NET-03.1.10, one short review turn, before NET-03.4.

Four work turns, one review and one fix turn. No owner session, no iPhone, no hosted Unity build.

- **Deployments:** pushes limited to `dotnet/**` and `docs/**` deploy nothing. NET-03.1.1 also changes `tools/` and `fixtures/`, and NET-03.1.5 a workflow file, so those two pushes
  rebuild GitHub Pages with an unchanged game. Render does not redeploy.
- **Order in the queue** follows Q209 A. Only one agent works at a time, so these turns take time from other items.

## Risks

| Risk | Effect | Answer |
| --- | --- | --- |
| The audit finds a fault in `Core` or the checkpoint | Server built on a base that changes | Q209 A waits for the answers |
| Recorded traces differ under the shared math | The C# room has no valid reference | Checked first, in .1, with a stop rule |
| Server memory pauses delay ticks | Late presses and corrections | Measured in .5. The hash and checkpoint paths create temporary objects today |
| PC and GitHub figures look better than a small host | Wrong hosting choice | No capacity claim until measured on the chosen host in NET-03.4 |
| 1% loss cannot be tested yet | The bake-off lacks a required condition | NET-03.4 must add a loss tool below TCP. Loss on a WebSocket shows up as delay, not as missing messages |
| "2 KB/s per seat" could be read two ways | The same result passes or fails | Settled by [Q220 A](#amendment-from-the-audit-aud-0114). .5 reports every window |
| One slow phone, or many reconnects at once | Memory fills or another room is delayed | Bounded queues and jobs in .3, load test in .5 |

## What NET-03.2 receives

- **Limits for the start and a rejoin (Q257 A):** at most 400,000 bytes to one player; `start` arrives before the 3-second countdown ends; a returning player races again within 3 s; both at 150 ± 40 ms round trip. Long drawings are never refused: the phone sends fewer points without changing the race. How is a design task for NET-03.2 or NET-04.
- **To measure first:** how long an iPhone takes to prepare six lines. It must fit into those 3 seconds.
- **To solve:** a player who reads slowly can fall far behind (42 s measured) without the server noticing. The phone has to ask for a new state.
- A server that runs on the PC, its bots, protocol version 2 and the server traces.
- **Number parsing:** Unity's `double.Parse` returned some track numbers one bit wrong (Q185 A). Drawn lines no longer have this risk: version 2 sends them as float64 bytes (Q224 A). Other JSON numbers the client simulates with still need an exact reader.
- **To check first:** Unity's WebSocket client on the iPhone, and Apple's rules for unencrypted local connections. Neither was examined here.
- NET-03.2 also needs the interactive race session (U3.1.3), so it follows the start of U3.

## Amendment from the audit (AUD-01.1.4)

**Accepted by the owner 2026-12-23 (Q219 A, Q220 A)**, from findings F6 and F8 of the [audit](../../reviews/2026-12-22-codex-audit-01-1.md#findings). [Questions as asked](../PROGRESS.md#questions-q215q220-as-asked). The file table and the rows .1, .3, .4 and .5 above
include the accepted text. The number of tasks and turns, the order, Q210 A and Q211 A did not change, and `Core/**` stays closed.

- **Why.** Spread over the race, the drawn lines alone come to 1,332–3,355 B/s for four seats and 2,714–4,591 B/s for six (audit count over the 46 `corpus-u2` races, without message overhead). The plan also set no limit on
  waiting compile jobs or unsent data. That was a risk in the plan, not an observed fault.
- **What "2 KB/s per seat" counts (Q220 A, for Q-NET-7).** What the server sends one player while racing: **at most 2,000 bytes per second on average, from the start of the race to its finish**, counted as in
  [this plan's table](#measured-for-this-plan). The `start` and rejoin messages are not in it. They get their own size and time limits, set by the owner on 2026-12-25 ([Q257 A](#what-net-032-receives)).
- **Limits for the queue and the decoded size** are chosen in the task that builds them and recorded with their reason.
- **Finding F4** does not affect NET-03.1: its races have no CPU drivers, and it already sends compact checkpoints.

## Owner decisions

**Answered 2026-12-22: all A** (owner: "recommended for all"). The questions are kept as asked.

| ID | Question | A (recommended) | B |
| --- | --- | --- | --- |
| Q208 | Approve the plan, its [engineering decisions](#engineering-decisions) and its [files](#file-ownership), with NET-03.1.2 to .5 skipping the `pnpm` checks because they touch no web code? | Yes | Change it first |
| Q209 | When may the code start? | After the audit's P0 and P1 findings are answered (AUD-01.1.1) and the gate build is named (U2.1-G.2). It then uses the time while your iPhone gate run is pending, and U3 goes first once the gate is accepted | After you accept the gameplay gate U2.1-G. Safer if the gate fails, but the time before it stays unused |
| Q210 | Where does the prototype run? | Only on your PC and GitHub's test machines. Hosting is decided in NET-03.4 with measured numbers | On an online test host now. Earlier real-network figures, but it needs a hosting choice, possible cost and security work |
| Q211 | When do we build the Photon prototype (NET-03.3)? | Only if A misses a limit or you dislike how it feels. ADR-0011 already prefers A when both pass, and the C# core now matches on every tested platform. Saves the spike. **It changes the bake-off you approved** (Q-NET-1, Q-NET-9): if A passes, you never get to compare Photon's feel. The PM amends ADR-0011 | Keep the full side-by-side bake-off. Costs a medium task, a Photon account and a simplified car rewrite, and gives a direct comparison |
