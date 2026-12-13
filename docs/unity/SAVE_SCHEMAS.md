# U0.7 · Web save schema reference

What the web client stores on a device today: 15 localStorage keys, one sessionStorage key and one IndexedDB database,
as listed in the [reference manifest](../../fixtures/reference/manifest.json) (`saves`). Each has an example in
[`fixtures/reference/saves/`](../../fixtures/reference/saves/README.md), which `tests/unit/reference-saves.test.ts` loads
through the current reader. Versions: rules v22, compiler v21, contact rules v2, computer v4, circuit versions as in the
manifest. See the [approved scope](../plans/pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline).

**Documented only (owner Q34 A).** Nothing here commits the native app to reading web saves. Whether to transfer
anything is decided at U5. Records and tournaments are tied to rules and circuit versions, so a version change in Unity
invalidates them anyway, just as it does on the web.

**Version gates differ by save (U0.11a finding 5).** There is no single gate shared by every save:

- **Saved championship** (`roadster-race.tournament.v1`): the series must match the current rules, compiler and contact
  rules and every round's circuit version. A Solo Race tour also needs `computerVersion` equal to `COMPUTER_VERSION` (4);
  a Multiplayer tour has no CPU version and is not affected by a CPU change.
- **Time Trial records and ghosts**: the lap key is `trackId:trackVersion:rulesVersion:compilerVersion` (`lapRecordKey`).
  The CPU version and contact rules are not part of it, so a CPU-only change keeps every record.
- **Preferences, collection and challenge stamps**: only their own payload format version (or none) is checked. Rules,
  compiler, CPU and circuit versions never invalidate them.

- **Categories.** **Preferences**: player choices, kept across rule changes. **Progress**: collection, challenge
  stamps and a saved championship. **Records**: Time Trial fastest laps and ghosts. **Online identity**: server-issued
  tokens for rejoining a room or a cup. These are secrets of the device: never log, sync or export them. **Device**:
  diagnostics and test flags for this installation.
- **Failure rule shared by every reader.** A missing, damaged or incompatible value never stops the game. The reader
  falls back to defaults, drops the item or returns nothing, and every storage call is wrapped so that private browsing
  or a full disk leaves the game working with in-memory state.
- **Line numbers** refer to `main` at the U0.7 commit.

## Summary

| Key / store | Storage | Category | Payload version | Reader | Example |
| --- | --- | --- | --- | --- | --- |
| `roadster-race.preferences.v1` | local | preferences | 1 | `parsePreferences`, `src/presentation/race-settings.ts:18` | [json](../../fixtures/reference/saves/localStorage/roadster-race.preferences.v1.json) |
| `roadster-race.graphics.v1` | local | preferences | none | `loadGraphicsPreference`, `src/presentation/graphics.ts:19` | [json](../../fixtures/reference/saves/localStorage/roadster-race.graphics.v1.json) |
| `roadster.raceCamera` | local | preferences | none | inline, `src/main.ts:172` | [json](../../fixtures/reference/saves/localStorage/roadster.raceCamera.json) |
| `roadster.raceZoomFactor` | local | preferences | none | inline, `src/main.ts:173` | [json](../../fixtures/reference/saves/localStorage/roadster.raceZoomFactor.json) |
| `roadster-duel-coach-v1` | local | preferences | none | `CoachCards`, `src/duels/coach.ts:31` | [json](../../fixtures/reference/saves/localStorage/roadster-duel-coach-v1.json) |
| `roadster-race.tournament.v1` | local | progress | series 2 (tournament 1 accepted) | `parseTournament`, `src/presentation/tournament-storage.ts:62` | [json](../../fixtures/reference/saves/localStorage/roadster-race.tournament.v1.json) |
| `roadster-race.progression.v1` | local | progress | 1 | `parseProgression`, `src/presentation/progression-storage.ts:4` | [json](../../fixtures/reference/saves/localStorage/roadster-race.progression.v1.json) |
| `roadster-race.challenges.v1` | local | progress | 1 | `parseChallenges`, `src/presentation/challenge-storage.ts:4` | [json](../../fixtures/reference/saves/localStorage/roadster-race.challenges.v1.json) |
| `roadster-duel-seat-v1` | local | online identity | none | `savedSeat`, `src/duels/seat.ts:33` | [json](../../fixtures/reference/saves/localStorage/roadster-duel-seat-v1.json) |
| `roadster-duel-held-v1` | local | online identity | none | `heldSeats` via `heldSeat`/`latestHeldSeat`, `src/duels/seat.ts:43` | [json](../../fixtures/reference/saves/localStorage/roadster-duel-held-v1.json) |
| `roadster-cup-tokens-v1` | local | online identity | none | `loadTokens` (private), `src/cup/client.ts:46` | [json](../../fixtures/reference/saves/localStorage/roadster-cup-tokens-v1.json) |
| `roadster-race-graphics-v3` | local | device | none | `readRaceGraphics`, `src/ui/panels/settings.ts:40`, wrapped at `src/main.ts:423` | [json](../../fixtures/reference/saves/localStorage/roadster-race-graphics-v3.json) |
| `roadster.ownPredict` | local | device | none | inline, `src/main.ts:157` | [json](../../fixtures/reference/saves/localStorage/roadster.ownPredict.json) |
| `roadster.ownContactTrial` | local | device | none | inline, `src/main.ts:163` | [json](../../fixtures/reference/saves/localStorage/roadster.ownContactTrial.json) |
| `roadster-u010-benchmark` | local | device | schema 1 | [`loadRecord`](../../src/app/benchmark.ts) | [json](../../fixtures/reference/saves/localStorage/roadster-u010-benchmark.json) |
| `roadster-stale-build-reload` | session | device | none | `staleBuildRecovery`, `src/app/stale-build.ts:30` | [json](../../fixtures/reference/saves/sessionStorage/roadster-stale-build-reload.json) |
| `roadster-race-laps` / `laps` | IndexedDB v1 | records | record 1 | `validRecord`, `src/presentation/lap-storage.ts:9` | [json](../../fixtures/reference/saves/indexedDB/roadster-race-laps.laps.json) |

"Inline" and "private" readers cannot be imported into a test. Their examples are checked against the pinned source
text instead (owner Q-A A, see the [fixture README](../../fixtures/reference/saves/README.md)).

## Preferences

### `roadster-race.preferences.v1`

JSON `RacePreferences` (`src/presentation/race-settings.ts:11`), written by `savePreferences` (`:36`).

| Field | Type | Rule on read |
| --- | --- | --- |
| `version` | `1` | Any other value: the whole entry is replaced by defaults. |
| `laps` | integer | 1–6, else 2 (`DEFAULT_LAPS`). |
| `drivers` | array of `{ name, paint, badge? }` | Always read as four seats. Missing seats get `Player N` and the default paints `glacier`, `cobalt`, `solar`, `verdant`. `name` is cleaned by `cleanDriverName` (`src/core/driver-name.ts`); an empty name becomes `Player N`. `paint` must be one of the six paints or four reward finishes in `themes.ts`, else the seat default. `badge` is any string, kept as is (a reward or `cup-<id>` badge). |
| `circuitId` | string | Resolved by `findCircuit`: a registered id or URL alias (`tahoe` → `snowy-tahoe`); otherwise the default circuit `coastal-launch`. |
| `ghost` | boolean, optional | Time Trial ghost; only `false` turns it off. |
| `drawingMode` | `'sectors'` or `'whole'`, optional | Anything else means Auto (field omitted). |

Defaults: `{ version: 1, ghost: true, laps: 2, circuitId: 'coastal-launch', drivers: Player 1–4 }`. Preferences are kept
across rule changes, rematches and course changes (AGENTS.md: driver names and paints are presentation preferences).

### `roadster-race.graphics.v1`

JSON `{ choice, renderer }` (`GraphicsPreference`, `src/presentation/graphics.ts:14`), written by
`saveGraphicsPreference` (`:27`). `choice` is `auto`, `low`, `medium`, `high` or `ultra`, else `auto`. `renderer` is
`webgl2` or `webgpu`, else `webgl2`. The URL parameters `?graphics=` and `?renderer=` override the saved values. The
renderer switch is not ported to Unity (parity group D2, PAR-118, Q91) and Ultra comes after U6 (Q92).

### `roadster.raceCamera` and `roadster.raceZoomFactor`

Plain strings written together by `saveRaceCamera` (`src/main.ts:176`).

- `roadster.raceCamera`: `follow` or `course` (Settings › Race camera). Anything else means Follow, except in an
  automated browser (`navigator.webdriver`), where it means Whole course.
- `roadster.raceZoomFactor`: the Follow zoom as a factor of the circuit's default span, written rounded to three
  decimals. Any non-finite or non-positive value means 1. The older absolute key `roadster.raceZoom` is ignored.

### `roadster-duel-coach-v1`

JSON array of dismissed coach card ids: `invite`, `private-lines`, `pads`, `rematch` (`CoachId`,
`src/duels/coach.ts:8`). A damaged entry shows every card again. Settings can clear it (`CoachCards.reset`).

## Progress

### `roadster-race.tournament.v1`

JSON `SavedTournament` (`src/presentation/tournament-storage.ts:11`), written by `storeTournament` (`:71`). The key
kept its `.v1` name so legacy saves upgrade in place; the stored `state` is the series v2 format.

| Field | Type | Rule on read |
| --- | --- | --- |
| `state` | `SeriesState` (`src/core/series.ts:16`) or legacy `TournamentState` v1 (`src/core/tournament.ts:9`) | See below. |
| `drivers` | array of `{ name, paint, badge?, controller? }` | One per seat. `paint` must be a known finish. `controller` is optional: when omitted, the reader supplies the seat's controller (`controllerFor`, `src/core/session.ts`: `human` for every seat in Multiplayer, `human` for seat 0 and `computer` for seats 1–3 in Solo Race) and accepts the save; when present it must equal that value, otherwise the save is rejected (`src/presentation/tournament-storage.ts:52`). The restored driver always carries the supplied controller. Names are cleaned. |
| `options` | `{ mode, difficulty, seed }`, optional | `mode` `solo-race` or `multiplayer`, `difficulty` `easy`/`normal`/`hard`, integer `seed`. Missing means `{ multiplayer, normal, 1 }`. Solo Race needs exactly four seats. |
| `computerVersion` | integer | Solo Race only: must equal `COMPUTER_VERSION` (4), else rejected. |
| `cupId`, `cupVersion` | string, `1` | Kept only when the rounds are exactly that cup's circuits (`CUPS`, `src/core/progression.ts:7`). |
| `challengeId`, `challengeEligible` | `'frontier-champion'`, boolean | Kept only when the series matches the Frontier Champion configuration. |

`state` (series v2): `version: 2`, `rulesVersion`, `compilerVersion`, `contactRules` (optional; missing counts as
current), `seats` (`p0`…`pN-1`, 2–4 seats), `laps`, `table: 'local'`, `rounds` (2–12 `{ circuitId, trackVersion }`),
`results` (one per completed round, in order: `{ round, finishes: [{ seat, rank, finishTime }], points: { seat: n } }`),
optional `identity`.

On read, the series must match the current rules, compiler and contact rules, and every round's circuit version. Each
stored round is then replayed through `finalizeSeriesRound`, so ranks follow finish times at hundredths, ties share a
rank and skip the following places, and DNF finishes have `rank` and `finishTime` `null`. A v2 save whose stored
`points` differ from the recomputed 10/6/4/0 points is rejected. A legacy v1 state (`playerCount`, `points` as an array
by player) is converted by `fromTournamentV1`, and `loadTournament` writes the v2 form back. Any failure returns `null`;
Home then reports that the saved tour cannot continue (`incompatibleTournament`, `src/main.ts:665`).

### `roadster-race.progression.v1`

JSON `Progression` (`src/core/progression.ts:5`): `{ version: 1, medals: { <circuit id>: Medal[] }, cups: string[] }`.
Medals are `finish`, `clean` and `rival`, read back in that order; unknown medals are dropped. Circuit keys match
`^[a-z0-9-]{1,64}$` (at most 500 are read). `cups` keeps only known cup ids (`pacific`, `frontier`, `fleet`) in
catalogue order. Anything else gives the empty collection. Rewards (paints and badges) are derived from medal counts,
not stored. `ProgressionStore.record` merges with the stored value before writing, so two tabs never erase each other.

### `roadster-race.challenges.v1`

JSON `ChallengeProgress` (`src/core/challenges.ts:13`): `{ version: 1, completed: string[] }`. Only known challenge ids
(`fleet-explorer`, `alpine-precision`, `frontier-champion`) are kept, in catalogue order. `ChallengeStore.record` merges
before writing.

## Records

### IndexedDB `roadster-race-laps`, store `laps`

Database version 1, one object store `laps` with key path `key` (`src/presentation/lap-storage.ts:4`). Each value is a
`LapRecord` (`src/core/lap-replay.ts:7`):

| Field | Type | Rule on read (`validRecord`) |
| --- | --- | --- |
| `version` | `1` | Required. |
| `key` | string | `trackId:trackVersion:rulesVersion:compilerVersion` (`lapRecordKey`), for example `coastal-launch:8:22:21`. It must equal the key looked up, so a version change makes old records invisible. |
| `duration` | number > 0 | Lap time in seconds. |
| `frames` | array of `{ t, x, z, y, heading, thrust }` | At least two frames, `t` non-decreasing from exactly 0 to `duration` (within 1e-6), every number finite, `thrust` boolean. World metres, `y` is elevation, `heading` in radians. |

The recorder (`LapRecorder`) stores a frame every 1/30 s plus the interpolated finish crossing. `saveLap` keeps only the
fastest record per key. Records are cosmetic: ghosts never enter physics, contact or standings. If IndexedDB is
unavailable, records last for the session in memory.

## Online identity

These hold server-issued credentials. Unity must keep them in device storage only and never log or upload them.

### `roadster-duel-seat-v1`

Plain string: the Colyseus reconnection token of the last Private Race seat, `<room code>:<token>`. `savedSeat(code)`
returns it only for a matching room code. Written by `storeSeat` and removed by `forgetSeat` only if unchanged.

### `roadster-duel-held-v1`

JSON array of up to three `HeldSeat` (`src/duels/seat.ts:42`): `{ code, id, key, created, at, micOn? }`, most recent
first. `at` and `created` are epoch ms; entries more than 24 h old (`now - at`) are ignored. `micOn: true` keeps the
Radio microphone choice for that seat.

### `roadster-cup-tokens-v1`

JSON object `{ <cup id>: { player, token } }` (`Tokens`, `src/cup/client.ts:45`), one entry per Speed Cup created or
joined on this device. Any non-object or damaged value means no tokens.

## Device

### `roadster-u010-benchmark`

The temporary iOS benchmark uses the [`BenchRecord` schema](../../src/app/benchmark.ts). It stores the build ID,
device and launch details, race and circuit-load samples, and memory and thermal readings. The reader resumes
a matching build and schema or starts a fresh record. This save is scheduled for removal after U1.7.

### `roadster-race-graphics-v3`

JSON `{ online?, local? }`, each a `RaceGraphics` reading of the last online or local race's rendering
(`src/ui/panels/settings.ts:10`, extends `RaceFrameSample` in `src/presentation/race-sampler.ts:31`): frame counts and
p50/p95 frame times, tier history, render and CSS size, device pixel ratio, circuit name, car count, graphics choice,
renderer and capture time. `readRaceGraphics` checks each reading on its own; an invalid one leaves only its slot empty.
Diagnostics only; Unity has its own (U1.7).

### `roadster.ownPredict` and `roadster.ownContactTrial`

Test flags for online prediction (SYNC-01). `roadster.ownPredict` is `'0'` when `?ownPredict=0` turned owner prediction
off (default on; `?ownPredict=1` removes it). `roadster.ownContactTrial` is `'1'` when `?ownContact=1` turned predicted
contact on (default off; read only while prediction is on).

### sessionStorage `roadster-stale-build-reload`

Epoch ms of the last automatic reload after a newer web build was deployed, as a string. A failed scenery chunk within
60 s of it does not reload again. Web-only plumbing; not ported (parity group D1, Q90).
