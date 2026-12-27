# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (Unity) | 2026-12-27 | U3.2.9: switch for Medium with and without 4× MSAA, full gates, hosted IPA B, owner steps for session B | `unity/Assets/RoadsterRace/Runtime/App/TestScene.cs`, `Runtime/BootstrapInfo.cs`, `Runtime/Newport/Controls.cs`, `Runtime/Newport/ReplayHud.cs`, `Tests/**`, `unity/README.md`, `docs/plans/pending/unity-u3-evidence.md`, `docs/OPEN_ISSUES.md`, `AI_HANDOFF.md` |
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

### 2026-12-27 — Claude Code (PM) — Server review fixes closed, build B is still next

- **Commits.** Claim `abc52c14` on `345fdf01`; `026d0cd4` records; then this release (all `[skip ci]`).
- **Closed.** Row 5, [NET-03.1.6.1 to .5](docs/plans/CLOSED_ITEMS.md#closed-items-log-since-2026-12-10). With it all of NET-03.1 is done. Closed on the author's evidence, by the same agent that wrote the fixes; Codex has not rechecked them.
- **PM decision.** Preparing the standings before the race clock starts belongs to NET-03.4, before it measures. The review's other advice for later is now in the [rows](docs/plans/pending/native-unity-migration.md#net-03--prototypes-and-bake-off) of NET-03.2 and NET-03.4.
- **Queue.** [Four rows](docs/plans/PROGRESS.md#next-queue), order unchanged. Forecast unchanged: session B on 28 December, all of U3 on 6 to 7 January.
- **Proposed, not queued.** A second round by Codex on the five fixes, F1 first, before NET-03.2 starts. `docs/reviews/README.md` still says that the answer is pending (Reviewer's file).
- **Housekeeping.** Two older entries moved to the [December archive](docs/handoff-archive/2026-12.md).
- **Checks run.** Links and anchors in the changed files, `git diff --check`. **Not run:** everything else (documents only).
- **Deployment.** None: documents only, `[skip ci]`.
- **Unresolved.** OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 to OI-28 (not looked at again).
- **Next action.** On 28 December, Unity takes [row 1](docs/plans/PROGRESS.md#next-queue), U3.2.9: `claude --agent unity --model opus --effort high`.

### 2026-12-27 — Claude Code (Netcode) — Server review answered, all five findings fixed

- **Commits.** Claim `a73d7434` on `61621f20`; `52997dc3` (F1), `36e49f51` (F2), `375d7bc5` (F4), `99c82f91` (F3), `0ef400a6` (F5), `39be3541` records; then this release.
- **Completed.** Row 5, NET-03.1.6.1 to .5. All five findings [accepted and answered](docs/reviews/2026-12-25-codex-net-03-1-6.md#response-by-the-author); [evidence](docs/plans/pending/net-03-1-prototype-server.md#net-0316-fixes-evidence-2026-12-27).
- **F1 (P1), fixed.** Of several returns for one seat at one boundary, the last one races and the others are closed. Before, an earlier one waited in silence. **F1 no longer blocks NET-03.2.**
- **Bots and measurements.** The bots now report missing messages (F2) and accept unfinished cars at the time limit only (F4). A resumed measurement judges stored rows again (F5).
- **F3, corrected claim.** In the published PC run the bots could not check 18 reconnect states. That run cannot be settled afterwards. In a repeat, 12 of 18 were unconfirmed again, and all 18 equal an independent replay of the presses the room accepted.
- **Unchanged.** `Core/**`, `Room/**`, fixtures, tracks, messages and versions. One sentence in protocol §7.2 states the F1 rule.
- **Checks run.** Release build with warnings as errors; `dotnet test` 95 Core, 68 Game, 196 Room; six load scenarios on the PC (24 races, 0 problems); [CI](https://github.com/Albert-Gil/RoadsterRace/actions/runs/52129948089) on Linux x64 and arm64, 80 of 80 races; links, `git diff --check`. **Not run:** `pnpm` (Q208 A), Unity, browser, duel, legacy and device checks; the load repeat on Linux.
- **For the PM.** Close row 5. Decide whether NET-03.2 or NET-03.4 prepares the standings before the clock starts (review, fourth decision). Outdated: the NET-03.1 row in `native-unity-migration.md` ("the .6 review remains").
- **Review request.** Codex, round 2 of the [review](docs/reviews/2026-12-25-codex-net-03-1-6.md), F1 first. Its index line in `docs/reviews/README.md` still says that the answer is pending (Reviewer's file).
- **Skills used.** `build-multiplayer-game` (reference only; our protocol is custom).
- **Deployment.** None: the push started only the .NET checks; `server/` is untouched.
- **Unresolved.** OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 to OI-28 (not looked at).
- **Next action.** Unchanged: on 28 December, Unity takes [row 1](docs/plans/PROGRESS.md#next-queue), U3.2.9: `claude --agent unity --model opus --effort high`.

### 2026-12-27 — Claude Code (PM) — Late-tap fix closed, iPhone build B is next

- **Commits.** Claim `4625d704` on `ff51c9fb`; `fc27bc26` records; then this release (all `[skip ci]`).
- **Owner answers** ([decisions](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)), both as recommended. **Q270 A** build B may go ahead although the race allocation test failed in the full run, [under conditions](docs/plans/pending/unity-u3-delivery.md#known-unreliable-tests-build-b-only-q268-a). **Q271 A** one sentence in `docs/reviews/README.md`, corrected. Next free number: Q272.
- **Closed.** U3.2.8.b.13, on its author's evidence in the Editor on Windows. OI-26 stays open until session B confirms it.
- **New.** [U3.2.8.b.15](docs/plans/pending/unity-u3-delivery.md#follow-ups-u328b13-and-14) (OI-27, Unity, first commit of the U3.3.1 turn, before IPA C). **OI-28,** two fingers on a menu: a test for it is now in the exit gate of U3.3.4.
- **For U3.2.9.** Always run both cases of `ARaceFrameAllocatesNothing` alone on the build commit, 0 bytes each, also when the full run passed. Close other programs before the full runs. Start on 28 December, because GitHub keeps the IPA for one day.
- **Queue.** [Five rows](docs/plans/PROGRESS.md#next-queue): U3.4.1 (Fleet and LAX, with U3.2.8.b.14 first) is added as row 4 and waits for session B. The forecast is unchanged: session B on 28 December, all of U3 on 6 to 7 January.
- **Assumed, not proven.** That the late-tap fix has no part in OI-27.
- **Housekeeping.** Three entries older than the previous planning entry moved to the [December archive](docs/handoff-archive/2026-12.md). It has one older broken link, `unity/README.md#session-a-build`.
- **Checks run.** Links and anchors in the changed files (one bad, the older one above), `git diff --check`. **Not run:** `pnpm`, Unity, .NET, browser, duel, legacy and device checks (documents only). OI-8, OI-13, OI-15, OI-16, OI-19 and OI-20 were not looked at again.
- **Skills used.** `unity:using-unity` (index only, to name the skills in the Unity rows).
- **Deployment.** None: documents only, `[skip ci]`.
- **Unresolved.** OI-8, OI-13, OI-15, OI-16, OI-19, OI-20, OI-22 to OI-28. NET-03.1.6 F1 to F5.
- **Next action.** On 28 December, Unity takes [row 1](docs/plans/PROGRESS.md#next-queue), U3.2.9: `claude --agent unity --model opus --effort high`.
