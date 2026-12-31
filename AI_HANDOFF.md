# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (Unity) | 2026-12-31 | U3.3.21, U3.3.22 and the code of U3.3.5 (row 2); no hosted build before 1 January | `unity/Tools/export_ios.py`, `unity/Tools/test_hybrid.py`; in `unity/Assets/RoadsterRace/`: `Runtime/App/RaceView.cs`, `Runtime/App/TestScene.cs`, `Runtime/BootstrapInfo.cs`, `Runtime/UI/` `Look.cs`, `SetupPage.cs`, `RacesPage.cs` and `UiHost.cs` (Q301 A), `Tests/**`; `unity/README.md`; records in `docs/plans/**`, `docs/OPEN_ISSUES.md`, `docs/handoff-archive/2026-12.md`, `AI_HANDOFF.md` |
Follow the [working agreement](AGENTS.md#working-agreement-for-every-coding-agent-claude-code-chatgptcodex-cursor) to claim
and release the turn on GitHub. Use the current row and newest relevant entries to resume work.

## Entry template

```
### YYYY-MM-DD — <agent> — <short title>
- Commits: <hash> <subject> (main)
- Completed: …
- In progress / not finished: …
- Findings: … (verified / assumed)
- Proposed changes (not done): …
- Review requests: … (link docs/reviews/… when written)
- Disagreements / alternatives: …
- Unresolved: … (link docs/OPEN_ISSUES.md ids)
- Checks run: … ; not run: …
- Next actions: …
```

Older entries are in the [December](docs/handoff-archive/2026-12.md) and [November](docs/handoff-archive/2026-11.md) handoff archives.

## Entries

### 2026-12-30 — Claude Code (UX/UI) — Every car has its player number at the start; a skipped test would have stopped iPhone build C

- **Commits.** Claim `945d2aa5` on `aefea925`; `44e19e25` (U3.3.23); `8521f04f` (one test); `8a9ed8c2` records; then this release (all `[skip ci]`). **[Record](docs/plans/pending/unity-u3-evidence.md#u3323-player-numbers-over-the-cars)**; everything in the Editor on the owner's PC, no iPhone.
- **Done.** A number in the driver's paint behind every car, with a thin line to it: in every countdown with more than one car, and with several people also for the first 2 s of the race. The 3-2-1 steps aside where it would cover them.
- **Owner decisions Q303 and Q304, both A** ([log](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)): the thin line; no cars on the grid behind "Take your corner", so U3.3.22 loses that part. He approved the look from pictures, with number 4 touching the "Leader lap" plate on the iPhone SE on its side at the largest text. Next free number: Q305.
- **Three faults found late and corrected** ([table](docs/plans/pending/unity-u3-evidence.md#three-faults-that-the-items-own-tests-had-missed)). The third matters to everyone who adds tests: **`export_ios.py` stops for a skipped test and runs without a graphics card, so no test may use `Assert.Ignore` there.**
- **Checks run.** EditMode 259 of 259. PlayMode in five parts, 153 tests: all passed with the graphics card; without it 151 passed and 2 were skipped on `44e19e25`. `8521f04f` corrects that test; its part passes both ways, 46 of 46 with none skipped. Every measured race 0 bytes. `git diff --check`, links. **Not run:** all PlayMode tests in one process on this code, as the export runs them; iPhone, VoiceOver, iOS export; stored races and .NET (no rule or game code changed); `pnpm`, browser, duel and legacy (nothing they read changed).
- **For the PM.** (1) Close U3.3.23. (2) `docs/unity/PARITY_MATRIX.md`, lines 32 and 33, still says that the numbers are missing.
- **For Unity, in the turn of row 2.** (1) San Diego Fleet with four people on an iPhone SE upright: the starting grid lies under the time plates, because `UiHost.Fit` gives `SetScreen` no number of players. (2) One full PlayMode run in a single process was stopped for low memory; close other programs before the export. (3) `unity/README.md` needs a row for `CarNumbers.cs` in the table of `Runtime/UI`, and `CarNumbersPlayTests`.
- **Skills used.** `unity:using-unity`, `unity-cli`, `unity-pipeline`, `create-ui`, `craft-game-floors`, `superpowers:brainstorming`, `superpowers:test-driven-development`, `superpowers:systematic-debugging`, `superpowers:verification-before-completion`.
- **Deployment.** None: `[skip ci]`; no web or server file changed.
- **Unresolved.** OI-25 and OI-33 (iPhone, session C), OI-34 (export of build C); OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 and OI-23 not looked at again.
- **Next action.** Unity takes [row 2](docs/plans/PROGRESS.md#next-queue), U3.3.21 and U3.3.22, then U3.3.5: `claude --agent unity --model opus --effort high`.

### 2026-12-30 — Claude Code (PM) — The modes are closed; three small items come before iPhone build C on 1 January

- **Commits.** Claim `4d2d6473` on `50eb0b7d`; `7bf65ba3` records; then this release (all `[skip ci]`).
- **Owner decisions** ([log](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)). Q299 to Q302, all A: the export's PlayMode time limits may rise; player numbers come before build C; Unity may edit four UI files for a simple choice of circuit; session C is on 1 January, with the build made that day. Next free number: Q303.
- **Closed** ([log](docs/plans/CLOSED_ITEMS.md#closed-items-log-since-2026-12-10)). U3.3.4, U3.3.7, U3.3.12 to U3.3.15 and U3.3.18 to U3.3.20. None of it has run on an iPhone.
- **New items** ([gates](docs/plans/pending/unity-u3-delivery.md#before-iphone-build-c-u337-to-u3311-and-u348)). U3.3.21 Unity, the time limit; U3.3.22 Unity, the shared race as on the web; U3.3.23 UX/UI, a number over each car. The queue has five rows in a new order; older entries use the old row numbers.
- **Read in the code, not run.** The export has a second limit of 2,400 s around the 1,800 s. In the app the scenery is loaded by `TestScene.LoadCircuit`, which is private and starts with Newport, so U3.3.5 needs more than a menu to race on Fleet or LAX.
- **Not queued.** `SaveFolder.Delete`: the entry below says that it throws without a folder, but the code catches that case (unchanged since 27 December). If a test shows it again, the Unity role gets it with the message. `ScreenArea.cs` keeps 73.6 points free and the Thrust pad needs 80: the owner looks at it in session C.
- **Reviews.** None new. AUD-01.2 is due on 6 January; the PM asks about Q233 on 3 January.
- **Forecast.** [6 to 7 January](docs/plans/pending/unity-u3-delivery.md#target-dates-and-temporary-routing), before 7 to 8; an estimate from turn counts.
- **Housekeeping.** Three older entries moved to the [December archive](docs/handoff-archive/2026-12.md); the parity matrix names the modes that now have screens.
- **Checks run.** Links, anchors and table columns in the changed files (one old broken anchor in the December archive, `#session-a-build`, left as it is), `git diff --check`. **Not run:** everything else (documents only; nothing the web checks read changed).
- **Skills used.** `unity:using-unity` (index only, to name the skills in the rows).
- **Deployment.** None: documents only, `[skip ci]`.
- **Unresolved.** OI-25 and OI-33 (iPhone, session C), OI-34 (export of build C); OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 and OI-23 not looked at again.
- **Next action.** UX/UI takes [row 1](docs/plans/PROGRESS.md#next-queue), U3.3.23: `claude --agent ux-ui --model opus --effort high`.

### 2026-12-30 — Claude Code (UX/UI) — Every mode has its screens: friends, Time Trial, tournaments and the tutorial

- **Commits.** Claim `c727555c` on `d95d8b6f`; `7b53b499` (U3.3.20); `1392a7b8` (U3.3.12); `72ef5636` (U3.3.13); `2b202286` (OI-28); `c68e1859`, `62ca9eb2`, `e6bb05da`, `95b445c9`, `dab04d4d`, `3286445a` (U3.3.4); `26d66762` (allocation test); `dcef94c2` records; then this release (all `[skip ci]`). **[Record](docs/plans/pending/unity-u3-evidence.md#u334-u3312-u3313-and-u3320-the-screens-of-every-mode)** of all four; everything in the Editor on the owner's PC, no iPhone.
- **U3.3.4.** All modes start from Home and are played to their end: two to four people, Time Trial, a Custom Tour, a saved tournament, the tutorial. Every new screen fits six iPhones, both ways up, at normal and largest text. A press no longer gets lost when a second finger lands (OI-28).
- **U3.3.12, U3.3.13, U3.3.20.** Thrust 80 points and smaller labels; Sectors is the red first button of the rail; seven menu pictures 10.7 MiB instead of 37.55.
- **Owner decisions Q294 to Q298** ([log](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)). Q297 and Q298 let this turn edit six test files of other roles. Next free number: Q299.
- **The allocation test failed now and then.** Unity's collector sometimes finds dead objects late, before this turn too; the test allows for it now, still with a limit of 0 bytes. What holds them is not known.
- **Found for others** ([list](docs/plans/pending/unity-u3-evidence.md#4-the-screens)). `RaceView.cs` shows the line of player 1 with several people, the web hides it; cars and numbers on the grid are missing before the start; `ScreenArea.cs` still keeps 73.6 points free for the pads; `SaveFolder.Delete` throws without a folder.
- **Checks run on `26d66762`.** PlayMode 141 of 141 with the graphics card and 141 of 141 without it; every measured race 0 bytes. EditMode 232 of 232 without a graphics card on `3286445a` (nothing it reads changed since); `git diff --check`, apart from Unity's own `.meta` files; links. **Not run:** iPhone, VoiceOver, iOS export; stored races and .NET (no rule or game code changed); `pnpm`, browser, duel and legacy (nothing they read changed).
- **For the PM.** (1) Close U3.3.4, U3.3.12, U3.3.13 and U3.3.20. (2) **Before U3.3.5, Unity raises the 1,800 s limit of PlayMode in `export_ios.py`: the full run takes about 1,850 s.** (3) U3.3.5 can remove the workaround of `00d25319`, and needs a named exception in `Runtime/UI` for its choice of circuits. (4) `docs/unity/PARITY_MATRIX.md`, line 27, still says that no screen starts these modes.
- **Skills used.** `unity:using-unity`, `create-ui`, `craft-game-floors`, `unity-cli`, `unity-pipeline`, `superpowers:brainstorming`, `superpowers:test-driven-development`, `superpowers:systematic-debugging`, `superpowers:verification-before-completion`.
- **Deployment.** None: `[skip ci]`; no web or server file changed.
- **Unresolved.** OI-25, OI-33 (iPhone), OI-34; OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 and OI-23 not looked at again.
- **Next action.** Unity takes [row 4](docs/plans/PROGRESS.md#next-queue), U3.3.5, first the time limit in `export_ios.py`: `claude --agent unity --model opus --effort high`.

### 2026-12-29 — Claude Code (Graphics) — Three Newport textures are compressed: 8 MiB instead of 22

- **Commits.** Claim `04fff2db` on `e3d21a05`; `ea3547da` (U3.3.19); `69742436` records; then this release (all `[skip ci]`). **[Record](docs/plans/pending/unity-u3-evidence.md#u3319-three-newport-textures-compressed-oi-33)** with sizes, pictures and checks.
- **Done.** All three import as ASTC 4×4 for iOS: 8.00 MiB, read from the import in the Editor. No baked file changed; no change is visible at Medium or High; San Diego Fleet and LAX look as accepted.
- **Found.** The import setting alone blurs the asphalt, because Unity enlarges a picture softly. `VenuePictures.cs` now enlarges it itself. **UX/UI will meet the same in U3.3.20:** compare close up, and reuse that method.
- **Not shown.** Memory on the iPhone. 396 to 405 MiB at Medium is calculated; OI-33 stays open until session C.
- **Owner decision Q293** ([log](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)): one test of the Unity role, `Tests/EditMode/VenueTests.cs`, follows the new sizes. Next free number: Q294.
- **Checks run on `ea3547da`.** `venue-bake.mjs --check` for three circuits; EditMode 230 of 230 and the PlayMode class `NewportPlayTests` 8 of 8, both without a graphics card; `git diff --check`. **Not run:** iPhone, iOS export, the full PlayMode run (last on `726aab07`; build C repeats it), stored races and .NET (no rule or game code changed); `pnpm`, browser, duel and legacy (nothing they read changed).
- **For the PM.** Close U3.3.19. The points of the entry below are still open, with the 1,800 s limit of `export_ios.py` before U3.3.5.
- **Skills used.** `unity:using-unity`, `unity-cli`, `unity-pipeline`; `light-scene` was loaded but not needed.
- **Deployment.** None: `[skip ci]`; no web or server file changed.
- **Unresolved.** OI-33 (iPhone), OI-25, OI-28, OI-34; OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 and OI-23 not looked at again.
- **Next action.** UX/UI takes [row 3](docs/plans/PROGRESS.md#next-queue), U3.3.4 with U3.3.12, U3.3.13 and U3.3.20; the owner approves pictures of U3.3.12 and U3.3.13 before code: `claude --agent ux-ui --model opus --effort xhigh`.

### 2026-12-29 — Claude Code (Unity) — The modes run in the app, the closed lap shows, finished cars disappear; the export is free of the closing crash

- **Commits.** Claim `13f1cc4d` on `0077e9a4`; `6ab9c609` (U3.3.18); `3d46ac19`, `25744c4b`, `726aab07` (U3.3.7); `45b4d5cd` (U3.3.14); `0319f3be` (U3.3.15); `3944b174` records; then this release (all `[skip ci]`). **[Record](docs/plans/pending/unity-u3-evidence.md#u3318-u337-u3314-and-u3315-the-closing-crash-the-modes-in-the-app-the-closed-lap-and-finished-cars)** of all four; everything in the Editor on the owner's PC, no iPhone.
- **U3.3.18, OI-34.** No crash on closing in two full PlayMode runs without a graphics card, as the export makes them, nor in two with it and a new cache file. An outdated cache was probably the cause; not proven. **Found:** the export of build C would have stopped anyway, because four tests failed without a graphics card. Fixed in three test files, with unchanged limits.
- **U3.3.7.** Time Trial with its ghost, tournaments, multiplayer and the tutorial run in the app, with pads for four people. Stored races of 2 to 4 people give their hashes with up to eight fingers; 0 bytes per racing frame in every mode; nothing is written while racing. **No screen starts these modes before U3.3.4**; the record lists what it calls and what is missing.
- **U3.3.14, OI-32,** and **U3.3.15, OI-31.** Gates met; both rows are removed from the issue list. The owner sees both on the iPhone in session C.
- **Owner decision Q292** ([log](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)): connections in `Runtime/UI/UiHost.cs`, and afterwards the test file changes of U3.3.18. Next free number: Q293.
- **Checks run on `726aab07`.** EditMode 230 of 230 and PlayMode 119 of 119 without a graphics card; PlayMode 119 of 119 with it; 80 of 80 recorded races; .NET 386 passed, 1 skipped as before; `git diff --check`. **Not run:** iPhone, VoiceOver, iOS export; `pnpm`, browser, duel and legacy (nothing they read changed).
- **For the PM.** (1) Close U3.3.18, U3.3.7, U3.3.14 and U3.3.15. (2) **`export_ios.py` stops PlayMode after 1,800 s; it needs 1,630 s now, and U3.3.4 adds tests.** Give a Unity item the higher limit before U3.3.5. (3) Delete OI-34 when that export has passed.
- **Skills used.** `unity:using-unity`, `unity-cli`, `unity-pipeline`, `superpowers:systematic-debugging`, `superpowers:test-driven-development`.
- **Deployment.** None: `[skip ci]`; no web or server file changed.
- **Unresolved.** OI-25 (which program holds the Windows lock; the iPhone part until session C), OI-28, OI-33, OI-34; OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 and OI-23 not looked at again.
- **Next action.** Graphics takes [row 2](docs/plans/PROGRESS.md#next-queue), U3.3.19: `claude --agent graphics --model opus --effort high`.
