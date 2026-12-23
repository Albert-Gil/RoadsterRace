# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (Graphics) | 2026-12-23 | U3.1.4 + U3.1.4.1: general venue baker piloted on Newport, then repeatable web/Unity captures | `unity/Tools/venue-bake.mjs`, `unity/Tools/visual-compare.mjs`, `unity/Tools/visual-compare/**`; `unity/Assets/RoadsterRace/`: `Runtime/Venues/**`, `Art/Venues/**`, `Runtime/Newport/**` and `Art/Resources/Newport/**` (Graphics files), `Tests/**`; owner exceptions: `Runtime/App/TestScene.cs` (load the baked venue) and `unity/Tools/newport.mjs` (stop baking `Island.bytes`); `unity/README.md`, `docs/**` for the records |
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

### 2026-12-23 — Claude Code (PM) — U3.2.1 + U3.2.2 queued, deploy-check failures explained (OI-19, OI-20)

- **Commits.** Claim `baf9241` on `a9118f9`; `e4580f3` records; then this release, which also clarifies the U3.2.1 gate (`[skip ci]`).
- **Owner answer.** "revise/modify/improve whatever necessary", taken as approval of the planning changes only ([decision log](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)).
- **Queue.** [Eight rows](docs/plans/PROGRESS.md#next-queue). New row 6: U3.2.1 + U3.2.2, which may run while iPhone session A is pending. NET-03.1.5 is now row 7 and OI-12.1 + OI-14.2 row 8. Rows 1 to 5 are unchanged.
- **Plan.** [Porting notes](docs/plans/pending/unity-u3-delivery.md#porting-notes-for-u321-and-u322) carry the U3.1.1 findings. The U3.2.1 gate now names its one exception, the `PAR-071` message. Review U3.2.8.a also covers the Core turn commits.
- **Findings (read in the job logs of Pages attempt 1).** [OI-19](docs/OPEN_ISSUES.md): one failed `/health` request fails the check. [OI-20](docs/OPEN_ISSUES.md): the Launchsite Hop check ran out of attempts after three pauses. The OI-14.2 fix does not work for OI-20, because the check runs the production build without the test clock.
- **Pages.** [Run 51261587949](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51261587949) attempt 2: multiplayer and Launchsite passed; `private-duels (1)` was still running at this release, so U3.1.1 is not confirmed as deployed. OI-19 and OI-20 stay deferred until either fails again.
- **Checks run.** All links and anchors in the six changed files, table columns, the 37 U3 task IDs before and after, `git diff --check`.
- **Not run.** All code suites: documentation only.
- **Deployment.** None.
- **Open for the owner.** Q234 (backward-lap message in phone sectors), needed during row 6; the day for the hosted build of session A (Q232 A), needed before row 4 builds.
- **Unresolved.** F3, F4 (row 1), F7 (row 2), F6 and the heavy-room part of F8 (row 7); OI-8, OI-12 to OI-16, OI-18 to OI-20.
- **Next action.** Netcode takes [row 1](docs/plans/PROGRESS.md#next-queue), AUD-01.1.6 + AUD-01.1.2: `claude --agent netcode --model opus --effort xhigh`.

### 2026-12-23 — ChatGPT/Codex (PM) — Q233, U3.0.3: temporary Claude non-review routing

- **Commits.** Claim `1f6b5c8` on `9ece01c`; plan records `0863fec`; then this release. Non-force GitHub main updates with expected-parent checks.
- **Owner instruction.** [Q233](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14): ChatGPT/Codex models only for independent reviews through 4 Jan inclusive (Europe/Madrid). Claude Code handles all other work, including PM, Developer, Graphics, UX/UI and author fixes. Prefer Opus 5.6 High/XHigh frequently as in Q228; Codex reviews Astra High (no XHigh). Resume baseline routing 5 Jan. The owner explicitly requested this one-off Codex PM amendment.
- **Completed.** [U3 routing and dates](docs/plans/pending/unity-u3-delivery.md#acceleration-window-through-2027-01-04-q228), [tool routing](docs/ai/tool-routing.md), and [queue](docs/plans/PROGRESS.md#next-queue) aligned. All 37 task IDs, dependencies, dates, roles, five owner sessions and three paired review points remain; Codex independently reviews all Claude-authored code; any Codex-authored code still needs Claude independent review. No self-review or relaxed gates.
- **Queue.** U3.1.1 completed by Claude Developer, removed from queue and recorded in [closed items](docs/plans/CLOSED_ITEMS.md#closed-items-log-since-2026-12-10); row 1 is now Core AUD-01.1.6 + AUD-01.1.2. The Pages rerun [51261587949](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51261587949) had multiplayer success but Launchsite and private-duels still running when checked; no deployment claim. Smoke-test weakness triage remains for the next PM; no new technical issue opened here.
- **Checks.** All 37 U3 IDs and order unchanged; routing schedule checked for no Codex implementation through 4 Jan; seven queue rows and table columns, new links/anchor and fixture path, Claude Graphics role exists, draft whitespace/conflict scan passed. GitHub confirmed only the five planning documents in the records commit and matching blobs. No code suites rerun: documentation only; preceding U3.1.1 verified `pnpm typecheck`, `pnpm test`, `pnpm build` on unchanged code. Older handoffs moved to the December archive.
- **Deployment.** None for this documentation turn (`[skip ci]`).
- **Unresolved.** F3, F4, F7, F6, F8 heavy rooms; OI-8, OI-12 to OI-16, OI-18; Pages rerun as above. No acceptance or hardware checks waived.
- **Next action.** Netcode takes [AUD-01.1.6 + AUD-01.1.2](docs/plans/pending/unity-u3-delivery.md#core-turn-aud-0116-and-aud-0112): `claude --agent netcode --model opus --effort xhigh`.
