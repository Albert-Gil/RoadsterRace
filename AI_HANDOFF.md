# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| ChatGPT/Codex (PM) | 2026-12-23 | One-off owner-requested routing amendment: Codex reviews only through Jan 4 | `docs/plans/PROGRESS.md`, `docs/plans/DECISIONS.md`, `docs/plans/CLOSED_ITEMS.md`, `docs/plans/pending/unity-u3-delivery.md`, `docs/ai/tool-routing.md`, `docs/handoff-archive/2026-12.md`, `AI_HANDOFF.md` |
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

### 2026-12-23 — Claude Code (Developer) — U3.1.1: native reference vectors for all missing offline logic

- **Commits.** Claim `95181c8` on `bdca4c7`; `af5e17c` tool, vectors and test; then this release (`[skip ci]`).
- **Completed.** 840 cases in 11 files (1.2 MB), recorded from the web game's own code under the Q146 math twin. Format, row columns and porting notes: [fixtures/native](fixtures/native/README.md). The gate is met: two recordings are byte-identical, every module has normal, edge and rejected cases, and `src/`, `server/`, `dotnet/`, `unity/` and all existing fixtures are unchanged.
- **For the ports.**
  - Compare `race-camera` within 1e-9: its smoothing uses `Math.log`, which the twin does not cover. Everything else is bit for bit.
  - 22 cases marked `PAR-071` record what the web says today; Unity corrects that message (Q58 A).
  - The U0.4 drawing files hold native-math routes. Take route digests from the new files; all 193 outcomes and messages agree.
- **Findings, not fixed.**
  - In phone sectors, a full lap drawn backwards gives no reason: the page shows only "Touch the glowing end to continue."
  - The live race zoom has its own rule in `src/main.ts`; `pinchSpan` and `clampSpan` are called only by tests.
- **Checks run.** `pnpm typecheck`, `pnpm test` (1,950 passed, 19 skipped) and `pnpm build`; the unit suite on hosted Linux too, including the new test. Changing three vector files on purpose made the test fail.
- **Not run.** Local browser and duel suites, `pnpm test:legacy`, .NET and Unity: no code they cover changed.
- **Deployment.** The push started Pages (unchanged game) and the iOS test build, which passed. [Pages run 51261587949](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51261587949) did not deploy at the first attempt. **Attempt 2, requested by the owner, was still running at this release;** until it passes, the site serves the previous build of the same game. In attempt 1:
  - `verify (multiplayer)`: one request to the Render `/health` address failed; the race checks passed and the server answered normally minutes later.
  - `verify (launchsite)`: the race kept pausing on a slow runner, and the Hop check used up its resume attempts. The last green run, `2ffddd3`, had two such pauses.
  - `private-duels (1)`: cancelled by the owner with 12 of 19 tests passed and none failed.
- **For the PM.** Remove row 1 and mark U3.1.1 done. Decide whether the two smoke-test weaknesses above need an open issue: either can block a deploy without a fault in the game. `dotnet-core.yml` does not watch `fixtures/native/**` until U3.1.2.
- **Unresolved.** F3, F4 (row 2), F7 (row 3), F6 and the heavy-room part of F8 (row 7); OI-8, OI-12 to OI-16, OI-18.
- **Next action.** Netcode takes [row 2](docs/plans/PROGRESS.md#next-queue), AUD-01.1.6 + AUD-01.1.2: `claude --agent netcode --model opus --effort xhigh`.

### 2026-12-23 — Claude Code (PM) — Q229–Q232 answered A: U3.1 queued, U2 closed

- **Commits.** Claim `cae8a0b` on `0dbc55a`; `91f0657` records; then this release (`[skip ci]`).
- **Owner decisions.** Q229 A queue approved and U2 closed; Q230 A one-off permission for two files outside the PM role, used; Q231 A 1,500 bytes per checkpoint applies to the recorded races only, 2,000 B/s per seat decides for longer ones; Q232 A the build for iPhone session A starts on a day the owner names, and U3.2.1 to U3.2.4 may go ahead meanwhile. [Decisions](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14)
- **Queue.** [Eight rows](docs/plans/PROGRESS.md#next-queue). Rows 1 and 2 do not depend on each other and may swap. NET-03.1.6 and OI-14.1.1 are in the waiting list.
- **Plans.** The `core.trx` fix and the `unity/README.md` correction are now in the [U3.1.2 row](docs/plans/pending/unity-u3-delivery.md#u31--foundations). The U3.1.4.1 row says which capture tools exist. All 37 U3 task IDs and their order are unchanged.
- **Settled from the entry below.** All its carried-over notes, except the broken `npx` on the owner's PC.
- **Checks run.** Links and anchors in all changed files, 205 links into the roadmap, table columns, U3 task IDs before and after, `git diff --check`.
- **Not run.** All code suites: documentation only.
- **Deployment.** None.
- **Unresolved.** F3, F4 (row 2), F7 (row 3), F6 and the heavy-room part of F8 (row 7); OI-8, OI-12 to OI-16, OI-18.
- **Next action.** Developer takes [row 1](docs/plans/PROGRESS.md#next-queue), U3.1.1, on this PC: `.\tools\launch-codex.ps1 -Agent developer -Task U3.1.1` (GPT-6.2 Sol, High). If `pnpm` does not run there, Netcode takes row 2 first: `claude --agent netcode --model opus --effort xhigh`.

### 2026-12-23 — Claude Code (PM) — DOC-04.6: shorter files for every session (owner request)

- **Commits.** Claim `2774a5e` on `c9532fe`; `0a32169` the move; then this release (`[skip ci]`).
- **Completed.** Owner decisions are now in [DECISIONS.md](docs/plans/DECISIONS.md) and closed items in [CLOSED_ITEMS.md](docs/plans/CLOSED_ITEMS.md). Add new ones there, and search both files instead of reading them whole. The old headings stay in the [roadmap](docs/plans/PROGRESS.md) as pointers, so existing links work. Six older entries are in the [December archive](docs/handoff-archive/2026-12.md).
- **Not changed.** No task, order, gate, decision or date. The Next queue is as Q227 left it; its refresh for U3 is proposed to the owner and not yet approved.
- **Carried over from the archived entries, still open.**
  - `dotnet-core.yml`: all test projects write `core.trx`, so the uploaded report holds only one of them. No plan has this yet.
  - Whether to restate the 1,500-byte checkpoint target, and for NET-04.1 whether a player who leaves during the race keeps a result.
  - Owner's PC: `npx` fails because a file is missing from the installed npm; `pnpm` works.
- **Checks run.** Moved text compared with the original (identical apart from link targets), all links and anchors in the five files, 195 links into the roadmap from all tracked files, `git diff --check`.
- **Not run.** All code suites: documentation only.
- **Deployment.** None.
- **Unresolved.** F3, F4, F7, F6 and the heavy-room part of F8; OI-8, OI-12 to OI-16, OI-18.
- **Next action.** The owner answers the PM's queue proposal for [U3.1](docs/plans/pending/unity-u3-delivery.md#u31--foundations); the PM then records it: `claude --agent pm`.

### 2026-12-23 — Claude Code (Unity) — U2.1-G.3 done: the owner accepted the iPhone gate (Q227 A)

- **Commits.** Claim `314921e` on `e027c71`; `46faae1` decision and status lines; then this release (`[skip ci]`).
- **Owner decision.** Q227 A: the gate U2.1-G is accepted. [Decision log](docs/plans/PROGRESS.md#decision-log-owner-decisions-from-2026-12-14) · [result](docs/benchmarks/2026-12-23-u2-1-g-gate.md). The once-a-second hash comparison stays on record as a known limit.
- **Effect.** U3 is no longer blocked by the gate and has priority over NET-03.1.5 and .6 (Q209 A). Every record that called the decision open is updated; in the U3 and migration plans only those status lines changed. No measurement changed and no U3 work started.
- **Checks run.** Links and anchors in all changed files, `git diff --check`.
- **Not run.** `pnpm typecheck`, `pnpm test`, `pnpm build` and all other suites: only records changed, and the three passed earlier the same day on the same code (entry below).
- **Deployment.** None: only `docs/` and this file changed.
- **For the PM.** Remove row 1, queue U3.1.1 to U3.1.6 with U3.1.4.1, place row 4 after U3.1.1, and close package U2. `unity/README.md` still says no iPhone has run this build and that the gate is ready to run; correct it in the first U3 turn that deploys anyway.
- **Raw exports.** Keep the four files and the `unity/Builds/u202-hosted` IPA folder: they are the only copies behind the accepted result.
- **Unresolved.** F3, F4, F7, F6 and the heavy-room part of F8; OI-8, OI-12 to OI-16, OI-18.
- **Next action.** PM refreshes the [Next queue](docs/plans/PROGRESS.md#next-queue) for [U3.1](docs/plans/pending/unity-u3-delivery.md#u31--foundations): `claude --agent pm`.

### 2026-12-23 — ChatGPT/Codex (PM) — U3.0.2: acceleration and Claude effort window through Jan 4 (Q228)

- **Commits.** Claim `372b7d6` on `90b375c`; plan records `7094609`; then this release. Fast-forward updates of GitHub main with expected-parent checks (local git network unavailable).
- **Completed.** [U3 acceleration window](docs/plans/pending/unity-u3-delivery.md#acceleration-window-through-2027-01-04-q228), owner Q228 in [decision log](docs/plans/PROGRESS.md#decision-log-owner-decisions-from-2026-12-14): aim for Build B 27–28 Dec, D 31 Dec–1 Jan, U3 2–3 Jan with 4 Jan contingency; dates conditional. Frequent Claude Opus 5.6 and XHigh for Claude models only through 4 Jan, normal routing thereafter; Codex stays at Medium/High. Group same-role tasks; add U3.1.4.1 repeatable visual comparisons in Graphics. All original 36 tasks, five iPhone sessions, three review points, physics/graphics/performance requirements and one-writer rule preserved.
- **Queue.** U2 gate met every measured limit; Q227 still open. Removed completed rows, queued NET-03.1.5/.6 while waiting; after acceptance prioritise U3. Updated the parent migration status and moved the oldest PM handoff entry to the December archive.
- **Checks.** Draft task-ID preservation (36 existing + one new), queue table/anchors, archived-link paths, whitespace/conflict scan passed; GitHub confirmed only the three planned documentation files in the planning commit and their exact blobs. Local `pnpm typecheck` could not start: Corepack tried to download pinned pnpm 11.25.0 and registry DNS is unavailable in this sandbox. `pnpm test`, `pnpm build`, browser/duel/legacy, .NET and Unity suites not rerun (documentation only; the preceding U2.1-G.3 turn's pnpm checks passed on unchanged code).
- **Deployment.** None: documentation and handoff only, `[skip ci]`; no app or server changes.
- **Unresolved.** Q227; AUD F3/F4/F6/F7/F8 heavy rooms; OI-8, OI-12 to OI-16, OI-18. No acceptance or hardware checks waived.
- **Next action.** Owner answers [Q227](docs/benchmarks/2026-12-23-u2-1-g-gate.md#owner-decision-q227); if accepted, PM records it and queues U3 foundations.
