# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-27 | Close queue row 5, NET-03.1.6.1 to .5 | `docs/plans/**`, `docs/handoff-archive/2026-12.md` |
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
