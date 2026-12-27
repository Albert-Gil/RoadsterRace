# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-27 | Close U3.2.8.b.1 to .12, allocate OI-26 and OI-24, rule for build B (Q267 to Q269) | `AI_HANDOFF.md`, `docs/plans/`, `docs/OPEN_ISSUES.md`, `docs/unity/PARITY_MATRIX.md`, `docs/handoff-archive/` |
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

### 2026-12-27 — Claude Code (Unity) — Answers to review U3.2.8.b, ready for the PM

- **Commits.** Claims `6b02f0f3` on `51143ca3` and `4353ba82`; [answers](docs/reviews/2026-12-26-codex-u3-2-8-b.md#response-by-the-author) `43debc9c`; then this release. Documents only, all `[skip ci]`, no deployment.
- **Result.** B1 to B9 accepted, B10 in part. No P0. Each answer has cause, correction, files, role and acceptance; the [task table](docs/reviews/2026-12-26-codex-u3-2-8-b.md#proposed-tasks-for-the-pm) has the order. Nothing is fixed yet.
- **Further than the review.** B7: the pad "tap when ready" leaves the safe area too. B4: some text work of the race display runs on Unity's worker threads and was filed under "Editor", so **"0 bytes" is not proven**; the [evidence](docs/plans/pending/unity-u3-evidence.md#u327-solo-race-connected) is corrected.
  New **C1** (P2): if the last rival finishes within 0.7 s after the player, the next race begins with the camera zoomed in. The existing camera test can fail by chance until this is fixed.
- **Disagreement.** B10 needs no owner decision to be built: PAR-038 already asks for "Try again". Only postponing it does.
- **For the owner, through the PM.** B7 moves the pads 8 points further in than in the approved picture, on notched iPhones held sideways. A question about VoiceOver notices follows only if B3 cannot reach 0 bytes.
- **Not explained.** The stalls of 190 to 311 ms, now OI-25. They did not come back.
- **Checks run,** in a separate copy with Unity 6000.3.30f1 on Windows: probes for nine findings and C1 (B8 confirmed from the reviewer's run), and PlayMode with the corrections for B1, B2, B5, B7 and C1: 65 of 67 first, which led to the ready pad and C1, then 67 of 67. Links and `git diff --check`.
- **Not run.** `pnpm`, .NET, EditMode, browser, duel, legacy (documents only); iOS export, iPhone, VoiceOver. No correction tried for B3, B4, B8 and B9.
- **Skills used.** `unity:using-unity`, `unity-cli`, `unity-pipeline`.
- **Unresolved.** OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 to OI-25. The five NET-03.1.6 findings. Row 4 still reads "Next" (PM).
- **Next action.** PM turn: give the accepted findings and C1 their IDs and order under Q218 A, UX/UI first, then Unity, before U3.2.9: `claude --agent pm`.

### 2026-12-26 — Codex (Reviewer) — U3.2.8.b · Hold IPA B for answers

- Claim `e50873b6` on `f5f1ee78`, [review and index](docs/reviews/2026-12-26-codex-u3-2-8-b.md) `c6a55bfe`, then this release. Documentation only, all `[skip ci]`. No deployment.
- Earlier F1–F4 closed. No P0. Seven P1s on test-scene exits, HUD rebuild, accessibility allocations, Profiler coverage, retained drawing, input replay and safe area. Three P2s. A 258.6 ms setup frame passed under deliberate delay. The earlier spontaneous 190–311 ms stalls remain unexplained.
- Windows Unity 6000.3.30f1 with graphics. Stall and allocation alone passed, sound 6/6, PlayMode 67/67, EditMode 211/211. Camera/save .NET 28/28, direct replays, Node 30/30, Newport D3D11 bake, scratch fault probes (removed), links and diff checks. Confirmed Linux, browser and duel jobs on `53cd7bc0`. No local pnpm, browser, duel, legacy, full .NET, export, IPA or device run.
- Skills used for batch tests, fault isolation, layout and tier checks included Unity index, CLI, pipeline, Workbench bug investigation, create-ui, craft-game-floors and light-scene. Used the Reviewer procedure in place of unavailable Claude code-review.
- Open OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22–24 and NET-03.1.6 responses carried. Q216 A, Q218 A and Q262 A stand. B10 asks about error recovery. Owner look and MSAA choices remain for session B (Q242, Q243). No new Q ID assigned.
- **Next action.** Claude Code (Opus 5.6 XHigh, Q228/Q233) answers B1–B10 in the [author response](docs/reviews/2026-12-26-codex-u3-2-8-b.md#response-by-the-author) for PM allocation under Q218 A.

### 2026-12-26 — Claude Code (Unity) — Solo Race is connected: camera, paint, saves, sound, app icon

- **Commits.** Claim `1acff826` on `42887ae7`; `d442840f` standings and turned view; `53cd7bc0` integration; `f040c039` records; then this release (claim, records and release `[skip ci]`).
- **Completed.** Row 3, U3.2.7, on Newport Island. All four gates are met in the Editor; [evidence](docs/plans/pending/unity-u3-evidence.md#u327-solo-race-connected) · [how it works](unity/README.md#how-solo-race-is-connected-u327).
  - Full path in Easy, Normal and Hard with Restart, Draw new lines and Home; same final hash as the same race without screens.
  - 0 bytes in 3,635 whole race frames (Unity Profiler). The diagnostics recorder and the Editor's own threads are not counted and are named.
  - Standings are made with the race on the worker thread; on Yosemite no frame over 8.8 ms meanwhile.
- **The failing stall test passes,** alone five times and in the full suite, with its limit unchanged. It now goes through race setup like a player. The 19 to 24 ms stalls were first-time work (compiling C#, fonts, pictures); a warm-up behind race setup now does it once per app start. So that cost has moved, not gone: its longest frame, 31 to 57 ms behind the menu, is reported by the test but has no limit.
- **Not explained:** the stalls of 190 to 311 ms. They did not come back in 17 runs of the old code nor in the new ones, so there is no proven cause and no proven fix. The test now reports the main thread's real work if one returns.
- **Checks run.** PlayMode 67 of 67, then the ten Solo Race tests again after making them stricter; EditMode 211 of 211; `dotnet test` 340 passed, 1 skipped; tools 72 of 72; `pnpm typecheck` and `build` passed; `pnpm test` 1,950 passed, 19 skipped. Console 0 errors. On GitHub, for `53cd7bc0`: [.NET on Linux x64 and arm64](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51967403683) passed (all 80 recorded races match, 194,615 tick hashes) and the iOS test build of the web app passed.
- **Not run.** iPhone, VoiceOver, iOS export, clean import, browser, duel and legacy checks. No iOS build has linked the Reduce Motion call yet (U3.2.9).
- **Files of other roles** (Q262 A, this turn only): four in `Runtime/UI/` and `VehicleView.cs`. `RacePage` now changes texts and drawings instead of styles; pictures look the same.
- **For the review.** `UiHost` (warm-up, release on Home, zoom), `RacePage` (no style changes while racing), the changed stall test. A Restart waits 0.3 to 0.4 s for new standings on Yosemite, off the main thread; keeping them needs a change in the closed `Core/Rules`.
- **Skills used.** `unity:using-unity`, `unity-cli`, `unity-pipeline`; `project-auditor-fixes` was read, but no audit was run: the package `com.unity.project-auditor` is not in the project, and adding it needs the owner.
- **Deployment.** `unity/ProjectSettings` and `unity/Tools` changed, so the push redeploys GitHub Pages with the same web code and starts the iOS test build of the web app. Not Render.
- **Unresolved.** OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 to OI-24. The five NET-03.1.6 findings. Row 5 still shows as open although its review is filed (PM).
- **Next action.** Codex reviews graphics, screens and integration: [row 4](docs/plans/PROGRESS.md#next-queue), U3.2.8.b.

### 2026-12-26 — Claude Code (UX/UI) — Solo Race can be played from Home to the results in Unity

- **Commits.** Claim `69015133` on `9e3e2b4b`; `f5c12234` session A records; `ab553728` U3.2.5; `3286b263` U3.2.6; records; then this release (claim, records and release `[skip ci]`).
- **Completed.** Row 1 (session A: ADR-0013 accepted, Q261) and row 2. Home, Solo setup, garage, Settings, touch test, error screen; stage screen, drawing, preview, race with pads, pause and results, after the approved UX-14 layouts. [Evidence](docs/plans/pending/unity-u3-evidence.md#u325-and-u326-the-screens-of-solo-race) · [how it is built](unity/README.md#app-screens-u325-u326).
- **Checks run.** EditMode 206 of 206. PlayMode 55 of 56 in the full run, then the seven race tests again after a last drawing fix. A race played through the screens ends with the same hash as without them; 0 allocations per update of the race page; every screen on six iPhone sizes, both ways up, at normal and largest text. Pictures beside the mockups: `artifacts/ui-u32/` (this PC only). Console 0 errors.
- **One test fails:** `StartAndRestartNeverHoldTheMainThreadOnAnyCircuit`, in every run, with and without the screens. One of its stalls comes from the screens: 19 to 22 ms when the race page opens for the first time. The others, up to 311 ms, have no known cause. [Figures](docs/plans/pending/unity-u3-evidence.md#u325-and-u326-the-screens-of-solo-race); handed to U3.2.7.
- **Not run.** iPhone, VoiceOver, iOS export, clean import, browser, duel and legacy checks. `pnpm` and `dotnet test` skipped (Q200 A: only `unity/Assets/**` and documents).
- **Not finished, for U3.2.7** ([list](docs/plans/pending/unity-u3-delivery.md#carried-into-u327)): standings ready while loading (now prepared beside the countdown), follow camera and pinch (the settings exist but change nothing), the chosen paint on the 3D car, saves folder, game sound, app icon, first iOS link of the Reduce Motion call.
- **Files outside the list.** `DiagnosticsRecorderTests.cs`: four lines that close the app of the test before, whose frames it counted. That was the unknown cause of its occasional failure.
- **Skills used.** `unity:using-unity`, `unity-cli`, `unity-pipeline`, `craft-game-floors`; `create-ui` is written for Unity 6000.7, so only its checks were used and the pages follow ADR-0013's way.
- **Deployment.** None: only `unity/` and documents changed, so the push neither redeploys GitHub Pages nor Render.
- **Review.** None by this turn; Codex reviews the screens in U3.2.8.b, after U3.2.7.
- **Unresolved.** OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 to OI-24. The five NET-03.1.6 findings. Row 5 still shows as open although its review is filed (PM).
- **Next action.** [Row 3](docs/plans/PROGRESS.md#next-queue), U3.2.7: `claude --agent unity --model opus --effort xhigh`.

### 2026-12-25 — Claude Code (Developer) — Dev server loads quickly again, held-thrust test fixed

- **Commits.** Claim `41c3130a` on `1509a06d`; `fe5fa6b3` OI-12.1; `e826d4e3` OI-14.2; `1fec4485` records; then this release (claim and release `[skip ci]`).
- **Completed.** Row 6. **OI-12 and OI-14 are closed**; figures in the [closed log](docs/plans/CLOSED_ITEMS.md#closed-items-log-since-2026-12-10).
  - **OI-12.1:** the dev server no longer watches `unity/` and `artifacts/`. First page load on a new server: 246 s before, 51 s and 18 s after (limit 180 s). An edit in `src/` still refreshes the page. All 492 built files are identical, site and iOS bundle.
  - **OI-14.2:** the held-thrust test uses `REAL_SPEED`. It passes twice with software rendering and once with `d3d11`; the whole file went from 9 of 10 to 10 of 10.
- **Findings.** The "before" time is lower than the 799 s of 2026-12-22, probably because `unity/` shrank from about 601,000 to 69,000 files (assumed). Most of the remaining first load is Vite's dependency scan (server log). The ignore pattern also covers `docs/unity/`, and would cover any future folder named `unity` or `artifacts` inside `src/`.
- **Queue.** Row 6 removed and the four mentions of it corrected. Row 5 still shows as open although its [review](docs/reviews/2026-12-25-codex-net-03-1-6.md) is filed: for the PM.
- **Checks run.** `pnpm typecheck`, `pnpm test` (1,950 passed, 19 skipped), `pnpm build`, the runs above, `git diff --check`. **Not run:** `test:legacy`, local duel suites and the other browser specs locally (no game code changed).
- **Deployment.** GitHub Pages redeployed with the same game: [run 51837092597](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51837092597) passed, with `deploy` and `public-smoke`. The unsigned iOS test build passed too ([run 51837092492](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51837092492)). No `server/` change for Render.
- **Skills used.** `run` (starting and driving the app); the repo's own Playwright did the driving. `test-runner` ran the final checks.
- **Unresolved.** Owner: session A (row 1), optional OI-14.1.1. Netcode: the five findings of NET-03.1.6, F1 (P1) before NET-03.2. OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 to OI-24.
- **Next action.** If session A is still pending, [row 7](docs/plans/PROGRESS.md#next-queue): `claude --agent unity --model opus --effort xhigh`. If it is done, row 2: `claude --agent ux-ui --model opus --effort xhigh`.

### 2026-12-25 — Codex (Reviewer) — NET-03.1.6 prototype race server

- **Commits.** Claim `2bb0b1e3` on `17076ee5`, index added to claim `4bb156ef`, [review](docs/reviews/2026-12-25-codex-net-03-1-6.md) `8c1f3a65`, then this release. Documentation only, all `[skip ci]`. No deployment.
- **Findings.** F1 P1 reproduced on sockets. A superseded same-seat rejoin got no close or reply after 3.5 s. F2–F5 P2 cover missed bot messages, 18 unconfirmed PC reconnect states, time-limit results and resumed measurements. Netcode responses pending, F1 required before NET-03.2 relies on the server. No fixes in this turn. F8 isolation stands. Early standings matched 92/92 comparisons.
- **Checks.** Release build with warnings as errors, .NET 336 passed, opt-in measurement skipped. Local x64 80/80 races and negative control, existing Linux x64 and arm64 jobs verified. F# Interactive probes, Node raw results, pnpm typecheck, test (1,950 passed, 19 skipped), build and legacy (30/30 against `d4855bad`), links and diff checks passed. Sandboxed typecheck missed Node types and Babylon exports, approved host rerun passed. Long bot and load runs read, not rerun. No browser, web duel, Unity, device or hosting checks.
- **Tools.** Read and applied advertised `plugin-management` for directory search and `build-multiplayer-game` for authority, rejoin and traffic, with stack, gameplay, lifecycle and performance references. Custom .NET server only. Catalog, connector and MCP discovery found no callable `code-review`, `security-review` or C# LSP. Used manual scoped diff and protocol checks, compiler and tests. Invoked GitHub file and workflow tools, git and gh. No delegates.
- **Open.** U3.1.6 owner session A pending. Q257 field checks remain for NET-03.4. OI-8, OI-12 through OI-16, OI-19, OI-20 and OI-22 through OI-24 unchanged.
- **Next.** While session A is pending, [row 6](docs/plans/PROGRESS.md#next-queue) OI-12.1 then OI-14.2 in one Developer turn, Claude Code Sonnet High. Stop if OI-12.1 misses its gate.

### 2026-12-25 — Claude Code (PM) — Server measurements and review fixes closed, next reviews queued

- **Commits.** Claim `2ab2ae34` on `def38547`; `a7df6467` records; then this release (all `[skip ci]`).
- **Owner answers.** Approved as recommended. **Q257 A** limits for the start and a rejoin: 400,000 bytes. **Q258 A** the logic of U3.3.1 to .3 may start before sessions A and B if session A is late. **Q259 A** two review files outside the PM role. **Q260** Newport's look (U3.2.4.4) is accepted for now; he may ask for redesigned circuits later. [Decisions](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14).
- **Closed.** U3.2.8.a.1 to .4, U3.2.4.4, NET-03.1.5, audit findings F6 and F8. The owner accepted two deviations: one six-car Newport race where two cars are briefly off screen, and slow-reader and reconnect tests with four rooms only.
- **Queue.** [Seven rows](docs/plans/PROGRESS.md#next-queue). New: U3.2.8.b (row 4), [NET-03.1.6](docs/plans/pending/net-03-1-prototype-server.md#scope-of-the-review-net-0316) (row 5), U3.3.1 to .3 under a condition (row 7).
- **Finding.** The 53 ms of the final standings are very likely the creation of `RaceStandings` (read in the code, not timed separately). The app would meet the same cost, so it is in rows 2 and 3 and [Carried into U3.2.7](docs/plans/pending/unity-u3-delivery.md#carried-into-u327).
- **Issues.** New: OI-24, deferred (a memory test of the car effects failed once).
- **Proposed, not done.** `docs/unity/PARITY_MATRIX.md` still says that the owner has not judged Newport's look; not in this turn's files. The next Unity or PM turn can correct it.
- **Dates.** Unchanged: screens 27 December, all of U3 2–3 January. This needs session A by the 26th.
- **Housekeeping.** Three entries older than the previous planning entry moved to the [December archive](docs/handoff-archive/2026-12.md).
- **Checks run.** Every internal link and anchor in the changed files, `git diff --check`, the SHA-256 and `result: PASS` of the session A app. **Not run:** `pnpm`, Unity, .NET, browser, duel and device checks (documentation only).
- **Skills used.** `unity:using-unity` (index only, to name the skills in the Unity rows).
- **Deployment.** None: documentation only, `[skip ci]`.
- **Unresolved.** Owner: session A (row 1). OI-8, OI-12 to OI-16, OI-19, OI-20, OI-22 to OI-24.
- **Next action.** Codex reviews NET-03.1.6 ([row 5](docs/plans/PROGRESS.md#next-queue)). The owner's [session A](unity/README.md#owner-iphone-session-a-u316) can be done at the same time; once it is done, row 2 goes next: `claude --agent ux-ui --model opus --effort xhigh`.
