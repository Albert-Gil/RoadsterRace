# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-23 | AUD-01.1.1.1: sort the AUD-01.1 findings (documentation only) | `AI_HANDOFF.md`, `docs/handoff-archive/**`, `docs/plans/**`, `docs/OPEN_ISSUES.md` |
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

### 2026-12-22 — Codex (Reviewer) — AUD-01.1 and U2.REV-2 deep audit filed

- **Commits.** Claim `6971e5e` on GitHub `4064152`, [indexed report](docs/reviews/2026-12-22-codex-audit-01-1.md) `94802e6`, then this release. Documentation only, `[skip ci]`, no Pages, Render or IPA deployment.
- **Verdict.** No P0. Three P1 findings on incomplete race evidence, gate validity and U3 allocation scope. Five P2 findings on Solo restore, vector checks, bandwidth, ownership and room isolation. Keep Q189 and candidate A, amend U3 and qualify the NET-03.1 measurements. OI-14.1 supported. Next periodic audit due 2027-01-06.
- **Checks.** Typecheck, unit (1,815 passed, 19 skipped), build, targeted D3D11 Playwright and stall probes, .NET 86, Windows replay 80/80 and all four controls, pack check, Editor export against MathProbe, Node 23, hybrid 49, candidate SHA-256, GitHub CI, links and diff checks passed. Additional probes found the reported gaps. LAX fixture present. Restored a missing ignored Babylon declaration from verified local cache after dependency read failures.
- **Routing.** Advertised skills and plugin/connector/MCP discovery checked. Manually applied plugin-management, using-unity, unity-cli and Playwright. Git/gh, Unity CLI, .NET, Node, Python, pnpm and Chrome invoked. No running Editor or standalone playwright-cli. Used committed Unity evidence and pinned local Playwright. No new Editor, device, Xcode, full browser, duel, legacy or hosted load runs. Details in report.
- **Open.** Author responses, allocation boundary, integration permissions and traffic definition. Q191/Q199/Q209 waits remain. U2.1-G.2, U2.0.2.3, U2.1-G and U2.1-G.3 pending. [OI-8 and OI-12 through OI-16](docs/OPEN_ISSUES.md) remain tracked, including Q214.
- **One next action.** [AUD-01.1.1.1](docs/plans/PROGRESS.md#next-queue) · PM · Claude Code Opus High · `claude --agent pm`. Route all findings and take the two plan verdicts to the owner.

### 2026-12-22 — Claude Code (Developer) — OI-14.2 and OI-12.1 approved and queued (Q214)

- **Commits.** Claim `0547b87` on `792fc9f`, then these records and the release in one commit. `[skip ci]`, documentation only, **no Pages or Render deployment**.
- **Owner decision.** Q214: both proposed fixes are approved. [Decision log](docs/plans/PROGRESS.md#decision-log-owner-decisions-from-2026-12-14)
- **Queue.** OI-14.2 is row 9 and OI-12.1 row 10, one file each. They depend on nothing and can be taken whenever nobody holds the turn. The audit stays row 1, and rows 1 to 8 are unchanged. Neither fix is started.
- **Checks.** Links and anchors in the changed files, `git diff --check`. Not run: every code suite (documentation only).
- **Unresolved.** `fixtures/net/query-vectors/lax.json` is still missing in the owner's folder; restore it before running tests (command in the OI-14.1 entry below). AUD-01.1, U2.1-G, U2.0.2.3, OI-8, OI-13, OI-15, OI-16.
- **Next action.** Owner starts the audit (command in the next entry), or, before it takes the turn, a Developer session for [OI-14.2](docs/plans/PROGRESS.md#next-queue): `claude --agent developer`.

### 2026-12-22 — Claude Code (PM) — Independent deep audit may start now (Q212, Q213 A)

- **Commits.** Claim `69dfee9` on `5f1d5e8`, then these records and the release in one commit. `[skip ci]`, documentation only, **no Pages or Render deployment**.
- **Owner decisions.** Q212: the audit no longer waits for 2026-12-27. Q213 A: the queue below, and one-off permission for `docs/reviews/README.md`. [Decision log](docs/plans/PROGRESS.md#decision-log-owner-decisions-from-2026-12-14)
- **Queue.** Row 1 is AUD-01.1 with U2.REV-2 (Reviewer); its scope adds the OI-14.1 diagnosis. Row 2 is new: AUD-01.1.1.1, a PM turn that sorts the findings. The optional OI-14.1.1 moves to row 8. The waits in Q191 A, Q199 A and Q209 A are unchanged.
- **Records corrected.** The start date in the [audit policy](docs/reviews/README.md#periodic-deep-audits); the index line of the 2026-12-15 architecture audit, answered on 2026-12-16; two lines that still showed B32.3 as waiting for a phone check.
- **Before checks in the owner's folder.** `fixtures/net/query-vectors/lax.json` is still missing there (cause unknown, see the next entry). It is intact on `main`. Restore it before running tests, or the audit may report a false failure: `git restore fixtures/net/query-vectors/lax.json`.
- **Checks.** Links and anchors in the changed files, `git diff --check`, launcher dry run for AUD-01.1. Not run: every code suite (documentation only).
- **Unresolved.** Owner approval of the proposed [OI-14.2 and OI-12.1](docs/OPEN_ISSUES.md); U2.1-G, U2.0.2.3, OI-8, OI-13, OI-15, OI-16.
- **Next action.** Owner starts the Reviewer: `.\tools\launch-codex.ps1 -Agent reviewer -Task AUD-01.1 -Model gpt-6.3-astra -Effort high`.
