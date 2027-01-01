# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (Unity) | 2027-01-01 | U3.3.5, second part: iPhone build C. The owner exports and uploads **this commit** in his own window, so nobody commits or pushes until the hosted build has passed | `unity/README.md`; records in `docs/plans/**`, `docs/OPEN_ISSUES.md`, `docs/handoff-archive/**`, `AI_HANDOFF.md`. No app file |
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

### 2026-12-31 — Claude Code (Unity) — Medals are earned in the running app; Unity has nothing left that can start today

- **Commits.** Claim `47151247` on `b4bb7ef9`; `b660780f` (U3.5.1.1); then this release with the records (all `[skip ci]`). **[Record](docs/plans/pending/unity-u3-evidence.md#u3511-medals-in-the-running-app)**; Editor only, no iPhone.
- **Done.** Finish, clean and rival medals from real races, stored when the race pauses or ends or the app is left, never while racing. No screen shows them yet (U3.5.2).
- **Checks run.** .NET 391 passed, 1 skipped as before; EditMode 259 of 259; PlayMode 168 of 168 in six parts, none skipped, without a graphics card; 0 bytes per frame in six races. `HomeLetsGoOfTheRaceAndTheCircuit` (OI-35) passed. **Not run:** iPhone, iOS export, all PlayMode tests in one Editor; `pnpm`, browser, duel and legacy (nothing they read changed).
- **For the PM.** (1) Close U3.5.1.1; the rest of U3.5.1 waits for the Challenges screen and all ten circuits. (2) The list of the first Unity entry of today.
- **Skills used.** `unity:using-unity`, `unity-cli`, `superpowers:test-driven-development`, `superpowers:verification-before-completion`.
- **Deployment.** None: `[skip ci]`; no web or server file changed.
- **Unresolved.** As in the first Unity entry of today.
- **Next action.** Graphics takes [row 4](docs/plans/PROGRESS.md#next-queue), U3.4.2, which may start now: `claude --agent graphics --model opus --effort xhigh`. **On 1 January Unity makes build C first** (row 2).

### 2026-12-31 — Claude Code (Unity) — The checks for iPhone build C pass; the trial export was stopped for lack of memory

- **Commits.** Claim `14840b8d` on `a647ba83`; then this release with the records (both `[skip ci]`). No code changed.
- **Checks run** ([table](docs/plans/pending/unity-u3-evidence.md#before-iphone-build-c)). All 80 stored races, 0 divergences; the scenery of Newport, San Diego Fleet and LAX is what the web game gives; `unity/Tools` 55 of 55. **Not run:** the export. Claude Code stopped the trial after one minute, during the import, with 4.2 of 15.7 GB free. So the full PlayMode run in one Editor is still not proven on this code.
- **For build C on 1 January.** Start the PC again, open nothing else, and run the export in a PowerShell window of its own. OI-35 could stop it by chance; no exception applies.
- **Skills used.** `unity:using-unity`, `unity-cli`, `superpowers:verification-before-completion`.
- **Deployment.** None: `[skip ci]`; no web or server file changed.
- **Unresolved.** As in the entry below.
- **Next action.** Unity connects the medals and challenge stamps to a race in the app, on the circuits that are there (first part of [U3.5.1](docs/plans/pending/unity-u3-delivery.md#u35--features-that-need-several-circuits), Q307): `claude --agent unity --model opus --effort high`.

### 2026-12-31 — Claude Code (Unity) — Race setup offers Newport, San Diego Fleet and LAX; the code for iPhone build C is ready

- **Commits.** Claim `2c59a430` on `8dcaefca`; `908142cd` (U3.3.21); `44f31c1f` (U3.3.22); `c8acbaad` (U3.3.5); `58699187` (a clearer test message); `51080f12` records; then this release (all `[skip ci]`). **[Record](docs/plans/pending/unity-u3-evidence.md#u3321-u3322-and-u335-the-export-limit-the-shared-race-and-three-circuits)**; everything in the Editor on the owner's PC, no iPhone.
- **Done.** PlayMode may take an hour in the export. A race of several people shows no line. "Change" in race setup steps through three circuits, and the scenery follows the race; tournaments and the tutorial stay on Newport Island. The workaround of `00d25319` is gone.
- **Owner decisions Q305 A, Q306 A and Q307** ([log](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)). Q307: the Unity session goes on with one Unity item after another until he says otherwise, each with its own claim. Next free number: Q308.
- **Checks run.** EditMode 259 of 259; PlayMode 166 tests in five parts, none skipped, without a graphics card; 0 bytes per frame in six races, now also on Fleet with a crash; `test_hybrid.py` 55 of 55; `git diff --check`. **One test failed once and then passed every time, cause not found: OI-35.** **Not run:** iPhone, VoiceOver, iOS export; stored races and .NET (no rule or game code changed); `pnpm`, browser, duel and legacy (nothing they read changed).
- **Two risks for the export on 1 January.** (1) All PlayMode tests in one Editor, as the export runs them, are not proven on this code: the run was stopped at 4.7 GB because the PC ran short of memory. Close other programs first. (2) OI-35 could stop it by chance; no exception applies.
- **For the PM.** (1) Close U3.3.21, U3.3.22 and U3.3.23. (2) `docs/unity/PARITY_MATRIX.md`, lines 32 and 33, still says that the player numbers are missing. (3) Q306 A: schedule the starting grid of Fleet under the time plates after session C, together with the 73.6 points that `ScreenArea.cs` keeps free for a Thrust pad of 80.
- **Skills used.** `unity:using-unity`, `unity-cli`, `unity-pipeline`, `superpowers:test-driven-development`, `superpowers:systematic-debugging`, `superpowers:verification-before-completion`.
- **Deployment.** None: `[skip ci]`; no web or server file changed.
- **Unresolved.** OI-25 and OI-33 (iPhone, session C), OI-34 (export of build C), OI-35 (new); OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 and OI-23 not looked at again.
- **Next action.** Unity makes a trial iOS export and the checks for build C on this PC, without a hosted build ([plan row U3.3.5](docs/plans/pending/unity-u3-delivery.md#u33--other-modes-on-newport-island)): `claude --agent unity --model opus --effort high`.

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
