# Roadster Race — Unity client (U1)

Native iPhone/iPad feasibility project. Configuration and rules: [ADR-0012](../docs/adr/0012-unity-ios-baseline.md),
[Unity role](../docs/roles/unity.md), [U0/U1 plan](../docs/plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility).
The web client in `src/` stays the reference until native cutover.

## Layout

| Path | Contents |
| --- | --- |
| `Assets/RoadsterRace/Core/` | Pure C# with no Unity dependencies: the race simulation, the line compiler, the CPU drivers and the race host. Shared with the .NET server |
| `Assets/RoadsterRace/Game/` | Pure C# that depends only on `Core/`: the offline game logic (U3). `Flow/PhaseMachine.cs` holds the app's phases and the allowed transitions |
| `Assets/RoadsterRace/Runtime/` | `BootstrapInfo` is the app's only component in the scene: it builds the parts in `App/` and connects them. `App/TestScene.cs` is the Newport and Tahoe test scene, reached from Settings. `UI/` holds the [app's screens](#app-screens-u325-u326). `Newport/` contains the shared circuit and replay adapters. `Diagnostics/` records and exports data using `Plugins/iOS/RoadsterPerfProbe.mm` for native readings |
| `Assets/RoadsterRace/Editor/` | Editor only. `ProjectSetup.Apply` applies the ADR-0012 baseline; `BuildIOS.Build` exports the Xcode project |
| `Assets/RoadsterRace/Tests/` | EditMode and PlayMode coverage for project configuration, assembly boundaries, diagnostics and both circuits |
| `Assets/RoadsterRace/Art/Venues/` | Circuit scenery baked from the web game, with its shader and picture import rules; `Runtime/Venues/` loads and moves it ([below](#baked-venues-u314)) |
| `Assets/RoadsterRace/Scenes/Bootstrap.unity` | The only scene in the build |
| `Assets/RoadsterRace/Settings/` | URP asset (Forward, LDR, no post effects), renderer, global settings |
| `Tools/build-ios-mac.sh` | Unsigned iOS build on a Mac: Unity export, `xcodebuild`, app checks, IPA, evidence |

Pinned Editor: **6000.3.30f1** (`ProjectSettings/ProjectVersion.txt`) with iOS Build Support. Packages are exact
versions in `Packages/manifest.json`, resolved in `Packages/packages-lock.json`. Text serialization, visible meta
files; move assets with their `.meta` files. `Library/`, `Builds/`, IDE files and `PackageManager.policy` are ignored.

## U2.2 live simulation on Tahoe

[Plan rows](../docs/plans/pending/unity-u2-delivery.md#determinism-evidence-unity-integration-gate) ·
[evidence](../docs/plans/pending/unity-u2-evidence.md#u2213-verification-2026-12-21). On Tahoe the **Live** button replaces the recorded
trajectory with the C# simulation; **Replay** goes back and stays the default. One car drives the recorded single-car race. Four cars
loop the recorded easy, normal and hard Solo races: the scripted line and presses in seat 0, three CPU drivers planned in the app.

| Part | What it does |
| --- | --- |
| `Core/Host/FixedStepClock.cs` | Whole 60 Hz ticks from any frame time, at most six per frame. Longer frames drop time: the race slows on the clock and its result does not change |
| `Core/Host/RaceDrive.cs` | One race, tick by tick, in the Q180 A order, for recorded and [played](#played-race-u313) races. Keeps the last two poses for interpolation; a move over 2 m in a tick (a recovery) snaps |
| `Core/Host/RaceHost.cs` | A recorded race: feeds the recorded presses and compares the result |
| `Core/Host/RaceLoop.cs` | Three-second countdown, race, three-second results, next race. Routes are planned when Live starts |
| `Core/Host/RaceHashCheck.cs` | Compares the state hash at tick 0, each 60th tick and the final tick with the recording |
| `Core/Host/RaceScript.cs`, `Art/Resources/Race/Tahoe.bytes` | Track contract, recorded lines, presses, finish times and hashes. Made by `node unity/Tools/race-script.mjs --bake`; `--check` verifies it against `fixtures/` |
| `Runtime/Newport/SurfaceFit.cs` | Rests the car on the simulation's own ground heights. Display only; there is no Unity physics |

The message box shows `hash OK` or `HASH DIFFERS` after each race. Thrust and Hop taps do not reach the scripted car. Pausing or leaving
the app freezes the race.

**Export.** A live run has mode `live-simulation-1` or `-4` and `races[].simulation`: `stepUs` (p50, p95, p99, max per tick), `hashUs`,
`droppedMs` and `results[]` (`match`, `hash`, `expectedHash`, `hashesCompared`, `firstMismatchTick`, finish times). A replay run has null
there. The results pause is not gameplay (Q157); the countdown is.

### U2.2.3 owner check (iPhone 16 Pro Max)

**Met 2026-12-22** ([evidence](../docs/plans/pending/unity-u2-evidence.md#owner-iphone-session-verification-2026-12-22)). Part of the [owner iPhone session](#owner-iphone-session-u201-u223-net-0232), steps 4 to 6. Each race must end with `hash OK`. The
IPA of `a574848` is superseded; do not install it.

## Played race (U3.1.3)

[Plan row](../docs/plans/pending/unity-u3-delivery.md#u31--foundations) · [evidence](../docs/plans/pending/unity-u3-evidence.md#u313-interactive-race-session).
A race with presses from people. The [app's screens](#app-screens-u325-u326) start one since U3.2.6.

| Part | What it does |
| --- | --- |
| `Core/Host/RaceSession.cs` | Countdown, race, pause and results on the 60 Hz clock, with the live places (`Standings`), which are made with the race on the worker. `Press(seat, ability)` is for a pad and counts for the next tick; `Press(tick, seat, ability)` is for a recording. A pause drops a pad press that has not reached a tick, as on the web; Resume starts a full new countdown |
| `Core/Host/RaceWorker.cs` | One background thread that compiles a line, plans the CPU drivers and builds the race, also for Restart. A `RouteCompiler` must stay on this thread; `TrackQueries` can be shared because it never changes |
| `Core/Host/RacePlan.cs` | `RaceSetup` is what the players chose and drew; `RacePlan` has every route compiled, and Restart uses it again |
| `Runtime/App/RaceRunner.cs` | Connects the session to the phase machine. The screen that asked for a race stays until it is ready; leaving that screen cancels it. An interruption of the app pauses the race. It also does what belongs to the mode (U3.3.7): `Trial` with the ghost and the best lap, `Lesson` with the tutorial's freeze (phase Coaching), and `Tour`, whose round it stores in the frame of the finish. [What a screen calls](../docs/plans/pending/unity-u3-evidence.md#u3318-u337-u3314-and-u3315-the-closing-crash-the-modes-in-the-app-the-closed-lap-and-finished-cars) |
| `Runtime/App/RacePads.cs` | Thrust and Hop of one seat; `RaceRunner.PadsOf(seat)` has them for each person. Each finger keeps its own pad until it lifts; every touch counts once. `Place` says where a pad is, `Held` whether a finger is on it. The UI framework never sees these touches |
| `Runtime/App/RaceView.cs` | Moves the cars, the ghost and the effects with the race, between two ticks. A car is hidden while it waits to be put back and once it has finished |

**For code that uses it:**

- Subscribe to `Happened` for sound, effects and messages, and to `Stepped` for anything recorded per tick. Both arrive tick by tick, also when
  one frame runs six ticks. Do not read events once per frame.
- Code in these handlers runs while racing, so it must not allocate (Q216 A).
- Change to Countdown only through `RaceRunner.Start`, `Restart` and `Resume`.
- **Tahoe Live is excluded from the 16.7 ms limit** for the main thread: it is a diagnostic that plans and builds its races on the main thread.

All 34 Solo races in the Editor instead of two (about two minutes): set `ROADSTER_SOLO_ALL=1` and run `PlayedPressesRepeatTheSoloRacesAtEveryTick`.

## App screens (U3.2.5, U3.2.6)

Built in code with UI Toolkit ([ADR-0013](../docs/adr/0013-unity-ui-framework.md)) after the [approved layouts](../docs/plans/pending/game-mode-consolidation.md#ux-14--screen-redesigns-owner-2026-12-12).
The app opens on Home. The test scene is behind **Settings › Test scene** until U3.6.3; its **Close** goes back to Home.

| Part of `Runtime/UI/` | What it does |
| --- | --- |
| `UiHost.cs` | The app's screens: opens the page of each phase, lays it out again when the phone turns or the text size changes, fits the circuit behind the race screens. Also [connects the rest of the app](#how-solo-race-is-connected-u327) to them |
| `Look.cs`, `Shapes.cs`, `Page.cs` | The design system: colours, type and sizes; slanted plates, bands and floors; buttons, choices, lists and headers. A new page extends `Page` |
| `UiFrame.cs` | Screen, safe area, points and text size (1 to 1.35), with the rules for small phones |
| `ScreenReader.cs` | VoiceOver, from the same items as the picture and the tests: every control is an `Item` with a spoken label |
| `HomePage`, `SetupPage`, `RacesPage`, `GaragePage`, `SettingsPage`, `TouchTestPage`, `ErrorPage` | The menus. Home holds the card of a saved tournament; `RacesPage` shows the races of a new one |
| `StagesPage`, `DrawingPage`, `RacePage` | Stage screen of every mode; drawing and preview; race display, pads and pause |
| `PassPage`, `ReadyPage` | For two to four people: "Pass to …" after each line, then everybody takes a corner |
| `ResultsPage.cs`, `TourResultsPage.cs` | Results of a race, a Time Trial and the tutorial; points and champions of a tournament. Several people vote on what comes next |
| `CarNumbers.cs` | The player number behind every car in the countdown, and with several people in the first 2 s of the race |
| `Coach.cs` | What the tutorial says, taken from the tested rules where it names seconds |
| `Tours.cs` | Words and sums about a tournament that more than one page needs |
| `DrawingTurn.cs`, `RaceCircuit.cs` | One driver's turn at the line; the circuit read beside the main thread |

- **Which circuit.** Race setup steps through the circuits of `Venue.All` in `Look.cs`: Newport Island, San Diego Fleet and LAX (iPhone build C, Q301 A; all ten with U3.4.4). Tournaments and the tutorial stay on Newport Island.
  `UiHost.Fetch` reads the circuit and opens its scenery with `TestScene.Open`, only behind a menu; the scenery before leaves the memory and a warm-up race on it ends first.
- **Racing frames create no garbage.** Texts that change come from the tables in `Words`; times use `Digits`, one label per digit. **Change no style during a race:** UI Toolkit copies memory for
  every changed colour, opacity or display. Change a text or redraw a `Shape` instead, as `RacePage` does. `RaceFrameAllocationPlayTests` names the culprit with its call stack.
- **Touches.** Everything reads touches by ID (`TouchInput`): `Page.Touch` follows each finger from its own control to the release, because UI Toolkit drops a click when a second finger lands
  elsewhere (OI-28). Only lists and text fields use UI Toolkit's own events. A new control needs an `Item` with a `Press`, not a click handler.
- **No text on the race page may be longer than `LongText` in `UiHost.cs`,** or Unity's worker threads grow their buffers in a race. The tutorial test compares them.
- **A spoken label is unique on its page.** The tests, the sounds and VoiceOver find a control by it.
- **Colours.** Unity blends in linear light. Use `Look.Dark` and `Look.Light` for see-through black and white, or they look weaker than in the mockups.
- **Pictures** come from `Art/UI/Source~/build.mjs` ([README](Assets/RoadsterRace/Art/UI/Source~/README.md)); rights in [ASSET_RIGHTS](../docs/ASSET_RIGHTS.md).
- **Tests:** `MenuPlayTests`, `RacePlayTests`, `ModeScreenPlayTests` (every mode from Home to its result), `CircuitPlayTests` (the choice of the circuit, and a race on each), `CarNumbersPlayTests` and `ManyFingersPlayTests` press the real screens with simulated touches, on six iPhone sizes, both ways up, at normal and largest text. They are no device evidence.

### How Solo Race is connected (U3.2.7)

[Evidence](../docs/plans/pending/unity-u3-evidence.md#u327-solo-race-connected). Everything meets in `BootstrapInfo` (sound, saves, interruptions) and `UiHost` (the rest).

| Part | How it works |
| --- | --- |
| Loading | Race setup starts it. A background thread reads the circuit and calculates the fixed view for both ways of holding the phone. The stage screen waits for it |
| Warm-up | Once per app start, behind the race setup or stage screen: `UiHost.Rehearse` writes every letter and runs one second of a real race that nobody sees or hears, so the first race makes nothing for the first time. Only then is the circuit handed over |
| Camera | Follows the player's car while he races, if **Settings › Race camera** says so; two fingers beside the pads zoom. The zoom is stored when the race stops, never during it. Turning the phone pauses the countdown and the race |
| Paint | `UiHost.Dress` paints the cars when a race is ready. The test scene puts its own colours back |
| Sound | `GameSound` belongs to the app and also plays the test scene's three sounds. `UiHost.Hear` gives each button its sound, by its spoken name |
| Medals (U3.5.1.1) | `RaceMedals` notes a clean lap while racing; `RaceRunner` stores the medals when racing stops, in `progression.v1.json`. No screen shows them yet |
| Saves | `saves/` in the app's data folder. `BootstrapInfo.Saves` names another one before the scene opens; the PlayMode tests use none |
| Graphics | Auto measures every frame but steps down only on a screen where nobody draws or drives |
| Release | Home lets go of the race, the circuit and the worker's data |

### Owner iPhone session A (U3.1.6)

Done 2026-12-25 ([record](../docs/plans/pending/unity-u3-evidence.md#u316-iphone-session-a)). The framework test is deleted; its steps, build and
file check are in [this file's history](https://github.com/Albert-Gil/RoadsterRace/blob/f5c122346703941c01efd407f73a5da1a6dc35c3/unity/README.md#ui-framework-test-u315-and-iphone-session-a).

## Baked venues (U3.1.4)

[Evidence, differences and the ten-circuit report](../docs/plans/pending/unity-u3-evidence.md#u314-general-venue-baker). A circuit's scenery is
designed in the web game only. [`venue-bake.mjs`](Tools/venue-bake.mjs) opens the running game at Medium, reads the finished meshes,
materials, light and pictures, and writes files that Unity loads as they are. Newport, San Diego Fleet and LAX use it; Tahoe still uses the older bake.

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
node unity\Tools\venue-bake.mjs coastal-launch --bake     # writes Art/Venues/Resources/Venues/coastal-launch/
node unity\Tools\venue-bake.mjs coastal-launch --check    # bakes again and compares; ends with an error if anything differs
node unity\Tools\venue-bake.mjs all --report              # what each circuit would give, and what is still in the way
node --test unity\Tools\venue-bake.test.mjs
```

Run `--bake` again after any web change to that circuit's scenery and commit the files with their `.meta` files. `--check` needs the computer
that baked the files, because signs are drawn with its fonts and its graphics card. The owner's PC has two cards that draw some pictures a step or two
apart. The bake always asks for the Intel one, needs no `WEBGL_BACKEND`, and stops with a message on any other card (OI-29).

**To add a circuit:** run `--report`. The bake stops at anything it does not know: a part that moves, a hidden part, a new material feature or a
browser warning. Describe each moving part in `motions` (scroll, pulse, wave, cruise or turn; a new kind also needs `VenueMotion.cs` or `Surface.shader`) and give each part that
must stay out a reason in `exclusions`. The bake checks every motion against the running game at five moments. Then load it with
`VenueScene.Load(id, parent)`. For cars in the test scene it also needs course data: `Course.Load` and
[`newport.mjs`](Tools/newport.mjs), where `raised` writes circuits with decks, ramps or bridges. Add it to `RaisedVenueTests` then.

- `VenueScene` owns its meshes and materials and destroys them with its object. It has no colliders and the race never reads it.
- `Venues/Surface.shader` repeats the web game's light and colour arithmetic on the web's own numbers. Pictures are therefore imported without sRGB.
- `VenueMotion.ReducedMotion` holds all scenery still, as the web does when the player asks for less motion. No screen sets it yet.

## Web and Unity side by side (U3.1.4.1)

[`visual-compare.mjs`](Tools/visual-compare.mjs) takes the same view of a circuit in the web game and in Unity and joins the two pictures. The views are in
[`views.json`](Tools/visual-compare/views.json): circuit, camera, size, tier (Medium unless it says otherwise) and phase. The owner judges the pictures (Q202 A); the tool only
refuses a picture that is missing, blank or frozen, or a pair that does not show the same thing. Baked scenery must also have the same
parts and triangle counts as the running web game.

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
$env:WEBGL_BACKEND = 'd3d11'
node unity\Tools\visual-compare.mjs --set after                                   # all views, web and Unity, joined
node unity\Tools\visual-compare.mjs --set after --only newport-start --source unity
node unity\Tools\visual-compare.mjs --set after --source join --against before     # adds the Unity picture of an earlier set
node unity\Tools\visual-compare.mjs --set after --only newport-harbour --source unity --moments 2,4,6   # also the moving sea at 2, 4 and 6 s
node --test unity\Tools\visual-compare\checks.test.mjs
Get-ChildItem artifacts\visual-compare\after\*-pair.png                            # the joined pictures
```

It opens the Unity Editor and closes it again. If the project is already open it uses that Editor and leaves it open, but refuses when Play Mode is running
or the scene has unsaved changes. It first loads files that changed on disk. A new circuit first needs its course data (above).

- **Phases.** `scenery` shows the empty circuit. `drawing` and `racing` add the cars, route lines and effects of one moment (`tick`) of the recorded
  race, the same in both games. [`stage.mjs`](Tools/visual-compare/stage.mjs) prepares it. Unity shows it in the test scene, without buttons and panels.
- **Real size.** `UnityCapture.Shoot` draws at the tier's own render scale and smoothing and then enlarges the picture, as the phone does. URP ignores both
  when a camera draws to a texture, so Unity pictures from before `08b457a` are sharper than the phone. Compare them only with each other.
- **Time.** Everything stands still at second 0, so that both games match. `--moments` adds Unity pictures of later seconds.
- **Cost.** `UnityCapture.Cost(request, cars, whole)` runs in Play Mode and gives draw calls and CPU and GPU milliseconds of a view: median and 95th percentile.
  `whole` draws every pixel, as the measurements before `08b457a` did.
- **Ghost.** `"cars": 1, "ghost": { "car": 0, "ticks": -34 }` in a `racing` view adds the Time Trial ghost where that recorded car was 34 ticks earlier.

## NET-02.3.2 full-corpus run

[Plan](../docs/plans/pending/unity-u2-delivery.md#net-0232-full-corpus-run-on-the-iphone) ·
[evidence](../docs/plans/pending/unity-u2-evidence.md#net-02321-verification-2026-12-22). **Stats > Corpus** replays all 80 recorded
races of `fixtures/net/corpus-u2` and `solo-u2` on the device and compares every tick hash. It is a diagnostic with test data, not
part of the game.

| Part | What it does |
| --- | --- |
| `Core/Host/CorpusRun.cs` | Negative control first (two altered hashes, one removed CPU press, one missing race), then the Q146 math, then every race through `FirstDivergence.ReplayFullRace`, the check the CI legs use. Goes on after a failure |
| `Art/Resources/Corpus/` | One pack per circuit with every tick hash, and the edge and corpus rows of the Q146 vectors. 2.9 MB, made and checked by `race-script.mjs` with `Tahoe.bytes` |
| `Runtime/Determinism/CorpusRunner.cs` | One worker thread, the progress on the button, the file and the share sheet. The time is not gameplay for the diagnostics; Live and the other controls wait |
| `Tools/corpus-result.mjs` | Checks the exported file on the PC. It recomputes each race's SHA-256 of all hashes from `fixtures/`, so it does not rely on the app's own verdict |

The file `roadster-net0232-<machine>-<UTC time>.json` is rewritten after each circuit with `complete: false` and once more at the end.
The button then shows `OK`, the number of races that differ, or `PROBLEM` (the file says which). Tapping it again opens the share
sheet for the same file. A new run needs a fresh app start, and it starts from the beginning.

Run all 80 races in the Editor (several minutes) and check the file, from the repository root:

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
$env:ROADSTER_CORPUS_OUT = "$PWD\unity\Builds\editor-corpus.json"
unity test unity --editor-version 6000.3.30f1 --timeout 2400 --non-interactive --mode EditMode --filter FullCorpusWhenAsked --output unity\Builds\editor-corpus.xml -- -nographics
Remove-Item Env:ROADSTER_CORPUS_OUT
dotnet run -c Release --project unity\Tools\MathProbe -- unity\Builds\probe.json
node unity\Tools\corpus-result.mjs unity\Builds\editor-corpus.json unity\Builds\probe.json --any-runtime
```

The last line must read `result: 0 DIVERGENCES`. An export without a valid count of math mismatches is `INVALID`, not zero.
Tests: `node --test unity/Tools/corpus-result.test.mjs`.

### Owner iPhone session (U2.0.1, U2.2.3, NET-02.3.2)

One session on the iPhone 16 Pro Max with the verified IPA of `c3f929f` ([record](../docs/plans/pending/unity-u2-evidence.md#net-02322-verification-2026-12-22)).
**Done 2026-12-22: 80 of 80 races, 0 divergences** ([evidence](../docs/plans/pending/unity-u2-evidence.md#owner-iphone-session-verification-2026-12-22)). The steps stay for a repeat. The IPA is on the owner's PC; the GitHub copy expires 2026-12-23 06:16 UTC. Check it:

```powershell
Set-Location "$env:USERPROFILE\Documents\ChatGPT\RoadsterRace"
$dir = "unity\Builds\net0232-hosted\RoadsterRaceU1-c3f929f08fa8f0f3879454ac1c0443df6af9249e"
(Get-FileHash "$dir\RoadsterRaceU1-unsigned.ipa" -Algorithm SHA256).Hash.ToLower() -eq "0720b85d3126e3881eee3b4f67281c266f74100600081718efebf682f8e9d89e"
Get-Content "$dir\evidence.txt" -Tail 1
explorer $dir
```

It must print `True` and `result: PASS`. Install it with Sideloadly as in the
[U1.2 owner gate](#owner-gate-mac-build-and-sideloadly-install-u12). Charge the phone to at least 80%, unplug it and turn Low Power Mode off.

1. Force-quit Roadster Race U1 if it is open, then open it from the Home Screen.
2. Tap **Stats** and wait a minute. The status text must show `shown` with a number near 60, not `n/a`. Tap **Close**.
3. Tap **Tahoe**. Leave **4 cars** and the Medium tier. Wait two minutes. Then **Stats**, **Export JSON**, save the file, **Close**.
4. Tap **Live**. Wait for three races, about two minutes. Each must end with `hash OK`.
5. Tap **4 cars** so that it reads **1 car**. Wait for one race, about 35 seconds.
6. **Stats**, **Export JSON**, save the file. Do this also if a race says `HASH DIFFERS`.
7. Still in Stats, tap **Corpus**. Keep the app open and in front until the count reaches 80 and the share sheet opens. How long it
   takes on the phone is unknown; the PC Editor needed about seven minutes. If you leave the app, come back: the count should go on. Let it finish and tell the agent.
8. Save that file too, also if the button says `DIFFER` or `PROBLEM`. If the share sheet does not open, tap **Corpus** again; after a
   run that only opens the same file.

**To repeat the Corpus run** (the app closed, the count is stuck, or the PC check says `INVALID`): force-quit the app, open it and tap
**Stats**, **Corpus**. Steps 1 to 6 need no repeat.

For each file choose **Save to Files › iCloud Drive › Downloads**. Then check the Corpus file on the PC:

```powershell
Set-Location "$env:USERPROFILE\Documents\ChatGPT\RoadsterRace"
$places = "$env:USERPROFILE\Downloads", "$env:USERPROFILE\iCloudDrive\Downloads"
Get-ChildItem $places -Filter "roadster-*.json" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime | Select-Object -Last 3 | Format-Table Name, Length, LastWriteTime
$f = Get-ChildItem $places -Filter "roadster-net0232-*.json" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime | Select-Object -Last 1
dotnet run -c Release --project unity\Tools\MathProbe -- unity\Builds\probe.json
node unity\Tools\corpus-result.mjs $f.FullName unity\Builds\probe.json
```

`result: 0 DIVERGENCES` means that all 80 races match. `result: DIFFERENCES` is also a valid result and goes to NET-02.3.3.
`result: INVALID` means the run must be repeated as above. Tell the agent the last line and where the three files are; do not commit them.

## U2.0 performance instrumentation

[Plan row](../docs/plans/pending/unity-u2-delivery.md#foundations) · [U2.1-G gate and Q157 semantics](../docs/plans/pending/unity-u2-delivery.md#u21-g-gate) ·
[U1.8 finding F6](../docs/reviews/2026-12-16-claude-u1-8.md). Measures only: no simulation, graphics tier, replay or frame-cap change.

| Part | What it does |
| --- | --- |
| `Runtime/Plugins/iOS/RoadsterPresentProbe.mm` | Display times. Registers Unity's own `RenderPluginDelegate`; `onFrameResolved` runs just before `presentDrawable` and adds a presented handler to the drawable. `MTLDrawable.presentedTime` is when the frame appeared on screen. The trampoline is not patched |
| `Core/Diagnostics/PresentSampler.cs` | Present-to-present intervals. Reports arrive a few frames late, so a frame belongs to the state in force when it was submitted |
| `Runtime/Diagnostics/FrameSources.cs`, `Core/Diagnostics/FrameWorkSampler.cs` | CPU and GPU frame times from `FrameTimingManager`. `ProjectSetup` turns on **Frame Timing Stats**, which release players need; a test pins it |
| `Core/Diagnostics/FrameSampler.cs` | Adds missed frames (over 1.5 target periods: 25 ms at 60, 12.5 ms at 120) and a time stamp for each interval over 100 ms |
| `Core/Diagnostics/MemorySummary.cs` | Q157 footprint figures from the U1.7 readings (every 15 s of active time) |
| `DiagnosticsRecorder.SetGameplay` | Called with false while the U2.2 results show. That time is excluded and the run continues, so one run covers back-to-back races. The replay never calls it |

**Export.** Schema 1, source and every U1.7 field, name and definition are unchanged. A U2.0 file has `instrumentation.version`
`u2.0` and carries its own definitions there. Per run (`races[]`):

| Q157 or F6 figure | Field |
| --- | --- |
| Effective FPS, frame interval p95 and p99 | `presentation.effectiveFps`, `frameP95Ms`, `frameP99Ms` (present-to-present) |
| Missed frames | `presentation.missedFrames`; `frames.missedFrames` for Update |
| Intervals over 100 ms | `presentation.stalls[]` and `frames.stalls[]`: `runMs`, `epochMs`, `ms` (first 256, then `stallsDropped`) |
| CPU and GPU p50, p95 | `cpuGpu.cpuMainThread`, `cpuRenderThread`, `gpu` (also `cpuFrame`, `cpuPresentWait`) |
| Sustained footprint; peak; leak check | `memory.sustainedBytes`; `peakBytes`; `growthBytes`, `growthFlagged` |
| Memory warnings | `memory.memoryWarnings`; time and footprint of each in the top-level `memoryWarnings[]` |
| Ten-minute reading of this run | `tenMinute` (the top-level one still follows the whole record, as in U1.7) |

**`frames` is Update cadence, never display timing.** It is marked `intervalSource: update-cadence`. When a platform has no display
times (Editor, or another plugin owns the render delegate), `presentation` is null and says why; nothing is substituted.
The Stats overlay shows `shown <fps>` from display times, or `shown n/a`. **Check it before a gate run.**

**Limits.**

- `presentedTime` is when iOS put the frame on screen, not panel response or touch latency.
- The last few frames of a run are reported after it ends and are not counted. CPU/GPU reports lag four frames, so the first five of a
  run or after a resume are skipped. A missing GPU time is counted in `gpuMissing`, never read as 0 ms.
- `cpuFrame` includes waiting, so it follows the frame cap. Headroom is in `cpuMainThread`, `cpuRenderThread` and `gpu`.
- Memory windows need enough run time: `sustainedBytes` two minutes, `growthBytes` twelve.
- The U1.7 `frames.slowFrames`, `over20Frames` and `over34Frames` keep their fixed thresholds for comparison with U1.7.
- The first stable frame is measured from the raw `launchTrace`, not from these figures ([U2.0.2](#u202-first-stable-frame)).

**If display timing fails on the device,** the fallback is Xcode Instruments (Metal System Trace) on the owner's Mac for the same
build. Update cadence is not an acceptable replacement under Q157.

The U1.7 field list in `Tests/EditMode/Fixtures/u17-fields.txt` is the union of names and JSON types over the seven captures in
`docs/benchmarks/results/u1-7/`; `u17-ink-proxy-capped-60.json` is a copy of one of them.

### U2.0 evidence (2026-12-17, automated only, no device)

- **Clean export passed** (`export_ios.py`, run `hybrid-84jdjn_7`, code commit `92ed083`): EditMode 126/126, PlayMode 20/20, none
  skipped, no project drift, BuildReport 0 errors and 0 warnings. Archive SHA-256
  `e37a909f0cb3d85ce8c693645b8ef1c8bed557121427905fdf3db5dcedbfa395`. The Xcode project compiles `RoadsterPresentProbe.mm` in its
  sources list, the generated IL2CPP code declares its three functions, and both Unity call sites of `onFrameResolved` are present.
- **Live Editor, Windows, Direct3D 12** (Unity CLI and Pipeline, `Bootstrap` in Play Mode, 36 s). `FrameTimingManager` reported 2,166
  frames for 2,171 Update intervals, the five skipped ones apart. At the 60 fps cap `cpuFrame` p50 was 16.676 ms while the main thread
  was 1.860 ms, the render thread 0.844 ms and the GPU 0.879 ms. The 973 ms start-up stall was stamped. Console 0 errors. These
  show the instrument works; they are not iPhone figures.
- **Found and fixed by that check:** the engine's frame history from before the first run was counted in it. A PlayMode test covers it.
- **Negative controls** (six faults at once, then restored): submission times used as display times, a 2.0 period threshold, a missing
  GPU time read as 0, minute 1 included in the sustained footprint, no ten-minute reading per run, and a renamed U1.7 field. Twelve
  EditMode tests failed, at least one for each.
- **Other checks:** `pnpm typecheck`, `pnpm test` (1,777 passed, 19 skipped), `pnpm build`, `dotnet test` (11/11). No web file changed.
- **Not verified:** Xcode has not compiled the plugin, and no display time has been read on a device. `-nographics` tests use a fake
  display source. The cost of the instruments on the iPhone is not measured.

### U2.0 owner check (hosted build, then iPhone 16 Pro Max)

**Met 2026-12-22:** display times arrive on the phone ([evidence](../docs/plans/pending/unity-u2-evidence.md#owner-iphone-session-verification-2026-12-22)). Part of the
[owner iPhone session](#owner-iphone-session-u201-u223-net-0232), steps 2 and 3.

## U2.0.2 first stable frame

[Definition](../docs/plans/pending/unity-u2-delivery.md#first-stable-frame-measurement-u202) ·
[evidence](../docs/plans/pending/unity-u2-evidence.md#queue-row-3-verification-2026-12-22). A reported figure with no pass threshold.
Xcode compiled the capture in the `335eb28` IPA. The `c3f929f` IPA does not contain it.
**Run on the iPhone 2026-12-23:** all three launches gave a first stable frame, 2,946.7 to 2,993.0 ms after process start ([figures](../docs/benchmarks/2026-12-23-u2-1-g-gate.md#cold-launches)).

| Part | What it does |
| --- | --- |
| `RoadsterPresentProbe.mm` | Keeps the first 1,200 drawables of the launch (20 s at 60 Hz) in submission order: drawable ID, submission time, display time. Each presented handler writes to its own drawable's slot, so arrival order does not matter. Reads both clocks when UnityFramework loads and at the ready mark, and records whether iOS prewarmed the app |
| `BootstrapInfo`, `DiagnosticsRecorder.SceneRendered` | Ready mark: the end of the first scene render with `SplashScreen.isFinished`. The next drawable submitted is that frame |
| `launchTrace` in **Export JSON** | The raw times, the first touch and the first loss of focus. It holds no result |
| `Tools/first-stable-frame.mjs` | Applies the definition on the PC. Prints each launch's first visible and first stable frame and its window, or `unavailable` with the reason |

**Clock.** iOS gives process start on the wall clock and display times on `CACurrentMediaTime`. The reading at framework load converts
one to the other. The second reading shows whether the wall clock was adjusted in between; over 5 ms makes the launch unavailable.
An adjustment before the first reading cannot be seen.

**The figure is unavailable** when the launch was prewarmed, touched or interrupted before the window ended, was not in capped-60, did not start and
stay at nominal thermal state, or has no 61 steady frames in a row. A frame that was never shown or never reported starts the window over.

**Procedure**, on the U2.1-G gate build. Low Power Mode off, phone cool, portrait. Three times:

1. Force-quit the app and wait ten seconds. Open it from the Home Screen.
2. Do not touch the screen for 20 seconds.
3. **Stats**, **Export JSON**, save the file.

Then do the [gate run](#u21-g-gate-run). Its PC check collects the files and prints the first stable frame of each launch, or
`unavailable` with the reason.

**When to repeat a launch (Q221 A).** Only when the gate check names its file after `record again`: the app was prewarmed, was not in
`capped-60`, or was not at nominal thermal state at the start, or iOS adjusted the clock so much that the launch could be on either side of
3,000 ms (Q223 A). Any other launch stands, also after an early touch: its launch time counts,
and a first stable frame that could not be measured is recorded as `unavailable` with the reason.

For the frames and times behind each figure, after the gate check has collected the files:

```powershell
Set-Location "$env:USERPROFILE\Documents\ChatGPT\RoadsterRace"
$f = Get-ChildItem "unity\Builds\u21g-gate" -Filter "roadster-u13-*.json" | Where-Object { -not (Select-String -LiteralPath $_.FullName -Pattern '"mode": "live-simulation-' -SimpleMatch -Quiet) }
$f | Format-Table Name, Length
node unity\Tools\first-stable-frame.mjs $f.FullName
```

The table must show the three launches. The last line says how many were measured; fewer than three is no reason to repeat one. The tool
refuses files from different builds, devices or settings. Keep the three exports with the gate's benchmark record.
Tests: `node --test unity/Tools/first-stable-frame.test.mjs`.

## U2.1-G gate run

[Limits and meanings](../docs/plans/pending/unity-u2-delivery.md#u21-g-gate) (Q157 A). **Done 2026-12-23: all limits met on the iPhone 16 Pro Max, and
accepted by the owner (Q227 A)** ([results](../docs/benchmarks/2026-12-23-u2-1-g-gate.md)). The steps stay for a repeat, which needs a new build: the
app has changed since. One run decides: a valid result stands, also a missed limit, and only an invalid file is repeated (Q217 A).

**Gate build (named 2026-12-23, U2.1-G.2):** `335eb28`, build ID `unity-0.1.0-95cb5762` ([record](../docs/plans/pending/unity-u2-evidence.md#queue-row-1-verification-2026-12-23)).
The bundle ID is the same as in the `c3f929f` app, so it installs over it. The IPA is on the owner's PC; the GitHub copy expires
2026-12-23 18:13 UTC. Check it:

```powershell
Set-Location "$env:USERPROFILE\Documents\ChatGPT\RoadsterRace"
$dir = "unity\Builds\u202-hosted\RoadsterRaceU1-335eb28dd87bdf296b9b2fdaf6e4c300fc5bd42a"
(Get-FileHash "$dir\RoadsterRaceU1-unsigned.ipa" -Algorithm SHA256).Hash.ToLower() -eq "ca4b3c373094aa0647942cff509cf1a0393138ab2a31c9bbe2013e0a16f5e50d"
Get-Content "$dir\evidence.txt" -Tail 1
explorer $dir
```

It must print `True` and `result: PASS`. ProMotion is part of the gate setup and is on in this file: its `Info.plist` has
`CADisableMinimumFrameDurationOnPhone` true (read 2026-12-23), so `True` covers that too.

**Prepare.** iPhone 16 Pro Max with the named IPA. Charge to at least 80%, unplug, Low Power Mode off, Do Not Disturb on, portrait, phone cool.
In **Settings › Accessibility › Motion**, **Limit Frame Rate** must be off.
Allow about 20 minutes.

**First, three cold launches.** Follow the three steps of the [U2.0.2 procedure](#u202-first-stable-frame) three times and save the three files.

**Then the gate run**, in a fourth launch:

1. Force-quit the app, wait ten seconds and open it from the Home Screen.
2. Tap **Tahoe**. Leave **4 cars** and the **Medium** tier.
3. Tap **Stats**. It must say `capped-60` and `thermal nominal`. If it says another thermal state, close the app, let the phone cool and
   start again at step 1. Tap **Close**.
4. Tap **Live** once. Do not touch the phone or leave the app from here on.
5. Wait until **Race 22** shows between two races, about 14 minutes. That is about 780 s of gameplay; 720 s are needed. Do not go by the
   time in Stats: it also counts the time before Live.
6. **Stats**, **Export JSON**, save the file. Do this also if a race said `HASH DIFFERS`.

If the app closes by itself or freezes, stop and tell the agent. That is a result, not a reason to repeat the run.

For each file choose **Save to Files › iCloud Drive › Downloads**.

**Check on the PC.** This copies every export of the gate build into one folder, whatever its date, and checks what is there:

```powershell
Set-Location "$env:USERPROFILE\Documents\ChatGPT\RoadsterRace"
$build = "unity-0.1.0-95cb5762"
$gate = "unity\Builds\u21g-gate"
New-Item -ItemType Directory -Force "$gate\replaced" | Out-Null
$places = "$env:USERPROFILE\Downloads", "$env:USERPROFILE\iCloudDrive\Downloads"
Get-ChildItem $places -Filter "roadster-u13-*.json" -ErrorAction SilentlyContinue |
  Where-Object { (Select-String -LiteralPath $_.FullName -Pattern $build -SimpleMatch -Quiet) -and -not (Test-Path -LiteralPath "$gate\replaced\$($_.Name)") } |
  Copy-Item -Destination $gate
$f = Get-ChildItem $gate -Filter "roadster-u13-*.json"
$f | Format-Table Name, Length
node unity\Tools\gate-result.mjs --build $build $f.FullName
```

The table must show four files: three launches and the gate run. With fewer, wait for iCloud and run it again. With more, ask the agent
which one does not belong. A file from another build is not copied.

| Last line | Meaning |
| --- | --- |
| `ALL LIMITS MET` | Every Q157 limit is met. You decide the gate |
| `LIMIT MISSED` | A `FAIL` or `DIFFERENT` line says which. It is a valid result, so that file is not repeated. Another file can still be named after `record again` |
| `INVALID RECORDING` | A file cannot be used and no valid file missed a limit. The `INVALID` lines say why |

**If a line says `record again: <file>` (Q217 A, Q221 A, Q223 A)**, repeat only that cold launch, with the same app and iOS version. Every other file
stands. Put the name from that line into the first command, let the phone cool, do the three steps of the
[U2.0.2 procedure](#u202-first-stable-frame) once, save the new file and run the whole check above again:

```powershell
Set-Location "$env:USERPROFILE\Documents\ChatGPT\RoadsterRace"
$bad = "PUT-THE-NAME-HERE.json"
Move-Item -LiteralPath "unity\Builds\u21g-gate\$bad" -Destination "unity\Builds\u21g-gate\replaced"
Get-ChildItem "unity\Builds\u21g-gate\replaced" | Format-Table Name, Length
```

The table must show the named file. It is kept, and the check leaves it out from then on. If a line says `ask the agent` or
`do not repeat`, record nothing and tell the agent.

The checker judges each file on its own and takes the frame figures from the display times. It compares each race with its recording in
`fixtures/net/solo-u2`, refuses a run with a missing, repeated or only partly compared race, and never counts a missing figure as met. Peak
footprint, the growth flag, the first stable frame, a resized window, lost focus, unordered display times and a race still going at the end
are printed and not gated. **Clock note:** the launch time is a wall-clock difference. If iOS adjusted the clock during a launch, a `NOTE`
gives the shortest and longest time it can have taken. The launch counts if both are on the same side of 3,000 ms; otherwise its file is invalid and only that launch is repeated (Q223 A).

**Known limit.** The app compares its state with the recording at the start, once a second and at the end of each race. The checker therefore
cannot prove that every single tick was finite. A direct proof needs a new flag in the app and a new gate build.

Do not commit the four files; the agent keeps them with the benchmark record. Tests: `node --test unity/Tools/gate-result.test.mjs`.

## U1.7.3 maximum-refresh diagnostic and ink-submission proxy

[Plan row](../docs/plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility) ·
[U1.7 procedure](../docs/benchmarks/2026-12-16-u1-7-procedure.md#remaining-u17-evidence--frame-cap-and-latency).
Diagnostic only; no gameplay, physics, art or graphics default changes.

| Part | What it does |
| --- | --- |
| `Core/Diagnostics/RefreshModes.cs` | `capped-60` (default) and `native-max`. `TargetFor` returns 60 unless native-max is selected and the display reports more than 60, never below 60 |
| `DiagnosticsRecorder.SetRefresh` | Ends the open run with the old target, sets `Application.targetFrameRate`, begins a new run. Each run therefore has one mode and one target. `BootstrapInfo.Awake` still sets 60; nothing else changes the target |
| **Stats › Rate** (`Control.Refresh`) | Toggles the mode. The label reads `Rate · 60` or `Rate · MAX 120`. The device maximum is `UIScreen.maximumFramesPerSecond` (`device.maxFramesPerSecond`), falling back to `Screen.currentResolution` in the Editor |
| `Core/Diagnostics/InkLatencyProbe.cs` | Input-to-ink submission proxy, below |

**Export fields.** Every `races[]` entry has `refresh.mode` (`capped-60` or `native-max`) and `refresh.targetFrameRate`
(the request for that run; `frames.targetFrameRate` is unchanged and equal). The overlay status shows
`refresh <mode> @ <target>`. Achieved rates are `effectiveFps` and the frame percentiles, never the target.
Unity clamps a request to `UIScreen.maximumFramesPerSecond`, and its iOS player lowers the rate itself under thermal
pressure, so a `native-max` run can legitimately record less than the device maximum. **Build change:** iPhone stays at
60 Hz whatever the target unless `Info.plist` has `CADisableMinimumFrameDurationOnPhone` true. The first U1.7.3 build
(`8dd6fec`, run 49848901873) shipped it false because `appleEnableProMotion` was 0 (every earlier build too), so that
IPA could never have left 60; it is superseded. `ProjectSetup` and `ProjectSettings.asset` now set it to 1, a test pins it
and the IPA's `Info.plist` is checked below. The default target is still 60 (`BootstrapInfo.Awake`), so the default
asks for the same rate, but the U1.5 and original capped U1.7 records were measured with ProMotion support off. Report what was
measured; a 120 target is not a 120 fps claim.

**Input-to-ink submission proxy (not display latency).** For the first ink point of each stroke (Newport, inside the green
start region), `inkLatencyProxy.samples[]` holds `updateMs`: touch event timestamp to the frame that gave the point to the
ink line, and `submitMs`: touch event timestamp to the end of that frame's render submission
(`RenderPipelineManager.endContextRendering`). Touch timestamps and `Time.realtimeSinceStartupAsDouble` share one clock.
Both are CPU-side. GPU time, scan-out and panel response are excluded, so a camera measurement of contact to first
visible ink is always larger. Use the proxy only when no high-frame-rate camera is available, and never call it display
latency. The record keeps 200 strokes (`dropped` counts the rest), with `strokes`, and median, min and max per field.
`submitMs` stays null (listed in `unavailable`) for a sample whose frame reported no submission. One record covers one app
launch, so use one launch per refresh mode when comparing.

### U1.7.3 owner procedure (iPhone 16 Pro Max)

**Historical procedure — U1.7 closed by owner acceptance on 2026-12-16.** The steps below document the original protocol, not pending owner work. See the [U1.7 closure and measured evidence](../docs/benchmarks/2026-12-16-u1-7-capped-results.md#owner-closure-and-maximum-refresh-evidence-2026-12-16) for the seven exports, accepted shorter rests and waived optional capped control. Medium and 60 fps remain provisional defaults; native-max is diagnostic only.

Install the hosted IPA from run 49853817810 (evidence below; Sideloadly steps under *Owner gate*; the artifact expires after one day, ask for the private copy if it has). Conditions are those of
U1.7 steps 2 to 5 (battery at least 80%, unplugged, Low Power Mode off, Auto-Brightness off, brightness about 50%,
nominal starting thermal state, 15 minutes rest between runs, portrait, no rotation or input during a run).
The capped records were measured on build `unity-0.1.0-777a5a1b`; this build differs only by the diagnostic switch
and probe, and it records its own build ID in each export.

**Run A — Tahoe, Medium, four cars, native maximum refresh (required).**

1. Force-quit, wait 10 seconds, launch and wait for the first scene. Tap **Stats**. Read the status: it must say
   `refresh capped-60 @ 60`, and the button `Rate · 60`. Screenshot it: this is the default-unchanged check.
2. Tap **Close**, tap **Tahoe**. Tap **Stats**, confirm `Tier · Medium` and **4 cars** (Cars button when Stats is closed).
3. In Stats tap **Rate** once. It must read `Rate · MAX 120` and the status `refresh native-max @ 120`. Tap **Close**.
   Start the 12-minute timer now: the Rate tap began the measured segment.
4. Leave the four-car replay untouched for 12 minutes (Stats closed, no rotation, input, notification, pause or lock).
5. Tap **Stats**, **Export JSON** and save as `tahoe-mid-max-refresh.json` (Files or Mail). Keep it unmodified.
6. Check the export: one eligible `races[]` segment of at least 600000 ms with `circuitId` Tahoe,
   `rendering-only-replay-4`, `refresh.mode` `native-max`, `refresh.targetFrameRate` (expect 120, equal to
   `device.maxFramesPerSecond`), `frames.targetFrameRate` equal, no resize, hidden or loading intervals. Report
   `effectiveFps`, p50/p95/p99/max, counts over 20 and 34 ms, peak draw calls, thermal states and memory as in U1.7 step 5.

**Run B — touch-to-ink proxy (only if no high-frame-rate camera; about 5 minutes; not replay data).**

1. Launch (Newport, default capped, four cars). Leave Stats closed. Draw at least **10 separate strokes**: put a finger
   inside the green start region, drag a short way across the gate, lift, wait a second, repeat.
2. **Stats › Export JSON**, save as `ink-proxy-capped-60.json`. Check `refresh.mode` `capped-60` in the open run and
   `inkLatencyProxy.strokes` of at least 10.
3. Force-quit, relaunch, tap **Stats › Rate** (must read `Rate · MAX 120`), **Close**, draw another 10 or more
   strokes the same way, export as `ink-proxy-max-refresh.json`.
4. Send both. Report `updateMs` and `submitMs` median, min and max for each. The two refresh modes may differ by up to
   one frame period (16.7 ms at 60, 8.3 ms at 120); the proxy cannot say what the screen showed.

Send the exports plus any screenshots, iOS version, App Size if it changed, and any deviation to the PM. Do not
rename fields or edit the JSON. The PM recorded the evidence and the owner accepted the shortened rests; see the closure linked above.

### U1.7.3 build and checks (2026-12-16, engineering `25f229e`)

- **Automated.** Clean import by `export_ios.py` (run `hybrid-z7suhryr`): EditMode 100/100, PlayMode 16/16, no skipped
  tests, no project drift. New coverage: refresh modes and targets (default 60, native-max, never below 60), the ink
  probe (clock maths, capacity, median, submission pairing), JSON fields (`races[].refresh`, `inkLatencyProxy`,
  labelled not display latency), Rate button layout and hit test, the Rate toggle splitting and labelling runs
  (default `capped-60` at 60 first), first-ink sampling per stroke, and `appleEnableProMotion`. Editor and `-nographics`
  runs cannot show a 120 Hz display or the render-submission timestamp; those are device evidence only.
  `pnpm typecheck`, `pnpm test` (1,792 passed, 19 skipped) and `pnpm build` passed on `8dd6fec`; no web file changed.
- **Hosted IPA.** [Run 49853817810](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49853817810) on `25f229e`:
  authorize, transfer and build passed, `result: PASS`, Xcode 26.6, SDK 26.5, arm64. `RoadsterRaceU1-unsigned.ipa`
  42,962,314 bytes, SHA-256 `97eca821effd49d39b44ff5f3c5d483ab3c79d02435869ece38b71a1f6bf2d5b`, matching
  `provenance.json`; archive SHA-256 `d8296691a2cac300a9d53d2164af0c76e4defcc3b0563be1639d111518327ac0`. The IPA's
  `Info.plist` has `CADisableMinimumFrameDurationOnPhone` true (and the iPad key), bundle `com.albertgil.roadsterrace.u1`,
  minimum iOS 26.0, `boot.config` build GUID prefix `312afb16` (build ID `unity-0.1.0-312afb16`), and its IL2CPP
  metadata contains `native-max`, `capped-60` and `inkLatencyProxy`. The artifact has one-day retention; a private
  copy is under `unity/Builds/U1.7.3-49853817810/` (ignored).
- **Superseded.** Run 49848901873 (`8dd6fec`, IPA SHA-256 `647131491b756c61958b3d80aba4ea60253ff0ac19ba99e2847e14db5dee4c1d`)
  passed but wrote `CADisableMinimumFrameDurationOnPhone` false, so it could not leave 60 Hz. Do not install it.
- **At engineering handoff (before owner measurements).** No device run or display-latency measurement was performed in that turn. The subsequent [U1.7 closure](../docs/benchmarks/2026-12-16-u1-7-capped-results.md#owner-closure-and-maximum-refresh-evidence-2026-12-16) records 118.578 effective Update FPS in the native-max replay, CPU-side ink-submission proxies (not display latency), and the owner's waiver of the optional short capped control. These are rendering-only results, not gameplay qualification or measured display refresh.

## U1.5 mobile rendering

**Validated and closed 2026-12-16.** [Six iPhone measurements and verified IPA provenance](../docs/benchmarks/2026-12-16-u1-5-mobile-rendering.md); Medium remains provisional, High is a candidate for sustained testing. In [Bootstrap](Assets/RoadsterRace/Runtime/BootstrapInfo.cs) open
[Stats](Evidence/u1-5/stats.png) and tap **Tier** to cycle Medium → High → Low → Medium.
Both venues keep the selection until the next launch. Changing tier starts a separate diagnostic
run without moving the camera, restarting the replay or resizing touch coordinates.

| Fixed tier | URP scale | Requested 1320 × 2868 target | MSAA | Main shadow map |
| --- | ---: | ---: | ---: | ---: |
| Low | 1/3 | 440 × 956 | off | 1024² |
| Medium (launch) | 1/2 | 660 × 1434 | off | 2048² |
| High | 2/3 | 880 × 1912 | 4× | 2048² |

These are initial iPhone mappings. [U0.10](../docs/benchmarks/2026-12-14-u0-10-baseline.md) used
Medium for fixed Medium and the start of phone Auto. Newport Auto stayed there. Tahoe Auto later
used Low. Use Medium for that starting point and report Low separately for the stepped-down portion.
There is no automatic transition in this probe. An entire Tahoe Auto run has no single fixed equivalent.

Mobile (iOS default) and PC both reference `RoadsterRace_URP`. [MobileRendering](Assets/RoadsterRace/Runtime/Newport/MobileRendering.cs)
clones that asset for the replay and restores the original on disposal. The one Forward camera stays LDR
with post-processing off. One hard-shadow cascade fits the farthest course point plus a margin for the
fade. Cars cast from the body and retain contact meshes. The scenery batches cast, except for road,
ink, gate and Newport's pre-shaded parcel geometry. The four parcels now share one mesh.
The [SRP Batcher shader](Assets/RoadsterRace/Art/Resources/Newport/Surface.shader) separates road grain,
terrain and water from paint highlights. No new art, web assets or simulation changes.

### U1.5 visual comparison

| Venue | Web Medium | Unity before at 1/2 scale | Unity Low | Unity Medium | Unity High |
| --- | --- | --- | --- | --- | --- |
| Newport Island | [Web](Evidence/u1-5/newport-web.png) | [Before](Evidence/u1-5/newport-before.png) | [Low](Evidence/u1-5/newport-low.png) | [Medium](Evidence/u1-5/newport-medium.png) | [High](Evidence/u1-5/newport-high.png) |
| Snowy Tahoe | [Web](Evidence/u1-5/tahoe-web.png) | [Before](Evidence/u1-5/tahoe-before.png) | [Low](Evidence/u1-5/tahoe-low.png) | [Medium](Evidence/u1-5/tahoe-medium.png) | [High](Evidence/u1-5/tahoe-high.png) |

Unity Game View used the 1284 × 2778 portrait preset, captured at 428 × 926. The pre-change
pipeline was temporarily set to 1/2 scale to isolate material, batching and shadow differences.
The three new tier views hold the same pose at 8 s. The moving baseline has different car positions.
Pipeline reported the last rendered frame. Frame counters advanced and settings were read back
between captures. Run `node unity/Tools/capture-u15.mjs` from the repository root for the Playwright
views. The script checks Unity's eye, forward vector and vertical FOV in the live Babylon camera
with the same aspect. Web uses its own depth range, no HUD or replay. Web presentation and public
assets match `ref-u0`. Vehicle placement and UI are outside this camera comparison.

The gantry, clubhouse, bends and harbour align at Newport. Tahoe's resort, crest and lake line up.
Shadows now anchor boats, trees and buildings. Low shows coarser kerbs and tree silhouettes.
High smooths the edges at the cost of more pixels and samples. Unity still has simpler vegetation
and sand, darker packed snow and fewer surface markings. The hard shadows differ from web filtering.

### U1.5 measurement procedure

On the owner's iPhone 16 Pro Max record iOS version, build ID and portrait orientation. Run both
venues with four cars at each fixed tier. Close Stats while measuring. Let the replay loop, then
use **Stats → Export JSON**. Changing venue, car count, tier or exporting splits runs. Keep the
long, uninterrupted segment for each combination and retain all six records. Compare
`races[].frames.level`, `scale`, requested `renderWidth` and `renderHeight`, `frameP50Ms`,
`frameP95Ms`, `frameP99Ms` and `peakDrawCalls`. The latter samples Unity's Draw Calls Count
after the transition and includes HUD and render passes. A missing counter is marked unavailable.
Record scene-only calls separately if the total cannot establish the budget. The rendering-only
probe has no live sand or impact stress test. U1.7 retains its separate ten-minute procedure.

### U1.5 physical device acceptance (2026-12-16)

All six fixed-tier, four-car, portrait replay configurations were measured on iPhone 16 Pro Max (iOS 27.2.1); build `unity-0.1.0-777a5a1b` matches the GUID in the verified hosted IPA. The [canonical record](../docs/benchmarks/2026-12-16-u1-5-mobile-rendering.md) contains byte-identical raw exports and exact segment selection. 401.743 s, 24,071 frames, 59.7–60.0 effective fps, 55–64 peak total draw calls; all sampled thermal states nominal, two isolated maxima 297.103 and 165.593 ms retained. Short rendering-only observations, not gameplay or sustained qualification. U1.5 gate closed. This historical build used a fixed 60 fps target with ProMotion support off; U1.7.3 subsequently enabled the native-max diagnostic. [U1.7 closed](../docs/benchmarks/2026-12-16-u1-7-capped-results.md#owner-closure-and-maximum-refresh-evidence-2026-12-16) on 2026-12-16; U1.7.1 cleanup and U1.8 review are closed, and U1.9 owner approval closed U1 on 2026-12-17. Physical iPad checks remain deferred under U1.7.2. The mandatory U2.1-G gameplay performance gate remains separate.

### U1.5 verification on Windows

2026-12-16, `5901f2c`. These short Editor samples are for checking configuration only.
Before and after samples used the same Windows Editor, 1284 × 2778 portrait Game View,
four-car loop and 60 fps target. Pipeline eval sampled `UnityStats.drawCalls` and `Time.unscaledDeltaTime`
once per frame for 120 consecutive frames. Values are median draws including the HUD, then
nearest-rank p50 and p95 intervals in ms. The before row used the temporary Medium density above.
Background workload varied. No speed or device-budget conclusion follows from this sample.

| Setting | Newport Island draws | p50 / p95 ms | Snowy Tahoe draws | p50 / p95 ms |
| --- | ---: | ---: | ---: | ---: |
| Before at 1/2 | 57 | 16.69 / 18.21 | 49 | 16.66 / 17.40 |
| Low | 63 | 16.72 / 17.94 | 55 | 16.64 / 17.13 |
| Medium | 63 | 16.62 / 18.24 | 55 | 16.66 / 17.17 |
| High | 63 | 16.65 / 17.94 | 55 | 16.68 / 17.12 |

Four-car shadow caster counts were 8 and 6. One-car Low spot checks showed 39 and 31 draws
respectively. The full-frame ProfilerRecorder used by the player can include extra Editor work
in Play Mode. Do not equate its peak with the Game View median.

- Pipeline ran 103/103 tests including touch-driven tier changes, distinct runs, preservation
  of camera pose and isolated settings. Temporary eval calls to `SendMessage` selected the
  wrong overload when passing zero for load time. Corrected the probe to invoke the method
  directly and repeated measurements. Final live console had zero errors and warnings.
  Restored Free Aspect, background override and auto-tick, then closed the Editor.
- pnpm typecheck, test (1,792 passed, 19 skipped), build and legacy (30/30) passed.
  The initial Vite watcher hit locked Unity files and browser navigation timed out.
  Six graphics checks and the Tahoe drawing check passed with file watching disabled. On D3D11,
  Tahoe Solo Race and Time Trial passed. The stock four-player spec finished the race and timed
  out at its exact `Home` button locator. The results header now exposes the `Roadster Race home`
  link. A supplemental D3D11 run used the current results link and tour exit flow and passed all four
  finishes, Full Tour creation and six-round save resume. The committed browser spec still has
  the outdated locators. Hybrid regressions passed 49/49.
  Duel suites and rules generation were outside the changed areas.
- `export_ios.py` passed a clean import, 89 EditMode tests and 14 PlayMode tests with zero
  skips. The iOS BuildReport succeeded with zero errors and warnings. The verified archive for
  `5901f2c` is `unity/Builds/hybrid-52enwvor/export.zip` (265,656,783 bytes, ignored).
  SHA-256 `74d43568d8c11dd9df5bf8111c128549e745f63d948ea9e37a18d4f19c87e20c`.
- The [hosted Xcode run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49775786390)
  passed authorize, transfer and build. The transfer script confirmed draft deletion and GitHub
  listed only the [unsigned IPA and its evidence](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49775786390/artifacts/16989021031).
  The artifact expires 2026-12-17 10:40 UTC. The verified local IPA is
  `unity/Builds/U1.5-49775786390/RoadsterRaceU1-unsigned.ipa` (42,937,078 bytes, ignored).
  SHA-256 `4d4c89e1c6de60409c3c195b8735a6f10641ee431bcc64244dbbbbdb15c873b8`.
  Xcode 26.6 (17F113), iPhoneOS SDK 26.5. Local validation matched commit, archive and IPA hashes,
  all 48 ZIP entries, the iOS 26.0 minimum and both unsigned ARM64 binaries.

**Tool use.** Searched the advertised skill catalog, plugin directory, connectors and MCP resources
for Unity, browser and GitHub work. The shell's Codex inventory reported no marketplace plugins
or configured MCP servers. The client exposed Unity skills and the GitHub connector. Read and
applied plugin-management, Unity's `using-unity`, `unity-cli`, `unity-pipeline`, `urp-postprocessing`
(camera and LDR checks), `migrate-birp-to-urp` (pipeline and quality reference only), and the
separately installed official `light-scene` skill (`optimize.md`, absent from the bundled index).
Used CLI 1.3.0 and local Pipeline 1.1.0 for status, eval, recompile, tests and captures.
Consulted the CLI integration, project, common workflow, Play Mode and build/test references and
Pipeline connection, lifecycle, scripts, runtime, build, profiling and capture pages.
Unity 6000.3 manual fallback pages covered [pipeline selection](https://docs.unity3d.com/6000.3/Documentation/Manual/srp-setting-render-pipeline-asset.html),
[URP settings](https://docs.unity3d.com/6000.3/Documentation/Manual/urp/universalrp-asset.html),
[post-processing](https://docs.unity3d.com/6000.3/Documentation/Manual/urp/add-post-processing.html)
and [custom shadows](https://docs.unity3d.com/6000.3/Documentation/Manual/urp/use-built-in-shader-methods-shadows.html).
Checked the installed URP 17.3 APIs. Read the Playwright skill and CLI reference, used the
repository's pinned Playwright and local Chrome for browser checks and captures. Used Git,
GitHub CLI, the GitHub connector and the repository build scripts. No installs, delegation, runtime server
or publishing service changes.

## U1.4.2 Snowy Tahoe

The same Bootstrap scene now offers **Tahoe** on Newport and **Newport** on Tahoe. Switching
discards the old drawing and scenery, keeps the selected car count and restarts the recording.
Only Newport offers drawing and Trace. These are rendering-only replays. The corpus includes
simulation and CPU output, but the player runs neither. U1.5 owns rendering tiers and U1.7 owns
measurements. The PM owns delivery-plan closure.

The [existing bake](Tools/newport.mjs) verifies hashes for both circuits. Run
`node unity/Tools/newport.mjs --check` from the repository root with Node 24.
Tahoe v6 uses the U0.5 contract decoder, elevated road and branch edges, 21 barriers and the
web venue generator in Babylon's NullEngine. The opaque mesh stream includes the road, forest,
hills, resort, lift, equipment, lake and timber. The bake freezes the lift and omits snowfall,
dynamic textures and the second translucent lake overlay. Lighting, shadows and water are
approximate. The same 9,892-triangle car at 1.4812× uses the web tyre fit on the snow triangles
for visual pitch, roll, suspension and height offsets. The U1.4.1 `solo-normal-snowy-tahoe-1l`
columns stay intact, with 999 samples per seat, every two ticks through tick 1,996 at 60 Hz.
The imported trace has no airborne flag. More than 3 cm above terrain selects recorded height
plus the usual model lift. Contact shadows follow the fitted plane.

### U1.4.2 iPhone 16 Pro Max acceptance

**Owner disposition (2026-12-16): U1.4.2 accepted.** The PM closes the task on that explicit decision and the committed automated and hosted build evidence below. Individual physical test results, iOS version/build ID for this acceptance and diagnostics exports were not supplied; none is inferred. This does not satisfy U1.5 or U1.7 measurement gates.

The original physical procedure is retained for reference (not a completed checklist). Sign the unsigned IPA locally with Sideloadly. Record the iOS version and build ID. Start in portrait and keep one orientation per diagnostics run.

1. Check Newport starts with four cars. Tap **Tahoe** and watch a complete loop (about 33 s).
   Check four roadsters, grade changes, the gate, timber, resort and clear road edges.
2. Tap **4 cars** to isolate seat 0. Rotate both ways and check the whole course stays fixed
   inside the safe area, clear of the island, home indicator and controls. Tap **1 car** to restore four.
3. Use **Stats → Export JSON**. Check `snowy-tahoe`, `Snowy Tahoe`, `fixed` and both
   `rendering-only-replay-4` and `rendering-only-replay-1` in the runs. Close Stats, tap **Newport**,
   check the original view and Trace return, then report pass or issues with the JSON.

### U1.4.2 visual evidence

[Portrait, four cars](Evidence/u1-4-2/portrait.png) and [landscape, seat 0](Evidence/u1-4-2/landscape.png)
are Unity Game View captures from the 1284 × 2778 iOS preset at one third size. Compared with
the [web reference](../public/assets/circuits/snowy-tahoe.webp), the valley straight, forestry
crossing, high bends, reserve fence, buildings, firs and roadside equipment follow the same layout.
The reference card has a different crop and no racing cars. Car proportions were checked against
the shared geometry and scale. The Editor reported the last rendered frame during capture.
Frame count and replay time advanced separately. After correcting the overlapping lake decals
and shoulder colours at steep bends, both views and a return to Newport were inspected.

### U1.4.2 build and checks

2026-12-16 on main, bake `c957f29` and scene, tests and captures `64a9286`.
[Hosted run 49708320202](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49708320202)
passed authorize, transfer and build on attempt 1. The [unsigned IPA artifact](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49708320202/artifacts/16959267060)
expires 2026-12-17 03:25 UTC. The verified local copy is
`unity/Builds/U1.4.2-49708320202/RoadsterRaceU1-unsigned.ipa` (ignored).

- Windows `export_ios.py` imported the committed project with Unity 6000.3.30f1. NUnit XML passed
  89 EditMode and 13 PlayMode tests, none skipped. No project drift. BuildReport succeeded with
  zero errors and warnings. UnityLinker took 6 s (OI-15 did not recur). Export SHA-256
  `c8205bfe97c7172017f9936fa330d001b1dd5fa9d973057779f3dad2f2417662`.
- `probe_transfer.py` ran with the U1.2.4 relay. No retry lines in either job, so OI-16 stays open.
  Draft 484208085 was deleted. GitHub showed no drafts and only the final artifact for the run.
  The hosted build used Xcode 26.6 (17F113) and iPhoneOS SDK 26.5.
- The downloaded IPA is 42,927,513 bytes, SHA-256
  `64d816d347b3d6ae995539f81267fda84d22aea8d64fcf5c9bf249c93c0220c9`.
  Local Python checked the three expected files, fixed provenance fields, commit, archive and IPA
  digests, test totals and seven successful stages plus PASS. All 48 ZIP entries passed CRC.
  One iPhoneOS app, `com.albertgil.roadsterrace.u1`, minimum 26.0, unsigned ARM64 executable
  and UnityFramework, no embedded profile. Both course files, both scenery streams and Roadster
  matched the committed bytes inside `resources.assets`.
- Editor Pipeline passed 102/102 in Free Aspect. Initial projection failures came from a clamped
  fractional Editor viewport. The tests now use explicit render targets, detach before disposal
  and simulate focus for touch input. The final console had zero errors and warnings.
  Verified same-count circuit changes, replay counts, return to Newport, released meshes, safe
  insets, orientation, touch history and file export. The 464-event U0.4 lap matched the original
  TypeScript compile. Bake check, 49 hybrid tests, pnpm typecheck, test (1,792 passed, 19 skipped),
  build and legacy (30) passed. Browser, duel and rules generation omitted with no changes to
  web, server or tuning. No physical test or performance claim.
- Tool discovery used plugin-management, the advertised skills and connector/MCP inventories.
  Read the official `using-unity` index, `unity-cli` and `unity-pipeline` skills. CLI references
  used were `common-workflows.md`, `diagnostics-maintenance.md`, `projects-templates.md`,
  `integration-advanced.md`, `playmode-verification-loop.md` and `build-run-test.md`.
  Local Pipeline references used were `connectivity.md` and the command pages `scripts.md`,
  `editor-lifecycle-and-observability.md`, `runtime.md`, `build-and-compilation.md` and `capture.md`.
  Invoked Unity CLI 1.3.0 with Editor Pipeline 1.1.0 for status, compile, tests, eval, playback
  and captures. Restored Free Aspect and auto-tick off, stopped Play Mode and closed the Editor.
  Runtime server stayed off. No Unity MCP or installation needed. Used git and gh for publication,
  transfer, watch and download, plus GitHub connector reads for ownership, job results, relay
  logs and artifact inventory. No delegation or production deployment.

## U1.4 Newport Island

**Accepted by the owner.** Bootstrap loads Newport v8 and loops the U0.3
`solo-normal-coastal-launch-1l` recording (1,228 ticks at 60 Hz). The one-car view isolates seat 0.
The pads light and play sounds independently. Neither the pads nor the captured line changes the recording.
Future simulation can supply `CarPose` to `VehicleView.Present`. The U1.6 probe is no longer mounted.

**Since U3.1.4 the scenery comes from the [venue bake](#baked-venues-u314)**; `newport.mjs` keeps the course data, car, sounds, font and Tahoe.

The [bake](Tools/newport.mjs) checks the source SHA-256 values before producing the U0.5 edges,
gate, barriers, parcels, camera settings, delta columns and U0.4 test input. It uses the current
post-GAME-06 race on main. The reference tag and fixtures remain untouched. Reuse the refined
RoadsterLAB mesh (9,892 triangles at 1.4812×), Barlow, project scenery generators, CC0 harbour
models and the three shipped MP3s. The MIT and OFL notices ship in Resources. See the
[inventory](../docs/unity/ASSET_INVENTORY.md) for recording rights and U5 distribution follow-up.

From the repository root with Node 24, use `node unity/Tools/newport.mjs --check` to compare every
baked file, or `--bake` to regenerate. Run the EditMode suite, then
`node unity/Tools/newport.mjs --trace unity/Builds/newport-clean.json --clean` to replay the Unity
projection and capture through the TypeScript compiler and compare all columns and compiler output.
The shared trace is a single U0.4 `EncodedEvents` object. Time is delta-coded in 0.01 ms, X/Z in mm.

### U1.4 iPhone 16 Pro Max acceptance

The owner accepted U1.4 after sharing the [device export](Evidence/u1-4/roadster-u13-iPhone17,2-2026-12-15T21-53-45-733Z.json).
It records iPhone 16 Pro Max (`iPhone17,2`) on iOS 27.2.1, with Metal and IL2CPP.
Build ID `unity-0.1.0-bf72b9a4` matches the GUID prefix in the verified IPA.
The export records Newport Island with the fixed camera and the four-car, one-car, and four-car
replay sequence over 37.918 s in portrait. Its frame-scope description still says “static
bootstrap skeleton.” The recorded circuit and replay mode identify the scene.

The acceptance is the owner's overall disposition. The export independently supports launch,
portrait replay count changes and diagnostics JSON. Individual device results for landscape,
safe-area clearance, simultaneous touches, sound and the clipboard were not reported separately.
The TypeScript round-trip evidence below comes from Unity's automated capture. A device drawing
trace was not supplied.

Export SHA-256 `782d9cf02429b50da35b2052d8d8817f118272dcf3c66e787c6ddc65683655ff`.

Device checklist used for U1.4

1. Sign the verified unsigned IPA locally with Sideloadly. Record the OS and build ID. Launch and watch a full
   four-car loop. Tap **4 cars** to restart with one, then **1 car** to restore four.
2. Check portrait, landscape left and landscape right separately. The road and entire green start box must
   clear the controls, Dynamic Island and home indicator. Check that the pads and Stats buttons stay accessible.
3. Begin inside the green box, draw a lap in the arrow direction and lift beyond the chequered line.
   Tap **Share** and save `newport-trace.json`. Check it with `node unity/Tools/newport.mjs --trace <path>`.
4. Hold **Thrust** and **Hop** with separate fingers while drawing with a third. Slide across the other targets,
   lift in different orders, rotate mid-stroke and background the app. No transfer, stuck highlight or partial export.
5. Listen for the motor after first touch and each distinct pad sound. Check mute, resume and interruption.
   Open **Stats**, use **Export JSON** and **Copy JSON**, then **Close**. Confirm `coastal-launch`,
   `rendering-only-replay-4` and `rendering-only-replay-1` after switching counts. Keep each orientation's
   evidence separate. Device checks and the later U1.7 measurements remain with the owner.

### U1.4 automated evidence

Build source `a227991` on main includes the bake `32b8313`, runtime and tests `aa56a1c`, and the two
Game View captures. See [portrait, four cars](Evidence/u1-4/portrait.png) and
[landscape, seat 0](Evidence/u1-4/landscape.png). The Editor used the 1284 × 2778 iOS preset in
both orientations, captured at one third size. Pipeline returned the last rendered frames. Frame count,
replay time and visible count changes confirmed live playback separately. The [web card](../public/assets/circuits/coastal-launch.webp)
was the visual reference for road shape, chequered gate, gantry, tropical parcels, clubhouse and harbour.
The same model and scale give a steel roadster with fixed brakes and spinning wheels. Lighting, road wear,
contact shadows, water and stand detailing are approximate. U1.5 owns rendering tiers and measurements.

- CLI 1.3.0 and Editor Pipeline 1.1.0, runtime server left off. The first Play Mode command lost its reply
  during reload. Editor status and eval confirmed the session. A missing shader include and uninitialized
  heights on two-component JSON points were corrected. The screen ray now preserves mm precision.
  Final Editor console reported zero errors and warnings, compilation successful. Pipeline passed 97/97.
  Stopped playback, restored Free Aspect, disabled auto-tick and closed the Editor.
- The clean Windows export passed EditMode 85/85 and PlayMode 12/12 with no skipped cases or project drift.
  Projection tests cover portrait, mirrored landscape insets, compact screens and tablet. PlayMode queued
  three touch IDs, two moves and a lift within one update, cancellation and interruption, and verified
  shared vehicle meshes, clip presence, count changes and diagnostics. The captured 464-event U0.4 clean
  lap matched byte for byte and compiled through `tools/drawing-traces.ts` with input SHA-256
  `0f48378f79a53022d74bc1d289a1a55a9c99413b571f55ba5f446953e5345173`.
- `node unity/Tools/newport.mjs --check`, 38 hybrid tests, pnpm 11.25.0 typecheck, test (1,792 passed,
  19 skipped), build and test:legacy (30/30) passed. Browser and duel suites omitted because web,
  server and protocol files were unchanged. These automated checks preceded the iPhone run above.
  Physical Safari and iPad were outside this check. U0.10 names iOS 26. The U1.4 iPhone export records
  iOS 27.2.1.
- Windows export 1,020,733,246 bytes, compressed 263,064,567, SHA-256
  `041309575ed8e34a2ee188c103f88980b9dc324d7207340a13288fe71b7ee684`. BuildReport succeeded with
  zero errors and warnings. OI-15 did not recur (UnityLinker 6 s).
- **OI-16 recurred.** [Transfer job 152914838280](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49648579978/job/152914838280)
  logged `2026-12-15T21:12:32.5461140Z FAIL stage=peer-download exit=1` after discovering
  `receiver.pub`. The waiting receiver was cancelled before Xcode. Draft 483891797 returned 404
  and the run had no remaining artifacts. The cause remains unknown. The bounded
  retry in `message()` was later implemented and validated in [U1.2.4](#u124-relay-retry-evidence-oi-16); [OI-16](../docs/OPEN_ISSUES.md) remains open. No relay or workflow changes in U1.4.
- [Hosted build 49649390989](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49649390989)
  succeeded with the same archive, main SHA `a227991bb65e036e27ceb251ca2bb453875a0347`, macOS 26.7.3,
  Xcode 26.6 (17F113) and SDK 26.5. Draft 483897064 returned 404. Only the validated
  [IPA artifact](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49649390989/artifacts/16931273832)
  remained, expiring 2026-12-16 21:28 UTC. A local copy with `evidence.txt` and `provenance.json` is in
  `unity/Builds/U1.4-49649390989/`. Raw export and logs stay private.
- `RoadsterRaceU1-unsigned.ipa` is 40,387,513 bytes, SHA-256
  `19afcff37ff99473c1705712c86dc60d137577b7159e3791b3f15d6d841b51a0`.
  Local checks matched provenance and archive digests, all seven successful stages and PASS, ZIP CRCs
  and 48 unique Payload entries, bundle `com.albertgil.roadsterrace.u1`, iPhoneOS 26.0 minimum and
  Mach-O ARM64 with no signature commands in the executable or UnityFramework. No provisioning files,
  raw logs or activation files found. Both binaries lacked a Unity.Pipeline string. Resources contained
  the Newport data and shader, RoadsterLAB and Barlow notices, motor, Thrust and Hop clips.

**Tool record.** Work advertised Unity and Unity Workbench skills and GitHub tools. The plugin
directory and active connector/MCP inventory were searched at setup, testing and build time.
Manually read and applied `plugin-management`, the official Unity plugin's `using-unity` index,
`unity-cli` and `unity-pipeline`. Used relevant sections of CLI `diagnostics-maintenance.md`,
`projects-templates.md`, `common-workflows.md`, `integration-advanced.md`, `playmode-verification-loop.md`,
`build-run-test.md` and local Pipeline `connectivity.md`, `editor-lifecycle-and-observability.md`,
`runtime.md`, `scenes.md`, `scripts.md`, `build-and-compilation.md` and `capture.md`. Invoked Unity CLI
and the project's Editor Pipeline, local Node, pnpm and Python tools, git and gh for publishing,
GitHub connector reads for handoff, jobs, logs and artifacts, and local image inspection.
No separate Unity MCP tool was advertised. The primary Editor path worked. No installs, delegation,
deploy plugins or runtime server required.

### Long frames, memory parts and strokes in the export (U3.3.17)

`Runtime/Diagnostics/RecordDetails.cs` adds two lists at the end of the JSON. IPA B does not have them; IPA C will.

| Field | Meaning |
| --- | --- |
| `longFrames.frames[]` | Every frame over 100 ms while the app was in front, up to 256 for each launch (`longFrames.dropped` counts any after that), also one between two runs, which `races[].frames.stalls` cannot hold. `did[]`: what the app noted from the start of that frame to the start of the next, with `ms` where it was measured; a part can be inside another. `engine`: Unity's own report, the one with the longest frame time among the next few frames |
| `memoryParts.runs[]` | Unity's memory counters at the end of every run, beside the footprint. `null`: this kind of build does not have the counter. The parts overlap and do not add up |
| `inkLatencyProxy.samples[]` | Now also the strokes of the drawing screen. Before, only the test scene reported them |

A new part of the app says what it does with `DiagnosticsRecorder.Note("…")`, or with `Took("…", start)` when its time matters. Use a fixed text: notes are also made in races, where nothing may be allocated.

### Owner iPhone session B (U3.2.10)

**Closed 2026-12-29; nothing here is left to do.** The owner accepted the session ([Q282](../docs/plans/pending/unity-u3-evidence.md#verdict-of-the-owner-q282)): Newport's look is the look for all ten circuits, and Medium stays without 4x MSAA. The [measurements](../docs/plans/pending/unity-u3-evidence.md#u3210-iphone-session-b-measurements) are recorded. The steps stay as the pattern for session C, which gets its own with IPA C (U3.3.5).

The build was IPA B of `4d1a7eb2`, build ID `unity-0.1.0-92951216` ([record](../docs/plans/pending/unity-u3-evidence.md#u329-iphone-build-b)). It is on the owner's PC; the GitHub copy (run 52176695006) has expired. Its check:

```powershell
Set-Location "$env:USERPROFILE\Documents\ChatGPT\RoadsterRace"
$dir = "unity\Builds\u329-hosted\RoadsterRaceU1-4d1a7eb2"
(Get-FileHash "$dir\RoadsterRaceU1-unsigned.ipa" -Algorithm SHA256).Hash.ToLower() -eq "3dd6ce638b7b408082e9a2a9877d90a37475ff4f7f0719468778d2167ac9af0b"
Get-Content "$dir\evidence.txt" -Tail 1
explorer $dir
```

It must print `True` and `result: PASS`. Install it with Sideloadly as in the [U1.2 owner gate](#owner-gate-mac-build-and-sideloadly-install-u12), over the app that is there. Then about 45 minutes on the iPhone 16 Pro Max.
**Before:** at least 60% battery, unplugged, Low Power Mode off, VoiceOver off, sound on. Set the Accessibility Shortcut to VoiceOver (three clicks of the side button).

**Part 1 · Three cold starts.** Three times: force-quit the app, wait ten seconds, open it, **do not touch it for 20 seconds**. Then **Settings › Test scene › Stats › Export JSON › Save to Files › iCloud Drive › Downloads**.
Stay in the app after the third one: the file of part 3 then holds everything that follows.

**Part 2 · A complete Solo Race, once upright and once sideways**

1. Home › Solo Race. Tap the driver, choose another paint and type a name with an accent, such as *José*.
2. Start, draw your line, race it. Is the car in your paint? Does the camera follow it, and does a pinch beside the pads zoom?
3. Press Thrust and Hop, also both at once. Listen: motor, both abilities, contact, menu music.
4. In one race go to the Home Screen and come back, in another turn the phone. The race must be paused; **Resume** starts a new countdown.
5. **As the race ends, keep tapping Thrust and Hop** (once each). The results must stay. Then try **Restart**, **Draw new lines** and **Home**: does the half second before they react feel right?
6. Force-quit and reopen. Are name, paint, laps and camera choice still there? (Difficulty and the sound switch start new each time, as on the web.)

**Part 3 · Graphics and speed.** In **Settings › Graphics** choose **Medium**. Do not restart the app between these races:

| Race | Before it | Laps, phone |
| --- | --- | --- |
| 1 | – | 6, upright |
| 2 | – | 6, sideways |
| 3 | Settings › Test scene › Stats › **MSAA · 4x**, then **Home** in the same list | 6, upright |
| 4 | Settings › Graphics › **High** | 3, upright |

For a direct comparison, tap **MSAA** in the test scene, close Stats and look at the kerbs, white lines and car edges. Note every short freeze and where it was.
At the end: **Settings › Test scene › Stats › Export JSON**, same folder.

**Part 4 · Accessibility.** Turn VoiceOver on in Home and swipe through setup, drawing, race and results. Is everything read? Press both pads directly, also together. Turn it off.
Then try the largest text size, and **Reduce Motion** with one short race. Set both back.

**The questions of the session** (answered in Q282): is this the look for all ten circuits? Are the new screens right? Medium with or without MSAA? Did the results stay after late taps, and is the half second right? Does it feel as good as the
[web game](https://albert-gil.github.io/RoadsterRace/)? Any freeze, wrong sound, cut text or lost choice. Then check the files on the PC and send the output. Do not commit them:

```powershell
Set-Location "$env:USERPROFILE\Documents\ChatGPT\RoadsterRace"
$places = "$env:USERPROFILE\Downloads", "$env:USERPROFILE\iCloudDrive\Downloads"
$files = @(Get-ChildItem $places -Filter "roadster-u13-*.json" -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -gt (Get-Date).AddHours(-12) } | Sort-Object LastWriteTime)
foreach ($f in $files) {
  $j = Get-Content -LiteralPath $f.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
  "$($f.Name)  $($j.buildId)  iOS $($j.device.systemVersion)  SHA-256 $((Get-FileHash -LiteralPath $f.FullName).Hash.ToLower())"
  $j.races | Where-Object { $_.mode -eq 'race' -and $_.frames.racingMs -gt 0 } | Format-Table @{n='graphics';e={$_.choice}}, laps, orientation, @{n='seconds';e={[math]::Round($_.frames.racingMs/1000)}}, effectiveFps, @{n='p95';e={$_.frames.frameP95Ms}}, @{n='p99';e={$_.frames.frameP99Ms}}, @{n='longest';e={$_.frames.frameMaxMs}}, @{n='peak MiB';e={[math]::Round($_.memory.peakBytes/1MB,1)}} -AutoSize | Out-String -Width 200
  $long = foreach ($r in $j.races) { foreach ($s in $r.frames.stalls) { "  over 100 ms: $($s.ms) ms on '$($r.mode)' ($($r.choice)), $([math]::Round($s.runMs/1000,1)) s in" } }
  if ($long) { $long } else { "  no frame over 100 ms" }
  "  heat: $(($j.thermalChanges | ForEach-Object { $_.state }) -join ', ')  memory warnings: $(@($j.memoryWarnings | Where-Object { $_ }).Count)"
}
"files found: $($files.Count)"
if ($files.Count -ge 3) { node unity\Tools\first-stable-frame.mjs $files[0].FullName $files[1].FullName $files[2].FullName }
```

It must find four files: three cold starts and the last one with the races. [Limits](../docs/plans/pending/unity-u3-delivery.md#performance-budgets) at Medium: at least 59 fps, p95 at most 18 ms, p99 at most 20 ms.

## Commands

Run from the repository root. `UNITY` is the Editor executable, for example
`/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity` on a Mac or
`C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe` on Windows.

```sh
# Tests (NUnit XML in unity/Builds; the path is relative to the project)
"$UNITY" -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults Builds/editmode.xml
"$UNITY" -batchmode -nographics -projectPath unity -runTests -testPlatform PlayMode -testResults Builds/playmode.xml

# Xcode project export only (works on Windows with iOS Build Support; no app binary)
"$UNITY" -batchmode -nographics -quit -projectPath unity -buildTarget iOS \
  -executeMethod RoadsterRace.EditorTools.BuildIOS.Build -buildOutput Builds/ios/xcode -buildSummary Builds/ios/unity-build.json

# Full unsigned build on a Mac (Xcode 26, iPhoneOS 26 SDK); add --with-tests to run both test suites first
unity/Tools/build-ios-mac.sh --with-tests
```

The Mac script writes `unity/Builds/ios/RoadsterRaceU1-unsigned.ipa`. Install it with Sideloadly
and a free Apple ID (seven-day refresh). Only share `unity/Builds/ios/evidence.txt`, which records
fixed stage names, exit codes and the final result. Check that the current run passed before using it.
Preflight failures leave the previous report untouched. A bootstrap failure may have no log.

Keep `unity/Builds/ios-diagnostics.log`, `unity/Builds/ios/*.log`, XML and JSON private. Read the
diagnostics log locally for versions, commit, test counts, disk usage, app checks and IPA SHA-256.
It is overwritten when the next run opens it, even if preflight later fails.

## Editor control from the CLI (TOOL-01.4)

`com.unity.pipeline` 1.1.0 lets the Unity CLI inspect and drive an open Editor over loopback. Batch tests and
builds do not need it and stay the gates. Always pass `--project-path unity`. Commit before Editor edits.

```powershell
unity open unity --build-target iOS --until-ready
unity pipeline editors                              # unity, 1.1.0, serverReachable true
unity command --project-path unity                  # command groups
unity command --project-path unity console status   # consoleErrors 0, compilationFailed false
unity close unity                                   # exits without saving
```

Leave both toggles under Project Settings > Pipeline > Runtime off. They add a server that can run code to player
builds. With Editor analytics on, the package reports command names, results and the Unity APIs used by evals to Unity.

Evidence, 2026-12-15, package commit `bbecf00`, Windows, automated only (no device):

- **CLI smoke run passed.** The CLI listed the project on port 7800, all command groups and the 15 EditMode tests.
  Console 0 errors and 0 warnings. An eval returned `6000.3.30f1 iOS`. No project file drifted.
- **Clean export passed.** EditMode 15/15, PlayMode 1/1, zero errors or warnings, 102.3 s, 1,013,525,807 bytes,
  archive SHA-256 `f114d0c2004154ab977b814a5868ebdfbc39f03c0f1b750c217b3cbcf5481afb`.
- **Player contents**, compared file by file with the U1.2.2 export (`6a591840…baa8`): the whole IL2CPP project and
  `global-metadata.dat` are byte-identical, so no package code is in the player. Traces remain in data files:
  `Unity.Pipeline.Attributes.dll` and `Newtonsoft.Json.dll` are named in `ScriptingAssemblies.json`, and
  `globalgamemanagers.assets` holds script records naming `Unity.Pipeline` types (+2,016 bytes).
  The owner accepted these traces on 2026-12-15.
- **Hosted unsigned IPA passed.** The owner dispatched [run 49568724104](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49568724104)
  on `03126d5` (Xcode 26.6, SDK 26.5). Export SHA-256 `4d315b88da3c55e7ef33680d44acb5be5e782d846dd4dd74c239e4b10df0ec3f`.
  IPA 38,758,790 bytes, SHA-256 `073917cf9d173124391693e6f068d5a6b5b2cb3a04eb5704732e7df82ef75edd`. Checked locally: hash, ZIP
  integrity, bundle ID, iOS 26.0, both binaries unsigned ARM64, no signing files. Neither binary contains a
  `Unity.Pipeline` or `Newtonsoft` string. No draft or exchange artifact remained. The
  artifact expires 2026-12-16 15:03 UTC; local copy in `unity/Builds/TOOL-01.4-49568724104/`. Not installed on a device.
- **Intermittent export hang, cause unknown.** One owner export of `03126d5` stalled in `UnityLinker` for over 17 minutes
  before it was interrupted; it normally takes 5 to 8 seconds. A repeat on the same commit passed. If the
  `[BUSY …s] UnityLinker` lines in `export-editor.log` pass a few minutes, stop the run and export again.

## U1.2.2 Windows export and hosted Xcode build

[Q128 and acceptance criteria](../docs/plans/pending/unity-u0-u1-delivery.md#u122--hybrid-ios-build).
Use Windows PowerShell, Python 3.11+ with its standard library, Git, Node 24, GitHub CLI and Unity CLI 1.3.0.
The pinned Editor with iOS Build Support must already be activated locally. The shell tests use Git Bash.
Run from a clean main checkout. Adjust the Python executable path for your installation.

```powershell
$python = "$env:LOCALAPPDATA\Programs\Python\Python312\python.exe"
git fetch origin main
& $python -B unity/Tools/test_hybrid.py
& $python -B unity/Tools/export_ios.py
```

The exporter accepts clean local main ahead of origin for pre-push checks. It imports the exact committed
Assets, Packages and ProjectSettings into a new ignored `unity/Builds/hybrid-*` directory. It compares all
project bytes after each Unity invocation except the ignored, machine-local PackageManager.policy.
A successful run ends with the archive size and SHA-256. Only that run's `export.zip` is eligible for
further verification. Never reuse an earlier run after a failure. Keep the entire folder private.
Each import retains a Library, raw logs, NUnit XML, build report, source and export. Allow 10 GiB free.
Only the generated Xcode tree (excluding the separate Burst debug output) and fixed provenance go in the
archive. Limits are 10,000 files, 512 MiB each, 2 GiB total and 1 GiB compressed. Windows checks ARM64
Mach-O headers for IL2CPP, its compiler and Bee. Execution and SDK compatibility still need macOS.

### U1.2.2 transfer gate

The owner confirmed quota and authorized `contents: write` for the isolated transfer job on 2026-12-15.
The [read-only probe](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49546643046) received HTTP 403.
The [isolated permission check](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49548411332) and
[two-runner text probe](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49549298295) both passed.
Use the owner's existing GitHub CLI session and a clean, fetched main at GitHub's exact SHA. Keep the
terminal open until cleanup completes. After a transfer change run the first command with harmless text
and verify success and cleanup before using the second command with the export's folder name and digest.

```powershell
& $python -B unity/Tools/probe_transfer.py --owner-quota-confirmed
& $python -B unity/Tools/probe_transfer.py --owner-quota-confirmed --build $runFolder $archiveSha256
gh run view $runId
```

The Windows command verifies the archive, uploads one file to a uniquely named unpublished draft, checks
GitHub's asset digest and anonymous denial, then dispatches the [manual workflow](../.github/workflows/unity-ios-hybrid.yml).
Do not publish the draft or create a release. The workflow rejects non-owner dispatches, other refs, reruns
and commit mismatches. The transfer runner requests GitHub's temporary asset redirect. It encrypts the redirect
for a single ephemeral recipient on the read-only build runner. Both jobs use the pinned official actions.
Only the public key and encrypted message cross via temporary Actions artifacts. The private key stays on the
build runner. The build downloads directly from GitHub and verifies the digest before extraction.
Neither the release credential nor the write token goes to Xcode.

The Windows command waits up to ten minutes after dispatch for download, removes the matching draft, confirms deletion
and removes the exchange artifacts. After a successful download it requires both to be listed exactly once. If the
download was not confirmed, it cancels a run that is still active and waits for it to end before listing. Anything
unconfirmed ends with `FAIL stage=exchange-cleanup`. After interruption or cleanup failure, check the printed IDs and remove
only that unpublished draft and its run's `receiver.pub` and `delivery.sealed` artifacts. Drafts have no
automatic cleanup here. The exchange artifacts have a one-day retention limit.

Before the upload the command prints `anonymous api.github.com: 404` and `anonymous github.com: 404`. Without an answer it prints the
reason instead, for example `no answer (certificate refused, code 10: …)`, and ends with `FAIL stage=anonymous-denial exit=1`. It ignores
expired certificates that Windows still holds, so it needs no helper outside the repository ([OI-30](../docs/OPEN_ISSUES.md)).

A successful download only confirms transfer. Check the printed run ID for the build result. Xcode runs
Release for an unsigned iPhoneOS device with a restricted environment. The build verifies the bundle ID,
minimum OS, both ARM64 binaries, lack of signing material and ZIP contents. Download the one-day
`RoadsterRaceU1-<commit>` artifact on success. Check `evidence.txt` for PASS and match the IPA SHA-256
with `provenance.json` before using the Sideloadly steps below. Keep all raw logs private.

### U1.2.2 build evidence

[Run 49551425796](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49551425796) passed on
`c6bf2952409d29cad9e46d23e18b5f0a5a78eef6` on 2026-12-15. Unity 6000.3.30f1 on Windows passed
15 EditMode and one PlayMode test, with no import drift. Export took 73.8 s with zero errors or warnings.
Free space went from 86,986,678,272 to 82,665,578,496 bytes during the run. The private archive was
260,825,189 bytes (1,013,518,643 bytes before compression).

| SHA-256 | Value |
| --- | --- |
| Private export | `6a591840121fa5fe033e677d65fe7422a0a52a9c642df63437e4f13da301baa8` |
| Unsigned IPA | `862cd4183e8ec3d6372abbdce460b1c41928e8ad9d0631d7af9ced6e2ebc8528` |

Authorization took 3 s, transfer 11 s and build 313 s (job timestamps). Standard macos-26-arm64 image
20261207.0551.1 ran macOS 26.7.3, Xcode 26.6 (17F113) and SDK 26.5. Free bytes before and after extraction,
after build and after packaging were 102,339,395,584 / 101,578,428,416 / 98,521,812,992 / 98,348,724,224.
The draft was deleted. An immediate exchange cleanup check failed. Subsequent GETs returned 404 for both
temporary artifacts and only the validated output remained. Cleanup now retries confirmation.

The downloaded 38,756,098-byte IPA passed local checksum, ZIP integrity, bundle ID, iOS 26.0 and unsigned
ARM64 device checks on both Mach-O binaries. The [artifact](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49551425796/artifacts/16883978498)
expires 2026-12-16 13:35 UTC. The owner workstation copy is `unity/Builds/U1.2.2-49551425796/RoadsterRaceU1-unsigned.ipa`.
U1.2 still requires the owner's iPhone 16 Pro Max install and launch and an independent review.

### U1.2.3 cleanup and regression evidence

`06fb5c4` (2026-12-15) answers both findings of the [U1.2.2 review](../docs/reviews/2026-12-15-claude-u1-2-2.md#response-by-the-author-of-the-reviewed-work).
`test_hybrid.py` passed 38/38 on Windows (Python 3.12.10, Node 24.20.0). In temporary copies, each of the seven
surviving mutations (M1, M8–M12, M14) and eight mutations of the new cleanup made the suite fail; the unmodified
control passed. The relay tests run the unmodified script against a fake GitHub. The cleanup has not run against
GitHub: the U1.3 hosted build is its first live check.

### U1.2.4 relay retry evidence (OI-16)

`7849749` (2026-12-16). `message()` in `hybrid_relay.mjs` now retries only the peer download (the artifact's `/zip`
redirect and the storage fetch): at most three attempts, a fixed 3 s pause, so at most 6 s added. Failed checks
(`ERR_ASSERTION`, such as a non-302 reply or a non-HTTPS target) and HTTP 401 or 403 are final. Discovery, the digest
and size check, unsealing, the context binding, the key handling, the exchange format and the cleanup are unchanged and
outside the retried operation. A first-attempt success prints nothing, so the existing log is unchanged. Every failed
or recovered attempt prints one fixed-vocabulary line (`RELAY run=<id> stage=peer-download attempt=n/3
outcome=retry|ok|fail cause=network|timeout|http-<status>|check|error`), never an error text, URL, header or token. The
last failure still ends with the unchanged `FAIL stage=peer-download exit=1`.

- **Tests.** `test_hybrid.py` passed 49/49 on Windows (Python 3.12.10, Node 24.20.0), the 38 existing tests plus 11 in
  `RelayTests`: no retry on a first-attempt success (and no pause); recovery from a network error, timeout, 429, 5xx
  and 404 on either request, on the second and third attempt, and in `receive` with the export digest still checked;
  a permanent failure stops after exactly three attempts, two pauses and no output; 401 and 403 on either request,
  a failed redirect check and a wrong peer digest each stop at one attempt; the context binding still fails after a
  retry; no log line carries a token, URL or signature. The fake GitHub gained per-request outcome plans and a recorded
  pause.
- **Negative controls.** In temporary copies, the unmodified control passed and each of 12 mutations failed the suite:
  one attempt only; four attempts; retry on 401/403; retry on failed checks; no pause; a 60 s pause; a retried digest
  failure; the digest check removed; the final failure swallowed; the token logged; a first-attempt success logged;
  404 treated as final.
- **Gates.** `pnpm typecheck`, `pnpm test` (1792 passed, 19 skipped) and `pnpm build` passed. `export_ios.py` at
  `7849749` passed 85 EditMode and 12 PlayMode tests (private archive 1,020,733,246 bytes, 263,064,569 compressed,
  SHA-256 `7a584f1db7ec30182db31be7bd85b92af55450755bd134cb8e80efb6ad0ea41d`).
- **Hosted run.** [Run 49702375268](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49702375268) passed on
  `7849749` (authorize 2 s, transfer 16 s, build 10.6 min). **No retry fired:** the log has no `RELAY` line, so the
  download succeeded on the first attempt, and the run proves the changed relay still completes a real transfer. The
  draft was deleted, only the validated artifact remained (both exchange artifacts gone), and no draft release exists.
- **IPA.** `RoadsterRaceU1-unsigned.ipa`, 40,387,512 bytes, SHA-256
  `26e2cf5ba324aab1e3865865c3b4311c2c2497d883d731d6f81e2beb1f349041` (matches `provenance.json`), `evidence.txt`
  PASS, `unzip -t` clean. Kept at `unity/Builds/U1.2.4-49702375268/` (ignored by git). The
  [artifact](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49702375268/artifacts/16955792825) expires
  2026-12-17 02:42 UTC. No device test: the app is the unchanged U1.4 project.
- **Not shown.** A live retry has not been observed, so OI-16 stays open. Cause of the original failures is still
  unknown; the log line's `cause` field will record it if a retry fires.

## U1.3 native performance diagnostics

The original U1.3 evidence below covers the skeleton. Use **Stats** in either replay.

[Plan row](../docs/plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility) ·
[U0.10 baseline](../docs/benchmarks/2026-12-14-u0-10-baseline.md) · [U0.10 procedure](../docs/benchmarks/2026-12-13-u0-10-procedure.md).
The app measures from launch and exports one JSON record per launch in the historical U0.10 format (schema 1, same field names). U1.7.1 removed the temporary web collector and Capacitor PerfProbe; the original implementation is retained at `ref-u0` (`a5ec9a2`). The Unity diagnostics and archived benchmark evidence remain available.

| Part | What it does |
| --- | --- |
| `Core/Diagnostics/FrameSampler.cs` | Frame intervals as in the [historical U0.10 web sampler](https://github.com/Albert-Gil/RoadsterRace/blob/a5ec9a2be2f269af4251cef7d8d4961758a7574b/src/presentation/race-sampler.ts): nearest-rank p50/p95/p99, counts over 20, 34 and 250 ms, hidden and loading intervals counted but never measured. Keeps 216,000 intervals per run (the web kept 36,000) |
| `Core/Diagnostics/DiagnosticsSession.cs` | Record builder based on the [historical U0.10 collector](https://github.com/Albert-Gil/RoadsterRace/blob/a5ec9a2be2f269af4251cef7d8d4961758a7574b/src/app/benchmark.ts), including the U0.10.1 F1 correction: readings due every 15 s and at 10:00 of accumulated active time, never wall-clock time; the ten-minute reading is the first probe at or after the threshold |
| `Core/Diagnostics/DiagnosticsExport.cs` | Deterministic, culture-independent JSON. Every null field is listed once in `unavailable` with its reason |
| `Runtime/Diagnostics/DiagnosticsRecorder.cs` | Starts before the first scene. Measures `Update` intervals (Stopwatch), polls thermal state once a second, counts `Application.lowMemory`, keeps the screen awake, autosaves `roadster-u13-latest.json` when the app goes to the background |
| `Runtime/Diagnostics/DiagnosticsOverlay.cs` | Status line plus **Export JSON** (share sheet) and **Copy JSON** (clipboard). Taps come from the Input System (EnhancedTouch, per touch ID); IMGUI only draws, because the Input System cannot feed IMGUI |
| `Runtime/Plugins/iOS/RoadsterPerfProbe.mm` | `task_vm_info.phys_footprint`, `os_proc_available_memory`, `ProcessInfo.thermalState`, Low Power Mode, process start (`sysctl`), `hw.machine`, iOS version, build number, native screen, share sheet; historical reference: [Capacitor PerfProbe at ref-u0](https://github.com/Albert-Gil/RoadsterRace/blob/a5ec9a2be2f269af4251cef7d8d4961758a7574b/ios/App/App/SceneDelegate.swift) |

**Fields compared with U0.10.** Same names and meanings unless listed. `memory` covers the whole Unity process (the web
figure was the Capacitor process only), so never compare the two as totals. `launches[].processToPageMs` is process start
to first managed code; `pageToSceneReadyMs` runs from there to the first `Update` of the bootstrap scene; `pageToHomeMs` is
unavailable (no Home screen). `races[]` holds measured runs of the original skeleton or, since U1.4,
the named circuit replay. `laps`, `cars` and the web-only race-phase fields (`countdownFrames`, `otherFrames`,
`coveredFrames`, `coveredMs`, `lateStart`, `lateVisible`, `stepDownPending`) are null and listed in `unavailable`.
Additions: `source`, `device.unityVersion`, `graphicsApi`, `scriptingBackend`, `frames.frameMaxMs`, `frames.targetFrameRate`,
`probes[].managedHeapBytes`, `races[].inProgress`. The original `scale` was screen width divided by display
resolution width. U1.5 records the requested URP scale and [peak draw calls](#u15-measurement-procedure).
The field list the tests check is `Tests/EditMode/Fixtures/u010-fields.txt`, generated from the four accepted captures:

```powershell
Set-Location "$env:USERPROFILE\Documents\ChatGPT\RoadsterRace"
node -e "const fs=require('fs'),s=new Set();const w=(o,p)=>{if(Array.isArray(o)){for(const x of o)w(x,p+'[]');return}if(o&&typeof o==='object')for(const[k,v]of Object.entries(o)){const q=p?p+'.'+k:k;s.add(q);w(v,q)}};for(const f of['newport-auto','newport-mid','tahoe-auto','tahoe-mid'])w(JSON.parse(fs.readFileSync('docs/benchmarks/results/u0-10/'+f+'.json','utf8')),'');console.log([...s].filter(p=>!/\.(changesDuring|changesBefore)\[\]\./.test(p)).sort().join('\n'))"
```

**Limits.** Frame times are main-loop intervals at `Application.targetFrameRate` 60 (unless the U1.7.3 diagnostic Rate switch is on; see `refresh` in each run), not GPU or display-presentation
times; since U2.0 those are separate fields ([U2.0](#u20-performance-instrumentation)). Thermal changes are stamped within about one second. One record per launch: relaunching starts a new record (the
autosave file is overwritten). The skeleton has no simulation, so these are skeleton numbers; U1.7 measures the U1.4/U1.5
scenes. iPad is untested (U1.7.2).

### U1.3 evidence (automated only, no device)

Commit `690b8ccce0adbeacec333d0e0d80fea3e8d3af79`, Windows, 2026-12-15:

- **Tests.** EditMode 59/59 and PlayMode 9/9, locally and again in the exporter's clean import (no drift). Twelve targeted
  mutations (jank threshold, percentile rank, hidden intervals, ten-minute mark and selection, probe spacing, slow frames,
  snapshot isolation, thermal de-duplication, null listing, culture, tap y-axis) each made EditMode fail; sources were
  restored and re-hashed afterwards.
- **Export.** 73.1 s, zero errors and warnings. The Xcode project compiles `Libraries/RoadsterRace/Runtime/Plugins/iOS/RoadsterPerfProbe.mm`,
  and IL2CPP declares all 16 `RRDiag_` entry points with matching C signatures. Archive 1,015,200,417 bytes
  (261,128,001 compressed), SHA-256 `b205eb0a7251b4c42c26ab617543aff8b6f613355702f135e1104c185d889d7a`.
- **Live U1.2.3 cleanup check.** The first text probe, [run 49591996623](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49591996623),
  failed in the unchanged relay: the transfer job's one-shot artifact download failed 1 s after listing `receiver.pub`
  (`FAIL stage=peer-download`), and the build job then timed out (`peer-discovery`). The new failure-path cleanup worked: draft
  deleted and confirmed, run finished, no exchange artifact or draft left. The repeat, [run 49593583479](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49593583479),
  passed, and the success-path cleanup left nothing behind.
- **Hosted build.** [Run 49593958562](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49593958562) passed: transfer 16 s,
  build 11 min 3 s (job timestamps). Image 20261207.0551.1, macOS 26.7.3, Xcode 26.6 (17F113), SDK 26.5. Free bytes before
  and after extraction, after build and after packaging: 102,298,435,584 / 101,535,485,952 / 98,470,514,688 / 98,262,597,632.
  The draft and both exchange artifacts were removed; only the IPA artifact remains (expires 2026-12-16 16:59 UTC).
- **IPA, checked locally.** 38,867,022 bytes, SHA-256 `a8abfd1d2aff7713520dc51204a5da1141855f744f2a967f71a69adf83cbba9d`
  (matches `provenance.json`), ZIP intact, one app and nothing outside `Payload/`, bundle ID and iOS 26.0, both Mach-O
  binaries unsigned ARM64, no signing files, all 16 `RRDiag_` symbols in UnityFramework, no `Unity.Pipeline` or
  `Newtonsoft` strings. Local copy: `unity/Builds/U1.3-49593958562/`.
- **Device.** Recorded separately in [U1.3 device evidence](#u13-device-evidence-owner-iphone-16-pro-max).

### U1.3 device evidence (owner, iPhone 16 Pro Max)

The owner installed the run 49593958562 IPA (`690b8cc`) and followed the owner check on 2026-12-15. The two exports
are committed unchanged in [`Evidence/u1-3/`](Evidence/u1-3/). Both come from one launch: the second was exported 69 s
after the first and contains it unchanged plus the following run.

| File | SHA-256 | Bytes |
| --- | --- | --- |
| `roadster-u13-iPhone17,2-2026-12-15T18-50-08-807Z.json` | `e5c702bdec09dcdc0bb3488943b32a676878dee573a694a823b15e06ab201097` | 21,448 |
| `roadster-u13-iPhone17,2-2026-12-15T18-51-17-863Z.json` | `4d92c75d0aac2f332b8871ea0e8fbc06ea4b30843b3b7854a34161263da1f898` | 25,043 |

- **Device.** `iPhone17,2`, iOS 27.2.1, Metal, IL2CPP, 1320×2868 native (440×956 points, scale 3), 120 Hz display,
  frame cap 60. Thermal nominal throughout, Low Power Mode off, no memory warnings.
- **Cold launch.** Process start to first managed code 558 ms, to the first `Update` 2,658 ms.
- **Measured run (portrait, untouched).** 848,618 ms active, 50,902 frames, all kept (not truncated). p50 16.662 ms,
  p95 16.842 ms, p99 16.925 ms, maximum 189.195 ms. Over 20 ms: 2; over 34 ms: 1; over 250 ms: 0. No hidden or
  loading intervals, no resize. 58 probes, 15 s apart; the ten-minute probe at 600,011 ms.
- **Memory (phys_footprint).** 209 MiB at launch, 258 MiB after one minute, then flat at 259 MiB to the end of the
  run (263 MiB at the second export). Available memory 3.0–3.1 GiB. Managed heap under 4 MiB.
- **Second run (after the first export).** 68,714 ms, 4,119 frames, p95 16.99 ms, maximum 52.186 ms, over 20 ms: 7,
  over 34 ms: 1. The extra slow frames coincide with the share sheet; not investigated.
- **Export.** `unavailable` lists exactly the 10 web-only paths, so every native reading worked. Export JSON opened
  the share sheet twice (saved to iCloud Drive and to the PC). The owner confirmed Copy JSON pasted the JSON.
- **Orientation.** The owner confirmed the app rotates to both landscapes and back with the label, status line and
  both buttons inside the screen. No export was taken in landscape, so this result is the owner's report only.
- **Not covered.** iPad (the second device of the reference pair) and the U1.4 touch items. These are skeleton
  numbers: no simulation or race scene, so U1.7 must not compare them with U0.10 race runs.

### U1.3 owner check (iPhone 16 Pro Max)

1. Check the IPA, then install it with Sideloadly as in the [U1.2 owner gate](#owner-gate-mac-build-and-sideloadly-install-u12) below. In PowerShell:

   ```powershell
   Set-Location "$env:USERPROFILE\Documents\ChatGPT\RoadsterRace"
   git pull origin main
   git log -1 --format="%h %s"
   $dir = "unity\Builds\U1.3-49593958562"
   if (-not (Test-Path "$dir\RoadsterRaceU1-unsigned.ipa")) { gh run download 49593958562 -n RoadsterRaceU1-690b8ccce0adbeacec333d0e0d80fea3e8d3af79 -D $dir }
   (Get-FileHash "$dir\RoadsterRaceU1-unsigned.ipa" -Algorithm SHA256).Hash.ToLower()
   Get-Content "$dir\evidence.txt" -Tail 1
   ```

   The hash must be `a8abfd1d2aff7713520dc51204a5da1141855f744f2a967f71a69adf83cbba9d` and the last line `result: PASS`.
2. Prepare as for U0.10: portrait, battery at least 80% and unplugged, Low Power Mode off, Auto-Brightness off at about
   50%, a Focus mode on, phone rested 15 minutes with the screen off.
3. Force-quit Roadster Race U1 if it is open, wait 10 seconds and open it from the Home Screen (cold launch). Keep the
   phone upright and do not touch it for 12 minutes. The status line above the two buttons shows the active time.
4. When it shows 12:00 or more, tap **Export JSON** and choose **Save to Files › iCloud Drive** (folder `RoadsterRace U1.3`)
   or **Mail**. If the share sheet does not open, tap **Copy JSON** and paste into Notes or Mail instead, and say so.
5. Then rotate to both landscapes and back. Report whether the label, outline, status line and buttons stay inside the
   screen's safe area in each orientation.
6. Check the file on the PC (do not commit it; the next agent turn records it). The command looks in Downloads and in
   iCloud Drive's Downloads folder, where Save to Files puts it:

   ```powershell
   Set-Location "$env:USERPROFILE\Documents\ChatGPT\RoadsterRace"
   $f = Get-ChildItem "$env:USERPROFILE\Downloads\roadster-u13-*.json", "$env:USERPROFILE\iCloudDrive\Downloads\roadster-u13-*.json" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime | Select-Object -Last 1
   $f.FullName
   $j = Get-Content -LiteralPath $f.FullName -Raw | ConvertFrom-Json
   "{0}: schema {1}, {2}, {3} iOS {4}, {5:N1} min active, cold launch {6} ms, 10-min thermal {7}, footprint {8:N0} MiB, unavailable {9}" -f $f.Name, $j.schema, $j.source, $j.device.machine, $j.device.systemVersion, ($j.racingMs / 60000), $j.launches[0].processToSceneReadyMs, $j.tenMinute.thermalState, ($j.tenMinute.physFootprintBytes / 1MB), $j.unavailable.Count
   $j.unavailable | Format-Table path, reason -AutoSize
   ```

   Expected: schema 1, `iPhone17,2`, at least 12 min active, a ten-minute thermal state, and 10 unavailable paths (all
   web-only fields). Any other path means a device reading failed; report it. Tell the agent the iOS version, whether both buttons worked, and the orientation result.

## U1.6 math probe

These instructions describe the historical U1.6 build. Newport replaces the on-screen probe.

[Plan row](../docs/plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility) · [results](../docs/benchmarks/2026-12-15-u1-6-float-determinism.md).
`Core/Determinism/` runs the simulation's floating-point operations on fixed inputs; `Runtime/Determinism/` adds the
**Math probe** button between the build text and the U1.3 controls. It blocks one frame, writes `roadster-u16-*.json` and
opens the share sheet (if that fails, the JSON goes to the clipboard). Do not use the same launch for U1.3 frame times.
The same Core files run without Unity in `Tools/MathProbe/` (.NET 10) and in the manual
[Linux workflow](../.github/workflows/unity-math-probe.yml). `tools/duel-audit/math-probe.mjs` is the JavaScript twin and comparer.

### U1.6 build and device evidence

Commit `689fa312379469e1289e57b9ec2051bc817c098b`, 2026-12-15:

- **Tests.** EditMode 74/74 and PlayMode 10/10, locally and in the exporter's clean import. Comparer self-test 11/11.
- **Export.** Archive 1,015,671,808 bytes (261,217,462 compressed), SHA-256 `a359c2c9e00e8a26270997908f33d551e2b91f49dfbce965f3c3f1123d3f538b`.
- **Hosted build.** [Run 49632830633](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49632830633) passed: transfer 16 s,
  build 8 min 19 s (job timestamps), macOS 26.7.3, Xcode 26.6, SDK 26.5. The temporary draft was deleted.
- **IPA, checked locally.** 38,893,736 bytes, SHA-256 `928178756bb6308d4eae0764e1ab8093434d2a53894e52a527370ae2c9ca15af`
  (matches `provenance.json`), ZIP intact, bundle ID and iOS 26.0, UnityFramework ARM64, no signing files, probe present.
  The artifact expires 2026-12-16 20:02 UTC. Local copy: `unity/Builds/U1.6-49632830633/`.
- **Device (owner, iPhone 16 Pro Max, iOS 27.2.1).** The Math probe button and share sheet worked; the
  [export](../docs/benchmarks/results/u1-6/iphone17-2-il2cpp.json) is recorded in the [results](../docs/benchmarks/2026-12-15-u1-6-float-determinism.md).
  Layout in landscape was not reported.

### U1.6 owner check (iPhone 16 Pro Max)

Done 2026-12-15; kept for a rerun after a Unity or Xcode change.

No rest period, battery level or 12-minute wait is needed.

1. Check the IPA in PowerShell, then install it with Sideloadly as in the [U1.2 owner gate](#owner-gate-mac-build-and-sideloadly-install-u12)
   (it replaces the U1.3 build):

   ```powershell
   Set-Location "$env:USERPROFILE\Documents\ChatGPT\RoadsterRace"
   git pull origin main
   git log -1 --format="%h %s"
   $dir = "unity\Builds\U1.6-49632830633"
   if (-not (Test-Path "$dir\RoadsterRaceU1-unsigned.ipa")) { gh run download 49632830633 -n RoadsterRaceU1-689fa312379469e1289e57b9ec2051bc817c098b -D $dir }
   (Get-FileHash "$dir\RoadsterRaceU1-unsigned.ipa" -Algorithm SHA256).Hash.ToLower() -eq "928178756bb6308d4eae0764e1ab8093434d2a53894e52a527370ae2c9ca15af"
   Get-Content "$dir\evidence.txt" -Tail 1
   explorer $dir
   ```

   It must print `True` and `result: PASS`.
2. Open Roadster Race U1 and tap **Math probe** (middle of the screen). The app freezes briefly, then the share sheet opens.
   Choose **Save to Files › iCloud Drive › Downloads**.
3. Compare it on the PC (do not commit it; the next agent turn records it):

   ```powershell
   Set-Location "$env:USERPROFILE\Documents\ChatGPT\RoadsterRace"
   $f = Get-ChildItem "$env:USERPROFILE\Downloads\roadster-u16-*.json", "$env:USERPROFILE\iCloudDrive\Downloads\roadster-u16-*.json" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime | Select-Object -Last 1
   $f.FullName
   node tools/duel-audit/math-probe.mjs compare docs/benchmarks/results/u1-6/linux-x64.json $f.FullName
   ```

   The header must name `unity-il2cpp-iPhone17,2`. Differences in `sin`, `cos`, `atan2` or `exp` are a result, not a fault.
   Tell the agent the file is there, or what went wrong.

## Owner gate: Mac build and Sideloadly install (U1.2)

The full Mac build is optional under Q128. The owner install and launch check applies to either route.

Windows can import, test and export but cannot compile the app. On the Mac, use a fresh clone of `main`;
never copy a Windows checkout (CRLF scripts fail in bash; `.gitattributes` keeps `*.sh` LF in new checkouts).

1. Once: Unity Hub signed in with the Personal licence, Editor 6000.3.30f1 with iOS Build Support, Xcode 26
   with the iPhoneOS 26 SDK (`xcodebuild -runFirstLaunch` after installing Xcode). Have about 20 GB of free disk.
2. Build in Terminal:

   ```sh
   git clone https://github.com/Albert-Gil/RoadsterRace.git ~/RoadsterRace 2>/dev/null || git -C ~/RoadsterRace pull --ff-only
   cd ~/RoadsterRace && git status --short -- unity && git log -1 --oneline
   unity/Tools/build-ios-mac.sh --with-tests
   cat unity/Builds/ios/evidence.txt        # last line must be: result: PASS
   shasum -a 256 unity/Builds/ios/RoadsterRaceU1-unsigned.ipa
   ```

3. Sideloadly: connect the iPhone 16 Pro Max by cable, choose `RoadsterRaceU1-unsigned.ipa`, sign with a free Apple ID.
   On the iPhone allow the profile (Settings › General › VPN & Device Management) and turn on Developer Mode if
   asked (Settings › Privacy & Security, then restart). Launch Roadster Race U1: the bootstrap scene shows the
   build label and safe-area outline in portrait and both landscapes.
4. Report to the agents: commit, `evidence.txt` contents, IPA SHA-256, device model and iOS version, installed
   (yes/no), launched (yes/no), and any crash. Keep logs, the Apple ID and Sideloadly details private.

Hosted CI (`.github/workflows/unity-ios.yml`, manual, exact case-sensitive `refs/heads/main` only) stops at licence
activation until U1.2.1 has a supported unattended Personal activation provisioned by the owner. Never commit licence files, Hub sessions,
passwords or signing material.
