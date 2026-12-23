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
