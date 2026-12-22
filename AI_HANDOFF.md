# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-23 | Record Q221–Q222: row 1 scope, order of OI-12.1 and OI-14.2, status corrections (documentation only) | `AI_HANDOFF.md`, `docs/plans/**`, `docs/OPEN_ISSUES.md`, `docs/handoff-archive/2026-12.md` |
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

### 2026-12-23 — Claude Code (PM) — Q215–Q220 answered A; U3 and NET-03.1 plans amended (AUD-01.1.1.3, AUD-01.1.4, AUD-01.1.5)

- **Commits.** Claim `8d57531` on `0393503`, records `c950756`, then this release. `[skip ci]`, documentation only, **no Pages or Render deployment**.
- **Owner decisions.** Q215–Q220, all A. [Decision log](docs/plans/PROGRESS.md#decision-log-owner-decisions-from-2026-12-14), [questions as asked](docs/plans/PROGRESS.md#questions-q215q220-as-asked). This replaces the open questions in the entry below.
- **Completed.** The accepted text is in the tables of the [U3](docs/plans/pending/unity-u3-delivery.md#amendment-from-the-audit-aud-01113-and-aud-0115) and [NET-03.1](docs/plans/pending/net-03-1-prototype-server.md#amendment-from-the-audit-aud-0114) plans. ADR-0011 and the migration plan carry the Q220 meaning of "2 KB/s per seat". F3, F6, F7 and F8 are [answered in the report](docs/reviews/2026-12-22-codex-audit-01-1.md#response-by-the-authors-of-the-reviewed-work). The review index and the next audit date (2027-01-06) are corrected.
- **Queue.** Eight rows. [Row 1](docs/plans/PROGRESS.md#next-queue) is the Unity turn on the PC checkers and the gate build name. The iPhone run (row 3) waits only for it.
- **PM reading, correct it if wrong.** Q220 is recorded as an average from the start of the race to its finish.
- **Checks.** Links and anchors in the changed files, `git diff --check`; each of the 447 tracked files in `unity/` and `dotnet/` has exactly one owner in U3. Not run: every code suite (documentation only).
- **Unresolved.** All eight findings stay open until their tasks have evidence: F1, F2, F5 (row 1), F3, F4 (row 5), F6, F8 (NET-03.1), F7 (U3.1.2). U2.1-G, U2.0.2.3; OI-8, OI-12 to OI-16, OI-18.
- **Next action.** Unity takes [AUD-01.1.1.2 with AUD-01.1.3 and U2.1-G.2](docs/plans/pending/unity-u2-delivery.md#checker-fixes-from-the-audit-aud-01112-and-aud-0113): `claude --agent unity` (Opus, High).
