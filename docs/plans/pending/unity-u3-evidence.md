# U3 · verification records

Evidence for the [U3 delivery plan](unity-u3-delivery.md) tasks, oldest first. U3.1.1 has its evidence in the
[vector README](../../../fixtures/native/README.md).

## U3.1.2 App shell and phase machine

Implemented and verified 2026-12-23 by Claude Code (Unity), `a26cbf1`. Automated evidence only, no iPhone.

- **Phase machine.** `Game/Flow/`: the 18 offline phases of the web plus Diagnostics and Error. The allowed changes come from the web's
  `setPhase` calls and their guards, without the online paths. Error can be reached from every phase and is never left. The test goes through
  every reachable state with all 20 targets, so each allowed change passes and every other one is refused.
- **App split.** `BootstrapInfo` is the composition root and keeps its GUID and public members; its former work is in `Runtime/App/`. The scene file
  did not change, and the app still opens on the test scene, in Diagnostics.
- **Unity.** EditMode 147, PlayMode 26, with Tahoe Live and Corpus among them. Clean import and iOS export `hybrid-7qh03h21`: 0 errors, 0 warnings,
  archive SHA-256 `ac7016270c89bca197e62bcfcd826f44fe76319ec44191f8aae702fbddb7910f`.
- **.NET workflow.** It also watches `Game/**`, `fixtures/native/**` and the race packs. Each test project writes its own report; a missing report and a
  report with no tests were both refused in local controls.
- **Linux.** [Run 51328291596](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51328291596) on `a34a1e4` passed on x64 and arm64. Each uploaded report holds three test files: Core 95, Game 13 and
  Room 176 tests, all passed, with the 34 played Solo races among them.
- **A change in `Game/` alone.** `5384b86` changes one comment there. It started [the Linux tests](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51329419915) and nothing else: no Pages deploy and
  no IPA. It passed.

## U3.1.3 Interactive race session

Implemented and verified 2026-12-23 by Claude Code (Unity), `b5ac6b2` and `a34a1e4`. Automated evidence only, no iPhone.

- **Same races.** The 34 `solo-u2` races, played through the press entry for people, give the recorded hash at all 75,083 compared ticks (393 presses), on
  Windows .NET and in the Editor. The recordings hold some presses after the person's car has finished; the session refuses exactly those.
- **Pauses.** Pausing at tick 90 (in the starting ghost), with a recorded press waiting, and in the middle of a race changes no hash.
- **Tests catch faults.** Six deliberate faults in the session were all caught; one of them needed a stricter pause test first.
- **Memory.** 0 allocations in 2,011 warmed session ticks; 20 deliberate ones were counted as the control.
- **Main thread.** On all ten circuits, line, race, countdown, 300 ticks, restart, countdown and 300 ticks again. The longest time between two frames:

| Longest frame, ms (limit 16.7) | Editor, 3 sessions | Windows player, 3 sessions |
| --- | --- | --- |
| Compiling the line | 9.1 | 5.5 |
| Planning and building the race | 9.2 | 3.1 |
| Restart | 0.5 | 3.1 |
| Countdown | 0.5 | 1.3 |
| 300 ticks (racing) | 14.8 | 13.0 |
| Garbage collections seen per session | 4 | 127 to 135 |

- **Parity rows PAR-080, PAR-081 and PAR-083:** the played session repeats the recorded Solo races that cover them (physics, contact and ghost, CPU drivers); no iPhone check. The parity matrix is not changed in this turn.
- **Clean import and iOS export.** Run `hybrid-uzsm4bf8` on `a34a1e4`: EditMode 149, PlayMode 29, iOS export 0 errors and 0 warnings, archive SHA-256
  `d9b593a5ea88fa52bb6aa994025e3e75201b9288baaa84c6e2379d4e22ee3083`. The PC ran low on memory near the end of the iOS stage, so that stage alone was repeated in
  the same run folder with the exporter's own functions and checks, after both test stages had passed.

### The 20 ms stall and its cause

The first clean export of U3.1.3 failed on one frame of 24.8 ms while a line was compiled. It was a real fault, not an Editor effect:

- A built Windows player showed it too, once per session, in the first line (19.5 and 24.2 ms). Later collections took 1 to 3 ms there.
- **Cause:** the first garbage collection after a thread with an 8 MB stack starts stops every thread for about 20 ms. The compiler plays no part:

| Thread, three rounds each, Windows player | First collection |
| --- | --- |
| 8 MB stack, compiling | 19.6, 21.3, 21.2 ms |
| 8 MB stack, only allocating | 19.8, 20.0, 20.3 ms |
| 1 MB stack, compiling | No frame over 4.1 ms |
| 1 MB stack, only allocating | No frame over 4 ms |

- **Fix (`a34a1e4`):** the worker has a 1 MB stack.
- **Stack needed: under 128 KB**, measured in the Windows player. With 897 KB of the 1 MB used up first, all 186 recorded lines of the ten circuits still compile and
  the 34 Solo races are planned and built; with 960 KB used up first the stack overflows. Asking for a smaller stack proves nothing on Windows: a thread asked to have
  128 KB could use 402 KB. The commit message's "on 128 KB" came from such a run; this measurement replaces it.
- **The test** moved from EditMode to PlayMode, because Unity spreads a collection over real frames. Its last stage always measures two collections during
  compiling: three earlier passes contained none and proved nothing. In the three player runs the first line of the session contained collections too.
- **Not known:** whether the iPhone has the same stall, and how much stack IL2CPP code needs there. The Corpus run (`CorpusRunner`) keeps its 8 MB stack;
  it is a diagnostic.

### For the tasks that build on it

- A pause drops a pad press that has not reached a tick, as on the web.
- Done in U3.1.5: `RaceRunner` has its pads and shows the cars.
- Leaving Diagnostics stops the test scene's update, so a running Corpus would no longer be polled. The test buttons of U3.1.5 do nothing while a Corpus runs; a later screen needs the same guard.
- Rotation does not pause a race yet (U3.2.7). The web's pause after a 0.5 s render delay is not ported (PAR-032 stays open).
- Preparing a Solo race takes up to 3.2 s in the Editor on Capitan Yosemite and under 1.2 s on the other circuits. A screen can plan the rivals
  earlier, while the player draws or looks at the preview.
- **Capitan Yosemite is the heaviest circuit:** 300 racing ticks take about 1.4 s in the Editor, against 0.1 to 0.5 s on the others. Check it on the phone, for
  example with Stats › Corpus; the steps of session A do not include it. Core is closed here, so any speed-up belongs to Netcode.
- Tahoe Live is excluded from the 16.7 ms limit: it is a diagnostic that plans on the main thread.

## U3.1.4 General venue baker

Implemented and verified 2026-12-23 by Claude Code (Graphics), `8717421`, `f515eaa` and `c83db01`. Automated evidence on this PC only, no iPhone.
How to run it and how to add a circuit: [Unity README](../../../unity/README.md#baked-venues-u314).

- **Method, changed from the plan row.** The plan said to run `buildScenery` in Node. The bake opens the real game in the installed Chromium instead and reads
  the finished scene, because Node has no canvas and no graphics card: signs and painted ground exist only in a browser.
- **The three gaps of the stop rule are solved.** Late props: the bake waits until the game has nothing left to load. Canvas pictures: read back from the graphics card.
  Movement: water, surf and three boats, each checked against the live game at five moments.
- **Same scenery as the web.** Unity has 40 meshes with 171,921 triangles. [`visual-compare`](#u3141-web-and-unity-side-by-side) reads the parts from the running
  game itself, not from the bake, and refuses a pair unless every name, material and triangle count matches.
- **Colour.** The first version left out the sheen of sun and sky, and Unity's road was darker than the web's: 69 against 86 of 255. Switching the sheen off in the web game
  gave 66 there, which proved the cause. `c83db01` adds it. In nine patches of the course view, road, sand, lawn, roof, water and shallows are now within 6 steps of the web.
- **Collision.** `VenueTests` finds a visible point at each corner of the four barrier footprints, and something visible inside each one that is as high as its barrier. In the garden and at the
  apex that point can be ground, a plant or the clubhouse, so the test does not prove the walls themselves. That the walls are right follows from the part and triangle match and the pictures.
- **Repeatable.** `--check` passed twice in a row. After one changed bit in `Venue.bytes` it named the file and ended with an error.
- **Tahoe is unchanged:** the picture is the same in every pixel as before the change.
- **Windows player** (on the code of `8717421`): built and looked at. Pictures, shadows, water and surf are drawn; no error in its log.
- **Clean import and iOS export.** Run `hybrid-zaie95vx` on `c83db01`, the last code commit: EditMode 153, PlayMode 30, iOS export 0 errors and 0 warnings, archive SHA-256
  `b53b3abd339691d4a54bb625a0c8b4b61cec3f75169ce4bc8a0d8cc5459fcb31`. An earlier run on `4691402` passed the same tests and gave one shader warning, for Metal and for Windows: an opacity just
  above 1 could have given broken pixels. `f515eaa` fixes that.
- **Not repeated after `f515eaa` and `c83db01`:** the Windows player. The new shader does compile for Metal and Windows without a message.
- **Two PlayMode tests failed in an Editor that was already open** and passed in both clean runs:
  - `StartAndRestartNeverHoldTheMainThreadOnAnyCircuit` failed all seven times (17 to 24 ms, limit 16.7), three of them with the new scenery hidden, so the scenery is not the cause.
    That Editor had been open for hours; whether that is the cause was not tested. Judge this test in a clean run.
  - `TheLaunchIsReadyOnceAtTheFirstSceneFrameAfterTheSplash` failed once in the full run and passed twice when its class was repeated. The cause is not known.

**Left out of the bake, with the reason:** 24 car meshes (`VehicleView` draws the car), 6 race effects (U3.2.4), the lap ghost (U3.2.2), 3 parts of the drawing start zone
(the app draws its own) and 3 route markers (U3.2).

**Still different from the web, for U3.2.4:**

- No reflections on water, shallows, wet sand, metal rails and glass. The water looks flatter.
- The pale shallows around the island and islets, and the surf lines, are stronger, above all from a low camera. See-through surfaces match over the ground they normally cover, not everywhere.
- No cloud shadows, soft baked venue light, sky, bloom or vignette.
- The arrows that Unity had painted on the road are gone, because the web has none.

| This PC, Editor, Medium, four cars | Before | After |
| --- | --- | --- |
| Newport: load, median ms | 32.5 | 5.8 and 6.0 |
| Newport: frame, median and p95 ms | 16.68 / 17.14 | 16.68 / 17.24 and 16.63 / 17.24 |
| Newport: draw calls, with shadows and cars | 63 | 110 |
| Newport: triangles drawn, with shadows and cars | 213,719 | about 367,350 |
| Tahoe: draw calls and triangles | 57 / 441,367 | 57 / 441,367 |

The frame figures only show that 60 Hz is held on this PC. The load figures are for a circuit whose pictures are already in memory; the first load was not measured apart.

### What the other circuits need

`venue-bake.mjs all --report` reads all ten. Newport, San Diego Fleet and LAX are committed.

| Circuit | Meshes | Triangles | MB | Before it can be baked |
| --- | --- | --- | --- | --- |
| Newport Island | 40 | 171,921 | 12.4 | Done |
| Golden Gate | 30 | 301,722 | 10.8 | Nothing |
| Grand Canyon | 11 | 500,406 | 20.2 | Nothing |
| LAX | 10 | 77,732 | 2.8 | Done (U3.4.1) |
| San Diego Fleet | 9 | 88,692 | 3.1 | Done (U3.4.1) |
| Launchsite | 26 | 336,130 | 13.5 | Describe the rocket vapour |
| Santa Monica | 32 | 214,133 | 13.2 | Describe the ocean, surf, wheel and coaster |
| LA nights | 29 | 153,024 | 10.5 | Carry a third light (`night-car-fill`) |
| Snowy Tahoe | 24 | 239,387 | 7.8 | Describe the lake, chairs and snowfall; exclude the loading ground |
| Capitan Yosemite | 18 | 670,673 | 17.2 | Describe the canoes, creek, falls, basin, ripples and mist; exclude the loading ground |

- **Size:** all ten come to about 111 MB in the repository. Each circuit has its own copy of the pictures it shares with others, such as the asphalt. [U3.4.1](#u341-san-diego-fleet-and-lax) decided not to share them.
- **Memory (U3.4.4):** `VenueScene` destroys its meshes and materials with the circuit. Its pictures stay loaded until Unity's `Resources.UnloadUnusedAssets` is called.
- **Draw calls (U3.2.7):** 110 is within the web's target of 150 for four cars. The iPhone has not been measured with it.
- **Reduce Motion:** `VenueMotion.ReducedMotion` holds all scenery still. No screen sets it yet.

## U3.1.4.1 Web and Unity side by side

Implemented and verified 2026-12-23 by Claude Code (Graphics), `4691402`. [How to run it](../../../unity/README.md#web-and-unity-side-by-side-u3141).

- **Repeatable.** Two complete runs, each opening and closing its own Editor, gave the same metadata for all eight pictures, and the picture files are identical too.
- **Faults are refused** with an error: a missing picture, a picture of another view, a blank one and one with moving or different scenery. 19 tests cover the rules.
- **Views:** three of Newport and one of Tahoe, at Medium. Drawing and racing views are refused until Unity has those screens (U3.2).
- **Pictures for the owner**, on this PC only: `artifacts/visual-compare/after/`. `*-pair.png` shows web beside Unity, `*-against-before.png` also the Unity picture from before.

## U3.1.5 UI framework test

Implemented and verified 2026-12-23 by Claude Code (Unity): `f0cd3b1` (OI-21), `bfdac1f` (pads and cars), `6e17373` (named runs in the export), `2ad242b` (both variants), `08e31bc` (fair comparison) and `24158e2` (a test).
Automated evidence only: no iPhone, no VoiceOver. Choice: [ADR-0013](../../adr/0013-unity-ui-framework.md), Proposed. Owner steps: [session A](../../../unity/README.md#owner-iphone-session-a-u316).

- **A played race.** `RacePads` gives Thrust and Hop a finger each, `RaceView` moves the cars. Two simulated thumbs held both pads at once, each press counted once, and lifting one left the other held.
- **Two variants of the same pages**, setup list, race display, pause and results, around a real four-car race. The same choices gave the same race time in both, 00:20.11.
- **Simulated touches, in both variants:** a drag scrolls and chooses nothing, a tap chooses, a race ends normally after an interruption, Race again works, the pause button works with a thumb on a pad, and nothing of the
  framework is left after closing.
- **iPhone sizes.** Six models from SE to 16 Pro Max, both orientations, text at 1, 1.35 and 2 times: every control inside the safe area, at least 44 points, none over another, and the last one can be scrolled into view.
- **Screen reader.** With Unity's screen reader switch forced on, every item has a label, the right state and position, and can be activated. A thumb that is also reported as an activation counts once. What VoiceOver
  really says is unknown until session A.
- **Garbage while racing** ([numbers](../../adr/0013-unity-ui-framework.md#what-was-compared)). Our page code and UI Toolkit: none. uGUI: only a text copy that TextMesh Pro makes in the Editor. What is left, 752 bytes per
  frame, comes from the older test overlay (`OnGUI`, 736) and the diagnostics recorder (16). The test scene stays until U3.6.3 (Q240 A, corrected 2026-12-23), so U3.2.7 makes sure that nothing with `OnGUI` runs during a race.
- **80 recorded races in the Editor:** 0 divergences.
- **Clean import, all tests and iOS export** on `24158e2` (`hybrid-87toor0s`): EditMode 157, PlayMode 47, none failed or skipped. Archive SHA-256 `7ceff1d978f49efeefd19939708d64b4e6255b89862bc45a95991499d007f01b`.
- **Hosted build.** [Run 51404311056](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51404311056) turned that export into the unsigned app in 12 minutes, after the harmless transfer check (run 51404023960).
  `evidence.txt` ends with `result: PASS`; IPA SHA-256 `9fc001ca60989e0525bc9901baa2ebb248862eda38818d5145ef7e5684703474`, 64.1 MB. It is on the owner's PC, and the temporary draft and exchange files on GitHub are deleted.
- **Windows app, both variants** (a throwaway build of the same commit with a script that taps, 440 x 956): list, race and results are drawn and react to touches, both pads were held at once, the race took 00:19.28 in both,
  and its log has no error. It shows that nothing works in the Editor only; it says nothing about iOS.
- **Frame data in the export:** both races (28.5 s each) and both lists, measured only while they scroll, have times under the names that the owner's check reads. Frame times shown on the display exist only on the iPhone.
- **Other checks** on `24158e2`: `pnpm typecheck`, `pnpm test`, `pnpm build`, `newport.mjs --check`. On `2ad242b`: `dotnet test` 284 and the 80 races; no `Core` or `Game` file has changed since.
- **Pictures.** Every page of both variants was looked at in portrait, and the list and the race also in landscape. They are not in the repository.

### Found on the way

- **START RACE could stay grey.** If the recorded line was read while the page was still being drawn, nothing drew the button again. A full test run showed it; a test now repeats it every time, and it is fixed.
- **uGUI's font had no accented letters**, so "José" in session A would have failed uGUI for our font. It now has 315 letters. Nine rare ones are missing in Barlow itself.
- **My first garbage comparison was wrong.** It saw only the start of a frame. A control with deliberate garbage exposed it; the ADR's numbers come from Unity's profiler.
- **Both frameworks ignore touches without focus.** In a test process, or when another window is in front, their tests failed although the app was right. The tests now let those touches through. A race still pauses when the
  Editor loses focus, so do not click elsewhere while Play mode tests run in an open Editor. The 180 s timeout of `AFullRaceWithAnInterruptionAndARestartRepeatsTheRecording` in one such run probably came from that; it passed in the rehearsal without a window.
- **Cars beside the track while the tests run are expected.** `StartAndRestartNeverHoldTheMainThreadOnAnyCircuit` races on all ten circuits with Newport's scenery loaded, so the other nine races are drawn beside its
  road and follow their own hills. Played races show their cars since `bfdac1f`. In the app only Newport can start one. The owner saw it and decided to leave it (2026-12-23).
- **Not in session A:** racing speed on Capitan Yosemite, the heaviest circuit. The note above still stands.
- **Runs that failed before the clean one.** In an open Editor 31 of 45 passed and without a window 37 of 47, both mainly for the lost focus above. One export was stopped because the PC had too little memory; it
  went through after iCloud Photos (4.35 GB) was closed. The next gave 45 of 47: a test read the runs that earlier tests had left in the diagnostics record. It now reads only its own.

## U3.1.6 iPhone session A

**Closed 2026-12-25 with the owner's conditional approval (Q261); [ADR-0013](../../adr/0013-unity-ui-framework.md#result-of-session-a-2026-12-25) is accepted: UI Toolkit.** iPhone 16 Pro Max, iOS 27.2.1. Not a performance certificate: session B measures the real screens.

**Reported by the owner.** The app check printed `True` and `result: PASS`, and the app installed. In both frameworks: drawing, list scrolling, accented name, both pads at once, end of the race, larger text, both orientations and turning the phone, VoiceOver navigation, states, scrolling and direct touches on two pads. Activating a pad through the screen reader worked in UI Toolkit and only partly in uGUI. No real difference in speed.

**Which app.** The exports say `unity-0.1.0-1cac3de2`. That is the start of `build-guid` in `boot.config` inside the verified app of commit `24158e2` (IPA SHA-256 `9fc001ca…3474`, hashed again), so they come from that app; it is not a commit hash.

**Checker** ([README](../../../unity/README.md#owner-iphone-session-a-u316)), with its folder and file names changed to the owner's; runs of 0 ms left out:

| File | Run | Laps | Seconds | fps | p95 | p99 | Over 20 ms | Peak memory, MiB |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| stats1 | UI Toolkit list | – | 16.32 | 59.9 | 17.073 | 18.332 | 2 | – |
| stats1 | UI Toolkit race | 3 | 55.95 | 60 | 17.276 | 17.870 | 2 | 384.5 |
| stats2 | uGUI list | – | 6.35 | 57.3 | 17.204 | 21.749 | 4 | – |
| stats2 | uGUI race | 3 | 54.38 | 60 | 17.412 | 18.234 | 0 | 351.9 |
| stats2 | uGUI list, second time | – | 2.67 | 59.9 | 17.416 | 18.026 | 0 | – |
| stats3 | UI Toolkit list, VoiceOver | – | 0.75 | 60 | 16.853 | 17.366 | 0 | – |
| stats3 | UI Toolkit race, VoiceOver | 2 | 123.25 | 60 | 17.382 | 18.298 | 9 | 375.3 |
| stats4 | uGUI list, VoiceOver | – | 0.70 | 60 | 17.076 | 17.997 | 0 | – |
| stats4 | uGUI race, VoiceOver | 2 | 46.95 | 60 | 17.768 | 18.707 | 7 | 367.8 |

SHA-256 (the files stay with the owner):

- `stats1.json` `b24beb32d7a7285f3f9a2cbd574c25017dbef556294dbbf533063821afd7e205`
- `stats2.json` `855df2ecfe1d51080cbe0312723569bfffa7ff8d02b2c771b275c7a687bce25b`
- `stats3.json` `dddc11d24190c54ea63651874d5dec00b7e3ac3aaeeaa9a6573922f53f4af768`
- `stats4.json` `92ef064f0d7408391abd344aa2d9b8fdf9225b326fe9cce71cb336df35f102df`

**Also in the files.** Thermal state nominal in every reading, no memory warning, Low Power Mode off, no stall over 100 ms, 106 to 111 draw calls, GPU p95 at most 6.8 ms. Touch to ink (`stats1`, 11 strokes, a CPU-side proxy): median 19.8 ms to the line, 21.5 ms to the end of its frame. Two figures for session B to watch:

- **First stable frame** (`first-stable-frame.mjs`): 2,984, 3,032 and 3,081 ms. Two of three starts are over the 3 s budget (Q201 A).
- **Memory:** 401.9 MiB at most, in `stats1` outside the race, against a budget of 400 MiB.

**Limits, accepted by the owner.** Lists and races of unequal length; every list shorter than the 20 s asked for. Only `stats1` has drawing strokes. `stats4` repeats the five runs of `stats3` (same start, same figures), counted once here. Races measured in portrait only. Memory allocation is not in the exports. The owner's iPhone text size was not set back during the session.

**Defect, in both frameworks:** the player's car stays grey whatever paint is chosen. Cause not verified; [U3.2.7](unity-u3-delivery.md#carried-into-u327) finds and fixes it before session B.

## U3.2.1 Drawing a lap

Implemented and verified 2026-12-23 by Claude Code (Unity), `1a92f9b`. Automated evidence only, no iPhone.

- **Same answers as the web.** All recorded drawing vectors match bit for bit: the state after every call, sectors, sector count, Example line, cut-off lines, ramp warnings and the
  table behind them. Every U0.4 drawing gives the recorded accept or reject and message.
- **One intended difference (`PAR-071`, Q58 A, Q234 A).** A rejected line that ran backwards for at least a quarter of the lap says "Draw the way the big arrows in the start box point. Try the
  other direction.", also in phone sectors. The web gives another reason, or none in phone sectors. A line that only starts backwards keeps the web's message.
- **No second copy of the rules.** `Core/Host/DrawingQueries.cs` is the one new file in Core. It answers with the closed code's own gate, course and constants.
- **Do the tests notice a fault?** Five faults put in on purpose: three were found, one showed a gap that a new test closes, one changes nothing that can be observed.

## U3.2.2 Camera and framing

Implemented and verified 2026-12-23 by Claude Code (Unity), `a23da98`. Automated evidence only, no iPhone.

- **Race camera.** All 82 recorded vectors within 1e-9: pinch, buttons, wheel, reset, shared view of several cars.
- **Fixed view.** Compared with 50 views read from the running web game (35 of them phone sectors): phone cameras within 1 mm, touches on the road within 2 cm. At 1366 x 1024 the web's own camera is
  up to 0.14 m off, because the browser rounds the size of the picture.
- **iPhone sizes, Editor only.** On 11 sizes in both orientations, road, start box and jumps of all ten circuits stay inside the safe rectangle with the 20-point margin. The sizes are in the test, not in
  Unity's Device Simulator window: that needs a package that the owner decided not to install.
- **Turning the phone.** The camera announces it before the view changes, and a test cancels the stroke there. The drawing screen (U3.2.6) must make that connection in the app.
- **The web has a fault that Unity does not copy**, [OI-22](../../OPEN_ISSUES.md): its fixed view moves the course toward the larger of the top and bottom margins, up to 28 points on an iPhone. The
  comparison above swaps the two margins to match it.
- **Eight faults put in on purpose:** five were found, two showed gaps that new tests close, one (a height limit in the search for hidden road) changes nothing on today's circuits.

## U3.2.3 Sound and preferences

Implemented and verified 2026-12-23 by Claude Code (Unity), `59c9840` and `4f00454` (a test). Automated evidence only: nobody has listened to it, and it has not run on an iPhone.

- **Each race event plays its cue once.** Recorded races on six circuits, at 60 and at 20 frames a second, contain all 12 kinds of event. The number of cues matches a separate count
  under the web's rule that a cue does not repeat within its short pause. A countdown has three beats and a start, also after a pause and a restart. As in the web's `main.ts`, the events of all cars are heard.
- **Levels.** Motor, tyres, sand and ambience have the web's levels on asphalt, dirt and snow; music plays only in menus and results; a pause is silent at once. No garbage in any frame of a race.
- **Sound files.** 29 clips, 5.0 MB. Lengths are exact and loops have no gap ([what differs from the web](../../AUDIO_INTEGRATION.md#unity-u323-2026-12-23)). 2.1 MB of them stay decoded in memory.
- **Preferences.** 94 recorded cases, damaged and old files among them, are read as on the web. They survive a cold start, on .NET and on Unity's own runtime. An interrupted write leaves the old or the new
  file. Difficulty and the Sound switch last until the app closes, as on the web.
- **Auto graphics** starts at Medium on an iPhone and High on an iPad and only steps down. It asks for a step; the app must apply it outside a race (U3.2.7).
- **Do the tests notice a fault?** Eight faults in the save code: seven were found, one showed a gap that a new test closes. Four in the sound code: a cue that repeats without a pause, a beat in every frame and an old race that is still heard were
  found; switching sound off without stopping the cue that plays was not, and `4f00454` adds a test for it.

### Checks for U3.2.1 to U3.2.3

- **Clean import and all Unity tests** on `59c9840` (`hybrid-5ixlv5v6`): EditMode 189, PlayMode 54, none failed or skipped, and no imported file changed. `4f00454` changes only one PlayMode test file; its
  six sound tests passed in the working project.
- **iOS export: not completed.** Claude Code stopped it because the PC ran low on memory, at step 2,596 of 2,612. Its log has no compile error up to there, but that is not a pass and there is no archive.
  It was an extra, not one of the agreed checks. Run it before the next hosted build, with other programs closed.
- **.NET:** 313 tests and 80 recorded races with 0 divergences, on Windows x64 (`59c9840`) and on Linux x64 and arm64 (`4f00454`, [run 51428923529](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51428923529)).
- **Skipped:** `pnpm typecheck`, `test` and `build` (Q200 A: only `unity/Assets/**`, `dotnet/**` and documents changed).

### For the tasks that build on them

- **Nothing of this is visible or audible in the app yet.** The test scene keeps its own camera, drawing and three test sounds until U3.2.6 and U3.2.7 connect the parts below.
- **U3.2.7: the fixed view of Tahoe and Yosemite is slow to calculate**, 33 to 77 ms on .NET and 1.4 to 1.8 s in the Editor. It is kept per screen size. Not measured on an iPhone. Calculate both orientations while
  loading, or the first turn of the phone stalls. Newport has no such terrain.
- **U3.2.7: three sounds exist twice**, in `Art/Resources/Newport` for the test scene and in `Art/Audio`. Let the test scene use the second set, then delete the first (the scene itself stays until U3.6.3, Q240 A).
- **Session B:** listen to the loudest cues against the music and the motor. The web softens them, Unity does not.

| Part | What it does |
| --- | --- |
| `Game/Drawing/DrawingSession.cs` | One drawing turn, whole lap or phone sectors. `End` returns either a `CompileRequest` for the worker or a message; give the worker's result to `Accept` |
| `Game/Drawing/PartialLine.cs`, `RampWarnings.cs` | Completes a cut-off line; warns about ramps taken too slowly |
| `Core/Host/DrawingQueries.cs` | The start box, course position and Example line, asked from Core |
| `Runtime/Camera/CourseCamera.cs` | The Unity camera: `SetScreen` for size and safe area, `Show` for a sector, `Follow` or `Share` while racing, `Ground` from a touch to the course. `Turning` fires before the view changes, so cancel the stroke there |
| `Game/Camera/` | The rules behind it, without Unity: `CourseFit` (fixed view), `DrawingFocus` (sectors), `RaceCamera` and `RaceZoom` |
| `Runtime/Audio/GameSound.cs` | All sound: `Enter(phase)`, `SetVenue`, `SetMuted`, `Cue` for buttons, `Update` once per frame |
| `Runtime/Audio/RaceSound.cs` | Turns a race into sound: call `Present(session)` once per frame after `Advance`, and `Present(null)` when it closes |
| `Game/Saves/GameSettings.cs` | Reads all stored choices at the start of the app, from `preferences.v1.json`, `graphics.v1.json`, `race-camera.txt` and `race-zoom.txt` in the folder it is given. The contents are those of the [web](../../unity/SAVE_SCHEMAS.md#preferences), without its `renderer`. Set `ZoomFactor` on pause and finish, not during a pinch |
| `Game/Saves/GraphicsTier.cs` | Auto graphics. Give it every frame time and call `StepDown` only outside a race |

`dotnet/RoadsterRace.Game.Tests/WebCamera/record.mjs` and `WebAudio/record.mjs` make the camera reference and the sound files again from the web game.


## U3.2.4 and GFX-01.1 Newport's look and the sea

Implemented 2026-12-23 and 24 by Claude Code (Graphics): `91d3708` (.1 car and lines), `00a21f7` (.2 effects), `08b457a` (.3 light), `1faf6d8` and `54ad814` (GFX-01.1 sea), `ecf889a` (car trim), `62e1951` (High) and
`b2f7439` (last corrections). The numbers and pictures below are from `b2f7439` unless they name another commit.
Automated evidence on this PC only, no iPhone. The owner judges the look from the pictures, then in session B (Q242 A).

**Pictures**, on this PC only, in `artifacts/visual-compare/u324-sea/`: `*-pair.png` is web beside Unity, `*-against-u324-before.png` also shows Unity before this turn. Ten views: scenery, drawing and racing at
Medium, two at High. `newport-harbour-unity-2s.png`, `-4s` and `-6s` show the moving sea.

### What changed

- **Car.** One mesh and one draw call per car instead of eight parts, with a finish for each material: clear-coated paint, dark glass, metal rims, brake lamps. Wheels turn and steer in the shader. Triangles, size and
  footprint are unchanged. No number badge on the 3D car, as on the web (owner, option A).
- **Lines.** Pace colours and the web's widths, 10/14 px while drawing and 8/11 px while racing.
- **Effects.** Tire marks, tire smoke, sand and dust, thrust vapour with jets, Hop gas, landing puff and splash. Two pooled meshes for all cars. A car that recovers is hidden, as on the web.
- **Light.** Shadow edges are soft from Medium up. Corners beside walls and trees are darker, from the web's own venue-light pictures. Drifting cloud shade, a quiet dark frame, warm sun and blue shade. Glass and rails
  mirror the sky. The web's own surface grain on sand, asphalt, grass and concrete.
- **High only.** Ambient occlusion in a second renderer and restrained bloom in a prefab. Medium and Low have no depth or colour copy and no post pass.
- **Sea.** One surface replaces five baked water layers: colour by distance to the shore, swell, glitter, light on the bottom, waves that break on the beach, wet sand, haze at the horizon. The old layers stay in the
  scene, switched off, so that `visual-compare` still matches every part with the web. The water height did not change.
- **New baked files** ([list](../../../unity/Tools/venue-bake.mjs)): `Skyline.bytes`, `Shore.bytes` and `Finish.json` per circuit, one shared `Grain.bytes`; 0.5 MB together. `Venue.bytes` and all pictures are unchanged.

### Where Unity still looks worse than the web

- **Edges at Medium are jagged,** on cars, white lines and rails. Medium draws at half size without smoothing, and that setting was not part of this item. Enlarging is now smooth instead of doubling every pixel, which costs
  nothing. **Recommendation for session B: Medium with 4× MSAA.** On this PC it costs 0.39 → 0.63 ms GPU in the racing view and one more draw call (`ecf889a`). Pictures: `artifacts/visual-compare/u324-medium-msaa4/`.
- **Wheel spokes** are darker than on the web, and the windscreen mirrors less detail of the sky.
- **Smoke and dust** are fuller than on the web, on purpose, but still cover a little more of a car behind another one.
- **Shadows on the water** of the grandstand and the boats are fainter than on the web, under the waves and the light on the bottom.
- **Wet sand** darkens and mirrors the sky, but not boats or buildings. This was left open in the PM's handoff of 23 December.
- **The sea is bluer** than the web's turquoise, on purpose. The rest of the ten views is at least equal, in Claude Code's judgement.

### Cost

This PC, Editor, Direct3D 11, Medium, median of the running replay. "Before" is `9e6523e`. Every pixel is drawn, as in the earlier measurements.

| View, cars | Draw calls | CPU ms | GPU ms |
| --- | --- | --- | --- |
| Newport course, 1 car | 86 → 78 | 1.33 → 1.39 | 0.78 → 1.03 |
| Newport course, 4 cars | 110 → 84 | 1.55 → 1.54 | 0.79 → 1.05 |
| Newport racing, 1 car | 74 → 64 | 1.64 → 1.42 | 0.81 → 0.98 |
| Newport racing, 4 cars | 98 → 70 | 1.62 → 1.58 | 0.83 → 1.01 |
| Tahoe course, 4 cars | 56 → 34 | 2.09 → 1.47 | 0.79 → 0.81 |
| Newport harbour at High, 4 cars | 107 → 95 | 2.26 → 2.39 | 0.73 → 2.29 |

Fewer draw calls and about the same CPU time, but **21 to 33 % more GPU time at Newport at Medium** and three times as much at High, which had no post effects before.

- **At the tier's real size** the phone draws a quarter of those pixels at Medium: 0.42 ms GPU in the course view and 0.40 ms in the racing view, with four cars. Low: 0.24 ms in the racing view (`ecf889a`).
- **High** adds 14 screen passes: 92 draw calls with one car and 98 with four in the course view, 1.26 and 1.25 ms GPU at real size. The limits of 90 and 150 are for scene draw calls at Medium; the web's High adds 5 to 15 passes.
- **Race results are not touched.** `Core/**`, `Game/**`, `src/**`, `fixtures/**` and `dotnet/**` have no change since the claim. `VenueTests` still finds the four barrier footprints, and `NewportPlayTests` the car's size and 9,892 triangles.
- **Garbage:** 0 bytes per frame from cars, lines and effects after warm-up (`CarLookTests`). The sea and the light run no code per frame.
- **Not measured on an iPhone.** Each pixel of the new sea takes 16 picture reads and 4 shadow reads at Medium, 12 and 1 at Low. It is the first thing to check in session B if a frame is late.

### Findings

- **Unity pictures before `08b457a` were too sharp.** URP ignores the tier's render scale and smoothing when a camera draws to a picture. The tool now draws at the real size. `u324-before`, `u324-1` and `u324-2` were
  taken the old way: compare them with each other, and allow for the extra sharpness beside newer ones.
- **Medium's enlarging doubled pixels.** With the filter on Auto, URP uses point sampling at exactly half size.
- **Low has the new sea too,** without the net of light, small waves and wet sand.
- **The other circuits (U3.4)** get light, grain and mirror with their bake. A coastal one also needs a line in `shores` (`venue-bake.mjs`) with the name of its sand; without it the baked water stays.
- **iPhones calculate `half` numbers in 16 bits, this PC in 32.** The first version of the car highlights, glitter and smoke could have broken up only on the phone. They now use full precision, and the other shaders were read for the same fault without a finding. No picture from this PC can
  prove it, so look at sharp highlights and smoke in session B.
- **Only a real build showed two faults at High:** the occlusion pattern changed in every frame, so that hedges shimmered (0.73 % of pixels between two pictures of one frozen frame), and bloom changed almost nothing.
  Fixed in `62e1951`: the two pictures are now identical in the player.
- **A build rewrites two URP settings files** when a renderer's effects change: `m_Prefilter*` in `RoadsterRace_URP.asset`, and the list of parts the app needs (`m_RuntimeSettings`) in `UniversalRenderPipelineGlobalSettings.asset`.
  `export_ios.py` refuses files that a build changes, so commit both as an iOS build writes them. Unity refills them the same way at every build.

### Parity rows

For the PM ([matrix](../../unity/PARITY_MATRIX.md) not edited, it is not a Graphics file): PAR-090, 091, 094 and 095 and the look of PAR-120 are done at Newport, with automated evidence on this PC. PAR-093 is done except the boil-off of Launchsite's rockets.

### Proposed text for ADR-0012

For the PM, in the row **Rendering**, after "no post effects for the skeleton":

> Since U3.2.4: colour grade and vignette are part of the venue and car shaders on every tier, and soft shadow edges from Medium up, so Low and Medium have no post pass, depth texture or colour copy. High alone uses a second Forward renderer
> (`RoadsterRace_High.asset`) with ambient occlusion after opaque objects, and bloom from the prefab `HighLook`. Both are assets, so that builds keep them. HDR stays off. Enlarging uses the Linear filter.

### Checks

- **Unity tests** on `b2f7439`, working project: EditMode 200 of 200. New tests cover the car mesh and finishes, line widths and colours, every effect, 0 bytes per frame, that every shader compiles, grain and shade, one sea, and High on and off per tier.
- **Clean import and all Unity tests** on `62e1951` (`hybrid-tph1a7ig`): EditMode 200, PlayMode 55, none failed or skipped, and no imported file changed. The export of this run did not finish: Claude Code stopped it at step 2,596 of 2,612
  because the PC ran low on memory, as in the turn before.
- **Windows player** on the content of `b2f7439`: 0 errors, 0 warnings; Low, Medium and High run without an error in the log, and at High occlusion and bloom each change the picture.
- **Tools and repo** on `deff7cf` (`c266da6` plus documents): `node --test` for `unity/Tools` 72 of 72; `venue-bake.mjs coastal-launch --check` and `newport.mjs --check` pass; `pnpm typecheck`, `pnpm test` (1,950 passed, 19 skipped) and `pnpm build` pass.
  `test_hybrid.py` 49 of 49 on `62e1951`. No web, Core, Game, .NET or server file changed since the claim.
- **Clean import, all tests and a complete iOS export** on `c266da6`, the last commit of this item, run by the owner in a separate PowerShell window (`hybrid-dt5j03u5`): EditMode 200, PlayMode 55, none failed or skipped, and no project file
  changed. `export.zip` has 304,839,381 bytes, SHA-256 `908a646b4f5f86a5915015176c0112408887de35ad3899e71ee32d4b28ba2dfb`. The run before it, on `d57f586`, built without errors but was refused: the build had added the ambient occlusion shader to
  the list named above. `c266da6` commits that line.
- **Not run:** iPhone (session B), browser, duel and legacy checks (no web or rules file changed).

### For the tasks that build on the new look

- **U3.2.7 connects all of it as `Runtime/App/RaceView.cs` does now:** once per frame `RaceEffects.Begin(seconds)`, then `VehicleView.Present(…, CarMotion.Of(state, seconds))` for each car, then `Flush()`; `Clear()` for a new race. The seconds are the race clock, so
  a pause holds the effects. A car that waits for recovery is hidden there. `RouteLine.Fit(camera, pixelsPerPoint)` keeps the line width when the camera moves.
- **Reduced motion** keeps only the nozzle jets: Settings (U3.2.5) must set both `CarMotion.Reduced` and `VenueMotion.ReducedMotion`; the second also stops the sea.
- **U3.2.9 and session B:** give the test build a way to compare Medium with and without 4× MSAA. The PM asks the owner afterwards which one ships; `MobileRendering.cs` holds the setting and tests pin it.
- **Export on this PC:** Claude Code stopped it twice for low memory with about 7.5 GB free. In the owner's own PowerShell window, with Chrome closed, it finished twice.

## U3.2.8.a.1 to .4 Fixes from the early review

Implemented and verified 2026-12-24 by Claude Code (Unity), `5b513df0`, `588aa410`, `9029e17d` and `9c1e159c`, after the
[early review](../../reviews/2026-12-24-codex-u3-2-8-a.md). Automated evidence only, no iPhone. No screen uses these parts yet, so nothing looks different in the app.

- **Shared race camera (.1, .2).** Checked on all 70 recorded races with two or more cars, all cars sharing the view, 171,742 ticks: on the largest iPhone (956 x 440) and the smallest screen (568 x 320), in both
  orientations, at 60 and 20 frames per second. "In view" means inside the insets and control rails, which is stricter than the review's whole screen.

| | Before | After |
| --- | --- | --- |
| Races that lose a car on at least one screen | 26 | 1, the exception below |
| Farthest outside the usable area | 285 points (`canyon-south-rim-2p-1l`) | 5 points |
| Changes of zoom direction over all views, 60 / 20 frames per second | 1,868 / 1,913 | 1,868 / 1,913, the same in every race |

- **One exception, listed as the gate asks:** `coastal-launch-6p-1l`, ticks 1202 to 1206 in landscape and 1197 to 1206 in portrait on the large iPhone. The five cars that still race are too far apart for any view as wide as the whole course. The two outermost
  ones are shared out evenly, and because there is no inset at those edges, the middle of each is up to 5 points (landscape) or 2.5 points (portrait) beyond the edge of the screen. One phone has at most four players, so this cannot happen there.
- **How it is judged.** The tests project the cars and search for a better view themselves, without the code under test. 1,500 random cases also check that the camera moves farther away only when it must. In the recorded races it does so in
  72 frames, spread over 45 of the 280 views.
- **Intended difference from the web** (Q255 A, [OI-23](../../OPEN_ISSUES.md)): Unity corrects the web's shared view after calculating it. Where that view already holds the cars, both are identical. The formulas, the fixed view, the view of a
  single followed car and `fixtures/native/` are unchanged.
- **What a player may notice.** When a car is put back on the track, the view can jump in that one frame, at most 416 points (Grand Canyon, portrait, tick 569), and zoom out at once, at most by
  62% (Yosemite, small portrait screen, tick 422). Otherwise it moves at most about 40 points per frame, as before. Measured once
  with temporary code. Judge it on the iPhone when Multiplayer has screens (session C).
- **Saves (.3).** Every state in which closing the app can leave the folder, and a failure at every step of a write, keep the last good text, on .NET and partly on Unity's Mono. No app has used these files, so nothing needs migrating. Losing power
  on a device is untested.
- **Sound tests (.4).** Duplicate-listener warnings: 965 before and 0 after in the full PlayMode run, 0 and 0 with the sound tests alone.

### Checks for the fixes

- **Unity**, working project on `9c1e159c`: PlayMode 55 of 55, and the six sound tests alone. EditMode 206 of 206 in two runs. In the first run one test failed, 205 of 206: `CarLookTests.ABusyRaceAllocatesNothingPerFrame` counted a memory allocation in the car effects. These fixes do not touch
  that code. The .NET tests ran on the PC at the same time, but the cause is not proven. If it fails again, look for it in the effects (Graphics).
- **.NET**, Windows x64: 334 tests (63 Game, 95 Core, 176 Room). The same 334 on Linux x64 and arm64, where all 80 recorded races match too (194,615 tick hashes, 0 divergences; [run 51682331565](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51682331565)).
- **Memory:** 0 bytes per frame for the shared view, on .NET and in the Editor.
- **Skipped:** `pnpm typecheck`, `test` and `build` (Q200 A: only `unity/Assets/**`, `dotnet/**` and documents changed). **Not run:** a clean import, an iOS export, an iPhone, browser, duel and legacy checks.

## U3.2.5 and U3.2.6 The screens of Solo Race

Implemented 2026-12-26 by Claude Code (UX/UI), `ab553728` (design system and menus) and `3286b263` (race screens), after the approved
[UX-14 layouts](game-mode-consolidation.md#ux-14--screen-redesigns-owner-2026-12-12). **Automated evidence from the Editor on Windows only: no iPhone, no VoiceOver, no iOS build.**
How it is built: [README](../../../unity/README.md#app-screens-u325-u326).

**What works.** Home, Solo setup, garage, Settings, touch test, error screen; stage screen, drawing by whole lap or by sector, preview, race with
countdown, pads and pause, results with lap times, and from there Restart, Draw new lines, Setup and Home. Newport Island only.

| Asked for | Evidence |
| --- | --- |
| Approved layouts, both orientations | Pictures beside the mockups, compared by eye, on this PC only: `artifacts/ui-u32/*-pair.png` (18 pairs, iPhone 16 Pro Max). The smallest iPhone (SE) at largest text was looked at too |
| Safe area, 44 points, nothing cut off or overlapping | `EveryMenuFitsOnEveryIPhone`, `EveryRaceScreenFitsOnEveryIPhone`: six iPhone sizes, both ways up, text 1 and 1.35. **Corrected 2026-12-27:** the pads were allowed 9 points outside and used 8 in landscape; fixed in [U3.2.8.b.3](#u328b1-to-5-fixes-of-the-screens) |
| Every control has a spoken label | The same items make the picture and the accessibility hierarchy. `AScreenReaderFindsAndUses…` compares names, places and states, and uses controls without a touch |
| Pads 73.6 and 66 px, one owner per touch | `ASoloRaceFromHomeToTheResultsAndAgain`: sizes, two thumbs, a cancelled touch, a thumb kept on a pad while the other hand uses the menu |
| Race results unchanged | The same test repeats the played race without screens, with the same lines and presses: same number of ticks and same final hash. `Core/` and `Game/` are untouched |
| 0 bytes per racing frame | `TheRacePageCreatesNoGarbage`: 0 allocations in each of 180 page updates, with a control that finds five deliberate ones. The whole frame is U3.2.7's gate |

**Checks.** EditMode 206 of 206 on `3286b263`. PlayMode 55 of 56 in the full run; after it only the white stripe of the stage screen changed, and the seven race
tests passed again. Console: 0 errors, 0 warnings while the captures went through every screen. **Skipped:** `pnpm` checks and `dotnet test` (Q200 A: only `unity/Assets/**` and
documents changed, `Core/` and `Game/` not at all). **Not run:** iOS export, clean import, iPhone, browser, duel and legacy checks. The Unity side of `visual-compare` compiles; no comparison was run.

**The failing test: `StartAndRestartNeverHoldTheMainThreadOnAnyCircuit`** (limit 16.7 ms between two frames). It failed in every run of this turn, with the screens and without them:

| Run | Over the limit |
| --- | --- |
| Open Editor, three runs without the screens | 2 to 5 stages, 16.8 to 20.4 ms |
| Open Editor, three runs with the screens | 4 to 6 stages, 16.9 to 25.6 ms |
| Clean batch run without the screens, once | 2 stages, 191 and 303 ms, at different places |
| Clean batch runs with the screens, three times | 3 stages each: 19 to 22 ms twice at the first race, and once 247 to 311 ms |

- **From the screens:** opening the race page for the first time, before the countdown is seen. The page takes 11 to 13 ms then and 0.8 ms afterwards. U3.2.7's warm-up should cover it. A second stall, in the first racing frame, came from the letters of
  "Ghost start"; they are now drawn unseen during the countdown (25.6 to about 16.5 ms).
- **Not from the screens:** the other stalls, which also come without them. Their cause is not known. The test passed in clean runs up to U3.2.8.a; this PC had about 2.4 GB of free memory today, which may matter (assumed).

**Fixed on the way.** `TheLaunchIsReadyOnceAtTheFirstSceneFrameAfterTheSplash`, listed above with an unknown cause: the app of the test before was still drawing, and its frames were counted. The recorder tests now close it first, and the full run passes.

**Differences from the web or the mockups**

- The race shows the whole course. **Settings › Race camera** and **Reset race zoom** are there but change nothing yet; follow camera and pinch are connected in U3.2.7 (PAR-053, PAR-065).
- No car is shown while drawing, as in the mockup; the web shows one. A shared victory shows one car, not two; two cars follow with U3.3.
- The error screen had no button, because the Error phase is never left; the web offers a reload. **Changed 2026-12-27:** it has "Try again" ([U3.2.8.b.5](#u328b1-to-5-fixes-of-the-screens)), which works once U3.2.8.b.12 is in. The touch test has no "Copy log". Neither screen has a mockup.
- Text follows the iOS size only from 100% to 135%, so that every screen still fits the smallest iPhone.
- In landscape, a message about the start stands at the top, because the start box is at the bottom left.
- The web's "Shortcut cleared" message is left out: Newport has no shortcut.
- Choices last until the app closes; U3.2.7 gives them their folder.

**For session B, on the iPhone:** typing the driver name (the text field hides iOS's own bar above the keyboard); VoiceOver through the whole path; the stage screen with Switch Control, which it cannot detect, so it goes on after three seconds; Reduce Motion.

## U3.2.7 Solo Race connected

Implemented 2026-12-26 by Claude Code (Unity), `d442840f`, `53cd7bc0`. **Automated evidence from the Editor on Windows only: no iPhone, no iOS build.** How it works: [README](../../../unity/README.md#how-solo-race-is-connected-u327).

| Gate | Result |
| --- | --- |
| Full path in each difficulty, all three result actions | `TheFullPathInEachDifficulty`: Easy, Normal and Hard from Home through setup, garage, stage screen, a drawn line and the race to the results; then Restart, Draw new lines with a second race, and Home |
| Race hash equal to a run without screens | The same test repeats the played race without any screen, with the same lines and presses: same number of ticks, same final hash. Last run: Easy `18067048802270222668` (1,285 ticks, 5 presses), Normal `11843690144819176801` and Hard `18396345127702549662` (1,279 ticks, 6 presses each). They differ from run to run, because the presses land on other ticks |
| 0 bytes per racing frame after warm-up, with the Unity Profiler | `ARaceFrameAllocatesNothing`: **0 bytes counted in 3,635 whole frames** alone and in 3,736 in the full suite, on the main thread and in calls that name RoadsterRace on other threads, with four cars, both pads, two-finger zoom, follow camera, sound and effects. A deliberate allocation is found. Not counted, by name: `DiagnosticsRecorder` (153 KB per race, almost all growing sample lists; Q216 A) and everything else on other threads. **Corrected 2026-12-27, so this gate is not proven yet:** up to 99 frames before the finish were never read, and "other threads" also held texts of the race display, up to 784 bytes in the racing frames of three checked runs ([B4](../../reviews/2026-12-26-codex-u3-2-8-b.md#answers)) |
| Standings ready while loading, Yosemite too | Made with the race on the worker thread (`RaceSession.Standings`). On Yosemite the longest frame while the race was built took 7.1 to 8.8 ms (five runs) |

**Warm-up and the failing test.** `StartAndRestartNeverHoldTheMainThreadOnAnyCircuit` passes: five runs alone with graphics, the way it failed before, and in the full suite. The limit is still 1/60 s. The longest frame in the 405 measured stages took 15.2 ms (Yosemite, once in five runs; 7.7 to 8.6 ms in the others).

| Stall | Cause, measured with the Unity Profiler | Now |
| --- | --- | --- |
| 19 to 22 ms when the race page opens | Everything happens for the first time: compiling C# (16.0 ms, 125 methods), one kerning table per font (9.2 ms), 28 new letters (6.1 ms) and loading pictures (2.0 ms). Measured with the profiler on, which makes the frame 47 ms instead of 20 | 4.8 ms |
| 21 to 24 ms in the first racing frame | The same: compiling C# (12.7 to 16.1 ms, 43 methods), and kerning for new letters soon after | 2.7 ms |
| 190 to 311 ms | **Not explained and not seen again** (below) | – |

- An iPhone compiles no C# while running (IL2CPP; assumed, not measured), but it does load fonts, pictures and shaders. The warm-up covers all of these. Whether it also removes the launch stall of about 0.3 s on the iPhone is for session B.
- The warm-up takes about 1.7 s in race setup, with circuit loading. Its longest frame was 31 to 33 ms alone and 57 ms in the full suite, behind a menu and once per app start. The test reports it but sets no limit for it.
- **The test now goes through race setup like a player,** so the circuit is loaded and the warm-up has run before it measures. Before, it skipped setup and the app never loaded a circuit. Every earlier stage is still measured, and the opening of the preview was added. If a stage is too slow, the report now says how long the main thread really worked.
- **The long stalls.** Last turn there were five in four clean runs (two of them in the run without the screens), at different places, three of them in the same last stage ([closer look](../../reviews/2026-12-26-codex-u3-2-8-b.md#the-stalls-of-190-to-311-ms), 2026-12-27). The files of those runs show no screen code in the 310 ms frame, and in two of the five stalls no garbage collection and an unchanged heap. In this turn they did not return in **17 runs of the unchanged app**: alone, with 0.7 to 1.9 GB of free memory, with 20 busy processes, and with a second Unity using the graphics card. So neither the screens nor memory pressure alone explains them. A cause outside the app is likely but **not proven**.

**Carried findings**

| Finding | Result |
| --- | --- |
| Fixed views for both orientations | Calculated while loading. `BothWaysOfHoldingThePhoneAreReadyAfterLoading`: Tahoe and Yosemite, four iPhone sizes, under 16.7 ms afterwards. The safe area of the turned phone is predicted; a wrong guess costs time, not correctness |
| Auto graphics steps only outside a race | Done, also not while drawing |
| No `OnGUI` during a race | Both displays are off outside the test scene |
| The web's pause after a frame of more than 0.5 s (PAR-032) | **Not ported.** iOS reports interruptions itself, and the race clock drops time beyond 100 ms per frame, so a hitch never moves the race |
| Three sounds twice | The test scene uses `Art/Audio`; the copies are deleted |
| Grey car | Cause confirmed: the cars wore the test scene's fixed colours; without the new call the paint test fails with the grey of the first car. The chosen paint and its finish are now on the car, for all four drivers, also after Restart |
| Camera, pinch, zoom | Follow camera, two-finger zoom beside the pads, + and - on a keyboard; the zoom is kept and can be reset. Turning the phone pauses |
| Saves | `saves/` in the app's data folder; kept after a restart. Difficulty and the sound switch last until the app closes, as on the web |
| App icon | Assigned for all platforms and checked by a test; not seen on a home screen |
| Memory after Home | Race and circuit are released: the number of objects stays the same over four rounds |
| `CarLookTests.ABusyRaceAllocatesNothingPerFrame` | Not seen again: two full EditMode runs, and 0 bytes with effects in the gate above. Cause of the one failure still unknown (OI-24) |
| Medium with and without 4× MSAA | Belongs to U3.2.9 (switch) and session B; unchanged |

**Checks**

- **PlayMode** 67 of 67 with graphics, the stall test included. After that run only `SoloRacePlayTests` changed (stricter); it passed again on the final state, 10 of 10. **EditMode** 211 of 211.
- **The new tests find faults.** Six deliberate faults in a copy: no paint, no release on Home, no pause on turning, pinch over the pads, graphics step during a race, sound after leaving the app. The first version found four and missed paint and sound; after two stricter checks all six are found. Reduce Motion, saves and the warm-up were not tried this way.
- **.NET** 340 passed, 1 skipped (load test on request): Game 67, Core 95, Room 178. **Tools** 72 of 72.
- **`pnpm`** (needed, because `unity/ProjectSettings` changed): `typecheck` and `build` passed; `test` 1,950 passed, 19 skipped (11 minutes; a first run was cut off by my own 9-minute limit).
- **Pictures** of the race and the follow camera, both ways up, and of the countdown in landscape, on one iPhone size. Compared by eye with last turn's, the race display, pads, notice and countdown look the same. A changing text can look cut out in these pictures: they are put together from two frames. Console: 0 errors, 0 warnings.

**Not run:** iPhone, iOS export, clean import, browser, duel and legacy checks. **Not proven:** the iOS link of the Reduce Motion call (U3.2.9 is the first build), real sound, haptics and thermal behaviour.

**For the review and later tasks**

- A Restart now waits for new standings: 52 ms on Newport, 297 to 376 ms on Yosemite, on the worker thread. Restart uses the same lines, so they could be kept; that needs a change in `Core/Rules`, which is closed in U3.
- The recorder's sample lists still grow during a race (16 KB at a time). They are part of the diagnostics of a test build.

## U3.2.8.b.1 to .5 Fixes of the screens

Implemented 2026-12-27 by Claude Code (UX/UI), for findings B2, B3, B5, B7, B9 and B10 of the [review](../../reviews/2026-12-26-codex-u3-2-8-b.md). **Automated evidence from the Editor on Windows only: no iPhone, no VoiceOver, no iOS build.** The independent recheck is U3.4.5.a.

| ID | Now | Proof | Shown to fail |
| --- | --- | --- | --- |
| .1 (B2) `a18b52a3` | A page that is built again shows where the race is | `ARebuiltRacePageShowsWhereTheRaceIs`: count, line below, lights and spoken value, after a text change and a safe-area change, in seconds 3, 2, 1 and while racing | Without the fix six of the eight cases are wrong; second 3 is right by chance |
| .2 (B3) `b4904c9e` | With the screen reader on, the race page allocates nothing. The clock is spoken in whole seconds ("1 minute 5 seconds") | `TheScreenReaderCreatesNoGarbageWhileRacing`: 0 allocations in the page update and in reading all values, in every measured frame of a two-lap race, across seconds, both laps, all four places, the player's finish and 159 measured frames after it | Old code: 8 per reading. One text put together again: 3 |
| .2 (B9) | One time for eye and ear after the finish; both pads disabled in the next frame, no press accepted | `AnEarlyFinishStopsTheClockAndThePadsForEveryone` | Three separate faults: running clock, enabled pads, late message |
| .3 (B7) `800e76b9` | One rule for Thrust, Hop and "tap when ready": 8 points nearer to the side than other controls, never past the safe edge (Q263 A) | The two layout tests, pads with the tolerance of 1 pixel of all controls; new: unequal insets both ways round, sizes, gap, and touch area equal to the picture | Old code: 60 problems. Touch area by the old rule: 48 |
| .4 (B5) `f6e1078e` | The drawing is let go at the countdown and on every page without the circuit | `ARaceKeepsNoDrawing` (countdown, race, turning the phone, pause, results, three restarts with interruptions, Home) and `HomeLetsGoOfTheRaceAndTheCircuit`, which now allows no survivor: after four rounds every race and circuit is gone, the last one too | Old code: drawing kept everywhere; the last circuit still held |
| .5 (B10, page) `af8e9087` | "Try again" asks for Home with a clean session and does not repeat what failed | `TheErrorScreenOffersOneWayOut`: the only control, labelled, by touch and by screen reader; inside the safe area in the layout test | Old code: no control |

- **"Try again" does nothing yet.** The phases still refuse to leave an error; U3.2.8.b.12 changes that. In a separate copy with that one transition, a broken race led to Error, "Try again" to Home without circuit, drawing or race, and a whole race followed. The test above expects Home as soon as the transition exists. PAR-038 stays open until then.
- **Spoken notices, corrected.** The answer to B3 says that every notice makes one allocation inside Unity's `SendAnnouncement`. Measured now: **only the first call does, all later ones 0**, also during a race. That is the Editor; iOS is not measured. So the VoiceOver question for the owner is still not needed. For U3.2.8.b.6: the first notice of a cold run with the reader on can show this one allocation.
- **What .2 does not prove:** whole racing frames with the reader on, and Unity's worker threads. That is U3.2.8.b.6.
- **Pictures** before and after, compared by eye, on this PC only: `artifacts/ui-u328b/` (iPhone 16 Pro Max; ready, countdown, race and error; the purple lines are the safe area). Upright nothing moved.

**Checks on `af8e9087`.** **PlayMode is not fully green:** 71 of 73 in both full runs, the same two failures each time (below); all new and changed tests passed. EditMode 210 of 211 (OI-24), then 211 of 211. `git diff --check` clean. **Skipped:** `pnpm` and `dotnet test` (Q200 A: only `unity/Assets/**` and documents; `Core/` and `Game/` untouched). **Not run:** iPhone, VoiceOver, iOS export, clean import, browser, duel and legacy checks.

**The tests that failed.** "Before" is the claim commit `bb373908`, whose app code is that of the review.

| Test | These commits | Before | Verdict |
| --- | --- | --- | --- |
| `TheCameraFollowsThePlayerAndTwoFingersZoom` | Failed in both full runs and in 3 of 8 runs alone | Failed in the full run and in 2 of 8 alone | Known fault C1, by chance; U3.2.8.b.9 |
| `ARaceFrameAllocatesNothing` | Failed in both full runs (4,800 and 4,752 bytes in 200 and 198 pieces). Alone: 2 of 3 passed, once 120 bytes from a debug menu of Unity and the test's own event helper | Passed in the full run and 4 of 4 alone | **Mechanism proven, trigger open;** for U3.2.8.b.6 |
| `CarLookTests.ABusyRaceAllocatesNothingPerFrame` (EditMode) | Failed in 1 of 2 full runs and in 1 of 2 alone | Failed in 3 of 6 alone | Not from these commits. **OI-24 has happened again,** so its condition is met |

- **The mechanism of the 4,800 bytes.** When the garbage collector runs during a race, it removes the elements of pages closed earlier, and UI Toolkit then allocates 24 bytes for each one it takes back (`LayoutManager.FreeNode`). A collection forced in the middle of the race gives the same 4,728 bytes in 197 pieces before and after these commits. So the app has always had this gap.
- **Open:** why the collection now falls into the measured race in a full run. It can be the changed app or only the six added tests, which use memory before it. The run to tell them apart (new app, old tests) was stopped by the PC for lack of memory.
- **For U3.2.8.b.6:** its gate needs an answer to this, for example a collection behind the menu before the race. Tried by nobody yet.

## U3.2.8.b.6 to .12 Fixes by Unity

Implemented 2026-12-27 by Claude Code (Unity), for findings B1, B4, B6, B8, B10 and C1 of the [review](../../reviews/2026-12-26-codex-u3-2-8-b.md) and for OI-25. **Automated evidence from the Editor on Windows only: no iPhone, no VoiceOver, no iOS build.** The independent recheck is U3.4.5.a.

| ID | Now | Proof | Shown to fail |
| --- | --- | --- | --- |
| .6 (B4) `3b850b98`, `247a7531` | Nothing is allocated while racing, on any thread. `UiHost` keeps closed pages in memory until the race is over, and the warm-up gives the text buffers of all worker threads their size | `ARaceFrameAllocatesNothing` reads every tick of countdown and race, finds its own allocation in every frame and on a worker in every batch, and forces a collection in mid-race. **Ten cold runs, five with the screen reader off and five with it on: 0 bytes** | Old app in a run of its own: 26,723 and 25,171 bytes |
| .7 (B1) `6975e726` | Leaving the test scene shows Home on Newport Island, also when it was opened from setup. The recorder begins one run instead of two | `LeavingTheTestSceneLeavesNothingBehind`, from Home and from setup | Old code: wrong circuit, no page. Without the recorder change: one empty run |
| .8 (B6) `934f0e12` | Each landed press is noted by its tick, independently of the car | The replay check in all three difficulties, with Thrust and Hop | Dropped, late and extra Hop each fail; so do two faults planted in the app |
| .9 (C1) `7e6908d5` | An end without motion also stops a glide under way | .NET `AnImmediateEndAlsoStopsAGlideUnderWay`; PlayMode `AFinishRightBeforeTheResultsLeavesNoGlide` | Both fail on the old camera |
| .10 (B8) `8a97dd16` | Setup fails above 100 ms. A long frame reports phase, warm-up step, collections, thread cycles and waits | `ADelayInRaceSetupIsFoundAndExplained` with a planted delay of 250 ms. Longest setup frame in ten cold runs: 52.9 to 54.8 ms | The planted delay |
| .11 (OI-25) | **Not solved, back to the PM.** Not reproduced in ten cold runs; caught once in a full run | [Below](#the-pause-of-oi-25-caught-once) | – |
| .12 (B10) `14514ca6` | "Try again" leads from Error to Home; every other way out stays refused | `AfterAnErrorTheNextRaceWorks`: broken race, circuit that does not load, failing compiler, each followed by a full race | All three fail on the old phases |

**Owner decisions 2026-12-27.** `UiHost.cs` outside `Rehearse` (.6) and `DiagnosticsRecorder.cs` (.7) were not in the row's file list and were approved during the turn. `RaceRunner.cs` was approved for .6 under a condition and stays **unchanged**: collecting in the countdown freed the pages, but 2 of 5 runs went over 16.7 ms (longest 60.5 ms).

**Limits of the .6 proof**

- **Left out by name:** the test's own allocations and helpers, the test runner, the diagnostics recorder (about 202 KB in a race, Q216 A), Unity's debug menu (`DebugUpdater`, Editor and development builds only), the Editor package for the command line, and `Gen2GcCallback` of .NET after a collection (144 bytes on the finalizer thread).
- **Only a run of its own is the full proof.** After another test in the same process, the last page of that test's app is still in memory. UI Toolkit lets go of it only when the next app shows its results; every one of the 608 elements of the measured app survived both races. The test therefore collects once in the countdown then, and in that position it **passes on the old app too**. Command: one PlayMode run with `-testFilter "RaceFrameAllocationPlayTests.ARaceFrameAllocatesNothing\(False\)"`, and one with `True`.
- The ten cold runs came before `247a7531`, which changes only the test: no new touches in the last seconds, and the collection above. With it, one cold run gave 0 bytes and both cases of the full run did too.
- The countdown itself is not part of the gate: 2,672 bytes, 2,696 with the reader on.

### The pause of OI-25, caught once

| Run | Frames over 100 ms |
| --- | --- |
| Ten cold runs of `StartAndRestartNeverHoldTheMainThreadOnAnyCircuit` | None; longest frame 54.8 ms, in race setup |
| First full PlayMode run | None |
| Second full PlayMode run, 12:57:32 to 12:57:53 | **266.7 ms**, last stage (lines on a worker until two collections), phase Drawing. No collection in that frame, this thread ran 0.8 ms and **did not run for 266 ms**, no wait of Unity over 1 ms in it or a neighbour |

- **Proven:** the main thread was not working in that frame, so it was no long calculation on it. **Not proven:** why it stood still. A planted sleep of 250 ms gives the same report. The report knows only the waits that Unity marks.
- Windows logged nothing else in those 21 seconds than `ControlCenter.exe`, a program of this PC, starting PowerShell every 4.3 seconds. It does so all day, so it is a candidate and not a cause.
- An earlier lab run with the rejected countdown collection had a frame of 60.5 ms with the same pattern (61 ms not running).

### Found on the way: a pad tap at the finish restarts the race

New [OI-26](../../OPEN_ISSUES.md), not fixed: the results page belongs to UX/UI. In a separate copy, 12 simulated iPhone screens, normal text: "Restart" covers the centre of the Thrust pad on all 12 and that of the Hop pad on all 6 upright ones. A tap on Thrust that begins 0, 1, 2, 3, 4, 8 or 20 frames after the results open starts the race again; one that begins 1 to 8 frames before does not.

**Checks.** EditMode 211 of 211 and .NET 341 passed, 1 skipped (Core 95, Game 68, Room 178), on `6975e726`; after it only a Unity test changed. **PlayMode is not fully green:** 80 of 81 on `6975e726` (the allocation test after other tests, corrected in `247a7531`) and **80 of 81 on `247a7531`** (OI-25). `git diff --check` clean. **Skipped:** `pnpm` (Q200 A). **Not run:** iPhone, VoiceOver, iOS export, clean import, browser, duel and legacy checks.

## U3.2.8.b.13 The results ignore early touches

Implemented 2026-12-27 by Claude Code (UX/UI) in `f8e1cd8a`, for [OI-26](../../OPEN_ISSUES.md) (Q267 A). **Automated evidence from the Editor on Windows only: no iPhone, no VoiceOver.** The independent recheck is U3.4.5.a; the owner judges the feel in session B.

- **Now:** a touch that begins in the first 0.5 s of the results page does nothing, also when it is lifted later. No button lights up, and a drag does not scroll the table. One constant, `DeafSeconds` in `ResultsPage.cs`. The time counts from the first frame after the page was built, so a slow frame takes nothing from it. Turning the phone neither ends the half second nor begins another one.
- **Intended difference from the web,** which has no such wait.
- **VoiceOver:** an activation works at once, also in the half second. It goes to the item that VoiceOver has selected, not to the place under the thumb. `AScreenReaderFindsAndUsesTheRaceScreens` uses "Lap times" three frames after the results open. Not tried on an iPhone.
- **Pictures** before and after, compared by eye, on this PC only: `artifacts/ui-u328b13/` (iPhone 16 Pro, upright and sideways). The layout is the same.

| Test in `SoloRacePlayTests` (simulated iPhone 16 Pro) | Shows | Shown to fail |
| --- | --- | --- |
| `AThumbThatIsLateForAPadLeavesTheResults`, 4 cases | Eight or nine taps on the centres of Thrust and Hop, then one thumb held past the half second: the results stay. The same tap later restarts the race | Old page. Wait judged at the lift: 3 of 4; in the fourth, Hop sideways, the thumb lies on the table |
| `TheResultsTakeTouchesAfterHalfASecond`, 6 cases | An early tap on each of the five controls does nothing; then Restart, Draw new lines and Home each work with the first tap | Old page |
| `TurningThePhoneKeepsTheHalfSecond` | The page that is built again keeps the time | Old page; a wait that begins again |

The old page failed all 9 cases that existed then; after that the first test was made stricter (one thumb at a time, per pad). The shared `Tap` of the tests waits until the results accept touches, also in `RacePlayTests` and `RaceFrameAllocationPlayTests`.

**Checks on `f8e1cd8a`.** EditMode 211 of 211. **PlayMode is not fully green: 91 of 92** (below), run by the owner in his own window after Claude Code had stopped its first full run for lack of memory. `git diff --check` clean. **Skipped:** `pnpm` and .NET (Q200 A). **Not run:** iPhone, VoiceOver, iOS export, clean import, browser, duel and legacy checks.

### The allocation test failed after other tests

New [OI-27](../../OPEN_ISSUES.md). `ARaceFrameAllocatesNothing(False)` counted 959 bytes in the full run. In a run of its own right after it, both cases counted **0 bytes** while racing.

| Run | 7 text labels of a closed page (455 bytes) are cleared |
| --- | --- |
| Full run on `247a7531`, before this fix | In the countdown, which does not count: passed |
| Full run on `f8e1cd8a` | At tick 634, and 21 layout nodes (504 bytes) at tick 635: failed |

- All 959 bytes come from UI Toolkit taking back elements (`TextHandle.Finalize`, `LayoutManager.Collect`), none from the race or the results page. This is the known weakness of the test [after other tests](#u328b6-to-12-fixes-by-unity). The new tests run after it.
- **Not proven:** that this fix has no part in it. The test now waits half a second before it taps Restart, which could move the moment of a collection. One full run of each version cannot show it.
- The owner approved the push with this failure recorded.

### Found on the way: two fingers on a menu

With two fingers on a page, the first one's press of a button is lost if the second lands elsewhere: UI Toolkit then gives both fingers the place of the second. If the next tap lands on exactly the same pixel as the first finger, it goes to the wrong place too; one pixel beside it, it works. The same with and without this fix, in the Editor with simulated touches. Not fixed, not tried on an iPhone.

## U3.2.9 Preparation of iPhone build B, not built

2026-12-27, Claude Code (Unity). Code: `00d25319` and `f2f8ad6e`. **There is no IPA B and no iPhone evidence.** The export refused a run with one failed test. The failure is one that
[Q270 A](unity-u3-delivery.md#known-unreliable-tests-build-b-only-q268-a) allows, but `export_ios.py` accepts only runs without any. The owner chose to have the test made reliable first (U3.2.8.b.15); session B moves to 28 December. The script and the tests are unchanged.

**Switch for Medium with 4× MSAA** (`f2f8ad6e`). Settings › Test scene › Stats › **MSAA**. It changes the samples of Medium only, also counts for real races, and is off again when the app starts. The export calls these runs `Medium 4x MSAA`.
`TheMsaaSwitchChangesOnlyMedium` and `TheMsaaSwitchCountsInTheRace` both fail when the switch reaches other tiers. One still picture of Newport in the Editor (1170 x 2532): 5.2% of the pixels change, seen on kerbs, lines and the edges of the car. No cost was measured.

**Defect found and fixed: the test scene was covered** (`00d25319`). Since `ab553728` (U3.2.5) it showed only its buttons: the dark ground of the last menu stayed in front of the circuit. The test looked only at the camera. `BootstrapInfo` now switches the screens off while the test scene is open;
`TheTestSceneIsBehindSettingsAndItsStatsLeadBack` fails on the old code. **For UX/UI:** the origin is `UiHost.Lay`, which does not clear the root's `backgroundColor` when there is no page.

| Check on `f2f8ad6e`, Editor on Windows | Result |
| --- | --- |
| `ARaceFrameAllocatesNothing`, each case in a run of its own | `False` **0 bytes**, `True` **0 bytes**; 3,461 ticks each, first app of the process |
| EditMode, working project | **210 of 211.** Failed: `ABusyRaceAllocatesNothingPerFrame` (OI-24). It passed when repeated alone |
| PlayMode, working project | **93 of 94.** Failed: `ARaceFrameAllocatesNothing(False)`, 935 bytes at tick 720 |
| Clean import by the owner (`hybrid-a8o4gajr`) | EditMode **211 of 211**; PlayMode **93 of 94**, the same test, 455 bytes at tick 720. Stopped there: no export |
| 80 recorded races | 80 of 80, 194,615 tick hashes, `0 DIVERGENCES` |
| .NET | 359 passed, 1 skipped (Core 95, Game 68, Room 196) |
| `venue-bake.mjs coastal-launch --check` | Passed on the second try. The first ended with a page-load `TimeoutError`, without a comparison |
| `test_hybrid.py`, `git diff --check` | 49 of 49; clean |

- **Every byte of both failures has a known source:** `TextHandle.Finalize` (455 bytes) and, in the first run, `LayoutManager.Collect` (480 bytes). The stall test of OI-25 passed in both full runs.
- **For U3.2.8.b.15.** The test failed in 3 of the last 4 full runs (`247a7531` passed). Each time it was the first case, `False`; `True`, which runs after it, counted 0 bytes.
- **For the next export.** OI-24 can stop it in the same way: it failed in 1 of 2 full EditMode runs here.
- **Memory.** Claude Code stopped its own export after about a minute. The owner's window ran it with other programs closed.

**Re-verified together:** the tests of U3.2.8.b.1 to .13 are in the full runs above and passed, except the one case named. **Not run:** hosted build, iPhone, VoiceOver, iOS link of the Reduce Motion call, browser, duel and legacy checks; `pnpm` (Q200 A).

## U3.2.8.b.15 and .14 Both memory tests

2026-12-27, Claude Code (Unity). `a0cf9cc1` (.15) and `74d0629f` (.14), tests only: no app file changed. **Editor on Windows, no iPhone.**

### .15 The race allocation test after other tests (OI-27)

**Two causes, both in the test.** Weak references to every label of the old and the new app, and one search for what held them, showed:

- What was counted belonged to the app of the test before, never to the measured one. One forced collection does not always find it: the corrected test needed up to **two**. In the failing runs the next one was the test's own collection in the race, at tick 720.
- Case `True` was held up by the test itself: its field `_plant` kept the app of case `False` with all its pages. The [earlier note](#u328b6-to-12-fixes-by-unity) that UI Toolkit lets go of that page only at the next results was wrong.

**Now** the test waits before the measured race until every element of earlier apps is gone (0 left, or it fails), and no longer collects in the countdown. The limit is still 0 bytes. The full PlayMode run keeps the test, so `test_count` in `export_ios.py` needs no change.

| Shown to fail (local change, not committed) | Case `False`, first in the process | Case `True`, after another test |
| --- | --- | --- |
| Closed pages not kept during the race, as before `3b850b98` | 139 text labels and 176 layout nodes counted | Counted too; **the old test passed on this** |
| 77 bytes planted at tick 1000 | Named | Named |

### .14 The memory test of the car effects (OI-24)

**The check was wrong, not the car.** `Is.Not.AllocatingGCMemory()` of the Unity Test Framework now and then counts one allocation that the block did not make.

| Measurement | Result |
| --- | --- |
| Unity's check on an **empty** block, 3,000 times, no car code | Up to 145 false counts; 0 in other runs of the same process |
| The same while two threads of the test allocate | 3 to 73 false counts in every round, also where the quiet rounds had none |
| 108 traced blocks of 600 frames with four cars and all effects | **No allocation inside the block** |
| The unchanged test alone | Failed in 1 of 8 |

- **Not proven:** which allocation was counted in a failing run of the real test. No failure was caught in 27 traced processes. `Runtime/Effects` and `VehicleView` allocate nothing by reading either: fixed buffers and a seeded number generator.
- **Tried and wrong:** that reading the counter after its thread filter is removed causes it. Both orders gave the same false counts.
- **Now** the test reads what the profiler recorded for exactly this block on this thread, names every caller, and must find a control of its own. The new `AnAllocationInTheBlockIsFoundAndNamed` keeps the proof. An allocation planted in the race frames was named.
- **For the PM:** `RaceAllocationTests.cs` counts with the same `Recorder`. It has not failed in any run on record, but it can. Not changed: outside the file list.

### Checks on `74d0629f`

| Check | Result |
| --- | --- |
| EditMode | **212 of 212**, none skipped |
| `ABusyRaceAllocatesNothingPerFrame` alone | 10 of 10 (one comment changed after them) |
| `ARaceFrameAllocatesNothing(True)` alone | **0 bytes** |
| `ARaceFrameAllocatesNothing(False)` alone | **Failed once: 48 bytes.** Then 0 bytes in three runs on a quiet PC |
| PlayMode, three full runs by the owner | **94 of 94, 94 of 94, 93 of 94**; none skipped. `ARaceFrameAllocatesNothing` counted 0 bytes in both cases in all three, after 232 to 1,873 elements of earlier apps had gone |
| `StartAndRestartNeverHoldTheMainThreadOnAnyCircuit` alone, after it failed in the third run | Passed, no frame over 100 ms |
| 80 recorded races | 80 of 80, `0 DIVERGENCES` |
| .NET | 359 passed, 1 skipped (Core 95, Game 68, Room 196) |
| `test_hybrid.py` | 49 of 49 |
| `venue-bake.mjs coastal-launch --check` | **Failed in 7 of 7 tries** |

**The 48 bytes** ([later finding](#the-48-bytes-again-oi-27): it is not one of the usual pieces of the pools). One piece on the finalizer thread at tick 720, in the frame of the forced collection, for which the profiler had recorded no callers. The array pools of .NET (`Gen2GcCallback`, left out by name) tidy up there in pieces of exactly 48 bytes, so it is probably one of them. Not proven. The .NET tests ran on the PC at the same time.
**Owner, 2026-12-27:** the three quiet runs count for build B, and the test stays strict. The same thing can still stop the export.

**The third full run (OI-25).** The one failure was the stall test, with the [known pattern](#the-pause-of-oi-25-caught-once): 205.4 ms in the same last stage, no collection in that frame, this thread ran 0.9 ms and did not run for 205 ms, no wait of Unity over 1 ms. Windows logged nothing in those 24 seconds but six starts of PowerShell, as in the earlier case; which program started them was not checked. It was the only failure and passed alone, so the [rule for the turn's own full runs](unity-u3-delivery.md#known-unreliable-tests-build-b-only-q268-a) (Q268 A) allows it. Read literally, the gate of .15 asks for three full runs that pass; the test of .15 passed in all three.

**The bake check.** The first try ended in a page-load timeout, six on a graphics-driver speed warning of Chrome that the tool counts as a problem; it then compares nothing. A read-only copy that ignores the warning found the same 40 meshes, 171,921 triangles and 162,421 vertices, but **8 of 11 pictures differ**, and `Venue.bytes`, which holds their check sums. The 8 are drawn by the browser. Most differ by 1 or 2 of 255 steps; `newport-island.png` in 60% of its values, by 1.4 on average and 50 at most.
Nothing that feeds the check changed since it passed on `f2f8ad6e` the same day, so the browser draws differently now. Why is not known: Chrome's program folder is from 24 December, and drawing without the graphics card differs too. The build uses the committed files. **Owner, 2026-12-27:** accepted for build B. New [OI-29](../../OPEN_ISSUES.md), Graphics.

**Not run in these checks:** iPhone, VoiceOver, browser, duel and legacy checks; `pnpm` (Q200 A). The hosted build followed, below.

## U3.2.9 iPhone build B

2026-12-27, Claude Code (Unity); the owner ran the export and the hosted build in his own window. Build commit `4d1a7eb2`. **IPA B exists and passed the build checks. Not yet installed on an iPhone.**

| Step | Result |
| --- | --- |
| Export `hybrid-cgeyra4m`, first try, clean import | EditMode **212 of 212**, PlayMode **94 of 94**, none skipped or inconclusive. In it, `ARaceFrameAllocatesNothing` counted 0 bytes in both cases, and the stall test had no frame over 100 ms. The one allowed repeat was not used |
| Archive | 315,068,762 bytes, SHA-256 `d09aee6a1d8452a893c8884db4c3de89c8a8704aa6ddce29c219ad64a1b86706` |
| Hosted build, [run 52176695006](https://github.com/Albert-Gil/RoadsterRace/actions/runs/52176695006) | `result: PASS`, 11 min 45 s, Xcode 26.6, iOS SDK 26.5. So the Reduce Motion call links on iOS for the first time |
| IPA | 77,802,087 bytes, SHA-256 `3dd6ce638b7b408082e9a2a9877d90a37475ff4f7f0719468778d2167ac9af0b`; same value in `provenance.json` and on the owner's PC |
| App | Build ID `unity-0.1.0-92951216`, `com.albertgil.roadsterrace.u1`, iOS 26.0 or later, ProMotion on, unsigned |

**Both race cases alone** (Q270 A) ran on `74d0629f`. After it only documents changed; `unity/`, `dotnet/`, `src/` and `assets/` are the same in the build commit.

### Two failed uploads before it: an expired certificate on the PC

`probe_transfer.py` stopped twice at `stage=anonymous-denial`, once with the archive and once with the harmless text file. No workflow started, and both drafts were deleted.

- **Cause:** Python refused the certificate of `api.github.com` ("certificate has expired", code 10), so the check that nobody can download the draft without a login never got an answer. The Windows store of the owner's account (`CurrentUser\CA`) still holds *ISRG Root X2 signed by ISRG Root X1*, expired 2025-09-15, SHA-1 `151682F5218C0A511C28F4060A73B9CA78CE9A53`. Python trusts what is in that store and prefers it to the valid one that GitHub sends.
- **Proof:** a throwaway chain of the same shape gives the same error with the expired link and passes without it. In the owner's window all three GitHub addresses passed once this one certificate was ignored. For the first failure, which printed no reason, the same cause is very likely and not proven.
- **Why only now:** the certificate that GitHub showed is from 26 December; the last hosted build was on 23 December. Not seen in Claude Code's own shell, where Avast signs these connections again with its own certificate.
- **How the build ran:** the unchanged `probe_transfer.py`, started by a local helper that is not in the repository. It leaves out this one certificate and prints GitHub's answers. All certificate checks and the required 404 stayed on; both anonymous requests got 404 for the text file and for the archive. New [OI-30](../../OPEN_ISSUES.md) for a lasting fix.

**Not run:** iPhone, VoiceOver, browser, duel and legacy checks; `pnpm` (Q200 A).

## U3.3.1 to U3.3.3 Time Trial, tournaments, multiplayer and tutorial, without screens

2026-12-27, Claude Code (Unity). Commits `b400800d` (U3.3.1), `86e88b15` (U3.3.2), `fccbe97d` (U3.3.3). Windows PC only: **no iPhone evidence. The app does not use this logic yet**; that needs its own item (below).

| Item | Compared with the web | Result |
| --- | --- | --- |
| U3.3.1 | 41 recorder cases | All match |
| | 10 stored one-car races, three times each: ghost off, on, and on with storage that fails | 68,409 tick hashes, the same with and without the ghost |
| | Recording and ghost in a warmed race | 0 bytes |
| U3.3.2 | 179 cases: tournaments 54, medals 59 and 13, challenges 46 and 7 | All match |
| | 12 championship cases; the online one with six seats only through the points table of `Core` | All match. Where the web refuses, C# refuses too, in its own words |
| | The stored tour of four rounds, raced through the tournament | 7,662 tick hashes, same standings |
| | The app stops at each of the 31 places in a save | Every round counts exactly once |
| | Saves of other versions, or altered ones | Rejected; names, paints and laps stay |
| U3.3.3 | 35 tutorial cases; the four whole laps at one and at six ticks per frame | All match; both prompts on the same tick as on the web |
| | Stored races of 2 (11), 3 (2) and 4 people (11), from the drawing turns to the results, with 892 presses | 63,785 tick hashes and all finish times |
| | All 117 ways in which two to four people can vote | As the web's rule |
| | Files after three tutorial races | Unchanged; 0 bytes while racing |

**Planted faults:** 19 (4, 8 and 7), each caught by the tests of its item.

**The change in `Core/Host/RaceSession.cs`** (approved by the owner): `Hold` freezes the race right after a tick, also between two ticks of one frame. `Release` goes on with the press that was asked for, without a countdown. `Held` tells whether it is frozen; the phase stays Racing. A pause may come on top, and the same prompt is still there after its countdown. No race hash changed.

**The shared camera** needed no change: `CourseView.Share` and its tests already frame all cars, the seats draw in turn, and P3 and P4 sit opposite. That it reads well with several people around one phone is not shown by these tests.

### Different from the web, approved with the plan

- **A new best lap is stored when the race ends, pauses or goes to the background,** not in the middle of it: writing a file would allocate memory while racing. Only a crash during the race can lose it. The ghost uses the new lap at once.
- **A cup badge is not lost** when the app closes between storing the last round and awarding it. Loading the tournament awards it again, and a second time changes nothing.

### Checks on `fccbe97d`

| Check | Result |
| --- | --- |
| .NET | 381 passed, 1 skipped as before (Core 95, Game 90, Room 196) |
| EditMode | **212 of 212**, none skipped |
| 80 recorded races | 80 of 80, 194,615 tick hashes, no divergence |
| PlayMode, one full run by the owner | **Failed: 93 of 94**, none skipped. `ARaceFrameAllocatesNothing(False)` counted 48 bytes |
| That test alone afterwards, both cases in one run | Passed, 0 bytes in both. It does not cancel the failure |
| `git diff --check` | Clean, except for the spaces that Unity itself writes in the `.meta` files of folders |

**Not run:** iPhone, VoiceOver, browser, duel and legacy checks; `pnpm` (Q200 A).

### The 48 bytes again (OI-27)

**Owner, 2026-12-28: this one failure is accepted for this turn only.** The test stays strict, and the source is still unknown.

| | Before build B, `74d0629f` | This turn, `fccbe97d` |
| --- | --- | --- |
| Run | Case `False` alone | Case `False` in the full run |
| Counted | One piece of 48 bytes, finalizer thread, tick 720, no callers recorded | The same |
| Named pieces of the array pools | 3, all at tick 721; other runs alone also have 3 | 4, all at tick 721; other full runs also have 4 |

- **Correction:** this was thought to be probably one of the array pools of .NET. It is an **extra** piece: in both failures every usual piece of the pools was there by name. It came one tick before them, in the frame of the forced collection.
- **Probably not from this turn:** the same failure is older than these commits. During a race the app runs none of the new code but the small change in `RaceSession.cs`, on the main thread, and no type of `Core`, `Game` or `Runtime` has a finalizer. Not proven.
- **To find it:** the test keeps no address when the profiler records no callers. It could note which objects the finalizer thread takes in that frame.

### For the PM

1. **No row connects this logic to the running app** (`Runtime/App/RaceRunner.cs`): pads for several players (only the first one works now), the tutorial's freeze, storing a round at the finish, and running and storing Time Trial. Suggested: a small Unity item before U3.3.4.
2. **No row draws the ghost car.** Its pose for each frame is ready. Probably Graphics.
3. **For U3.5.1:** the web stores the medal for a clean lap during the race. In Unity that would allocate memory, so collect it and store it when the race ends, pauses or goes to the background, like the best lap.

## U3.2.10 iPhone session B, measurements

Recorded 2026-12-29 by Claude Code (Unity). **Closed the same day by the [owner's verdict](#verdict-of-the-owner-q282).** His five observations are [U3.3.12 to U3.3.15](unity-u3-delivery.md#owner-playtest-feedback-2026-12-29-u3312-to-u3315).

iPhone 16 Pro Max, iOS 27.2.1, all four files from IPA B (build ID `unity-0.1.0-92951216`, [record](#u329-iphone-build-b)). They were in the owner's folder `Desktop\RoadsterRace Benchmarks`, not in iCloud Drive or Downloads, so earlier entries say that there was no result.

| Race on Newport | Laps, phone | Seconds | fps | p95 | p99 | Longest frame | GPU p95 | Memory while racing, MiB |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Medium | 6, upright | 102 | 60 | 17.366 | 18.017 | 19.848 | 7.9 | 410.3 to 417.3, mean 411.7 |
| Medium | 6, sideways | 102 | 60 | 17.153 | 17.519 | 18.676 | 7.9 | 415.3 to 419.4, mean 416.0 |
| Medium with 4× MSAA | 6, upright | 101 | 60 | 17.312 | 17.684 | 18.725 | 8.3 | 431.5 to 435.9, mean 432.5 |
| High | 3, upright | 55 | 60 | 16.898 | 17.021 | 17.319 | **16.5** | 504.3 to 508.0, mean 505.2 |

Times in milliseconds. Memory is the footprint in the readings taken during the race, 7 per race (4 at High); the peak that the app itself notes per race is 434.4, 440.0, 455.9 and 527.9 MiB.

| [Budget at Medium](unity-u3-delivery.md#performance-budgets) | Result |
| --- | --- |
| At least 59 fps, p95 at most 18 ms, p99 at most 20 ms | Met, with and without 4× MSAA. No frame over 20 ms, 84 to 85 draw calls |
| **Footprint at most 400 MiB** | **Not met in any race.** New [OI-33](../../OPEN_ISSUES.md). Level during each race, so no growth is visible. The gate of U2.1-G uses a 60 s mean after the first minute; these races are too short for that figure |
| Cold launch at most 3 s | Scene ready after 2,493, 2,550 and 2,519 ms, and 2,570 ms in the fourth start: met, as the gate of U2.1-G reads it. **First stable frame** 3,008.2, 3,066.3 and 3,018.8 ms: over 3 s in all three, as [session A](#u316-iphone-session-a) read it (OI-33) |
| Thermal state nominal, no memory warning | Met. Low Power Mode off |

- **Not known:** why memory is above session A (384.5 MiB at most in a UI Toolkit race; another app and another scene). The app opened at High each time, so Medium may still hold memory of High. Not tested.
- **High has no reserve:** its GPU p95 of 16.5 ms is almost a whole frame of 16.7 ms.
- **4× MSAA at Medium** costs about 17 to 21 MiB and 0.4 ms of GPU time. Both variants stay inside the frame limits; the choice is the owner's.

**Frames over 100 ms (OI-25): none in a race, ten elsewhere.**

| Where | Milliseconds |
| --- | --- |
| Test scene, 0.1 to 0.2 s after it opened at launch | 165.5, 165.9, 132.5, 248.9 |
| Settings, 1.5 to 12 s in | 116.4, 114.2, 113.8, 138.0 |
| Home, 2.6 s and 1.0 s in | 184.0, 182.4 |

By the rule of OI-25, one such frame on the iPhone makes a system trace an item: for the PM. These four files do not say what the app did in those frames, and nothing links them to the pauses of the Editor test.

**Not in the files:** touch to ink (0 strokes noted, although four laps were drawn), late taps (OI-26), sound, look, VoiceOver.

SHA-256 (the files stay with the owner):

- `…T01-23-48-207Z.json` `b62c7013d9cb3c18f2ad7b983e7f072f18ef9353b3e34cb47bf2ba56d2c9da14`
- `…T01-24-59-922Z.json` `e171da7df88f72bff168154d539b083205b28ba774f420020f22cdd5b3e0aa6a`
- `…T01-26-15-806Z.json` `aff2c813ba94e626243fbc55f399b440378d0c635a447249fb9905c2b0ce9b93`
- `…T01-49-58-271Z.json` `850e662317c7d8b88332a4bbedb998e270dbd5c84a4658834da05e0b5ccb1987`

### Verdict of the owner (Q282)

Recorded 2026-12-29 by the PM, from the owner's answers in that session.

| Question | Answer |
| --- | --- |
| Is this the look for all ten circuits (Q242 A)? | **Yes.** He was shown three recoloured versions of two Newport pictures and rejected them: "they just feel like a filter and i prefer the actual look" |
| Are the new screens right (Q243)? | **Yes,** with the changes already in U3.3.12 and U3.3.13 |
| Medium with or without 4× MSAA? | **Without.** Medium already ships so (`MobileRendering.cs`); no code change. This departs from the [recommendation of U3.2.4](#where-unity-still-looks-worse-than-the-web), made before the memory was measured: it costs 17 to 21 MiB and Medium is over its budget (OI-33) |
| Do the results stay after late taps, and is the half second right (OI-26, Q267 A)? | **Yes** |
| Are sound, VoiceOver and the feel compared with the web game acceptable? | **Yes** |

**Limits.** These are short answers to grouped questions, without notes for each step, screen or VoiceOver page. They do not waive the memory budget (OI-33) or the long frames (OI-25). VoiceOver is checked again in session E.

## U3.3.9 to U3.3.11 Before iPhone build C

Implemented 2026-12-29 by Claude Code (Unity) in tests and one tool; **no app file changed**. The owner approved the plan, Q280 A and the three PlayMode files of .10 the same day. **Automated evidence from the Editor and Python on Windows only: no iPhone, no iOS build.** The independent check is U3.4.5.a.

### .9 The 48 bytes of the race test (OI-27)

**The source is the measurement: Unity's profiler records one allocation in two pieces when the frame changes in the middle of it.** Only one of the two gets the call stack, so the test counted the other one as an allocation without a source. Neither the app nor .NET allocates anything extra.

A temporary probe asked Mono itself how much the clean-up thread allocates, and compared that with the profiler:

| Probe | Allocations by Mono | In the profiler |
| --- | --- | --- |
| Three rounds of 4,000 planted allocations of 48 bytes | 4,004 each | 4,004 with a name, **plus** 23, 34 and 32 without one |
| Only the real `Gen2GcCallback` objects of .NET, 600 forced collections, moved onto the frame change by a wait | 3 or 4 each | In 174 collections **exactly one piece more**, 48 bytes, without a call stack, always next to the frame change. In all others the same number |

- **It fits both recorded failures:** all usual pieces of the array pools at tick 721, one nameless piece of the same size at tick 720. Those two runs cannot be examined again; that they were the same thing follows from the pattern, which the probe repeats.
- **Ruled out:** a second collection right after the first. In 600 tries no object was taken twice and no nameless piece appeared.
- **The test now** joins two pieces if the first ends with its frame, the second is the first of the same thread in the next frame, begins exactly at its start and has the same size. They count once, by the name that either has. Without a name in both they still count. **Nothing new is left out, and the limit stays 0 bytes.**
- **New control** `AnAllocationAcrossAFrameChangeCountsOnce`: 63,000 to 75,000 planted allocations on that thread in each full run, all found once and by name, across 20 frame changes. Every race test also plants ten and must find each that was collected.

| Planted fault | Result |
| --- | --- |
| Joining switched off | The control fails: 32 pieces without a name |
| One foreign allocation of 48 bytes on the clean-up thread during the race | The race test fails: 48 bytes, with the method's name |

### .10 Seven memory tests without Unity's counter (OI-24)

`AllocationMeter` holds the measurement of `CarLookTests`: what the profiler recorded for exactly this block on this thread. Every measured block ends with a control that must be found once. `RaceAllocationTests`, `CourseCameraTests`, `RaceSessionTests` and `CarLookTests` use it, and with the owner's approval `RacePlayTests`, `RaceScreenPlayTests` and `SoundPlayTests`. No test uses `Recorder.Get("GC.Alloc")` or `AllocatingGCMemory` any more.

- **Counted:** 0 allocations in 22,469 ticks on all ten circuits. The screen reader allocates once for its first announcement, as the test allowed before, and then nothing in 1,127 frames.
- **Shown to fail:** one planted allocation in each of the nine measured loops. Each test failed and named the block and the method.
- **Shown not to fail by chance:** 3,000 empty blocks counted 0 while two other threads made 694,242 allocations.

### .11 The certificate check of the hosted build (OI-30)

`probe_transfer.py` gives Python only those authorities from Windows that are still valid. Certificate and name checks stay on, and an empty list is refused. A failure names its reason without quoting an answer.

- `test_hybrid.py`: 54 of 54, 49 before. The new tests build throwaway certificates and connect in memory, because the antivirus program on this PC signs even local connections again.
- **Six planted faults, all caught:** expired authorities kept, name check off, no certificate check, any answer accepted, empty list falls back, answer text printed.
- With the real Windows store, 94 of 112 authorities remain. Two anonymous reads from Claude Code's shell got 404 from both hosts.
- **The owner's text-file probe, 2026-12-29 on `df9a4f47`, from his own window and without the local helper: the certificate part passed, the probe did not.** Both hosts answered 404. Then GitHub accepted [run 52481815658](https://github.com/Albert-Gil/RoadsterRace/actions/runs/52481815658) (08:28 UTC) but created no job in ten minutes, and the probe ended with `FAIL stage=exchange-cleanup exit=1`, because the run did not end. The draft was deleted and there are no exchange artifacts.
- **Probably a fault at GitHub, not proven.** With the owner's approval a cancel and a force-cancel were sent. GitHub refused both (HTTP 409, "has not been queued yet"), although it lists the run as queued. No other run was active, the workflow file is unchanged since the runs that passed, and GitHub reported no outage.
- **The late run, seen by the PM the same day:** it started at 08:50 UTC, 22 minutes after the dispatch, and failed because its draft was already deleted. So GitHub was slow to start it.
- **Second probe, 2026-12-29 on `550cab45`, from the owner's window and without the helper: passed.** [Run 52486561360](https://github.com/Albert-Gil/RoadsterRace/actions/runs/52486561360), all three jobs green, and no exchange artifact is left; the script removes those only after GitHub has confirmed that the draft is gone. The PM read this on GitHub; the printed exit code was not handed over. OI-30 closed.

### Checks on `307e7f7f`

| Check | Result |
| --- | --- |
| `ARaceFrameAllocatesNothing(False)` alone, 20 runs | 20 of 20, 0 bytes each. **In run 20 a frame change cut one allocation, and the test joined it**; in the other 19 none was cut |
| Each of the eight converted memory checks alone, ten runs | 80 of 80 |
| Full EditMode | 212 of 212 |
| Full PlayMode, three runs | 95 of 95, **94 of 95, 94 of 95**. All memory tests passed in all three, 0 bytes while racing. The failure is the stall test, below |
| `pnpm typecheck`, `pnpm test`, `pnpm build` | Pass; 1,950 passed, 19 skipped (`c156bf17`) |

**The stall test failed in two of the three full runs (OI-25).** `StartAndRestartNeverHoldTheMainThreadOnAnyCircuit`, last stage (lines until two collections) on Snowy Tahoe:

| Full run | Frames over 100 ms |
| --- | --- |
| 1 | None |
| 2 | 206.3 ms (this thread did not run for 205 ms) and 138.5 ms (138 ms) |
| 3 | 272.0 ms (271 ms) |

- **The [known pattern](#the-pause-of-oi-25-caught-once):** no collection in those frames, no wait of Unity over 1 ms. In the result files still on this PC it is in 4 of 13 full runs, always at this stage of this circuit. The cause is still unknown. Windows logged nothing new; `ControlCenter.exe` started PowerShell every 4.3 seconds in all three runs, also in the one that passed.
- **Not from this turn, as far as can be seen:** in all three runs the test ran before every PlayMode test changed here, and no app file changed. Whether the shortage of memory on the PC played a part is not known.
- **The gate of .9 asks for three full runs that pass, so it was not met to the letter. The owner accepted .9 with this failure on record (2026-12-29).** That covers only .9, not IPA C. The failed test was not repeated to get a pass.

**Runs:** one Editor at a time, 2026-12-29 from 04:14. Claude Code's own memory guard stopped the script twice because the PC was short of memory (about 05:00 and 08:34). Both times Unity went on and finished its run; no run was repeated or left out.

**Not run:** iPhone and iOS export. Also not .NET, the 80-race corpus, browser, duel and legacy checks: no file they cover changed.

## U3.3.16 and U3.3.17 The stall test, iPhone memory and long frames

2026-12-29, Claude Code (Unity): `d3a035f3` (U3.3.16) and `df26bc0c` (U3.3.17). **Everything measured in this turn ran in the Editor on the owner's PC. iPhone figures below come from the files of [session B](#u3210-iphone-session-b-measurements); nothing new ran on an iPhone.**

### .16 The pause of the stall test (OI-25)

**The cause: a lock inside the Windows graphics kernel, taken about every ten seconds for the PC's NVIDIA card (RTX 3060 Laptop, driver 32.0.16.1088), usually for 70 to 350 ms.** Unity's main thread waits for it when it hands work to the card. It is not the app and not the test. The wait and the call are measured. That the card's driver does the work meanwhile is concluded: only this card is affected, and a kernel thread is busy at that time.

| Observation | Result |
| --- | --- |
| Unchanged code, the 50 PlayMode tests up to this one, four runs | 50 of 50 each, no pause |
| The same with the last stage 20 times instead of once | Failed. Clean until the 12th time, then a pause every 10.3 to 10.6 s, whatever the test was doing |
| The stall test alone with that stage 6 times, four runs in a row | A pause in every one of the 24 stages, 137 to 353 ms |
| What the main thread was in, 14 pauses of one run | All 14: `NtGdiDdDDISubmitSignalSyncObjectsToHwQueue`, waiting for a kernel resource from beginning to end. The same thread of the `System` process was running in 21 of 29 looks at the first pause and in all or all but one at the others |
| **A small Direct3D program without Unity,** a tiny job every 4 ms | **NVIDIA card: 67, 98, 79 and 80 ms, 10.2 to 10.4 s apart. Intel graphics of the same PC: at most 0.4 ms.** A second run on the NVIDIA card had 13 pauses: ten in that rhythm (68 to 113 ms) and three between them (88, 339 and 587 ms) |

- **Why it came and went.** All five stored runs with a pause had "session unlocked" as the last session event of Windows before the stage. None of about 45 stored runs without one had. This is a pattern in the log, not a controlled test.
- **Not known: which program or timer makes the driver do this.** No process stood out just before 13 pauses. The runs without `ControlCenter.exe` were not made: the comparison without Unity had already named the lock. Whether that program triggers it is open.
- **Ruled out for the pauses that were caught:** garbage collection, memory read back from disk, waiting for a processor (Windows gives each of them another reason), and a shortage of memory (3.6 to 4.3 GB free).

**The test now** has a second thread ask Windows, about every millisecond, what the main thread waits for (`Tests/PlayMode/GraphicsLock.cs`). It leaves out only the time in a wait for a **kernel resource** in a call named **`NtGdiDdDDI…`**, and lists each one in its report. The limit is still 16.7 ms, and no pause is recognised by its length. When Windows gives no answer, nothing is left out.

- **Planted stops of 150 ms still count in full:** sleep 151.1, busy loop 151.3, a lock of the app 173.4, garbage collection 169.7, the app's own heavy graphics work 153.5 ms. The older planted 250 ms are still found and explained.
- **Three runs of the test with the pause present: passed.** Kept apart: 257.3, 311.0 and 242.8 ms; longest other frame of that stage 8.1, 9.9 and 10.6 ms.
- **Limit of the method:** if the app itself once made the driver hold this lock, the test would leave that out as well. It would be in the report's list. The planted graphics work did not cause it.

### .17 Memory at Medium (OI-33)

**A change from High leaves nothing behind.** In a race at Medium, the Editor holds the same textures (85.9 MiB in Editor sizes), meshes (11.9) and sounds (2.3) after a start at Medium and after a change from High. On the iPhone, session B shows the same in the test scene: 415.7 at Medium, 499.9 at High, 417.8 back at Medium.

**One waste is named: 14 MiB.** Unity cannot compress a texture for iOS that has smaller copies (mipmaps) and a side that is not a power of two. It then stores 4 bytes per pixel, although the settings ask for compression. Of our textures, 10 are like that, and no texture with both properties is compressed. A format set by hand for iOS does not help (tested on copies); a size that is a power of two does:

| Texture | Now, MiB | As a power of two, ASTC 4×4 |
| --- | --- | --- |
| `newport-island.png`, 2048×1536 | 16.0 | 5.33 (2048×2048) |
| `asphalt-v1.png`, 768×768 | 3.0 | 1.33 (1024×1024) |
| `coastal-embankment-v1.png`, 768×768 | 3.0 | 1.33, same format and size as the one above |
| **Together, always loaded** | **22.0** | **8.0** |

- **That is not enough for certain.** Session B's 410 to 419 MiB would become 396 to 405: calculated, not measured. Session A's app (384.5 MiB) had the same three textures, so they do not explain the growth since then.
- **Seven pictures of the menus** have the same fault: `circuit-coastal-launch.jpg` 5.9 MiB and six `car-*.png` with 5.3 MiB each. None is loaded in a race. Nine more circuit pictures would each cost the same.
- **Not changed here.** The textures belong to Graphics and the pictures to UX/UI, so they go back to the PM. It should be settled before the other nine circuits are baked.
- **Where the rest is, is not known yet.** Named for a race: textures from files 23 MiB, C# memory 25 to 36, meshes up to 12, sounds 2. The iPhone already uses 320 MiB at its first frame, and the Editor cannot show what Unity, Metal and the program itself take there. The next export says it for every run (`memoryParts`), as far as that kind of build has the counters.

### .17 Long frames and strokes

- **The ten frames of session B, by their place:** four are the first full frame after the launch; four are the frame that opens the test scene, which only test builds have; two are on Home while the phone was being turned. What took the time in them is not in those files.
- **The next export names it.** Every frame over 100 ms is listed with what the app did in it, measured where that matters, and with Unity's own report ([fields](../../../unity/README.md#long-frames-memory-parts-and-strokes-in-the-export-u3317)). Frames between two runs are included. The list holds 256 for each launch and counts any after that; session B had ten. Shown by a planted stop in the app and by five cases on a planted clock. A frame that is not long allocates nothing (600 frames).
- **Touch to ink:** the drawing screen told the probe when the line had its first point, but not when the touch began. Now it does, in `BootstrapInfo`. The new test draws through the real screen and finds one sample per stroke in the export; without the change it finds none.

### Checks on `b2c38f7b`

All in the Editor on the owner's PC (Unity 6000.3.30f1, iOS as the active target). Nothing here ran on an iPhone.

| Check | Result |
| --- | --- |
| Full EditMode | 212 of 212 |
| **Three full PlayMode runs, one after another** | **105 of 105 in each.** The driver's pause came in two of them, and the stall test kept it apart by name: 269.5 ms in the first; 216.6 and 130.8 ms in the third. All but 2 to 3 ms of each was the named wait. None in the second. Planted stops of 150 ms: 150.5 to 173.1 ms counted |
| `DiagnosticsRecorderTests` and `SoloRacePlayTests` | 43 of 43 |
| `git diff --check` | Clean |

**The first round, on `df26bc0c`, failed:** EditMode 212 of 212, but 103 of 104 in all three PlayMode runs, each time in the new test `TheExportNamesWhatTheAppDidInALongFrame`. The stall test and its five planted stops passed in all three.

- **Cause, in my own change.** The list of long frames ended at 64, and one recorder serves the whole test process. The tests before had filled the list, so the test's own frame was dropped and it read one that was 14 to 15 minutes older. A list filled on purpose gives the same failure in the test alone.
- **Fixed in `b2c38f7b`.** The list ends at 256, the figure of Core's stalls. The two tests about the export begin with an empty record, and a new test checks that a frame without room is counted. With 300 planted frames the repaired test passes.

**Not run:** iPhone, iOS export and .NET tests (no `Core` or `Game` file changed); `test_hybrid.py` (no Python tool changed); `pnpm` typecheck, test and build, browser, duel and legacy suites (nothing they read changed); the runs without `ControlCenter.exe`.

## U3.4.8 The bake check is repeatable (OI-29)

2026-12-29, Claude Code (Graphics), on the owner's PC. **Two causes, both measured. Newport was not baked again and no tolerance was added.**

**1. Which graphics card draws.** The PC has an Intel and an NVIDIA card, and the bake let Windows choose. The unchanged tool, with only the card forced from outside:

| Card | Against the committed Newport files |
| --- | --- |
| Intel UHD Graphics | Every file the same |
| NVIDIA RTX 3060 | 8 of 11 pictures and `Venue.bytes` differ, the same names in both runs. Shapes and counts match |

The [failure of 27 December](#u328b15-and-14-both-memory-tests) also had 8 of 11 pictures. So Chrome most likely used the NVIDIA card that day. That is concluded, not recorded: nobody noted the card then, why Windows chose it is not known, and the driver warning of that day did not come back in any run.

**2. File watching.** The tool asks Vite for `watch: null`. Since `vite.config.ts` has its own `watch` setting (`fe5fa6b3`, 25 December, OI-12.1), Vite drops that `null` when it merges the two. A run then set up 12,575 to 24,379 watchers, file reads waited up to 13 s, and Chrome's first tab took 14.8 s instead of 0.1. That leaves half of the 30 s limit for the first page, and explains the page-load timeouts (27 December, and once today).
One more run today gave no result in 200 s and was stopped. It did not happen again, so its cause is not proven.

**Now** the bake asks for the Intel card and stops with a message on any other, and switches watching off after the settings are merged. `visual-compare.mjs` had the same fault and uses the same server. `WEBGL_BACKEND` is no longer needed for the bake.

| Check | Result |
| --- | --- |
| `venue-bake.mjs coastal-launch --check`, one after another | **6 of 6 passed,** 18 to 20 s each (35 to 36 s before) |
| Planted in the running game: one corner moved 1 cm, one colour by 0.01, one pixel of a sign | Each refused, with the file named |
| Planted: page error, console warning, NVIDIA card | Each refused, with the reason |
| Tool tests (`node --test`) | 75 of 75, three of them new: no watching, only this card, one changed bit in a mesh, colour or picture |

**For Unity:** `unity/Tools/capture-u15.mjs` has the same `watch: null` line. It is not a Graphics file and was not changed.

## U3.3.8 Time Trial ghost car

2026-12-29, Claude Code (Graphics), on the owner's PC, Unity Editor. **The gate is met. No screen shows the ghost yet: U3.3.7 connects it.**

`GhostCar` (`Runtime/Vehicles/GhostCar.cs`) shows the best lap as a see-through car in the web's pale cyan, with a brighter edge. It reuses the joined car mesh. It has no contact, sound, smoke, shadow or place in the race.

**For U3.3.7:** make one `GhostCar` beside the cars, then once per frame `ghost.Present(run.Ghost(out var pose), pose, terrain)`. `terrain` is the circuit's `TrackQueries` on Tahoe and is left out on flat circuits.

| Gate | Result |
| --- | --- |
| Easy to tell from the player's car, Medium and Low, beside the web | Yes, in Claude Code's judgement: `newport-ghost`, `newport-ghost-low`. Also with the silver car and its thrust vapour: `newport-ghost-vapour` |
| Follows a recorded lap, and is gone without one | `GhostCarTests`: every frame of a Newport lap within 1 mm |
| On the ground | Same place and tilt as a real car, on flat road at 0, 3 and 24 m and over a Tahoe lap |
| Memory | 0 bytes in 600 frames |
| Draw calls, one car | 64 → 66, at Medium and at Low |
| Time per frame on this PC | No measurable difference: GPU 0.38 ms at Medium and 0.22 ms at Low, with and without |

**The real car always wins.** At the start of a lap the ghost stands inside the player's car. `Car.shader` marks the car's pixels in the stencil buffer and the ghost leaves them out. A first try that lowered the ghost's depth made it patchy.

**Existing pictures:** 9 of 10 are the same to the pixel before and after. `newport-harbour-high`, which has no car in it, differs by at most 2 of 255. Its cause was not looked for.

**Two faults in the picture tool, both fixed:**

- With the Editor already open, it did not load files changed on disk, and took pictures of the old ones without a word. Now it loads them first and stops if the code does not compile. Checked with a ghost turned magenta on disk.
- `UnityCapture.Cost` measured the app's Home screen (1 draw call) since the app opens there. It now opens the test scene and stops if the circuit is not drawn. The 64 draw calls are the figure of 23 December for this view.

Pictures, local only: `artifacts/visual-compare/u338`, `u338-before` and `u338-after`. **Not checked:** an iPhone, and the ghost on Tahoe in a picture.

## U3.4.1 San Diego Fleet and LAX

2026-12-29, Claude Code (Graphics), on the owner's PC, Unity Editor. **Both circuits are baked and in Newport's look. The owner accepted the pictures the same day (Q287). Nothing was measured on an iPhone (session C).** No button leads to them before U3.4.4: the test scene opens them by ID (`TestScene.LoadCircuit`), which the picture tool uses.

| Gate | Fleet | LAX |
| --- | --- | --- |
| Bake check | Passes | Passes |
| Parts and triangles as in the running web game | 9 meshes, 88,692 triangles | 10 meshes, 77,732 triangles |
| The drawn road is within 8 cm of the height the race uses, and nothing solid stands on it | Every point of the centre line, except the jumps across the water | Every point of the centre line |
| Every collision footprint has a visible object | 114 of 114 | 344 of 344 |
| Cars of the recorded race stand on their road, and the shade lies below them | Four cars, whole race | Four cars, whole race |
| Size in the repository | 3.1 MB | 2.8 MB |

[`RaisedVenueTests`](../../../unity/Assets/RoadsterRace/Tests/EditMode/RaisedVenueTests.cs) holds these gates for both. "Visible" means at least 60 % of the box's height and length: aircraft and towers do not fill their boxes, and the lowest measured is 62 % on Fleet and 96 % at LAX. Painted lines lie up to 18 cm above the road, as on the web.

**Cost on this PC,** at the size of an upright phone, 300 frames of the running replay. Times are the median in milliseconds with four cars. Budget at Medium: 90 draw calls with one car, 150 with four.

| Whole course | Draw calls, 1 car / 4 cars, Medium | Medium, CPU / GPU | High: draw calls, CPU / GPU |
| --- | --- | --- | --- |
| Newport, same run | 78 / 84 | 1.5 / 0.43 | 98, 1.9 / 1.27 |
| San Diego Fleet | 33 / 39 | 1.6 / 0.43 | 53, 2.3 / 1.06 |
| LAX | 35 / 41 | 1.5 / 0.38 | 55, 2.3 / 1.20 |

In the race camera both need 28 draw calls at Medium and 42 at High. These figures cannot be converted to an iPhone. They only say that neither circuit is heavier than Newport for the graphics card here. Newport's graphics time at High on the iPhone was close to its limit in session B.

**What each circuit needed**

- **Data.** The recorded races of both circuits hold no positions. `newport.mjs` runs them again from their own inputs and stops unless every tick has the recorded fingerprint. It adds the height of the road below each car.
- **Fleet, moving parts.** Radars and helicopter rotors are a new kind of motion, `turn`: every corner carries its own axis and speed. The bake checks it against the web game at five moments, to 2 mm.
- **Fleet, water.** `Sea.shader` can now be deep water without a beach. Ships cast a strong shade on it, which shows how high the decks are. Newport's values are the shader's defaults.
- **Cars.** The shade, dust, tire marks and nose angle of a car follow the deck, ramp or bridge below it. Before, they were always at ground height zero. In a played race that part (`CarMotion.On`) is only covered by its unit test until U3.4.4.
- **Light.** The sun's direction now comes from each bake, and each circuit has its own sky.

**Existing pictures.** Tahoe is the same to the pixel. Newport's nine differ by at most 2 of 255, in up to 1.4 % of the pixels, and 99 % of those are water: settings in place of fixed numbers round differently. One picture at High also has a few pixels that differ by up to 14, from the sun's direction rounded to six digits. Newport's baked files did not change.

**Score** (Claude Code's own judgement, 1 to 5, three is the floor): Newport 4 throughout. Fleet: colour 4, style 4, light 3, silhouette 4, feedback 4. LAX: 4 throughout. Fleet's light gets 3 because road and deck are almost equally dark, as on the web, so the white edge line does most of the work. At Low both stay readable.

**Pictures are not shared between circuits.** Fleet and LAX have three pictures of together 0.2 MB; two of them are copies. The size is in the shapes. Sharing would save almost nothing and tie the bakes together. Worth another look only if a later circuit brings large copies.

Pictures, local only: `artifacts/visual-compare/u341-fleet`, `u341-lax` (`*-pair.png` shows web beside Unity), `u341-motion`, `u341-old`. **Not checked:** an iPhone, memory, a race started from the app's own screens.

### Checks, and Unity's crash on closing (OI-34)

All on the code of `84012669`, this PC. The bake checks, tool tests and EditMode ran in the working copy before the commits.

| Check | Result |
| --- | --- |
| `venue-bake.mjs coastal-launch san-diego-fleet lax --check` | Passed |
| `newport.mjs --check` | Passed |
| Tool tests (`node --test`) | 79 of 79 |
| EditMode, open Editor | 229 of 229 |
| PlayMode, open Editor | **99 of 105** |
| PlayMode, separate Unity process, twice | 105 of 105 each; **Unity crashed on closing both times,** after the results were written |

**The six failures in the open Editor** did not come back in the separate process: the stall test, both memory tests, the camera test and two export tests. Two of them name the size of the docked game window. The memory tests counted network code, most likely the Editor answering the status questions of the command line. PlayMode is best run with `unity test`, with the Editor closed.

**The crash.** Both dumps show the same place: Unity saves its cache of graphics pipelines while it closes (`D3D12PipelineCacheLibrary::SaveCache`), and Windows' `D3D12Core.dll` reads memory that is not there. No code of the project is involved at that moment.

| Version, each with `unity test` | Full PlayMode runs | Crashed on closing |
| --- | --- | --- |
| `b2c38f7b`, 29 December, morning | 3 | 0 |
| `456ec580`, before this turn | 1 | 0, and it saved the cache |
| This turn | 2 | 2 |
| This turn, five short runs (1 or 12 tests) | – | 0 |

So this turn's changes probably set it off, perhaps through the changed shaders. **Not proven.** The cache is `%LOCALAPPDATA%\Temp\Albert Gil\Roadster Race U1\dx12_editor_pso_cache_lib.bin`; all copies of the project share it. A full run with a new cache was started to see whether an outdated file is the cause, but the system stopped it when the PC ran out of memory. **Why it matters:** `export_ios.py` stops when `unity test` ends with an error, so the crash can stop the export of iPhone build C. The iPhone does not use Direct3D.

**Added by the PM, 2026-12-29.** Read in the two crash dumps (16:41 and 17:07) and the script; no new run. Both crashed runs were started without `-nographics`, so they used Direct3D. `export_ios.py` starts both test runs and the export with `-nographics`, and the logs of earlier exports show Unity's empty graphics device ("Forcing GfxDevice: Null"). **So the crash probably cannot stop the export; not proven.** U3.3.18 shows it with one full run. The Editor's cache file is no longer in its folder, so the next normal run starts with a new one. The dumps hold a Unity access token: do not share them.

## U3.3.18, U3.3.7, U3.3.14 and U3.3.15 The closing crash, the modes in the app, the closed lap and finished cars

2026-12-29, Claude Code (Unity): `6ab9c609` (.18); `3d46ac19`, `25744c4b` and `726aab07` (.7); `45b4d5cd` (.14); `0319f3be` (.15). **Everything ran in the Editor on the owner's PC; nothing here ran on an iPhone.**

### .18 Unity's crash on closing (OI-34)

The test steps of the export, on a clean copy of `13f1cc4d`, the version before this turn. There was no pipeline cache file at the start.

| Run | Tests | Unity closed |
| --- | --- | --- |
| EditMode, `-nographics` | 229 of 229 | Without a crash |
| Full PlayMode, `-nographics`, as the export starts it | **101 of 105** | Without a crash, but `unity test` ends with an error because tests failed |
| Full PlayMode with the graphics card, new cache | 105 of 105 | Without a crash, exit code 0; the new cache was saved |
| **After the fixes, final code: full PlayMode, `-nographics`** | **119 of 119** | Without a crash, exit code 0 |
| Final code: full PlayMode with the graphics card, the cache already there | 119 of 119 | Without a crash, exit code 0 |

- **The crash does not reach the export:** no crash in two full runs without a graphics card, and that code path has no Direct3D.
- **An outdated cache file was probably the cause of the crash.** With a new one it did not come back in two full runs. Not proven: the old file is gone.
- **Found on the way: the export of build C would have stopped anyway.** Its last run was before the tests of 29 December. Three of them need a graphics card, which `-nographics` takes away (`AStopOfTheAppIsNeverKeptApart(Graphics)`, `EveryStrokeOfTheDrawingScreenIsInTheExport`, `TheExportNamesWhatTheAppDidInALongFrame`). They now work without one. Nothing is skipped.
- **The fourth is the stall test of OI-25.** In the full run 20.7 and 23.8 ms, while Claude Code was compiling on the same PC. Alone on a quiet PC it failed again, once with 207.5 ms, in which the main thread did not run for 207 ms. A temporary test then recorded what the main thread waits for: in about nine minutes one stop, 549 ms, **waiting for a kernel resource in Windows' `NtUserPeekMessage`**. No collection and no code of the app was involved. That is the kind of wait of [U3.3.16](#16-the-pause-of-the-stall-test-oi-25), in another call, because Unity hands nothing to the card here. `GraphicsLock` now also knows this one call by name. The limit is still 16.7 ms, and all planted stops still count in full. **Open:** which program holds the lock, and that the 207.5 ms were the same wait (its call was not recorded).
- **The approved plan said "no code" for .18.** Three test files changed all the same; the owner approved that afterwards, on the same day (Q292): `GraphicsLock.cs`, `RaceFlowPlayTests.cs` and `SoloRacePlayTests.cs`. No app file, and `export_ios.py` is unchanged.
- **Time limit of the export:** it stops PlayMode after 1,800 s. The full run without a graphics card took 1,327 s before this turn and 1,630 s now. **The tests of U3.3.4 will need more; the limit in `export_ios.py` has to rise before build C.**
- The memory guard of Claude Code stopped the script around the normal run at 18:57. Unity itself went on; its result file and exit code were read. None of the first three runs was repeated or left out.

### .7 The modes in the running app

| Gate | Result |
| --- | --- |
| One PlayMode test per mode, through the phases of the running app | `ModePlayTests`: Time Trial, multiplayer, tournament, tutorial. The laps are drawn with a finger and the presses are touches on the pads |
| Stored races of 2, 3 and 4 people through the pads of all seats | `2p-1l`, `2p-1l-hazard`, `3p-1l`, `4p-1l` and `4p-2l` of Newport: every tick hash and finish time. Up to **eight fingers** at once |
| A round counts exactly once | It is stored in the frame of the finish. The app is sent to the background in that same frame, and a second count is refused. An unfinished round is not stored. A counted round cannot be restarted |
| The tutorial | Freezes at both prompts at the same tick as without an app; page and camera stand still; the other ability does nothing; a pause in the freeze comes back to the same question; no lap, tour, medal or challenge file |
| The ghost on, off, and without storage | The same hashes in all three |
| Nothing is written while racing | The lap file appears only at the pause or the finish, and the tour file does not change during a race |
| **0 bytes per racing frame** | Time Trial with ghost and a new best lap (2,567 frames), four people in a tour round with all pads held (1,061), tutorial (1,196), Solo Race with and without the screen reader (3,707 each): 0 bytes |
| Several people, one camera | From the first second on, every car that still races is in the picture in every frame, also for 177 frames after player 1 is home |
| Solo Race unchanged | Full EditMode and PlayMode, 80 of 80 races ([below](#checks-on-726aab07)) |

- **Planted faults:** a wrong seat, any ability accepted by the tutorial, the ghost setting ignored, and the lap stored while racing. All four were caught.
- **Once per start of the app,** Unity's UI creates a list at the first change of lap: 462 bytes in the Editor, more than half of it a check that exists only there. As in the test of Solo Race, the measured race follows one that has already been through this.
- **One test of Solo Race changed.** `AFinishRightBeforeTheResultsLeavesNoGlide` used the lines of two people. There the camera now stays until the last one is home, as on the web, so the test runs a recorded race of one person with CPU drivers.
- **`UiHost.cs` has connections only (Q292):** the shared camera, the tutorial's freeze and no change of the graphics step during it. No layout or look.

**What U3.3.4 calls.** Nothing on screen starts these modes yet.

| For | Call |
| --- | --- |
| Drawing in turn and the ready vote | `DrawingTurns`: `Accept(line)` gives the next phase, `Ready(seat)`, `Race(track, laps, mode, difficulty, seed, tour)` builds the race |
| Start and restart | `Race.Start(setup, mode)`. `Race.Restart()` is false for a counted round |
| Pads | `Race.PadsOf(seat).Place(ability, square)` for every person. `RacePage` places only seat 0 |
| Time Trial | `Race.Trial`: `Best`, `NewBest`, `ShowGhost`; `Race.Laps` for the best lap in setup |
| Tournament | `Race.Tour`: `Saved`, `WouldReplace`, `Start`, `Resume`, `BeginRound`, `Replay`, `AsksBeforeLeaving`, `Leave`, `Discard`, `Incompatible`, `SaveFailed`. **The round is stored by the app; a screen never calls `Commit`** |
| Tutorial | `TutorialRun.Race(track, line)` with `GameMode.Tutorial`; `Race.Lesson.Awaiting` and `.Progress` in phase Coaching. The race page stays |

Still missing, and part of U3.3.4: pages for Handoff, TourIntro and TutorialIntro (empty now); names and paints of several people (`UiHost.Racers` is player 1 with CPU drivers); a start other than Solo Race on the ready page; loading the circuit when the tutorial is opened from Home (it is loaded at Setup only); the pads for VoiceOver during the freeze; `Tour.Leave()` before any other race. When the results open, the camera goes to the whole course at once, as it did before.

### .14 The closed lap (OI-32)

As soon as a lap is accepted, the drawing and the preview show the step that closes it, in the whole-lap and in the sector drawing. Undo takes it away and gives back the line before. A lap that is not accepted shows nothing of it. A lap that crossed the line itself keeps the drawn line, with its overshoot, and gets no step.

Only what is shown changed: `DrawingSession.Shown` is the drawn line plus that step. The raw line, the tolerances, the pace, the validation and `Core/**` are the same. Four new .NET cases and two PlayMode cases; three of the four and both of the two failed before the change.

### .15 Finished cars (OI-31)

A car disappears in the frame of its last finish, not at the end of an earlier lap; the player's own too, also when it is the only one. In the stored race `4p-2l`, run twice with a restart between: every frame checked, 335 frames with a car at home and others racing, all hashes and finish times as recorded, and all four cars back at the start. The test failed before the change.

**The camera does not jump:** it eases over to the cars that are left with the web's own formula. In the frame of a finish it moves 2.7% of its height at most; at once it would be 17%.

### Checks on `726aab07`

| Check | Result |
| --- | --- |
| EditMode, `-nographics` | 230 of 230, none skipped |
| Full PlayMode, `-nographics` | **119 of 119** |
| Full PlayMode with the graphics card | 119 of 119 |
| 80 recorded races | 80 of 80, no divergence |
| .NET, all projects | 386 passed, 1 skipped as before (Core 95, Game 95, Room 196) |
| `git diff --check` | Clean |

**Not run:** iPhone (session C), VoiceOver, iOS export; `pnpm`, browser, duel and legacy checks, because nothing they read changed.

## U3.3.19 Three Newport textures compressed (OI-33)

2026-12-29, `ea3547da`, Claude Code (Graphics), Editor on the owner's PC with the iOS build target. **No iPhone was measured, so OI-33 stays open.**

| Texture | Baked file | Before: size, format, MiB | After: size, format, MiB |
| --- | --- | --- | --- |
| `newport-island.png` | 2048×1536 | 2048×1536, RGBA32, 16.00 | 2048×2048, ASTC 4×4, 5.33 |
| `asphalt-v1.png` | 768×768 | 768×768, RGBA32, 3.00 | 1024×1024, ASTC 4×4, 1.33 |
| `coastal-embankment-v1.png` | 768×768 | 768×768, RGBA32, 3.00 | 1024×1024, ASTC 4×4, 1.33 |
| **Together** | | **22.00** | **8.00** |

- **Where the figures come from.** Formats and sizes are read from the imported textures; the MiB are Unity's own storage size of each for iOS. All 14 circuit pictures together: 23.09 before, 9.09 after; the other 11 were compressed already and keep their size and format.
- **What changed.** Only `VenuePictures.cs`: a side that is not a power of two is enlarged to the next one while importing (`npotScale` ToLarger). The 14 `.meta` files record that setting. No baked file changed.
- **The setting alone was not enough.** Unity's own enlargement made the asphalt visibly softer in the close view `newport-car`. On copies: fine detail 18.95 in the file, 13.38 after Unity's enlargement, 13.42 with compression as well. So the enlargement blurs, not the compression. The importer now enlarges such pictures itself (bicubic) and makes the smaller copies with correct rounding, because Unity's `Apply(true)` made distant views about 0.5 of 255 darker. **U3.3.20 will meet the same blur.**
- **Pictures.** Nine Newport views before and after, seven at Medium and two at High, in `artifacts/visual-compare/` `u3319-before`, `u3319-after`; the most changed parts at full size in `u3319-after/crops-final.png`. No change is visible there. Mean difference 0.2 to 1.3 of 255, all in the fine grain; brightness moves by less than 0.1. Two sets without a change are equal, apart from at most 4 of 255 in one view.
- **San Diego Fleet and LAX** equal the pictures the owner accepted (Q287) in all 12 views, apart from at most 0.001 % of the pixels in LAX. All 12 were taken with the new setting, five of them again with the final importer, which skips pictures that are already a power of two.
- **Owner decision Q293:** the test `PicturesKeepTheirDisplayValuesAndSize` demanded the baked size, so it had to change. It is now `PicturesKeepTheirDisplayValuesAndAreCompressed`: next power of two, and compressed. With the old setting planted, it fails.

**What this means for the iPhone: calculated, not measured.** 14 MiB less in every Newport race would turn session B's 410 to 419 MiB into 396 to 405, so the limit of 400 is still not certain. Session C measures it.

| Check | Result |
| --- | --- |
| `venue-bake.mjs --check`, three circuits | Passed, baked files unchanged |
| Fresh import without a graphics card, as the export runs | Same content as with it, all three (hash) |
| EditMode, without a graphics card | 230 of 230 |
| PlayMode, class `NewportPlayTests` only, without a graphics card | 8 of 8 |

**Not run:** iPhone, iOS export, the full PlayMode run (last passed on `726aab07`; build C repeats it), stored races and .NET (no rule or game code changed); `pnpm`, browser, duel and legacy checks, because nothing they read changed.

## U3.3.4, U3.3.12, U3.3.13 and U3.3.20 The screens of every mode

2026-12-29 and 30, Claude Code (UX/UI), Editor on the owner's PC with the iOS build target, simulated touches. **No iPhone, no VoiceOver:** both in session C. Pictures: git-ignored `artifacts/ui-u334/` on the owner's PC.

### .20 Seven menu pictures compressed (OI-33)

`7b53b499`. **37.55 MiB before, 10.7 MiB after,** read from the import in the Editor. Only the `.meta` files changed.

| Picture | Before | After |
| --- | --- | --- |
| Six `car-*.png`, 1440×720 | RGBA32 with smaller copies, 5.27 MiB each | 2048×1024, ASTC 5×5 with smaller copies, 1.71 MiB each |
| `circuit-coastal-launch.jpg`, 1440×810 | RGBA32 with smaller copies, 5.93 MiB | Same size, ASTC 6×6 without smaller copies, 0.49 MiB |

- **The blur of U3.3.19 does not matter here.** The cars are drawn from thumbnail to full width, so they need their smaller copies and are enlarged. The circuit is drawn near its own size; there an enlargement would show, so it does without the copies. Setup and garage before and after, largest and smallest iPhone, both ways up: no visible change (`u3320/`).
- **For U3.4.4:** the nine other circuit pictures follow the circuit's rule. `MenuPictureTests` fails when a large picture is not compressed.

### .12 Button sizes and .13 The choice of sectors

- **.12, `1392a7b8`, Q295 A.** Thrust is 80 points instead of 73.6, Hop stays 66. THRUST and HOP are 17 points instead of 19, the words of the drawing rail 13 instead of 14. Menus are unchanged. On a phone 375 points high the pause button moves up, clear of the larger pad (`u3312/`).
- **.13, `72ef5636`, Q294 A.** The choice stood alone at the far edge, and a finger on the course before it did nothing. Now **Sectors** is the red first button of the rail, where Race comes later, with **Whole lap** beside it. A touch on the course says "Choose Sectors or Whole lap first." The drawing of sectors itself is unchanged (`u3313/`).
- The owner approved pictures of both before code. He judges them on the iPhone in session C.

### OI-28 Two fingers on a menu

`2b202286`. With several fingers on the screen UI Toolkit gives each the place of the last, so the click of the first is dropped. `Page.Touch` now follows every finger itself, from its own control to the release. Lists and text fields keep UI Toolkit's events. `ManyFingersPlayTests`: 0 of 5 before, 5 of 5 after, with up to eight presses at once. In the same commit `UiHost.Lay` clears its background when no page is open, so U3.3.5 can remove the workaround of `00d25319`.

### .4 The screens

`c68e1859`, `62ca9eb2`, `e6bb05da`, `95b445c9`, corrected in `dab04d4d` and `3286445a`, after the approved layouts of [UX-14](game-mode-consolidation.md#ux-14--screen-redesigns-owner-2026-12-12).

| Mode | Path, walked by one test from Home to the result |
| --- | --- |
| Two to four people | Setup with a garage for each → stages → draw, "Lock in", "Pass to Maya" → "Take your corner" → race with a Thrust and a Hop pad in every corner → results, where all vote on what comes next |
| Time Trial | Setup with the ghost on or off → stages → draw → race with the time of the lap and the best lap → all laps and what changed |
| Tournament | Setup → stages with the strip of races → draw and race → points → next race → champions, also shared ones. "Take a pit stop?" before anybody leaves |
| Saved tournament | Card on Home with progress, leader, Resume and Discard. Discarding or replacing it asks first, and the red answer keeps it. A tournament of an old version gets a notice |
| Tutorial | Three stages → a card for each step → the player's line or an example → a race that stops twice, for Thrust and for Hop, where only that pad works → "You're ready to race." Nothing is stored |

- **Layout:** every new screen on six iPhones, both ways up, normal and largest text, with names of 18 wide letters: nothing cut, covered or outside the safe area; every control 44 points or more with a spoken label of its own.
- **For the first version (Q296 A):** a tournament is a Custom Tour of 2 to 12 races on Newport Island. Fleet and LAX can join in U3.3.5; Full Tour, order and cups follow with U3.4.4 and U3.5.2.
- **Found by looking at the pictures, not by a test:** the example line of the tutorial was accepted but not drawn on the course; on a phone on its side the card for Hop covered the car. Both corrected; the first now has a test.
- **Found by the full runs:**
  - The drawing screen read the circuit a second time when a test opened it directly; six tests failed. Corrected in `dab04d4d`.
  - **The Hop card could allocate in a race.** Unity's worker threads keep text buffers that grow with the longest text so far. The card has 144 letters, the text of the warm-up had 120: 5,184 bytes in one of six runs of the allocation test. The warm-up's text is longer now (`3286445a`), and the tutorial test compares it with every text of the race page. It failed before the change. The warm-up takes as long as before.
- **Different from the mockups:** on the shortest phones on their side with four people, the two time plates stand side by side between the pads. "Take a pit stop?" stands over the page that is left.

**Found for others, not changed:**

1. **`Runtime/App/RaceView.cs`, line 48,** shows the line of player 1 also when several people race. The web hides all lines in Multiplayer.
2. While everybody takes a corner, the web shows the cars on the grid, and at the start a number over each car. Unity has neither.
3. `Game/Camera/ScreenArea.cs` still keeps 73.6 points free for the pads. Thrust now needs 80.
4. `SaveFolder.Delete` throws when the folder does not exist; the tests work around it.

### The allocation test and what a collection finds late

Three of the five full PlayMode runs before `26d66762` failed in `RaceFrameAllocationPlayTests`, each time in another case, though **every measured race allocated 0 bytes**. The owner had it corrected before the push (Q298).

**One cause: Unity's collector now and then finds dead objects only much later,** and the test did not allow for it.

| Failure | What happened |
| --- | --- |
| "Elements of the apps before are still in memory" | The test goes from one app to the next and waited up to 100 collections for the pages of the last app. Mostly one is enough, now and then a hundred are not |
| "Allocations on the finalizer thread", 9 found of 10 | Of the ten objects that the test plants, sometimes only nine are collected at once (2 of 5 races in one logged run). If the tenth dies while the profiler is off for reading, it was expected but could not be found |

**It is not the new screens.** The same experiment with the code before this turn and after it, about eight minutes each:

| Code | Changes of app | Three collections or more | Reached 100 |
| --- | --- | --- | --- |
| `c727555c`, before | 69 | 6 | 1 |
| `3286445a`, after | 72 | 5 | 0 |

No static field and no Unity object leads to such a page (2 to 3 million objects searched), and clearing the unused stack of the main and the worker threads did not free it. **What holds it is not known.** A phone has one app and never makes this change.

**`26d66762`:** what 20 collections leave of an app before stays until the measured race is over, and only what died while the profiler was on is expected. The limit stays 0 bytes, and what the app itself leaves for a race still counts.

| Shown | Result |
| --- | --- |
| Two new checks, before the correction | Failed with the messages of the two real failures; pass now |
| The whole app before is held and let go in the middle of the race (local change) | 5 of 5 races pass with 0 bytes |
| Closed pages are not kept in the race (local change, as for OI-27) | Fails in both cases, 6,616 and 7,144 bytes |

The tools of the experiment are in git-ignored `artifacts/ui-u334/memory-hunt/`.

### Checks

| Check | Result |
| --- | --- |
| PlayMode on `26d66762`, with the graphics card | 141 of 141 in 1,870 s; every measured race 0 bytes. In the Time Trial case 94 of 315 elements were left after 20 collections, the state that failed before |
| PlayMode on `26d66762`, without it, as the export runs | 141 of 141 in 1,840 s; every measured race 0 bytes |
| EditMode on `3286445a`, without it; nothing it reads changed since | 232 of 232 |
| `git diff --check` (apart from the spaces that Unity writes in `.meta` files), links in the changed records | Passed |

**Before U3.3.5:** `export_ios.py` stops PlayMode after 1,800 s. The full run takes longer now.

**Not run:** iPhone, VoiceOver and iOS export (build C and session C); stored races and .NET (no rule or game code changed); `pnpm`, browser, duel and legacy checks (nothing they read changed).

## U3.3.23 Player numbers over the cars

2026-12-30, Claude Code (UX/UI), Editor on the owner's PC with the iOS build target, simulated touches. **No iPhone, no VoiceOver:** both in session C. `44e19e25`, and `8521f04f` for one test. Pictures: git-ignored `artifacts/ui-u3323/` on the owner's PC.

| When | Which cars have a number |
| --- | --- |
| Every countdown with more than one car, also after a pause | All |
| First 2 s of the race, several people | All; the numbers go with the cars |
| Race with one person | None |
| A car that waits to be put back or has finished | None, at once |
| "Take your corner", pause, Time Trial, tutorial | None |

- **Look:** a disc in the driver's paint with a white ring, 28 points across, up to 34 with large text, just behind the car. A thin line leads to the car (Q303 A; the web has none). Cars side by side are closer together than readable numbers can be, so the numbers move apart in the order of the cars.
- **The countdown steps aside** by as little as possible where cars or numbers would lie behind it. If there is no free place, it stays and the numbers are drawn over it.
- **"Take your corner" shows no cars (Q304 A).** Its card covers Newport's start line both ways up. That part of U3.3.22 is dropped.
- **The owner approved the look** from pictures beside the web, also with four equal paints, `compare-upright.png`, `compare-side.png` and `largest-text.png`: number 4 touches the lower edge of the "Leader lap" plate on the iPhone SE on its side at the largest text, in the countdown.
- **0 bytes per racing frame:** the numbers are one layer that is drawn again, `NumberLayer` in `Runtime/UI/CarNumbers.cs`. No style changes in a race.

### Three faults that the item's own tests had missed

| Fault | Found by | Now |
| --- | --- | --- |
| The hidden warm-up race has four cars, but took its paints from the next race. With fewer than four drivers it logged errors behind the menu; seven tests of `ModeScreenPlayTests` failed | Full PlayMode run, 143 of 151 | Always four paints; a new test failed before the change |
| When the countdown stepped aside, the frame that VoiceOver reads left the safe area; `EveryRaceScreenFitsOnEveryIPhone` failed | The same run | Only the visible parts move |
| The test of the painted digits skipped itself without a graphics card. `export_ios.py` tests without one and stops for a skipped test, so **build C would have stopped** | Reading the export's check before the push | Without a card the test checks that the numbers are there and says in the log that nobody looked at the digits |

### Found for others, not changed

1. **San Diego Fleet, four people, iPhone SE upright:** the starting grid lies under the time plates. `UiHost.Fit` calls `SetScreen` without the number of players, although `ScreenArea.WithRails` can keep a band free for them. For U3.3.5 and session C.
2. **LAX, the same phone:** calculated, not seen in the app: there is no free place for the countdown, so the numbers are drawn over it.
3. **Memory of a full PlayMode run.** One run in a single process, with the graphics card, was stopped by the system for low memory; the process had grown to 4 to 5 GB on this PC with 16 GB. The export also runs all tests in one process. Before build C: close other programs.

### Checks

| Check | Result |
| --- | --- |
| `CarNumbersTests`, EditMode | 22 of 27 failed as intended before the code; 27 of 27 pass. The recorded race of four people on Newport, Fleet and LAX, on six iPhones, both ways up, normal and largest text, through the countdown and 2 s: no number touches another, a pad or the edge |
| `CarNumbersPlayTests`, PlayMode | 12 of 12. Newport in the app on the same phones: the numbers are also clear of the countdown |
| EditMode on `44e19e25`, without a graphics card | 259 of 259 |
| PlayMode on `44e19e25`, with the graphics card, in five parts | 153 of 153; every measured race 0 bytes |
| PlayMode on `44e19e25`, without it, in five parts | 151 passed, 2 skipped (the third fault above); every measured race 0 bytes |
| Part 1 again on `8521f04f`, which changes only that test: without the card, then with it | 46 of 46, none skipped; 46 of 46 |
| The export's own check of a result file, on the five parts without the card | Refuses part 1 of `44e19e25`, accepts it on `8521f04f`; accepts the four others |
| `git diff --check`, links in the changed records | Passed |

All 153 tests take about 1,950 s, against 1,840 to 1,870 s for 141 before.

**Not run:** all PlayMode tests in one process on this code, as the export runs them (build C); iPhone, VoiceOver and iOS export; stored races and .NET (no rule or game code changed); `pnpm`, browser, duel and legacy checks (nothing they read changed).

## U3.3.21, U3.3.22 and U3.3.5 The export limit, the shared race and three circuits

2026-12-31, Claude Code (Unity), Editor on the owner's PC with the iOS build target, simulated touches. **No iPhone and no iOS export:** the hosted build is made on 1 January (Q302 A). `908142cd`, `44f31c1f`, `c8acbaad`, `58699187`.

- **U3.3.21.** In `export_ios.py` only the PlayMode run has 3,600 s, with 4,200 s around it. EditMode and the build keep 1,800 and 2,400 s.
- **U3.3.22.** With two to four people the race shows no line, as on the web. One person still sees it, and the web does the same in a Solo Race, so there is nothing to note for the PM.
- **U3.3.5, choice.** "Change" beside the name of the circuit in race setup steps through Newport Island, San Diego Fleet and LAX and keeps the choice, for a single race, Multiplayer and Time Trial. Tournaments and the tutorial stay on Newport Island. Fleet and LAX have a plain dark ground instead of a picture (Q305 A).
- **U3.3.5, scenery.** The scenery was always Newport's; now it follows the circuit of the race. It changes only behind a menu, a warm-up race on the circuit before ends first, and the textures of that circuit leave the memory. LAX's scenery took 0.09 s in the Editor with the graphics card; not measured on an iPhone.
- **U3.3.5, modes.** Every mode already had a test from Home to its result (`ModeScreenPlayTests`, `ASoloRaceFromHomeToTheResultsAndAgain`). New are races from Home on Fleet and LAX. The workaround of `00d25319` is gone and `TheTestSceneIsBehindSettingsAndItsStatsLeadBack` passes.
- **Looked at,** 440 × 956 both ways up, setup to race on Fleet and LAX: outline, start box, line, cars and scenery belong together. Pictures: git-ignored `unity/Builds/u335/pic/` on the owner's PC.

**0 bytes per frame also on a raised circuit.** The first measurement on Fleet found 360 bytes in the frame of a crash. They were the fixed texts of the reset (such as "recovery" and "unavailable"), which the Editor makes once per app start, when it first compiles that code: the race before the measured one had no crash. With a recorded race with crashes first, the same race with the same crash makes 0 bytes. `Core/**` is unchanged. How the iPhone's compiler makes these texts was not measured.

### Checks

| Check | Result |
| --- | --- |
| `test_only_playmode_gets_more_time` | Failed before the change; `test_hybrid.py` 55 of 55 after it |
| New PlayMode tests before the code | 10 of 12 failed as intended; the other two are what had to stay (one person's line, Newport's layout) |
| The two repairs taken out on purpose: the textures and the start box, then the end of the warm-up | 3 of 3 failed, both times |
| EditMode, without a graphics card | 259 of 259 |
| PlayMode, without it, in five parts | 166 tests, none skipped. **165 passed at first; `HomeLetsGoOfTheRaceAndTheCircuit` failed once** (next section). The same part again: 38 of 38 |
| Racing frames | 0 bytes in six races: Solo twice, Time Trial, Multiplayer, tutorial, and Fleet with a crash |
| `git diff --check` | Passed |

### A memory test that failed once (OI-35)

`HomeLetsGoOfTheRaceAndTheCircuit` found something of round 1 still in memory. It did not happen again: twice alone, once after its neighbours, once in the same part in the same order, and in ten more blocks of four rounds in one Editor, where everything was released. So nothing piles up. **Cause not found.** The test now names what is held and whether later collections find it; what passes and fails is unchanged, and a race held on purpose still fails it.

**One process is not proven.** The run of all PlayMode tests in one Editor, as the export makes it, was stopped by Claude Code after 17 minutes because the PC was short of memory: the Editor had 4.7 GB, 2.4 of 15.7 GB were free. Unity writes its results at the end, so there are none of this run. The export needs that run on 1 January.

**Not run:** iPhone, VoiceOver, iOS export; .NET tests (`Core/**` and `Game/**` unchanged); `pnpm`, browser, duel and legacy checks (nothing they read changed).

### Before iPhone build C

2026-12-31, on `14840b8d`, on the owner's PC.

| Check | Result |
| --- | --- |
| All 80 stored races in the Editor, `corpus-result.mjs` | `result: 0 DIVERGENCES` |
| `venue-bake.mjs --check` for Newport, San Diego Fleet and LAX | Passed; the committed files are what the web game gives |
| `node --test` for `unity/Tools` | 55 of 55 |
| Trial of `export_ios.py`, run `hybrid-hkloabpp` | **No result.** Claude Code stopped it after one minute, while the project was being imported, because the PC was short of memory (4.2 of 15.7 GB free) |

For 1 January: start the PC again, open nothing else, and run the export in a PowerShell window of its own.

## U3.5.1.1 Medals in the running app

2026-12-31, Claude Code (Unity), `b660780f`, Editor on the owner's PC. **No iPhone.** The medals part of U3.5.1, brought forward from build D (Q307). It needs none of the circuits that are missing.

- **What it does.** `RaceMedals` (`Game/Progression/`) reads one race. A clean lap of a person is noted while racing and stored at the pause, the finish or when the app is left; "finish" and "rival" come with the results. CPU drivers and the tutorial earn nothing. The rules themselves are those of U3.3.2, unchanged.
- **Unlike the web,** a clean lap is not written at once (Q278). If iOS ends the app in the middle of a race without a pause, that lap's medal is lost, like a best lap.
- **Not yet:** no screen shows medals, news or unlocked paints (U3.5.2). Challenge stamps need the Challenges screen that starts an attempt. Cups and the Full Tour need all ten circuits (U3.4.4). U3.5.1 stays open for these.
- **A check that could not fail.** The tutorial test looked for a file called `medal…`; the file is `progression.v1.json`. It now looks for the real name and passes.

| Check | Result |
| --- | --- |
| `RaceMedalsTests`, .NET | 3 of 4 failed as intended with an empty class; 5 of 5 pass, one of them written after the code. 70 stored races give the medals that their own events and places say: 4 with a clean lap of a person, 26 where only a CPU driver had one. None is won by its person, so another test gives the person a CPU driver's line: 2 won, 4 lost, and Easy gives no rival medal |
| `MedalsAreStoredWhenNobodyRaces`, `AWonSoloRaceGivesTheRivalMedal`, PlayMode | Failed before the connection, pass with it: no file while racing, the clean lap after the app is left, the rest at the finish, also after a restart |
| Racing frames | 0 bytes in six races; in the Time Trial one a clean lap is earned |
| .NET | 391 passed, 1 skipped as before |
| EditMode and PlayMode, without a graphics card | 259 of 259; 168 of 168 in six parts, none skipped |

**Not run:** iPhone, iOS export, all PlayMode tests in one Editor; the 80 stored races again (`Core/**` unchanged since they passed on `14840b8d`); `pnpm`, browser, duel and legacy checks (nothing they read changed).
