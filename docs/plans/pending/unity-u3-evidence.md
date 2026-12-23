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
