# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-27 | Close U3.2.8.b.13, allocate OI-27 and OI-28, rule for build B (Q270, Q271) | `AI_HANDOFF.md`, `docs/plans/`, `docs/OPEN_ISSUES.md`, `docs/handoff-archive/`, `docs/reviews/README.md` (one sentence) |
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

### 2026-12-27 — Claude Code (UX/UI) — Late pad taps no longer restart the race, PlayMode 91 of 92

- **Commits.** Claim `af1fa070` on `809799b1`; `f8e1cd8a` (U3.2.8.b.13); `272bf72c` records; then this release.
- **Completed.** Row 1. The results page ignores touches that begin in its first 0.5 s, also when they are lifted later. The layout is unchanged. [Evidence](docs/plans/pending/unity-u3-evidence.md#u328b13-the-results-ignore-early-touches): 11 new test cases; the old page and two planted faults fail them.
- **Failed test, open: new OI-27.** `ARaceFrameAllocatesNothing(False)` failed in the full PlayMode run (959 bytes, UI Toolkit clearing a closed page) and passed in a run of its own right after (0 bytes, 2 of 2). Probably the known weakness of this test after other tests; that this fix has no part in it is not proven. The owner approved the push with it recorded.
- **For the PM, before U3.2.9.** (1) **OI-27 can stop build B:** the [Q268 A rule](docs/plans/pending/unity-u3-delivery.md#known-unreliable-tests-build-b-only-q268-a) does not name this test. Ask the owner to add it, if it passes alone, or give the Unity role an item. (2) Queue row 1 can be closed. (3) Two fingers on a menu: the first one's press can be lost, with and without this fix ([record](docs/plans/pending/unity-u3-evidence.md#found-on-the-way-two-fingers-on-a-menu)); decide whether it becomes an issue.
- **For session B.** Tap a pad as the race ends: the results must stay, and half a second must not feel slow. The row of OI-26 is deleted when that is confirmed.
- **VoiceOver.** An activation works at once, also in the half second. Not tried on an iPhone.
- **Checks run.** EditMode 211 of 211; PlayMode 91 of 92, run by the owner because Claude Code had stopped its own run for lack of memory; `git diff --check`; pictures before and after in `artifacts/ui-u328b13/` (this PC only). **Not run:** `pnpm`, .NET (Q200 A), iPhone, VoiceOver, iOS export, clean import, browser, duel, legacy.
- **Skills used.** `unity:using-unity` (index), `unity-cli` (test runs), `unity-pipeline`, `create-ui` (neither changed the design).
- **Deployment.** None: only `unity/Assets/**`, `docs/**` and this file.
- **Unresolved.** OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 to OI-27. NET-03.1.6 F1 to F5.
- **Next action.** The PM settles OI-27 and updates the [queue](docs/plans/PROGRESS.md#next-queue), so that U3.2.9 can start: `claude --agent pm`.

### 2026-12-27 — Claude Code (PM) — Twelve fixes closed, one more before iPhone build B

- **Commits.** Claim `25e100b0` on `b2c71a0d`; `12161cf6` records; then this release (all `[skip ci]`).
- **Owner answers** ([decisions](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)), all as recommended. **Q267 A** the results ignore touches for their first 0.5 s (OI-26). **Q268 A** build B may go ahead with one of the two known unreliable tests failed, [under conditions](docs/plans/pending/unity-u3-delivery.md#known-unreliable-tests-build-b-only-q268-a). **Q269 A** three named test files for the two follow-ups. Next free number: Q270.
- **Closed.** Queue rows 1 and 2, U3.2.8.b.1 to .12, on the evidence of their authors in the Editor on Windows. "0 bytes while racing", the safe area and PAR-038 count as met again. U3.4.5.a rechecks them independently.
- **New.** [U3.2.8.b.13](docs/plans/pending/unity-u3-delivery.md#follow-ups-u328b13-and-14) (OI-26, UX/UI, before build B) and [U3.2.8.b.14](docs/plans/pending/unity-u3-delivery.md#follow-ups-u328b13-and-14) (OI-24, Graphics, first commit of the U3.4.1 turn).
- **OI-25.** PM decision: no Windows system trace now. Session B's export is searched for frames over 100 ms; if there is one, a trace becomes an item.
- **Finding.** The web has no waiting time against a late tap on the results either; its press guard refuses only presses that began on a pad or on an earlier screen (read in the code). Whether its Restart button lies under the pads was not checked.
- **Queue.** [Five rows](docs/plans/PROGRESS.md#next-queue). The forecast is unchanged: session B on 28 December, all of U3 on 6 to 7 January.
- **Corrected.** The parity matrix said that the owner had not judged Newport's look (Q260).
- **Proposed, not done.** `docs/reviews/README.md` still says that U3.2.9 waits for the PM to assign the fixes (Reviewer's file). The December archive has one older broken link, `unity/README.md#session-a-build`.
- **Housekeeping.** Seven entries older than the previous planning entry moved to the [December archive](docs/handoff-archive/2026-12.md).
- **Checks run.** Links and anchors in the changed files (one bad, the older one above), `git diff --check`. **Not run:** `pnpm`, Unity, .NET, browser, duel, legacy and device checks (documents only). OI-8, OI-13, OI-15, OI-16, OI-19 and OI-20 were not looked at again.
- **Skills used.** `unity:using-unity` (index only, to name the skills in the Unity rows).
- **Deployment.** None: documents only, `[skip ci]`.
- **Unresolved.** OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 to OI-26. NET-03.1.6 F1 to F5.
- **Next action.** UX/UI takes [row 1](docs/plans/PROGRESS.md#next-queue), U3.2.8.b.13: `claude --agent ux-ui --model opus --effort high`.

### 2026-12-27 — Claude Code (Unity) — Fixes U3.2.8.b.6 to .12: six done, OI-25 back to the PM, PlayMode 80 of 81

- **Commits.** Claim `efbc2243`; `934f0e12` (.8), `7e6908d5` (.9), `8a97dd16` (.10), `14514ca6` (.12), `3b850b98` + `247a7531` (.6), `6975e726` (.7); `16b898f6` records; then this release. .6 and .7 come last because they waited for an owner decision.
- **Completed.** Row 2 except .11. [Evidence](docs/plans/pending/unity-u3-evidence.md#u328b6-to-12-fixes-by-unity), [review response](docs/reviews/2026-12-26-codex-u3-2-8-b.md#fixes-by-unity-2026-12-27).
  - .6: 0 bytes while racing on all threads, ten cold runs, screen reader off and on. .7: the test scene leaves nothing behind. .8: lost, late and extra presses are found. .9: no zoom carried over. .10: 100 ms test limit in setup, with a report. .12: "Try again" works.
- **Not finished: .11.** OI-25 did not appear in ten cold runs, then once in the last full PlayMode run (266.7 ms). The main thread stood still; the cause is not proven.
- **Failed test, open.** `StartAndRestartNeverHoldTheMainThreadOnAnyCircuit`, that same pause. The owner approved the push with it recorded.
- **New: OI-26.** In the Unity app, a tap on Thrust or Hop just after the finish hits "Restart", and the results are gone. Simulated iPhone screens only. Not fixed: the results page is a UX/UI file.
- **Owner decisions in this turn.** Files beyond the row: `UiHost.cs` outside `Rehearse` (.6) and `DiagnosticsRecorder.cs` (.7). `RaceRunner.cs` was allowed under a condition that failed, so it is unchanged.
- **For the PM.** (1) Plan OI-26, best before session B on 28 December. (2) Decide on a system trace for OI-25. (3) Queue rows 1 and 2 can be closed, .11 apart; PAR-038 can be marked in the parity matrix. (4) OI-24 passed in this turn's full EditMode run, but its condition was already met in the turn before.
- **For U3.4.5.a and U3.2.9.** The allocation test proves .6 only in a run of its own; after other tests it can pass on the old app too. Filters are in the evidence.
- **Checks run.** EditMode 211 of 211; PlayMode 80 of 81, twice, with different failures (the first was the allocation test itself, corrected in `247a7531`); .NET 341 passed, 1 skipped; `git diff --check`. **Not run:** `pnpm` (Q200 A), iPhone, VoiceOver, iOS export, clean import, browser, duel, legacy. On GitHub: [.NET on Linux](https://github.com/Albert-Gil/RoadsterRace/actions/runs/52111160112), x64 and arm64, passed on `16b898f6`.
- **Skills used.** `unity:using-unity`, `unity-cli`, `unity-pipeline`.
- **Deployment.** None: only `unity/Assets/**`, `dotnet/**`, `docs/**` and this file.
- **Unresolved.** OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 to OI-26. NET-03.1.6 F1 to F5.
- **Next action.** The PM plans OI-26 and OI-25 and updates the [queue](docs/plans/PROGRESS.md#next-queue): `claude --agent pm`.

### 2026-12-27 — Claude Code (UX/UI) — Screen fixes U3.2.8.b.1 to .5 done, PlayMode 71 of 73

- **Commits.** Claim `bb373908` on `4ef5acaf`; `a18b52a3` (.1), `b4904c9e` (.2), `800e76b9` (.3), `f6e1078e` (.4), `af8e9087` (.5); `17474984` records; then this release.
- **Completed.** Row 1. [Evidence](docs/plans/pending/unity-u3-evidence.md#u328b1-to-5-fixes-of-the-screens), [review response](docs/reviews/2026-12-26-codex-u3-2-8-b.md#fixes-of-the-screens-uxui-2026-12-27). Every fix has a test that fails on the old code or with its planted fault.
  - .1 a rebuilt race page shows where the race is. .2 the race page allocates nothing with the screen reader on; one finish time for eye and ear, pads off. .3 all three pads inside the safe area. .4 the last drawing and circuit are let go. .5 "Try again" on the error page.
  - **"Try again" does nothing until .12.** The full way was tried in a separate copy only. PAR-038 stays open.
- **Failed tests, open.** The owner approved the push with these two PlayMode failures recorded. [Runs before and after](docs/plans/pending/unity-u3-evidence.md#u328b1-to-5-fixes-of-the-screens).
  - `TheCameraFollowsThePlayerAndTwoFingersZoom`: C1, by chance, before these commits too. For .9.
  - `ARaceFrameAllocatesNothing`: 4,800 bytes in both full runs. A garbage collection during a race makes UI Toolkit allocate for every element of closed pages; forced, it does the same before these commits. **Not known:** whether the changed app or the six added tests move the collection into the race. The old commit passed its one full run. For .6.
- **For the PM.** OI-24 happened again (`ABusyRaceAllocatesNothingPerFrame`, 3 of 6 runs on the old commit too), so its condition is met. Queue row 1 can be closed.
- **Findings.** `SendAnnouncement` allocates once at its first call, not for every notice (Editor); the VoiceOver question is still not needed. In a cold run with the reader on, .6 may see that one allocation.
- **Checks run.** PlayMode 71 of 73, twice; EditMode 210 of 211, then 211 of 211; `git diff --check`; pictures before and after in `artifacts/ui-u328b/` (this PC only). **Not run:** `pnpm`, .NET (Q200 A), iPhone, VoiceOver, iOS export, browser, duel, legacy; full PlayMode with the new app and the old tests (stopped, low memory).
- **Skills used.** `unity:using-unity`, `create-ui`, and the `unity-cli` and `unity-pipeline` guides: small edits only, no redesign.
- **Deployment.** None: only `unity/Assets/**`, `docs/**` and this file, which the Pages and iOS workflows ignore.
- **Unresolved.** OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 to OI-25. NET-03.1.6 F1 to F5.
- **Next action.** Unity takes [row 2](docs/plans/PROGRESS.md#next-queue), starting with U3.2.8.b.6: `claude --agent unity --model opus --effort xhigh`.

### 2026-12-27 — Claude Code (PM) — Fixes of review U3.2.8.b allocated, U3 now forecast for 6 to 7 January

- **Commits.** Claim `765fb0e6` on `e6ab6392`; `3ac615dd` records; then this release (all `[skip ci]`).
- **Owner answers** ([decisions](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)). **Q263 A** the pads move to the safe edge (B7). **Q264 A** named files of other roles, for these fixes only. **Q265 A** the logic of U3.3.1 to .3 may start once IPA B is built. **Q266** iPhone session B on 28 December in the evening. Not asked: the VoiceOver trade-off of B3, because it is not needed yet. Next free number: Q267.
- **Allocated.** [U3.2.8.b.1 to .12](docs/plans/pending/unity-u3-delivery.md#review-fixes-u328b1-to-12), all before U3.2.9: UX/UI .1 to .5 (B2, B3 + B9, B7, B5, B10 page), then Unity .6 to .12 (B4, B1, B6, C1, B8, OI-25, B10 way out). The author's table is used with three changes: B4 goes first in the Unity turn, because it may need an owner decision; OI-25 has its own task; the tests of the UX/UI fixes needed Q264 A.
- **Reopened.** "0 bytes while racing" (U3.2.7), the safe area of the race screens and PAR-038 count as met only after these fixes. U3.4.5.a rechecks them independently.
- **Netcode.** F1 to F5 are now [NET-03.1.6.1 to .5](docs/plans/pending/net-03-1-prototype-server.md#review-fixes-net-03161-to-5), still unanswered. F1 blocks NET-03.2, also in the migration plan.
- **Queue.** [Six rows](docs/plans/PROGRESS.md#next-queue). U3.2.8.b and NET-03.1.6 are closed.
- **Dates.** [Forecast](docs/plans/pending/unity-u3-delivery.md#target-dates-and-temporary-routing): session B 28 December, session D by 4 January, all of U3 6 to 7 January. An estimate from the turns of 24 to 26 December; no gate dropped. On 3 January the PM asks whether to extend Q233.
- **Proposed, not done** (not PM files). `docs/reviews/README.md` still says that the PM must assign the fixes of U3.2.8.b; the next review turn can correct it.
- **Housekeeping.** Three entries older than the previous planning entry moved to the [December archive](docs/handoff-archive/2026-12.md).
- **Checks run.** Links and anchors in the changed files, `git diff --check`. **Not run:** `pnpm`, Unity, .NET, browser, duel, legacy and device checks (documents only). No finding was reproduced in this turn; the figures are the review's and the author's.
- **Skills used.** `unity:using-unity` (index only, to name the skills in the Unity rows).
- **Deployment.** None: documents only, `[skip ci]`.
- **Unresolved.** OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 to OI-25. NET-03.1.6 F1 to F5.
- **Next action.** UX/UI takes [row 1](docs/plans/PROGRESS.md#next-queue), starting with U3.2.8.b.1: `claude --agent ux-ui --model opus --effort high`.
