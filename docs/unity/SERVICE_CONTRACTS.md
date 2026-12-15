# U0.9 · Service contracts reused by the native client

What the room server (`roadster-race-duels` on Render) offers besides the web room protocol: the Speed Cup HTTP API and
its tokens, the LiveKit Radio grants, `/health` and `/stats`. NET-04.4 (identity, version gates, Speed Cup), NET-04.5
(Radio) and NET-04.6 (hosting and `/stats` parity) build on this page. Examples live in
[`fixtures/reference/services/`](../../fixtures/reference/services/README.md), and
`tests/unit/reference-services.test.ts` replays them against the current server code. See the
[approved scope](../plans/pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline).

**Versions at U0.9:** cup protocol 1 (`CUP_PROTOCOL`, `src/cup/protocol.ts`), web duel protocol 12 (`DUEL_PROTOCOL`,
not ported, Q-NET-2), native [`NET_PROTOCOL_V1`](../NET_PROTOCOL_V1.md) `v` 1, rules v22, compiler v21, circuit versions
as in the [manifest](../../fixtures/reference/manifest.json). `/stats` and the Radio grant carry no version of their
own.

**Engine-neutral rule.** Everything here is plain HTTPS + JSON or a standard HS256 JWT. A C# client or a .NET server
can reproduce it without Colyseus. Room messages (Radio's `voice-*`) are part of web protocol 12. `NET_PROTOCOL_V1`
§10 leaves Radio out of v1, so a later native protocol version will carry them, and this page records today's fields
as the reference.

## Shared HTTP conventions

| Item | Value |
| --- | --- |
| Base URL | The room server origin (`ROADSTER_DUEL_SERVER` in the web build, `wss:` → `https:`) |
| Encoding | JSON request and response bodies, UTF-8. Request `Content-Type: application/json` (the server parses the body regardless) |
| Response headers | `Content-Type: application/json`, `Cache-Control: no-store`, `Access-Control-Allow-Origin: *` |
| CORS preflight | `OPTIONS /cup*` → 204, `Allow-Methods: GET, POST, OPTIONS`, `Allow-Headers: Content-Type`, `Max-Age: 600` |
| Cookies, auth headers | None. A Speed Cup device proves its seat with the token in the body or query |
| Errors | `{ "error": "<reason>" }` with the status below. No version field |
| Sleep | Render Free sleeps when idle. The first request after a pause can take tens of seconds; the web client sends one `/health` when the Multiplayer menu opens to wake it |

## Speed Cup HTTP API (cup protocol 1)

Source: `server/cup/http.ts` (routing, limits), `server/cup/service.ts` (rules), `server/cup/runs.ts` (line and press
checks, re-simulation), `src/cup/protocol.ts` (shared types, scoring, error text). Game rules: [WEEKEND_CUP](../WEEKEND_CUP.md).

| Method and path | Body or query | Success | Errors |
| --- | --- | --- | --- |
| `POST /cup` | `name`, `circuits` (3 different registered ids), `laps` 1–3, `deadlineDays` 1, 3 or 7, `drawSeconds` 15, 30 or 60 (optional, default 30), `driver {name, paint}` | 201 `{player, token, cup: CupView}` (the creator joins) | 400 `cup-invalid`, 503 |
| `GET /cup/:id` | optional `?token=` | 200 `CupView`; with a valid token also `myDrafts: [{circuit}]` (an invalid token is ignored) | 404 `cup-not-found` |
| `POST /cup/:id/join` | `driver {name, paint}` | 201 `{player, token, cup}` | 404 `cup-not-found`, 409 `cup-closed`, 409 `cup-full` (16 drivers) |
| `POST /cup/:id/draft` | `token`, `circuit`, `line` (≥ 2 samples, need not compile) | 200 `{circuit}` | 404 `cup-not-found`, 403 `not-joined`, 409 `cup-closed`, `cup-version`, `run-exists`, 400 `cup-invalid`, `line-invalid` |
| `POST /cup/:id/draft/clear` | `token`, `circuit` | 200 `{circuit}` | 404 `cup-not-found`, 403, 400 `cup-invalid` |
| `GET /cup/:id/draft` | `?circuit=&token=` | 200 `{circuit, line}` | 404 `cup-not-found`, 403, 404 `run-not-found`, 409 `run-exists` |
| `POST /cup/:id/start` | `token`, `circuit`, `line` (must compile on the server) | 201 `{circuit, started, deadline}`; the line is locked and the draft dropped | 404 `cup-not-found`, 403, 409 `cup-closed`, `cup-version`, `run-exists`, 400 `cup-invalid`, `line-invalid` |
| `POST /cup/:id/finish` | `token`, `circuit`, `presses: [{tick, ability}]` | 200 `{time, cup}`; `time` is the server's re-simulated finish in seconds or `null`. Repeating it returns the recorded time | 404 `cup-not-found`, 403, 404 `run-not-found`, 400 `run-invalid` |
| `GET /cup/:id/watch` | `?circuit=&player=&token=` | 200 `{player, circuit, laps, line, presses, time}` | 404 `cup-not-found`, 403 `not-joined`, 403 `watch-locked` (race your own counted run there first), 404 `run-not-found` |
| any other `/cup/*` | | 404 `cup-not-found` | |

**Cup lookup comes first (U0.11b finding 1).** Every `/cup/:id…` route looks the cup up before anything else, so an
unknown, malformed or purged id answers 404 `cup-not-found` even when the token, circuit and line would be valid; the
token (403 `not-joined`) and the run are checked only after that. 404 `run-not-found` means the cup exists but that run
or draft does not. Both are 404, so a client tells them apart by the `error` body, never by the status alone: a missing
cup ends the flow (no retry, no new draft), a missing run or draft does not. Fixtures: the `*-unknown-cup`
steps of `invalid-requests` in `fixtures/reference/services/cup/scenarios.json`.

Every route can also answer 429 `too-many-requests`, 503 `storage-unavailable` (no database configured, or a storage
failure) and, for a body over 512 KiB, 413 `run-invalid` (400 `run-invalid` for a body that is not JSON).
`run-not-yours` is declared in `CupErrorReason` but the server never sends it today.

**Field formats.** Lines are `[[x, z, timeMs], …]` in metres and milliseconds, 4–16,384 samples for a counted run (2 for
a draft), |x| and |z| ≤ 5,000, 0 ≤ time ≤ 3,600,000. Presses: at most 400, `tick` an integer 0–54,000 (60 Hz, 15 min
limit), ticks never decrease, `ability` `hop` or `thrust`, and the same ability at most once per tick. `CupView` holds
`protocol`, `id`, `name`, `circuits`, `laps`, `deadline` and `created` (ms since epoch), `drawSeconds`, `versions
{physics, compiler, tracks}`, `players [{id, name, paint}]`, `runs [{player, circuit, status, time}]` (never lines),
`standings` (10/6/4/3/2/1 points, shared places for equal times to the millisecond; then circuits finished, then total
time) and `closed`. Names are trimmed to 24 characters without control characters; paint is `[a-z0-9-]`, default
`glacier`.

**Codes and identifiers.** Cup codes are one everyday word plus a digit 2–9 (`TIGER7`, `src/cup/codes.ts`, the same
shape as room codes), typed in any case; older 6–10 character ids still open. Player ids are six characters from
`23456789ABCDEFGHJKMNPQRSTUVWXYZ`.

**Tokens.** `join` and `create` return a random 24-byte token, base64url (32 characters). It is not a JWT and has no
expiry. The server stores only its SHA-256 hex digest and compares in constant time; tokens outside 20–100 characters
are refused before lookup. The web client keeps `{cupId: {player, token}}` in localStorage `roadster-cup-tokens-v1`
([save schema](SAVE_SCHEMAS.md)); the native client keeps it in the platform's secure storage. Never log or sync it.

**Versions.** A cup records `physics`, `compiler` and each circuit's version when it is created. When the server's
versions differ, new drafts and runs get 409 `cup-version`, and viewing still works (results stay visible). A native
client whose simulation differs must not submit runs to a web-version cup: the server re-simulates every run with its
own TypeScript simulation, so the same presses must produce the same time (the U0.3 race fixtures and the NET corpus
are the bit-exact reference).

**Limits and timing.** Per client address: create 6 per hour, join 30 per hour, other writes 60 per hour, reads 240 per
minute. A counted run waits `track.length × laps / 8 + 123` seconds for its presses, then the server races the locked line
with what it received. Re-simulations run one at a time in 120-tick slices so live rooms keep their 60 Hz steps. Cups
are deleted 30 days after their deadline (sweep every minute).

**Storage.** Postgres through `DATABASE_URL` (Neon Free, `sslmode=require`); tables `cups`, `cup_players`, `cup_runs` and
`cup_drafts`, created on start (`server/cup/postgres.ts`). `CUP_MEMORY=1` uses memory (tests, local play). Without
either, `/health.cup` is `null` and every cup route answers 503. NET-04.4 reuses this storage.

## Radio (LiveKit)

Source: `server/voice.ts`, room wiring in `server/duel-room.ts`, client in `src/duels/radio.ts`. Behaviour and release
history: [PRIVATE_DUELS › Roadster Radio](../PRIVATE_DUELS.md#roadster-radio).

**Configuration** (Render environment, values never in git): `VOICE_PROVIDER=livekit`, `LIVEKIT_URL` (must be
`wss://<project>.livekit.cloud` or `https://…`, with no path, port, query or credentials), `LIVEKIT_API_KEY`,
`LIVEKIT_API_SECRET`. Anything else turns Radio off, and `/health.voice` reports `off`.

**Grant token** (`liveKitVoice().grant`): an HS256 JWT signed with the API secret. Header `{alg: HS256, typ: JWT}`.
Claims: `iss` API key, `sub` identity, `nbf` = now in whole seconds, `exp` = `nbf` + 30, `metadata` the game seat id, and
`video {room, roomJoin: true, canPublish: false, canSubscribe: true, canPublishData: false, canUpdateOwnMetadata:
false}`. Every grant is listen-only; the mic is enabled later by an admin call. The client connects to
`wss://<project host>` with it.

**Admin calls** (Twirp `POST https://<host>/twirp/livekit.RoomService/<Method>`, JSON, `Authorization: Bearer <JWT>`,
2.5 s timeout, no redirects; the admin JWT has no `sub`):

| Method | JWT `video` | Body | Result |
| --- | --- | --- | --- |
| `UpdateParticipant` (mic on or off) | `{room, roomAdmin: true}` | `{room, identity, permission {canPublish, canSubscribe: true, canPublishData: false, canPublishSources: ['MICROPHONE'] or [], canUpdateMetadata: false}}` | 404 = not connected (false); other non-2xx throws |
| `DeleteRoom` (end of a generation) | `{roomCreate: true}` | `{room}` | 404 accepted |
| `RemoveParticipant` (leave, kick, cleanup) | `{room, roomAdmin: true}` | `{room, identity, revoke_token_ts: now + 2 s}` | 404 accepted; revokes tokens issued before the cutoff |

**In a room.** One Radio generation (24 hex digits) lasts from room creation until the room closes or the provider
fails. The LiveKit room is `rr-<roomId>-<generation>`, and each seat gets a random 24-hex-digit identity. A repeated
join within 28 s returns the same grant; after that, a new one. Messages (web protocol 12):

| Direction | Message | Fields |
| --- | --- | --- |
| client → room | `voice-join` | `{generation, request}` |
| room → client | `voice-grant` | `{url, token, identity, generation, request}` |
| client → room | `voice-mic` | `{generation, enabled, attempt}` (the sender only) |
| client → room | `voice-mute` | `{generation, target}`, host only, `target` a seat id or `all` |
| client → room | `voice-leave` | `{generation}` |
| room → client | `voice-state` | `{generation, kind: 'closed'}`, `{generation, kind: 'unavailable', request?}`, or `{generation, kind: 'mic', enabled, attempt?}` |

The current generation is offered to clients in the room view (`radio: {generation}`). NET-04.5 reuses the token
format and the admin calls unchanged, and carries these messages in a later native protocol version.

## `GET /health`

Built once at start in `server/index.ts` (inline, so the test rebuilds it from the same inputs and pins the source).
Open CORS, `no-store`.

| Field | Meaning |
| --- | --- |
| `ok` | Always `true` |
| `revision` | `RENDER_GIT_COMMIT` or `null` |
| `contract` | Release contract hash from `dist-server/contract.json` (`server/contract.ts`), or `null` unbundled; the release workflow redeploys when it differs |
| `protocol`, `physics`, `compiler` | Web duel protocol, `RULES.version`, `COMPILER_VERSION` |
| `tracks` | `{circuitId: version}` for the enabled venues |
| `venues` | Enabled room circuits: the three defaults plus `DUEL_EXTRA_VENUES` |
| `maxSeats`, `maxSeatsByCircuit` | Server ceiling (`DUEL_MAX_SEATS`, default 4) and per-circuit seats under the seat budget (`server/capacity.ts`) |
| `cup` | `CUP_PROTOCOL` (1) when cup storage works, else `null` |
| `voice` | `livekit` or `off` |

Web readers: `judgeHealth` (`src/duels/compatibility.ts`) compares `protocol`, `physics`, `compiler` and `tracks` with
the client's own, and reports "updating" when either side is ahead (a missing `protocol` counts as an outdated
server); Speed Cup is offered only when `cup === CUP_PROTOCOL`. The native client needs the same gate, with
`NET_PROTOCOL_V1`'s version in place of protocol 12 (NET-04.4 decides the field name).

## `GET /stats`

`ServerStats.snapshot()` (`server/stats.ts`). Open CORS, `no-store`, no secrets or player data; no client reads it. It is
read by people and capacity tools (`tools/public-smoke.mjs` prints it after a release; `tools/duel-audit/bench-soak.mjs`
and `profile-duel-rooms.mjs` diff it during capacity runs).

`ok`, `uptimeSeconds`, `readyMs` (process start to listening; includes a cold start), `rooms` and `roomSeats` by circuit,
`stepsLastMinute` and `stepsLastHour` per circuit (`samples`, `meanMs`, `medianMs`, `p95Ms`, `maxMs`, `behindMs`; the
hour also has `minutes`, and its `p95Ms`/`maxMs` are the highest minute values), `framesLastMinute`, `enqueueLastMinute`,
cumulative `totals` (`<circuit>:steps|frames|enqueue` → `{n, sumMs}`), `process` (CPU ms per second now and last hour,
event-loop lag p99, `cpuTotalMs`, `monotonicMs`, `lagResolutionMs`, `minutes`), optional `stallDiagnostics` (16 recent
`duel-stall` records while the lag monitor runs) and `tickBudgetMs` (16.667). NET-04.6 keeps these names so existing
capacity tools read the .NET server unchanged.

## What the fixtures prove and what they do not

**Verified by the test:** every cup route and every error reason the server sends today (the test also fails if a new
`CupError` reason appears without a fixture), exact bodies and headers with a fixed clock, cup-code, player-id and
token formats, the re-simulated finish times, the Radio JWT byte for byte, the admin call URLs, bodies and claims, the
refused Radio configurations, RoomVoice's grant and state messages, the pinned room message names, three `/health`
bodies read through `judgeHealth`, and the `/stats` field set. Six deliberate fixture mutations (a status, a finish time,
a JWT claim, a `/health` value, a pinned message name, a `/stats` value) each failed the test.

**Not covered (assumed from source reading):** the Postgres store (its own test needs `CUP_TEST_DATABASE_URL`), the
overdue-run sweep, real LiveKit Cloud behaviour (covered by the B24/B25 evidence in PRIVATE_DUELS), `/health` served
from the bundled server (`revision` and `contract` are `null` here), and the duel room's own Colyseus messages other
than Radio.
