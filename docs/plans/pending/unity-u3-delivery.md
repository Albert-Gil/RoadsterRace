# U3 · Native presentation delivery plan

Status: **approved by the owner 2026-12-22 (Q199–Q204, all A).** Written in U3.0 (Q192 A). **No U3 implementation task may start until the owner accepts the gameplay
gate [U2.1-G](unity-u2-delivery.md#u21-g-gate) (recorded in U2.1-G.3).** **Accepted 2026-12-23 ([Q227 A](../../benchmarks/2026-12-23-u2-1-g-gate.md#owner-decision-q227)): this condition is met.** **Amended 2026-12-23 after the audit (Q216 A, Q218 A):** see the [amendment](#amendment-from-the-audit-aud-01113-and-aud-0115); the text below includes it. **Owner-approved acceleration amendment 2026-12-23 (U3.0.2, Q228):** [temporary schedule and effort window](#acceleration-window-through-2027-01-04-q228); the existing quality gates are unchanged. **U3.1 queued 2026-12-23 (Q229 A); U3.1.1 completed 2026-12-23.** [Q233 / U3.0.3](#acceleration-window-through-2027-01-04-q228) temporarily changes agent routing to Claude implementation and Codex reviews only through 4 January; all gates and task IDs remain.
Parent: [native Unity migration](native-unity-migration.md#migration-packages-and-gates), package U3. Scope source:
[parity matrix](../../unity/PARITY_MATRIX.md). Baseline: [ADR-0012](../../adr/0012-unity-ios-baseline.md). Evidence will go to `unity-u3-evidence.md`.

## Goal and limits

Turn the Unity feasibility app into the complete offline game, with the same rules, features and behaviour as the web client.

- **Order (Q196 A):** one complete Solo Race on Newport Island first, then the other modes, then the other nine circuits.
- **Device (Q197 A):** the iPhone 16 Pro Max decides U3. iPad layouts are checked in the Editor; the physical iPad check is U5.
- **Same game, better look (Q242 A, Q243, 2026-12-23; replaces "parity only").** Rules, features, flows and results match the web. The look does not have to: it should be polished and professional, with
  the web as a reference. GFX-01.1 (the sea) and the redesign of Home, race setup and results (UX-14.1 to 14.3, layouts approved 2026-12-24) are now part of U3. New scenery models (the rest of GFX-01), UX-14.4 and every other "after U6" matrix row stay out.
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

Widened by Q218 A (2026-12-23), so that every file U3 touches has one owner.

| Role | Owns in U3 |
| --- | --- |
| Unity | `Runtime/App/**`, `Runtime/Audio/**`, `Runtime/Camera/**`, `Runtime/Diagnostics/**`, `Runtime/Determinism/**`, `Runtime/Plugins/**`, `Runtime/BootstrapInfo.cs`, `Scenes/**`, `Game/**`, `Core/Host/**`, `Editor/**`, all assembly definitions (`.asmdef`), `Art/Resources/Race/**`, `Art/Resources/Corpus/**`, `unity/Packages/**`, `unity/ProjectSettings/**`, `unity/Tools/**` except the baker and the visual-comparison helper (Q228), `dotnet/RoadsterRace.Game*/**`. In `Runtime/Newport/`: `Controls.cs`, `CourseView.cs`, `ReplayAudio.cs`, `ReplayHud.cs`. In `Art/Resources/Newport/`: the three `.mp3` files |
| UX/UI | `Runtime/UI/**`, `Art/UI/**` |
| Graphics | `Runtime/Venues/**`, `Runtime/Vehicles/**`, `Runtime/Effects/**`, `Art/Venues/**`, `Settings/**`, `unity/Tools/venue-bake.mjs`, `unity/Tools/visual-compare.mjs` and `unity/Tools/visual-compare/**` (U3.1.4.1, Q228), the rest of `Runtime/Newport/**` and the rest of `Art/Resources/Newport/**` |
| Developer | `tools/native-vectors.ts`, `fixtures/native/**`, matching `tests/unit` |

- A `.meta` file belongs to the owner of the file or folder beside it.
- Everything else in `unity/**` stays with the Unity role. The other `dotnet/**` projects and shared files stay with Netcode and are closed in U3.
- Graphics asks for quality or render settings in `unity/ProjectSettings/**` through its handoff.
- `Core`'s own assembly definition changes only if U3.1.2 needs it.

**Named exceptions for the Unity role:** `Runtime/UI/Spike/**` and `docs/adr/0013-*` in U3.1.5, `.github/workflows/dotnet-core.yml` and `dotnet/RoadsterRace.slnx` in U3.1.2 and `Runtime/UI/Setup/**` in U3.4.4.
**Named exceptions for UX/UI, in the U3.2.5 + U3.2.6 turn only (Q239 A), only to remove the framework test, attach the new screens to the phases and record session A:** `Runtime/BootstrapInfo.cs`, `Runtime/App/TestScene.cs`, `Runtime/Newport/Controls.cs`, `Runtime/Newport/ReplayHud.cs`, `Runtime/RoadsterRace.Runtime.asmdef`, the PlayMode tests' `.asmdef`, matching tests in `Tests/**`, `unity/README.md`, `docs/adr/0013-*` and `unity-u3-evidence.md`. The full path, camera, sound and saves are connected in U3.2.7. U3.2.4 may change some of these files, so check the list again before starting.
**Named exceptions for the Unity role, in the U3.2.7 turn only (Q262 A), only to connect camera, saves, sound, graphics step, warm-up, standings and paint, without a change of layout or look:** `Runtime/UI/` `UiHost.cs`, `Page.cs`, `RaceCircuit.cs` and `RacePage.cs`, and `Runtime/Newport/VehicleView.cs`.
**Named exceptions for the fixes of U3.2.8.b only (Q264 A, 2026-12-27):** UX/UI in its turn .1 to .5: `Tests/PlayMode/` `RacePlayTests.cs`, `UiPlay.cs`, `SoloRacePlayTests.cs` and `MenuPlayTests.cs`. Unity in its turn .6 to .12: `Rehearse` in `Runtime/UI/UiHost.cs`, only to remove the text allocations of B4, without a change of layout or look.
**Named exceptions for the follow-ups only (Q269 A, 2026-12-27):** UX/UI for U3.2.8.b.13: `Tests/PlayMode/SoloRacePlayTests.cs` and `UiPlay.cs`. For U3.2.8.b.14: `Tests/EditMode/CarLookTests.cs`, by Unity since Q274 A (Graphics before).
**Named exception for the Unity role, in U3.3.14 only (Q284 A, 2026-12-29):** the call in `Runtime/UI/UiHost.cs` that hands the drawn line to the scene. No change of layout or look.
**Named exception for the Unity role, in the turn of U3.3.7 only (Q292, 2026-12-29):** connections in `Runtime/UI/UiHost.cs` for the shared camera, the tutorial's freeze and the closed lap. No change of layout or look.
**Named exceptions for the Unity role, in the turn of U3.3.5 only (Q301 A, 2026-12-30):** `Runtime/UI/` `Look.cs`, `SetupPage.cs`, `RacesPage.cs` and `UiHost.cs`, only for the simple choice of Newport, San Diego Fleet and LAX. No other change of layout or look.
**Named exception for Graphics, in the U3.3.19 turn only (Q293, 2026-12-29):** one test about picture sizes in `Tests/EditMode/VenueTests.cs`.
**Named exceptions for UX/UI, in the turn of U3.3.4 only (Q297 A, 2026-12-29; Q298, 2026-12-30):** `Tests/PlayMode/` `MenuPlayTests.cs`, `RacePlayTests.cs`, `SoloRacePlayTests.cs`, `ModePlayTests.cs`, `UiPlay.cs` and (Q298) `RaceFrameAllocationPlayTests.cs`, and one line in `docs/HOP.md`.
**Named exceptions for Graphics, in the U3.2.4 turn only (Q236 A), only to connect the new visuals:** `Runtime/App/RaceView.cs`, `Runtime/App/TestScene.cs`, `Runtime/Newport/CourseView.cs` (sky), `Runtime/RoadsterRace.Runtime.asmdef` if post effects need it, and matching tests in `Tests/**`.
The rest of `Core/**` is closed in U3. A fault found there returns to Netcode with its fixture ID.

## Milestones

| Milestone | Result you can check | Needs | iPhone session |
| --- | --- | --- | --- |
| [U3.1 Foundations](#u31--foundations) | Tap Thrust and Hop in a real race; UI framework chosen on device evidence | U2.1-G accepted | A |
| [U3.2 Newport Solo Race](#u32--complete-solo-race-on-newport-island) | Home to results and back, with sound and final controls | U3.1; U3.2.1 to U3.2.4 may start before session A (Q232 A) | B |
| [U3.3 Other modes](#u33--other-modes-on-newport-island) | Time Trial, Multiplayer, Tutorial and tournaments | U3.2; its iPhone build also needs U3.4.1 | C |
| [U3.4 All circuits](#u34--the-other-nine-circuits) | Ten circuits playable | U3.2; U3.4.4 also needs session C | D |
| [U3.5 Collection features](#u35--features-that-need-several-circuits) | Cups, Challenges, Collection | U3.3, U3.4 | With E |
| [U3.6 Closure](#u36--closure) | Every U3 parity row checked; owner decision | U3.5 | E |

### U3.1 · Foundations

| ID | Pri · size | Role · baseline agent (Q233 overrides through 4 Jan) | Work and files | Acceptance | Closes PAR | Blocked by |
| --- | --- | --- | --- | --- | --- | --- |
| U3.1.1 | P0 · M | Developer · Sol-H | **Implemented and verified 2026-12-23 by Claude Developer (`af5e17c`; [evidence](../../../fixtures/native/README.md)).** Record vectors from the TypeScript for all missing offline logic in one turn: drawing session, sectors, partial line, ramp warnings, lap recorder, progression, challenges, tournament resume, tutorial prompts, race-camera maths and save parsing. `tools/native-vectors.ts`, `fixtures/native/**`, `tests/unit`. | Two runs give identical files; every listed module has normal, edge and rejected cases; values that feed the compiler use the Q146 math twin; existing fixtures unchanged | – | Gate |
| U3.1.2 | P0 · M | Unity · Opus-H | **Implemented and verified 2026-12-23 (`a26cbf1`; [evidence](unity-u3-evidence.md#u312-app-shell-and-phase-machine)).** App shell: split `BootstrapInfo` into a composition root and an explicit phase machine for the 18 offline game phases plus diagnostics and error. Create the `Game` assembly with its .NET project and add `Game/**` and `fixtures/native/**` to the .NET workflow, which today watches only `Core`. Give each test project its own report file there: all of them write `core.trx`, so the uploaded report holds only one. In the same turn, correct `unity/README.md`, which still says that no iPhone has run the gate build (accepted, Q227 A). `Runtime/App/**`, `Runtime/BootstrapInfo.cs`, assembly definitions, `Game/**`, `dotnet/RoadsterRace.Game*/**`, `dotnet/RoadsterRace.slnx`, `.github/workflows/dotnet-core.yml`. | A test covers every allowed transition and rejects the others; existing Unity tests pass; Tahoe Live and Corpus still run; clean import and build with the new `Game` reference; a change in `Game/` alone starts the Linux tests and those tests are discovered; the uploaded report holds the results of every test project | – | Gate |
| U3.1.3 | P0 · M | Unity · Opus-H | **Implemented and verified 2026-12-23 (`b5ac6b2`, `a34a1e4`; [evidence](unity-u3-evidence.md#u313-interactive-race-session)).** Interactive race session: presses from any source, pause and resume, restart with the same lines, natural finish, event stream, compile and planning off the main thread. `Core/Host/**`, `Runtime/App/**`. | The 34 `solo-u2` races, fed through the human-press path, give the recorded hash at every compared tick; pausing at three points in a race changes no hash; no main-thread step over 16.7 ms from compiling or planning in the Editor | 080, 081, 083 | U3.1.2, [AUD-01.1.6](#core-turn-aud-0116-and-aud-0112) |
| U3.1.4 | P0 · L | Graphics · Astra-H | **Implemented and verified 2026-12-23 (`8717421`, `f515eaa`, `c83db01`; [evidence](unity-u3-evidence.md#u314-general-venue-baker)); it reads the running web game in a browser instead of Node.** General venue baker, piloted on Newport: run `buildScenery` in Node for a circuit ID and write meshes, colours, textures and a list of moving parts. Handle props that load late and canvas-drawn textures. `unity/Tools/venue-bake.mjs`, `Runtime/Venues/**`, `Art/Venues/**`. | `--check` reproduces every file; mesh names and triangle counts match the web scene, with each exclusion listed; Newport no longer needs hand-composed scenery; shared migration paths are reusable by the other circuits, with exclusions explicitly recorded. **If two of the listed gaps cannot be solved, stop and return to the PM** | – | Gate |
| U3.1.4.1 | P0 · S | Graphics · Astra-H | **Implemented and verified 2026-12-23 (`4691402`; [evidence](unity-u3-evidence.md#u3141-web-and-unity-side-by-side)).** In the U3.1.4 turn, automate repeatable web/Unity side-by-side capture and assembly using the existing capture/test facilities: a manifest records circuit, camera pose, dimensions, Medium tier and drawing/racing phase; use `unity/Tools/visual-compare.mjs`, `unity/Tools/visual-compare/**` and existing Graphics-owned files. No shipped web changes, new packages or extra hosted IPA. **Checked 2026-12-23:** `unity/Tools/capture-u15.mjs` already sets circuit, Medium tier and camera pose for web captures, with its own Vite server and no file watching. The repository has no Unity capture script; U1.5 used the installed `com.unity.pipeline` package, so try that from `visual-compare.mjs` first. A held camera pose while racing is not proven yet; prove it in U3.2. | Two Newport runs of available scenes produce comparable capture pairs and matching metadata (repeat for drawing and racing phases when those screens exist in U3.2); missing/mismatched captures fail explicitly; screenshots and exclusions are available for the owner, with artefacts under ignored `artifacts/`. If existing capture facilities require another role's code change, stop and return to PM for a scoped task. No pixel-difference threshold or automatic acceptance; Q202 still applies. | – | U3.1.4 |
| U3.1.5 | P0 · M | Unity · Opus-H | **Implemented and verified 2026-12-23 (`bfdac1f`, `2ad242b`, `08e31bc`; [evidence](unity-u3-evidence.md#u315-ui-framework-test)); automated only, the iPhone follows in U3.1.6.** UI framework spike and hosted IPA A: the same two screens (a scrolling setup list and the race pads) in UI Toolkit and uGUI. Check current Unity 6000.3 documentation for VoiceOver, safe areas, Dynamic Type and text entry. Record the choice in ADR-0013. `Runtime/UI/Spike/**` (deleted in U3.2.5), `docs/adr/0013-*`. | One IPA with both variants, exported frame data and written owner steps | – | U3.1.3 |
| U3.1.6 | P0 | **Owner** | **Done 2026-12-25, closed conditionally (Q261; [evidence](unity-u3-evidence.md#u316-iphone-session-a)).** [Session A](#iphone-sessions). | ADR-0013 accepted; pads hold two independent touches; a real race ends normally | – | U3.1.5 |

### U3.2 · Complete Solo Race on Newport Island

**"Complete" means** this path works without diagnostics screens: Home → setup (Easy, Normal, Hard; laps; name; paint) → drawing, whole circuit and by sector → preview with
warnings → ready → countdown → race with Thrust, Hop, contact and recovery → pause → results → same lines, new lines or Home. Preferences survive a restart of the app. Modes and circuits
not yet built are not shown.

| ID | Pri · size | Role · baseline agent (Q233 overrides through 4 Jan) | Work and files | Acceptance | Closes PAR | Blocked by |
| --- | --- | --- | --- | --- | --- | --- |
| U3.2.1 | P0 · L | Unity · Opus-H | **Implemented and verified 2026-12-23 (`1a92f9b`; [evidence](unity-u3-evidence.md#u321-drawing-a-lap)); automated only.** Drawing logic: session, sectors, retry, partial line, Example line, ramp warnings, lift and lost-contact handling, corrected backward-lap message (Q58 A). `Game/Drawing/**`. | All U3.1.1 drawing vectors match, bit for bit where the result feeds the compiler, except the backward-lap message in the cases marked `PAR-071` ([notes](#porting-notes-for-u321-and-u322)); every U0.4 drawing gives the recorded accept or reject and message, except PAR-071 | 060, 061, 071 | U3.1.1, U3.1.3 |
| U3.2.2 | P0 · M | Unity · Opus-H | **Implemented and verified 2026-12-23 (`a23da98`; [evidence](unity-u3-evidence.md#u322-camera-and-framing)); automated only.** Camera and framing: whole-course fit for any circuit and safe area; race camera with pinch, buttons, reset and shared framing; orientation change cancels a stroke. `Game/Camera/**`, `Runtime/Camera/**`. | Camera vectors within 1e-9; road, gate and jump bounds inside the safe rectangle in both orientations on every iPhone class in the Device Simulator, with the 20 px phone margin | 066 | U3.1.1, U3.1.3 |
| U3.2.3 | P1 · M | Unity · Son-H | **Implemented and verified 2026-12-23 (`59c9840`, `4f00454`; [evidence](unity-u3-evidence.md#u323-sound-and-preferences)); automated only. The mix is in code, because Unity cannot create a mixer from a script.** Audio and preferences: mixer, Newport cues and ambience, music, volume switch; stored names, paints, laps, view, camera and graphics tier; session-only sound and difficulty; Auto tier that only steps down. `Runtime/Audio/**`, `Game/Saves/**`. | Each race event plays its web cue once; damaged or old files fall back as in the schema vectors; preferences survive a cold start | 052, 054, 099 | U3.1.1, U3.1.2 |
| U3.2.4 | P1 · L | Graphics · Astra-M | **Implemented and verified 2026-12-24 with GFX-01.1 ([evidence and commits](unity-u3-evidence.md#u324-and-gfx-011-newports-look-and-the-sea)); automated only. The owner accepts the look for now (Q260).** Car and look, in three commits (**.1** car and route lines, **.2** effects, **.3** light, shadows and tiers), then the sea (**GFX-01.1**). Newport sets the look for all circuits (Q242 A). [Scope, files and full gate](#u324-in-detail) (Q236 A). `Runtime/Vehicles/**`, `Runtime/Effects/**`, `Runtime/Venues/**`, `Runtime/Newport/**` except the Unity files, `Art/Venues/**`, `Settings/**`, the baker and the capture tool. | Pictures beside the web per [visual acceptance](#visual-acceptance); car and barriers match collision footprints; effects are pooled with no allocation per frame; the rest of the [full gate](#u324-in-detail) | 090, 091, 094, 120 | U3.1.4 |
| U3.2.5 | P0 · M | UX/UI · Astra-M | **Implemented 2026-12-26 (`ab553728`; [evidence](unity-u3-evidence.md#u325-and-u326-the-screens-of-solo-race)); automated only.** Shared UI kit (fonts, colours, buttons, panels, 44 px targets, 16 px form text) and menu screens: Home with rotating art, Solo setup, Settings, Touch test, error. `Runtime/UI/**`, `Art/UI/**`. | Home and Solo setup follow the layouts the owner approved ([UX-14.1 and 14.2](game-mode-consolidation.md#ux-14--screen-redesigns-owner-2026-12-12), Q245 to Q247, Q251), including the garage (first version) and typing a name, with the new logo, app icon and font named there and their entries in `ASSET_RIGHTS.md`; the other screens keep the web's steps, copy and control positions in the new style; both orientations; every control has a spoken label; no control outside the safe area | 021, 036, 037, 038, 068 | U3.1.6, U3.2.3, UX-14.1, UX-14.2 |
| U3.2.6 | P0 · L | UX/UI · Astra-M | **Implemented 2026-12-26 (`3286b263`; [evidence](unity-u3-evidence.md#u325-and-u326-the-screens-of-solo-race)); automated only. PAR-053 and PAR-065 have their settings, but the camera follows in U3.2.7.** Race screens: planning rail, preview with hazard and ramp notes, ready, countdown, HUD, per-corner pads, pause and results. `Runtime/UI/**`. | As U3.2.5, with results after the approved UX-14.3 layout and the stage screen of [UX-14.8](game-mode-consolidation.md#ux-148-the-stages-of-a-race) (approved, Q253); pads are 73.6 and 66 px with one owner per touch; two pads and a cancelled touch behave as in the input tests; no coaching text, except the stage screen (Q252) | 025, 027, 028, 029, 030, 053, 062, 065, 100 | U3.2.1, U3.2.2, U3.2.5, UX-14.3 |
| U3.2.7 | P0 · M | Unity · Opus-H | **Implemented 2026-12-26 (`d442840f`, `53cd7bc0`; [evidence](unity-u3-evidence.md#u327-solo-race-connected)); automated only. The 0-byte gate, reopened by review findings B3 and B4, is met again in the Editor since 2026-12-27: [.2 and .6](#review-fixes-u328b1-to-12).** Integration: full path, automatic pause on interruption and rotation, warm-up before the first race for the known launch stall of about 0.3 s, scene and memory release. `Runtime/App/**`. [Findings to settle here](#carried-into-u327). | One PlayMode test completes the full path in each difficulty and all three result actions; race hash equals a headless run of the same lines and presses; **0 bytes of managed allocation per racing frame after warm-up** ([rule](#memory-allocation-while-racing-f3-q216-a)), measured with the Unity Profiler, with diagnostics identified | 001, 032 | U3.2.3, U3.2.4, U3.2.6 |
| U3.2.8 | P0 · M | Reviewer · **.a** Astra-H · **.b** Opus-H | Review U3.1 and U3.2, split by scope (Q241 A), because Claude Code wrote all of it so far (Q233). **.a, early: rules, game logic and app core. Done 2026-12-24 ([report](../../reviews/2026-12-24-codex-u3-2-8-a.md)): changes requested, [fixes](#review-fixes-u328a1-to-4).** The [Core turn](#core-turn-aud-0116-and-aud-0112) (`6419e0d`, `3c93bb8`, `aef37e7`), U3.1.1 (`af5e17c`), U3.1.2 and .3 (`a26cbf1`, `b5ac6b2`, `a34a1e4`, `5384b86`) and U3.2.1 to .3 (`1a92f9b`, `a23da98`, `59c9840`, `4f00454`). **.b: graphics, screens and integration. Done 2026-12-26 ([report](../../reviews/2026-12-26-codex-u3-2-8-b.md)): hold U3.2.9; [fixes](#review-fixes-u328b1-to-12).** U3.1.4, U3.1.5 and U3.2.4 to U3.2.7, and a recheck of the fixes U3.2.8.a.1 to .4. Codex reviews both through 4 January; commits written by Codex are reviewed by Claude Code. | Reports in `docs/reviews/`; P0 and P1 findings answered before U3.2.9 | – | .a: – · .b: U3.2.7 |
| U3.2.8.a.1 to .4 | P0 · M | Unity · Opus-H | **Done 2026-12-25 (`5b513df0`, `588aa410`, `9029e17d`, `9c1e159c`; [evidence](unity-u3-evidence.md#u328a1-to-4-fixes-from-the-early-review)).** [Answer and fix the four findings](#review-fixes-u328a1-to-4) of the early review, before the screens (Q254 A). `Game/Camera/**`, `Game/Saves/**`, `Tests/**`, `dotnet/RoadsterRace.Game.Tests/**`. | [Exit gate](#review-fixes-u328a1-to-4) | – | – |
| U3.2.8.b.1 to .5 | P0 · M | UX/UI · Opus-H | **Done 2026-12-27 (`a18b52a3` to `af8e9087`; [evidence](unity-u3-evidence.md#u328b1-to-5-fixes-of-the-screens)); Editor only.** [Fix](#review-fixes-u328b1-to-12) B2, B3 + B9, B7, B5 and the page of B10. | [Exit gates](#review-fixes-u328b1-to-12) | 038 (page) | – |
| U3.2.8.b.6 to .12 | P0 · M | Unity · Opus-XH | **Done 2026-12-27 (`934f0e12` to `247a7531`; [evidence](unity-u3-evidence.md#u328b6-to-12-fixes-by-unity)); Editor only. OI-25 was investigated and stays open.** [Fix](#review-fixes-u328b1-to-12) B4, B1, B6, C1, B8 and the way out of B10; investigate OI-25. | [Exit gates](#review-fixes-u328b1-to-12) | 038 | U3.2.8.b.1 to .5 |
| U3.2.8.b.13 | P1 · S | UX/UI · Opus-H | **Done 2026-12-27 (`f8e1cd8a`); Editor only.** [Results ignore touches for the first 0.5 s](#follow-ups-u328b13-and-14) (OI-26, Q267 A), before IPA B. | [Exit gate](#follow-ups-u328b13-and-14) | – | – |
| U3.2.8.b.14 | P2 · S | Unity · Opus-XH | [Explain the unreliable memory test of the car effects](#follow-ups-u328b13-and-14) (OI-24). **Done 2026-12-27 (`74d0629f`; [evidence](unity-u3-evidence.md#u328b15-and-14-both-memory-tests)); Editor only.** | [Exit gate](#follow-ups-u328b13-and-14) | – | – |
| U3.2.8.b.15 | P2 · S | Unity · Opus-XH | [Make the race allocation test reliable](#follow-ups-u328b13-and-14) (OI-27). **Done 2026-12-27 (`a0cf9cc1`; [evidence](unity-u3-evidence.md#u328b15-and-14-both-memory-tests)); Editor only.** | [Exit gate](#follow-ups-u328b13-and-14) | – | – |
| U3.2.9 | P0 · S | Unity · Opus-H | **Done 2026-12-27: IPA B is built from `4d1a7eb2`, `result: PASS` ([evidence](unity-u3-evidence.md#u329-iphone-build-b)).** After [U3.2.8.b.1 to .12](#review-fixes-u328b1-to-12) and [.13, .15 and .14](#follow-ups-u328b13-and-14): integrate, re-verify the fixes together, build a switch (**done** in `f2f8ad6e`) in the test app that compares Medium with and without 4× MSAA ([notes](unity-u3-evidence.md#for-the-tasks-that-build-on-the-new-look)), hosted IPA B, owner steps. | All twelve exit gates met or returned to the owner; full [automated gates](#automated-gates) with the 80-race corpus, the race allocation test also alone, both cases, 0 bytes (Q270 A), and the [rule for the known unreliable tests](#known-unreliable-tests-build-b-only-q268-a); IPA evidence `result: PASS` | – | U3.2.8.b.1 to .13, .15; .14 done or recorded as not found |
| U3.2.10 | P0 | **Owner** | **Done 2026-12-29: accepted (Q282; [record](unity-u3-evidence.md#verdict-of-the-owner-q282)).** [Session B](#iphone-sessions). | Owner accepts the slice or lists defects | – | U3.2.9 |

#### Carried into U3.2.7

**Settled 2026-12-26,** each with its result in the [evidence](unity-u3-evidence.md#u327-solo-race-connected). Two parts need an iPhone build: the MSAA switch (U3.2.9, session B) and the first iOS link of the Reduce Motion call (U3.2.9). The stalls of 190 to 311 ms did not come back and are not explained.

Findings of earlier turns that had no task (2026-12-23, [evidence](unity-u3-evidence.md#for-the-tasks-that-build-on-them)):

- Calculate the fixed view of Tahoe and Yosemite for both orientations while loading: 1.4 to 1.8 s in the Editor, not measured on an iPhone.
- Apply a step of the Auto graphics tier only outside a race.
- No `OnGUI` during a race: it makes 736 bytes per frame today. Both places are Unity files, `BootstrapInfo.cs` and `DiagnosticsOverlay.cs`.
- Decide on the web's automatic pause after a frame of more than 0.5 s, which is not ported (PAR-032), and record the choice.
- Three sounds exist twice, in `Art/Resources/Newport` and `Art/Audio`. Let the test scene use the second set, then delete the first.
- Connect the new visuals as `RaceView.cs` does, and let session B compare Medium with and without 4× MSAA ([U3.2.4 notes](unity-u3-evidence.md#for-the-tasks-that-build-on-the-new-look)).
- **Prepare the standings while loading.** Creating `RaceStandings` projects every route point of every car onto the circuit. Creating it and ranking once took 7 ms on Newport, 16 ms on LAX and 53 ms on Capitan Yosemite on the PC ([report](../../benchmarks/2026-12-25-net-03-1-5-load.md#server-time)). That creation is most of it is read in the code, not timed; an iPhone was not measured. Do it off the main thread, once per race, with no step over 16.7 ms when the race display opens. Check Capitan Yosemite too, because Newport hides the cost. `RaceStandings.Fill` then costs no memory per frame.
- **Correct a comment** above `TheCorrectionIsNoLargerThanNeeded` in `SharedCameraTests.cs`: the recorded races do need a wider view, in 72 frames.
- **If `CarLookTests.ABusyRaceAllocatesNothingPerFrame` fails again,** record it in [OI-24](../../OPEN_ISSUES.md); it bears on the 0-byte gate.
- **The player's car stays grey whatever paint is chosen** (iPhone session A, both frameworks; cause not verified). Find and fix it before session B, with a test that reads the paint on the car in a race started from setup.
- **From the screens ([U3.2.5 and U3.2.6](unity-u3-evidence.md#u325-and-u326-the-screens-of-solo-race), 2026-12-26):**
  - **Standings:** `UiHost.PrepareStandings` builds them on a background task beside the countdown. Replace it, so that they are ready when the race is.
  - **Warm-up:** open the race page once before the first race (19 to 22 ms the first time), and find the stalls of 190 to 311 ms in `StartAndRestartNeverHoldTheMainThreadOnAnyCircuit`, which also come without the screens.
  - **Camera:** `UiHost.Course` keeps the whole course. Connect `CourseCamera.Follow` and `Pinch` to `GameSettings.FollowCamera` and `ZoomFactor`.
  - **Paint:** `UiHost.Racers` has each driver's paint; `VehicleView` fixes it per seat today, which may be the grey car (assumed). No picture of the 3D car follows the choice until then.
  - **Saves and sound:** `BootstrapInfo` creates `GameSettings` without a folder; `UiHost.SetSound` only mutes the test scene's sound, so connect `GameSound`.
  - **App icon:** `Art/UI/AppIcon.png` is ready but not assigned, because that writes `ProjectSettings/`.
  - **iOS build:** `UiHost` asks UIKit for Reduce Motion through a C function. It compiles, but was never linked for iOS.
- **The test scene stays (Q240 A).** From U3.2.5 it is no longer the opening screen. It stays reachable in test builds for the exports, the corpus and `visual-compare`, which reads it by name. U3.6.3 deletes it.

#### Review fixes U3.2.8.a.1 to .4

**Done 2026-12-25** ([evidence](unity-u3-evidence.md#u328a1-to-4-fixes-from-the-early-review)). **Accepted exception (owner, 2026-12-25):** in one six-car race on Newport two cars are up to 5 points beyond the screen edge for at most 10 ticks; one phone cannot have six players.

One Unity turn (Q254 A, 2026-12-24), from the [early review](../../reviews/2026-12-24-codex-u3-2-8-a.md). It may run while session A is pending. Reproduce each finding, answer it in the response section of the review (accept, adapt or decline, with evidence), then fix the accepted ones, one commit each.

| ID | Finding | Exit gate |
| --- | --- | --- |
| U3.2.8.a.1 | F1 · P1. The shared race camera loses a car that is still racing for 1.6 s on Newport (`coastal-launch-2p-1l`, ticks 1176 to 1271) | Camera gate below |
| U3.2.8.a.2 | F2 · P1. Smoothing leaves a recovering car outside the view (`canyon-south-rim-2p-1l`, ticks 569 to 581; `snowy-tahoe-4p-1l`, ticks 715 to 726) | Camera gate below |
| U3.2.8.a.3 | F3 · P2. An interrupted save can leave a wrong zoom setting | A partly written first save is never read; a failed second save keeps the last good value; both have a test |
| U3.2.8.a.4 | F4 · P2. The sound tests run with two active listeners | One active listener is asserted; no duplicate-listener warnings, with the sound tests alone and in the full run |

- **Camera gate:** checked on every recorded race with two or more cars, all cars sharing the view, in both orientations, with the three races above as named tests. All racing cars stay in the usable area (inside the insets and control rails) whenever a view no wider than the whole course can hold them; any exception is listed by race and tick. The zoom does not pump (CAM-02.2) and no memory is allocated per frame.
- **Unchanged:** the fixed drawing view, race results, and the web reference vectors in `fixtures/native/`. The intended difference from the web's shared view is written down in the [evidence](unity-u3-evidence.md). The web keeps its formula ([OI-23](../../OPEN_ISSUES.md), Q255 A).
- **Checks:** all Unity EditMode and PlayMode tests and `dotnet test`. U3.2.8.b rechecks the fixes, so there is no separate second review round.
- **Files:** those of the row above, `unity-u3-evidence.md` and the response section of the review. Skills: `unity:using-unity`, `unity-cli`, `unity-pipeline`.

#### Review fixes U3.2.8.b.1 to .12

**Done 2026-12-27, checked in the Editor on Windows only** (evidence: [.1 to .5](unity-u3-evidence.md#u328b1-to-5-fixes-of-the-screens), [.6 to .12](unity-u3-evidence.md#u328b6-to-12-fixes-by-unity)). .11 ended as its gate allows: caught once, cause not proven, back to the PM ([OI-25](../../OPEN_ISSUES.md)). Two follow-ups are [.13 and .14](#follow-ups-u328b13-and-14).

**Allocated 2026-12-27** (Q218 A, Q263 A, Q264 A) from the [review of graphics, screens and integration](../../reviews/2026-12-26-codex-u3-2-8-b.md) and its [answers](../../reviews/2026-12-26-codex-u3-2-8-b.md#response-by-the-author), which hold cause, proposed correction and measurements for each finding. **All twelve come before U3.2.9.**
Two turns: **UX/UI .1 to .5, then Unity .6 to .12**, top to bottom, one commit per ID, one push per turn. Paths are under `unity/Assets/RoadsterRace/`. "Tests" = `Tests/PlayMode/`.

| ID | Finding · Pri | Role | Files | Needs | Exit gate |
| --- | --- | --- | --- | --- | --- |
| U3.2.8.b.1 | B2 · P1. The countdown comes back over a live race when the page is rebuilt | UX/UI | `Runtime/UI/RacePage.cs`; Tests `RacePlayTests.cs` | – | Count, line below, lights and spoken value are right after a text-size change and after an inset change, in seconds 3, 2 and 1 and while racing (8 cases) |
| U3.2.8.b.2 | B3 · P1 and B9 · P2. The screen reader allocates while racing; spoken time and pads disagree with a finished car | UX/UI | `Runtime/UI/RacePage.cs`, `Look.cs`, `ScreenReader.cs`; Tests `RacePlayTests.cs` | .1 | Reader on: 0 B in page updates across a change of second, lap and place and after the finish. Player 1 finishes early: same time for eye and ear (whole seconds spoken), pads marked disabled, no press accepted. The allocation of each spoken notice is measured and named |
| U3.2.8.b.3 | B7 · P1. Pads leave the safe area, "tap when ready" included | UX/UI | `Runtime/UI/RacePage.cs`, `DrawingPage.cs`; Tests `UiPlay.cs` | .1 | One rule for all three pads, picture and touch area alike ([Q263 A](../DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)). The 9-point allowance is gone: pads get the 1-pixel tolerance of all controls, on all sizes, both landscapes and one case with unequal insets. Pad sizes and gaps unchanged |
| U3.2.8.b.4 | B5 · P1. Home keeps the last drawing and circuit | UX/UI | `Runtime/UI/UiHost.cs`; Tests `SoloRacePlayTests.cs` | – | `Drawing` is null in countdown, race, pause, results and Home, also after three Restart and interrupt cycles. After four rounds no circuit but the last survives, and that one is gone after a collection. Turning the phone while racing still pauses and refits |
| U3.2.8.b.5 | B10 · P2, page. PAR-038 asks for "Try again" | UX/UI | `Runtime/UI/ErrorPage.cs`, `UiHost.cs` if needed; Tests `MenuPlayTests.cs` | – | One labelled "Try again", inside the safe area in both orientations, that asks for Home with a clean session. It does not repeat the failed step. It works only once .12 is in |
| U3.2.8.b.6 | B4 · P1. "0 bytes" is not proven: the end of the race is not read, and text work on Unity's worker threads was filed under "Editor" | Unity | Tests `RaceFrameAllocationPlayTests.cs`; `UiHost.cs`, `Rehearse` only (Q264 A) | .2 | Every tick from the start of the countdown to the last racing tick is read. Planted allocations are found in the first and last racing frame, in every batch and on a worker thread. Other threads are left out only by a **named** source; unknown is 0 B. **Five cold runs with the reader off and five with it on: 0 B while racing** |
| U3.2.8.b.7 | B1 · P1. Leaving the test scene keeps the wrong circuit, or leaves no page | Unity | `Runtime/BootstrapInfo.cs`, `Runtime/App/TestScene.cs`; Tests `MenuPlayTests.cs` | .5 (same test file) | Opened from Home and from setup, switched to Tahoe with Live on, then left: Home page, phase Welcome; course, recorded circuit and played track all `coastal-launch`; no gate, replay car or ink left; no extra run in the export |
| U3.2.8.b.8 | B6 · P1. The replay check learns lost presses from the car | Unity | Tests `SoloRacePlayTests.cs` | .4 (same file) | Each landed press is queued by its landing tick, independently of the car. Hash, ticks and effective presses equal the headless race, with at least one Thrust and one Hop. A dropped, a late and an extra Hop each **fail**, in all three difficulties |
| U3.2.8.b.9 | C1 · P2. The zoom of the last race can carry over into the next countdown | Unity | `Game/Camera/CourseView.cs`, `dotnet/RoadsterRace.Game.Tests/RaceCameraTests.cs`; Tests `SoloRacePlayTests.cs` | .8 (same file) | .NET: a race ended with a glide and then at once shows the whole course. PlayMode: a fixed second car finishes one frame after the player, and the restart begins at the whole course |
| U3.2.8.b.10 | B8 · P2. The start-up cost has no limit | Unity | Tests `RaceFlowPlayTests.cs` | – | Setup in a process of its own fails above **100 ms** (a test limit, not a product budget). A one-time 250 ms delay added by the test itself fails it. The 16.7 ms stages stay as they are. An overrun reports phase, warm-up step, collections in that frame, thread cycles and waits |
| U3.2.8.b.11 | [OI-25](../../OPEN_ISSUES.md) · P2. Stalls of 190 to 311 ms without a known cause | Unity | Evidence and `docs/OPEN_ISSUES.md`; code only if a cause is proven in Unity's own files | .10 | Ten cold runs of the stall test with the report of .10; every frame over 100 ms is listed with that report. **Caught:** name the cause with evidence, or return to the PM. **Not caught:** record "not reproduced in ten runs"; OI-25 stays open and session B's export is searched for such frames. Never call it fixed or external without proof |
| U3.2.8.b.12 | B10 · P2, way out of the error | Unity | `Game/Flow/PhaseMachine.cs`, `dotnet/RoadsterRace.Game.Tests/PhaseMachineTests.cs`; Tests `RaceFlowPlayTests.cs` | .5, .10 (same file) | A broken race, a circuit that fails to load and a failing compiler each reach Error; "Try again" leads to Home, and a full race follows. Every other way out of Error stays refused. PAR-038 is then complete |

- **Checks at the end of each turn:** full EditMode and PlayMode, `git diff --check`; `dotnet test` too in the Unity turn (`Game/` changes). Each new test is shown to fail on the old code or with its planted fault. Until .9 is in, `TheCameraFollowsThePlayerAndTwoFingersZoom` can fail by chance: name it, do not hide it.
- **Stop rules.** If .2 or .6 cannot reach 0 B, because of the spoken notices (B3) or Unity's text jobs (B4), record the source and size and return to the PM. The owner decides under Q216 A, not the test. **The VoiceOver trade-off has not been put to the owner,** because it is not needed yet.
- **Reopened gates.** The 0-byte gate of U3.2.7, the safe-area gate of U3.2.5 and U3.2.6, and PAR-038 counted as met only when .2 and .6, .3, and .5 and .12 had passed. **All have, on 2026-12-27, in the Editor only.**
- **Recheck:** the independent review U3.4.5.a rechecks these fixes, as U3.2.8.b did for those of .a. No finding is closed by its own author alone: the planted faults above are the interim proof before session B.
- **Unchanged:** `Core/**`, tracks, fixtures, rules and tuning. Files: those above, `unity-u3-evidence.md` and the response section of the review.
- **Skills:** `unity:using-unity`, `unity-cli`, `unity-pipeline`; UX/UI also `create-ui`.

#### Follow-ups U3.2.8.b.13 and .14

**.13 done 2026-12-27** in `f8e1cd8a`, Editor only ([evidence](unity-u3-evidence.md#u328b13-the-results-ignore-early-touches)). **.15 added the same day** (OI-27, Q270 A). **.15 and .14 come before IPA B since Q273 and Q274 A,** in the Unity turn of U3.2.9. **Both done 2026-12-27** in `a0cf9cc1` and `74d0629f` ([evidence](unity-u3-evidence.md#u328b15-and-14-both-memory-tests)): .14 found the cause in Unity's check, not in the car, so its failure is no longer allowed in the export. The heading keeps its name because older entries link to it.

**Allocated 2026-12-27** (Q267 A, Q269 A) from the [Unity turn of that day](unity-u3-evidence.md#found-on-the-way-a-pad-tap-at-the-finish-restarts-the-race). Paths are under `unity/Assets/RoadsterRace/`.

| ID | Finding · Pri | Role | Files | When | Exit gate |
| --- | --- | --- | --- | --- | --- |
| U3.2.8.b.13 | [OI-26](../../OPEN_ISSUES.md) · P1. A tap on a pad just after the finish hits "Restart", and the results are gone | UX/UI | `Runtime/UI/**`; Tests/PlayMode `SoloRacePlayTests.cs`, `UiPlay.cs` (Q269 A) | **Before U3.2.9** | A touch that begins in the first **0.5 s** after the results open does nothing on any button of the page, also when it is released later. Shown for taps at the centre of the Thrust and Hop pads, upright and sideways; the test fails on the old code. A touch that begins later works at once, for Restart, Draw new lines and Home. The approved layout is unchanged. Full EditMode and PlayMode |
| U3.2.8.b.14 | [OI-24](../../OPEN_ISSUES.md) · P2. `CarLookTests.ABusyRaceAllocatesNothingPerFrame` fails by chance | Unity (Q274 A; Graphics before) | Tests/EditMode `CarLookTests.cs` only (Q274 A). `Runtime/Effects/**` and `Runtime/Vehicles/**` stay with Graphics | After .15, **before IPA B** | The source of the counted allocation is named with evidence. If the test or the Editor causes it, it is left out **by name**. The limit stays 0 bytes and a planted allocation still fails the test. Ten runs alone and one full EditMode run pass, with no skipped test. **Cause in the effects or the car:** no build; back to the PM, and Graphics corrects it first. **Not found:** record what was ruled out; .14 stays open, U3.2.9 goes on under the [rule for build B](#known-unreliable-tests-build-b-only-q268-a) |
| U3.2.8.b.15 | [OI-27](../../OPEN_ISSUES.md) · P2. `ARaceFrameAllocatesNothing` can fail when other tests ran before it, and a pass there is not full proof | Unity | Tests/PlayMode `RaceFrameAllocationPlayTests.cs` | **First, before IPA B** (Q273) | Either the test gives the same answer in a full run as alone, or it leaves the full run by name and becomes a fixed separate step of the [automated gates](#automated-gates). **In both cases the full run must satisfy `test_count` in `export_ios.py` unchanged:** no failed, skipped or inconclusive test, so a test that is only marked as ignored does not do. The limit stays 0 bytes, and a planted fault still fails it. Both cases alone count 0 bytes and three full PlayMode runs pass. Not reached: back to the PM |

- **.13:** the 0.5 s is the PM's estimate, one named constant; the owner judges the feel in session B. The fault was reproduced up to 20 frames after the results open. The web has no such waiting time, so this is an intended difference: write it in the evidence. Also record there what a VoiceOver activation does in that half second.
- **.14:** the whole-race measurement of .6 found 0 bytes on all threads, so a fault in the race is unlikely but not excluded.
- **OI-25, decided by the PM:** no Windows system trace now. The pause appeared once in the latest runs and never on an iPhone. The Unity turn that records session B searches its export for frames over 100 ms; if there is one, a trace becomes an item.
- **Skills:** `unity:using-unity`, `unity-cli`, `unity-pipeline`; .13 also `create-ui`. The recheck is U3.4.5.a.
- **Two fingers on a menu** ([record](unity-u3-evidence.md#found-on-the-way-two-fingers-on-a-menu)): now [OI-28](../../OPEN_ISSUES.md), checked and settled in U3.3.4, where several people touch one phone. It does not hold up IPA B.

#### Porting notes for U3.2.1 and U3.2.2

From the U3.1.1 turn (2026-12-23); full list in the [vector README](../../../fixtures/native/README.md#things-to-know-when-porting).

- Take route digests from `fixtures/native/**`. The U0.4 drawing files hold native-math routes; their outcomes and messages are the same.
- Compare `race-camera` within 1e-9 (its smoothing uses `Math.log`, which the Q146 math twin does not cover). Everything else is bit for bit.
- Port the live zoom rule recorded as `raceZoom`. `pinchSpan` and `clampSpan` are called only by tests.
- The 22 cases marked `PAR-071` record today's web answer. Unity corrects the backward-lap message (Q58 A), so only that message may differ. Progress, state and accept or reject must still match. For `sectors-wrong-way` Q234 A applies.
- **Q234, answered A by the owner on 2026-12-23:** in phone sectors, a full lap drawn backwards gives no reason; the web shows only "Touch the glowing end to continue." (case `sectors-wrong-way`). **A (recommended):** Unity shows the
  corrected direction message there too. **B:** Unity copies the web. Q58 A does not mention sectors. Done in U3.2.1.

#### U3.2.4 in detail

Set by the PM on 2026-12-23 and approved with Q236 A and Q237 A; goal raised the same day by Q242 A. Facts below were read from the code on `6ecd2fc`; "expected" means not tried yet.

**Goal (Q242 A): Newport sets the look for all ten circuits.** The owner wants it to "look great/very professional", not like a copy of the web. Copy the web only where that helps. What the
[U3.1.4 pictures](unity-u3-evidence.md#u3141-web-and-unity-side-by-side) show today (PM's view, 2026-12-23): the sea is the weakest part, almost one flat colour without waves, glitter or depth, and it ends in a hard dark band at the horizon;
road, kerbs, sand and buildings are already close to the web. In both games buildings and trees look plain, so light, sky and materials are where Unity can go further. Two Newport views at Medium were looked at, without cars or effects.

| ID | Work (one commit each; the turn may stop after any of them) |
| --- | --- |
| U3.2.4.1 | Refined roadster, wheels, paints, badges and nozzles; route lines at 10/14 px while drawing and 8/11 px while racing, with live pace colours |
| U3.2.4.2 | Tire marks, thrust vapour, cold-gas and Hop puffs, landing feedback, exhaust and restrained dust, all pooled |
| U3.2.4.3 | Shadows (contact, car, static, cloud), sky, soft venue light, reflections on metal rails and glass, colour grade and vignette, and bloom and ambient occlusion on High |
| U3.2.4.4 | **Owner: accepted for now, 2026-12-25 (Q260).** He judged Newport's look from the [pictures](unity-u3-evidence.md#u324-and-gfx-011-newports-look-and-the-sea) and may ask for redesigned circuits later. No second Graphics turn; the iPhone check follows in session B |
| [GFX-01.1](newport-visual-pass.md#gfx-011--sea-and-ocean-rendering) | The sea at Newport: waves, depth colour, reflections and glitter, surf, wet sand and shoreline, and the horizon. After .3, because it depends on sky and light |

This may take a second Graphics turn. The Q236 file exception covers one turn, so a second one stays in Graphics' own folders or asks the owner.

**What the web does per tier** (`graphicsTiers` and `colorGrade` in `src/presentation/themes.ts`):

| | Low | Medium | High |
| --- | --- | --- | --- |
| Colour grade and vignette, inside the material shaders | Yes | Yes | Yes |
| Sky light and reflections; cloud shadows at daytime venues | No | Yes | Yes |
| Bloom and ambient occlusion | No | No | Yes |
| Main shadow map | 1024 | 2048 | 2048 |

- **Low and Medium get no extra render pass:** do the grade and vignette in the shaders, as the web does. This protects 60 fps on the iPhone, where post effects are unmeasured until session B. The web's Ultra tier has no Unity equivalent. Session B compares Medium and High on the iPhone; if High holds the limits, the PM asks the owner about raising what an iPhone shows.
- **HDR and post effects are off today,** and tests pin that for the start scene (`BootstrapSceneTests.cs`, `ProjectConfigurationTests.cs`). `Editor/ProjectSetup.cs`, `Scenes/**` and `unity/ProjectSettings/**` are not part of Q236. Expected: `MobileRendering.cs` can switch the camera's
  post effects on for High while the app runs, so those files and tests stay as they are. If not, stop that part and ask.
- **Connecting the effects:** `VehicleView` receives only the pose (position, heading, speed, distance), not thrust, Hop, slip, impact or surface. `RaceView.cs` has the session and its events. Prefer one call per frame that takes the session, like `RaceSound.Present(session)`, so that U3.2.7 only has to move it.
- **Water (Q242 A replaces the limits of Q237 A):** the sea is no longer limited to the shallows and surf that are too strong ([U3.1.4 list](unity-u3-evidence.md#u314-general-venue-baker)). Water support, collisions, shortcuts and race results stay unchanged. The sea of the other coastal circuits follows in U3.4.
- **Improve on top of the bake, not in it.** Scenery is baked from the web game, `src/**` is closed, and `venue-bake.mjs --check` must still pass. So put improvements in Unity's shaders, materials, light and settings, where a new bake does not undo them and the other nine circuits can use them. Do not edit baked files by hand.
- **Capture tool:** `visual-compare` refuses drawing and racing views today (`checks.mjs`). Add them in this turn, using the test scene: course, cars, lines and effects, without the buttons and panels that come in U3.2.6. Its Unity side reads private fields of `TestScene.cs` by name, so keep them in step.
- **Parity rows:** PAR-093 (effects) and PAR-095 (look per tier) get their Newport part here and close in U3.4.3.
- **ADR-0012:** put the proposed text for the post effects in the [evidence](unity-u3-evidence.md); the PM edits the ADR.

**Exit gate**

- Web and Unity pairs at Medium for the scenery, drawing and racing views, plus at least one pair at High. In no view does Unity look worse than the web, the sea included; anything that still does is listed. The owner judges the look from the pictures, then on the iPhone in session B (Q242 A).
- Car and barriers match their collision footprints; race hashes are unchanged.
- At Medium with effects running, at most 150 scene draw calls with four cars and 90 with one (four cars used 110 after U3.1.4).
- Frame times before and after on the same PC and tier; 0 bytes per frame from effects after warm-up, measured in the Editor.
- Clean import, EditMode, PlayMode and a completed iOS export. The export of the previous turn was stopped at step 2,596 of 2,612 for lack of memory, so close other programs first.

### U3.3 · Other modes on Newport Island

**Exception (Q265 A, 2026-12-27; used):** U3.3.1 to U3.3.3 were done while session B is pending, as logic without screens. Findings of session B may still require rework and go first. **No other row of U3.3 or U3.4 was to start before session B was closed; it is closed since 2026-12-29 (Q282).** **Exceptions:** U3.3.9 to U3.3.11 (Q280 A, done 2026-12-29) and U3.3.16 (Q286 A), because they change no app file.

| ID | Pri · size | Role · baseline agent (Q233 overrides through 4 Jan) | Work and files | Acceptance | Closes PAR | Blocked by |
| --- | --- | --- | --- | --- | --- | --- |
| U3.3.1 | P1 · M | Unity · Son-H | **Done 2026-12-28 (`b400800d`; [evidence](unity-u3-evidence.md#u331-to-u333-time-trial-tournaments-multiplayer-and-tutorial-without-screens)); logic only, PC only.** Time Trial: lap recorder, fastest-lap store with memory fallback, cosmetic ghost frozen per lap, on/off. `Game/TimeTrial/**`. | Recorder vectors match; the same race has the same hash with the ghost on and off; a storage failure does not stop a race | – (084 moved to U3.3.7) | U3.2.10 |
| U3.3.2 | P1 · L | Unity · Opus-H | **Done 2026-12-28 (`86e88b15`; [evidence](unity-u3-evidence.md#u331-to-u333-time-trial-tournaments-multiplayer-and-tutorial-without-screens)); logic only, PC only.** Tournaments, saves and evidence: round commit, resume, discard and exit safeguards, version gating, medal and challenge evidence rules. `Game/Tournament/**`, `Game/Progression/**`, `Game/Saves/**`. | The 12 championship cases and the stored four-round tour match; closing the app at any point commits each round exactly once; incompatible saves are rejected and names, paints and laps kept | – | U3.2.10 |
| U3.3.3 | P1 · M | Unity · Opus-H | **Done 2026-12-28 (`fccbe97d`; [evidence](unity-u3-evidence.md#u331-to-u333-time-trial-tournaments-multiplayer-and-tutorial-without-screens)); logic only, PC only. Not yet connected to the app.** Multiplayer for 2–4 people (turn order, seats, shared race) and Tutorial logic (prompts that freeze the race). The race camera frames all cars on a shared phone. `Game/Session/**`, `Game/Tutorial/**`. | Stored 2, 3 and 4-car races match through the press path; tutorial vectors match; nothing is saved from the Tutorial | – (092 moved to U3.3.7) | U3.2.10 |
| U3.3.4 | P1 · L | UX/UI · Astra-M | **Done 2026-12-30 (`2b202286` to `26d66762`; [evidence](unity-u3-evidence.md#u334-u3312-u3313-and-u3320-the-screens-of-every-mode)); Editor only.** Screens: handoff vote, facing seats and pads, Time Trial setup and results, tour intro (with the stages of [UX-14.8](game-mode-consolidation.md#ux-148-the-stages-of-a-race)), the saved-tournament card on Home, resume, replace and exit, standings, tutorial cards. `Runtime/UI/**`. In the same turn: U3.3.12 and U3.3.13. | As U3.2.5 and U3.2.6, with eight simultaneous touches in the input tests. A press on a button counts although a second finger lands elsewhere ([OI-28](../../OPEN_ISSUES.md)). `UiHost.Lay` clears its background when no page is open ([record](unity-u3-evidence.md#u329-preparation-of-iphone-build-b-not-built)) | 024, 026, 031, 033, 034, 055 | U3.3.7 |
| U3.3.5 | P1 · S | Unity · Opus-H | **Code and tests implemented 2026-12-31 (`c8acbaad`; [record](unity-u3-evidence.md#u3321-u3322-and-u335-the-export-limit-the-shared-race-and-three-circuits)); open: hosted IPA C on 1 January.** Integration tests per mode; a plain circuit selector for test builds, replaced in U3.4.4 ([files, Q301 A](#file-ownership-q200-a); tournaments stay on Newport); hosted IPA C with Newport, Fleet and LAX, made on 1 January (Q302 A); owner steps. | One PlayMode test finishes each mode; a race started from Home runs on Fleet and on LAX with its own scenery; the workaround of `00d25319` in `BootstrapInfo` is removed and `TheTestSceneIsBehindSettingsAndItsStatsLeadBack` still passes; `export_ios.py` as U3.3.21 leaves it, with no failed, skipped or inconclusive test and [no exception](#before-iphone-build-c-u337-to-u3311-and-u348); the hosted build runs from the clean build commit with only the tools in the repository; IPA evidence `result: PASS` | 002, 003, 004, 007, 056, 058 | U3.3.4, U3.4.1, U3.3.7 to U3.3.23 |
| U3.3.6 | P1 | **Owner** | [Session C](#iphone-sessions). | Owner accepts the modes or lists defects | – | U3.3.5 |
| U3.3.7 | P0 · M | Unity · Opus-H | **Done 2026-12-29 (`3d46ac19` to `726aab07`; [evidence](unity-u3-evidence.md#u3318-u337-u3314-and-u3315-the-closing-crash-the-modes-in-the-app-the-closed-lap-and-finished-cars)); Editor only.** [Connect the logic of the modes to the running app](#before-iphone-build-c-u337-to-u3311-and-u348). `Runtime/App/**`, `Runtime/BootstrapInfo.cs`, `Game/**`. | [Exit gate](#before-iphone-build-c-u337-to-u3311-and-u348) | 084, 092 | U3.2.10, U3.3.8, U3.3.9 |
| U3.3.8 | P1 · S | Graphics · Astra-M | **Done 2026-12-29 (`5169aa9c`; [evidence](unity-u3-evidence.md#u338-time-trial-ghost-car)); not connected until U3.3.7.** [The ghost car of Time Trial](#before-iphone-build-c-u337-to-u3311-and-u348). `Runtime/Vehicles/**`, `Runtime/Effects/**`. | [Exit gate](#before-iphone-build-c-u337-to-u3311-and-u348) | – | U3.2.10 |
| U3.3.9 | P0 · S | Unity · Opus-H | **Done 2026-12-29 (`307e7f7f`; [evidence](unity-u3-evidence.md#u339-to-u3311-before-iphone-build-c)).** [Find the source of the 48 bytes](#before-iphone-build-c-u337-to-u3311-and-u348) (OI-27). Tests/PlayMode `RaceFrameAllocationPlayTests.cs`. | [Exit gate](#before-iphone-build-c-u337-to-u3311-and-u348) | – | U3.2.10 |
| U3.3.10 | P2 · S | Unity · Opus-H | **Done 2026-12-29 (`2b66d7fa`; [evidence](unity-u3-evidence.md#u339-to-u3311-before-iphone-build-c)).** [Replace the unreliable counter in three more tests](#before-iphone-build-c-u337-to-u3311-and-u348) (OI-24). Tests/EditMode. | [Exit gate](#before-iphone-build-c-u337-to-u3311-and-u348) | – | U3.2.10 |
| U3.3.11 | P1 · S | Unity · Opus-H | **Done 2026-12-29 (`c156bf17`; [evidence](unity-u3-evidence.md#u339-to-u3311-before-iphone-build-c)).** [Hosted build without a local helper](#before-iphone-build-c-u337-to-u3311-and-u348) (OI-30). `unity/Tools/probe_transfer.py`, `test_hybrid.py`. | [Exit gate](#before-iphone-build-c-u337-to-u3311-and-u348) | – | U3.2.10 |
| U3.3.12, U3.3.13 | P3 and P2 · S | UX/UI · Astra-M | **Done 2026-12-29 (`1392a7b8`, `72ef5636`; [evidence](unity-u3-evidence.md#u334-u3312-u3313-and-u3320-the-screens-of-every-mode)).** Button sizes, and the first Sectors control, in the turn of U3.3.4. `Runtime/UI/**`, `Art/UI/**`. | [Feedback table](#owner-playtest-feedback-2026-12-29-u3312-to-u3315) | – | U3.3.7 |
| U3.3.14, U3.3.15 | P2 · S | Unity · Opus-H | **Done 2026-12-29 (`45b4d5cd`, `0319f3be`; [evidence](unity-u3-evidence.md#u3318-u337-u3314-and-u3315-the-closing-crash-the-modes-in-the-app-the-closed-lap-and-finished-cars)).** The closed lap shown when the finger lifts (OI-32), and finished cars that disappear (OI-31), in the turn of U3.3.7. | [Feedback table](#owner-playtest-feedback-2026-12-29-u3312-to-u3315) | – | U3.2.10 |
| U3.3.16 | P0 · M | Unity · Opus-H | **Done 2026-12-29 (`d3a035f3`; [evidence](unity-u3-evidence.md#16-the-pause-of-the-stall-test-oi-25)).** [The stall test](#before-iphone-build-c-u337-to-u3311-and-u348) (OI-25). Tests and diagnosis; an app file only if it is the cause and belongs to Unity. | [Exit gate](#before-iphone-build-c-u337-to-u3311-and-u348) | – | – (Q286 A) |
| U3.3.17 | P0 · M | Unity · Opus-H | **Closed 2026-12-29 (`df26bc0c`, `b2c38f7b`; [evidence](unity-u3-evidence.md#17-memory-at-medium-oi-33)): returned with figures, 400 MiB not shown.** Goes on in U3.3.19 and session C. [Memory and long frames on the iPhone](#before-iphone-build-c-u337-to-u3311-and-u348) (OI-33, OI-25). `Runtime/App/**`, `Runtime/Diagnostics/**`, `Runtime/BootstrapInfo.cs`. | [Exit gate](#before-iphone-build-c-u337-to-u3311-and-u348) | – | U3.2.10 |
| U3.3.18 | P1 · S | Unity · Opus-H | **Done 2026-12-29 (`6ab9c609`; [evidence](unity-u3-evidence.md#u3318-u337-u3314-and-u3315-the-closing-crash-the-modes-in-the-app-the-closed-lap-and-finished-cars)); OI-34 stays open until the export of build C.** [Unity's crash on closing](#before-iphone-build-c-u337-to-u3311-and-u348) (OI-34), first in the turn of U3.3.7. Test runs and records; no app file. | [Exit gate](#before-iphone-build-c-u337-to-u3311-and-u348) | – | – |
| U3.3.19 | P1 · S | Graphics · Astra-M | **Done 2026-12-29 (`ea3547da`; [evidence](unity-u3-evidence.md#u3319-three-newport-textures-compressed-oi-33)), 8.00 MiB instead of 22; iPhone memory in session C.** [Compress three Newport textures](#before-iphone-build-c-u337-to-u3311-and-u348) (OI-33, Q288 A). `Art/Venues/**`. | [Exit gate](#before-iphone-build-c-u337-to-u3311-and-u348) | – | – |
| U3.3.20 | P2 · S | UX/UI · Astra-M | **Done 2026-12-29 (`7b53b499`; [evidence](unity-u3-evidence.md#u334-u3312-u3313-and-u3320-the-screens-of-every-mode)), 10.7 MiB instead of 37.55.** [Compress seven menu pictures](#before-iphone-build-c-u337-to-u3311-and-u348) (OI-33, Q288 A), in the turn of U3.3.4. `Art/UI/**`. | [Exit gate](#before-iphone-build-c-u337-to-u3311-and-u348) | – | U3.3.7 |
| U3.3.21 | P0 · S | Unity · Opus-H | **Implemented 2026-12-31 (`908142cd`; [record](unity-u3-evidence.md#u3321-u3322-and-u335-the-export-limit-the-shared-race-and-three-circuits)).** [The time limit of the export](#before-iphone-build-c-u337-to-u3311-and-u348) (Q299 A), first in the turn of U3.3.5. `unity/Tools/export_ios.py`, `test_hybrid.py`. | [Exit gate](#before-iphone-build-c-u337-to-u3311-and-u348) | – | – |
| U3.3.22 | P2 · S | Unity · Opus-H | **Implemented 2026-12-31 (`44f31c1f`; [record](unity-u3-evidence.md#u3321-u3322-and-u335-the-export-limit-the-shared-race-and-three-circuits)).** [The shared race as on the web](#before-iphone-build-c-u337-to-u3311-and-u348), in the turn of U3.3.5. `Runtime/App/**`. | [Exit gate](#before-iphone-build-c-u337-to-u3311-and-u348) | – | U3.3.4, U3.3.23 |
| U3.3.23 | P2 · S | UX/UI · Astra-M | **Implemented 2026-12-30 (`44e19e25`, `8521f04f`; [record](unity-u3-evidence.md#u3323-player-numbers-over-the-cars)); not on an iPhone yet.** [Player numbers over the cars](#before-iphone-build-c-u337-to-u3311-and-u348) (Q300 A). `Runtime/UI/**`. | [Exit gate](#before-iphone-build-c-u337-to-u3311-and-u348) | – | U3.3.4 |

#### Before iPhone build C (U3.3.7 to U3.3.11 and U3.4.8)

**Allocated 2026-12-28** (owner's instruction) from the handoffs of the two Unity turns of 27 and 28 December. Paths are under `unity/Assets/RoadsterRace/` unless they start with another root folder. New test files belong to the task. IDs are not an order; the [Next queue](../PROGRESS.md#next-queue) is. **2026-12-29:** U3.3.9 to U3.3.11, U3.3.16, U3.3.17, U3.3.8 and U3.4.8 are closed; U3.3.18 to U3.3.20 are added (ninth PM turn). **2026-12-30:** U3.3.7, U3.3.18, U3.3.19 and U3.3.20 are closed; U3.3.21 to U3.3.23 are added.

**No exception applies to IPA C.** The accepted failures (Q275, Q276, Q279) are used up, and the [rule for build B](#known-unreliable-tests-build-b-only-q268-a) ended with it. `export_ios.py` stays unchanged, except for the PlayMode time limits of U3.3.21 (Q299 A). A failed test in the export, also the stall test (OI-25), stops the build and returns to the owner. No task below may reach its gate by skipping, removing or loosening a test.

| ID | Work | Exit gate |
| --- | --- | --- |
| U3.3.7 · Unity | The [finished logic](unity-u3-evidence.md#u331-to-u333-time-trial-tournaments-multiplayer-and-tutorial-without-screens) is not used by the app: `RaceRunner` sends every press to seat 0 and knows no mode. Connect: pads for two to four people, each touch with one owner; the tutorial's freeze and release; storing a tournament round at the finish, and resuming; running and storing Time Trial, with the ghost car of U3.3.8 in `RaceView`; the shared camera. No new screens: they are U3.3.4. What `Runtime/UI/**` uses of `RaceRunner` and `RacePads` must keep working without a change there; otherwise stop and return to the PM. `Core/Host/**` only if a hash test proves it neutral | One PlayMode test per mode runs it through the running app's phases, without test shortcuts around `RaceRunner`. Stored 2, 3 and 4-car races give their recorded hash through the pads of all seats, with up to eight touches. A round counts exactly once, also when the app closes or goes to the background at the finish. The tutorial freezes, accepts only the asked ability and stores nothing. The ghost on, off or without storage gives the same hash. **Nothing is written while racing**, and 0 bytes per racing frame in every mode. Solo Race unchanged: full EditMode and PlayMode, 80 of 80 races. A short list of what U3.3.4 calls is in the evidence |
| U3.3.8 · Graphics | A see-through ghost car that takes a pose (`TimeTrialRun.Ghost`) and hides when there is none. Presentation only: no contact, sound, smoke or place in the standings. Not connected here: U3.3.7 does that | Easy to tell from the player's car on Newport at Medium and Low, in pictures beside the web ([visual acceptance](#visual-acceptance)). It follows a recorded lap in a test and sits on the ground on flat and height terrain. 0 bytes per frame; its draw calls are recorded |
| U3.3.9 · Unity | `ARaceFrameAllocatesNothing(False)` counted one extra piece of 48 bytes in about 2 of 10 recorded runs since `a0cf9cc1`, on the clean-up thread at tick 720, without callers ([record](unity-u3-evidence.md#the-48-bytes-again-oi-27)). Make the test note which objects that thread takes in that frame, then find the source. An app file is changed only if it is the source and belongs to Unity | The source is named with evidence, not inferred from its size, thread or tick. From the app: corrected. From Unity, .NET or the test itself: left out **by name**, as in .14 and .15. The limit stays 0 bytes and a planted 48-byte allocation on that thread still fails. Then 20 runs of case `False` alone and three full PlayMode runs pass (at 2 in 10, twenty clean runs by chance are about 1 in 100). **Not found:** record what was ruled out and return to the PM; IPA C is not exported until the owner has decided |
| U3.3.10 · Unity | `RaceAllocationTests`, `CourseCameraTests` and `RaceSessionTests` share the counter that .14 proved wrong now and then. Give all three the measurement of `CarLookTests`: what the profiler recorded for exactly this block on this thread | No test uses `Recorder.Get("GC.Alloc")` or `AllocatingGCMemory` for a verdict. Each of the three finds a control of its own and names a planted allocation. Limits stay 0. Ten runs alone and one full EditMode run pass |
| U3.3.11 · Unity | `probe_transfer.py` stops because Windows still offers Python an expired certificate ([record](unity-u3-evidence.md#two-failed-uploads-before-it-an-expired-certificate-on-the-pc)). Leave out expired certificates of the Windows store, for this connection only, and print the reason of a failure without any secret | A test with a chain of the same shape passes; an expired, a self-signed and a wrong-name server certificate are still refused; the anonymous request must still get 404. `test_hybrid.py` passes. The harmless text-file probe passes from the owner's own window **without the local helper**. No change to Windows is needed |
| U3.3.16 · Unity | **Added 2026-12-29.** `StartAndRestartNeverHoldTheMainThreadOnAnyCircuit` failed in two of the last three full runs, always at the last stage on Snowy Tahoe: the main thread did not run for 138 to 271 ms ([record](unity-u3-evidence.md#checks-on-307e7f7f), OI-25). First run the PlayMode tests up to this one, with and without `ControlCenter.exe` (the owner closes it). If that does not settle it, a system trace of Windows; it needs administrator rights, so the owner runs it | The cause is named with evidence, not inferred from its length or place. From the app: it goes to the role that owns the file. From the PC or the test: it is kept apart **by name**, and a planted stop of 150 ms on the main thread still fails. Then three full PlayMode runs pass. **Not found:** record what was ruled out and return to the owner; IPA C is not exported until he has decided |
| U3.3.17 · Unity | **Added 2026-12-29** from [session B](unity-u3-evidence.md#u3210-iphone-session-b-measurements). (a) Medium used 410 to 419 MiB against 400 (OI-33). The app opened at High each time, although a phone without a saved choice starts at Medium; a saved choice of High is likely, not proven. First compare a start at Medium with a change from High to Medium. (b) Ten frames of 114 to 249 ms at launch, in Settings and on Home. (c) Touch to ink recorded no stroke, although four laps were drawn. The launch limit needs no work: Q157 limits "scene ready", which was met, and not the first stable frame | What holds the memory is named with figures. At Medium at most 400 MiB on Newport, also after a change from High, or back to the owner with the figures. The next export names what the app did in every frame over 100 ms and holds the strokes, shown in a test. A change of Graphics or UX/UI files returns to the PM. The iPhone figures come from session C, unless the owner offers a short test earlier |
| U3.3.18 · Unity | **Added 2026-12-29.** Unity crashed while closing after both full PlayMode runs of U3.4.1, after the results were written ([record](unity-u3-evidence.md#checks-and-unitys-crash-on-closing-oi-34), OI-34). Those runs used the graphics card; `export_ios.py` tests with `-nographics`, so the export is probably not affected. Show it before build C. The Editor's old cache file is gone, so the next normal run also tests a new one | One full PlayMode run with `-- -nographics`, as the export starts it, passes and `unity test` ends without an error. One normal full run with a new cache is recorded, crash or not. `export_ios.py` unchanged. **If the `-nographics` run crashes too:** back to the owner before build C. A crash that remains only in normal runs falls under [Q289 A](#automated-gates) |
| U3.3.19 · Graphics | **Added 2026-12-29 (Q288 A).** `newport-island.png`, `asphalt-v1.png` and `coastal-embankment-v1.png` are stored uncompressed, 22 MiB instead of about 8 ([figures](unity-u3-evidence.md#17-memory-at-medium-oi-33)). `Art/Venues/Editor/VenuePictures.cs` tells Unity to keep sizes that are not a power of two (`npotScale` None). Try that import setting first: it may need no new bake | All three are compressed for iOS, about 8 MiB together, read from the import and not only calculated. Pictures before and after at Medium and High show no visible change. `venue-bake.mjs --check` passes for the three circuits **with the baked files unchanged**; if they must change, back to the owner first. The limit stays 400 MiB; session C measures it |
| U3.3.20 · UX/UI | **Added 2026-12-29 (Q288 A).** `circuit-coastal-launch.jpg` and the six `car-*.png` in `Art/UI/Resources/UI/` have the same fault ([figures](unity-u3-evidence.md#17-memory-at-medium-oi-33)). None is loaded in a race | All seven are compressed for iOS, with the sizes before and after recorded. No visible change on Home, in setup and in the garage. The nine circuit pictures of U3.4.4 follow the same import rule |
| U3.3.21 · Unity | **Added 2026-12-30 (Q299 A).** `unity/Tools/export_ios.py` stops each of its three Unity calls after 1,800 s, and a second limit of 2,400 s stands around each. The full PlayMode run without a graphics card takes [1,840 s](unity-u3-evidence.md#u334-u3312-u3313-and-u3320-the-screens-of-every-mode), and U3.3.5 adds tests. PlayMode gets 3,600 s, and 4,200 s around it | Only these two limits change, and only for PlayMode; EditMode and the build keep 1,800 and 2,400, so that a stalled build (OI-15) still ends early. A check in `test_hybrid.py` shows which call gets which limit. A failed, skipped or inconclusive test still stops the export. `test_hybrid.py` passes |
| U3.3.22 · Unity | **Added 2026-12-30** from the [list of U3.3.4](unity-u3-evidence.md#u334-u3312-u3313-and-u3320-the-screens-of-every-mode). `Runtime/App/RaceView.cs` shows the line of player 1 in the race also with several people; the web hides all lines there (`showRaceLines` in `src/main.ts`). `Runtime/App/**`. **Dropped (Q304 A, 2026-12-30):** the cars on the grid while everyone takes a corner; the card of that screen covers the grid ([record](unity-u3-evidence.md#u3323-player-numbers-over-the-cars)) | One test, failing before the change: no line with two to four people, and the line as before with one person. Race hashes unchanged, 0 bytes per racing frame. If Solo Race differs from the web in the same way, note it for the PM |
| U3.3.23 · UX/UI | **Added 2026-12-30 (Q300 A).** The pads show P1 to P4, but no car carries a number, so two people with the same paint cannot tell their cars apart; [`AGENTS.md`](../../../AGENTS.md#product-and-engineering-rules) asks for visible numbers in that case. As on the web (`src/ui/grid-labels.ts`): with more than one car, a number at every car on the grid and in the countdown; with several people also for the first 2 s of the race. `Runtime/UI/**` and new tests. A file outside it: back to the owner first | Readable with four people in equal paints, on six iPhones, both ways up, at normal and largest text; no number covers another or lies under a pad. The numbers follow their cars and are gone after 2 s, and at once for a car that recovers or has finished. Solo Race shows them in the countdown only. 0 bytes per racing frame. Pictures beside the web. **Q304 A (2026-12-30):** numbers from the countdown on, none while everyone takes a corner |
| U3.4.8 · Graphics | `venue-bake.mjs coastal-launch --check` fails although nothing that feeds it changed ([record](unity-u3-evidence.md#u328b15-and-14-both-memory-tests), OI-29): a driver warning stops it, and 8 of 11 pictures differ. Find out why the browser draws differently, and make the check repeatable on this PC. `unity/Tools/venue-bake.mjs`, `venue-bake.test.mjs` | The cause is named. `--check` passes three times in a row against the committed Newport files, which are not baked again. A planted change of one mesh, one colour and one picture still fails. A real page error still stops it. **A tolerance instead of equal files, or a new bake of Newport, needs the owner's yes first.** Not solved: U3.4.1 does not start, back to the PM |

- **Checks:** the [automated gates](#automated-gates). U3.3.11 also runs `test_hybrid.py`. U3.4.8 runs the `pnpm` checks if it changes something they read.
- **OI-28 and the background of `UiHost.Lay`** are done in U3.3.4 ([record](unity-u3-evidence.md#u334-u3312-u3313-and-u3320-the-screens-of-every-mode)); the workaround of `00d25319` stays until Unity removes it in U3.3.5.
- **Skills:** `unity:using-unity`, `unity-cli`, `unity-pipeline`; Graphics also `craft-game-floors`.
- **Independent review:** U3.4.5 covers all of them, with U3.3.1 to U3.3.4 and U3.3.12 to U3.3.15.

#### Owner playtest feedback, 2026-12-29 (U3.3.12 to U3.3.15)

**All four done and closed 2026-12-30; the owner judges them on the iPhone in session C.** Approved 2026-12-29, all before IPA C (Q283 A). U3.3.14 and U3.3.15 go into the turn of U3.3.7, U3.3.12 and U3.3.13 into that of U3.3.4, with its model and effort. Owner reports collected on 28–29 December and explicitly authorized for publication (Q281). Native U3 is the assumed target; exact build, device, modes and reproduction conditions are not independently confirmed. This does not accept session B. The PM read the code on 2026-12-29: OI-31 and OI-32 are how the app is built, not a fault of one device. Q233 routing applies (Claude Code). **For U3.3.12 and U3.3.13 the owner approves pictures before code.**

| ID | Priority | Role | Scope and owned files | Exit gate |
| --- | --- | --- | --- | --- |
| U3.3.12 | P3 | UX/UI | Slightly reduce button-label font size and slightly enlarge the Thrust button; no broad layout redesign. `Runtime/UI/**`, `Art/UI/**`. Keep Q263 safe-edge placement and 44+ px targets. | Before/after screenshots in both orientations; owner confirms subtle sizing changes, labels remain legible and fit, and Thrust remains easy to press with no overlap, clipping or change to ability behavior. |
| U3.3.13 | P2 | UX/UI | Make the first, small top-of-screen Sectors control easy to find and intuitive to start with; consider grouping it with the lower drawing controls (Back, Undo, Start over, Exit), without changing the later sector-drawing workflow, which the owner finds fine. `Runtime/UI/**`. | New player can discover and start sector drawing from the initial screen in either orientation; after the first click the existing sector flow, undo, start-over, exit and safe drawing area still work. Owner checks on device. |
| U3.3.14 | P2 | Unity | [OI-32](../../OPEN_ISSUES.md): on release of the final valid drawing stroke, close and show the lap immediately in the drawing/preview flow, not only upon starting the race; permit inspection and undo of the final stroke. Drawing and preview show the raw line; only the race shows the closed one. Add the closing step to what is shown and keep the raw line, with its lead-in and overshoot. `Game/Drawing/**`, `Runtime/App/**`, and **the line-drawing call in `Runtime/UI/UiHost.cs` only (Q284 A)**. `Core/**` stays closed. | Show the closed lap immediately on release, before race start, in sector mode (also verify whole-circuit behavior). Undo restores the previous partial line and permits redrawing; invalid/incomplete or wrong-way laps are not silently accepted. Preserve existing closure tolerances, pace, validation and parity vectors; record any deliberate difference for owner approval. |
| U3.3.15 | P2 | Unity | [OI-31](../../OPEN_ISSUES.md): finished cars disappear once they have crossed the final finish line, **every car, the player's own too (Q285 A)**; remaining racers continue unaffected. `Runtime/App/**` (race presentation); Graphics or UX/UI file changes, if needed, return to PM. | In a multi-car race, an early finisher disappears after its confirmed final finish, not after earlier laps; remaining cars stay visible and race normally, results/finishing order remain accurate and finished cars stay out of active contact. The player's own car disappears in the same way, and the camera does not jump. Restart restores all cars. Preserve race hashes and 0-byte racing-frame gate. |

Skills for implementation: `unity:using-unity`, `unity-cli`, `unity-pipeline`; UX/UI additionally `create-ui` and `craft-game-floors`. Follow existing role file ownership and test ownership; the PM must explicitly allocate any cross-role tests. The full U3 checks and physical acceptance remain required.

### U3.4 · The other nine circuits

The simulation already supports all ten. This milestone adds their look, sound and selection. Batches follow how the web builds them.

| ID | Pri · size | Role · baseline agent (Q233 overrides through 4 Jan) | Work and files | Acceptance | Closes PAR | Blocked by |
| --- | --- | --- | --- | --- | --- | --- |
| U3.4.1 | P1 · L | Graphics · Astra-M | **Done 2026-12-29 (`9250aac9`, `84012669`; [evidence](unity-u3-evidence.md#u341-san-diego-fleet-and-lax)); pictures accepted by the owner (Q287), iPhone in session C.** **San Diego Fleet and LAX,** in the Newport look the owner accepted (Q242 A). They have their own builders, the largest track contracts and stacked road levels, so they come first as the performance and layering risk. Record the cost at High too: on Newport its GPU p95 was 16.5 of 16.7 ms (session B). `Art/Venues/**`, `Runtime/Venues/**`. | Bake check passes; road, rails and obstacles match collision footprints; upper and lower road draw in the right order; [visual acceptance](#visual-acceptance) | 128, 129 | U3.2.4, U3.2.10, U3.4.8 |
| U3.4.2 | P1 · L | Graphics · Astra-M | **Snowy Tahoe, Grand Canyon, Capitan Yosemite:** height terrain, packed dirt and snow, weather, water. Replaces the U1 Tahoe bake. **May start while session C is pending (Q290 A)**; if Fleet or LAX runs badly there, that goes first. | As U3.4.1; tires rest on the simulation's ground heights | 124, 126, 127 | U3.4.1 |
| U3.4.3 | P1 · L | Graphics · Astra-M | **Launchsite, Golden Gate, Santa Monica, LA nights:** shared city and coast code, moving attractions, rocket vapour. | As U3.4.1; Reduce Motion freezes moving scenery | 093, 095, 096, 097, 121, 122, 123, 125 | U3.4.2 |
| U3.4.4 | P1 · M | Unity · Son-H | Circuit registry, cards, Random, circuit change that discards plans and frees memory, per-circuit ambience. `Runtime/App/**`, `Runtime/Audio/**`, `Runtime/UI/Setup/**`. | Every `solo-u2` race runs in its own scene with the recorded hash; two passes through all ten circuits differ by at most 10 MiB in footprint | 023, 051, 082, 098 | U3.3.6, U3.4.3 |
| U3.4.5 | P0 · M | Reviewer · **.a** Astra-H · **.b** Opus-H | Review U3.3 and U3.4, split as in U3.2.8. **.a** also rechecks the fixes [U3.2.8.b.1 to .12](#review-fixes-u328b1-to-12) and [.13 to .15](#follow-ups-u328b13-and-14), and covers [U3.3.4, U3.3.7 to U3.3.23 and U3.4.8](#before-iphone-build-c-u337-to-u3311-and-u348). | As U3.2.8 | – | U3.4.4 |
| U3.4.6 | P1 · S | Unity · Opus-H | As U3.2.9, with hosted IPA D. | As U3.2.9 | – | U3.4.5 and its fix turns |
| U3.4.7 | P1 | **Owner** | [Session D](#iphone-sessions). | Owner accepts each circuit or lists defects | – | U3.4.6 |
| U3.4.8 | P0 · S | Graphics · Astra-H | **Done 2026-12-29 (`29323cc6`; [evidence](unity-u3-evidence.md#u348-the-bake-check-is-repeatable-oi-29)).** [Make the bake check of Newport repeatable](#before-iphone-build-c-u337-to-u3311-and-u348) (OI-29), before any other circuit is baked. | [Exit gate](#before-iphone-build-c-u337-to-u3311-and-u348) | – | U3.2.10 |

### U3.5 · Features that need several circuits

| ID | Pri · size | Role · baseline agent (Q233 overrides through 4 Jan) | Work and files | Acceptance | Closes PAR | Blocked by |
| --- | --- | --- | --- | --- | --- | --- |
| U3.5.1 | P1 · M | Unity · Son-H | Pacific, Frontier and Fleet cups, Full Tour of all ten circuits, three challenges, unlocks at 3, 5, 8, 15, 24 and 30 medals, **connected to the running app**. **Medals and challenge stamps are never stored during a race:** the web stores the medal for a clean lap at once, which would allocate memory here. Collect it, and store it when the race ends, pauses or goes to the background, like the best lap (Q278). `Game/Progression/**`, `Runtime/App/**`. | Challenge and progression vectors match, including the ineligible cases; a cup badge is awarded once; a race in which a medal is earned writes no file while racing and allocates 0 bytes per frame; the medal is there after a finish, a pause and a move to the background, and only once | – | U3.3.2, U3.4.4 |
| U3.5.1.1 | P1 · S | Unity · Opus-H | **Implemented 2026-12-31 (`b660780f`; [record](unity-u3-evidence.md#u3511-medals-in-the-running-app)); Editor only.** The medals part of U3.5.1, brought forward (Q307): medals earned in a race of the running app. | As U3.5.1 for the medals: no file and 0 bytes while racing; there after a finish, a pause and a move to the background, and only once | – | – |
| U3.5.2 | P1 · M | UX/UI · Astra-M | Collection with locked previews and the garage with rewards ([approved layout](game-mode-consolidation.md#ux-142-race-setup-approved-layout), Q251), Challenges, cup choices and badges in setup. (The saved-tournament card on Home is in U3.3.4.) `Runtime/UI/**`. | As U3.2.5 | 005, 006, 008, 020, 022, 035, 050 | U3.5.1 |

### U3.6 · Closure

| ID | Pri · size | Role · baseline agent (Q233 overrides through 4 Jan) | Work and files | Acceptance | Closes PAR | Blocked by |
| --- | --- | --- | --- | --- | --- | --- |
| U3.6.1 | P1 · M | UX/UI · Astra-M | Accessibility and layout sweep: VoiceOver, with the Q203 A minimum, Reduce Motion, all iPhone classes, iPad layouts in all four orientations in the Device Simulator, Home once per screen. | Audit table of every screen by size and orientation with no clipped or undersized control; iPad results marked "Editor only" | 041, 063, 067, 069, 070 | U3.5.2, U3.4.7 |
| U3.6.2 | P0 · M | Reviewer · **.a** Astra-H · **.b** Opus-H | Final review of U3.5 and U3.6 and open findings. If a deep audit (AUD-01.n) is due, it replaces **.a**. | As U3.2.8 | – | U3.6.1 |
| U3.6.3 | P0 · M | Unity · Opus-H | As U3.2.9, with the final hosted IPA E; remove the test scene (Q240 A) and leftover spike and U1 replay code that nothing uses, and move `visual-compare` off it first if it is still needed. | Full automated gates; IPA evidence `result: PASS` | – | U3.6.2 and its fix turns |
| U3.6.4 | P0 | **Owner** | [Session E](#iphone-sessions). | Exports and checklist handed over | – | U3.6.3 |
| U3.6.5 | P0 · S | PM · Opus-H, **owner decides** | Record session E, walk every U3 matrix row to its evidence, add the ramp-warning row, list accepted differences and ask for the U3 decision. `docs/unity/PARITY_MATRIX.md`, `docs/plans/**`. | Every U3 row has evidence, an accepted difference or a named U5 item; owner decision in the decision log | – | U3.6.4 |

## Verification

### Automated gates

| When | Checks |
| --- | --- |
| While working | The smallest test that covers the change |
| End of each code turn, once | EditMode and PlayMode, `dotnet test` when `Core`, `Game` or vectors changed, bake `--check` when venues changed, `git diff --check` |
| Turn that changes something the web checks read ([list](../../../AGENTS.md#working-agreement-for-every-coding-agent-claude-code-chatgptcodex-cursor), owner 2026-12-29) | Also `pnpm typecheck`, `pnpm test`, `pnpm build` |
| Turn that changes Python tools in `unity/Tools/` | Also `python -B unity/Tools/test_hybrid.py` |
| Before each hosted IPA | All of the above, plus the 80-race corpus in the Editor |
| Unity or Xcode version change | Avoid during U3. If forced, the [F10 rule](unity-u2-delivery.md#f10-determinism-rule-u18-accepted-by-the-pm-2026-12-16): all 80 races on the iPhone |

**Unity's crash on closing (Q289 A, 2026-12-29).** A turn's own full PlayMode run counts although Unity crashes while it closes, if every test passed, the result file is complete, the crash dump shows the save of the Direct3D pipeline cache ([OI-34](../../OPEN_ISSUES.md)), and the handoff says so. Any other crash is a failed run. **Never for the export:** `export_ios.py` stays unchanged, except for the PlayMode time limits of U3.3.21 (Q299 A), and must end without an error.

Browser, duel and `test:legacy` suites are not needed, because U3 does not change `src/` or `server/`. Q200 A: U3 turns that touch only `unity/Assets/**` or `dotnet/**`
(and documentation) skip the `pnpm` checks and say so in the handoff.

#### Known unreliable tests, build B only (Q268 A)

**Corrected 2026-12-27 (Q273, Q274 A).** Q268 A and Q270 A allowed a build although a named test had failed. That never worked for the export: `export_ios.py` stops on any failed, skipped or inconclusive test, in its own full EditMode and PlayMode run, and the owner declined an exception in the script. The PM had not checked the script when the rule was written. What applies to IPA B now:

- **The export needs a full run without any failure.** The script stays unchanged.
- **One repeat of the export is allowed** if exactly one test failed in it, it is one of the two below, it **passes when repeated alone**, and the failure is recorded in the evidence and the handoff. A second failed export returns to the owner.
  - `CarLookTests.ABusyRaceAllocatesNothingPerFrame` (OI-24), if U3.2.8.b.14 found no cause.
  - `StartAndRestartNeverHoldTheMainThreadOnAnyCircuit` (OI-25), only if its report shows the [known pattern](unity-u3-evidence.md#the-pause-of-oi-25-caught-once): the main thread did not run, no collection in that frame and no wait marked by Unity.
- **Always run `RaceFrameAllocationPlayTests.ARaceFrameAllocatesNothing` alone** on the build commit, one PlayMode run per case (`False` and `True`, [command](unity-u3-evidence.md#u328b6-to-12-fixes-by-unity)), also when the full run passed (Q270 A). Both must count 0 bytes; otherwise no build. After U3.2.8.b.15 a failure of this test in a full run is no longer allowed.

In the turn's own full runs before the export, Q268 A still holds for the same two tests: the only failure, passes alone, recorded. That does not use up the repeat of the export.

Any other failure stops the build and returns to the owner. The rule ends with IPA B.

**Two exceptions, build B only (owner, 2026-12-27; [evidence](unity-u3-evidence.md#u328b15-and-14-both-memory-tests)):** the bake `--check` of Newport may fail (OI-29), and three quiet runs of case `False` with 0 bytes stand in for one with 48 bytes (OI-27). Neither changes a test or the export script (Q275, Q276). **The rule ended with IPA B on 2026-12-27;** the repeat of the export was not needed.

### Visual acceptance

**Q242 A (2026-12-23) replaces the copying part of Q202 A.** Unity should look polished and professional. The web picture is a reference and the minimum, not the target.
Pictures use the same circuit, camera pose, tier (Medium) and size, web beside Unity, with the comparison helper from U3.1.4.1.

- **Must match, because it affects play:** road, kerbs, gate, barriers, obstacles, ramps, car size and position, and collision footprints. Route colours, text and controls stay readable.
- **Free to improve:** light, sky, water, materials, vegetation (its material and shading, not new models), shadows, car finish and effects. The circuit stays recognisable, its layout stays as authored, and its binding rules in `AGENTS.md` and the venue docs still apply.
- **List only** what looks worse than the web, or what differs in the first group.
- **The owner decides:** Newport from the pictures and in session B. The accepted Newport look is then the reference for the other nine circuits, which the owner accepts from pictures and on the phone. No pixel-difference threshold.
- **Not part of U3:** new scenery models. They stay in [GFX-01](newport-visual-pass.md) after U6.

### Performance budgets

Q201 A: the [Q157 limits](unity-u2-delivery.md#u21-g-gate) become U3 regression budgets at Medium. Effective FPS at least 59, p95 at most 18 ms, p99 at most 20 ms, footprint at most
400 MiB, nominal thermal state, no memory warning, cold launch at most 3 s. App size is recorded for each IPA with no limit.

### iPhone sessions

One hosted build per session. Install promptly: GitHub keeps the file for one day. Exports stay with the owner; the next Unity turn records the checker output and SHA-256 values. **Session A is recorded by the U3.2.5 turn in its first commit (Q239 A):** the ADR-0013 status by [its own table](../../adr/0013-unity-ui-framework.md#how-session-a-decides), the checker output and the hashes. If each framework fails a different point, the owner decides before that turn starts.

| Session | Checks | Measured |
| --- | --- | --- |
| A · U3.1.6 | Both UI variants with VoiceOver on and off; two pads at once; one real race. The hosted build starts on the day the owner names (Q232 A) | Frame times, touch-to-ink proxy |
| B · U3.2.10 | Full Newport path in both orientations; call or app switch during a race; sound; feel compared with the web game; **is this the look for all circuits (Q242 A), and are the new screens right (Q243)?** Medium with and without 4× MSAA: which one ships? Tap a pad as the race ends: do the results stay, and does the half second feel right (Q267 A)? Note any short freeze (OI-25) | 3 minutes of racing at Medium and one race at High; three cold launches |
| C · U3.3.6 | Each mode once; in Time Trial two laps with the ghost (easy to see, not in the way?); three or four people on one phone; close and resume a tournament; one race on Fleet and on LAX. The owner's own feedback: button sizes, the Sectors button, the closed lap when the finger lifts, finished cars that disappear (U3.3.12 to U3.3.15). Two people with the same paint: can both find their car (U3.3.23)? Does the larger Thrust pad ever cover the course or a car? It is 80 points; the course keeps 73.6 free. Note any short freeze (OI-25) | 3 minutes each on Fleet and LAX; one Newport race at Medium for the memory (OI-33) |
| D · U3.4.7 | One race on each of the ten circuits, with its shortcut or jump | Frame times per circuit; footprint over the tour |
| E · U3.6.4 | Parity checklist, VoiceOver, Collection and Challenges | 12-minute run on the slowest circuit of session D; three cold launches; Corpus, 80 of 80 |

Touch latency has no numeric limit. The owner compares the feel with the web game; a camera measurement is made only if it feels slower (U1.8 F5).

## Sequence and economy

**Turn groups (Q228 amendment).** One published claim, one non-force push after verification and one full turn-end check run: U3.1.2 + .3; U3.1.4 + .4.1; U3.2.1 + .2; UX-14.1 to .3 (layouts only, Q243); U3.2.5 + .6; U3.3.1 + .2 + .3; U3.3.9 + .10 + .11; U3.4.8 + U3.3.8 + U3.4.1; U3.4.2 + .3. Keep each ID, one focused commit and its own targeted acceptance evidence per task. Stop a group if a subtask fails; split a group into separate same-role turns if context, risk or validation warrants it. No mixed-role turns (U3.5.1 and .2 stay separate). Three planned handovers are saved compared with the former 31-turn sequence; the new capture helper stays inside the baker turn. The audit Core turn and any review-fix turns are still required. **Five hosted builds, five owner sessions and three independent review points remain unchanged.**

1. U3.1.1 → AUD-01.1.6 + AUD-01.1.2 (Netcode; these first two may swap, Q229 A) → U3.1.2 + .3 → U3.1.4 + U3.1.4.1 → U3.1.5 → **session A**
2. U3.2.1 + .2 → U3.2.3 → U3.2.4 with GFX-01.1 → layouts UX-14.1 to .3 → early review U3.2.8.a → its fixes U3.2.8.a.1 to .4 → U3.2.5 + .6 → U3.2.7 → review U3.2.8.b → its fixes .1 to .5 (UX/UI), then .6 to .12 (Unity) → .13 (UX/UI) → .15 and .14 with U3.2.9 (Unity) → **session B** (the layouts and the early review may swap places with U3.2.4)
3. U3.3.1 + .2 + .3 (done before session B, Q265 A) → U3.3.9 + .10 + .11 (Unity, done) → session B closed → U3.3.16 + .17 (Unity) → U3.4.8 + U3.3.8 + U3.4.1 (Graphics, done) → U3.3.18, then U3.3.7 with .14 + .15 (Unity, done) → U3.3.19 (Graphics, done) → U3.3.4 with .12 + .13 + .20 (UX/UI, done) → U3.3.23 (UX/UI) → U3.3.21 + .22 + .5 (Unity) → **session C**
4. U3.4.2 + .3 (U3.4.2 may start before session C, Q290 A) → U3.4.4 → review → U3.4.6 → **session D**
5. U3.5.1 → U3.5.2 → U3.6.1 → review → U3.6.3 → **session E** → U3.6.5

- **Fewer deployments:** pushes limited to `unity/Assets/**`, `dotnet/**` and `docs/**` do not deploy Pages. Most work that does deploy is gathered in U3.1.1, U3.1.2 (workflow file) and U3.1.4.
- **Hosted builds** only for a session. A failed relay transfer is rerun, not rebuilt (OI-16).
- **A session defect** joins the next Unity turn unless it blocks the milestone.
- **Audits:** a deep audit falls due 15 days after the previous one and takes a free turn between tasks. It may replace the matching **.a** review.

## Acceleration window through 2027-01-04 (Q228)

**U3.0.2 — Owner-approved planning amendment, 2026-12-23 (Q228).** The owner has additional Claude token availability until 4 January inclusive (Europe/Madrid) and requests frequent Opus 5.6 and XHigh effort for Claude models only. This is a temporary recommendation, not a requirement to use maximum effort on routine work. Use Opus 5.6 XHigh for high-risk implementation, architecture, complex integration, performance/defect investigation and Claude's independent reviews; use Opus 5.6 High for other substantive Claude tasks, including suitable work originally routed to Sonnet. Sonnet High remains an option for simple work. If the installed Claude model cannot accept XHigh, report it and use supported effort; do not make unsupported launcher claims.

**U3.0.3 — Owner instruction 2026-12-23 (Q233, supersedes the platform recommendations of Q228/Q20 during the window).** From now until 4 January 2027 inclusive (Europe/Madrid), **ChatGPT/Codex models, including any Codex helper, are reserved exclusively for independent review tasks**; Claude Code handles PM, Developer, Netcode, Unity, Graphics and UX/UI, including fixes in the owning role. Prefer Opus 5.6 frequently: XHigh for architecture, core, difficult graphics/UX, integration, optimisation and complex defects; High for other substantial work; Sonnet High may handle routine work. Codex reviews use Astra 6.3 High (or the supported High/Medium reviewer model), never XHigh. The owner explicitly authorised this one-off ChatGPT/Codex PM edit to record Q233; it is not an ongoing exception. After 4 January, revert to the pre-Q233 baseline agent allocation and ordinary task effort unless the owner extends it. Do not change scope, role ownership, task dependencies, performance or acceptance gates.

**Review independence:** keep both review subtask IDs (.a/.b), all three review points, reports and finding-fix gates. During the window, Codex independently reviews all Claude-authored changes. When the review batch has no Codex-authored implementation, use two independent Codex review turns (separate scope: core/game integration and graphics/UX, or complementary final-closure scopes); if there are Codex-authored changes, a Claude Reviewer independently reviews those changes in .b, while Codex covers Claude work. No self-review or reduction in review coverage. Fixes remain Claude implementation turns in the owning roles. The baseline review assignments resume on 5 January.

### Target dates and temporary routing

Calendar targets, not acceptance deadlines. Based on the 100 recent commits examined on 23 December (12 substantive engineering/review turns over approximately 33 hours, median claim-to-release about 65 minutes). The accelerated target allows for larger graphics work, review corrections, build availability and owner sessions; it assumes Q227 is accepted promptly. The gate passed all measured limits and the owner accepted it on 23 December (Q227 A). If dependencies slip, move dates forward rather than waive checks. Target full U3 2–3 January; 4 January is a contingency day, not an unconditional release date. No U4–U7 commitment is implied. **Q242 A and Q243 (2026-12-23) add work before session B,** and the owner accepts that the 2–3 January target may slip. The rows from 27 December on are kept as they were and are not a new forecast; the PM sets new dates after U3.2.4. **Checked 2026-12-24:** U3.2.4 and the layouts were done on the first day of their window, so the dates stay. The screens can start on 27 December only if session A is done by the 26th.

**New forecast, PM 2026-12-27: all of U3 on 6 to 7 January; session D (all ten circuits) by 4 January.** 4 January for everything is now only the best case. Basis: about 27 agent turns and four owner sessions remain (three turns before session B, about 24 after it, with three PM allocations and the fix turns that both earlier reviews needed). From 24 to 26 December the project closed three to six turns a day. At 4.5 a day that is six days without any waiting, and each of the four sessions, a stopped build (OI-15, OI-16) or an open 0-byte question can cost half a day to a day. No gate, review or session is dropped to win time. **What helps most:** session B on the day of its build (28 December, Q273), sessions C and D on the day of their build, and U3.3.1 to .3 while session B is pending (Q265 A). The rows from 27 December on are this forecast; they replace the targets of 23 December.
**Checked 2026-12-28: 6 to 7 January stays, the 7th is now more likely, and there is no reserve left.** U3.3.1 to .3 were done a day early, but the missing work found then adds two Unity turns and makes one Graphics turn larger. About 28 agent turns remain: 5 to session C, 8 to session D, 9 to the end, and an estimated 6 for session defects and PM allocations. At 4.5 a day that is a little over six days from 29 December without waiting, plus half a day to a day for each of sessions C, D and E. Session D by 4 January is still possible, also without reserve. **It assumes** session B today without a blocking defect, a source for the 48 bytes (U3.3.9) and a repeatable bake check (U3.4.8). Each day that one of them takes longer moves the end by a day, to 8 January or later. The estimate rests on turn counts, not on measured task lengths.
**New forecast, PM 2026-12-29: all of U3 on 7 to 8 January, the 8th more likely; session D by 5 January.** Session B is a day late, U3.3.16 and U3.3.17 add a Unity turn, and the feedback makes two turns larger. About 29 agent turns remain; at 4.5 a day that is a little over six days from 29 December, plus half a day to a day for each of sessions C, D and E. Session B was accepted on 29 December without a blocking defect, as assumed. **It still assumes** a cause for the stall (U3.3.16) and a repeatable bake check (U3.4.8). Each day that one of them takes longer moves the end by a day. It rests on turn counts, not on measured task lengths. The rows from 28–29 December on are this forecast.
**Checked again 2026-12-29, ninth PM turn: unchanged, 7 to 8 January.** U3.3.16, U3.3.17, U3.4.8, U3.3.8 and the work of U3.4.1 were done on 29 December, a day early for Graphics. U3.3.19 adds one small Graphics turn. Starting U3.4.2 while session C is pending (Q290 A) can save waiting time; it is not counted yet.
**New forecast, PM 2026-12-30: all of U3 on 6 to 7 January, the 7th more likely; session D by 4 to 5 January.** The screens of all modes were done on 30 December, a day before their window; U3.3.23 adds one UX/UI turn. About 21 agent turns remain: 15 planned and an estimated 6 for session defects and PM allocations. At 4.5 a day, the pace of 24 to 26 December, that is a little under five days, plus half a day to a day for each of sessions C, D and E. Session C is fixed on 1 January (Q302 A); U3.4.2 and U3.4.3 can go on around it. It rests on turn counts, not on measured task lengths, and assumes no blocking defect in session C. The rows from 30 December on are this forecast.
**From 5 January** the baseline routing returns (Q20: UX/UI and Graphics to Codex, Claude Code reviews Codex work), unless the owner extends Q233. The PM asks him on 3 January.

| Target (CET) | Task(s) / work | Temporary preferred agent / effort |
| --- | --- | --- |
| 23 Dec | U2.1-G.3 done, gate accepted (Q227 A); PM queues U3 | Owner; PM Opus 5.6 High |
| 23 Dec | U3.1.1 TypeScript reference vectors — **completed 23 Dec** | Actual: Claude Code Developer |
| 23 Dec | AUD-01.1.6 + AUD-01.1.2 Core allocations and checkpoint evidence — **completed 23 Dec** | Actual: Claude Code Netcode, Opus 5.6 |
| 24 Dec | U3.1.2 + U3.1.3 phase machine and interactive host — **completed 23 Dec** | Actual: Claude Code Unity, Opus 5.6 |
| 24–25 Dec | U3.1.4 + U3.1.4.1 universal scenery baker and repeatable capture — **completed 23 Dec** | Actual: Claude Code Graphics, Opus 5.6 |
| 25 Dec | U3.1.5 UI framework spike, IPA A — **completed 23 Dec**; U3.1.6 owner session A, planned for 25 Dec | Actual: Claude Code Unity, Opus 5.6; owner |
| 25–26 Dec | U3.2.1 + U3.2.2 drawings and cameras; U3.2.3 audio/preferences — **completed 23 Dec, in one turn** | Actual: Claude Code Unity, Opus 5.6 |
| 24–27 Dec | U3.2.4 vehicle, effects, light and GFX-01.1 sea (**done 24 Dec**); UX-14.1 to 14.3 layouts and owner approvals (**done 24 Dec**); U3.2.8.a early review (**done 24 Dec**) and its fixes U3.2.8.a.1 to .4 (**done 25 Dec**) | Claude Opus 5.6 XHigh; Codex Astra 6.3 High for the review |
| 26 Dec | U3.2.5 + U3.2.6 screens, U3.2.7 integration, U3.2.8.b review — **completed 26 Dec**; answers and allocation 27 Dec | Actual: Claude Code UX/UI, Unity and PM, Opus 5.6; Codex review |
| 27 Dec | U3.2.8.b.1 to .5 UX/UI fixes and U3.2.8.b.6 to .12 Unity fixes, U3.2.8.b.13 — **completed 27 Dec** | Actual: Claude Code UX/UI and Unity, Opus 5.6 |
| 27 Dec | U3.2.8.b.15 and .14, U3.2.9 IPA B — **completed 27 Dec** | Actual: Claude Code Unity, Opus 5.6 |
| 28 Dec | U3.3.1 + .2 + .3 logic — **completed 28 Dec**; **owner session B (Q273)** | Actual: Claude Code Unity, Opus 5.6; owner |
| 29 Dec | Session B recorded, U3.3.9 + .10 + .11 — **completed 29 Dec**; the owner's verdict on session B (Q282) — **given 29 Dec** | Actual: Claude Code Unity, Opus 5.6; owner |
| 29 Dec | U3.3.16 stall test, U3.3.17 iPhone memory and long frames — **completed 29 Dec**; U3.4.8 bake check, U3.3.8 ghost car — **completed 29 Dec**; U3.4.1 Fleet and LAX — **completed 29 Dec**, pictures accepted (Q287) | Actual: Claude Code Unity and Graphics, Opus 5.6 |
| 29–30 Dec | U3.3.18 closing crash and U3.3.7 modes connected, with U3.3.14 + .15; U3.3.19 textures; U3.3.4 modes UI with U3.3.12 + .13 + .20 — **completed 30 Dec** | Actual: Claude Code Unity, Graphics and UX/UI, Opus 5.6 |
| 30–31 Dec | U3.3.23 player numbers — **implemented 30 Dec** ([record](unity-u3-evidence.md#u3323-player-numbers-over-the-cars)); then U3.3.21 + .22 and the code of U3.3.5 — **implemented 31 Dec** ([record](unity-u3-evidence.md#u3321-u3322-and-u335-the-export-limit-the-shared-race-and-three-circuits)) | Claude Opus 5.6 High |
| 1 Jan | IPA C and owner session C, on the same day (Q302 A) | Claude Opus 5.6 High; owner |
| 1–2 Jan | U3.4.2 + U3.4.3 remaining seven venues | Claude Opus 5.6 XHigh |
| 2–4 Jan | U3.4.4 circuit registry and sound; U3.4.5.a/.b reviews. **4 January is the end of the Q233 window** | Claude Opus 5.6 High; Codex Astra 6.3 High |
| 4–5 Jan | Accepted fixes, U3.4.6 IPA D, owner session D | Owning roles; owner |
| 5 Jan | U3.5.1 progression, U3.5.2 Collection and challenges UI | Unity: Claude Code; UX/UI: baseline (Codex) unless Q233 is extended |
| 5–6 Jan | U3.6.1 accessibility and layout; U3.6.2.a/.b reviews (AUD-01.2, due 6 Jan, may replace .a) | Baseline; each agent reviews the other |
| 6–7 Jan | Accepted fixes, U3.6.3 IPA E, owner session E, U3.6.5 decision | Owning roles; owner decides |

### Delivery discipline

- Keep the venue baker general (no ten independent scenery reimplementations). The U3.1.4 stop rule, all original mandatory parity, capture acceptance and performance budgets continue to apply.
- Prepare the next owner's install instructions, scenario checklist and export names during the relevant build turn. Reuse unchanged evidence and bounded logs, run targeted checks during work and the full applicable end-of-turn/IPA gate. Do not waive tests, reviews, commits, physical sessions, F10, Q216 zero-allocation checks or any other requirements to meet a date.
- Agents remain strictly sequential on published main; owner physical checks may overlap only where the current queue permits. Use the next eligible turn promptly; don't start dependent work before acceptance or switch roles mid-turn. Named exceptions while session A is pending: U3.2.1 to U3.2.4 (Q232 A), the early review U3.2.8.a (Q241 A), its fixes U3.2.8.a.1 to .4 (Q254 A) the layouts UX-14.1 to 14.3, which contain no code (Q243), and, while session B is pending, U3.3.1 to U3.3.3 once IPA B is built (Q265 A, done 28 December).
- At each milestone handoff, record actual completion and risk to the next date; PM revises dates when evidence changes. No graphical degradation is accepted for schedule convenience: any allowed differences still require Q202 owner acceptance. New graphics and UX designs beyond Q242 A and Q243 stay after U6.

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
| Unexplained iPhone readings from U2 (300 ms stall, slow replay after export) | Seen again in play | Examined in the audit and still unexplained ([checks to run if they return](../../reviews/2026-12-22-codex-audit-01-1.md#u2-evidence-and-residual-risk)); warm-up in U3.2.7 and slow-frame records in every export |
| Web game changes during U3 | Parity target moves | Web fixes only for defects; each rule change re-records U3.1.1 vectors |

**Open issues:** OI-15 and OI-16 can delay a hosted build and keep their recorded responses. OI-8 and OI-12 to OI-14 concern the web client or server and do not affect U3. OI-19 and OI-20 can stop the Pages deploy of any U3 turn whose push is not limited to `unity/Assets/**`, `dotnet/**` and `docs/**`; they say nothing about the Unity work itself.

**Effect on later packages:** NET-03.2 needs the interactive session (U3.1.3) and its two-iPhone test benefits from U3.2. NET-03.1 does not depend on U3. U5 receives the iPad check, save transfer,
IOS-02, audio rights, hardware keyboard and pointer support (Q204 A) and any VoiceOver work beyond the Q203 A minimum.

## Amendment from the audit (AUD-01.1.1.3 and AUD-01.1.5)

**Accepted by the owner 2026-12-23 (Q216 A, Q218 A)**, from findings F3 and F7 of the [audit](../../reviews/2026-12-22-codex-audit-01-1.md#findings). [Questions as asked](../PROGRESS.md#questions-q215q220-as-asked). The milestones, budgets, hosted builds and
iPhone sessions did not change. The ownership table and the rows U3.1.2, U3.1.3, U3.2.7, U3.2.9, U3.4.6 and U3.6.3 above include the accepted text.

### Memory allocation while racing (F3, Q216 A)

Until 2026-12-23 the race step in `Core/Simulation/LocalRace.cs` created 14 scratch arrays on every tick, plus lists and text keys. The approved U3.2.7 asked for no allocation while the files responsible were closed.

- **Rule:** after one warm-up race, the racing loop makes **no managed allocation per frame**: input, race step, CPU drivers, events, camera, HUD, effects and sound.
- **Not counted:** line compiling and CPU planning before the race, menus and results, and diagnostics or export when they are on. Each is named in the measurement.
- **Who:** the Core turn below removes the race-step part; U3.2.7 proves the whole loop.
- **The iPhone gate runs before this change,** on an app that still allocates. F3 closed on 2026-12-23 with AUD-01.1.6's [evidence](../../benchmarks/2026-12-23-aud-01-1-6-allocations.md).

### Core turn (AUD-01.1.6 and AUD-01.1.2)

Netcode · Claude Code Opus High (Opus 5.6 XHigh during the Q228 window) · one turn, one commit per task. **After the owner accepts U2.1-G and before the turn with U3.1.2 and U3.1.3.** Not earlier: an app change before the gate would need a new gate build. Not part of U3's own
file ownership; `Core/**` stays closed to the U3 roles.

| ID | Work and files | Exit gate |
| --- | --- | --- |
| AUD-01.1.6 (F3) | Measure first, by source: contact scratch arrays, lists, pair keys, events, CPU drivers, host. Then reuse buffers that belong to one race. `DrainEvents()` keeps working for the race host and the NET-03.1 room. `Core/Simulation/**`, `Core/Host/**`, other `Core/**` files only if the measurement names them; `dotnet/RoadsterRace.Core.Tests/**`, `dotnet/RoadsterRace.Divergence/**` for the probe. | Same-PC figures before and after, by the audit's method (before: 6,646,024 B easy, 6,833,104 B normal, 6,779,608 B hard per warmed Tahoe race); 0 B per warmed tick, or the remaining source is returned to the owner with its size. A Unity Profiler capture of a warmed four-car Tahoe race in the Editor shows the same for the race step, with warm-up and diagnostics identified. All 80 races match on x64, arm64 and in the Editor; contact, grid and checkpoint tests pass; two races run at once give the same hashes as alone. **Met 2026-12-23** (`6419e0d`, [report](../../benchmarks/2026-12-23-aud-01-1-6-allocations.md)) |
| AUD-01.1.6.1 | Live standings without allocation, for the race HUD: `RaceStandings.Fill` writes the places into an array the caller keeps. Added with the owner's approval in this turn, because `Core/**` closes again for U3 and U3.2.7 would have met the same conflict. | 0 B on every tick; the same places as `Standings()` in all 80 races. **Met 2026-12-23** (`3c93bb8`) |
| AUD-01.1.2 (F4) | Label the raw `Snapshot()` and `Restore()` as the version 1 comparison data, not a resumable state: they leave out the CPU drivers' pace. Solo races continue only through `CompactCheckpoint`. Correct the same claim in the [NET-02.3.3 report](../../benchmarks/2026-12-22-net-02-3-3-determinism.md#decision-ordinary-floats). `Core/Simulation/LocalRace.cs` (comments), `dotnet/RoadsterRace.Core.Tests/**`, that report. | A test restores the three Tahoe Solo races at tick 201 through the compact checkpoint and gets the recorded hash at tick 202: easy `d3a56643ab30ea5b`, normal `41b34137dfcbb8a2`, hard `75cde3db234d8d3d`. State hash version 1 is unchanged. **Met 2026-12-23** (`aef37e7`) |

AUD-01.1.2 does not reopen the ordinary-floats decision (Q189 A): the audit confirms that every recorded race matches tick by tick. OI-18, which held the warning, is closed. Checks: `dotnet test`, the 80-race corpus on both CI architectures and in the Editor, EditMode and PlayMode,
`git diff --check`; no `pnpm` checks, because only `unity/Assets/**`, `dotnet/**` and documentation change (as in Q200 A).

### Review fixes (F7, Q218 A)

Before U3.2.9, U3.4.6 and U3.6.3, each role fixes the accepted findings in its own files, in its own turn. Then the Unity role integrates, re-verifies and builds the IPA. A role without accepted
findings takes no turn. The PM gives these turns subtask IDs when the review is filed. For U3.2.8.a these are [U3.2.8.a.1 to .4](#review-fixes-u328a1-to-4), all Unity.

**Checked for AUD-01.1.5 (2026-12-23):** every tracked file in `unity/` and `dotnet/` falls to exactly one owner in the table and its notes. Two sample findings can be assigned without crossing it: a clipped pause button goes to
UX/UI (`Runtime/UI/**`) and a wrong barrier colour to Graphics (`Art/Venues/**`), then Unity integrates. The clean build and the test discovery were proved in [U3.1.2](unity-u3-evidence.md#u312-app-shell-and-phase-machine), so F7 is closed (2026-12-23).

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

Q228 (owner's direct instruction, 2026-12-23; temporary platform routing superseded by Q233): the temporary acceleration window above is approved, including the same-role groups, reproducible visual captures, and frequent Opus 5.6/XHigh **for Claude only** through 4 January. Q199–Q204, Q216 and Q218 quality gates remain in force.

Q229 A and Q232 A (2026-12-23): U3.1 is queued. The build for session A waits for a day the owner names, and U3.2.1 to U3.2.4 may go ahead meanwhile; U3.2.5 still waits for the framework choice. [Decisions](../DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)

Q236 A, Q237 A and Q238 A (2026-12-23): file exception and water scope for U3.2.4 ([details](#u324-in-detail)), and U3.2.5 + U3.2.6 queued behind session A. [Decisions](../DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)

Q233 (owner's direct instruction 2026-12-23): ChatGPT/Codex models for independent reviews only through 4 January inclusive; Claude Code for all other project tasks. Record as U3.0.3 and resume normal routing on 5 January. The owner authorised this one-off Codex PM documentation amendment only.

Q239 A to Q243 (2026-12-23): files for the screens turn, the test scene, an early review, a better look than the web with Newport first, and new layouts for Home, setup and results. Q242 A and Q243 replace the copying rule of Q202 A and the water limits of Q237 A. [Decisions](../DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)

Q253 to Q256 (2026-12-24, all as recommended): the stage screen, the fixes of the early review before session A, the web camera left as it is, and three files outside the PM role. [Decisions](../DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)

Q261 (2026-12-25): UI Toolkit accepted (ADR-0013) and session A closed with its limits. [Decisions](../DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)

Q263 A to Q266 (2026-12-27): the pads move to the safe edge, files for the fixes of U3.2.8.b, U3.3.1 to U3.3.3 may start once IPA B is built, and session B on 28 December, moved to the 27th by Q272. [Decisions](../DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)

Q267 A, Q268 A and Q269 A (2026-12-27): the results ignore touches for half a second, a rule for two unreliable tests at IPA B, and test files for the follow-ups. [Decisions](../DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)

Q273 and Q274 A (2026-12-27): the two unreliable memory tests come before IPA B, both by Unity; the rule for IPA B is corrected. [Decisions](../DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)

Q275 to Q279 (2026-12-27 and 28): exceptions for build B and for the turn of U3.3.1 to U3.3.3, each used once, and two lasting differences from the web. [Decisions](../DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)

Q258 A and Q260 (2026-12-25): U3.3.1 to U3.3.3 may start early if session A is late, and Newport's look is accepted for now. [Decisions](../DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)

## After approval

The answers are recorded, and the role files and [tool routing](../../ai/tool-routing.md) follow Q200 A. U3.1.1 to U3.1.6 are queued since 2026-12-23 (Q229 A), and U3.2.4 to U3.2.7 since the same day (Q238 A, Q239 A). Later milestones enter the
[Next queue](../PROGRESS.md#next-queue) one at a time.
