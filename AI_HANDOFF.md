# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-28 | Reconcile two Unity turns, owner approvals from Q275, queue to IPA C | `AI_HANDOFF.md`, `docs/plans/**`, `docs/OPEN_ISSUES.md`, `docs/handoff-archive/2026-12.md` |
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

### 2026-12-27 — Claude Code (Unity) — Build B not built: the memory test is fixed first, session B on the 28th

- **Commits.** Claim `27cdb2cb` on `5817f193`; `00d25319` (test scene), `f2f8ad6e` (MSAA switch), `0f0d53f5` records; then this release (all `[skip ci]`).
- **Not finished: row 1, U3.2.9.** No IPA B and no hosted run. The export stopped because `ARaceFrameAllocatesNothing(False)` failed in its full PlayMode run (455 bytes, the source Q270 A allows, 0 bytes alone). `export_ios.py` accepts no failed test at all.
- **Owner decision, for the PM to record (next free number: Q273).** Asked how to continue, the owner chose "Fix the test first, session B on the 28th": U3.2.8.b.15 comes before build B. Declined: an exception for this test in the script; more tries unchanged.
- **Done.** The switch: Settings › Test scene › Stats › **MSAA**, Medium only, also in real races, named in the export. [Evidence](docs/plans/pending/unity-u3-evidence.md#u329-preparation-of-iphone-build-b-not-built). The [steps for session B](unity/README.md#owner-iphone-session-b-u3210) are written; the build turn adds download and hash.
- **Defect found and fixed.** The test scene showed only its buttons since U3.2.5, because the last menu's ground covered the circuit. For UX/UI: the origin is `UiHost.Lay` (background not cleared without a page).
- **Checks on `f2f8ad6e`.** Both allocation cases alone: **0 bytes**. 80 of 80 races, 0 divergences. .NET 359 passed, 1 skipped. Hybrid tools 49 of 49. Bake check passed on the second try (page-load timeout first). `git diff --check` clean.
- **Failed.** EditMode 210 of 211 (OI-24, passed alone), then 211 of 211 on the owner's clean import. PlayMode 93 of 94 twice (OI-27: 935 and 455 bytes).
- **Not run.** Hosted build, iPhone, VoiceOver, iOS link of the Reduce Motion call, browser, duel, legacy; `pnpm` (Q200 A).
- **For the PM.** (1) Move .15 out of row 3 to the front; U3.2.9 follows, then session B. (2) U3.3.1 to .3 stay blocked: Q265 A needs IPA B. (3) **OI-24 can stop the next export in the same way** (1 of 2 full EditMode runs here), and its fix .14 is planned only after session B.
- **For the next build.** Claude Code stopped its own export for lack of memory; plan it in the owner's window. New Unity commits need all gates and both cases alone again.
- **Skills used.** `unity:using-unity` (index), `unity-cli`, `unity-pipeline` (live Editor and pictures).
- **Deployment.** None: `[skip ci]`, no web or server file.
- **Unresolved.** OI-24 to OI-28 (OI-26 waits for session B); OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 and OI-23 not looked at.
- **Next action.** PM records the decision and puts U3.2.8.b.15 first: `claude --agent pm`. Then Unity: `claude --agent unity --model opus --effort xhigh`.

### 2026-12-27 — Claude Code (PM) — iPhone session B moves to today, Codex recheck queued

- **Commits.** Claim `a56847d3` on `e5f4abf6`; `39616ae5` records; then this release (all `[skip ci]`).
- **Owner decision.** [Q272](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14): session B today, 27 December, instead of the 28th. Next free number: Q273.
- **For U3.2.9, now.** Gates unchanged; no check is dropped to make today. Close other programs before the full test runs, run both cases of `ARaceFrameAllocatesNothing` alone on the build commit (0 bytes), then build IPA B and give the owner the steps for session B. If a gate is not met tonight, say so early: the session then moves to the 28th.
- **New.** Row 5, [NET-03.1.7](docs/plans/pending/net-03-1-prototype-server.md#recheck-net-0317): Codex rechecks the five server fixes, F1 first, before NET-03.2 starts. Never ahead of a U3 row that can start.
- **Forecast.** All of U3 on 6 to 7 January, unchanged: one day gained is not proven until session B is accepted.
- **Checks run.** Links and anchors in the changed files, `git diff --check`. **Not run:** everything else (documents only).
- **Deployment.** None: documents only, `[skip ci]`.
- **Unresolved.** OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 to OI-28 (not looked at again).
- **Next action.** Unity takes [row 1](docs/plans/PROGRESS.md#next-queue), U3.2.9, today: `claude --agent unity --model opus --effort high`.
