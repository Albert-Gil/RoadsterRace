# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-27 | Allocate the fixes of review U3.2.8.b (B1 to B10, C1), clean up the queue, U3 dates to 4 January | `AI_HANDOFF.md`, `docs/plans/`, `docs/OPEN_ISSUES.md`, `docs/handoff-archive/` |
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

### 2026-12-25 — Claude Code (Netcode) — The prototype race server is measured

- **Commits.** Claim `8a42db3a` on `672dfc23`; `35ca9667` the measurement; `5aa3a0ad` six-lap files without finish times; `a1aac4b9` a stopped run can go on; `438aa018` the standings timed, table script; `876fdf89` results; then this release (the claim and the last two `[skip ci]`).
- **Completed.** Row 5, NET-03.1.5: [report](docs/benchmarks/2026-12-25-net-03-1-5-load.md), [evidence against the gate](docs/plans/pending/net-03-1-prototype-server.md#net-0315-evidence-2026-12-25). 253 races in real time on the PC and on GitHub's Linux x64, all finished, 0 problems.
  - **Racing traffic:** at most 1,086 B/s to one player (six cars, six laps), limit 2,000.
  - **Start and rejoin:** at most 211 and 213 KB.
  - **Load:** rooms without a problem player stay equal to their recordings beside a slow reader and a joint reconnect.
- **Deviation.** The slow-reader and reconnect scenarios ran with four rooms only; the row says one to four.
- **Findings, not changed** (`Core`, `Room` and `Server` were closed):
  - `RaceStandings` takes 53 ms on Capitan Yosemite, once, when the result is sent. Verified alone; that it is the longest tick (126 ms on Linux) is inferred. Driving is not affected.
  - A slow reader finished 42 s behind without reaching the limit on unsent bytes. For NET-03.2.
  - Whether one server's memory grows over many races is not shown. For NET-03.4.
  - On Linux two Newport rooms had one late press each. Bots and server agreed.
- **Owner question, the next free number is Q257** (needed before NET-03.4): the [limits for the start and a rejoin](docs/benchmarks/2026-12-25-net-03-1-5-load.md#proposed-limits-for-start-and-rejoin). A, recommended: 400,000 bytes, the start before the countdown ends, racing again within 3 s. B: 250,000 bytes, the same times.
- **Proposed, not done (PM).** Close row 5, F6 and F8 in the queue, and row 2, which is still shown as open; queue the review NET-03.1.6; record the question above; decide whether the standings become an open issue. `dotnet/README.md` could mention `NET_LOAD` (not in this turn's files).
- **Disk cleanup on the PC, asked for by the owner (for the Unity role).** In `unity/Builds/hybrid-*`, ignored by git: 30 import caches (`unity/Library`) and 22 unpacked `xcode` folders deleted, about 78 GB. Each `xcode` folder was first compared with its `export.zip`; only the Burst debug files are lost.
  Kept: every log, test result, `source.zip` and `export.zip`; the unpacked `dt5j03u5` (newest) and `5ixlv5v6`, `5p39ccwo`, `7npwypw0`, `n91owyk1` (no `export.zip`); the working project's cache; the session A app, whose SHA-256 still matches.
- **Checks run.** .NET on Windows: Core 95, Game 63, Room 178 passed, 1 skipped (the measurement itself). Linux x64 and arm64 with all 80 recorded races on `438aa018` ([run 51816489552](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51816489552)); the Linux measurement ([run 51804824973](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51804824973)). 100 Newport races against the separate server before the first push. Links and anchors of the changed documents, `git diff --check`.
- **Not run.** `pnpm` checks and duel suites (Q208 A: no web or `server/` file changed). Render, a real network, iPhone, hand-drawn lines.
- **Skills used.** `build-multiplayer-game`, as reference only: this server does not use Unity's netcode packages.
- **Deployment.** `35ca9667` changed a workflow file, so it rebuilt GitHub Pages and the iOS test app with an unchanged game; both passed. The later pushes started only the Linux .NET tests or nothing. Render was not touched.
- **Review requests.** NET-03.1.6 (Codex) covers NET-03.1.1 to .5, once the PM has queued it.
- **Unresolved.** Owner: session A (row 1), the look of Newport (U3.2.4.4), the limits above. OI-8, OI-12 to OI-16, OI-19, OI-20, OI-22, OI-23.
- **Next action.** The owner's [session A](unity/README.md#owner-iphone-session-a-u316) (row 1); row 3 waits for it. Meanwhile the PM can take the proposals above: `claude --agent pm`.

### 2026-12-25 — Claude Code (Unity) — The four findings of the early review are fixed

- **Commits.** Claim `ea0a680e` on `1804834f`; `5b513df0` U3.2.8.a.1; `588aa410` .2; `9029e17d` .3; `9c1e159c` .4; `15b59222` records; then this release (both `[skip ci]`).
- **Completed.** Row 2. All four findings reproduced first and accepted, two of them adapted ([answers](docs/reviews/2026-12-24-codex-u3-2-8-a.md#response-by-the-author), [evidence](docs/plans/pending/unity-u3-evidence.md#u328a1-to-4-fixes-from-the-early-review)).
  - **Shared race camera:** every racing car stays between the controls in all 70 recorded races with two or more cars. Before, 26 of them lost a car. One exception, listed by race and tick: a six-car race on Newport, where two cars are up to 5 points beyond the screen edge for at most 10 ticks. One phone cannot have that race.
  - **Saves:** a half-written file is never read, and the last good save survives an interruption at any step.
  - **Sound tests:** one listener, 0 warnings instead of 965.
- **Not in the app yet.** No screen uses these parts, so nothing looks different. The session A app is unaffected.
- **To judge on the iPhone (session C):** when a car is put back on the track, the shared view may jump and zoom out in that one frame. That is intended: without it the car is out of sight.
- **Findings.** `CarLookTests.ABusyRaceAllocatesNothingPerFrame` (Graphics) failed once in three full EditMode runs, while the .NET tests also ran on the PC. Cause not proven, and no connection to these fixes found.
- **Wrong comment in a test.** Above `TheCorrectionIsNoLargerThanNeeded` in `SharedCameraTests.cs` it says that the recorded races need no wider view. They do, in 72 frames. The test itself is right; correct the comment in the next Unity turn that opens the file.
- **Proposed, not done (PM).** Close row 2 in the queue and the plan; correct "Unity response pending" in `docs/reviews/README.md`; decide whether the single test failure becomes an open issue.
- **Checks run.** Unity: EditMode 206 of 206 twice (205 in the first run, see above), PlayMode 55 of 55, sound tests alone 6 of 6. .NET: 334 tests on Windows x64; the same on Linux x64 and arm64, with all 80 recorded races unchanged ([run 51682331565](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51682331565)). `git diff --check`.
- **Not run.** iPhone, clean import, iOS export. `pnpm` checks (Q200 A) and browser, duel or legacy suites: no web file changed.
- **Skills used.** `unity:using-unity`, `unity-cli`, `unity-pipeline`: the batch test commands. No Editor was open, so nothing was driven live.
- **Deployment.** None. The push started only the Linux .NET tests, not Pages, Render or an IPA.
- **Review requests.** U3.2.8.b rechecks the four fixes.
- **Unresolved.** Owner: session A (row 1) and the look of Newport (U3.2.4.4). F6 and the heavy-room part of F8 (row 5); OI-8, OI-12 to OI-16, OI-19, OI-20, OI-22, OI-23.
- **Next action.** The owner's [session A](unity/README.md#owner-iphone-session-a-u316) (row 1). Done: UX/UI takes [row 3](docs/plans/PROGRESS.md#next-queue), `claude --agent ux-ui --model opus --effort xhigh`. Still pending: Netcode takes row 5, `claude --agent netcode --model opus --effort xhigh`.

### 2026-12-24 — Claude Code (PM) — Early review's fixes queued before the screens, stage screen approved

- **Commits.** Claim `c5948e9` on `8650def`; `b450193` records; then this release (all `[skip ci]`).
- **Owner answers.** "approved, recommended" for the whole proposal. **Q253** the stage screen is approved, and Solo Race goes on by itself after 3 seconds. **Q254 A** the review fixes run now, also while session A is pending. **Q255 A** the web camera is not fixed (OI-23). **Q256 A** three files outside the PM role. [Decisions](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14).
- **Queue.** [Six rows](docs/plans/PROGRESS.md#next-queue). U3.2.8.a is closed. New row 2: [U3.2.8.a.1 to .4](docs/plans/pending/unity-u3-delivery.md#review-fixes-u328a1-to-4), one Unity turn. The order of the rest is unchanged; if session A is still pending after row 2, NET-03.1.5 goes next.
- **Plan.** U3.2.8.b rechecks those fixes. U3.2.9 keeps only the Unity findings of U3.2.8.b, and builds the switch for Medium with and without 4× MSAA; session B compares them. The saved-tournament card on Home belongs to U3.3.4. UX-14.7 is looked at again after session C.
- **Outside the PM's files, with the owner's permission (Q256 A).** `AGENTS.md` (exception for the stage screen, Unity only), `docs/PROGRESSION.md` (locked paints in the garage), `docs/unity/PARITY_MATRIX.md` (progress at Newport). Also the Graphics text for ADR-0012. All PM proposals of the two entries below are done.
- **Dates.** Unchanged: screens 27 December, all of U3 2–3 January. This needs session A by the 26th.
- **Findings.** The web game uses the same shared camera formulas as the Unity port, so it probably has the same fault. Read in the code, not reproduced. The review's four findings were not reproduced in this turn either; row 2 does that first.
- **Issues.** New: OI-23, deferred. No other change. The Pages and web test IPA runs of `3c11f9b` both passed.
- **Housekeeping.** No entries moved: those before the previous planning entry are already in the archive.
- **Checks run.** Every internal link and anchor in the changed files, `git diff --check`, the SHA-256 and `result: PASS` of the session A app. **Not run:** `pnpm`, Unity, browser, duel and device checks (documentation only).
- **Skills used.** `unity:using-unity` (index only, to name the skills in row 2).
- **Deployment.** None: documentation only, `[skip ci]`.
- **Unresolved.** Owner: session A (row 1) and the look of Newport (U3.2.4.4). F6 and the heavy-room part of F8 (row 5); OI-8, OI-12 to OI-16, OI-19, OI-20, OI-22, OI-23.
- **Next action.** Unity takes [row 2](docs/plans/PROGRESS.md#next-queue): `claude --agent unity --model opus --effort high`. The owner's [session A](unity/README.md#owner-iphone-session-a-u316) can be done at any time meanwhile.
