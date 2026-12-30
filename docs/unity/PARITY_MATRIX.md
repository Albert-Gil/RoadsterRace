# Feature inventory and parity matrix (U0.8)

Status: **approved by the owner 2026-12-13** (Q90–Q97: groups D1–D7 all A; the web client stays as it is, Q97). The
inventory itself is a PM-written reference; it changes only through a new PM turn. Owner Q87–Q89 A: one session, row IDs
`PAR-nnn`, approvals by group in [Decisions for the owner](#decisions-for-the-owner). Plan row:
[U0.8](../plans/pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline). This file absorbs
[UX-08.1](../plans/pending/game-mode-consolidation.md) (mode-parity matrix).

Purpose: one list of everything the web client does today, so U2–U4 do not rediscover it. Nothing here changes
web behaviour or adds a feature. Product rules stay in `AGENTS.md` and the linked docs; this file points to them and
does not restate them.

**Native progress at Newport (U3.2.4, 2026-12-24).** PAR-090, 091, 094 and 095 and the look of PAR-120 are done there;
PAR-093 too, except the boil-off of Launchsite's rockets. Automated evidence on the owner's PC only
([evidence](../plans/pending/unity-u3-evidence.md#u324-and-gfx-011-newports-look-and-the-sea)); no iPhone check yet.
The owner accepted the look for now on 2026-12-25 (Q260) and, after iPhone session B, as the look for all ten circuits (2026-12-29,
[Q282](../plans/pending/unity-u3-evidence.md#verdict-of-the-owner-q282)).

**Native progress in Solo Race (U3.2.7, 2026-12-26).** PAR-001, 032, 053 and 065 (pinch and +/-) work on Newport, checked in the
Editor only ([evidence](../plans/pending/unity-u3-evidence.md#u327-solo-race-connected)). One part of PAR-032 is not ported: the web's
pause after a frame of more than 0.5 s, because iOS reports interruptions itself.

**Native progress on the error screen (U3.2.8.b.5 and .12, 2026-12-27).** PAR-038 is done: "Try again" leads to Home, and a full race follows.
Checked in the Editor only ([evidence](../plans/pending/unity-u3-evidence.md#u328b6-to-12-fixes-by-unity)).

**Native progress on ghosts and the camera (U3.3.7, 2026-12-29).** PAR-084 and PAR-092 work in the app on Newport: the ghost of the best lap,
and the camera for one player and for several on one device. Checked in the Editor only
([evidence](../plans/pending/unity-u3-evidence.md#u3318-u337-u3314-and-u3315-the-closing-crash-the-modes-in-the-app-the-closed-lap-and-finished-cars)).

**Native progress on the other modes (U3.3.4, 2026-12-30).** PAR-024, 026, 031, 033, 034 and 055: two to four people, Time Trial, a Custom
Tour, a saved tournament and the tutorial start from Home and are played to their end on Newport. Checked in the Editor only
([evidence](../plans/pending/unity-u3-evidence.md#u334-u3312-u3313-and-u3320-the-screens-of-every-mode)). Not yet as on the web: numbers over the
cars (U3.3.23), cars on the grid while everyone takes a corner, and no line of player 1 with several people (both U3.3.22).

## How to read this

Target values:

| Target | Meaning |
| --- | --- |
| **U3** | Ported with parity in the native presentation phase (simulation parts also need U2, covered by the reference fixtures) |
| **U4** | Ported with the networking phase |
| **drop (Dn)** | Not ported to Unity. Approved through decision group Dn (Q90–Q96); the web client keeps it unchanged until U6 (Q97) |
| **after U6 (Dn)** | Not ported with parity; planned or wished-for later work, replanned after cutover. Approved through Dn (Q90–Q96) |
| **fix in Unity** | Ported, with a known web defect corrected (Q58 A) |
| **deferred** | Owner has not identified the feature (Q35 A) |

"Reference" names the stored evidence Unity can test against: **U0.3** races, **U0.4** drawing traces, **U0.5** track
contract, **U0.7** save schemas (planned, not done), **U0.9** service contracts (planned), **NET** corpus,
[asset inventory](ASSET_INVENTORY.md). "device" means a physical check on the reference device (iPhone 16 Pro Max; iPad checks deferred, U1.7.2).
Web files are cited by path and symbol; line numbers drift, so search by symbol.

**How this was built.** Two read-only source searches (screens, settings, input, web plumbing; online and
presentation) plus the binding docs, then targeted checks by the PM (listed in [Verified and assumed](#verified-and-assumed)).
It is an inventory, not a code audit.

## 1. Modes

| ID | Feature | Web source | Target | Reference |
| --- | --- | --- | --- | --- |
| PAR-001 | Solo Race: one human plus three CPU drivers, Easy/Normal/Hard (difficulty is session-only, not saved) | `welcome.ts` modes; `race-setup.ts`; `src/core/computer.ts` | U3 | U0.3 (CPU races, both difficulties on five circuits) |
| PAR-002 | Multiplayer on one device, 2–4 humans, sequential drawing, shared race, counterclockwise seats | `race-setup.ts`; `ballot.ts`; [AGENTS](../../AGENTS.md) seat rule | U3 | NET corpus; device |
| PAR-003 | Time Trial: one car, fastest-lap ranking, best-lap ghost toggle | `race-setup.ts`; `lap-ghost.ts`; `lap-storage.ts` | U3 | U0.3 (three Time Trials); U0.7 |
| PAR-004 | Tutorial: one guided lap on Newport Island, coach cards, Thrust then Hop prompts that freeze the race, no saves | `src/app/tutorial.ts`; `ui/panels/tutorial.ts`; [TUTORIAL](../TUTORIAL.md) | U3 | `tests/unit/tutorial.test.ts` replays; device |
| PAR-005 | Curated challenges: Fleet Explorer, Alpine Precision, Frontier Champion | `src/core/challenges.ts`; `ui/panels/challenges.ts`; [CHALLENGES](../CHALLENGES.md) | U3 | `tests/unit/challenges.test.ts` (Fleet paired crossings, Alpine clean laps, Frontier shared-title and eligibility rules); U0.7 (stamp storage). Frontier Cup is three rounds, one lap each, Hard (`src/core/challenges.ts`); the four-round wording in older rules is superseded by the Grand Canyon retirement rule. The three stored U0.3 Time Trials are Newport Island, Tahoe and Canyon South Rim, not Fleet |
| PAR-006 | Collection: three medals per venue, cosmetic unlocks at 3/5/8/15/24/30, badges, locked previews | `src/core/progression.ts`; `ui/panels/collection.ts`; [PROGRESSION](../PROGRESSION.md) | U3 | U0.7 |
| PAR-007 | Tournaments in Solo and Multiplayer: 10/6/4/0 points, tie sharing, one commit per round, save and resume, discard and exit prompts | `tournament-storage.ts`; `ui/panels/tournament.ts`; `src/core/tournament*` | U3 | U0.3 (four-round tour, 12 championship cases); U0.7 |
| PAR-008 | Cup presets Pacific, Frontier, Fleet (saved identity and round order, badge on completion) | `progression.ts`; [PROGRESSION](../PROGRESSION.md) | U3 | U0.3; U0.7 |
| PAR-009 | Private Race: room by code, lobby, seats, ready, drawing, race, results, rematch vote, reconnect | `src/duels/*`; `server/duel-room.ts`; [PRIVATE_DUELS](../PRIVATE_DUELS.md) | U4 | NET corpus, [`NET_PROTOCOL_V1`](../NET_PROTOCOL_V1.md); web `DUEL_PROTOCOL` 12 is not ported (Q-NET-2, no cross-play) |
| PAR-010 | Grand Prix: multi-round private race with standings and a skippable recap | `src/duels/screen.ts`; `paddock.ts`; [PRIVATE_DUELS](../PRIVATE_DUELS.md) | U4 | NET corpus |
| PAR-011 | Speed Cup / Weekend Cup: async cup by code, up to 16 players, 3 circuits, deadlines of 1/3/7 days, 15/30/60 s drawing | `src/cup/*`; `server/cup/*` | U4 | [SERVICE_CONTRACTS](SERVICE_CONTRACTS.md) (U0.9 done, `f3d7534`) |
| PAR-012 | Roadster Radio: LiveKit voice in Private Race rooms, mic and mute toggles, mic permission | `src/duels/radio.ts`, `radio-media.ts`; `server/voice.ts` | U4 | [SERVICE_CONTRACTS](SERVICE_CONTRACTS.md) (U0.9 done: grant JWT, admin calls, room messages; no HTTP route); device |
| PAR-013 | Rejoin your race: Home entry that restores a held seat | `welcome.ts`; `src/duels/seat.ts` | U4 | NET corpus; device |

## 2. Screens and flows

| ID | Feature | Web source | Target | Reference |
| --- | --- | --- | --- | --- |
| PAR-020 | Home: key art, four mode bars (Solo Race, Multiplayer, Time Trial, Tutorial), Collection and Challenges links, saved-tournament ticker, incompatible-tour notice | `ui/panels/welcome.ts` | U3 | device |
| PAR-021 | Home key art rotation: new picture on each arrival, never the previous, stable while on Home (Settings, Touch test, discard prompt belong to Home) | `src/app/hero.ts`; `themes.ts` `heroImages` | U3 | `tests/unit` hero rule; [asset inventory](ASSET_INVENTORY.md) |
| PAR-022 | Race setup, numbered sections: 01 race format, circuit cards (name, map, difficulty, length), mode-specific grid (CPU rivals, player count, ghost), laps 1–6, drawing view, drivers, paints, badges, Start | `presentation/race-setup.ts`, `setup-parts.ts` | U3 | device |
| PAR-023 | Random circuit button (not in Time Trial) | `race-setup.ts` | U3 | |
| PAR-024 | Tour intro, resume, replace and exit prompts: Keep it, Discard tournament, Save and exit, Discard and start new | `ui/panels/tournament.ts` | U3 | U0.7 |
| PAR-025 | Drawing (planning) screen: planning rail, whole-circuit and by-sector drawing, sector retry, Example line, take-turn, Home or Exit | `ui/panels/planning.ts`; `src/drawing/session.ts`; `src/app/stroke-compiler.ts` | U3 | U0.4 (163 traces); [PHONE_SECTOR_DRAWING](../PHONE_SECTOR_DRAWING.md) |
| PAR-026 | Handoff: shared-screen vote and per-seat turn-taking between drawers | `ui/panels/ballot.ts`; phase `handoff` | U3 | device |
| PAR-027 | Preview and confirm: shows the compiled line, first hazard and hazard count; never blocks racing | `main.ts` phase `preview`; `src/core/hazards.ts` | U3 | U0.4 |
| PAR-028 | Ready: each seat presses Thrust to be ready; Hop hidden | `main.ts` phase `ready`; `phases.ts` | U3 | device |
| PAR-029 | Countdown with starting lights, pads disabled | `shell.ts`; `phases.ts` | U3 | |
| PAR-030 | Racing HUD (time, lap, pace) and per-corner Thrust and Hop pads | `ui/hud.ts`; `shell.ts` | U3 | device |
| PAR-031 | Pause menu: Resume, Restart, Setup, explicit Home, Sound; tournament exit safeguards | `ui/panels/race.ts`; `main.ts` | U3 | |
| PAR-032 | Automatic pause on blur, hidden tab and orientation change | `main.ts` interrupt handlers | U3 | device (app lifecycle) |
| PAR-033 | Results: Restart (same lines), Draw new lines, Home; tournament standings and continue | `ui/panels/results.ts`; `tournament-ui.ts` | U3 | U0.3 standings |
| PAR-034 | Tutorial screens: intro, coach cards, Thrust and Hop prompts, results with Try again | `ui/panels/tutorial.ts`; `TUTORIAL_COPY` | U3 | |
| PAR-035 | Challenges screen and Collection screen (reachable from Home, Collection, Results) | `ui/panels/challenges.ts`, `collection.ts` | U3 | |
| PAR-036 | Settings sheet (Home and setup only): Audio, Race camera, Device, Graphics, Renderer | `ui/panels/settings.ts` | U3 (Renderer row: see PAR-118) | |
| PAR-037 | Touch test (four-corner pad diagnostics: press and cancel counts), reached from Settings › Device | `shell.ts`; `main.ts` phase `diagnostics` | U3 | device |
| PAR-038 | Error screen with Try again | `main.ts` phase `error`; `ui/panels/race.ts` | U3 (native error handling, not a page reload) | |
| PAR-039 | Online screens: entry, connecting, lobby (Paddock), intro, waiting, loading, race, menu, reconnecting, results; seat statuses; version-compatibility check and update recheck | `src/duels/screen.ts`, `paddock.ts`, `compatibility.ts`, `errors.ts` | U4 | NET corpus |
| PAR-040 | Cup screens: code entry, responsive lobby, same Home icon and position as Private Race | `ui/panels/tournament.ts`; `src/cup/*` | U4 | device |
| PAR-041 | Home exactly once on every screen (header, rail, ready, results, pause); Home reachable in one tap | [AGENTS](../../AGENTS.md) Home rule | U3 | device |

## 3. Settings and preferences

Keys are web storage names; their fields belong to U0.7 (`docs/unity/SAVE_SCHEMAS.md`, not yet written).

| ID | Feature | Web source and key | Target | Reference |
| --- | --- | --- | --- | --- |
| PAR-050 | Driver names (up to 18 characters, rendered as text), paints (six, plus reward paints; stainless steel `glacier` default and first), badge per driver | `race-settings.ts`; `roadster-race.preferences.v1` | U3 | U0.7 |
| PAR-051 | Laps 1–6 (default 2), circuit choice, ghost on/off, drawing view (Auto, By sector, Whole circuit) | `roadster-race.preferences.v1` | U3 | U0.7; [PHONE_SECTOR_DRAWING](../PHONE_SECTOR_DRAWING.md) |
| PAR-052 | Sound on/off. Web keeps it in memory for the session (verified: no storage call); Unity keeps the same unless the owner asks otherwise | `audio.ts` `muted` | U3 | |
| PAR-053 | Race camera Follow or Whole course, and zoom factor with reset (Whole course default in automated browsers) | `roadster.raceCamera`, `roadster.raceZoomFactor`; `race-camera.ts` | U3 | [race-camera plan](../plans/pending/race-camera-zoom.md); device |
| PAR-054 | Graphics tier Auto, Low, Medium, High (Ultra: PAR-142), Auto detection and frame-time governor that steps down | `graphics.ts`; `themes.ts` `graphicsTiers`; `roadster-race.graphics.v1` | U3 | U0.10 baseline, U1.5 tier mapping |
| PAR-055 | Computer difficulty and player count are session choices, not saved | `race-setup.ts`; `sessionOptions` | U3 | |
| PAR-056 | Tournament save (`roadster-race.tournament.v1`), collection (`roadster-race.progression.v1`), challenge stamps (`roadster-race.challenges.v1`), lap records and ghost replays (IndexedDB `roadster-race-laps`) | `*-storage.ts` | U3 (transfer from web saves decided at U5, Q34 A) | U0.7 |
| PAR-057 | Online identity and coaching keys: duel seat and held seat, duel coach, cup tokens | `src/duels/seat.ts`, `coach.ts`; `src/cup/client.ts` | U4 | U0.7; U0.9 |
| PAR-058 | Version gating: saves, records and tours carry rules, compiler, CPU and track versions; incompatible ones are rejected with names, paints and laps kept | [AGENTS](../../AGENTS.md); manifest | U3 | manifest, U0.7. Gating differs by save (U0.11a F5, [SAVE_SCHEMAS](SAVE_SCHEMAS.md)): Solo tours need rules, compiler and `COMPUTER_VERSION`; Multiplayer tours need rules and compiler; Time Trial lap keys depend on track, rules and compiler; ordinary preferences keep their own format-version checks. A tour save that omits a controller is accepted and takes the default for its seat; an explicit wrong controller is rejected |

## 4. Input, drawing and accessibility

| ID | Feature | Web source | Target | Reference |
| --- | --- | --- | --- | --- |
| PAR-060 | Drawing from the gate: lead-in, overshoot, lift before the line, timestamped samples, resting-finger bound, pace normalized by circuit length | `src/core/route.ts`; `src/drawing/*`; [AGENTS](../../AGENTS.md) drawing rules | U3 (compiler is U2) | U0.4 |
| PAR-061 | Phone sector drawing and device defaults (coarse pointer with short side ≤ 500 uses sectors under Auto) | `src/app/drawing-mode.ts` | U3 | U0.4; device |
| PAR-062 | Independent multitouch: one pointer per pad, ownership until release or cancel, ghost-click guard | `src/input/ownership.ts`, `press-guard.ts`, `router.ts` | U3 | device |
| PAR-063 | Thrust and Hop pads: 73.6 and 66 CSS px, per-seat corner layout, per-driver paint colours with two or more cars, scale with screen size up to 1.6× on large touch screens | `ui-scale.ts`; [AGENTS](../../AGENTS.md) pad rules | U3 | device (iPhone 15, iPad Air) |
| PAR-064 | Keyboard alternatives: solo Space and H; multiplayer A/L/Q/P and Z/K/W/O; Escape pauses; Enter on focused pad | `src/input/router.ts` | U5 (Q204 A, 2026-12-22; was U3 if a hardware keyboard is supported) | |
| PAR-065 | Pinch, wheel and +/- race zoom (73 m to whole course) | `main.ts` zoom handlers; `race-camera.ts` | U3 (pinch and +/-); wheel and pointer in U5 (Q204 A, 2026-12-22) | device |
| PAR-066 | Course fitting: fixed whole-course framing in drawing, preview, countdown and results; safe rectangle with 20 px phone margin; no automatic pan or zoom outside the race camera | `src/presentation/*` camera; [AGENTS](../../AGENTS.md) | U3 | device |
| PAR-067 | Safe areas and orientation: edge-to-edge scenery, landscape side rail, narrow-portrait bottom rail, auto-pause on orientation change; the app allows portrait and landscape on iPhone and all four orientations on iPad, full screen | `index.html`; `ios/App/App/Info.plist` | U3 | device |
| PAR-068 | 44+ px targets and 16 px+ form text | CSS (not read for this matrix) | U3 | device |
| PAR-069 | Assistive access: pads can be activated by click, focus and Enter, labelled controls | `src/input/router.ts` | U3 (Unity accessibility support must be proven; risk) | device (VoiceOver) |
| PAR-070 | Reduced motion follows the OS setting; there is no in-app toggle | `scene.ts`, `ui/transition.ts`, `vehicle.ts` | U3 (follow iOS Reduce Motion) | device |
| PAR-071 | OI-11 (a): the "Draw the way the big arrows…" message is unreachable; backward laps report "Continue around…" or "Start in the glowing box…" | [OI-11](../OPEN_ISSUES.md) | fix in Unity | U0.4 README |
| PAR-072 | OI-11 (b): where the gate sits on a curve (Launchsite, Santa Monica, Fleet) `lift-too-early` said "Part of your line is missing". **Closed 2026-12-21 (NET-02.2a.5.1.1, OI-17):** fixed in the web compiler and the C# port together; all ten `lift-too-early` drawings now say "Complete one lap…" | [early-lift plan](../plans/pending/early-lift-closure.md) | closed | U0.4 README; Q146 compile vectors |

## 5. Simulation and rules (portable core)

All of this is U2, tested by the reference fixtures and the manifest; the matrix lists it so no rule is orphaned.

| ID | Feature | Web source | Target | Reference |
| --- | --- | --- | --- | --- |
| PAR-080 | 60 Hz fixed step; rules v22, compiler v21, CPU controller v4, contact rules v3; physics, grip surfaces (asphalt, dirt, snow, sand), tire saturation, speed caps | `src/core/*`; [CURRENT_RULES](../CURRENT_RULES.md) | U3 (U2 core) | manifest, U0.3, U0.4 |
| PAR-081 | Car-to-car contact, three-second starting ghost in multi-car races, side-by-side grid, recoveries, hazards, authored jumps, Hop lanes, ramps and crests | `src/core/*`; [HOP](../HOP.md); [RECOVERY_ABILITIES](../RECOVERY_ABILITIES.md) | U3 (U2 core) | U0.3 |
| PAR-082 | Ten circuits with 16 m roads, authored barriers, parcels and water openings; see [section 8](#8-circuits) | `src/content/circuits.ts` | U3 (U2 core) | U0.5 |
| PAR-083 | CPU drivers Apex, Vector and Pulse, with versioned controller and conservative planned-grip caches | `src/core/computer.ts`; [CIRCUIT_CRAFT_AND_RIVALS](../CIRCUIT_CRAFT_AND_RIVALS.md) | U3 (U2 core) | U0.3 |
| PAR-084 | Time Trial ghosts: cosmetic, versioned, recorded from fixed-step motion; replay frozen per lap | `src/core/lap-replay.ts`; `lap-ghost.ts` | U3 | U0.3, U0.7 |

## 6. Presentation and audio

Asset-level detail (every file, licence, Unity plan) is in the [asset inventory](ASSET_INVENTORY.md); this section lists
the features.

| ID | Feature | Web source | Target | Reference |
| --- | --- | --- | --- | --- |
| PAR-090 | Roadster car model, wheels, paints, badges, shadow proxy, nozzles | `vehicle.ts`, `roadster-geometry.js`, `wheel-finish.ts`; [VEHICLE_REFINEMENT](../VEHICLE_REFINEMENT.md) | U3 | asset inventory; device |
| PAR-091 | Route rendering: planning 10/14 px and racing 8/11 px lines, live pace colours, once per frame | `pace-line.ts`, `live-pace-line.ts`; `themes.ts` | U3 | U0.4 |
| PAR-092 | Race camera: follow pose, shared-device pose, smoothing, pinch span; whole-course fit elsewhere | `race-camera.ts` | U3 | device |
| PAR-093 | Effects: tire marks, thrust vapour, cold-gas and hop puffs, jump feedback, exhaust, restrained dust (a particle effect exists in `vehicle.ts`; not inspected), Launchsite rocket boil-off | `tire-marks.ts`, `thrust-vapor.ts`, `cold-gas.ts`, `jump-feedback.ts`, `rocket-boiloff.ts` | U3 | device |
| PAR-094 | Shadows: contact, vehicle, static, cloud shadows; tier-dependent shadow maps | `contact-shadow.ts`, `vehicle-shadow.ts`, `static-shadows.ts`, `cloud-shadows.ts` | U3 | U1.5 |
| PAR-095 | Per-tier look: sky and reflections, bloom, ambient occlusion, colour grade and vignette | `themes.ts`; `post-processing.ts` | U3 (U1.5 maps tiers) | U1.5 |
| PAR-096 | Venue scenery generators that exist only as TypeScript: landscape terrain, plants, rocks, scatter and paths, per-venue landscape and detail modules, Yosemite waterfall and river life, shore surf and water depth, Fleet harbour and ships | `src/presentation/landscape/*`, `*-landscape.ts`, `*-detail.ts`, workers | U3 (re-bake or regenerate, per the asset inventory) | asset inventory |
| PAR-097 | Per-venue attractions and furniture (Santa Monica rides, Launchsite rockets, Tahoe resort, LA towers, bridge hangers) | [ATTRACTIONS](../ATTRACTIONS.md); [CIRCUIT_CRAFT_AND_RIVALS](../CIRCUIT_CRAFT_AND_RIVALS.md) | U3 | asset inventory |
| PAR-098 | Sound: 20 cues with synthesized fallback, 21 recorded files (drivetrain loop, tire loops, landing, impacts, countdown, menu sounds, four venue ambiences), master and music mix | `audio.ts`, `audio-assets.ts`; [AUDIO_INTEGRATION](../AUDIO_INTEGRATION.md) | U3 | asset inventory; licence open (Q80) |
| PAR-099 | Menu and results music, streamed | `menu-music.ts` | U3 | asset inventory |
| PAR-100 | Drift coaching and post-race advice are intentionally absent; keep lap, finish, contact and recovery feedback concise | [AGENTS](../../AGENTS.md) | U3 (stay absent) | |

## 7. Web-only plumbing and development tools

| ID | Feature | Web source | Target | Reference |
| --- | --- | --- | --- | --- |
| PAR-110 | Stale-build reload at safe moments, build id on `data-build`, preload-error handling | `src/app/stale-build.ts`; `vite.config.ts` | drop (D1) | |
| PAR-111 | GitHub Pages hosting: base path, `%BASE_URL%` assets, manifest and icons, absence of a service worker | `vite.config.ts`; `src/presentation/urls.ts`; `public/manifest.webmanifest` | drop (D1) | |
| PAR-112 | Zoom guard, `user-scalable=no`, `touch-action` rules (they stop the browser zooming; a native app has no page to zoom) | `zoom-guard.ts`; `index.html` | drop (D1) | |
| PAR-113 | Capacitor iOS wrapper, SystemBars config, SceneDelegate, unsigned `.ipa` workflow | `capacitor.config.ts`; `ios/`; [IOS_APP](../IOS_APP.md) | drop at U6 only (D1) | U1.2; U6 rollback plan |
| PAR-114 | Dev tools: `window.__roadster` inspector, `?simRate` test clock, dev theme key, motion-trace save, `?graphics=` and `?renderer=` overrides, own-prediction and duel test flags | `dev-api.ts`, `test-clock.ts`, `main.ts` | drop (D1); Unity gets its own debug tools | |
| PAR-115 | `?theme=graphite` URL theme (not saved) | `main.ts` | drop (D4) | |
| PAR-116 | Lazy scenery chunk loading and WebGL context-loss notice | `main.ts`; `scene*` | drop (D1) | |
| PAR-117 | Mobile-web safeguards: viewport `viewport-fit=cover`, no service worker, page-level text size rule | `index.html` | drop (D1) | |
| PAR-118 | Renderer choice WebGL 2 or WebGPU beta, and the "Last race render readings" note in Settings | `graphics.ts`; `settings.ts` | drop (D2); Unity uses Metal and gets its own device diagnostics (U1.7) | U0.10 |

## 8. Circuits

Ten registered circuits (`src/content/circuits.ts`, contract in U0.5). Player-facing names follow `AGENTS.md`;
binding venue rules are in the docs linked from its "Venue and milestone rules" index.

| ID | Circuit (stable id) | Distinct play features to keep | Target |
| --- | --- | --- | --- |
| PAR-120 | Newport Island (`coastal-launch`; aliases `newport`, `newport-island`) | Easy course, tropical-garden apex parcel; Tutorial venue | U3 |
| PAR-121 | Launchsite (`orbital-launchyard`; alias `launchsite`) | Service lane, hairpin wing and rocket-yard Hop lanes; rockets, ships | U3 |
| PAR-122 | Golden Gate (`golden-gate`) | Road-width suspension bridge, supported city blocks, Hop lane | U3 |
| PAR-123 | Santa Monica (`santa-monica`) | Automatic timber ramp across a water gap, pier rides, bulkhead landing | U3 |
| PAR-124 | Grand Canyon (`canyon-south-rim`; alias `grand-canyon`) | Packed dirt at an absolute 38.4 m/s² lateral grip (rules v22; about 85% of the current 45 m/s² asphalt, [CURRENT_RULES](../CURRENT_RULES.md), `src/core/surfaces.ts`), natural-crest crossing, hidden Hop trail | U3 |
| PAR-125 | LA nights (`la-nights`) | Authored channel jump, backlot Hop lane, towers | U3 |
| PAR-126 | Snowy Tahoe (`snowy-tahoe`) | Snow surface, three main-road takeoffs, forestry Hop trail, heightfield | U3 |
| PAR-127 | Capitan Yosemite (`capitan-yosemite`) | Creek crest, fallen-cedar Hop trail, water and canoes, heightfield | U3 |
| PAR-128 | San Diego Fleet (`san-diego-fleet`) | Support vessels with manual Hop entries and automatic return jumps, fleet equipment | U3 |
| PAR-129 | LAX (`lax`) | Layered road sections (upper and lower crossings by ordered progression) | U3 |

All ten use 16 m roads and need exact-geometry parity (U0.5 round trip, U0.4 compiled fixtures).

## 9. Cross-mode grid (absorbs UX-08.1)

One line per mode and stage, from the sources above. "Same" means the same screen or rule as Solo. Cells marked *(to
verify)* come from the source inventory and have not been exercised in the running app.

| Stage | Solo | Multiplayer (same device) | Time Trial | Tutorial | Private Race / Grand Prix | Speed Cup |
| --- | --- | --- | --- | --- | --- | --- |
| Entry | Home bar | Home bar | Home bar | Home bar | Setup › Multiplayer › online entry (needs the room server) | Setup entry; code (needs the cup service) |
| Setup | Race setup 01–04, difficulty | Same, player count 2–4 | Same, ghost toggle, one car | None; fixed Newport Island, one lap | Lobby: seats, circuit, laps, capacity, Grand Prix, venues offered | Code, deadline, laps ≤ 3 |
| Drawing | One human, sectors or whole circuit | Sequential per seat with handoff vote | One human | One human, coach card, Example line | Simultaneous per device, 30 s limit | 15, 30 or 60 s limit |
| Race | Three CPU, 3 s contact ghost | 2–4 cars, 3 s ghost | One car, no ghost period | One car, prompts freeze the race | Server rooms, up to four seats | Asynchronous runs |
| Results | Restart, Draw new lines, Home | Same | Lap time, best lap, ghost | Lap time, Solo Race, Try again, Home | Results, rematch vote, recap (Grand Prix) | Standings by circuit places |
| Progression | Medals Finish, Clean, Rival | Medals Finish, Clean (Rival is Solo only) | Finish and Clean medals; lap records | None | None: online races award no local medals, records or challenge stamps ([PRIVATE_DUELS](../PRIVATE_DUELS.md#binding-rules-moved-from-agentsmd-2026-12-13)) | Counted runs go through the Time Trial path and emit local medal evidence (U0.11a F3, from `src/main.ts`; author check pending). Watching a run must not submit a lap or award anything. Author check (U0.11a.1, confirmed): the web client lets a watched clean lap award the viewer a `clean` medal; CUP-08 fixes it in the web client, and Unity ports the intended rule (no evidence while watching) |
| Resume and rejoin | Tournament save | Tournament save | Records persist | None | Held seat and rejoin (30 s reconnect) | Cup token |

What looks shared today and could become one component after U6 (this is UX-07 and UX-08.2 territory, not new work
now): the Results panel and its three actions, the Ready gate, the Thrust and Hop pad layout, the setup sections, and
the Home bar pattern. Mode-specific by nature: the drawing time limit, handoff vote, tournament standings, rooms,
tokens and Radio.

## 10. Not shipped today (so not parity)

| ID | Item | Source | Target |
| --- | --- | --- | --- |
| PAR-130 | GFX-01 Newport Island visual pass | [plan](../plans/pending/newport-visual-pass.md) | GFX-01.1 (the sea) in U3 since 2026-12-23 (Q242 A); new scenery models after U6 (D5) |
| PAR-131 | UX-14.1–14.4 screen redesigns | [plan](../plans/pending/game-mode-consolidation.md#ux-14--screen-redesigns-owner-2026-12-12) | UX-14.1–14.3 in U3 since 2026-12-23 (Q243); UX-14.4 after U6 (D5) |
| PAR-132 | UX-07 reusable Results, UX-08.2 next shared UX slice, UX-11, UX-12 | [plan](../plans/pending/game-mode-consolidation.md) | after U6 (D6) |
| PAR-133 | UX-09 ORG and UX-10 Valor | Q35 A | deferred (not identified) |
| PAR-134 | VEH-01–VEH-06 vehicle variety and cosmetics | [plan](../plans/pending/vehicle-variety.md) | after U6 (D6) |
| PAR-135 | GAME-01–GAME-05 gameplay, sharing and venue ideas | [plan](../plans/pending/game-mode-consolidation.md#future-gameplay-and-content-exploration) | after U6 (D6) |
| PAR-136 | COM-01–COM-06 commercial development | [plan](../plans/pending/commercial-development.md) | after U6 (D6) |
| PAR-137 | B29/B30 adaptive online render resolution (conditional) | [private-multiplayer-2](../plans/pending/private-multiplayer-2.md) | after U6 (D6) |
| PAR-138 | Leaderboards and accounts (AGENTS: "remain later work") | [AGENTS](../../AGENTS.md) | after U6 (D7) |
| PAR-139 | Public Radio (open product question) | [AGENTS](../../AGENTS.md) | after U6 (D7) |
| PAR-140 | Haptics (no vibration or haptic code exists on the web client) | grep of `src/` and `ios/App/App` | after U6 (D7) |
| PAR-141 | In-app reduced-motion toggle (OS setting only today) | PAR-070 | after U6 (D7) |
| PAR-142 | Ultra graphics tier with screen-space reflections (web offers it; iPhone and iPad start at High under Auto) | `themes.ts` `graphicsTiers`; [IOS_APP](../IOS_APP.md) | after U6 (D3) |
| PAR-143 | Seven or eight room seats (B33.2), hosting expansion (B33.3), public Grand Prix (B23.1) | [PROGRESS](../plans/PROGRESS.md) waiting list | after U6 (D7) |

## Decisions for the owner

Owner Q89 A: approve by group. Every row marked "drop" or "after U6" is in a group. **Answered 2026-12-13: all seven
groups A (Q90–Q96, in order D1–D7).** **Q97:** "drop" and "after U6" mean *not ported to Unity*. The web client keeps its
current version and every feature listed here, unchanged, until U6 cutover; nothing is removed or changed on the web
because of this matrix. Answers are also in [PROGRESS](../plans/PROGRESS.md).

| Group | Rows | Proposal and reason | Owner answer |
| --- | --- | --- | --- |
| D1 | PAR-110–114, 116, 117 | **Drop** web hosting, browser safeguards and web dev tools. A native app has no stale bundle, page zoom or Pages path. PAR-113 (Capacitor) stays until U6 cutover and parity, per the plan; it is not removed earlier | **A** approved (Q90) |
| D2 | PAR-118 | **Drop** the WebGL/WebGPU renderer switch and its readings note. Unity uses Metal; device frame statistics come from U1.7 diagnostics | **A** approved (Q91) |
| D3 | PAR-142 | **After U6**: Ultra tier. Auto starts iPhone and iPad at High, so Ultra is reachable only by hand; U1.5 maps Low, Medium and High | **A** approved (Q92) |
| D4 | PAR-115 | **Drop** the `?theme=graphite` URL toggle (dev only, not saved) | **A** approved (Q93) |
| D5 | PAR-130, 131 | **After U6**: GFX-01 and UX-14.1–14.4. Already your decision of 2026-12-12; listed so every "after U6" row is confirmed here | **A** approved (Q94) |
| D6 | PAR-132, 134–137 | **After U6**: the very-long-term plans (UX-07, UX-08.2, UX-11, UX-12, VEH, GAME, COM, B29/B30). They stay on the existing deferred list | **A** approved (Q95) |
| D7 | PAR-138–141, 143 | **After U6**: leaderboards and accounts, public Radio, haptics, in-app reduced-motion toggle, extra seats and public Grand Prix. None exists today, so Unity parity does not need them | **A** approved (Q96) |

Other points for you, not approvals:

- **PAR-052 Sound persistence:** the web app does not remember the Sound switch. Unity copies that unless you want it saved (that would be an owner product choice).
- **PAR-069 Accessibility:** Unity UI accessibility (VoiceOver for menus and pads) is the least certain parity item; it needs an early device check in U3.
- **PAR-071 and PAR-072:** recorded as "fix in Unity" (Q58 A); the OI-11 row was deleted when the matrix was accepted (Q90–Q97). PAR-072 was closed on 2026-12-21 by NET-02.2a.5.1.1 in both compilers (OI-17).

## Verified and assumed

- **Verified by the PM (this session):** Home modes and links (`welcome.ts`); Sound is not persisted (`audio.muted` starts false, no storage call in `audio*.ts` or `settings.ts`); Settings holds Audio, Race camera, Device, Graphics and Renderer; `DEFAULT_LAPS` 2, `MIN_LAPS` 1, `MAX_LAPS` 6; `Info.plist` has a microphone usage string for Private Race lobby talk, hidden status bar, full-screen requirement and the orientation lists above; no haptic or vibrate code in `src/` or `ios/App/App`; hero rotation rule in `hero.ts`; Capacitor config.
- **From the source searches, not re-read:** the screen, input, online and presentation tables, including file names and constants (room timers, cup limits, tier shadow-map sizes). A few cells are marked *(to verify)*.
- **Assumed:** a dust effect exists (search hit in `vehicle.ts`; not inspected); tutorial progress is not persisted (no storage call found); 44 px targets and text sizes come from CSS, which was not read; the Private Race and Speed Cup entries in production depend on the `VITE_DUEL_SERVER` build setting (not checked).
- **Not checked:** the running app, any device, venue-by-venue feature lists beyond the `AGENTS.md` rules.
