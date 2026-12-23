# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (Netcode) | 2026-12-23 | AUD-01.1.6, AUD-01.1.6.1 and AUD-01.1.2: Core turn (F3, F4) | `unity/Assets/RoadsterRace/Core/**`, `unity/Assets/RoadsterRace/Tests/EditMode/RaceAllocationTests.cs`, `dotnet/**`, `docs/**` for the records |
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
