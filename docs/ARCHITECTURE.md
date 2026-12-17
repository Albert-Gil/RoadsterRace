# Architecture (current)

A short map of how Roadster Race is built today, for any agent starting work. Detailed rules are in `AGENTS.md`;
feature documents are in `docs/`; the audit behind this page (2026-11-28) is §2 of
[`plans/pending/private-multiplayer-2.md`](plans/pending/private-multiplayer-2.md). Update this page when a change
alters a boundary below.

```
GitHub Pages: static client (Vite, Babylon.js, DOM/CSS UI) ──WebSocket (Colyseus 0.18)──► Render web service (Node 24)
       src/main.ts, src/app, src/ui, src/presentation                                     server/index.ts, DuelRoom
       src/duels (online client), src/cup (Weekend Cup client)  ──HTTPS /health /stats /cup──►  server/cup ──► Neon Postgres
       src/core (simulation, shared by both sides) ◄─────────────── same code ──────────────►  src/core
iOS test app: the same client packaged with Capacitor (ios/, docs/IOS_APP.md)
```

| Layer | Responsibility | Key files | Must not |
| --- | --- | --- | --- |
| `src/core` | Tracks, route compilation, 60 Hz fixed-step simulation, contacts, races, series v2 for local tournaments and online Grand Prix, CPU drivers | `simulation.ts`, `stepping.ts`, `local-race.ts`, `route.ts`, `series.ts`, `tracks/` | Import rendering, DOM, assets or themes |
| `src/content` | Circuit registry (ids, names, artwork) | `circuits.ts` | — |
| `src/presentation` | Babylon scene, vehicles, landscapes, themes, graphics tiers, setup screens | `scene.ts`, `vehicle.ts`, `themes.ts`, `race-setup.ts`, `setup-parts.ts` | Change results |
| `src/ui`, `src/app`, `src/input` | Panels, controls, shell, input ownership, test clock | `ui/panels/*`, `app/*`, `input/*` | — |
| `src/main.ts` | App state machine for local play; glue for online and cup sessions | `main.ts` | — |
| `src/duels` | Online room client: protocol (versioned, Babylon/Colyseus-free), paddock UI, playback, own-car display | `protocol.ts`, `client.ts`, `paddock.ts`, `screen.ts`, `playback.ts` | Hold authoritative state |
| `src/cup` | Speed Cup client and shared protocol (player-facing name; was Weekend Cup) | `client.ts`, `protocol.ts` | — |
| `src/online` | Room rules as a pure state machine (phases, seats, host, lines, votes, reservations; plan B08) | `room-machine.ts` | Touch sockets, timers or the simulation |
| `server` | Authoritative rooms: `DuelRoom` adapts messages to `RoomMachine` commands, runs `LocalRace`, broadcasts 20 Hz frames; capacity, join limits, `/health`, `/stats`, cup API | `duel-room.ts`, `capacity.ts`, `stats.ts`, `join-limiter.ts`, `cup/*` | Trust client physics |
| `tests` | Unit (Vitest), browser (Playwright), duel suite (real room server) | `tests/unit`, `tests/browser`, `tests/duels` | — |
| `tools` | Builds, bakes, benchmarks, release checks, deploy hook caller | `duel-audit/*`, `deploy-duel-server.mjs`, `public-smoke.mjs` | — |

Online protocol: `DUEL_PROTOCOL` 13 (`src/duels/protocol.ts`). The host of a private room can kick any other seat; that guest loses the seat and cannot reconnect. Room phases lobby → drawing → staging → countdown → racing →
results (→ lobby on Back to lobby or Restart for another race; rules in `src/online/room-machine.ts`); full-state quantized frames every third tick; per-seat cooldown and ability-result messages; 30 s reconnect, then an Away seat its device rejoins with a per-seat key (B18a; `server/duel-room.ts` `heldBy`, `src/duels/seat.ts`).
Grand Prix reserves admission capacity for its heaviest scheduled circuit. `/stats` reports the circuit the room is on.
The server publishes the intermission deadline, per-race points, standings movement and frozen driver identities.
Roadster Radio (`server/voice.ts`) issues listen-only grants for the whole open room, races included (owner 2026-12-09); clients automatically join muted and opt in to speaking. Revocation retries run separately from the race. Production Radio stays off pending release evidence.
Version gates: physics (`RULES.version`), compiler (`COMPILER_VERSION`), per-track versions, release contract hash.

Release: `.github/workflows/pages.yml` runs unit, browser, duel and per-circuit checks, deploys Pages, redeploys the
Render service only when the server contract hash changes, then smoke-tests create/join on the live site. Pushes to
`main` that change only `AI_HANDOFF.md`, `docs/`, `dotnet/` or `unity/Assets/` skip it and the Capacitor IPA build (CI-01);
the release-tree filter in its deploy job must list the same paths. Server flags
are Render environment variables (`DUEL_EXTRA_VENUES`, `DUEL_MAX_ROOMS`, `DUEL_CAPACITY`, `DUEL_WEIGHTS`,
`DATABASE_URL`); secrets never enter the repository.

Scalability notes and thresholds for future growth: plan §4 and §10.

## Target architecture (owner decision, 2026-12-01)

The existing diagram is the current test architecture, not the final product. Unity/C# will replace the playable Babylon/Capacitor clients, targeting iPhone/iPad first and Android second. Keep shared data, rules, fixtures and wire contracts portable; validate the C# core against reference results. Retain or adapt the authoritative Node backend and storage unless evidence warrants a separate migration. See [native migration](plans/pending/native-unity-migration.md); no code or deployment changes are implied.
