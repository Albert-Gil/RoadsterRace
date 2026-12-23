# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (Unity) | 2026-12-23 | U3.2.1 drawing logic, U3.2.2 cameras and framing, U3.2.3 audio and preferences, one commit each (owner approved the plan, the files and the four recommended decisions on 2026-12-23, Q234 A included, and added U3.2.3 to the turn) | `unity/Assets/RoadsterRace/`: `Game/Drawing/**`, `Game/Camera/**`, `Game/Saves/**`, `Core/Host/DrawingQueries.cs` (new), `Runtime/Camera/**`, `Runtime/Audio/**`, `Art/Audio/**` (new), `Tests/**`; `dotnet/RoadsterRace.Game.Tests/**`; `docs/**` for the records |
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

### 2026-12-23 — Claude Code (Unity) — U3.1.5: both UI frameworks on a played race, app ready for iPhone session A

- **Commits.** Claim `2039c0b` on `af78b86`; `f0cd3b1` OI-21; `bfdac1f` cars and two-thumb pads; `6e17373` named runs in the export; `2ad242b` both variants; `08e31bc` fair comparison; `24158e2` a test; then the records and this release (`[skip ci]`).
- **Completed.** The same setup list, race display, pause and results in UI Toolkit and uGUI, around a real four-car race with cars on screen and a finger each for Thrust and Hop. [ADR-0013](docs/adr/0013-unity-ui-framework.md) proposes **UI Toolkit** and says beforehand how session A decides; the owner accepts it in U3.1.6. OI-21 is closed.
- **App for session A.** Built on GitHub from `24158e2` and already on the owner's PC, so the one-day limit does not matter: [check and install](unity/README.md#session-a-build), [steps](unity/README.md#owner-iphone-session-a-u316).
- **Findings.** START RACE could stay grey after a fast load (fixed, tested); uGUI's font lacked accented letters (fixed); the older test overlay makes 736 bytes of garbage per frame, so check in U3.2.5 that no `OnGUI` runs in a race. [All of them](docs/plans/pending/unity-u3-evidence.md#found-on-the-way).
- **Checks run.** Clean import and iOS export on `24158e2`: EditMode 157, PlayMode 47, none skipped. Hosted build: `result: PASS`. `pnpm typecheck`, `pnpm test` and `pnpm build` on `24158e2` (1,950 passed and 19 skipped when counted on `2ad242b`; only Unity files and the ADR changed since); `dotnet test` 284 and 80 races with 0 divergences on `2ad242b`, no Core or Game change since. [Runs that failed first, and why](docs/plans/pending/unity-u3-evidence.md#found-on-the-way).
- **Also run.** Both variants in a throwaway Windows app of the same commit: drawn, touchable, both pads at once, no error in its log.
- **Not run.** iPhone and VoiceOver: nothing here has run on one. Browser and duel suites locally: `src/` and `server/` did not change.
- **Skills used.** `unity:using-unity`, `unity-cli`, `unity-pipeline`, `create-ui`, `optimize-text-mesh-pro`, `craft-game-floors`.
- **Deployment.** The push of `24158e2` started [Pages run 51403973422](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51403973422); **still running at this release**, with only `private-duels (1)` and the deployment left; read the result with `gh run view 51403973422`. The web app's test IPA (51403973500) and .NET (51403973496) passed. The web game itself did not change. [Hosted Unity build 51404311056](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51404311056) used the owner's approval for this turn (Q232 A); the temporary draft and exchange files are deleted.
- **Review requests.** U3.2.8.a covers the code commits.
- **Unresolved.** Q234 (needed during row 2); F6 and the heavy-room part of F8 (row 3); OI-8, OI-12 to OI-16, OI-19, OI-20.
- **Next action.** Owner: [iPhone session A](unity/README.md#owner-iphone-session-a-u316), planned for 25 December. An agent may take [row 2](docs/plans/PROGRESS.md#next-queue) meanwhile (Q232 A).

### 2026-12-23 — ChatGPT/Codex (PM) — GFX-01.1: defer sea and ocean rendering improvements

- **Commits.** Claim `b620bef`; planning `0a5a648`; this release.
- **Completed.** Owner's [Q235](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14) playtest feedback and [GFX-01.1](docs/plans/pending/newport-visual-pass.md#gfx-011--sea-and-ocean-rendering) recorded in the existing plan and roadmap. Latest Unity sea reportedly looks worse than first Unity release, itself worse than the web version. Deferred after U6; Graphics, Unity only, high priority in that stage. Exact scope, date and measured performance gate require post-U6 approval. No current queue or parity gate changes.
- **Authorization.** Owner explicitly allowed this one-off PM edit; Q233 remains in force for all other work.
- **Skills used.** `unity:using-unity` index and project routing table to identify later Graphics skills; no Editor work or plugin changes.
- **Checks run.** Verified task/decision IDs unused on the starting revision; checked new cross-links and identical Next queue. Not run: pnpm typecheck/test/build, Unity, browser, duel or device checks (documentation only; no gameplay, asset or workflow changes). Owner observation not independently simulated.
- **Deployment.** Documentation-only commits use `[skip ci]`; no new game build or deployment requested.
- **Unresolved.** Existing blockers and owner questions unchanged (including Q232 and Q234).
- **Next action.** Resume [row 1, U3.1.5](docs/plans/PROGRESS.md#next-queue) starting with OI-21: `claude --agent unity --model opus --effort xhigh`.

### 2026-12-23 — Claude Code (Graphics) — U3.1.4 + U3.1.4.1: Newport baked from the web game, repeatable web and Unity pictures

- **Commits.** Claim `59fceea` on `d9fb08b`; `4bee9a6` TOOL-03; `8717421` baker, shader and Newport's scenery; `4691402` capture tool; `f515eaa` opacity limit in the shader; `c83db01` sheen, so the road matches; then the records and this release (`[skip ci]`).
- **U3.1.4.** `unity/Tools/venue-bake.mjs` reads the finished scene from the running web game, not from Node as the plan said. Newport has the same 40 meshes and 171,921 triangles as the web. All three gaps of the stop rule are solved. [Evidence, differences and what each other circuit needs](docs/plans/pending/unity-u3-evidence.md#u314-general-venue-baker).
- **U3.1.4.1.** `unity/Tools/visual-compare.mjs` takes the same view on both sides and refuses missing, blank, frozen or mismatched pictures. Two full runs were identical. [How to run both tools](unity/README.md#baked-venues-u314).
- **TOOL-03 (owner request in this turn).** Every role loads the fitting skills and plugins before planning: [table](docs/ai/tool-routing.md#load-skills-first). No plugin was switched on or off.
- **Owner approvals used.** `Runtime/App/TestScene.cs` loads the baked venue; `unity/Tools/newport.mjs` no longer writes `Island.bytes`.
- **Findings.**
  - `newport.mjs --check` has stopped at an old checksum since 21 December, before this turn: [OI-21](docs/OPEN_ISSUES.md), one line for the Unity role. The files it checks are right.
  - Two PlayMode tests failed in an Editor that was already open and passed in both clean runs ([record](docs/plans/pending/unity-u3-evidence.md#u314-general-venue-baker)).
  - The ten circuits will take about 111 MB in the repository, with shared pictures copied per circuit. Decide in U3.4.1.
  - The push guard also refuses Git's stash command when it is written with its `push` word.
- **Checks run.** Clean import and iOS export on `c83db01`: EditMode 153, PlayMode 30, iOS export 0 errors and 0 warnings. `venue-bake.mjs --check`; 24 tests of the two tools; Tahoe picture identical in every pixel. `pnpm typecheck`, `pnpm test` (1,950 passed, 19 skipped) and `pnpm build` on `4691402`; later commits change only Unity files.
- **Not run.** iPhone: the new scenery has never run on one. Windows player after `8717421`. Browser and duel suites locally: `src/` and `server/` did not change.
- **Skills used.** `unity:using-unity`, `unity-cli`, `unity-pipeline`, `light-scene` (materials) and `craft-game-floors` (art direction), with Unity's URP shader and shadow pages.
- **Deployment.** The push of `c83db01` started [Pages run 51362481309](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51362481309) and the test IPA of the web app (run 51362480924). **Both were still running at this release** (Pages took 33 minutes last time); read the result with `gh run view 51362481309`. The web game itself did not change. No Unity IPA was built.
- **Review requests.** U3.2.8.a covers the four code commits.
- **Open for the owner.** Look at the pictures in `artifacts/visual-compare/after/` on this PC (Q202 A): `*-against-before.png` shows web, Unity before and Unity after. Still open: Q234, and the day for the hosted build of session A (Q232 A), needed for row 1.
- **Unresolved.** F6 and the heavy-room part of F8 (row 4); OI-8, OI-12 to OI-16, OI-19 to OI-21.
- **Next action.** The Unity role takes [row 1](docs/plans/PROGRESS.md#next-queue), U3.1.5, starting with OI-21: `claude --agent unity --model opus --effort xhigh`.

### 2026-12-23 — Claude Code (Unity) — U3.1.2 + U3.1.3: phase machine and played race, F7 closed

- **Commits.** Claim `84d8d6f` on `0f4180c`; `a26cbf1` app shell and phase machine; `b5ac6b2` played race; `a34a1e4` worker stack; `5384b86` comment that proves the `Game/`-only run; then the records and this release (`[skip ci]`).
- **U3.1.2.** The `Game` assembly holds the phase machine (18 offline phases, Diagnostics, Error); `BootstrapInfo` is the composition root. The app still opens on the test scene. Linux now tests `Game/` and writes one report per test project.
- **U3.1.3.** Presses, pause, resume, restart and results, with compiling, CPU planning and race building on one worker thread. The 34 Solo races give every recorded hash through the press entry for people.
- **Found and fixed.** The first garbage collection after starting a thread with an 8 MB stack stopped the main thread for about 20 ms, in the Editor and in a built Windows player. The worker now has 1 MB. [Figures](docs/plans/pending/unity-u3-evidence.md#the-20-ms-stall-and-its-cause).
- **For the next turns.** [Notes](docs/plans/pending/unity-u3-evidence.md#for-the-tasks-that-build-on-it): `RaceRunner` has no pads and shows no cars yet (U3.1.5); preparing a race takes up to 3.2 s in the Editor on Capitan Yosemite, which is also by far the heaviest circuit to simulate.
- **Checks run.** `dotnet test` 284 on Windows, Linux x64 and arm64; clean import and iOS export on `a34a1e4`: EditMode 149, PlayMode 29, 0 errors; `pnpm typecheck`, `pnpm test` (1,950 passed, 19 skipped) and `pnpm build` on the tree of `b5ac6b2`, before its last C#-only test change; frame times three times each in the Editor and the Windows player.
- **Not run.** iPhone: nothing here has run on one, including the stall and the smaller stack. Browser and duel suites locally: `src/` and `server/` did not change (Pages ran its own).
- **Interruption.** The PC crashed during this turn (Windows stop code `0x10E`, video memory), after low-memory warnings. No committed work was lost. The cause is not known.
- **Deployment.** [Pages run 51328291847](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51328291847) on `a34a1e4` passed, with deploy and public smoke test; OI-19 and OI-20 did not recur. The web game itself did not change. The unsigned test IPA of the web app built too. No Unity IPA was built.
- **Review requests.** U3.2.8.a covers the four code commits.
- **Open for the owner.** Q234 (needed during row 4); the day for the hosted build of session A (Q232 A), needed before row 2 builds. Optional: **Stats › Corpus** in session A, which also shows how heavy Capitan Yosemite is on the phone.
- **Unresolved.** F6 and the heavy-room part of F8 (row 5); OI-8, OI-12 to OI-16, OI-19, OI-20.
- **Next action.** Graphics takes [row 1](docs/plans/PROGRESS.md#next-queue), U3.1.4 + U3.1.4.1: `claude --agent graphics --model opus --effort xhigh`.

### 2026-12-23 — Claude Code (Netcode) — AUD-01.1.6, .6.1 and AUD-01.1.2: Core turn done, F3 and F4 closed

- **Commits.** Claim `4411108` on `51d7899`; `6419e0d` no allocation per tick; `3c93bb8` live standings; `aef37e7` snapshot wording and test; `31f64fe` records; then this release (`[skip ci]`).
- **AUD-01.1.6 (F3).** A warmed racing tick allocates **0 B** in all 80 races, on .NET and in the Unity Editor; a Profiler capture of the three Tahoe Solo races shows the same. Before: 1.4 to 10.5 KB on .NET. [Report](docs/benchmarks/2026-12-23-aud-01-1-6-allocations.md).
- **AUD-01.1.6.1 (added with the owner's approval).** `RaceStandings.Fill` gives the places for a race HUD without allocating.
- **AUD-01.1.2 (F4, OI-18).** A raw snapshot is now described as comparison data. The three Tahoe Solo races continue from tick 201 with the recorded hash through `CompactCheckpoint`, and not from the raw snapshot.
- **For the next turns.**
  - `DrainEvents` returns a list the race reuses: copy events to keep them (U3.1.3).
  - .NET hides some allocations that Unity makes, so measure in the Editor. [Rules for code that runs while racing](dotnet/README.md#memory-allocated-while-racing-aud-0116).
  - The EditMode suite takes about 105 s longer: `RaceAllocationTests` runs one Solo race per circuit. That file and its `.meta` were added to the Unity role's test folder with the owner's approval.
- **Checks run.** `dotnet test` 271 passed (Core 95, Room 176); 80-race corpus and negative control on Windows x64 and, in [run 51297011234](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51297011234), Linux x64 and arm64; Editor corpus 0 divergences; EditMode 146; PlayMode 26; step times level in balanced runs; `git diff --check`. PlayMode, the Editor corpus and the 80-race capture ran just before the commits; only comments in Core and one test changed after them.
- **Not run.** iPhone: neither memory nor the 80 races with this Core. IPA A (row 3) is the first build with it; the full Corpus on the phone is planned for session E (U3.6.4). `pnpm` checks and web duel suites: `src/` and `server/` did not change.
- **Deployment.** None: these paths do not deploy Pages, Render or an IPA.
- **Review requests.** U3.2.8.a covers the three code commits.
- **Open for the owner.** Q234 (needed during row 5); the day for the hosted build of session A (Q232 A), needed before row 3 builds. Optional: run **Stats › Corpus** in session A, to check this Core on the phone earlier than session E.
- **Unresolved.** F7 (row 1), F6 and the heavy-room part of F8 (row 6); OI-8, OI-12 to OI-16, OI-19, OI-20.
- **Next action.** Unity takes [row 1](docs/plans/PROGRESS.md#next-queue), U3.1.2 + U3.1.3: `claude --agent unity --model opus --effort xhigh`.
