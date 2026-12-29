# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-29 | Owner decisions Q280 to Q286, closures, new items and queue to IPA C | `AI_HANDOFF.md`, `docs/plans/**`, `docs/OPEN_ISSUES.md`, `docs/handoff-archive/2026-12.md` |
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

### 2026-12-29 — Claude Code (Unity) — Session B measured; the memory tests are reliable; the upload check is open on one step

- **Commits.** Claim `87679860` on `8a4fc7a8`, extended in `2b66d7fa` and `3de22e49`; `d9ec2427` (session B), `c156bf17` (U3.3.11), `2b66d7fa` (U3.3.10), `307e7f7f` (U3.3.9), `0add12ac` records, `df9a4f47` rule for the web checks, `c15ef9c4` the owner's probe; then this release (all `[skip ci]`). **No app file changed.**
- **iPhone evidence (session B, IPA B).** Measurements only ([record](docs/plans/pending/unity-u3-evidence.md#u3210-iphone-session-b-measurements)): frame limits met in all four races; memory at Medium 410 to 419 MiB against 400 (OI-33); ten frames over 100 ms, none in a race. **The owner's verdict is open, so session B is too.**
- **Automated evidence, Editor and Python on Windows** ([record](docs/plans/pending/unity-u3-evidence.md#u339-to-u3311-before-iphone-build-c)). **U3.3.9:** the 48 bytes were one allocation that Unity's profiler split in two at a frame change; the test now joins them. **U3.3.10:** seven tests read the profiler in place of the unreliable counter. OI-24 and OI-27 closed.
- **U3.3.11 is not closed (OI-30).** The certificate part passed in the owner's window without the helper. The probe as a whole failed: GitHub never started [run 52481815658](https://github.com/Albert-Gil/RoadsterRace/actions/runs/52481815658) and refused to cancel it.
- **Checks run.** Race test alone 20 of 20, 0 bytes; memory tests 80 of 80; EditMode 212 of 212; PlayMode 95, **94 and 94** of 95; `test_hybrid.py` 54 of 54; `pnpm` typecheck, test (1,950 passed, 19 skipped) and build on `c156bf17`, nothing they read changed since; links; `git diff --check`. **Failed:** the stall test in two full runs (OI-25, known pattern). **Not run:** iOS export, .NET, 80-race corpus, browser, duel, legacy.
- **Owner decisions 2026-12-29, for the PM's log.** Q280 A. Three PlayMode files added to U3.3.10. **U3.3.9 accepted although its gate asks for three clean full runs; not valid for IPA C.** Web checks only when something they read changed ([rule](AGENTS.md#working-agreement-for-every-coding-agent-claude-code-chatgptcodex-cursor)).
- **For the PM.** (1) **OI-25 needs a Unity item before IPA C:** the export stops on any failed test. (2) OI-33 needs an item, and the owner's word on which launch figure the 3 s limit means. (3) Session B: High has no GPU reserve, and touch to ink recorded no stroke. (4) U3.3.12 to U3.3.15 were not part of this turn.
- **Not in the approved file list.** One reference in `RoadsterRace.Tests.EditMode.asmdef`, needed for the shared helper; claimed in `2b66d7fa`.
- **Skills used.** `unity:using-unity`, `unity-cli`, `unity-pipeline`.
- **Deployment.** None: tests, tools and documents only, `[skip ci]`.
- **Unresolved.** OI-25, OI-26, OI-28 to OI-33; OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 and OI-23 not looked at again.
- **Next action.** Owner: give the verdict on [iPhone session B](unity/README.md#owner-iphone-session-b-u3210). A PM turn then records it and the points above: `claude --agent pm`.

### 2026-12-29 — ChatGPT (PM) — Owner playtest feedback registration

- **Commits.** Claim `b29a432f` on `99aa1917`, registration `bedf09f9`, then this release. Documentation only, `[skip ci]`; no game, Pages, Render or iPhone build changes. CLI git/gh unavailable for remote writes (TLS error and no gh login); published each commit via GitHub Git data API with expected-head, non-force fast-forward updates.
- **Completed.** Five owner observations registered as [U3.3.12 to U3.3.15](docs/plans/pending/unity-u3-delivery.md#owner-playtest-feedback-2026-12-29-u3312-to-u3315) (suggested priorities and exit gates), [OI-31 and OI-32](docs/OPEN_ISSUES.md), linked from the [playtest backlog](docs/plans/PROGRESS.md#playtest-backlog-status). Q281 records the owner's one-off authorization to publish despite Q233; no continuing exception. No queue or approved code changes; exact build/device evidence still pending.
- **Checks.** Read current working agreement, PM role, U3 plan, issues and routing; loaded `unity:using-unity` for task skill routing; checked free IDs, new links and exact contents of all four records against published main. No code/build/device test run (documentation registration only).
- **Next action.** Owner completes [U3.2.10, session B](unity/README.md#owner-iphone-session-b-u3210); Claude Code records evidence and PM allocates feedback corrections before C if approved. Q280 and existing quality gates remain unchanged.

### 2026-12-28 — Codex (Reviewer) — NET-03.1.7 · Server review, round 2

- **Commits.** Claim `a2a5f04a` on `5656e455`, report `cf1d1477`, then this release. Documentation only, `[skip ci]`. No Pages, Render or prototype deployment.
- **[Round 2](docs/reviews/2026-12-28-codex-net-03-1-6-round-2.md).** F1, F3 and F4 closed. Two and three simultaneous returns passed over sockets while drawing and racing. No P0/P1 remains for NET-03.2. **F2 and F5 reopened at P2** before NET-03.4 relies on the measurements. A later relay can prove a checksum was missed before disconnect. A change of slowest circuit can exclude a stored failure on resume. Author response pending, owner decides after round 2. PM records the outcome in the queue.
- **Checks.** Release build with warnings as errors, .NET 95 Core / 90 Game / 196 Room (26 traces, 46 races), x64 80/80 and all four negative controls, [Linux CI](https://github.com/Albert-Gil/RoadsterRace/actions/runs/52129948089) at `39be3541`, F# Interactive probes, Node recount of the three runs, pnpm 11.25.0 typecheck / test (1,950 passed, 19 skipped) / build on host after sandbox type resolution failed, links and `git diff --check`. Skipped opt-in load repeat, Unity, devices, browser, web duels and legacy. The original 18 PC states remain unverified.
- **Routing.** Read and applied `plugin-management` for discovery, `unity:using-unity` for routing, `build-multiplayer-game` for authority and rejoin checks, and `unity-workbench:unity-bug-investigation` for controlled reproductions. Work advertised GitHub, CLI listed no marketplace plugins or MCP servers. No advertised `code-review` or `security-review` skill and no `csharp-ls` on PATH. Used the Reviewer procedure, scoped Git diff, `gh` (Q71) and .NET diagnostics for this custom server. The first interactive probe needed the installed ASP.NET runtime added to assembly resolution. No delegates.
- **Open.** Q280 and OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 to OI-30 unchanged. U3 priority and Q233 remain.
- **Next action.** Owner completes [U3.2.10, iPhone session B](unity/README.md#owner-iphone-session-b-u3210). The [row 2](docs/plans/PROGRESS.md#next-queue) Unity handoff uses Claude Code, Opus 5.6 XHigh, subject to session B or Q280.

### 2026-12-28 — Claude Code (PM) — Two Unity turns closed, the work before iPhone build C is allocated

- **Commits.** Claim `87c7c0a2` on `8e300869`; `07e8d7fd` records; then this release (all `[skip ci]`).
- **Closed** ([log](docs/plans/CLOSED_ITEMS.md#closed-items-log-since-2026-12-10)). U3.2.8.b.15, .14 and U3.2.9: implemented; iPhone acceptance (session B) and the independent recheck (U3.4.5.a) are pending. U3.3.1 to U3.3.3: at logic level only, on their documented evidence.
- **Owner decisions recorded** ([log](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)). Q275 to Q279. The exceptions are used up; **none covers IPA C.**
- **Session B.** No result in the records and no export found in iCloud Drive or Downloads on this PC. Nothing assumed; its defects go first.
- **New items** ([gates](docs/plans/pending/unity-u3-delivery.md#before-iphone-build-c-u337-to-u3311-and-u348)). U3.3.7 connects the modes to the app; U3.3.8 draws the ghost car; U3.3.9 finds the 48 bytes (OI-27); U3.3.10 (OI-24); U3.3.11 (OI-30); U3.4.8 repairs the bake check (OI-29) before U3.4.1.
- **Found.** OI-24 concerns three test files, not one. PAR-084 and PAR-092 would have closed without a ghost or a shared race in the app; they move to U3.3.7. U3.5.1 had no app file either: it now connects to the app and stores no medal during a race.
- **Unchanged.** `UiHost` background (U3.3.4) and removal of its workaround (U3.3.5); `export_ios.py`; NET-03.1.7; Q233 until 4 January.
- **Forecast.** All of U3 still 6 to 7 January, the 7th more likely, without reserve ([basis](docs/plans/pending/unity-u3-delivery.md#target-dates-and-temporary-routing)).
- **Owner question Q280** ([text](docs/plans/PROGRESS.md#next-queue)). May U3.3.9 to U3.3.11 start before session B is closed? Recommended: yes. Until answered: no.
- **Housekeeping.** Two older entries moved to the [December archive](docs/handoff-archive/2026-12.md).
- **Checks run.** Links and anchors in the changed files, `git diff --check`. **Not run:** everything else (documents only).
- **Skills used.** `unity:using-unity` (index only, to name the skills in the rows).
- **Deployment.** None: documents only, `[skip ci]`.
- **Unresolved.** OI-24 to OI-30; OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 and OI-23 not looked at again.
- **Next action.** Owner: [iPhone session B](unity/README.md#owner-iphone-session-b-u3210). Then Unity takes [row 2](docs/plans/PROGRESS.md#next-queue): `claude --agent unity --model opus --effort xhigh`. Meanwhile Codex can take row 7: `.\tools\launch-codex.ps1 -Agent reviewer -Task NET-03.1.7 -Model gpt-6.3-astra -Effort high`.

### 2026-12-28 — Claude Code (Unity) — Time Trial, tournaments, multiplayer and tutorial: the logic is done

- **Commits.** Claim `bc98248f` on `7844c8f3`; `b400800d` (U3.3.1), `86e88b15` (U3.3.2), `fccbe97d` (U3.3.3), `994379e2` records; then this release (all `[skip ci]`).
- **Completed.** All web cases, championship cases and stored races of the three rows match ([evidence](docs/plans/pending/unity-u3-evidence.md#u331-to-u333-time-trial-tournaments-multiplayer-and-tutorial-without-screens)). 19 planted faults, all caught. Logic without screens: **the app does not use it yet, and there is no iPhone evidence.**
- **Approved with the plan.** `Core/Host/RaceSession.cs` can freeze a race after a tick. Two differences from the web: a best lap is stored when the race ends or pauses, and loading a tournament awards a missed cup badge.
- **Checks run.** .NET 381 passed, 1 skipped; EditMode 212 of 212; 80 of 80 recorded races; `git diff --check` (only Unity's own spaces in folder `.meta` files). **Failed:** PlayMode 93 of 94, the owner's full run: `ARaceFrameAllocatesNothing(False)` counted 48 bytes, then 0 alone. **Not run:** iPhone, VoiceOver, browser, duel, legacy; `pnpm` (Q200 A).
- **Owner, 2026-12-28, for this turn only; the PM enters it in the decision log (next free number Q275, with those of build B):** that one failure is accepted.
- **For the PM.** (1) **Before IPA C:** a Unity item that finds the source of the 48 bytes ([OI-27](docs/plans/pending/unity-u3-evidence.md#the-48-bytes-again-oi-27)); it can stop the export. (2) **Before U3.3.4:** no row connects this logic to the running app. (3) No row draws the ghost car. (4) U3.5.1: medals must not be stored during a race ([details](docs/plans/pending/unity-u3-evidence.md#for-the-pm)). Still open: OI-24, OI-29, and OI-30 before IPA C.
- **Skills used.** `unity:using-unity`, `unity-cli`, `unity-pipeline`.
- **Deployment.** None: `[skip ci]`, nothing under `src/`, `assets/` or `server/`.
- **Unresolved.** OI-24 to OI-30.
- **Next action.** Owner: [iPhone session B](unity/README.md#owner-iphone-session-b-u3210), planned for today; its defects go first. Then the PM.

### 2026-12-27 — Claude Code (Unity) — iPhone build B is built; both memory tests are corrected

- **Commits.** Claim `f5febe57` on `74320b49`; `a0cf9cc1` (U3.2.8.b.15), `74d0629f` (U3.2.8.b.14), `4d1a7eb2` records and **build commit**, `d146c3e8` records of the build; then this release (all `[skip ci]`).
- **IPA B (U3.2.9).** [Run 52176695006](https://github.com/Albert-Gil/RoadsterRace/actions/runs/52176695006), `result: PASS`, build ID `unity-0.1.0-92951216`, SHA-256 `3dd6ce63…9af0b`, on the owner's PC ([evidence](docs/plans/pending/unity-u3-evidence.md#u329-iphone-build-b)). **No iPhone evidence yet.**
- **.15 (OI-27).** The test counted pages of earlier apps, and held one itself. 0 bytes in both cases in three full runs and in the export. **.14 (OI-24).** Unity's own check counts wrongly now and then; no allocation found in the car effects. The test now reads the profiler ([evidence](docs/plans/pending/unity-u3-evidence.md#u328b15-and-14-both-memory-tests)).
- **Owner, for build B only; the PM enters it in the decision log (next free number Q275).** Accepted: the failed bake `--check` of Newport, and three quiet runs with 0 bytes in place of one with 48 bytes. He also approved repeating the upload after two failures.
- **Checks run.** EditMode 212 of 212; PlayMode 94, 94 and 93 of 94 (OI-25, known pattern, passed alone), then 94 of 94 in the export; .NET 359 passed, 1 skipped; 80 of 80 recorded races; `test_hybrid.py` 49 of 49; `git diff --check`; links. **Failed:** bake `--check`, 7 of 7 tries (OI-29). **Not run:** iPhone, VoiceOver, browser, duel, legacy; `pnpm` (Q200 A).
- **For the PM.** OI-24: `RaceAllocationTests` uses the same unreliable counter. OI-29: Graphics, before the next bake. **OI-30: before IPA C,** an expired certificate on the owner's PC stops the hosted build; build B needed a local helper that is not in the repository.
- **Not in the file list.** `UiHost.cs` was changed for one fault run with the owner's approval, then restored; never committed.
- **Skills used.** `unity:using-unity`, `unity-cli`, `unity-pipeline`.
- **Deployment.** None: tests and documents only, `[skip ci]`.
- **Unresolved.** OI-24 to OI-30; OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 and OI-23 not looked at again.
- **Next action.** Owner: [iPhone session B](unity/README.md#owner-iphone-session-b-u3210). Meanwhile Unity can take [row 3](docs/plans/PROGRESS.md#next-queue).

### 2026-12-27 — Claude Code (PM) — Both unreliable memory tests come before iPhone build B

- **Commits.** Claim `442e7020` on `d8956633`; `2c92f111` records; then this release (all `[skip ci]`).
- **Owner decisions** ([log](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)). **Q273** the race allocation test first, session B on 28 December. **Q274 A** Unity also does U3.2.8.b.14 (OI-24) before the build and may edit `CarLookTests.cs`. Next free number: Q275.
- **PM error, corrected.** The rule for build B (Q268 A, Q270 A) allowed failures that `export_ios.py` never accepts; the PM had not checked the script. [Corrected rule](docs/plans/pending/unity-u3-delivery.md#known-unreliable-tests-build-b-only-q268-a): the script stays unchanged; one repeat of the export if only OI-24 or OI-25 fails and passes alone.
- **For Unity, row 1.** Order .15, .14, U3.2.9. Taking .15 out of the full run must not leave a skipped test, because the export refuses that too. .14: a cause in the effects or the car stops the build and goes to Graphics; no cause found is recorded, and the build goes on.
- **New.** `UiHost.Lay` leaves the last menu's background: UX/UI corrects it in U3.3.4, and Unity removes its workaround in U3.3.5.
- **Queue.** [Five rows](docs/plans/PROGRESS.md#next-queue). Nothing closed: U3.2.9 stays open until IPA B exists. Forecast unchanged: all of U3 on 6 to 7 January.
- **Housekeeping.** Three older entries moved to the [December archive](docs/handoff-archive/2026-12.md).
- **Checks run.** Links and anchors in the changed files, `git diff --check`. **Not run:** everything else (documents only).
- **Skills used.** `unity:using-unity` (index only, to name the skills in the Unity rows).
- **Deployment.** None: documents only, `[skip ci]`.
- **Unresolved.** OI-24 to OI-28; OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 and OI-23 not looked at again.
- **Next action.** Unity takes [row 1](docs/plans/PROGRESS.md#next-queue): `claude --agent unity --model opus --effort xhigh`.
