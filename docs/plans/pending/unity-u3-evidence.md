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
- `RaceRunner` has no pad input and shows no cars yet. U3.1.5 must add both.
- Leaving Diagnostics stops the test scene's update, so a running Corpus would no longer be polled. No screen can do that before U3.1.5.
- Rotation does not pause a race yet (U3.2.7). The web's pause after a 0.5 s render delay is not ported (PAR-032 stays open).
- Preparing a Solo race takes up to 3.2 s in the Editor on Capitan Yosemite and under 1.2 s on the other circuits. A screen can plan the rivals
  earlier, while the player draws or looks at the preview.
- **Capitan Yosemite is the heaviest circuit:** 300 racing ticks take about 1.4 s in the Editor, against 0.1 to 0.5 s on the others. Check it on the phone, for
  example with Stats › Corpus in session A. Core is closed here, so any speed-up belongs to Netcode.
- Two comments to correct in U3.1.5: `RaceWorker.cs` says that a collection stops the threads for under 4 ms with a 1 MB stack, but frames with one took, while compiling, up to 5.5 ms in the
  player and 9.9 ms in the Editor; the frame test says that the first collection of a new worker is always measured, but the last stage only guarantees two collections.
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

`venue-bake.mjs all --report` reads all ten. Only Newport's files are committed.

| Circuit | Meshes | Triangles | MB | Before it can be baked |
| --- | --- | --- | --- | --- |
| Newport Island | 40 | 171,921 | 12.4 | Done |
| Golden Gate | 30 | 301,722 | 10.8 | Nothing |
| Grand Canyon | 11 | 500,406 | 20.2 | Nothing |
| LAX | 10 | 77,732 | 2.8 | Nothing |
| San Diego Fleet | 9 | 88,692 | 3.0 | Describe the water and the radars |
| Launchsite | 26 | 336,130 | 13.5 | Describe the rocket vapour |
| Santa Monica | 32 | 214,133 | 13.2 | Describe the ocean, surf, wheel and coaster |
| LA nights | 29 | 153,024 | 10.5 | Carry a third light (`night-car-fill`) |
| Snowy Tahoe | 24 | 239,387 | 7.8 | Describe the lake, chairs and snowfall; exclude the loading ground |
| Capitan Yosemite | 18 | 670,673 | 17.2 | Describe the canoes, creek, falls, basin, ripples and mist; exclude the loading ground |

- **Size:** all ten come to about 111 MB in the repository. Each circuit has its own copy of the pictures it shares with others, such as the asphalt. Decide in U3.4.1 whether to share them.
- **Memory (U3.4.4):** `VenueScene` destroys its meshes and materials with the circuit. Its pictures stay loaded until Unity's `Resources.UnloadUnusedAssets` is called.
- **Draw calls (U3.2.7):** 110 is within the web's target of 150 for four cars. The iPhone has not been measured with it.
- **Reduce Motion:** `VenueMotion.ReducedMotion` holds all scenery still. No screen sets it yet.

## U3.1.4.1 Web and Unity side by side

Implemented and verified 2026-12-23 by Claude Code (Graphics), `4691402`. [How to run it](../../../unity/README.md#web-and-unity-side-by-side-u3141).

- **Repeatable.** Two complete runs, each opening and closing its own Editor, gave the same metadata for all eight pictures, and the picture files are identical too.
- **Faults are refused** with an error: a missing picture, a picture of another view, a blank one and one with moving or different scenery. 19 tests cover the rules.
- **Views:** three of Newport and one of Tahoe, at Medium. Drawing and racing views are refused until Unity has those screens (U3.2).
- **Pictures for the owner**, on this PC only: `artifacts/visual-compare/after/`. `*-pair.png` shows web beside Unity, `*-against-before.png` also the Unity picture from before.
