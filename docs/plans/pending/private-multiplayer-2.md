# Private Multiplayer 2.0 — architecture, scalability and development plan

Status: **approved 2026-11-29; Phase 0 partly done** (baseline: `docs/benchmarks/2026-11-29-baseline.md`; B02/B03
remainders are B02b/B03b). Reviewed 2026-11-29 by ChatGPT/Codex (`docs/reviews/2026-11-29-chatgpt-private-multiplayer-2.md`,
changes in §18). **B27 done** (§6.1, protocol 5); **B28b done** (§6.2; owner reading recorded 2026-12-02: jumpiness is not client FPS). **Phase 1 started:**
B05 changes 1–3 and O6 done (`docs/benchmarks/2026-11-30-o6-car-pairs.md`); **B05–B13 done except B02b/B03b** (six-seat rooms work behind `DUEL_MAX_SEATS`, default 4); B31 done (`/stats` process CPU, lag, seats, frame time); B02b and B03b done; B14 runbook ready (owner-run); B15–B22 and B18a done (protocol 10); B19 4.1 done; next B19 4.2–4.4 (screens, screenshots) and B18a (seat keys, Rejoin). Owner
questions: §16 Q9–Q14.
Docs-only commit on `main` (the repository uses `main` only; agents take turns — see `AGENTS.md`).

Evidence labels used throughout: **[V]** verified in this repository or by a measurement in this session (file, function
or command given); **[H]** historical claim from an existing document, not re-measured; **[A]** assumption; **[E]**
external fact from a vendor page (link in §17), true as of 2026-11-28.

---

## 1. Executive summary

**What exists is stronger than the brief assumes.** Private Duels already has a server-authoritative room with a phase
machine (lobby → drawing → countdown → racing → results → rematch), a persistent room across races, sequence-numbered
idempotent commands, a 30 s reconnect window, host migration on leave, tick-based countdowns, a jitter buffer with
clock-offset estimation, typed errors, version gating, a weighted capacity limit and `/stats` telemetry [V]. Most of
Phase 3 of the brief is *refinement*, not new architecture.

**Two premises of the brief are wrong and change the plan:**
1. *There is no Grand Prix in online multiplayer and no public multiplayer.* `grep -ri "grand prix"` over `src/`,
   `server/`, `docs/`, `tests/` finds nothing [V]. Championship code exists only as the **local Tournament**
   (`src/core/tournament.ts`, 37 lines, pure) and the asynchronous **Weekend Cup** (`server/cup/*`, Neon) [V]. A Private
   Grand Prix therefore means *generalizing the local Tournament core and running it inside the room server* — not
   "sharing the public GP engine".
2. *Car-to-car contact is not the scaling bottleneck.* Contacts are all-pairs (`src/core/stepping.ts`, O(n²) pairs × 4
   passes × 2 substeps) but step time grows almost **linearly** with cars: 8 cars cost 2.3–2.5× 4 cars on every circuit
   measured [H, §4.1; the Phase 0 baseline gives 1.9–2.8× across circuits and starts, V]. The profile is dominated by per-car **static track queries** — `locateRoad`
   (`src/core/elevation.ts`) ~36 %, polyline projection (`src/core/geometry.ts`) ~21 %, `barrierContact`
   (`src/core/barriers.ts`, linear over all 344 LAX barriers) ~15 %; `vehicleContact` ~3 % [V, §4.2]. Static track
   queries are the optimization that matters, at every player count; `nearest.ts`/`elevation.ts` already have grids,
   so the work extends them and starts from a profile of the circuits that will get six seats (§9 O1, review 2026-11-29).

**Hard blockers for 5–8 players (verified):**
- The 16 m start gate fits exactly **4 cars per row** on all ten circuits (2.91 m car + 0.45 m gap) [V, §4.4]. Five or
  more cars need a second row, which contradicts the owner rule "every car the same distance behind the line"
  (AGENTS.md). **Owner decision Q1: two rows of up to four, back row rotating every race and Grand Prix round.**
- `LocalRace` throws for more than four cars (`src/core/local-race.ts:93`); `staggeredGrid` assumes ≤ 8 slots;
  `maxClients = 4` (`server/duel-room.ts`); `MAX_SEATS = 4` (`src/duels/screen.ts`); theme `players` palettes have four
  colours and the renderer **crashes on a fifth car** (`VehicleView.setTheme` → `theme.players[4]` undefined,
  `src/presentation/vehicle.ts:214`) [V]; CSS identity rules exist only for `data-car` 0–3 (`src/style.css:242`);
  `shell.ts` creates four labels and pads [V].
- Client draw calls grow ≈ 15 per car (Newport, Low tier, drawing phase: 57 / 102 / 131 / 160 for 1 / 4 / 6 / 8 cars,
  13 meshes and ~10.1 k triangles per car) against the existing 150-call budget for a four-car race [V, §4.3].
- Render Free gives the room server 0.1 CPU [E]. A six-car LAX room needs ~2.8 ms per 16.7 ms tick on this machine
  (~17 % of a core) before network fan-out [V]; even today's four-car LAX room exceeds 10 %. **Owner decision Q3: stay
  on Free.** Rooms of more than four seats are therefore offered only on circuits light enough to fit the per-room
  seat budget (initially Newport Island, Golden Gate and LA Nights), one such room at a time, until measurements on the
  Free instance say otherwise.

**Recommendations, in priority order:**
1. **Phase 0–1 first** (baseline harness for 2–8 seats; static-geometry spatial index with byte-identical results;
   generalize player-count constants; multi-row grid; extract a pure room state machine from `duel-room.ts`; cut per-car
   draw calls). These pay off for current 4-seat rooms too.
2. **Six-seat rooms behind a server flag** (`DUEL_MAX_SEATS`, advertised in `/health` per circuit), host-chosen
   capacity 2–6, capacity weighting by seats, protocol 6, on the Free instance (Q3): more than four seats only where
   `weight × seats / 4 ≤ DUEL_SEAT_BUDGET` and at most `DUEL_LARGE_ROOMS` (1) such rooms. The owner approved public six seats on 2026-12-03 before Gate B qualification; Gate B failed on Free on 2026-12-06 and the owner returned every circuit to four seats (`DUEL_MAX_SEATS` removed). Six seats return only after Gate B passes on the target host.
3. **Lifecycle refinements** (loading/staging gate, server drawing deadline, intermission deadlines, graceful shutdown).
4. **Private Grand Prix** on a generalized `core/tournament.ts` (seat-keyed, DNF-aware, 2–8 drivers, one points module).
5. **Roadster Radio** as an independent, flag-gated subsystem on LiveKit Cloud's free Build plan (Q4), in the
   lobby and post-race Results (Q12), with grants stopped at the boundary and **server-side** participant removal at
   gameplay phases (failure guarantee: Q13). Never P2P mesh at 8 participants.
6. Seven and eight seats, and multi-process scaling, only when measurements cross the thresholds in §10.

**What not to do now:** delta snapshots, binary custom codecs, car-car broad phase, Redis, message brokers,
microservices, Kubernetes, regional deployment, room persistence in Postgres. Each has a stated trigger in §9–§10.

---

## 2. Current architecture (verified)

```
GitHub Pages (static Babylon client, Vite)            Render web service (Free, Oregon)          Neon Postgres (Free)
┌──────────────────────────────┐   WebSocket (Colyseus 0.18)   ┌─────────────────────────────┐   postgres.js   ┌─────────┐
│ main.ts (app shell, 1100 l.) │◄────────────────────────────►│ server/index.ts             │◄───────────────►│ cups,   │
│ src/duels/client.ts (322)    │  room/frame/ability/...       │  DuelRoom (duel-room.ts 283)│                 │ players,│
│ src/duels/paddock.ts (447)   │                               │  /health /stats /cup/*      │                 │ runs    │
│ src/duels/playback.ts        │   HTTPS JSON /cup/*           │  CupService (server/cup)    │                 └─────────┘
│ src/cup/client.ts            │◄────────────────────────────►│  JoinLimiter, capacity      │
│ src/core/* (shared sim)      │                               │  src/core/* (same sim)      │
└──────────────────────────────┘                               └─────────────────────────────┘
```

| Area | What exists | Where |
| --- | --- | --- |
| Shared simulation | 60 Hz fixed step, two substeps, all cars integrate then contacts resolve (Jacobi, 4 passes), then progress is credited. Same code on client (local play, cup replays) and server | `src/core/stepping.ts` `stepRacers`, `src/core/simulation.ts`, `src/core/local-race.ts` |
| Determinism guard | `pnpm test:legacy` compares race results against a baseline commit | `tools/check-legacy-handling.mjs` [V by name], AGENTS.md |
| Room server | One Node process, Colyseus 0.18.29, `DuelRoom` per room, `setTimestep` 16.7 ms per room, accumulator capped at 250 ms (`stats.recordBehind`) | `server/duel-room.ts` `advance` |
| Room phases | `lobby → drawing → countdown (180 ticks) → racing → results`; rematch vote (`core/rematch-vote.ts`) → drawing or straight to countdown | `DuelRoom.onCreate`, `startRace`, `checkVotes` |
| Join rules | Join only in lobby (`room-started`), version check (`compatible`), invite stamp (`since`), max 4 clients, 30 msg/s per client | `onAuth`, `onJoin`, `maxClients`, `maxMessagesPerSecond` |
| Commands | Ability commands with round, sequence and observed tick; duplicates and stale (>60 ticks) rejected; private `ability-result` reply | `onMessage('ability')`, `settleAbilities` |
| Lines | Stroke validated (`readStroke`: ≤16384 points, bounded coords/time/length), compiled server-side, 800 ms upload limit | `lockLine` |
| Snapshots | Full state every 3rd tick (20 Hz), 24 quantized ints per car + standings + events, msgpack via Colyseus `broadcast` (encoded once, same bytes to every client) | `src/duels/protocol.ts` `packFrame`, `DuelRoom.frame`, Colyseus `broadcastMessageType` |
| Private state | Each seat's cooldowns sent only to that seat, only when changed | `sendCooldowns` |
| Reconnection | `allowReconnection(c, 30)`, seat kept, `sync` resends view, own line, frame, cooldowns; tab token in `sessionStorage` | `onDrop`, `onReconnect`, `src/duels/seat.ts` |
| Host | First joiner; migrates to a connected seat on leave (not on drop) | `onLeave` |
| Cleanup | Room disposes after 15 min idle outside a race; race forcibly ends at 15 min (DNF) | `advance`, `withdraw` |
| Capacity | `DUEL_MAX_ROOMS` (2) and weighted `DUEL_CAPACITY` (9.2 Newport-room units, per-circuit 4-car weights); 30 creations/min | `server/capacity.ts`, `onCreate` |
| Abuse limits | Failed joins per IP limited (10/min) ahead of Colyseus | `server/join-limiter.ts` |
| Telemetry | `/stats`: per-circuit step median/p95/max per minute, last hour, `behindMs`, rooms open, cold-start `readyMs`; one log line per circuit per minute | `server/stats.ts` |
| Client sync | 100 ms interpolation buffer by server tick; origin from least-delayed arrival (min filter, slow decay); ≤50 ms extrapolation; own car drawn ahead by measured one-way delay | `src/duels/playback.ts`, `src/duels/own-car.ts` |
| UI | Paddock dialog (Race Setup frame since a66e2e6), DOM-free screen model | `src/duels/paddock.ts`, `src/duels/screen.ts`, `src/presentation/setup-parts.ts` |
| Weekend Cup | Async 3-circuit cup, server re-simulates counted runs, Neon (3 tables, `postgres` pool max 3), in-memory store for tests, sweep every 60 s | `server/cup/*`, `src/cup/*` |
| Local Tournament | 2–12 rounds, 2–4 drivers, points 10/6/4/0, tie rules, versioned saves | `src/core/tournament.ts`, `src/presentation/tournament-ui.ts` |
| Feature flags | Server env only: `DUEL_EXTRA_VENUES` (7 circuits live since 2026-11-29), `DUEL_MAX_ROOMS`, `DUEL_CAPACITY`, `DUEL_WEIGHTS`, `CUP_MEMORY`, `DATABASE_URL`; client reads `/health` | `server/duel-room.ts` `duelTracks`, `server/index.ts` |
| Release | GitHub Actions `pages.yml`: unit (3 shards), private-duels browser suite, 4 browser groups, verify per circuit, deploy Pages, redeploy Render via hook only if the server contract hash changed, public smoke (create + join on the live site) | `.github/workflows/pages.yml`, `tools/deploy-duel-server.mjs`, `tools/public-smoke.mjs` |
| Rollback | Revert on `main` and re-run release; server flags change in the Render dashboard (restart) | [V by workflow], no scripted rollback |
| Auth | None (no accounts). Room access = 6-char word+digit code + invite stamp; cup access = per-cup player token (hashed in DB) | `src/duels/codes.ts`, `server/cup/service.ts` |
| Tests | 113 unit files, 57 browser specs, 7 duel specs (19 tests); benchmark tools `tools/benchmark-private-duels.mjs`, `tools/duel-audit/*` (real server + SDK clients + latency proxy + browser profiling) | `tests/`, `tools/` |

**Strengths to preserve:** one simulation for local, online and cup verification; protocol independent of Babylon and
Colyseus objects (AGENTS.md); quantized compact frames; server-side line compilation; version/contract gating with the
"Online play is updating" flow; existing measurement harness.

**Weaknesses (detail in §3):** `duel-room.ts` mixes transport, domain rules and timers in one class (hard to extend
with formats/GP); player count hard-coded in seven places; no server-side drawing deadline or loading gate; host stays
host while disconnected; no graceful shutdown; Node single thread per process caps one server at ~1 core; per-car
static-geometry queries are linear scans.

---

## 3. Technical debt and bottleneck register

Severity: impact on the 2–8 seat goal. Cost: XS < 1 h, S ≤ ½ day, M ≤ 2 days, L > 2 days.

| # | Finding | Evidence | Severity | Cost | Remedy (phase) |
| --- | --- | --- | --- | --- | --- |
| D1 | Static track queries are linear scans per car per substep (barriers, centerline projection, road location allocations) | Profile §4.2; `barrierContact` loops `track.barriers`; `projectToPolyline` loops all points | **High** (CPU on heavy circuits, any seat count) | M | Uniform-grid index built once per `TrackDefinition`, windowed projection with progress hint; preserve candidate order → identical results (P1.1) |
| D2 | Four-player limit hard-coded in 7 places; renderer crashes on car 5 | §1 list | **High** (blocks 5–8) | S–M | One `SEAT_LIMITS` module; palettes and CSS by index (P1.2) |
| D3 | Start grid fits 4 per row; staggered fallback assumes ≤ 8 | §4.4; `staggeredGrid` `rows = 4 - floor(slot/2)` | **High** | M | Multi-row grid per owner rule Q1 (P1.3) |
| D4 | Per-car draw calls ≈ 15 (13 meshes) | §4.3 | **High** for 6–8 on phones | M | Merge static car sub-meshes; keep paint as one material; verify budget (P1.5) |
| D5 | `DuelRoom` mixes transport, rules and timers; adding formats/GP would grow it | `server/duel-room.ts` 283 lines, phase logic in message handlers | Medium | M | Extract pure `RoomMachine` (expand → migrate → contract), same protocol (P1.4) |
| D6 | No server drawing deadline (host removes manually after 90 s); no loading gate (late loaders join mid-race) | `DRAWING_GRACE_SECONDS`, `sceneReady` client-only | Medium (8 remote players amplify waiting) | S | Server deadlines and `staging` phase (P3) |
| D7 | Host keeps authority while disconnected (up to 30 s) | `onDrop` does not migrate | Low–Medium | XS | Migrate on drop after grace; return on reconnect (P3) |
| D8 | No graceful shutdown: a deploy restart ends every race | No SIGTERM handler in `server/index.ts` | Medium | S | Drain: refuse new rooms, finish races up to a bound, notify (P3) |
| D9 | Two inconsistent points tables (Tournament 10/6/4/0, Cup 10/6/4/3/2/1) | `core/tournament.ts`, `cup/protocol.ts` | Low (correctness of GP) | XS | One `core/points.ts` (P5) |
| D10 | Tournament core is index-keyed, 2–4 only, requires every driver to finish | `createTournament`, `finalizeRound` | Medium (blocks GP) | S | Seat-keyed, DNF/withdrawn, 2–8 (P5) |
| D11 | Broadcast fan-out: 0.45–0.77 ms per 4-seat frame on the Windows PC [H], but 0.12–0.17 ms (0.03–0.06 ms per recipient) on Linux in Phase 0 [V] | baseline §2 | Low | — | None now; recheck at 5–8 seats after Phase 1 (§9 O4) |
| D12 | One Node process ≈ one core; each room has its own 16.7 ms timer | `setTimestep` per room | Low until > ~50 % of a core | L | Multi-process with room-code routing, thresholds §10 |
| D13 | `main.ts` 1100 lines owns duel/cup session glue | `openDuel`, `openCup`, `receiveDuelFrame` | Low (maintainability) | M | Extract `online-session.ts` when GP adds a third flow (P5), not before |
| D14 | Benchmarks live in two places with different method | `tools/benchmark-private-duels.mjs`, `tools/duel-audit/*` | Low | S | One runner with a players axis, JSON results under `docs/benchmarks/` (P0) |

Not debt (checked and kept): quantized full-state frames (§9 O3), the min-filter clock offset (`playback.ts`), Colyseus
(maintained, small API surface used), Neon for cups.

---

## 4. Scalability assessment

### 4.1 Simulation cost per room versus cars [H — historical, superseded by the Phase 0 baseline]

The current reference is `docs/benchmarks/2026-11-29-baseline.md` §1 (runner `tools/duel-audit/bench-seats.mjs`,
3 laps × 3 reps, pack and varied starts). This table used an earlier 1,800-tick probe and is kept for history; its
payloads (165–507 B) differ from the baseline's (171–520 B) because the workload differs (review finding 1).

Command: `npx tsx docs/plans/pending/private-multiplayer-2-evidence/seat-scaling.ts <circuits> 1800` — builds `RaceSimulation` per car on
the circuit's practice line (every car the same line, two-row grid four abreast — collision-heavy, near worst case),
calls the real `stepRacers`, packs a frame every 3rd tick with the real `packFrame` and Colyseus `getMessageBytes`.
Machine: this cloud sandbox, 2 vCPU, Node 22.23 [A: CPU model unknown; use ratios, not absolutes].

| Cars | Newport mean / p95 ms | Golden Gate | Snowy Tahoe | LAX | Frame bytes | KB per client per min |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | 0.07 / 0.10 | 0.10 / 0.14 | 0.36 / 0.52 | 0.47 / 0.65 | 110 | 129 |
| 2 | 0.14 / 0.22 | 0.19 / 0.29 | 0.73 / 1.10 | 0.89 / 1.16 | 165 | 193 |
| 4 | 0.27 / 0.44 | 0.42 / 0.63 | 1.63 / 2.61 | 1.82 / 2.26 | 275 | 321 |
| 6 | 0.47 / 0.71 | 0.67 / 0.94 | 2.41 / 3.51 | 2.78 / 3.44 | 392 | 461 |
| 8 | 0.68 / 0.97 | 0.97 / 1.32 | 3.46 / 5.22 | 3.75 / 4.53 | 507 | 593 |

Findings: cost per car is constant per circuit (≈ 0.07–0.12 ms light, 0.35–0.47 ms heavy); the O(n²) contact term is
small up to 8 cars. Frame size grows ~57 B per car; an 8-car frame is ~80 kbit/s per client. Packing costs 15–30 µs per
frame. Ratios agree with `server/capacity.ts` weights [H].

### 4.2 Where the time goes [V]

`node --cpu-prof` on a six-car LAX race (344 barriers, 1102 centerline points), self time:
`elevation.ts` (`locateRoad` + closure) 36 %, `geometry.ts` (projection, `get` accessors) 21 %, `barrierContact` 13 %,
GC 4 %, `projectToPolyline` 2.6 %, `vehicleContact` 2.2 %, `stepRacers` 1.2 %.

### 4.3 Client rendering versus cars [V]

Dev build, Newport, Low tier, drawing phase, SwiftShader (relative numbers only): draw calls 57 / 72 / 102 / 131 / 160
for 1 / 2 / 4 / 6 / 8 cars; each car 13 meshes, 10 112 triangles. Racing adds effects (thrust, sand, shadows) under the
existing 150-call four-car budget (`tests/browser/car-effects-budget.spec.ts`). Projection: six cars ≈ 180, eight ≈ 210
in a race → over budget without D4. Interpolation cost per frame is O(cars) and negligible.

### 4.4 Start grid capacity [V]

`startGate(track).width` is 16 m on all ten circuits; `startingGrid` keeps ≥ `carWidth + 0.45` = 3.36 m between car
centres inside `(width − carWidth)/2 − 0.2` of centre → **4 cars per row** everywhere. Rows are `carLength + 0.5` =
7.38 m apart (`gridPose`).

### 4.5 Scaling laws

| Quantity | Law | Note |
| --- | --- | --- |
| Server CPU per racing room | a·n (sim, track-dependent a) + b·n (fan-out at 20 Hz) + c·n² (contacts, small) | b from audit ≈ 0.11–0.19 ms per recipient per frame [H] |
| Server CPU per lobby/drawing room | ≈ 0 between messages; line compile once per seat per round (~ms) | `compileRoute` cost measured in audit [H] |
| Egress per room | n recipients × (110 + 57·(n−1)) B × 20 Hz | ≈ n² growth: 4 seats 22 KB/s, 8 seats 81 KB/s |
| Memory per room | O(n) small (states, last frames); routes ≤ 16384 samples per seat | [A] < 2 MB per room |
| Many rooms | Linear in racing rooms on one event loop; one process ≤ 1 core | D12 |
| Voice | SFU: each participant uploads 1, downloads n−1 streams; mesh: n−1 up and n−1 down | §8 |
| Database | Zero queries during races (rooms are memory-only); cups: a few queries per action | [V] `server/cup/*` |

### 4.6 Illustrative concurrency model (not validated; do not use for sizing)

Superseded for process sizing until refitted with separate simulation and broadcast terms from B02b/B31 measurements
(review finding 4). It still shows the order of magnitude of the stages in §10.

Assumptions [A]: average room 4 seats (6 once enabled); 40 % of connected users are in countdown/racing, the rest in
lobby, drawing or results; average circuit costs 3× Newport (mean of the seven circuits now online, from
`MEASURED_WEIGHTS`); 1 core of this sandbox; fan-out 0.19 ms per recipient per frame; per process target ≤ 60 % of a
core; voice used by 30 % of users only while not racing. CPU ≈ racing rooms × (60 × step + 20 × fan-out).

| CCU | Racing rooms (4 seats) | Cores now | Cores after P1.1 (target −45 %) | Node processes (≤ 0.6 core each) | Game egress | Voice egress (SFU, 32 kbit/s Opus, 30 % × 60 % in lobby) |
| --- | --- | --- | --- | --- | --- | --- |
| 50 | 5 | 0.32 | 0.18 | 1 (Free cannot; Starter 0.5 CPU borderline) | 1.1 Mbit/s | ~0.9 Mbit/s |
| 100 | 10 | 0.63 | 0.35 | 1 (1 CPU instance) | 2.2 Mbit/s | ~1.7 Mbit/s |
| 500 | 50 | 3.2 | 1.8 | 3–6 | 11 Mbit/s | ~9 Mbit/s |
| 1 000 | 100 | 6.3 | 3.5 | 6–11 | 22 Mbit/s | ~17 Mbit/s |
| 5 000 | 500 | 32 | 18 | 30–53 + routing | 110 Mbit/s | ~86 Mbit/s |
| 10 000 | 1 000 | 63 | 35 | 60–105 + routing, regions | 220 Mbit/s | ~170 Mbit/s |

Read it as: **one Render Starter/Standard process covers the realistic near term** (tens of concurrent users);
multi-process routing becomes necessary somewhere between 100 and 500 CCU; beyond ~1 000 CCU regions and an external
registry are justified. Every row must be re-derived from Phase 0 measurements on the actual Render instance.

---

## 5. Target architecture

Principle: keep one authoritative process per room, keep the shared simulation, and split `DuelRoom` into a transport
adapter around pure, testable domain modules. Add subsystems beside the room, never inside the tick.

```
                 ┌──────────────────────────── Room server process (Node, Colyseus) ───────────────────────────┐
 client ──WS────►│ DuelRoom (transport adapter: messages ⇄ commands, broadcast, timers, reconnection)            │
                 │   │ commands/events                                                                         │
                 │   ▼                                                                                         │
                 │ RoomMachine  (pure: phases, seats, host, readiness, deadlines, format)   src/online/room-*.ts  │
                 │   ├── RaceSession  (LocalRace + abilities + frames)                     reuse core/local-race │
                 │   ├── Series       (single race | Grand Prix: schedule, results, points) generalized core/tournament │
                 │   └── VoicePolicy  (which phases allow voice; grants/revokes)            src/online/voice-policy │
                 │ Capacity (seats × circuit weight), Stats, JoinLimiter, CupService (HTTP)                     │
                 └──────────────┬───────────────────────────────────────────────┬────────────────────────────┘
                                │ server-side token mint + permission updates    │ (cups only)
                                ▼                                                ▼
                       Managed SFU (voice)                                 Neon Postgres
```

Module boundaries:

| Module (new or changed) | Responsibility | Must not |
| --- | --- | --- |
| `src/core/seat-limits.ts` (new) | `MIN_SEATS = 2`, `ARCH_MAX_SEATS = 8`, default offered max 4 → 6 by flag | import presentation |
| `src/core/local-race.ts` | Accept 1–`ARCH_MAX_SEATS` cars; multi-row grid | — |
| `src/core/nearest.ts`, `elevation.ts`, `barriers.ts` (extended) | Existing segment grid and progress bins; barrier candidate filtering added per §9 O1 | change results |
| `src/core/points.ts` (new) | Points tables (local tournament, online GP, cup) | — |
| `src/core/tournament.ts` | Seat-keyed series, DNF/withdrawn, 2–8 | depend on rooms |
| `src/online/room-machine.ts` (new, shared types) | Pure state machine: `apply(state, command, now) → {state, effects}` | touch sockets, timers, Babylon |
| `server/duel-room.ts` | Adapter: decode/validate messages, run machine, schedule deadlines, broadcast, reconnection | own game rules |
| `server/voice.ts` (new) | Provider adapter: mint short-lived room-scoped tokens, revoke publish | block the tick; be required for play |
| `src/online/voice-client.ts` (new, lazy chunk) | Join/leave, mic, mute, deafen, speaking, volume | load before opt-in |
| `src/duels/paddock.ts`, `screen.ts` | Render screen model for 2–8 seats, formats, staging, podium | hold authoritative timers |

### 5.1 Room state machine (proposed)

```
            create           host Start (≥2 seats, all connected)           all lines locked or deadline
  (none) ─────────► LOBBY ─────────────────────────────────► DRAWING ───────────────────────────────► STAGING
                     ▲  ▲                                       │ <2 seats left                          │ all loaded or
                     │  └───────────────────────────────────────┘                                        │ staging deadline
                     │                                                                                   ▼
                     │ host: back to lobby / series complete      RESULTS ◄──── race finished ──── COUNTDOWN ─► RACING
                     │                                              │  vote / intermission deadline        (180 ticks)
                     └──────────────────────────────────────────────┤
                                       next race, same lines ───────► STAGING
                                       next race or GP round needing lines ─► DRAWING
                 any phase: idle 15 min outside a race → CLOSED; race > 15 min → remaining cars DNF
```

Voice phases: **every phase of an open room** (owner 2026-12-09, replacing Q12's lobby and Results, §16). One predicate (`radioAvailableIn(phase)`) governs
grants and revocation. The same diagram
already contains B27's host transition RESULTS → LOBBY ("host: back to lobby"), which B08 must keep.

### 5.2 State ownership

| State | Owner | Lifetime | Persisted? | Sent to clients |
| --- | --- | --- | --- | --- |
| Room (code, created, host, capacity, format, settings, phase, deadlines) | RoomMachine | room | No (memory) | `room` view on change |
| Seat (id, name, paint, connected, ready, loaded, vote, points) | RoomMachine | room | No | in `room` view |
| Race (LocalRace, tick, abilities, events) | RaceSession | one race | No | `frame` 20 Hz |
| Series (schedule, round results, standings) | Series | GP | No in v1 (Q8) | `series` on change |
| Connection (socket, reconnection token, RTT) | Colyseus / adapter | connection | No | — |
| Voice (provider room, grants) | server/voice.ts | room | No | `voice` grant to that seat |
| Presentation (screen, focus, animations) | client | page | No | — |
| Cups | CupService | days | **Neon** | `/cup` API |

### 5.3 Message contracts (protocol 6 and later)

The room handshake requires exact protocol, physics, compiler and track versions [V: `server/duel-room.ts`
`compatible`], so every protocol bump is breaking for a mismatched client, which sees "Online play is updating"
(`src/duels/compatibility.ts`). Protocol 5 is taken by B27 (the host's `lobby` message). The additions below are
protocol 6 (capacity, deadlines, staging, seat keys); Grand Prix result shapes and seat identity in results change
again with B22 (protocol 7). Four seats stay the default in every version.

- `RoomView` adds `capacity` (2–max), `format` (`'single' | 'grand-prix'`), `deadline` (`{ phase, remainingMs }` or
  null, computed at send time), `seats[].loaded`, `voice` (`'available' | 'off'`).
- Client → server: `settings` adds `capacity`, `format`, `schedule`; `loaded {round}`; `voice-join` (request grant).
- Server → client: `series` (standings, round, schedule), `voice` (`{ url, token, expiresAt }` to one seat).
- `frame` unchanged (cars array length = seats). Deadlines use **remaining milliseconds at send time**; the client sets
  `localDeadline = receivedAt + remainingMs − rtt/2` from Colyseus' ping RTT. No client timer drives progression.
- Every command carries the round; stale rounds are dropped (existing rule); host-only commands are checked in the
  machine, not the adapter.

---

## 6. Private multiplayer UX specification

Naming (Q5, decided): the player-facing mode becomes **Private Race**. Internal identifiers stay (`private_duel` room
type, `DuelRoom`, `src/duels/`) to avoid churn and keep invite links valid.

Flow and screens (all in the Race Setup frame shipped in a66e2e6; numbered sections; footer with summary and main
button):

| # | Screen | Who acts | Shows | Exit |
| --- | --- | --- | --- | --- |
| 1 | Create / join | anyone | circuit cards (online circuits), laps, **room size 2–6** (sizes above 4 only on circuits the server allows), driver card, room code; **Rejoin your race** card when this device holds a seat | Create / Join / Rejoin |
| 2 | Lobby | host configures | seats grid (2 columns ≤ 4, 3 columns 5–8), code, invite, **format: Single race / Grand Prix**, circuit or GP schedule, laps; Radio controls | Start (≥ 2 seats) |
| 3 | Format config | host | GP: preset cups (Pacific/Frontier/Fleet from `core/progression.ts`) or custom 2–6 rounds | back to lobby |
| 4 | Track intro | all | circuit card, round n/N, laps, 4 s (2 s before B34.5), skippable | auto |
| 5 | Route planning | each | own drawing and a visible **30 s countdown** on every player's screen (server time, Q6) | Lock in or resolve the drawing at 0 |
| 6 | Waiting room | each | who is drawing / locked / loading, time left | auto |
| 7 | Starting grid (staging) | all | cars on grid, row/slot per driver, loading status | all loaded or deadline |
| 8 | Countdown | — | lights from server ticks (existing) | GO |
| 9 | Race | — | existing HUD | finish |
| 10 | Results / podium | all | top three podium, times, DNFs | vote or intermission |
| 11 | Championship standings | all (GP) | points this round, totals, movement arrows | intermission deadline |
| 12 | Intermission | all | next circuit, time left | auto or host "Next" |
| 13 | Next race / lobby | host | Race again / New lines (single) or next round (GP); Back to lobby | — |

### 6.1 After a race: change circuit first (owner request 2026-11-29)

Today Results offers only a vote between **Race again** (same lines) and **New lines**; the host can also change the
circuit there, but the circuit cards sit under the seats and are easy to miss [V: `paddock.ts` `renderActions`,
`renderSettings`]. The owner wants the main path to be "pick another circuit", with racing the same circuit again as
the secondary choice:
- **Host:** primary button **Change circuit** returns the whole room to the lobby (seats, names, paints and room code
  kept; lines cleared), where the host picks circuit, laps, room size and format with the normal lobby cards.
  Secondary: **Race again** (same circuit) with a choice of *same lines* or *new lines*.
- **Guests:** see "The host is choosing what's next" with their own **Race again** vote; when the host picks
  Change circuit, their vote is cancelled and everyone sees the lobby.
- Server: a host-only `lobby` command valid in RESULTS (machine transition RESULTS → LOBBY, already in §5.1); the
  existing vote keeps working for Race again. Grand Prix rounds skip this (the schedule decides the next circuit).
- Backlog B27 (Phase 4, can ship before the rest of Phase 4: it needs only the machine command and the Results screen).
- **Ordering (review finding 5, resolved 2026-11-29):** B27 does not wait for B08. The owner asked on 2026-11-29 for
  Change circuit to be built now, so it lands as a narrow transition in the current room adapter (`server/duel-room.ts`
  `lobby` handler, protocol 5); B08 must carry RESULTS → LOBBY into `RoomMachine` with machine tests (done 2026-11-30, `tests/unit/room-machine.test.ts`).
- **Semantics (review finding 6):** host only; valid only in RESULTS for the round on screen (`{round}`); first message
  wins (a last vote that commits first changes the round, so the stale `lobby` is dropped; after `lobby`, late votes,
  lines and presses fail their phase or round checks). On success: seats that left for good drop out, seats inside
  their reconnect window stay, votes, lines, readiness, withdrawal, sequences, race state and pending ability commands
  are cleared, the client clears its last frame and menu state, and the room accepts joins again like any lobby
  (default; owner may override). Circuit and laps change only in the lobby: the RESULTS `settings` path and
  `forceRedraw` are removed, which also removes the path that erased votes before a busy-circuit refusal. Room size
  and format arrive with B10/B22, not B27.
- Tests [V]: `tests/unit/private-duels.test.ts` — guest and stale-round requests ignored; full reset; a third driver
  joins; next round on a new circuit; the last vote committing before `lobby` (same-line rematch starts, `lobby`
  dropped); `lobby` committing before a late vote, line and press (all ignored); a fresh-lines rematch after a change.
  `tests/unit/duel-screen.test.ts` (only the host can change circuit, also when alone); `tests/duels/paddock.spec.ts`
  (host's primary button, guests' Race again, both devices reach the lobby).
- **Bug found by those tests and fixed:** a late press accepted in the lobby raised the seat's last sequence, so the
  next round's first presses (clients restart at 1 on a round change) were answered `duplicate`. Start now resets
  every seat's sequence (`server/duel-room.ts` `start` handler).
- **Shipped 2026-11-29** in the current adapter, ahead of B08 (owner request).
- **Follow-up 2026-11-29** (Codex review `docs/reviews/2026-11-29-codex-change-circuit-results.md`, owner request):
  the client stops presenting the old race on lobby entry (`lobby()` hook → `resetDuelRace()`); the invite's
  `duelCircuit` hint follows the room's circuit and Share/Copy use the current address; tests for a refused circuit
  change on Results (votes and New lines kept), a refused busy circuit in the reopened lobby, same room code and
  seat ids after Change circuit, and a driver who dropped at Results reclaiming the seat in the reopened lobby.
  **B08 must carry:** the reservation-expiry branch in the reopened lobby — done 2026-11-30: the reconnect deadline is `RECONNECT_SECONDS` in the machine and its expiry arrives as a `leave` command (machine test, plus a socket-level test with a shortened window).

### 6.2 Online render resolution (owner report 2026-11-29: "resolution is pretty low when playing online")

Facts [V]: render scale comes from the graphics tier (`renderPixelRatio`, `src/presentation/graphics.ts`: capped by
the tier's `maxPixelRatio` and `pixelBudget`, `themes.ts` `graphicsTiers`). Auto starts phones whose short side is
under 600 CSS px on **Medium** (max 1.5× density, 1.6 MP) — an iPhone has a 3× screen. The Auto `FrameGovernor`
lowers the tier one step whenever a 4 s window averages slower than 22 ms (45 fps), counts every frame under 250 ms,
never steps back up in the session, and the lowered level is session-wide (`automaticLevel`).
Hypotheses [A], to confirm before changing anything: online sessions load circuits in the middle of a session (joining,
host changes circuit, every round) and render up to 4 (later 8) cars, so load hitches and busier frames trip the
governor more often than local play, and the tier then stays low — often Low, which caps density at 1× (very soft on a
3× phone).
Plan:
1. **Measure first (B28, shipped; B28b, next):** B28's Settings note shows the *current* world's scale and frames, but
   leaving an online room reloads the previous circuit (new `Scene`) and Settings opens only on welcome/setup, so the
   reading can describe a different scene or mix phases [V: `src/main.ts` `home()` hook, `settings` action; review
   finding 7]. **B28b** stores a race-scoped snapshot at Results, before any disposal: selected and effective tier,
   renderer, render and CSS size, DPR, circuit, seat count, phase, frame p50/p95, long-gap (> 250 ms) count; Settings
   shows the last online and the last local race. The owner then compares online and local four-car races on the same
   iPhone, circuit and orientation, with Auto and with fixed Medium. This separates low resolution from judder caused
   by frame pacing or network delivery. No visual change. **B28b shipped 2026-11-29** [V: `GameScene.beginRaceSample`/
   `endRaceSample`, `raceGraphicsNote`; `tests/unit/ui.test.ts`, `tests/browser/prototype.spec.ts` (local race across a
   pause), `tests/duels/paddock.spec.ts` (online line survives Home)]. **Revised 2026-11-29** after the Codex review
   (`docs/reviews/2026-11-29-codex-b27-follow-up-b28b.md`): a fresh sample per race (Restart from Pause included),
   every foreground racing frame in p95, background/loading/covered/paused counted separately, Auto's tier history
   with phases, no pending step below Low, readings saved on the device. **Revised again 2026-11-29**
   (`docs/reviews/2026-11-29-codex-b28b-diagnostics-fixes.md`): intervals charged to the phase that began them,
   covered time counted with a late-visible flag, a queued Auto step can no longer lower a fixed tier, saved readings
   validated and timestamped, truncated shares over one population. **Third revision 2026-11-29**
   (`docs/reviews/2026-11-29-codex-b28b-boundaries-b05-profile.md`): loading taken from the interval's start (or a
   rebuild during it), covered time includes the boundary to the first visible frame (a callback estimate, labelled
   "about"), stored phase names validated and escaped. **Build for the first iPhone comparison:** the release of the
   commit that ends that turn (recorded in `AI_HANDOFF.md`); both passes on the same build. Caveats: covered time is an
   estimate; a note with loading intervals or "first frame shown after the start" is partial evidence and the race is
   repeated. **Owner reading 2026-12-02 (America/Los_Angeles):** OI-3 passed. B28b sometimes drops Auto to Low and the PC
   looked better, but the jumpiness is trajectory prediction and a low server refresh, not client FPS (previously
   discussed with ChatGPT). Auto may step down but not below Low. iPhones must still be able to choose Medium or
   higher. Do not retune graphics tiers as the fix. **B29 and B30 stay the separate resolution follow-up**; the four
   matched snapshots were not attached, and this reading does not authorize them. The prediction and refresh change
   is [online-prediction-refresh.md](online-prediction-refresh.md) (playback fixes implemented; SYNC-03 retains 20 Hz; SYNC-04 handset acceptance pending).
2. **Governor fixes (B29), only if 1 confirms:** the 2026-12-02 reading does not confirm this. Ignore frames while a circuit/scene is loading (separate loading from
   steady-state samples); require two consecutive slow windows before stepping down (first choice). Stepping back up
   after sustained headroom contradicts `AGENTS.md` ("Auto may only step down within a session") and is **owner
   decision Q14**, asked only if the trace shows the down-steps are caused by loading and the consecutive-window rule is
   not enough.
3. **Dynamic resolution (B30):** within the current tier, adjust render scale continuously between a floor and the
   tier's cap from measured frame time (a few percent per second, outside the race start), so resolution is as high as
   the device sustains instead of dropping a whole tier. Conditional on the B28b trace. It never exceeds the tier's cap
   and cannot raise a Low tier to Medium scale. Defined before work starts: scale floor and cap, adjustment window,
   unchanged car and overlay visibility. Acceptance on the owner's iPhone, online four-car race: p95 frame ≤ 33 ms
   **and** no governor step-down (every 4 s window mean below 22.2 ms; a steady 32 ms frame would pass p95 but trip the
   governor), with render scale at or above the value Auto reaches today; no change to simulation or draw calls.
4. Consider a higher phone Medium cap (2× instead of 1.5×) only with 3's frame-time evidence.


### 6.3 Driver car previews and room-code visibility

Owner feedback from the iPhone Private Room screen, 2026-11-29. B32 implementation complete. Physical iPhone verification is pending.

- **B32.1 — Lobby driver cards.** Replace the flat car silhouette in each occupied seat with a recognizable image or render of the in-game car in that driver's selected paint. Keep the driver number, name, host/self indicator and status legible, including when two drivers choose the same paint. The WebP thumbnails use the existing roadster model, rendered offline from a matching view for all ten paints.
- **B32.2 — Join a private room.** Make the editable **Room code** field and **Join** action visible on the first phone screen without scrolling past circuit or setup options. The entry header holds the room code and Join controls. The lobby's displayed invite code serves the host's sharing flow.
- **B32.3 — Verify on iPhone.** A new guest can find, enter or paste the code and join without searching below the fold. In the lobby, confirm that the car image matches each player's selected paint. Repeat in portrait and landscape after B32.4 and UX-03.1, and verify that two devices see the latest valid name and paint without a Save step. On the deployed build, open Private Race by hand, paste the room code before scrolling, then change the name and paint on both devices. Confirm the preview and seat metadata in both orientations and reload the guest to confirm the saved identity survives. Record the build, iPhone/iOS version and result.

#### B32.4 — Enlarge the car image on lobby cards

**P2 · Implemented.** Occupied Private Room cards give the paint preview a full-width row beneath the number and name, up to 176 CSS px. Names wrap, and the seat number, Host/You tags and Radio indicator remain in the card layout. Six-seat browser coverage checks all six paints in portrait and landscape. B32.3 covers physical readability.

Transitions: one shared CSS fade/slide (opacity + transform, 180 ms, existing `--motion-ms`, none with reduced motion);
no animation library. The scene stops rendering under full-screen panels (existing `covering` rule). Preload: the next
circuit's artwork and track module are fetched during intermission (`loadCircuit` already lazy); never twice
(existing caches).

Player understanding rule: every screen shows **phase title, your task, who is ready, time left (if any), what comes
next** — encoded in the screen model (`screen.ts`) and unit-tested.

---

### 6.4 Private race phase flow, drawing guidance and Grand Prix recap

Owner feedback, 2026-12-03. These follow-ups are proposed. B19 already provides a skippable intro, shared fades and a podium. B16 readiness currently applies after drawing. Initial and subsequent Grand Prix rounds currently enter drawing before the two-second client intro ends. Preserve the existing 30-second drawing rule (Q6), partial-line handling, stable seat IDs and server-owned start, deadlines and results.

| Task | Dependency | Deliverable and acceptance |
| --- | --- | --- |
| **B34.1 · Map transitions and define the server contract** | Complete | Two-browser warm baseline measured. The owner approved the readiness rule. See the measured baseline and transition table below. |
| **B34.2 · Stage loading and intro before drawing** | Implemented | Have the room open a bounded preparation phase keyed by round. A seat is ready after its circuit and drawing controls are usable and it has dismissed or completed the intro. Start the shared drawing deadline once, after the agreed readiness rule or timeout. Reuse B16 patterns and current seat/lifecycle handling. Cover duplicate/stale acknowledgements, a missing client, a reconnect and insufficient ready seats. Keep Radio cutoff at the transition out of the lobby or Results. Version any contract change and stage client/server compatibility. |
| **B34.3 · Smooth the three phase boundaries** | Released | Reuse the paddock transition for lobby→drawing, drawing→countdown/racing and racing→Results. Make pending actions and loading visible. Fades and reduced-motion alternatives must never hold server progress, eat drawing time, block the first usable countdown/race controls or obscure the score. Preserve focus, safe areas and active-touch ownership. |
| **B34.4 · Verify transition timing and release** | Desktop and room checks passed. iPhone owner accepted 2026-12-15 | Repeat two- and four-player runs with a delayed loader, drop/rejoin, review of same-line and redraw rematches, and a two-round GP. Check that each phase opens once, drawing opens with the shared full 30 s under normal readiness, host migration does not freeze a phase, and Results score once. On physical iPhone, review portrait/landscape, audio cutoff and reduced motion. Keep an independently reversible rollout for any contract change. |
| **B35.1 · Make current drawing time clear** | Released. Physical iPhone owner accepted 2026-12-15 | Show the room deadline clearly in full-line and sector modes. Put one brief instruction where it preserves the usable course, with a distinct label for the control that submits a line. Ensure a running countdown is legible in both orientations and accessible without announcing every tick. Preserve current expiry and partial-line behavior. |
| **B35.2 · Specify the five-second request** | Q15 approved 2026-12-03 | Confirm the meaning of **Done**, when the five seconds starts, and whether it shortens the remaining 30 s or grants extra time. Document concrete cases at 20 s, 3 s, with a partial stroke, and with two nearly simultaneous presses. Proposed starting point is to keep intro dismissal separate from line submission and start any room-wide change on an accepted server event. |
| **B35.3 · Apply and verify the approved final window** | Released in `1cc3a98`. **Withdrawn 2026-12-09 (owner):** a submitted line no longer shortens anyone's time; everyone keeps 30 s + 5 s. | Use a single server deadline and an idempotent update tied to the round. Test invalid submissions, duplicate requests, already-confirmed lines, pending sectors, a finger still down at expiry, partial-line salvage and reconnect. Ensure all clients show the same deadline within normal clock/transport tolerance. |
| **B36.1 · Decide Grand Prix recap content and placement** | Owner approved 2026-12-03 | Compare a short optional recap with the existing intermission and final table. Prototype the standings and points changes, one skip control and reduced-motion layout. Confirm whether the recap appears between rounds, only after the final race, or both. |
| **B36.2 · Add and verify the approved recap** | Released | Use the room's already-scored standings. A player's skip changes their own presentation. Host Next and the existing intermission deadline still advance the room, even with the recap open. Verify ties, DNF, reconnect, late views and one score per round. Check touch, keyboard and reduced motion on the final and intermission screens. |

#### B34.1 — Measured phase baseline and approved readiness rule

Two local Chromium clients on Newport Island, with the 30-second server setting and normal intro playback, received the drawing phase about **19 ms apart**. From each client's first observed drawing update to the first frame with its drawing canvas unobstructed, the host took **2,007 ms** and the guest **1,999 ms**. At that point, the local estimate of remaining server drawing time was **27,963 ms** and **27,977 ms**. Timing came from browser frame observations on one machine, so these are warm-client baseline measurements. A separate clock replay with a simulated 250 ms arrival delay left the guest 27,750 ms against the authoritative deadline.

| Event | Current path | B34.2 target |
| --- | --- | --- |
| Single Race or first Grand Prix race | Start moves the room to drawing and starts the deadline. The client then shows the intro. | Prepare the circuit and intro first. Start one shared drawing deadline once eligibility is decided. |
| Redraw rematch or next Grand Prix race | The accepted vote, host Next or GP expiry enters drawing immediately. | Use the same preparation gate. Retain the previous result until the new round commits. |
| Same-line rematch | Accepted retained lines go directly to post-drawing staging. | Keep the direct route through staging. |
| Lines complete → race → Results | B16 staging waits for connected loaders or its own timeout, then the authoritative countdown, race and Results. | Reuse staging and preserve countdown and one-score-per-round behavior. B34.3 handles the presentation transition. |
| Drop, Away or host migration during preparation | There is no preparation phase. B17 migration and the drawing deadline run independently. | Only connected, ready seats count. Away or departed seats stop gating. A held seat can still qualify by rejoining before cutoff. Host migration never restarts the wait. |

**Approved by the owner, 2026-12-03.** Preparation lasts up to 10 seconds, with an early start when all eligible seats are ready. Readiness means the current circuit and drawing controls are usable and the intro has ended or been skipped. At cutoff, start a fresh drawing window with at least two ready seats. The owner decision on 2026-12-09 extended that window from 30 to 35 seconds without changing the preparation cutoff. Late players retain their seats and sit out the round. With fewer than two ready, return to the originating lobby or Results for retry. An aborted Grand Prix attempt preserves the standings and pauses automatic advance until the host retries.

The first B34.2 release was held by the 150 ± 40 ms browser check. The server fired and sent the Hop while CI drew at 2.8 FPS, and the trace had no appearance marker. The trace now retains authoritative start/end markers and the source tick used by each rendered car. The check requires a visible marker when a frame sampled the ability interval and requires render evidence on both sides when the browser skipped it.

The next release run exposed a separate own-car lag at 3.3 FPS. The display now accounts for the full elapsed time when advancing along the line and retains the 250 ms cap on correction. The [same 150 ± 40 ms check](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47162579176/job/144453877362) passed at 3.3 FPS with 18 ticks of median display error versus 31.1 from buffering alone. The browser harness uses the real-rate catch-up clock for both counted Cup runs, reduces software-rendering load during the Grand Prix readiness test, and samples unique six-car frames while preserving the shadow, paint and draw-call requirements.

B34.2 adds the opt-in protocol 11 capability `drawingPreparation: 1`. Readiness includes both the current round and preparation-attempt ID so a duplicate or delayed message cannot start a later attempt. Mixed-capability rooms use the existing drawing flow. The room owns the readiness list and both deadlines. Show the existing circuit intro while loading, then a waiting indicator with ready counts. The drawing timer appears when the room opens drawing. Reuse the existing paddock and Radio phase gate, and keep reduced motion and keyboard focus working. Verify the contract with state-machine tests for the two timeout outcomes and stale acknowledgements, then extend the two-browser check to normal and delayed participants.

B34.3 closes the modal before the scene reveal, so the drawing canvas and race controls can receive input immediately. Results focus the heading and show scores immediately while the artwork fades in. Reduced motion skips the fades. Start drawing and Next race announce that the request is pending and allow a retry if the room gives no reply.

#### B34.4 — Release and device verification

Desktop release verification passed for build `3a0c1d5`. The public smoke test confirmed that two clients could create, join and leave a live room. [Release run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47177627366)

| Check | Evidence |
| --- | --- |
| Two and four browser clients | Newport Island ran with two and four clients. Golden Gate and Santa Monica each ran with four. The delayed-loader run used two clients and covered a late race reveal, Reduce Motion and visible, focused Results. [Browser results](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47177627366/job/144507736491) |
| Shared 30-second deadline | Deterministic replays of the released room controller gave two- and four-seat rooms the full 30,000 ms at the first drawing update after the last ready driver checked in at 9,500 ms. A duplicate acknowledgment left the deadline running. The browser suite uses an extended drawing window for software-rendered input. |
| Host migration and reconnect | In the four-seat replay, two drivers started drawing at the 10-second cutoff while the dropped host and late driver sat out. Migration at 12,001 ms left 27,999 ms on the original deadline. The host's return at 13,000 ms kept the same seat and left 27,000 ms. The browser rejoin test also recovered the same seat after the app closed. [Rejoin results](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47177627366/job/144507736126) |
| Rematches and Grand Prix | In both replays, same-line rematches went directly to staging and redraws opened a fresh preparation gate. A repeated finish in the same round had no effect. The two-round Grand Prix passed in browsers, and the room unit suite verified one score per round. [Grand Prix results](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47177627366/job/144507736491) |

Physical iPhone verification is pending. Open the live build on the iPhone and join a room with a second device. Use a two-round Grand Prix to check each orientation and the reduced-motion setting in one session. [Live build](https://albert-gil.github.io/RoadsterRace/)

1. In portrait with Reduce Motion off, start the first race while Radio is active. Check that Radio cuts off when the lobby hands over to preparation, drawing opens at about 30 seconds, the first stroke works, and the countdown, controls and Results appear once.
2. During intermission, turn on iOS Reduce Motion and switch to landscape. Start the next race and check the same handovers, usable controls and legible final standings. The artwork fades should be skipped.
3. In a round with two active drawers, send one line while the other device still has more than five seconds. Check that the second device sees the shared final window and can submit or have a usable unfinished stroke completed. Record the build, iPhone model, iOS version, Safari or installed app, and any failing check. [B35.3 release](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47225568080)

The B35.1 guidance shipped in `a9d3c77`. Browser checks covered the whole-circuit and sector overview timer in portrait and landscape. The public smoke verified the deployed build and two live room clients. On the physical iPhone, check that the timer and guidance are readable while drawing in both modes and that **Send line** is reachable in preview. [Release run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47204821176)

**Q15 (approved 2026-12-03).** **Send line** stays separate from dismissing the intro. The first line accepted by the server before the drawing cutoff starts a five-second final window for everyone in that round. The server uses the earlier of the old cutoff and five seconds after acceptance. A submission with 20 seconds remaining leaves 5. A submission with 3 seconds remaining leaves 3. A draft or invalid submission has no effect. If two valid lines arrive together, the first fixes the cutoff and the second leaves it alone. Rooms advance as soon as all eligible lines are ready. At the cutoff, the existing cut-off stroke completion remains available during the delivery grace, including a held finger or unfinished sector. After an announced final cutoff, new manual locks close and only the cut-off stroke path remains available. Reconnects preserve the deadline and redraws open a fresh window. B36.2 depends on its own product decision.

B35.3 follow-up (2026-12-04): the server admits full submissions against the room deadline before off-thread validation. The first validated line anchors the final window. The room waits for pending on-time lines before applying the existing cutoff fallback. Worker validation has a bounded failure path. Dedicated room tests cover delayed acceptance, late requests, an invalid result, a stale reply and partial salvage.

#### B36.1 — Recap placement and skip behavior

The current intermission shows the next circuit, race podium, points earned, total points, position changes and the driver's race card. The final screen already keeps the podium and championship standings available for inspection.

| Placement | Effect |
| --- | --- |
| Between rounds only (recommended) | Highlights the last race and points when they affect the next round. The final screen stays focused on the settled standings. |
| Final race only | Gives the championship one skippable ceremony. The gaps between races keep the existing intermission. |
| Both | Applies the same recap treatment throughout the event. The final championship standings remain visible after Skip. |

Prototype: show a **Race recap** section above the standings with the existing podium and one **Skip recap** button. The standings stay visible from the first Results frame. Their rows already show the earned points, total, and rank movement, including shared places and zero points for a DNF. Keep the current race result cards reachable for full classifications. Skipping clears the optional podium only for that device and round, then returns focus to the Results heading. A later round gets its own recap. Keep Next and the countdown independent of the recap. Use a short reveal once per recap and show it immediately with Reduce Motion. The section wraps in portrait. In short landscape, the podium is compact and the actions sit under the race cards so the standings remain readable.

**Owner approved 2026-12-03.** Show the recap between rounds and after the final race. The final standings remain visible after Skip. B36.2 uses the room’s existing result messages and requires no server changes.

**B36.2 released** in `5c72808`. The two-device browser test covered keyboard and touch Skip, host Next with the recap open, Reduce Motion and the landscape standings. The room tests covered deadline advancement and scoring once. A results-view fixture covered ties, DNF, reconnect and a late view. On a physical iPhone, verify both orientations, the visibility of the standings, and Skip on the intermission and final screens. [Pages and public room smoke](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47254070233).

## 7. Grand Prix integration strategy

The Private Room schedule picker follow-up is [UX-04.1](game-mode-consolidation.md#ux-041--use-custom-schedules-in-private-grand-prix). Its scope is what the host sees when setting up a new Private Grand Prix.

What exists [V]: schedule validation and presets; per-round commit once in order; hundredth-of-a-second ties sharing
places; standings with shared titles; versioned saves (`core/tournament.ts`, `core/progression.ts` `CUPS`,
`presentation/tournament-ui.ts`). Missing for online: seat identity, 5–8 drivers, DNF/withdrawn, drivers leaving
mid-series, server ownership, points for > 4.

Plan (one engine, no fork):
1. `core/points.ts`: `pointsFor(rank, table)`; tables `LOCAL_TOURNAMENT = [10,6,4,0]` (unchanged rule for 2–4 local),
   `ONLINE = [10,6,4,3,2,1,0,0]` (same as `CUP_POINTS`, Q2). Cup imports it (removes D9).
2. Generalize `TournamentState`: drivers keyed by stable id (seat id online, player index locally — a string id
   `p0..p3` keeps old saves migratable), `playerCount` 2–8, results may contain `{ id, rank: null }` for DNF/withdrawn
   (0 points), standings tie-break unchanged. Local saves: bump `version` to 2 with an in-place reader for v1.
3. Server `Series` wraps it: schedule chosen in lobby, round advance on RESULTS + intermission deadline, final standings
   screen, then back to lobby (room persists).
4. Leave/join policy (Q7, decided): new players join only before round 1. **A dropped player can always reclaim their
   seat** for the rest of the room's life, not only within 30 s: while away they score DNF for races they miss and keep
   their points; host migration does not affect the series. See §7.1.
5. Persistence (Q8, decided): memory only in v1 (a server restart ends the GP, as it ends a race today). Persisting to Neon is
   deferred until GPs are observed lasting > 30 min or restarts are observed mid-GP.

### 7.1 Easier reconnection (Q7)

Today a seat is kept 30 s (`allowReconnection(c, 30)`) and the reclaim token lives in `sessionStorage`
(`src/duels/seat.ts`), so closing the tab or a longer phone interruption loses the seat [V]. Change:
- At join the server issues a random **seat key** (sent only to that client); the device stores `{ code, created,
  seatKey }` in `localStorage` per room, so reopening the app or the invite link finds it.
- After the 30 s Colyseus window the seat becomes **Away** instead of being removed (GP: until the series ends; single
  race rooms: for the room's life, the host may free an Away seat in the lobby). Away seats count against capacity.
- Joining with a matching seat key (constant-time compare, rate-limited like failed joins) reattaches the same seat id,
  name, paint, points and, mid-race, the same car (which kept following its line, as today).
- UI: Home and the Private Race entry show **Rejoin your race** when a held seat exists; one tap, no code typing; a
  confirmed room closure or freed seat removes that Rejoin shortcut and offers Create/Join. Temporary connection
  failures retain the shortcut and offer Try again.

---

## 8. Voice architecture — Roadster Radio

Requirements recap: optional, 2–8 participants, lobby only (Q12), independent of
the simulation, failure never affects play, mute/deafen/volume/speaking, short-lived authorization, cleanup.

Free-tier sizing [H: LiveKit Build quota as cited in review finding 9]: 5,000 participant-minutes a month count every
connected participant, muted or not: about 833 six-person or 625 eight-person room-minutes at full occupancy. A
listener receives up to seven audio tracks, so phone decode cost grows with the room.

Audio-only budget [A]: Opus 24–32 kbit/s per stream.

| Option | Upload per user (8 people) | Download per user | Client CPU | Server/infra | NAT traversal | Ops | Cost |
| --- | --- | --- | --- | --- | --- | --- | --- |
| P2P mesh (native WebRTC) | 7 streams ≈ 224 kbit/s, 7 encoder paths | 7 streams | High on phones (7 peer connections) | Signalling via room server | Needs TURN for some users (CGNAT); STUN free | High (renegotiation, glare, 28 links) | TURN egress only |
| Self-hosted SFU (LiveKit OSS, mediasoup) | 1 stream | 7 streams | Low | Needs UDP ports — **not available on Render web services** [A: Render routes HTTP(S)/WS only]; separate VM | TURN built in (LiveKit) | High (servers, TLS, scaling) | VM cost |
| **LiveKit Cloud** | 1 | 7 | Low (SDK) | Token mint only (server SDK, JWT) | Built in | Low; SDK handles reconnection, speaking, volume | Build plan free: 5 000 WebRTC participant-min/month, 50 GB egress; Ship $50/month with 150 000 min then $0.0005/min [E] |
| Cloudflare Realtime SFU | 1 | 7 | Low | Session/track API from our server (lower-level than LiveKit, no room SDK) | TURN free with SFU | Medium (we build room logic) | $0.05/GB egress after 1 000 GB/month free [E] |
| RealtimeKit / other CPaaS (Daily, Agora, Fishjam) | 1 | 7 | Low | SDK | Built in | Low | Per-minute pricing [E] |

Decision (Q4): **LiveKit Cloud on the free Build plan, behind a thin provider adapter** (`server/voice.ts`:
`grant(roomCode, seatId) → {url, token}`, `revoke(roomCode)`), so Cloudflare Realtime can replace it if usage passes
~4 000 participant-minutes/month (80 % of free) and the Ship plan is unattractive. Mesh is rejected for 8 participants
(upload and CPU on phones, renegotiation complexity). Self-hosting is rejected while the server is on Render.

Gameplay isolation (defence in depth; review finding 8):
1. One predicate: `radioAvailableIn(phase)` in the room (later `RoomMachine`) decides grants and revocation. Each
   allowed window has a **voice generation**; grants are scoped to room, seat and generation, microphone-only publish,
   and the room stops issuing them synchronously at the boundary, before any provider call.
2. Client: on leaving an allowed phase, stop the microphone track (`track.stop()`), unpublish, stop listening and
   disconnect; the UI hides Radio controls.
3. Server: then removes the generation's participants through the provider API (connected, departed and
   never-connected grants), retrying with backoff; tokens are short-lived and re-minted per window. If the provider
   cannot be reached, the official client stops capture and playback immediately (2.). An already-connected modified
   client may remain connected until removal succeeds. Do not issue fresh grants for that room until cleanup is confirmed (Q13).
4. Independence: voice runs in its own lazy chunk behind small client and server adapters; every voice call is
   wrapped and failures only show "Radio unavailable"; the game clock never waits on the provider.

UX: automatic Radio join, mute, deafen, per-participant volume, speaking ring on seat cards, and reconnect.
New seats enter muted. After the driver unmutes successfully, the device restores their seat's mic choice when
Radio reconnects in the foreground or after the race. Backgrounding still stops capture immediately. The host can
mute every driver at once or mute a single driver, clearing the saved unmute for those who receive it.
Only the driver can choose to turn on their microphone. Apply host mute via the server so it applies across devices.
The iOS app declares `NSMicrophoneUsageDescription` in `ios/App/App/Info.plist`. On-device capture and
playback remain B-voice checks.

Many rooms: provider rooms are created on demand per room code and closed on revoke; our server holds no media.

---

## 9. Performance optimization plan (profiling-driven)

| ID | Bottleneck (evidence) | Change | Expected | Complexity | Trade-off | Validation |
| --- | --- | --- | --- | --- | --- | --- |
| O1 | D1, §4.2; review finding 4; profile `docs/benchmarks/2026-11-29-b05-profile.md` | Measured order (2026-11-29): (1) LA Nights branch search (≈ 24 % of measured six-seat steps) — **done**: bounded by the road distance in `sampleSurface` (`branchDistanceBelow`), −26 % mean at six seats, results identical; (2) Golden Gate barrier sweep — **done**: planar box rejection first beat an indexed grid on Golden Gate (−25 % vs −22 % mean at six seats) and was landed (25.8 % → 3.3 % of measured steps); (3) the `sampleSurface` centre-line query (37–40 % of measured steps on all three candidates) — **done**: a distance-only query seeded by each car's previous winning segment with planar box pruning beat reusing each projection once (Golden Gate six seats −44 % vs −35 % mean in candidates); landed −49.4 / −41.0 / −37.9 % mean on Golden Gate / LA Nights / Newport at six seats, projections per query 84–101 → 2.5, results identical (`docs/benchmarks/2026-11-29-b05-centre-line.md`); (4) car-to-car contact (52–66 % of measured steps) — **done** as O6 (box rejection). Largest residual after O6: route progress `projectNear` (24.5–31.5 % self time at eight seats). Extend the **existing** indexes (`src/core/nearest.ts` 16 m segment grid, `src/core/elevation.ts` grid and progress bins [V]) rather than a parallel module. First profile Newport Island, Golden Gate and LA Nights at 4/6/8 seats (LAX/Tahoe as stress controls) and start at the largest measured residual. First candidate: reject barriers by planar bounds before the sloped-face height work in `barrierContact` (`src/core/barriers.ts`), benchmarked against an indexed barrier lookup; candidates in original index order | To measure | S–M | Memory per track (KB); must keep exact results | `pnpm test:legacy`; equality tests for candidate order, seams, equal scores, swept vehicle extents, vertical overlaps, authored jump/branch behaviour; same-machine before/after with raw JSONL |
| O2 | Allocation in `locateRoad.consider` (objects per candidate), GC 4 % | Reuse scratch objects inside the function | −5–10 % | S | Readability | Same as O1 |
| O3 | Frames 57 B/car | **Keep** full-state quantized frames; revisit only if egress per room > 150 KB/s or mobile data complaints | — | — | Delta coding adds state/resync complexity | P0 bandwidth numbers |
| O4 | Fan-out 0.45–0.77 ms per 4-seat frame on Windows [H]; 0.12–0.17 ms on Linux (baseline §2) [V] | Measure per-recipient cost at 2–8 seats first. Colyseus already encodes a broadcast once and enqueues the same bytes per client (`broadcastMessageType`, `node_modules/@colyseus/core/build/Room.mjs`) [V], so the remaining cost is one socket write per recipient. Only if fan-out > 30 % of room CPU at 8 seats: lower the frame rate for *finished* seats or batch events | ≤ −20 % fan-out [A] | S | Spectator smoothness | P0 server harness |
| O5 | D4, §4.3 | Merge static car sub-meshes (13 → ~5), shared materials, thin instances only if paint can be an instance attribute | −8–10 draw calls per car | M | Asset pipeline change | `car-effects-budget.spec.ts` extended to 6 cars |
| O6 | Car-car contacts O(n²) | **Done 2026-11-30** (`def4475`): reject a pair whose planar boxes (centre path over the pass, grown by half a car length + 1 mm) are apart, in the same `(i, j)` order; sweep-and-prune built the same candidates and was no faster at ≤ 8 cars. Eight seats −64 to −73 % mean, −37 to −58 % p99; narrow tests 9–14 % (pack) and 0.9–2.3 % (spread) of eligible pairs; car-to-car now 22.5 % (pack) / 3.4 % (spread) of measured steps (`docs/benchmarks/2026-11-30-o6-car-pairs.md`) | Measured | M | Exact pair order and swept/height candidates kept | `pnpm test:legacy`; `tests/unit/car-pair-broad-phase.test.ts`; paired before/after |
| O7 | Per-room timers | **Defer** a single shared scheduler until > 50 rooms per process | — | M | — | Event-loop lag metric |
| O8 | UI re-render | Already update-in-place (`paddock.ts`); keep, extend to 8 seats | — | — | — | Unit tests |

Rule: an optimization merges only with before/after numbers from the same machine and runner in the PR (§12).

---

## 10. Infrastructure scalability strategy

| Stage | Trigger (measured) | Change |
| --- | --- | --- |
| S0 now | — | Render Free (0.1 CPU) room server; Neon Free; Pages |
| S1 | `/stats` shows `behindMs` > 0 or p95 step × rooms > 60 % of the 0.1 CPU share in normal use, **or** the owner wants six seats on heavy circuits | Paid single instance (Starter 0.5 CPU $7/month, or 1 CPU $25/month) [E] — **needs owner approval** (Q3 chose Free for now); keep one process; raise limits from measurements |
| S2 | One process > 60 % of a core at peak for a week, or event-loop lag p99 > 10 ms | Several processes; **route by room code** (encode instance in the code or invite URL; health lists instance) — no Redis yet |
| S3 | > ~5 processes, or cross-instance lookup needed | Colyseus multi-process with Redis presence/driver; load balancer with sticky WebSocket; graceful drain per instance. Presence and routing **locate** live rooms; they do not restore a room whose process died (review finding 10). Surviving instance loss would need a state-recovery design and a new owner decision (Q8 keeps v1 in memory) |
| S4 | Users concentrated outside North America with RTT > 150 ms | Second region; client picks by `/health` latency at create |
| Voice | > 4 000 participant-min/month | LiveKit Ship or Cloudflare Realtime |
| Database | Cup traffic > Neon Free limits or GP persistence approved | Neon paid; connection pooling stays small (`max: 3`) |

Graceful shutdown (B18, needed from S0): one authoritative process per room, memory only (ADR 0006). On SIGTERM refuse
new rooms (`server-updating`), tell lobbies and drawing rooms "server updating — rejoin in a minute", let races run
until the shutdown delay is nearly over, then send every remaining client a clear room-ended message and clear stale
seats before exit. Render waits 30 s after SIGTERM by default and allows up to 300 s (`maxShutdownDelaySeconds`)
[E: Render WebSocket and zero-downtime deploy docs, §17]; whether Free honours a longer delay is unverified [A]. Races
can last up to 15 min, so a drain cannot promise to finish every race. Seat reclaim (ADR 0009) applies to a room that
survives, never across a restart.

---

## 11. Security and reliability

| Risk | Current [V] | Plan |
| --- | --- | --- |
| Guessing room codes | 6-char word+digit, invite stamp, 10 failed joins/min/IP | Keep; capacity 8 does not change entropy |
| Capacity | `maxClients` | `maxClients = capacity` set at create; `capacity` changes only in lobby and never below current seats |
| Unauthorized transitions | Host checks in handlers | All checks in `RoomMachine` with unit tests per command × phase × role |
| Malformed messages | Ad-hoc guards (`readStroke`, ability checks) | Small validators per message type in the adapter; reject + typed error; fuzz test in unit suite |
| Flooding | 30 msg/s per client; 800 ms line limit | Keep; add per-IP room creation limit (today global 30/min) |
| Client manipulation | Server compiles lines, owns physics; clients send only presses | Keep; abilities remain bounded by server cooldowns |
| Host leaves / idles | Migrates on leave | Migrate on drop after 10 s; host-less room still advances on deadlines |
| Inactive players | Host may remove after 90 s drawing | Server drawing deadline (Q6); complete usable partial drawings. Drivers who provide no usable drawing sit out that race and keep their seats. |
| Resource exhaustion | Room caps, idle close 15 min, race cap 15 min | Same; add memory and event-loop lag to `/stats` |
| Server restart / deploy | Races lost | Graceful drain (§10); clients show "server updating" (existing flow) |
| Database outage | Cup shows unavailable; races unaffected | Keep isolation; GP v1 has no DB dependency |
| Voice outage / abuse | — | Optional chunk; server-minted ≤ 10 min tokens scoped to room + identity; server revokes publish outside lobby; no recording |
| Secrets | `DATABASE_URL` in Render env only; deploy hook in GitHub secret | Voice API key/secret in Render env only; never in repo, logs or `/health` |

---

## 12. Benchmarking and testing strategy

One runner (extend `tools/duel-audit/` and fold in `tools/benchmark-private-duels.mjs`), results as JSON lines with
machine info, committed under `docs/benchmarks/results/` only when they back a decision.

| Benchmark | Axis | Metrics |
| --- | --- | --- |
| B-sim | circuits × seats 2–8 × laps 3; collision-heavy and spread starts | step mean/p50/p95/p99/max, contacts, frame bytes |
| B-server | real server + SDK clients, 1–N rooms × seats 2–8, latency proxy 0/50/150±40/250 ms | step interval p99, send/receive gap p99, fan-out ms, event-loop lag p99, RSS growth/h, behindMs |
| B-soak | 4 h repeated races and room create/destroy | memory slope, open handles, timers |
| B-client | browser, seats 2–8, Low/Medium | draw calls, frame time p50/p95/p99, long tasks |
| B-reconnect | 50 trials per phase (lobby, drawing, racing, results) | success rate, time to resume |
| B-gp | full GP (3 rounds) at 2, 4, 6 seats | correctness of standings, time per round |
| B-voice | 8 participants join/leave, phase transitions | connect success rate; HTTP 200 cleanup acks for `DeleteRoom` and unused/departed revocation (under-1 s ack gate dropped, owner 2026-12-02); no audio after revoke |
| B-restart | SIGTERM during race/lobby | clean exit, client message |

**Six-seat gates** (restated 2026-11-29 after review findings 2, 3 and 5). Estimates never count as passing; the
Phase 0 estimates (Newport six seats ≈ 26 %, Golden Gate ≈ 37 %, LA Nights ≈ 53 % of Free, baseline §4) only choose
what to measure first. On 2026-12-03 the owner approved six seats without waiting for Gate B. Production `/health` confirmed Newport Island and Golden Gate at six on `b945e838`. The existing one-large-room default, circuit budgets and four-seat limits on other circuits still apply. This approval covers six seats and leaves the Gate B evidence open. **2026-12-06:** Gate B failed on Free; all circuits back to four seats (owner, verified on public health). [Production configuration](../../PRIVATE_DUELS.md#production-seat-capacity).

*Gate A — flagged integration and target-host preflight (ends Phase 2; the flag stays off in production):*
- B06, B07 (with rotation fairness tests), B10, B12 merged; B13 six-seat duel spec green in CI.
- B02b: real server with SDK clients at 5–8 seats, each result tagged by topology (solo or concurrent room) and latency
  profile, reporting step, frame build, broadcast enqueue and process event-loop lag separately; bandwidth from a wire
  capture including WebSocket framing.
- B03b and B09: six-car racing probe through the normal entry (distinct paints, effects and shadows) ≤ 150 draw calls on
  Low/Medium; the 90/150 budgets are unchanged.
- B31 deployed (process CPU, mean step, seats, frame-build time in `/stats` — code done 2026-11-30, `8ddd5b5`; live once released), then one preflight run on a Render Free
  instance (Q9, decided 2026-11-30: the live service at quiet hours).

*Gate B — target-host qualification for six seats (Phase 8):*
- Target host, measured: one six-seat room on each circuit to be allowed six seats, **plus a second four-seat Newport
  room actively racing**, for at least one hour of repeated races: process CPU (user + system over wall time) ≤ 60 %
  of the planning quota (0.10 CPU = 100 ms/s, ceiling 60 ms/s); `behindMs` = 0; B31 event-loop lag excess p99 ≤ 10 ms; no frame gap above
  250 ms outside start-up; launch and line-lock spikes measured and explained. Circuits that fail stay at four seats
  (LA Nights is a measurement candidate, not pre-approved; ADR 0010). If no circuit passes on Free, that returns to
  the owner as Q10, not a workaround.
- B-server: 6 seats at 150 ± 40 ms: receive-gap p99 ≤ 120 ms; existing latency spec passes at 6 seats.
- B-reconnect (B18a + B26): ≥ 98 % per phase, including rejoin after 5 min away and after closing the app.
- B-soak (B26): 4 h, RSS slope < 5 MB/h, no growth in open handles or timers.
- Owner device check: iPhone six-car race, p95 frame ≤ 33 ms, read from the B28b race snapshot (physical check,
  `AGENTS.md`).
- `pnpm test:legacy` green against the commit before Phase 1.
- Same gates, with 8 cars, for seven and eight seats (Phase 9).

### Remaining reliability and capacity tasks

| ID | Task | Owner and dependency | Done when |
| --- | --- | --- | --- |
| B26.1 | Align empty-room retention timers — **done 2026-12-02** | Engineering, before expanding Away evidence | The lobby idle cap preserves the promised Away window. A connected lobby with no Away seat still closes after 15 min. An empty room, a live reservation, or an Away seat closes only through `retire()`. Unit test: long-idle last-device drop, key reclaim, closure after `retainMs`. [Review](../../reviews/2026-12-01-codex-claude-pause-b18a-b22.md) |
| B26.2 | Extend B26 reconnect evidence — **sample recorded 2026-12-02** | Engineering + owner, after the retention check | Drawing 3/3 and racing 3/3 at a real 5 min hold; results 1/1. Extra results trials not required. Not the 50-trial Gate B bar. Phone app-close is the 2026-12-02 OI-3 owner confirmation. [Record](../../benchmarks/2026-12-02-b26-away-nonlobby.md). Reuses loopback, WAN and SIGTERM results. |
| B26.3 | B26 soak acceptance | Closed by owner disposition 2026-12-11. Official Linux qualification remains failed. | [Decision and evidence](../../benchmarks/b26-3-official-linux.md). 491 races, 0 errors, whole-window RSS slope 1.217 MiB/h. The owner withdrew the idle Node resource gate because the additional timeout was bounded Colyseus presence bookkeeping. [Earlier Windows result](../../benchmarks/2026-12-03-b26-soak-windows.md). |
| B14.1 | Gate A review complete, release evidence open | Engineering + owner, before Gate B | The 15 historical rooms, idle baseline, deployment history and provider CPU metrics are reviewed. Recorded the 0.10-CPU planning budget separately from Render’s 0.15-CPU metric, confirmed the live four-seat cap, and specified the B31 lag field and Gate B evidence. Capture target-instance quota and throttling evidence if available before interpreting capacity. See the [Gate A review](../../benchmarks/2026-12-03-b14-gate-a-review.md). |
| B33 | Prepare six-seat Gate B ([owner runbook](private-multiplayer-2-evidence/b33-gate-b-runbook.md), 2026-12-06) | Engineering + owner, after Gate A | Schedule the one-hour concurrent-room workload, six-seat latency check, six-car iPhone snapshot and legacy comparison. Assess each circuit against the Gate B criteria above. Record measured results separately from the owner's six-seat rollout approval. **Run 2026-12-06 ([results](../../benchmarks/2026-12-06-gate-b-six-seat-render.md)): neither circuit qualifies on Free; cgroup throttling at 0.15 CPU causes `behindMs` and snapshot gaps > 250 ms. Owner chose four seats (Q10, 2026-12-06); `DUEL_MAX_SEATS` removed, verified on public health. The Golden Gate companion room ran Golden Gate, not Newport (harness matrix bug).** |
| B33.4 | Resolve the four-seat Grand Canyon performance incident | Projection optimization released in `63c3e7d`. Compact four-seat live check passed. | The full one-lap Canyon and Newport replay held 60 Hz with zero discarded time. The B35.3 follow-up admitted all four dense lines. The live race still discarded 1.093 s of clock time and was stopped. A matched local projection optimization reduces dense-race mean step cost 58–63%. Released in `d584071`. A full live dense race finished at 59.94 Hz with 56 ms discarded time and one shared 350 ms gap. Live diagnostics verified the 0.15-CPU cgroup limit and observed throttling around a shared stall. Catch-up batching released in `eeac5af`. It cut local catch-up socket writes from 50 to 12 with identical ordered messages. The new Render replay finished with four dense racers, but recorded 51 ms discarded clock time and a shared 390 ms gap during quota throttling. The matched Linux replay (2026-12-06, one host, alternating arms, 3 runs each) passed its registered thresholds in both arms; only the 0.15-CPU arm showed off-CPU step stalls and shared gaps up to 141 ms (uncapped ≤ 76 ms). GC is not the cause (no collection before the stalls; same GC count in both arms). The line worker now loads only its circuit (`1fdf962`; capped cold start 10.0–10.5 s → 1.7–1.8 s). Six-seat Canyon local preflight fails the registered gap threshold under the cap 3/3 (195–201 ms; deterministic 3.6–4.6 ms step at tick 301) and passes uncapped, so Canyon stays at four seats. The tick-301 step is the contact code's first cold run at the end of the ghost start; a boot warm-up removes that stall, but the contact-heavy pack phase still exceeds 150 ms in 2/3 capped runs. Varied-line reruns fail too (5/6 capped runs > 150 ms, all in the first second after the ghost start), so it is not a harness artefact. **Owner decision 2026-12-06: Grand Canyon stays at four seats on Free;** P1 and P2 shipped as contact rules v2 (protocol 12, solo unchanged), improving but not qualifying six-seat Canyon: [proposal and outcome](../archive/b33-4-contact-pack-phase.md). Gate B target-host run not done (needs owner scheduling). [Incident and measurements](../../benchmarks/2026-12-03-grand-canyon-online.md) · [matched replay](../../benchmarks/2026-12-06-b33-4-matched-linux-replay.md) **2026-12-10 four-seat Render qualification: failed playability.** On `d871689`, all four active cars finished at 60.05 Hz with 0 ms discarded, but one shared gap reached 339.38–340.50 ms during five of five throttled periods. Completed-minute lag excess p99 was 78.47 ms. **Owner disposition 2026-12-10:** Accept the measured Render Free limits with qualification failed. Keep four seats per room, two concurrent rooms and `DUEL_CAPACITY` 9.2 (Q10/Q11). Defer further server capacity optimization until new evidence warrants it or the Unity migration reaches this work. [Run and evidence](../../benchmarks/2026-12-03-grand-canyon-online.md#2026-12-10--b334-four-seat-grand-canyon-qualification). |
| B33.5 | Verify each room in the audit matrix races its own circuit | Verified and closed 2026-12-11 (Netcode) | `31e9b24` fixed the Gate B 2026-12-06 deviation. Three parser tests passed. The local mixed-circuit run had two active seats per room on Golden Gate and Newport Island. All four clients received tick 120. [Authoritative server and client evidence](../../benchmarks/2026-12-06-gate-b-six-seat-render.md#b335-room-audit-circuit-verification--2026-12-11). |
| B31.1 | Resolve Q11 capacity budget — **decided 2026-12-02** | Owner | Keep `DUEL_CAPACITY` 9.2 and watch `/stats` `behindMs`. Do not set 6. No Render change. Baseline: `docs/benchmarks/2026-11-29-baseline.md` §4. |

Regression: unit tests for machine transitions, grid 2–8 on all circuits, points/series; `pnpm test:legacy` for every
simulation change; duel browser suite extended with a 6-seat room (SDK clients for seats 3–6 to keep CI time flat).

---

## 13. Implementation roadmap

Ordering changes versus the brief: the state-machine extraction moves into Phase 1 (GP and deadlines depend on it);
UI work is spread across phases (each feature ships with its screen) instead of one UI phase; voice (Phase 6) has no
dependency on GP and can be taken in any agent turn after Phase 3.

### Phase 0 — Baseline and harness (partly done 2026-11-29)
Delivered: B01, B04 (baseline record), B28. Partly delivered: B02 (2–4 SDK seats; 5–8 → B02b after B06/B10), B03
(drawing view; racing → B03b after B06). Not done: live `/stats` record (B31 first adds the missing fields).
Verified when (original criterion): one command produces B-sim and B-server JSON for seats 2–8 on three circuits and a baseline file is
committed with machine info; `/stats` numbers from the live Free instance recorded.
Files: `tools/duel-audit/*`, `tools/benchmark-private-duels.mjs`, `docs/benchmarks/`.

- **0.1 Seats axis in the simulation benchmark** (S) — runner takes `--seats 2..8`, bypasses `LocalRace` cap via
  `stepRacers` as in §4.1; Verification: `node --experimental-transform-types tools/duel-audit/bench.mjs --seats 2-8`;
  Blocked by: none.
- **0.2 Seats axis in the real-server harness** (M) — SDK clients 2–8 seats (server cap raised only in the harness);
  fan-out and event-loop lag recorded; Blocked by: 0.1.
- **0.3 Client draw-call/frame baseline** (S) — Playwright probe as §4.3 plus a racing sample; Blocked by: none.
- **0.4 Baseline record** (XS) — `docs/benchmarks/2026-11-29-baseline.md` with numbers and commands; Blocked by: 0.1–0.3.

### Phase 1 — Foundations (no player-visible change)
Verified when: `pnpm test`, `pnpm test:legacy`, duel suite green; the largest measured residual cost on the six-seat
candidates (Newport Island, Golden Gate, LA Nights at 4/6/8 seats, same machine, before/after with raw JSONL) is
reduced with identical results; LAX/Tahoe reported as stress controls; a 6- and 8-car `LocalRace` runs in unit tests
on every circuit.

- **1.1 Static track queries** (S–M) — profile first, then extend `src/core/nearest.ts`/`elevation.ts` indexes or
  prefilter `barrierContact` by planar bounds (§9 O1); Acceptance: identical legacy results; measured reduction on the
  six-seat candidates; equality tests for candidate order, seams, equal scores, swept extents, vertical overlaps and
  authored jumps/branches; Test seam: unit equality tests + legacy; Blocked by: 0.1.
- **1.2 Seat limits and identity by index** (S) — `core/seat-limits.ts`; `LocalRace` 1–8; theme `players` 8 colours;
  vehicle fallback paint never undefined; CSS identity via `--identity` set inline; `shell.ts` labels generated from
  the limit; local Multiplayer UI stays 2–4; Blocked by: none.
- **1.3 Multi-row grid** (M) — `startingGrid` for 5–8 per Q1 rule, rotation support; Acceptance: clear, supported,
  non-overlapping grids for 2–8 on all circuits; preview = simulation; Test seam: `tests/unit/grid.test.ts`; Blocked by:
  1.2, Q1.
- **1.4 Extract RoomMachine** (M) — expand: pure module + tests mirroring current behaviour; migrate: `DuelRoom`
  delegates; contract: delete duplicated logic; protocol unchanged; Blocked by: none (parallel to 1.1).
- **1.5 Car draw-call reduction** (M) — merge static sub-meshes; Acceptance: ≤ 9 draw calls per added car, triangles
  unchanged; Test seam: `car-effects-budget.spec.ts`; Blocked by: 0.3.

### Phase 2 — Six-seat private rooms: flagged integration and target-host preflight
Verified when: gate A (§12) passes: a 6-seat room races to results in the duel suite, B02b/B03b numbers are recorded
and one preflight runs on a Render Free instance. Production stays at 4. Turning on `DUEL_MAX_SEATS=6` needs gate B,
which also depends on B18a and B26 (Phases 3 and 7) and the owner's device check.

- **2.1 Capacity in protocol 6** (S) — `RoomView.capacity`; `settings.capacity` (lobby only, ≥ seats); `maxClients`;
  `/health.maxSeats`; Blocked by: 1.2, 1.4.
- **2.2 Capacity weighting by seats** (S) — weight × seats / 4 in `server/capacity.ts`; per-circuit max seats from
  `DUEL_SEAT_BUDGET`; at most `DUEL_LARGE_ROOMS` rooms above four seats; `/health.maxSeats` per circuit; Blocked by: 2.1.
- **2.3 Paddock for 2–8 seats** (S) — room-size control on entry, seat grid columns, summary text; Blocked by: 2.1.
- **2.4 Six-seat duel spec** (S) — 2 browsers + 4 SDK clients; Blocked by: 2.1, 1.3.
- **2.5 Preflight run and record** (S) — gate A preflight on a Render Free instance (Q9); records B31 process CPU with
  a second four-seat room racing; Blocked by: 1.1, 1.5, 2.4, B02b, B03b, B31.

### Phase 3 — Lifecycle and synchronization
Verified when: machine tests cover every transition; duel suite covers deadline expiry, slow loader, host drop, drain.

- **3.1 Server deadlines and partial drawings** (B15) — 30 s per drawing phase (Q6; 45 s until the owner's change on 2026-11-30), intermission deadline,
  and `remainingMs` in views. Show the remaining seconds on every player's drawing screen, including in sector view.
  At zero, keep confirmed lines. For a usable partial drawing, preserve the player's path and complete only the
  undrawn remainder with the circuit's standard reference line, then validate and compile the full route on the
  server. Drivers who provide no usable drawing sit out that race and keep their seats. Plan how to capture in-progress
  strokes at the cutoff, including when a finger is still down or earlier sectors are already complete.
  [Weekend Cup uses the same completion rule](paddock-circuits-cup.md#weekend-cup-drawing-time-limit).
  Blocked by: 1.4.
- **3.5 Seat keys and Away seats** (M) — §7.1; protocol 6; `localStorage` seat record; Rejoin card; separate behaviour
  for temporary drop, explicit leave and host removal; one authenticated occupant per seat; a live Grand Prix seat is
  never silently reassigned; Blocked by: 1.4.
- **3.2 Staging phase + loaded acks** (S) — countdown starts when all loaded or after 10 s; Blocked by: 1.4.
- **3.3 Host migration on drop** (XS) — after 10 s; Blocked by: 1.4.
- **3.4 Graceful drain** (S) — SIGTERM handling, `server-updating` reason, bounded by Render's shutdown delay, clear
  room-ended message, stale seats cleared (§10); Blocked by: none.

### Phase 4 — Private Race UI
Verified when: every screen in §6 shows the five facts; transitions honour reduced motion; phone portrait/landscape
screenshots reviewed.
- 4.1 Rename to Private Race (XS, Q5) · 4.2 Track intro + waiting/staging screens (S) · 4.3 Podium results (S) ·
  4.4 Shared transition helper (XS). Blocked by: 3.1, 3.2.
- 4.5 Results → Change circuit (B27, §6.1) — done 2026-11-29 in the current adapter at the owner's request; B08 later
  migrates the transition.
- 4.6 Online resolution (B28 → B28b → B29/B30, §6.2) — B28 shipped; B28b next; B29/B30 only after the owner's B28b
  reading.

### Phase 5 — Private Grand Prix
Verified when: a 3-round GP with 4 seats completes in the duel suite with correct standings; unit tests cover ties,
DNF, leavers; local tournaments unchanged (`tests/unit` tournament tests green, saves migrate).
- 5.1 `core/points.ts` and cup reuse (XS) · 5.2 Generalize tournament core (S; migration fixtures for v1 saves, ties,
  challenge identity, circuit/rules/compiler invalidation) · 5.3 Server Series + format in lobby (M; protocol 7; GP
  voice transition if Radio exists) · 5.4 Standings/intermission screens (S). Blocked by: 1.4, 3.1, 3.5 (B18a), Q2,
  Q7, Q8.

### Phase 6 — Roadster Radio (self-contained, any turn after B15; lobby and Results per Q12)
Verified when: B-voice passes, including connected, departed and never-connected grants, delayed joins, reconnects,
provider errors, backgrounding and room closure; killing the provider (bad key) leaves rooms fully playable; no audio
after the boundary on normal clients; the Q13 guarantee holds for modified clients. Check muted entry on every lobby
return and host mute-one/mute-all in both race formats.
- 6.1 Provider account and secrets (owner, Q4) · 6.2 `server/voice.ts` grant/revoke (S) · 6.3 Voice policy predicate
  and generation (XS) · 6.4 Lazy client + controls behind a small media adapter (M; mobile CPU, denied permission,
  Bluetooth, interruptions, background/foreground on hosted Safari and Capacitor) · 6.5 iOS permission string (XS).
  The owner created the LiveKit project and resolved Q12 and Q13 on 2026-12-01. Configure Render credentials for testing after the adapter is ready.

### Phase 7 — Integrated testing and optimization
B-soak, B-reconnect, B-restart, B-client on owner devices; O2/O4 only if P0/P7 data justify. Blocked by: 2–6 as they land.

### Phase 8 — Controlled rollout

- **B23.1 — Public Grand Prix.** Review the Grand Prix release evidence and enable its flag only after owner approval.
- **B25.3 — Public Radio.** **Live 2026-12-02 (America/Los_Angeles).** Public `/health.voice` is `livekit` on revision `eb9fc7e`, `maxSeats` 4. [Release record](../../PRIVATE_DUELS.md#remaining-radio-release-tasks).
- **B25.4 — Avoid automatic microphone prompts. Released in `63c3e7d`.** Returning to the lobby was reopening capture on a saved mic choice. Auto-restore now requires the browser to report `granted`. A Mic tap handles Ask and browsers without a query. Confirm on a physical iPhone after a race.
- **B33.1 — Six-seat rollout.** Obtain the B33 per-circuit verdict and owner approval before setting the production flag. **Closed for Free 2026-12-06:** Gate B failed and the owner chose four seats (Q10); reopen only with a paid instance.

Flags (server env, no redeploy of the site needed): `DUEL_MAX_SEATS` (4 → 6), `DUEL_GRAND_PRIX` (0/1), `VOICE_PROVIDER`
(off/livekit). Client reads `/health`. Rollback = flag back + restart (seconds); code rollback = revert on `main` +
release run. Watch `/stats` (step p95, behindMs, rooms) and logs for one week per flag.

### Phase 9 — Seven and eight seats; next infrastructure stage
- **B33.2 — Seven and eight seats.** Run the §12 gate with eight cars before enabling `DUEL_MAX_SEATS=8`.
- **B33.3 — Hosting expansion.** Reassess the §10 stage from production measurements and seek approval if a trigger is met.

---

## 14. Prioritized backlog

| ID | Task | Size | Blocked by | Acceptance (short) |
| --- | --- | --- | --- | --- |
| B01 | Bench runner with seats 2–8 (0.1) | S | — | JSON for 3 circuits × 7 seat counts |
| B02 | Server harness 2–8 seats (0.2) — done for 2–4 seats | M | B01 | fan-out, lag, gaps recorded |
| B02b | Server harness 5–8 seats — **done 2026-11-30**: `run-duel-profile.mjs` (capacity, topology and latency tags, wire bytes with framing, workload-aligned CPU, step/frame/enqueue/lag from `/stats`); local record `docs/benchmarks/2026-11-30-b02b-server-seats.md` | S | B06, B10 | gate A numbers (Render run in B14) |
| B03 | Client draw-call probe (0.3) — done for the drawing view | S | — | per-car draw calls racing + drawing |
| B03b | Six-car racing probe through the normal entry — **done 2026-11-30** (`f23ddab`): `six-seats.spec.ts` samples the host racing with six cars (frames rendered, shadows on): 86 draw calls at Medium and Low (software WebGL) | S | B06 | ≤ 150 calls after B09 |
| B04 | Baseline record (0.4) | XS | B01–B03 | committed doc |
| B05 | Static track queries (1.1, §9 O1) — profile done; changes 1 (branch search, `…-b05-branch.md`), 2 (barrier bounds first, `…-b05-barriers.md`) and **3 (seeded distance-only centre-line query; Golden Gate six seats −49.4 % mean / −37.4 % p95 / −36.3 % p99, LA Nights −41.0 %, Newport −37.9 %; `docs/benchmarks/2026-11-29-b05-centre-line.md`)** done 2026-11-29; O6 car-pair box rejection done 2026-11-30 (`docs/benchmarks/2026-11-30-o6-car-pairs.md`); next: B08 | S–M | B01 | legacy identical; measured reduction on six-seat candidates; raw JSONL |
| B06 | Seat limits / palette / renderer fix (1.2) — **done 2026-11-30**: `src/core/seat-limits.ts` (MIN 2, local 4, online offer 4, architecture 8); `LocalRace` 1–8; both themes 8 colours; vehicle paint never undefined (OI-1 closed); CSS identity `data-car` 0–7; 8 vehicle labels; local UI and online offer unchanged | S | — | `tests/unit/seat-limits.test.ts`, `tests/browser/eight-cars.spec.ts` |
| B07 | Multi-row grid (1.3) — **done 2026-11-30** (`93e929b`): `startingGrid` two rows of up to four for 5–8 (Q1), back-row membership by rotation; online rotation = round − 1; 1–4 unchanged | M | B06, Q1 | `tests/unit/grid.test.ts`: all circuits, 2–8 cars, every rotation; legacy identical |
| B08 | RoomMachine extraction (1.4) — **done 2026-11-30** (`7046a3e`): pure `src/online/room-machine.ts` (phases, seats, host, lines, sequences, votes, reservations, grace period, host commands incl. RESULTS → LOBBY); `server/duel-room.ts` is the adapter (messages ⇄ commands, effects, race loop, capacity); protocol 5 unchanged | M | — | protocol unchanged, suite green; `tests/unit/room-machine.test.ts` (incl. reservation expiry in the reopened lobby) and `private-duels.test.ts` |
| B09 | Car mesh merge (1.5) — **done 2026-11-30** (`a08f066`): shared-material parts instanced (one call for all cars), paint/tail/brakes per car; 15 → 5.9 draw calls per added car (Low and Medium), triangles unchanged | M | B03 | `tests/browser/eight-cars.spec.ts` (≤ 9 per added car) |
| B10 | Capacity, protocol 6 (2.1) — **done 2026-11-30** (`b872c27`): `RoomView.capacity`, `settings.capacity` (lobby, ≥ seats), `maxClients` follows, `/health.maxSeats`; `DUEL_MAX_SEATS` default 4 (clamped 4–6) | S | B06, B08 | `room-machine`, `private-duels` (flag off refuses 6; on: 6 seats, 7th refused) |
| B11 | Capacity weight × seats (2.2) — **done 2026-11-30** (`bd02f79`): room cost = weight × max(4, seats)/4; > 4 seats only within `DUEL_SEAT_BUDGET` (2.6: six on Newport, Golden Gate) and ≤ `DUEL_LARGE_ROOMS` (1); `/health.maxSeats` per circuit | XS | B10 | `duel-capacity`, `private-duels` |
| B12 | Paddock 2–8 (2.3) — **done 2026-11-30** (`d188f8a`): host Room size row (2 to the circuit's limit), shown only when the server offers > 4 seats | S | B10 | `tests/duels/six-seats.spec.ts` drives it |
| B13 | Six-seat duel spec (2.4) — **done 2026-11-30** (`d188f8a`): `tests/duels/six-seats.spec.ts` (duel test server `DUEL_MAX_SEATS=6`), six devices to identical Results | S | B07, B10 | green locally; CI pending |
| B14 | Six-seat preflight (2.5, Gate A) — historical Render run reviewed, release evidence gaps remain; [assessment](../../benchmarks/2026-12-03-b14-gate-a-review.md); runbook `private-multiplayer-2-evidence/b14-gate-a-runbook.md` | S | B05, B09, B13, B02b, B03b, B31, Q9 | §12 gate A numbers on Free |
| B15 | Server deadlines, 30 s drawing countdown (owner change 2026-11-30, was 45 s), partial-drawing completion (3.1) — **done 2026-11-30** (`bcafa70`): server deadline + `RoomView.deadline`, counter on every drawing screen, cut-off stroke sent as a partial and completed with the reference line (≥ 10 % of the lap), sit-outs on the reference route withdrawn before the first frame, < 2 racers → lobby; protocol 8. Open: physical-device check of the counter and cut-off capture | TBD | B08 | `partial-line`, `room-machine`, `private-duels` |
| B16 | Staging + loaded (3.2) — **done 2026-11-30** (`987e6a7`): `staging` phase, `loaded {round}`, 10 s deadline, `RoomView.deadline`; protocol 7 | S | B08 | `room-machine`, `private-duels`, duel suite |
| B17 | Host migration on drop (3.3) — **done 2026-11-30** (`69e5bf6`): 10 s, role returns on reconnect, deadlines untouched | XS | B08 | `room-machine` |
| B18 | Graceful drain (3.4) — **done 2026-11-30** (`a7d89ed`): `onBeforeShutdown` refuses new rooms (`server-updating`), ends non-racing rooms at once, lets a race finish (≤ 25 s), close 4003 with the reason | S | — | `private-duels` drain test |
| B18a | Seat keys, Away seats, Rejoin (3.5) — **done 2026-11-30** (protocol 9): per-seat key sent only to its device, `localStorage`; expired window → Away (counts, blocks Start, host frees in lobby); key rejoin in any phase; Rejoin card on Home and the Private Race entry | M | B08 | rejoin after app close verified (`tests/duels/rejoin.spec.ts`); five-minute all-device rejoin passed earlier; B26 local Away seat-key rotation validated 2026-12-01 |
| B19 | Private Race naming + screens (4.x) — 4.1 rename **done 2026-11-30** (`63a5f4e`); 4.2 track intro (2 s, skippable) + time left on waiting/staging + start rows, 4.3 podium, 4.4 shared transition (`src/ui/transition.ts`) **done 2026-11-30**; phone shots in `tests/duels/screens.spec.ts`; iPhone check pending | S–M | B15, B16 | screenshots |
| B20 | Points module (5.1) — **done 2026-11-30** (`07c9cf5`): `src/core/points.ts` (local 10/6/4/0; cup and online GP 10/6/4/3/2/1, Q2); tournament and cup use it | XS | — | `points.test.ts` |
| B21 | Tournament core v2 (5.2) — **done 2026-11-30** (`93074d6`): `src/core/series.ts` seat-keyed 2–8, DNF, v1 migration, ties, identity, invalidation | S | B20 | `series.test.ts` |
| B22 | Server Series + GP lobby (5.3) — **done 2026-12-01**: server GP (protocol 10) freezes the roster by seat ID at race 1, scores each race once, and uses a 20 s intermission or host Next. The host's lobby ends it. Local tournaments use series v2 with `p0`–`p3`, in-place v1 save migration, 10/6/4/0 points and shared titles on equal points. | M | B08, B15, B18a, B21 | `tests/duels/grand-prix.spec.ts`, `tests/unit/tournament.test.ts`, `tests/unit/series.test.ts` |
| B23 | **Done 2026-12-01:** host preset/custom schedule (2–6 races), read-only guest schedule, standings with points and movement, next circuit and server intermission countdown. Admission reserves for the heaviest scheduled round. | S | B22 | `tests/duels/grand-prix.spec.ts`; phone layouts in Chromium, physical iPhone pending |
| B24 | **Server implemented 2026-12-01:** LiveKit adapter, lobby and Results grants, generation revocation and host mute authority (6.2–6.3). **B24.1 passed 2026-12-02** under the owner-revised HTTP-200 acknowledgement requirement (`cffd014` unused/departed + `DeleteRoom`). | S | B15 | `tests/unit/voice.test.ts`; [connected cutoff](../../benchmarks/2026-12-01-b-voice-staging.md#deleteroom-restage-2026-12-01); [B24.1 acks](../../benchmarks/2026-12-01-b-voice-staging.md#b241-provider-revocation-acknowledgements) |
| B25 | **Client implemented 2026-12-01:** lazy voice, first-entry mute and per-seat mic restoration in lobby and Results, deafen, volume, speaking indicators, mute-one/mute-all, iOS permission text (6.4-6.5). | M | B24 | Local checks in [B24 review](../../reviews/2026-12-01-codex-b24-voice.md); release gated on live B-voice including mobile capture and moderation. |
| B26 | Soak/reconnect/restart benches (7), closed by owner disposition | M | B02 | Reconnect token **200/200** + lobby Away 1/1; non-lobby Away drawing 3/3, racing 3/3, results 1/1 ([record](../../benchmarks/2026-12-02-b26-away-nonlobby.md)); SIGTERM drain; WAN **200/200** at 150±40. B26.1 idle retention done. Phone app-close is the 2026-12-02 OI-3 owner confirmation. [B26.3 closed by owner disposition](../../benchmarks/b26-3-official-linux.md). |
| B27 | Results: host **Change circuit** (primary) back to lobby; Race again (same/new lines) secondary (§6.1) — **done 2026-11-29** | S | — (owner request; B08 migrates it) | room tests incl. last vote racing `lobby`, same/fresh rematch, delayed messages; duel spec |
| B28 | Diagnostics readout: tier, render scale, frame p50/p95, step-downs (§6.2) — shipped | XS | — | visible in Settings |
| B28b | Race-scoped graphics snapshot at Results (last online and last local race) (§6.2) — **done 2026-11-29** | S | — | survives leaving the room. Owner reading 2026-12-02: Auto sometimes reached Low, the PC looked better, and the jumpiness is not the tier. The four matched snapshots were not attached |
| B28c | Background during covered time — **done 2026-11-30** (`e4b43c4`): panel time stops at the last skipped callback and one hidden interval is counted | XS | — | `race-sampler.test.ts` |
| B29 | Governor: ignore loading frames, two consecutive slow windows (§6.2); step-up only with Q14. Not the 2026-12-02 jumpiness fix | S | B28b evidence | no tier drop from a circuit load; unit tests on `FrameGovernor`; Auto still cannot step below Low |
| B30 | Dynamic render scale within the tier (§6.2). Not the 2026-12-02 jumpiness fix | M | B28b evidence | iPhone online p95 ≤ 33 ms and no governor step-down, defined floor/cap/window; iPhones can still choose Medium or higher |
| B31 | `/stats`: process CPU (user + system over wall), mean step, seats, frame-build time — **done 2026-11-30** (`8ddd5b5`) | XS | — | fields visible; unit test |
| B32 | Private Room driver car previews and visible room-code entry (§6.3): B32.1 and B32.2 implemented. B32.4 implemented. B32.3 owner accepted | Codex | — | iPhone: room code and Join visible without scrolling; each occupied card shows its driver's car paint **Owner 2026-12-08: B32.3 accepted on iPhone.** New **B32.5**: the same visible room code with an easy share in Speed Cup (owner: the code is hard to find and share there). **B32.5 implemented 2026-12-08:** Speed Cup home shows the cup code large at the top with Copy code and Share (the invite text includes the code); iPhone check pending. |
| B33 | Six-seat Gate B preparation and per-circuit verdict (§12) | L | B14.1, B26, B28b.1 | One-hour concurrent-room evidence and all Gate B criteria recorded. |
| B34 | Private race phase readiness and transitions (§6.4) — B34.3 released, B34.4 owner accepted | — | B19, B16 | Record physical-device checks **Owner 2026-12-08: B34.4 half-approved.** New **B34.5**: a fuller loading/waiting screen, fades and more professional transitions, and longer waits between phases. **B34.5 implemented 2026-12-08:** track intro 4 s; preparation at least 3 s and staging at least 4 s even when every device is ready; Grand Prix intermission 30 s; paddock fades 450 ms and screen transitions 420 ms; loading and waiting screens show the circuit, race and laps, a moving stripe and a tip. iPhone check pending. |
| B35 | Drawing guidance and possible final window (§6.4) — B35.1 released; B35.3 withdrawn on the server 2026-12-09 (every driver keeps 30 s + 5 s); iPhone owner accepted | — | B15, Q15 for timing | Clear timer and server-consistent accepted deadlines. [Live Canyon follow-up](../../benchmarks/2026-12-03-grand-canyon-online.md#2026-12-04-live-result) observed a connected seat withdrawn during synchronized dense submissions. The server now validates full lines on a worker and honors already queued submissions. All four dense submissions reached the live grid in `1e5c87d`. **Owner 2026-12-08: accepted.** New **B35.4**: a slightly larger timer and a warning sound as time runs out. **B35.4 implemented 2026-12-08:** larger drawing clock (32 px in the planning guide, 26 px floating), a pulse under 10 s (none with Reduce Motion), and a tick each second from 5 s (brighter for the last 3 s) while your line is unsent, in Private Race and Speed Cup. iPhone check pending. |
| B36 | Optional Grand Prix recap (§6.4) — released | — | B23, B34.3 | Approved placement and preserved scoring and intermission timing |

Agents take turns on `main` (owner decision): one agent holds the turn, recorded at the top of `AI_HANDOFF.md`, and
hands over with a handoff entry. A natural split by turn: simulation and server (B05, B08, B15–B18a) and client/assets
(B06, B07, B09, B12, B19) can alternate; voice (B24–B25) is self-contained. The other agent reviews the previous turn
in `docs/reviews/` before starting.

---

## 15. Architecture decision records (summary; full text in `docs/adr/`)

| ADR | Decision | Alternatives rejected | Why |
| --- | --- | --- | --- |
| 001 | Keep one authoritative Colyseus room per race in a Node process; scale by processes | Rewrite in another engine; worker threads per room | Works, measured, small surface; threads complicate state and Colyseus |
| 002 | Keep 60 Hz simulation and 20 Hz full-state quantized frames | Delta frames, custom binary, adaptive rates | 8-car frame ≈ 80 kbit/s; simplicity and resync-free recovery |
| 003 | Optimize static track queries before car-car broad phase | Sweep-and-prune now | Profile: contacts ~3 %, track queries ~70 % |
| 004 | One championship engine: generalized `core/tournament.ts` | New online GP module | No online GP exists; avoid two implementations |
| 005 | Voice on LiveKit Cloud (free Build) behind an adapter; server-enforced phase gating | P2P mesh; self-hosted SFU on Render; Cloudflare Realtime (kept as fallback) | Mesh fails at 8 on phones; Render lacks UDP; best SDK for the effort |
| 006 | Rooms and GP in memory; Postgres only for cups (Q8) | Persist rooms/GP | No measured need; DB stays out of the tick |
| 009 | Seats survive drops for the room's life via device seat keys (Q7) | 30 s window only | Remote friends on phones drop often; rejoining must be one tap |
| 010 | Stay on Render Free; > 4 seats only on light circuits, one such room (Q3) | Paid instance now | Owner keeps online play free; revisit at the S1 trigger |
| 007 | Seat count is configuration + server flag; 8 architectural, 6 offered after gate | Hard-coded 6 | Expansion without redesign |
| 008 | Two rows for > 4 cars, back row rotating per race/round (Q1) | Narrower cars/road; cap at 4 | Physical road width is fixed by the rules |

---

## 16. Owner decisions (2026-11-28) and remaining approval

| # | Question | Decision |
| --- | --- | --- |
| Q1 | Grid for 5–8 cars | Two rows of up to four; back row rotates every race in the room and every GP round |
| Q2 | Online GP points | 10/6/4/3/2/1/0/0 for every room size (same as the Weekend Cup); local tournaments keep 10/6/4/0 |
| Q3 | Hosting | Stay on Render Free; more than four seats only on light circuits, one such room at a time |
| Q4 | Voice | LiveKit Cloud free Build plan behind an adapter (owner creates the account; secrets only in Render) |
| Q5 | Name | Player-facing "Private Race"; internal names unchanged |
| Q6 | Drawing limit (updated 2026-11-30) | **30 s** server deadline (owner decision 2026-11-30; was 45 s) with the remaining time visible to every player. At zero, the car follows any usable portion the player drew and the circuit's standard reference line for the rest. A driver without a usable drawing sits out the race and keeps their seat. |
| Q7 | GP joins | Join only before round 1; dropped players can always reclaim their seat, and rejoining must be easy (§7.1) |
| Q8 | GP persistence | Memory only in v1 |
| — | Plans location | All plans move to `docs/plans/` |
| — | Branching | `main` only; agents take turns (no concurrent edits) |
| — | Issues/backlog | Files in the repository (`docs/OPEN_ISSUES.md`, backlog table here) |

### Open owner decisions after the 2026-11-29 review (Q9–Q14)

| # | Question | Options (recommended first) | Needed by |
| --- | --- | --- | --- |
| Q9 | Where to run the six-seat preflight and gate B load runs | **Decided 2026-11-30 (owner): (b) the live service at quiet hours** (live rooms can be refused or slowed during runs; announce/schedule runs, stop on live-player impact). Not chosen: (a) a temporary second Render Free service | B14 (Phase 2) |
| Q10 | If no circuit passes gate B on Free | (a) keep four seats on Free (Q3 unchanged); (b) approve a paid instance for six seats (revisits Q3) | **Decided 2026-12-06 (owner): (a) four seats on Free.** |
| Q11 | OI-8 now: the default budget `DUEL_CAPACITY` 9.2 Newport-rooms is ≈ 1.5× the Free allowance on benchmark numbers | **Decided 2026-12-02 (owner, America/Los_Angeles): keep 9.2 and watch `/stats` `behindMs`.** Do not set `DUEL_CAPACITY=6`. No Render change. Baseline: `docs/benchmarks/2026-11-29-baseline.md` §4. The [online prediction plan](online-prediction-refresh.md): playback fixes implemented; SYNC-03 retains 20 Hz; SYNC-04 handset acceptance pending. | Decided; watching is ongoing |
| Q12 | Which phases allow Roadster Radio | **Owner follow-up after the iPhone test:** join automatically in the lobby and on Results. New seats start muted. Restore the last mic choice for the same seat after the race or on foreground return. Host mute clears the saved unmute; drawing, racing and backgrounding stop capture. **Superseded 2026-12-09 (owner): Radio stays on in every phase, races included; backgrounding still stops capture.** | B24/B25 (Phase 6) |
| Q13 | Cutoff if the provider is unreachable at the boundary | **Decided 2026-12-01 (owner delegated):** official app stops capture and playback immediately; the race continues while the server retries removal. An already-connected modified client may stay connected until removal succeeds. Keep Radio off for that room until cleanup is confirmed. Token expiry alone does not end active media. | B24 (Phase 6) |
| Q14 | Allow Auto graphics to step back **up** within a session (exception to the `AGENTS.md` rule) | Ask only if the B28b trace shows loading-caused drops that the two-window rule does not fix | After B28b |

**Remaining approval:** the owner approves this plan before Phase 0 starts. After Phase 0 the baseline numbers are
reported; if they show six seats cannot meet the §12 gate on Free even on light circuits, that is brought back as a
question (it would revisit Q3), not worked around.

Assumptions: Render does not offer UDP for web services; Capacitor's WKWebView allows microphone access
with an Info.plist string; Opus voice at 24–32 kbit/s; the sandbox CPU ratios transfer to Render; average room 4 seats;
40 % of users racing at a time.

Not yet specified (fog, researched at phase pickup): exact podium visuals (Phase 4); custom GP schedule editor size
limits on phones (Phase 5); provider room naming and webhook use (Phase 6); multi-process routing scheme (S2).

## Always / Never
- Always: server authority; one simulation; byte-identical results for refactors (`pnpm test:legacy`); flags for seat
  counts, GP and voice; numbers before optimizations; secrets only in Render/GitHub secrets.
- Never (in this plan): public matchmaking, accounts, rule or track changes beyond the grid rule in Q1, paid services
  without Q3/Q4 approval, voice during drawing/staging/countdown/racing, Redis/brokers/Kubernetes before §10 triggers.

## 17. Sources (external, 2026-11-28)
- LiveKit Cloud plans: https://livekit.com/pricing.md
- Cloudflare Realtime pricing: https://developers.cloudflare.com/realtime/sfu/platform/pricing/ and TURN FAQ
  https://developers.cloudflare.com/realtime/turn/faq/index.md
- Render compute plans: https://render.com/docs/compute-plans-update.md, https://render.com/pricing.md
- Render shutdown delay (30 s default, up to 300 s): https://render.com/docs/websocket and
  https://render.com/articles/how-render-handles-zero-downtime-deploys (read 2026-11-29)
- LiveKit Build quotas and token/participant management, as cited in review finding 8–9:
  https://docs.livekit.io/deploy/admin/quotas-and-limits/, https://docs.livekit.io/frontends/reference/tokens-grants/

## 18. Review log

**2026-11-29, ChatGPT/Codex** (`docs/reviews/2026-11-29-chatgpt-private-multiplayer-2.md`, 11 findings; all accepted or
adapted, none declined; responses in that file). Changes: §4.1 historical (1); §4.6 not for sizing (4); §5.1 voice
phases → Q12, B27 transition noted (5, 8); §5.3 protocol numbering (11); §6.1 ordering and semantics (5, 6); §6.2
B28b, B29 step-up → Q14, B30 acceptance (7); §8 sizing and isolation (8, 9); §9 O1/O4 (4); §10 S3 and drain (10); §12
gates A/B (2, 3, 5); §13 Phases 0, 1, 2, 3, 4, 5, 6 (2, 4, 5, 11); §14 rows B02b, B03b, B28b, B31 and changed
B05/B07/B08/B10/B14/B18/B21/B24/B25/B27/B29/B30; §16 Q9–Q14; baseline record and ADRs 0002, 0003, 0005, 0006, 0009, 0010;
OI-8 corrected.

## Progress

The detailed backlog above is canonical for B-tickets; [`PROGRESS.md`](../PROGRESS.md) owns the cross-project Next queue and future Unity/camera/mode plans.

| Phase | Status |
| --- | --- |
| 0 Baseline | Partly done; B02b/B03b/B31 done; live Free numbers still via B14 |
| 1 Foundations | Done (B05–B09, O6) |
| 2 Six seats | B10–B13 done; production flag default 4; **B14 gate A evidence collected (15 summaries reported); formal assessment pending** |
| 3 Lifecycle | Done (B15–B18a) |
| 4 UI | B19/B27/B28b/B28c done; B32.1/B32.2 implemented. OI-3 device checks passed 2026-12-02. B32.4 implemented. B32.3 owner accepted. |
| 5 Grand Prix | Done (B20–B23, protocol 10); public GP flag still off |
| 6 Radio | B24/B25 implemented; eight-seat staging recorded; **B24.1 passed** under revised HTTP-200 ack requirement (owner 2026-12-02); B25.2 passed; **B25.1 passed** (owner 2026-12-02: Single Race, Grand Prix, installed app, plus earlier Safari checks); **B25.3 live** (`/health.voice` `livekit`, revision `eb9fc7e`, `maxSeats` 4) |
| 7 Testing | B26.1 idle retention done; non-lobby Away drawing 3/3, racing 3/3, results 1/1; token, SIGTERM and WAN already validated; B26.3 closed by owner disposition after the failed official Linux qualification and timer attribution; OI-3 owner confirmation 2026-12-02 |
| 8 Rollout | Public Radio live (`/health.voice` `livekit`, revision `eb9fc7e`, `maxSeats` 4). Public GP and six-seat flags still off |
| 9 Seven/eight seats | Not started; blocked on §12 |

## iPhone batch closure (2026-12-15)

B25.4, B32.3, B34.4, B34.5, B35.1, B35.4, B36 and the two-phone early-submit check: Owner approval, 2026-12-15: accepted for closure as part of the iPhone batch. No item-level device logs, tested revision, orientation details or measurements were supplied with this approval; this is owner disposition, not independently reproduced evidence. [Canonical checklist](paddock-circuits-cup-owner-steps.md#iphone-batch-2026-12-10).
