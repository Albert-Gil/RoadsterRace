# U3 · Native presentation delivery plan

Status: **approved by the owner 2026-12-22 (Q199–Q204, all A).** Written in U3.0 (Q192 A). **No U3 task may start until the owner accepts the gameplay
gate [U2.1-G](unity-u2-delivery.md#u21-g-gate) (recorded in U2.1-G.3).** Audited 2026-12-22 with the verdict *amend before implementation*: see the [proposed amendment](#proposed-amendment-from-the-audit-aud-01113-and-aud-0115).
Parent: [native Unity migration](native-unity-migration.md#migration-packages-and-gates), package U3. Scope source:
[parity matrix](../../unity/PARITY_MATRIX.md). Baseline: [ADR-0012](../../adr/0012-unity-ios-baseline.md). Evidence will go to `unity-u3-evidence.md`.

## Goal and limits

Turn the Unity feasibility app into the complete offline game, with the same rules, screens and behaviour as the web client.

- **Order (Q196 A):** one complete Solo Race on Newport Island first, then the other modes, then the other nine circuits.
- **Device (Q197 A):** the iPhone 16 Pro Max decides U3. iPad layouts are checked in the Editor; the physical iPad check is U5.
- **Parity only.** U3 copies the shipped web screens. GFX-01, UX-14 and every "after U6" matrix row stay out, including the older note that U3 screens
  could follow the UX-14 spec.
- **Not U3:** online play, Radio and Speed Cup (U4); signing, save transfer, screen-awake policy (IOS-02) and audio rights confirmation (U5).
- **Unchanged:** rules v22, compiler v21, CPU v4, contact v3, track versions, `src/**`, `server/**` and existing fixtures.

## What exists and what is missing

Read from the code on 2026-12-22, except where marked as inferred.

| Area | Reuse as it is | Missing |
| --- | --- | --- |
| Simulation | `Core/**`: compiler, physics, contacts, CPU drivers, standings, points, series; 80 of 80 races match on the iPhone | Nothing for offline racing |
| Race host | `FixedStepClock`, pose interpolation, `RaceHashCheck` | `RaceHost` replays `ScriptedRace` only: recorded presses, ends by script length, discards `DrainEvents()`. No human input or pause |
| App | One `BootstrapInfo` component that builds everything; EnhancedTouch ownership in `Controls.cs`; diagnostics and export | No screens or phase machine; all UI is IMGUI. The web has 20 phases in `src/app/phases.ts` |
| Offline logic | `Series`, `Points`, `PracticeSamples` | Drawing session, sectors, partial line, ramp warnings, lap recorder, progression, challenges, tutorial and save parsing. `Core/Replay.cs` plays fixtures; it is not the lap ghost |
| Camera | `CourseView.Fit` whole-course fit, with Newport and Tahoe branches | Race camera: follow, shared framing, pinch, smoothing |
| Venues | `unity/Tools/newport.mjs` bakes both venues from the web generators; for Tahoe it runs the web's own `buildTahoe` in Node without a GPU | Eight circuits. Newport's bake is composed by hand, not from the web's full scenery |
| Look | Three tiers, one shadow map, SRP Batcher shader | Post effects, effects, paints and badges, venue skies, animated scenery |
| Audio | Three clips | The other 18 recordings, music, mixing |
| Storage | Diagnostics files only | Preferences, tournament, progression, challenges, lap records |

**Matrix gap found:** the preview also warns about ramps and Hops drawn too slowly (`src/core/ramp-warnings.ts`, used at `src/main.ts:717`). No PAR row
lists it. U3.2.6 delivers it with PAR-027; U3.6.5 adds it to the matrix.

## Architecture decisions

1. **New engine-free assembly `Game/`** (`RoadsterRace.Game`, depends on `Core`, no UnityEngine). It holds the ported offline logic. `Core` stays the
   determinism-critical library shared with the future server, so U3 does not disturb the corpus evidence.
2. **Test before screens.** `Game/` runs under `dotnet test` on Linux against vectors recorded from TypeScript, as U2 did. Unity tests cover only what needs Unity.
3. **One interactive race session** takes `(tick, seat, ability)` presses from any source. Touch, the tutorial, tests and later NET-03.2 use the same entry.
   Tick order stays human presses, CPU drivers, step (Q180 A).
4. **One venue baker, not ten ports.** The web has one entry point for all scenery (`buildScenery`). U3 runs it in Node, bakes meshes, colours and textures, and
   ports to C# only what moves. U3.1.4 proves this on Newport before other venues depend on it.
5. **One input owner.** Pads, drawing and pinch stay on EnhancedTouch; the UI framework receives menu touches only (ADR-0012 bars duplicate dispatch).
6. **Slow work off the main thread:** line compiling and CPU planning, which the web also moves to a worker.
7. **Saves keep the documented JSON** ([SAVE_SCHEMAS](../../unity/SAVE_SCHEMAS.md)) as files with atomic replacement, so U5 save transfer stays a file import.
8. **Diagnostics stay.** Stats, Tahoe Live, Corpus and the exports remain reachable in test builds throughout U3; the F10 rule and the performance checks need them.

## Conventions

- **Agent codes**, as in the [U2 plan](unity-u2-delivery.md#conventions): **Opus-H** Claude Code Opus High; **Son-H** Claude Code Sonnet High; **Sol-H** Codex
  GPT-6.2 Sol High; **Astra-M / Astra-H** Codex GPT-6.3 Astra Medium / High. If a model is unavailable, the agent reports it and waits for the owner.
- **Size:** S, M or L, relative. **Priority:** P0 blocks the milestone, P1 is required for parity, P2 can slip to a later U3 milestone, not out of U3.
- **Paths** are under `unity/Assets/RoadsterRace/` unless they start with another root folder. Tests for a path belong to the same task.
- **Closes PAR** names where a matrix row becomes complete. Earlier tasks may deliver part of it. Each U3 row has exactly one closing task.

### File ownership (Q200 A)

| Role | Owns in U3 |
| --- | --- |
| Unity | `Runtime/App/**`, `Runtime/Audio/**`, `Runtime/Camera/**`, `Runtime/Diagnostics/**`, `Game/**`, `Core/Host/**`, `Editor/**`, `unity/Tools/**` except the baker, `dotnet/RoadsterRace.Game*/**` |
| UX/UI | `Runtime/UI/**`, `Art/UI/**` |
| Graphics | `Runtime/Venues/**`, `Runtime/Vehicles/**`, `Runtime/Effects/**`, `Art/Venues/**`, `Settings/**`, `unity/Tools/venue-bake.mjs` |
| Developer | `tools/native-vectors.ts`, `fixtures/native/**`, matching `tests/unit` |

**Named exceptions for the Unity role:** `Runtime/UI/Spike/**` and `docs/adr/0013-*` in U3.1.5, `.github/workflows/dotnet-core.yml` in U3.1.2 and `Runtime/UI/Setup/**` in U3.4.4.
The rest of `Core/**` is closed in U3. A fault found there returns to Netcode with its fixture ID.

## Milestones

| Milestone | Result you can check | Needs | iPhone session |
| --- | --- | --- | --- |
| [U3.1 Foundations](#u31--foundations) | Tap Thrust and Hop in a real race; UI framework chosen on device evidence | U2.1-G accepted | A |
| [U3.2 Newport Solo Race](#u32--complete-solo-race-on-newport-island) | Home to results and back, with sound and final controls | U3.1 | B |
| [U3.3 Other modes](#u33--other-modes-on-newport-island) | Time Trial, Multiplayer, Tutorial and tournaments | U3.2; its iPhone build also needs U3.4.1 | C |
| [U3.4 All circuits](#u34--the-other-nine-circuits) | Ten circuits playable | U3.2; U3.4.4 also needs session C | D |
| [U3.5 Collection features](#u35--features-that-need-several-circuits) | Cups, Challenges, Collection | U3.3, U3.4 | With E |
| [U3.6 Closure](#u36--closure) | Every U3 parity row checked; owner decision | U3.5 | E |

### U3.1 · Foundations

| ID | Pri · size | Role · agent | Work and files | Acceptance | Closes PAR | Blocked by |
| --- | --- | --- | --- | --- | --- | --- |
| U3.1.1 | P0 · M | Developer · Sol-H | Record vectors from the TypeScript for all missing offline logic in one turn: drawing session, sectors, partial line, ramp warnings, lap recorder, progression, challenges, tournament resume, tutorial prompts, race-camera maths and save parsing. `tools/native-vectors.ts`, `fixtures/native/**`, `tests/unit`. | Two runs give identical files; every listed module has normal, edge and rejected cases; values that feed the compiler use the Q146 math twin; existing fixtures unchanged | – | Gate |
| U3.1.2 | P0 · M | Unity · Opus-H | App shell: split `BootstrapInfo` into a composition root and an explicit phase machine for the 18 offline game phases plus diagnostics and error. Create the `Game` assembly with its .NET project and add `Game/**` and `fixtures/native/**` to the .NET workflow, which today watches only `Core`. `Runtime/App/**`, `Game/**`, `dotnet/**`, `.github/workflows/dotnet-core.yml`. | A test covers every allowed transition and rejects the others; existing Unity tests pass; Tahoe Live and Corpus still run; a change in `Game/` alone starts the Linux tests | – | Gate |
| U3.1.3 | P0 · M | Unity · Opus-H | Interactive race session: presses from any source, pause and resume, restart with the same lines, natural finish, event stream, compile and planning off the main thread. `Core/Host/**`, `Runtime/App/**`. | The 34 `solo-u2` races, fed through the human-press path, give the recorded hash at every compared tick; pausing at three points in a race changes no hash; no main-thread step over 16.7 ms from compiling or planning in the Editor | 080, 081, 083 | U3.1.2 |
| U3.1.4 | P0 · L | Graphics · Astra-M | General venue baker, piloted on Newport: run `buildScenery` in Node for a circuit ID and write meshes, colours, textures and a list of moving parts. Handle props that load late and canvas-drawn textures. `unity/Tools/venue-bake.mjs`, `Runtime/Venues/**`, `Art/Venues/**`. | `--check` reproduces every file; mesh names and triangle counts match the web scene, with each exclusion listed; Newport no longer needs hand-composed scenery. **If two of the listed gaps cannot be solved, stop and return to the PM** | – | Gate |
| U3.1.5 | P0 · M | Unity · Opus-H | UI framework spike and hosted IPA A: the same two screens (a scrolling setup list and the race pads) in UI Toolkit and uGUI. Check current Unity 6000.3 documentation for VoiceOver, safe areas, Dynamic Type and text entry. Record the choice in ADR-0013. `Runtime/UI/Spike/**` (deleted in U3.2.5), `docs/adr/0013-*`. | One IPA with both variants, exported frame data and written owner steps | – | U3.1.3 |
| U3.1.6 | P0 | **Owner** | [Session A](#iphone-sessions). | ADR-0013 accepted; pads hold two independent touches; a real race ends normally | – | U3.1.5 |

### U3.2 · Complete Solo Race on Newport Island

**"Complete" means** this path works without diagnostics screens: Home → setup (Easy, Normal, Hard; laps; name; paint) → drawing, whole circuit and by sector → preview with
warnings → ready → countdown → race with Thrust, Hop, contact and recovery → pause → results → same lines, new lines or Home. Preferences survive a restart of the app. Modes and circuits
not yet built are not shown.

| ID | Pri · size | Role · agent | Work and files | Acceptance | Closes PAR | Blocked by |
| --- | --- | --- | --- | --- | --- | --- |
| U3.2.1 | P0 · L | Unity · Opus-H | Drawing logic: session, sectors, retry, partial line, Example line, ramp warnings, lift and lost-contact handling, corrected backward-lap message (Q58 A). `Game/Drawing/**`. | All U3.1.1 drawing vectors match, bit for bit where the result feeds the compiler; every U0.4 drawing gives the recorded accept or reject and message, except PAR-071 | 060, 061, 071 | U3.1.1, U3.1.3 |
| U3.2.2 | P0 · M | Unity · Opus-H | Camera and framing: whole-course fit for any circuit and safe area; race camera with pinch, buttons, reset and shared framing; orientation change cancels a stroke. `Game/Camera/**`, `Runtime/Camera/**`. | Camera vectors within 1e-9; road, gate and jump bounds inside the safe rectangle in both orientations on every iPhone class in the Device Simulator, with the 20 px phone margin | 066 | U3.1.1, U3.1.3 |
| U3.2.3 | P1 · M | Unity · Son-H | Audio and preferences: mixer, Newport cues and ambience, music, volume switch; stored names, paints, laps, view, camera and graphics tier; session-only sound and difficulty; Auto tier that only steps down. `Runtime/Audio/**`, `Game/Saves/**`. | Each race event plays its web cue once; damaged or old files fall back as in the schema vectors; preferences survive a cold start | 052, 054, 099 | U3.1.1, U3.1.2 |
| U3.2.4 | P1 · L | Graphics · Astra-M | Car and look: refined roadster, paints and badges, route lines at 10/14 and 8/11 px, tire marks, vapour, puffs, dust, shadows, sky, and tier-dependent bloom, grading, vignette and ambient occlusion. Finish Newport. `Runtime/Vehicles/**`, `Runtime/Effects/**`, `Settings/**`. | Side-by-side captures against the web per [visual acceptance](#visual-acceptance); car and barriers match collision footprints; effects are pooled with no allocation per frame | 090, 091, 094, 120 | U3.1.4 |
| U3.2.5 | P0 · M | UX/UI · Astra-M | Shared UI kit (fonts, colours, buttons, panels, 44 px targets, 16 px form text) and menu screens: Home with rotating art, Solo setup, Settings, Touch test, error. `Runtime/UI/**`, `Art/UI/**`. | Screens and copy match web captures at the same sizes in both orientations; every control has a spoken label; no control outside the safe area | 021, 036, 037, 038, 068 | U3.1.6, U3.2.3 |
| U3.2.6 | P0 · L | UX/UI · Astra-M | Race screens: planning rail, preview with hazard and ramp notes, ready, countdown, HUD, per-corner pads, pause and results. `Runtime/UI/**`. | As U3.2.5; pads are 73.6 and 66 px with one owner per touch; two pads and a cancelled touch behave as in the input tests; no coaching text | 025, 027, 028, 029, 030, 053, 062, 065, 100 | U3.2.1, U3.2.2, U3.2.5 |
| U3.2.7 | P0 · M | Unity · Opus-H | Integration: full path, automatic pause on interruption and rotation, warm-up before the first race for the known launch stall of about 0.3 s, scene and memory release. `Runtime/App/**`. | One PlayMode test completes the full path in each difficulty and all three result actions; race hash equals a headless run of the same lines and presses; no allocation per frame while racing | 001, 032 | U3.2.3, U3.2.4, U3.2.6 |
| U3.2.8 | P0 · M | Reviewer · **.a** Astra-H · **.b** Opus-H | Review U3.1 and U3.2. **.a** Codex reviews the Claude Code commits; **.b** Claude Code reviews the Codex commits. | Reports in `docs/reviews/`; P0 and P1 findings answered | – | U3.2.7 |
| U3.2.9 | P0 · S | Unity · Opus-H | Fix accepted findings; hosted IPA B; owner steps. | Findings re-verified; IPA evidence `result: PASS` | – | U3.2.8 |
| U3.2.10 | P0 | **Owner** | [Session B](#iphone-sessions). | Owner accepts the slice or lists defects | – | U3.2.9 |

### U3.3 · Other modes on Newport Island

| ID | Pri · size | Role · agent | Work and files | Acceptance | Closes PAR | Blocked by |
| --- | --- | --- | --- | --- | --- | --- |
| U3.3.1 | P1 · M | Unity · Son-H | Time Trial: lap recorder, fastest-lap store with memory fallback, cosmetic ghost frozen per lap, on/off. `Game/TimeTrial/**`. | Recorder vectors match; the same race has the same hash with the ghost on and off; a storage failure does not stop a race | 084 | U3.2.10 |
| U3.3.2 | P1 · L | Unity · Opus-H | Tournaments, saves and evidence: round commit, resume, discard and exit safeguards, version gating, medal and challenge evidence rules. `Game/Tournament/**`, `Game/Progression/**`, `Game/Saves/**`. | The 12 championship cases and the stored four-round tour match; closing the app at any point commits each round exactly once; incompatible saves are rejected and names, paints and laps kept | – | U3.2.10 |
| U3.3.3 | P1 · M | Unity · Opus-H | Multiplayer for 2–4 people (turn order, seats, shared race) and Tutorial logic (prompts that freeze the race). The race camera frames all cars on a shared phone. `Game/Session/**`, `Game/Tutorial/**`. | Stored 2, 3 and 4-car races match through the press path; tutorial vectors match; nothing is saved from the Tutorial | 092 | U3.2.10 |
| U3.3.4 | P1 · L | UX/UI · Astra-M | Screens: handoff vote, facing seats and pads, Time Trial setup and results, tour intro, resume, replace and exit, standings, tutorial cards. `Runtime/UI/**`. | As U3.2.5 and U3.2.6, with eight simultaneous touches in the input tests | 024, 026, 031, 033, 034, 055 | U3.3.1, U3.3.2, U3.3.3 |
| U3.3.5 | P1 · S | Unity · Opus-H | Integration tests per mode; a plain circuit selector for test builds, replaced in U3.4.4; hosted IPA C with Newport, Fleet and LAX; owner steps. | One PlayMode test finishes each mode; IPA evidence `result: PASS` | 002, 003, 004, 007, 056, 058 | U3.3.4, U3.4.1 |
| U3.3.6 | P1 | **Owner** | [Session C](#iphone-sessions). | Owner accepts the modes or lists defects | – | U3.3.5 |

### U3.4 · The other nine circuits

The simulation already supports all ten. This milestone adds their look, sound and selection. Batches follow how the web builds them.

| ID | Pri · size | Role · agent | Work and files | Acceptance | Closes PAR | Blocked by |
| --- | --- | --- | --- | --- | --- | --- |
| U3.4.1 | P1 · L | Graphics · Astra-M | **San Diego Fleet and LAX.** They have their own builders, the largest track contracts and stacked road levels, so they come first as the performance and layering risk. `Art/Venues/**`, `Runtime/Venues/**`. | Bake check passes; road, rails and obstacles match collision footprints; upper and lower road draw in the right order; [visual acceptance](#visual-acceptance) | 128, 129 | U3.2.4 |
| U3.4.2 | P1 · L | Graphics · Astra-M | **Snowy Tahoe, Grand Canyon, Capitan Yosemite:** height terrain, packed dirt and snow, weather, water. Replaces the U1 Tahoe bake. | As U3.4.1; tires rest on the simulation's ground heights | 124, 126, 127 | U3.4.1 |
| U3.4.3 | P1 · L | Graphics · Astra-M | **Launchsite, Golden Gate, Santa Monica, LA nights:** shared city and coast code, moving attractions, rocket vapour. | As U3.4.1; Reduce Motion freezes moving scenery | 093, 095, 096, 097, 121, 122, 123, 125 | U3.4.2 |
| U3.4.4 | P1 · M | Unity · Son-H | Circuit registry, cards, Random, circuit change that discards plans and frees memory, per-circuit ambience. `Runtime/App/**`, `Runtime/Audio/**`, `Runtime/UI/Setup/**`. | Every `solo-u2` race runs in its own scene with the recorded hash; two passes through all ten circuits differ by at most 10 MiB in footprint | 023, 051, 082, 098 | U3.3.6, U3.4.3 |
| U3.4.5 | P0 · M | Reviewer · **.a** Astra-H · **.b** Opus-H | Review U3.3 and U3.4, split as in U3.2.8. | As U3.2.8 | – | U3.4.4 |
| U3.4.6 | P1 · S | Unity · Opus-H | Fix accepted findings; hosted IPA D; owner steps. | As U3.2.9 | – | U3.4.5 |
| U3.4.7 | P1 | **Owner** | [Session D](#iphone-sessions). | Owner accepts each circuit or lists defects | – | U3.4.6 |

### U3.5 · Features that need several circuits

| ID | Pri · size | Role · agent | Work and files | Acceptance | Closes PAR | Blocked by |
| --- | --- | --- | --- | --- | --- | --- |
| U3.5.1 | P1 · M | Unity · Son-H | Pacific, Frontier and Fleet cups, Full Tour of all ten circuits, three challenges, unlocks at 3, 5, 8, 15, 24 and 30 medals. `Game/Progression/**`. | Challenge and progression vectors match, including the ineligible cases; a cup badge is awarded once | – | U3.3.2, U3.4.4 |
| U3.5.2 | P1 · M | UX/UI · Astra-M | Collection with locked previews, Challenges, cup choices and badges in setup, saved-tour line on Home. `Runtime/UI/**`. | As U3.2.5 | 005, 006, 008, 020, 022, 035, 050 | U3.5.1 |

### U3.6 · Closure

| ID | Pri · size | Role · agent | Work and files | Acceptance | Closes PAR | Blocked by |
| --- | --- | --- | --- | --- | --- | --- |
| U3.6.1 | P1 · M | UX/UI · Astra-M | Accessibility and layout sweep: VoiceOver, with the Q203 A minimum, Reduce Motion, all iPhone classes, iPad layouts in all four orientations in the Device Simulator, Home once per screen. | Audit table of every screen by size and orientation with no clipped or undersized control; iPad results marked "Editor only" | 041, 063, 067, 069, 070 | U3.5.2, U3.4.7 |
| U3.6.2 | P0 · M | Reviewer · **.a** Astra-H · **.b** Opus-H | Final review of U3.5 and U3.6 and open findings. If a deep audit (AUD-01.n) is due, it replaces **.a**. | As U3.2.8 | – | U3.6.1 |
| U3.6.3 | P0 · M | Unity · Opus-H | Fix accepted findings; final hosted IPA E; remove leftover spike and U1 replay code that nothing uses; owner steps. | Full automated gates; IPA evidence `result: PASS` | – | U3.6.2 |
| U3.6.4 | P0 | **Owner** | [Session E](#iphone-sessions). | Exports and checklist handed over | – | U3.6.3 |
| U3.6.5 | P0 · S | PM · Opus-H, **owner decides** | Record session E, walk every U3 matrix row to its evidence, add the ramp-warning row, list accepted differences and ask for the U3 decision. `docs/unity/PARITY_MATRIX.md`, `docs/plans/**`. | Every U3 row has evidence, an accepted difference or a named U5 item; owner decision in the decision log | – | U3.6.4 |

## Verification

### Automated gates

| When | Checks |
| --- | --- |
| While working | The smallest test that covers the change |
| End of each code turn, once | EditMode and PlayMode, `dotnet test` when `Core`, `Game` or vectors changed, bake `--check` when venues changed, `git diff --check` |
| Turn that changes `tools/`, `tests/`, `fixtures/` or `unity/Tools/` | Also `pnpm typecheck`, `pnpm test`, `pnpm build` |
| Before each hosted IPA | All of the above, plus the 80-race corpus in the Editor |
| Unity or Xcode version change | Avoid during U3. If forced, the [F10 rule](unity-u2-delivery.md#f10-determinism-rule-u18-accepted-by-the-pm-2026-12-16): all 80 races on the iPhone |

Browser, duel and `test:legacy` suites are not needed, because U3 does not change `src/` or `server/`. Q200 A: U3 turns that touch only `unity/Assets/**` or `dotnet/**`
(and documentation) skip the `pnpm` checks and say so in the handoff.

### Visual acceptance

Q202 A. Captures use the same circuit, camera pose, tier (Medium) and size, web beside Unity, as U1.5 did.

- **Must match:** road, kerbs, gate, barriers, obstacles, ramps, car size and position, route colours, readable text and controls.
- **May differ, if listed:** vegetation detail, shadow softness, sand and snow grain, water shading.
- **Owner accepts** each circuit from the captures and on the phone. No pixel-difference threshold.

### Performance budgets

Q201 A: the [Q157 limits](unity-u2-delivery.md#u21-g-gate) become U3 regression budgets at Medium. Effective FPS at least 59, p95 at most 18 ms, p99 at most 20 ms, footprint at most
400 MiB, nominal thermal state, no memory warning, cold launch at most 3 s. App size is recorded for each IPA with no limit.

### iPhone sessions

One hosted build per session. Install promptly: GitHub keeps the file for one day. Exports stay with the owner; the next Unity turn records the checker output and SHA-256 values.

| Session | Checks | Measured |
| --- | --- | --- |
| A · U3.1.6 | Both UI variants with VoiceOver on and off; two pads at once; one real race | Frame times, touch-to-ink proxy |
| B · U3.2.10 | Full Newport path in both orientations; call or app switch during a race; sound; feel compared with the web game | 3 minutes of racing; three cold launches |
| C · U3.3.6 | Each mode once; three or four people on one phone; close and resume a tournament; one race on Fleet and on LAX | 3 minutes each on Fleet and LAX |
| D · U3.4.7 | One race on each of the ten circuits, with its shortcut or jump | Frame times per circuit; footprint over the tour |
| E · U3.6.4 | Parity checklist, VoiceOver, Collection and Challenges | 12-minute run on the slowest circuit of session D; three cold launches; Corpus, 80 of 80 |

Touch latency has no numeric limit. The owner compares the feel with the web game; a camera measurement is made only if it feels slower (U1.8 F5).

## Sequence and economy

**Turn groups.** One claim, one push, one full check run each: U3.1.2 with U3.1.3; U3.2.1 with U3.2.2; U3.3.1 with U3.3.2. A failed sub-task stops the group. All other tasks are one turn. In total about
**31 agent turns, 5 hosted builds, 5 owner sessions and 3 review points**.

1. U3.1.1 → U3.1.2 + .3 → U3.1.4 → U3.1.5 → **session A**
2. U3.2.1 + .2 → U3.2.3 → U3.2.4 → U3.2.5 → U3.2.6 → U3.2.7 → review → U3.2.9 → **session B**
3. U3.3.1 + .2 → U3.3.3 → U3.4.1 → U3.3.4 → U3.3.5 → **session C**
4. U3.4.2 → U3.4.3 → U3.4.4 → review → U3.4.6 → **session D**
5. U3.5.1 → U3.5.2 → U3.6.1 → review → U3.6.3 → **session E** → U3.6.5

- **Fewer deployments:** pushes limited to `unity/Assets/**`, `dotnet/**` and `docs/**` do not deploy Pages. Most work that does deploy is gathered in U3.1.1, U3.1.2 (workflow file) and U3.1.4.
- **Hosted builds** only for a session. A failed relay transfer is rerun, not rebuilt (OI-16).
- **A session defect** joins the next Unity turn unless it blocks the milestone.
- **Audits:** a deep audit falls due 15 days after the previous one and takes a free turn between tasks. It may replace the matching **.a** review.

## Risks

| Risk | Effect | Answer |
| --- | --- | --- |
| U2.1-G fails or the audit changes the core | U3 waits or its base changes | No U3 code before acceptance; `Core` closed in U3 |
| UI framework lacks VoiceOver or good multitouch | Late rebuild of all screens | Session A decides before any real screen; Q203 A sets the minimum |
| Baker cannot reproduce late props, canvas textures or motion | Venue work grows several times | Newport pilot with a stop rule in U3.1.4 |
| Fleet, LAX or terrain circuits exceed budgets | Look or scope must change | U3.4.1 first, early reading in session C; Low tier exists; any other cut returns to the owner |
| Post effects cost frame time | Medium misses 60 fps | Added per tier and measured in session B. U1.5 and U2 were measured without them, so U3.2.4 also proposes the ADR-0012 amendment |
| Memory grows across ten circuits | iOS closes the app | Release test in U3.4.4; Addressables stay deferred until measured need |
| Two agents share one Unity project | Scene and settings conflicts | Folder ownership, one writer, a single boot scene, prefabs built in code or by bake |
| Unexplained iPhone readings from U2 (300 ms stall, slow replay after export) | Seen again in play | In the audit scope; warm-up in U3.2.7 and slow-frame records in every export |
| Web game changes during U3 | Parity target moves | Web fixes only for defects; each rule change re-records U3.1.1 vectors |

**Open issues:** OI-15 and OI-16 can delay a hosted build and keep their recorded responses. OI-8 and OI-12 to OI-14 concern the web client or server and do not affect U3.

**Effect on later packages:** NET-03.2 needs the interactive session (U3.1.3) and its two-iPhone test benefits from U3.2. NET-03.1 does not depend on U3. U5 receives the iPad check, save transfer,
IOS-02, audio rights, hardware keyboard and pointer support (Q204 A) and any VoiceOver work beyond the Q203 A minimum.

## Proposed amendment from the audit (AUD-01.1.1.3 and AUD-01.1.5)

**Not in force until the owner answers [Q216 and Q218](../PROGRESS.md#open-owner-questions-q215q220).** Written 2026-12-23 from findings F3 and F7 of the [audit](../../reviews/2026-12-22-codex-audit-01-1.md#findings). The approved text above is unchanged; after the
answers the PM moves the accepted parts into it. Milestones, order, budgets, builds and iPhone sessions stay the same.

### Memory allocation while racing (F3, Q216)

U3.2.7 requires no allocation per frame while racing. The race step in `Core/Simulation/LocalRace.cs` creates 14 scratch arrays on every tick, plus lists and text keys, and `Core/**` outside `Core/Host/**` is
closed in U3. So U3.2.7 cannot pass as written.

| Part | Proposed text (Q216 A) |
| --- | --- |
| Rule | After one warm-up race, the racing loop makes **no managed allocation per frame**: input, race step, CPU drivers, events, camera, HUD, effects and sound. |
| Not counted | Line compiling and CPU planning before the race, menus and results, and diagnostics or export when they are on. Each is named in the measurement. |
| U3.2.7 acceptance | "no allocation per frame while racing" becomes "0 bytes of managed allocation per racing frame after warm-up, measured with the Unity Profiler, with diagnostics identified". |
| Dependency | U3.1.3 also waits for AUD-01.1.6. |

**If Q216 is B:** the rule covers the presentation only. U3.2.7 measures the simulation separately, and the PM proposes a budget from that figure. `Core` stays unchanged and AUD-01.1.6 is dropped. F3 closes when the owner accepts that budget.

### Core turn (AUD-01.1.6 and AUD-01.1.2)

Netcode · Claude Code Opus High · one turn, one commit per task. **After the owner accepts U2.1-G and before U3.1.3.** Not earlier: an app change before the gate would need a new gate build. Not part of U3's own
file ownership; `Core/**` stays closed to the U3 roles.

| ID | Work and files | Exit gate |
| --- | --- | --- |
| AUD-01.1.6 (F3) | Measure first, by source: contact scratch arrays, lists, pair keys, events, CPU drivers, host. Then reuse buffers that belong to one race. `DrainEvents()` keeps working for the race host and the NET-03.1 room. `Core/Simulation/**`, `Core/Host/**`, other `Core/**` files only if the measurement names them; `dotnet/RoadsterRace.Core.Tests/**`, `dotnet/RoadsterRace.Divergence/**` for the probe. | Same-PC figures before and after, by the audit's method (before: 6,646,024 B easy, 6,833,104 B normal, 6,779,608 B hard per warmed Tahoe race); 0 B per warmed tick, or the remaining source is returned to the owner with its size. A Unity Profiler capture of a warmed four-car Tahoe race in the Editor shows the same for the race step, with warm-up and diagnostics identified. All 80 races match on x64, arm64 and in the Editor; contact, grid and checkpoint tests pass; two races run at once give the same hashes as alone |
| AUD-01.1.2 (F4) | Label the raw `Snapshot()` and `Restore()` as the version 1 comparison data, not a resumable state: they leave out the CPU drivers' pace. Solo races continue only through `CompactCheckpoint`. Correct the same claim in the [NET-02.3.3 report](../../benchmarks/2026-12-22-net-02-3-3-determinism.md#decision-ordinary-floats). `Core/Simulation/LocalRace.cs` (comments), `dotnet/RoadsterRace.Core.Tests/**`, that report. | A test restores the three Tahoe Solo races at tick 201 through the compact checkpoint and gets the recorded hash at tick 202: easy `d3a56643ab30ea5b`, normal `41b34137dfcbb8a2`, hard `75cde3db234d8d3d`. State hash version 1 is unchanged |

AUD-01.1.2 does not reopen the ordinary-floats decision (Q189 A): the audit confirms that every recorded race matches tick by tick. No planned task restores a Solo race before this turn; until then
[OI-18](../../OPEN_ISSUES.md) holds the warning. If Q216 is B, AUD-01.1.2 is a small turn of its own. Checks: `dotnet test`, the 80-race corpus on both CI architectures and in the Editor, EditMode and PlayMode,
`git diff --check`; no `pnpm` checks, because only `unity/Assets/**`, `dotnet/**` and documentation change (as in Q200 A).

### File ownership and review fixes (F7, Q218)

These files exist or are needed, but the [ownership table](#file-ownership-q200-a) does not name them:

| Files | Proposed owner | Why |
| --- | --- | --- |
| `Runtime/BootstrapInfo.cs`, `Runtime/RoadsterRace.Runtime.asmdef` (reference to `Game`), `Scenes/**`, `Runtime/Determinism/**`, `Runtime/Plugins/**` | Unity | U3.1.2 splits the root component and must reference the new assembly |
| Assembly definitions in `Tests/**`, `Editor/**` and `Core/` | Unity | Test discovery for `Game`; `Core`'s own definition changes only if U3.1.2 needs it |
| `dotnet/RoadsterRace.slnx` | Unity, U3.1.2 only | Registers the new projects. This replaces the broad `dotnet/**` in that row |
| `Runtime/Newport/**` | Graphics for `Course.cs`, `IslandGeometry.cs`, `SceneMeshes.cs`, `SurfaceFit.cs`, `InkLine.cs`, `MobileRendering.cs`, `VehicleView.cs`; Unity for `Controls.cs`, `CourseView.cs`, `ReplayAudio.cs`, `ReplayHud.cs` | U1 code that moves into the new folders; U3.6.3 removes what is left |
| `Art/Resources/Newport/**` | Graphics, except the three sound files (Unity) | Venue and car data |
| `Art/Resources/Race/**`, `Art/Resources/Corpus/**` | Unity | Race and corpus data for diagnostics |
| `unity/Packages/**`, `unity/ProjectSettings/**` | Unity; Graphics asks for quality or render settings in its handoff | One owner for project-wide settings |
| `.meta` files | The owner of the file or folder beside them | They always change together |

**Review fixes.** Before U3.2.9, U3.4.6 and U3.6.3, each role fixes the accepted findings in its own files, in its own turn. Then the Unity role integrates, re-verifies and builds the IPA. A role without accepted
findings takes no turn. The PM gives these turns subtask IDs when the review is filed.

**Added to the U3.1.2 acceptance:** a clean import and build with the new reference, and a change in `Game/` alone starts the Linux tests **and those tests are discovered**. **Exit gate of AUD-01.1.5:** every file in
`unity/` and `dotnet/` that U3 touches has exactly one owner, and one sample UI finding plus one sample Graphics finding can be assigned without crossing the table.

## Owner decisions

**Answered 2026-12-22: all A** (owner: "recommended for all"). The questions are kept as asked.

| ID | Question | A (recommended) | B |
| --- | --- | --- | --- |
| Q199 | Approve the plan, its order and its economy? | Yes: six milestones, 5 hosted builds, 5 iPhone sessions, 3 review points | Change the order or combine sessions |
| Q200 | May UX/UI, Graphics and Developer edit the folders in [File ownership](#file-ownership-q200-a), with its named exceptions, and may turns that touch only `unity/Assets/**` or `dotnet/**` skip the `pnpm` checks? | Yes; the PM updates the role files and tool routing after approval | Unity role makes every edit from the others' specifications; more turns |
| Q201 | Which performance limits apply in U3? | The Q157 limits as regression budgets, 12 minutes only in session E | Record figures without limits until E |
| Q202 | How is visual parity accepted? | Side-by-side captures per circuit with a list of accepted differences | Stricter match, including vegetation and shadows; much more Graphics work |
| Q203 | If full VoiceOver support proves impractical, what is the minimum? | All menus, setup, pause and results, plus labelled Thrust, Hop and Example line. Drawing by finger stays visual | Full web equivalence, even if it delays U3 |
| Q204 | Hardware keyboard and pointer support (PAR-064, wheel in PAR-065)? | Move to U5 with the physical iPad check | Include in U3.6.1 |

**Defaults that need no answer:** the Sound switch is not remembered (PAR-052); no web save transfer before U5 (Q34 A); no new packages beyond what ADR-0013 needs; the Unity version stays pinned.

## After approval

The answers are recorded, and the role files and [tool routing](../../ai/tool-routing.md) follow Q200 A. The PM queues U3.1.1 to U3.1.6 once the gate is accepted in U2.1-G.3. Later milestones enter the
[Next queue](../PROGRESS.md#next-queue) one at a time.
