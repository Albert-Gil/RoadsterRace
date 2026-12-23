# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-23 | Queue U3.2.1 + U3.2.2, triage the two deploy-check weaknesses, include the Core turn in review U3.2.8.a | `docs/plans/PROGRESS.md`, `docs/plans/DECISIONS.md`, `docs/plans/pending/unity-u3-delivery.md`, `docs/OPEN_ISSUES.md`, `docs/handoff-archive/2026-12.md`, `AI_HANDOFF.md` |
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

### 2026-12-23 — ChatGPT/Codex (PM) — Q233, U3.0.3: temporary Claude non-review routing

- **Commits.** Claim `1f6b5c8` on `9ece01c`; plan records `0863fec`; then this release. Non-force GitHub main updates with expected-parent checks.
- **Owner instruction.** [Q233](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14): ChatGPT/Codex models only for independent reviews through 4 Jan inclusive (Europe/Madrid). Claude Code handles all other work, including PM, Developer, Graphics, UX/UI and author fixes. Prefer Opus 5.6 High/XHigh frequently as in Q228; Codex reviews Astra High (no XHigh). Resume baseline routing 5 Jan. The owner explicitly requested this one-off Codex PM amendment.
- **Completed.** [U3 routing and dates](docs/plans/pending/unity-u3-delivery.md#acceleration-window-through-2027-01-04-q228), [tool routing](docs/ai/tool-routing.md), and [queue](docs/plans/PROGRESS.md#next-queue) aligned. All 37 task IDs, dependencies, dates, roles, five owner sessions and three paired review points remain; Codex independently reviews all Claude-authored code; any Codex-authored code still needs Claude independent review. No self-review or relaxed gates.
- **Queue.** U3.1.1 completed by Claude Developer, removed from queue and recorded in [closed items](docs/plans/CLOSED_ITEMS.md#closed-items-log-since-2026-12-10); row 1 is now Core AUD-01.1.6 + AUD-01.1.2. The Pages rerun [51261587949](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51261587949) had multiplayer success but Launchsite and private-duels still running when checked; no deployment claim. Smoke-test weakness triage remains for the next PM; no new technical issue opened here.
- **Checks.** All 37 U3 IDs and order unchanged; routing schedule checked for no Codex implementation through 4 Jan; seven queue rows and table columns, new links/anchor and fixture path, Claude Graphics role exists, draft whitespace/conflict scan passed. GitHub confirmed only the five planning documents in the records commit and matching blobs. No code suites rerun: documentation only; preceding U3.1.1 verified `pnpm typecheck`, `pnpm test`, `pnpm build` on unchanged code. Older handoffs moved to the December archive.
- **Deployment.** None for this documentation turn (`[skip ci]`).
- **Unresolved.** F3, F4, F7, F6, F8 heavy rooms; OI-8, OI-12 to OI-16, OI-18; Pages rerun as above. No acceptance or hardware checks waived.
- **Next action.** Netcode takes [AUD-01.1.6 + AUD-01.1.2](docs/plans/pending/unity-u3-delivery.md#core-turn-aud-0116-and-aud-0112): `claude --agent netcode --model opus --effort xhigh`.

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
