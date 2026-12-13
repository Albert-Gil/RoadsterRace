# Service contract fixtures (U0.9)

Examples of the room server's reused services, for the Unity client and the future native server
(NET-04.4–NET-04.6). The contract itself is [`docs/unity/SERVICE_CONTRACTS.md`](../../../docs/unity/SERVICE_CONTRACTS.md).
`tests/unit/reference-services.test.ts` replays every file against the current server code. It needs no network beyond
`127.0.0.1`, no database, no LiveKit project and no secret.

| File | What it holds | How the test checks it |
| --- | --- | --- |
| `cup/scenarios.json` | Speed Cup HTTP exchanges in six scenarios: the full lifecycle (create, join, drafts, start, finish, watch, standings, deadline) and every error the server sends | Each request is sent to `cupHandler` (`server/cup/http.ts`) on a localhost socket with `MemoryCupStore` and a fixed clock; status, JSON body and headers must match |
| `cup/lines.json` | The drawn line used by the scenarios (`coastal-launch`, `[x, z, timeMs]`) and a 40-sample draft | Substituted for `${line:locked}` and `${line:draft}` |
| `radio/livekit.json` | A LiveKit grant token and the four provider admin calls, signed with a fake key and secret | `liveKitVoice()` (`server/voice.ts`) with a fixed clock and a stubbed `fetch` |
| `radio/room-messages.json` | Radio generation, grant and `voice-state` messages in a room, plus the pinned room message names | `RoomVoice` with a fake provider; message names pinned in `server/duel-room.ts` |
| `health.json` | Three `/health` bodies (public default, all venues, six-seat flag) and how the web clients read them | Built from the same inputs as `server/index.ts` (which cannot be imported), with its source pinned; read through `judgeHealth` |
| `stats.json` | A `/stats` snapshot | A fresh `ServerStats` fed fixed samples; process readings keep only their types |

## Placeholders

The server generates random cup codes, player ids, tokens, Radio generations and identities. Fixtures write them as
`${cup}`, `${player:A}`, `${token:A}`, `${generation}` and `${identity}`. In requests the test substitutes the values it
captured earlier in the scenario (each step's `capture` names the response path). In responses it replaces those
values with their names before comparing, then checks the formats listed in `scenarios.json` (`formats`).

## Regenerating

Requests, environments and inputs are authored by hand. Responses are recorded from the current code:

```
RECORD_SERVICE_FIXTURES=1 pnpm exec vitest run tests/unit/reference-services.test.ts
node tools/reference-manifest.mjs
```

Recording rewrites only the `response`, `expected`, `headers` and `preflight` fields (and `cup/lines.json` if it is
missing). Review the diff: a changed response is a contract change and needs `SERVICE_CONTRACTS.md` updated with it.
