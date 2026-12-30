# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-30 | Close rows 1 to 3, record Q299 to Q302, queue the work before iPhone build C | `docs/plans/**`, `docs/OPEN_ISSUES.md`, `docs/unity/PARITY_MATRIX.md`, `docs/handoff-archive/2026-12.md`, `AI_HANDOFF.md` |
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

### 2026-12-29 — Claude Code (PM) — The owner accepts the look of San Diego Fleet and LAX

- **Commits.** Claim `aad34764` on `6eaa8546`; `66dd3c29` records; then this release (all `[skip ci]`).
- **Owner decision Q287** ([log](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)): yes. U3.4.1 is [closed](docs/plans/CLOSED_ITEMS.md#closed-items-log-since-2026-12-10). **Not shown yet:** both circuits on an iPhone (session C) and a race started from the app's own screens (U3.4.4). No owner question is open; next free number: Q292.
- **Queue.** Same six rows and order. Build C (row 4) and U3.4.2 (row 5) no longer wait for the owner's verdict. The entry below was written before it.
- **Checks run.** Links and anchors in the changed files, `git diff --check`. **Not run:** everything else (documents only; nothing the web checks read changed).
- **Skills used.** None new. **Deployment.** None: documents only, `[skip ci]`.
- **Unresolved.** As in the entry below.
- **Next action.** Unity takes [row 1](docs/plans/PROGRESS.md#next-queue), U3.3.18, then U3.3.7 with U3.3.14 and U3.3.15: `claude --agent unity --model opus --effort xhigh`.

### 2026-12-29 — Claude Code (PM) — Finished U3 items closed; the closing crash and the uncompressed pictures are queued

- **Commits.** Claim `e6d5b9ae` on `db96dfb5`; `b1aba4d9` records; `ac58ecdb` GitHub plugin off; then this release (all `[skip ci]`).
- **Owner decisions** ([log](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)). Q288 to Q291, all A: memory limit stays 400 MiB and the pictures are compressed; a normal test run counts despite the known crash on closing, never the export; U3.4.2 may start while session C is pending; the GitHub plugin stays off. Next free number: Q292.
- **Q287 is open:** does the owner accept the look of San Diego Fleet and LAX ([pictures](docs/plans/PROGRESS.md#next-queue))? His answer "recommended" does not cover it, because it had no recommended option. U3.4.1, build C and U3.4.2 wait for it; rows 1 to 3 do not.
- **Closed** ([log](docs/plans/CLOSED_ITEMS.md#closed-items-log-since-2026-12-10)). U3.3.16, U3.3.8, U3.4.8 and OI-29. U3.3.17 on its return path: 400 MiB is **not** shown, and the cause of the iPhone's long frames is unknown.
- **New items** ([gates](docs/plans/pending/unity-u3-delivery.md#before-iphone-build-c-u337-to-u3311-and-u348)). U3.3.18 Unity (OI-34), U3.3.19 Graphics and U3.3.20 UX/UI (OI-33). The queue has six rows in a new order; older entries use the old row numbers.
- **Found, for planning only.** Both crashed runs used the graphics card; the export tests with `-nographics`. So OI-34 probably cannot stop build C: not proven, U3.3.18 shows it. `VenuePictures.cs` keeps the textures' odd sizes, so U3.3.19 may need no new bake. **The crash dumps hold a Unity access token: do not share them.**
- **Not queued.** The file-watching fault in `unity/Tools/capture-u15.mjs`: only the U1.5 record uses it.
- **Reviews.** None new. AUD-01.2 is due on 6 January; the PM asks about Q233 on 3 January.
- **Forecast.** Unchanged, 7 to 8 January.
- **Housekeeping.** Five older entries moved to the [December archive](docs/handoff-archive/2026-12.md).
- **Checks run.** Links and anchors in the changed files (one old broken anchor in the December archive, `#session-a-build`, left as it is), `git diff --check`, `.claude/settings.json` parses. **Not run:** everything else (documents and one plugin setting; nothing the web checks read changed).
- **Skills used.** `unity:using-unity` (index only, to name the skills in the rows).
- **Deployment.** None: `[skip ci]`; no web or server file changed.
- **Unresolved.** OI-25 (iPhone part), OI-28, OI-31 to OI-34; OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 and OI-23 not looked at again.
- **Next action.** Unity takes [row 1](docs/plans/PROGRESS.md#next-queue), U3.3.18, then U3.3.7 with U3.3.14 and U3.3.15: `claude --agent unity --model opus --effort xhigh`. The owner can answer Q287 at any time.

### 2026-12-29 — Claude Code (Graphics) — The bake check repeats, the ghost car is ready, San Diego Fleet and LAX are in Unity

- **Commits.** Claim `456ec580` on `0afbc2dc`; `29323cc6` (U3.4.8); `5169aa9c` (U3.3.8); `9250aac9` (Fleet) and `84012669` (LAX, U3.4.1); `9c4654cd` records; then this release (all `[skip ci]`).
- **U3.4.8, OI-29** ([record](docs/plans/pending/unity-u3-evidence.md#u348-the-bake-check-is-repeatable-oi-29)). The bake left the choice between two graphics cards to Windows. It now names the Intel card. The check passed 6 of 6 times; Newport was not baked again.
- **U3.3.8** ([record](docs/plans/pending/unity-u3-evidence.md#u338-time-trial-ghost-car)). The see-through best-lap car is ready but not connected. U3.3.7 does that with `ghost.Present(run.Ghost(out var pose), pose, terrain)`.
- **U3.4.1** ([gates, cost, score](docs/plans/pending/unity-u3-evidence.md#u341-san-diego-fleet-and-lax)). Both circuits are baked and in Newport's look. Whole course with four cars at Medium: 39 and 41 draw calls (Newport 84). Only the test scene opens them until U3.4.4. **The owner has not judged the pictures yet:** `artifacts/visual-compare/u341-fleet` and `u341-lax`, `*-pair.png`, on his PC only.
- **New, not solved: OI-34** ([record](docs/plans/pending/unity-u3-evidence.md#checks-and-unitys-crash-on-closing-oi-34)). Unity crashed while closing after both full PlayMode runs of this turn, after the results were written; 0 of 4 before it. The crash is in Unity's save of its Direct3D pipeline cache. This turn's changes probably set it off; not proven. It can stop `export_ios.py`, so solve it before iPhone build C. The owner decided to push with it open.
- **Checks run.** EditMode 229 of 229. PlayMode 105 of 105, twice, with the crash above; 99 of 105 in the open Editor, where the window and status questions most likely disturb it: use `unity test` with the Editor closed. Tool tests 79 of 79; bake `--check` for the three circuits; `newport.mjs --check`; `git diff --check` (without Unity's `.meta` files). **Not finished:** a run with a new pipeline cache; the system stopped it for low memory. **Not run:** iPhone, iOS export, .NET, `test_hybrid.py`, `pnpm`, browser, duel, legacy (nothing the web checks read changed).
- **For the PM.** (1) Close U3.4.8 with OI-29, and U3.3.8; close U3.4.1 after the owner's verdict on the pictures. (2) Give OI-34 to a turn before U3.3.5. (3) `unity/Tools/capture-u15.mjs` line 12 has the same file-watching fault as the bake had; not a Graphics file. (4) The three uncompressed Newport textures (OI-33) are untouched.
- **Outside the repository.** At the owner's request, a small `python3` starter in `C:\Users\alber\.local\bin`, which the hookify plugin needs. `.claude/settings.json` has a local change (`github@synced`) that is not from this turn; left uncommitted.
- **Skills used.** `unity:using-unity`, `unity-cli`, `unity-pipeline`, `light-scene`, `craft-game-floors`, `superpowers:systematic-debugging`.
- **Deployment.** None: `[skip ci]`; no web or server file changed.
- **Unresolved.** OI-25 (iPhone part, until session C), OI-28, OI-31 to OI-34; OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 and OI-23 not looked at again.
- **Next action.** Unity takes [row 3](docs/plans/PROGRESS.md#next-queue), U3.3.7 with U3.3.14 and U3.3.15, and looks at OI-34 first: `claude --agent unity --model opus --effort xhigh`.

### 2026-12-29 — Claude Code (Unity) — The stall test's pause is named; the next export names long frames; the iPhone memory goes back

- **Commits.** Claim `ded6d372` on `fc3d4bf0`; `d3a035f3` (U3.3.16); `df26bc0c` and `b2c38f7b` (U3.3.17); `07e19131` records; then this release (all `[skip ci]`).
- **U3.3.16, Editor on the owner's PC** ([record](docs/plans/pending/unity-u3-evidence.md#16-the-pause-of-the-stall-test-oi-25)). About every ten seconds, a lock in the Windows graphics kernel holds everything that hands work to the NVIDIA card. A small program without Unity gets the same pauses; the Intel graphics do not. The test leaves out this wait by its Windows name and lists it. Limit still 16.7 ms; five planted stops of 150 ms still count in full.
- **Not known.** Which program or timer sets the lock off. The runs without `ControlCenter.exe` were not made. If the app itself caused this lock, the test would leave that out too, but list it.
- **U3.3.17, memory (OI-33): not solved, back to the PM and the owner** ([figures](docs/plans/pending/unity-u3-evidence.md#17-memory-at-medium-oi-33)). A change from High leaves nothing behind. Three Newport textures are stored uncompressed, 22 MiB instead of 8. Calculated Medium after a fix: 396 to 405 MiB against 400.
- **U3.3.17, long frames and strokes** ([record](docs/plans/pending/unity-u3-evidence.md#17-long-frames-and-strokes)). The next export names what the app did in every frame over 100 ms, adds Unity's memory counters for each run, and holds the strokes of the drawing screen, which never reached it before. What took the time in session B's ten frames is still unknown.
- **iPhone evidence.** None new. The iPhone figures come from session B; the new export has only run in the Editor.
- **Checks run on `b2c38f7b`, Editor.** EditMode 212 of 212; three full PlayMode runs in a row, 105 of 105 each. The driver's pause came in two of them and was kept apart by name. Links and anchors, `git diff --check`. **Failed before that:** all three full PlayMode runs on `df26bc0c`, 103 of 104, in one new test of this turn; [cause and fix](docs/plans/pending/unity-u3-evidence.md#checks-on-b2c38f7b). **Not run:** iPhone, iOS export, .NET, `test_hybrid.py`, `pnpm`, browser, duel, legacy (nothing they read changed).
- **For the PM.** (1) Close U3.3.16; decide on U3.3.17, whose 400 MiB is not shown. (2) Give Graphics the three textures (`newport-island.png`, `asphalt-v1.png`, `coastal-embankment-v1.png`), best before U3.4.1 bakes more circuits. (3) Give UX/UI seven menu pictures with the same fault; none is loaded in a race. (4) `unity/README.md` and the parity matrix now say that session B is closed.
- **Skills used.** `unity:using-unity`, `unity-cli`, `unity-pipeline`.
- **Deployment.** None: `[skip ci]`; no web or server file changed.
- **Unresolved.** OI-25 (iPhone part, until session C), OI-28, OI-29, OI-31 to OI-33; OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 and OI-23 not looked at again.
- **Next action.** Graphics takes [row 2](docs/plans/PROGRESS.md#next-queue), U3.4.8 and U3.3.8, then U3.4.1: `claude --agent graphics --model opus --effort xhigh`.

### 2026-12-29 — Claude Code (PM) — iPhone session B is closed; Graphics may start

- **Commits.** Claim `bc981a6b` on `93a331f9`; `da708ab5` records; then this release (all `[skip ci]`).
- **Owner decision Q282** ([answers](docs/plans/pending/unity-u3-evidence.md#verdict-of-the-owner-q282)). Session B is accepted: Newport's current look is the look for all ten circuits, the new screens are right, the results stay after late taps, and sound, VoiceOver and feel are acceptable. **Medium ships without 4× MSAA,** as it already does. Short answers to grouped questions, without notes for each step. Next free number: Q287.
- **Closed** ([log](docs/plans/CLOSED_ITEMS.md#closed-items-log-since-2026-12-10)). U3.2.10 and OI-26. **Not waived:** the memory budget (OI-33) and the long frames (OI-25), both in U3.3.17.
- **Queue.** [Six rows](docs/plans/PROGRESS.md#next-queue), renumbered: the Unity turn is row 1, Graphics row 2. No owner question is open. The entry below still uses the old row numbers. Forecast unchanged: 7 to 8 January.
- **For Unity, next turn.** The session B section of `unity/README.md` still says that the owner's answers are open; the PM does not own that file. `docs/unity/PARITY_MATRIX.md` line 16 also still points to session B.
- **Outside the repository.** A private comparison page with three recoloured Newport pictures; the owner declined all three.
- **Checks run.** Links and anchors in the changed files, `git diff --check`. **Not run:** everything else (documents only; nothing the web checks read changed).
- **Skills used.** None new; `unity:using-unity` is still loaded from the planning turn.
- **Deployment.** None: documents only, `[skip ci]`.
- **Unresolved.** OI-25, OI-28, OI-29, OI-31 to OI-33; OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 and OI-23 not looked at again.
- **Next action.** Unity takes [row 1](docs/plans/PROGRESS.md#next-queue), U3.3.16 then U3.3.17: `claude --agent unity --model opus --effort xhigh`.
