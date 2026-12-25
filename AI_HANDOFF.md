# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-25 | Queue refresh after NET-03.1.5 and U3.2.8.a.1 to .4 (Q257 to Q260) | `docs/plans/**`, `docs/OPEN_ISSUES.md`, `docs/handoff-archive/2026-12.md`, `docs/reviews/README.md`, `docs/reviews/2026-12-22-codex-audit-01-1.md` |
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

### 2026-12-24 — Codex (Reviewer) — U3.2.8.a early independent review

- Claim `39240d37` on `4b4382e7`, [review](docs/reviews/2026-12-24-codex-u3-2-8-a.md) `d5cc1031`, then this release. Documentation only, `[skip ci]`. No deployment.
- Q241 A covers the twelve listed commits. **Changes requested.** Two P1s concern shared framing on Newport and smoothing during recovery on Grand Canyon and Tahoe. Two P2s concern interrupted zoom saves and duplicate listeners in tests. No P0. Unity responses pending, P1 answers due before U3.2.9.
- Passed .NET Release tests, 80-race replay and negative control, two vector comparisons, Unity EditMode 200/200 and PlayMode 55/55, pnpm typecheck, test (1,950 passed, 19 skipped), build and diff checks. No browser, duel or legacy suites under U3 gates. No fresh import, export, IPA or device run.
- [Tools and limits](docs/reviews/2026-12-24-codex-u3-2-8-a.md#tools) include plugin discovery, GitHub Actions, Unity, camera and audio skills, batch CLI after `STATUS_NO_INSTANCES`, and F# probes. No delegates.
- Owner session A (U3.1.6) and Q253 remain open. U3.2.8.b follows U3.2.7. OI-22 remains separate.
- **Next action.** Claude Code PM, Opus 5.6 High, record U3.2.8.a and assign the Unity follow-up under [Q218 A](docs/plans/pending/unity-u3-delivery.md#review-fixes-f7-q218-a).

### 2026-12-24 — Claude Code (UX/UI) — "Start" in race setup, and a proposed screen with the stages of a race

- **Commits.** Claim `80b0af3` on `7adbd6c`; `dab4983`, `92f3726` UX-14.8; then this release (all `[skip ci]`).
- **Owner answer.** **Q252**: he likes the approved layouts with the garage as they are; "Draw racing line" and "Plan your lines" become "Start"; a transition screen must say very explicitly which stages a race has. [Decisions](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14).
- **Completed.** The button, and a [proposal for the stage screen](docs/plans/pending/game-mode-consolidation.md#ux-148-the-stages-of-a-race), as a mockup only (tab "Race start" of the [private page](https://claude.ai/artifact/7KVbGSBQSfEaZLf1e4agN8)).
- **Open: Q253.** Does the owner approve the stage screen, and does Solo Race go on by itself after 3 seconds (recommended) or wait for a tap? **Do not build that screen before his answer;** the rest of row 3 does not depend on it.
- **Proposed, not done (PM).** In `AGENTS.md`, after "Explanatory copy and the practice line belong only to the Tutorial": "Exception for Unity (Q252): the stage screen after Start names the stages of the race with one short line each." The three proposals of the entry below stay open.
- **Checks run** (this PC's Chrome only). 852 combinations of screen, iPhone, direction and text size; taps from seven kinds of race; the same on a copy laid out like the private page.
- **Not run.** iPhone, VoiceOver, Unity; the private page itself was not opened. `pnpm`, browser and duel suites: no code changed.
- **Skills used.** `game-ui-design`, `game-hud`, `craft-game-floors`, `create-ui` (loaded earlier in the session).
- **Deployment.** None: documentation only, `[skip ci]`.
- **Unresolved.** As in the entry below.
- **Next action.** The owner's answer to Q253 and his [iPhone session A](unity/README.md#owner-iphone-session-a-u316) (row 1); then row 3: `claude --agent ux-ui --model opus --effort xhigh`.

### 2026-12-24 — Claude Code (UX/UI) — Layouts for Home, race setup with a garage, and results approved

- **Commits.** Claim `74ed835` on `092d81c`; `c2227a7` Home and style; `d1bde00` logo and icon; `5b3c361` setup; `578d767` results; `6219861`, `b4ab7ac`, `b508f87`, `bdc20dc` UX-14.5; `cdbeab7`, `f3609df`, `3f90f02` UX-14.6; `d5de18b`, `54c364aa` garage and records; then this release (all `[skip ci]`).
- **Completed.** The former row 2. [Spec](docs/plans/pending/game-mode-consolidation.md#ux-14--screen-redesigns-owner-2026-12-12); mockups in `docs/plans/pending/ux-14-layouts/index.html` ([private page of the owner](https://claude.ai/artifact/7KVbGSBQSfEaZLf1e4agN8)). Layouts only: nothing is built in Unity.
- **Owner answers.** Q245 to Q248 approve Home, icon, race setup and results. Q249 and Q250 asked for two other designs of the whole app; **Q251** keeps the approved one and takes only the garage of the combined one. [Decisions](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14).
- **For row 3.** Build from `ux-14-layouts/`, **not** from its folders `redesign/` and `blend/`. U3.2.5 needs Home, Solo setup, the first garage and typing a name; it also adds the Bold Italic font, larger circuit pictures, the car pictures, the logo and the app icon, with their `ASSET_RIGHTS.md` entries.
- **Rule that changes in Unity.** The garage shows locked paints with a lock; until now they were visible only in the Collection.
- **Proposed, not done (PM).** (1) Say so in `docs/PROGRESSION.md`, "locked previews are in Collection". (2) Decide whether the saved-tournament card on Home belongs to U3.3.4 or U3.5.2; the plan names both. (3) Decide when [UX-14.7](docs/plans/pending/game-mode-consolidation.md#ux-147-home-once-the-tutorial-starts-by-itself-deferred) starts: tutorial at first launch, its tile becomes Garage or Online, Multiplayer says that it is local.
- **Checks run** (this PC's Chrome only). Approved mockup: 720 combinations of screen, iPhone, direction and text size; taps through the garage and the Collection, also on a copy laid out like the private page. Combined mockup: 696 layouts, walk-through and every button. Links in the changed files.
- **Not run.** iPhone, VoiceOver, Unity. The private pages themselves were not opened (Chrome was not connected). `pnpm`, browser and duel suites: no code changed.
- **Skills used.** `game-ui-design`, `game-hud`, `craft-game-floors`, `create-ui`, `unity:using-unity`. Subframe did not connect; Canva image generation is switched off for the owner's team.
- **Review requests.** None; U3.2.8.b covers the screens once they are built.
- **Deployment.** None: documentation only, `[skip ci]`.
- **Unresolved.** U3.2.4.4 (owner's judgement of Newport); F6 and the heavy-room part of F8 (row 5); OI-8, OI-12 to OI-16, OI-19, OI-20, OI-22.
- **Next action.** The owner's [iPhone session A](unity/README.md#owner-iphone-session-a-u316) (row 1), then row 3: `claude --agent ux-ui --model opus --effort xhigh`. The review in row 2 can run at any time.
