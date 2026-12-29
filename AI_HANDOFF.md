# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-29 | Close the finished U3 items, queue OI-34 and the uncompressed pictures, record Q288 to Q291 | `AI_HANDOFF.md`, `docs/plans/**`, `docs/OPEN_ISSUES.md`, `docs/handoff-archive/**`, `docs/ai/tool-routing.md`, `.claude/settings.json` (`github@synced` only) |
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

### 2026-12-29 — Claude Code (PM) — The failing stall test and the iPhone memory come before build C

- **Commits.** Claim `d2fc80db` on `550cab45`; `3e2871e6` records; then this release (all `[skip ci]`).
- **Owner decisions** ([log](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)). Q280 A and Q283 to Q286, all A. **Q282, the verdict of session B, is still open** ([question](docs/plans/PROGRESS.md#next-queue)); row 3 waits for it. Next free number: Q287.
- **Closed** ([log](docs/plans/CLOSED_ITEMS.md#closed-items-log-since-2026-12-10)). U3.3.9, U3.3.10, U3.3.11 and NET-03.1.7. The stall test failed in two of the three full runs of .9; accepted for .9 only.
- **OI-30 closed.** The owner's second text-file probe passed without the helper: [run 52486561360](https://github.com/Albert-Gil/RoadsterRace/actions/runs/52486561360), three green jobs, no exchange artifact left. Read on GitHub; the printed exit code was not handed over. The first run started 22 minutes late and failed because its draft was gone.
- **New items.** [U3.3.16 and U3.3.17](docs/plans/pending/unity-u3-delivery.md#before-iphone-build-c-u337-to-u3311-and-u348): the stall test (OI-25), and the iPhone's memory (OI-33) and long frames. [NET-03.1.8 to .10](docs/plans/pending/net-03-1-prototype-server.md#fixes-after-round-2-net-0318-to-10): F2 and F5 of Codex's round 2, before NET-03.4.
- **Feedback allocated** ([gates](docs/plans/pending/unity-u3-delivery.md#owner-playtest-feedback-2026-12-29-u3312-to-u3315)). U3.3.14 and .15 go with U3.3.7, U3.3.12 and .13 with U3.3.4; the owner approves pictures of the last two before code.
- **Read in the code, for planning only.** A phone without a saved choice starts at Medium, so a saved High probably explains why session B opened at High. The scene never hides a finished car. Drawing and preview show the raw line, not the closed one.
- **Settled without a question.** Q157 limits "scene ready" to 3 s, which was met, and sets no limit for the first stable frame.
- **Forecast.** All of U3 on 7 to 8 January, the 8th more likely ([basis](docs/plans/pending/unity-u3-delivery.md#target-dates-and-temporary-routing)).
- **Housekeeping.** Three older entries moved to the [December archive](docs/handoff-archive/2026-12.md).
- **Checks run.** Links and anchors in the changed files, `git diff --check`. **Not run:** everything else (documents only; nothing the web checks read changed).
- **Skills used.** `unity:using-unity` (index only, to name the skills in the rows).
- **Deployment.** None: documents only, `[skip ci]`.
- **Unresolved.** OI-25, OI-26, OI-28, OI-29, OI-31 to OI-33; OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 and OI-23 not looked at again.
- **Next action.** Unity takes U3.3.16 in [row 2](docs/plans/PROGRESS.md#next-queue): `claude --agent unity --model opus --effort xhigh`. The owner can answer Q282 at any time.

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
