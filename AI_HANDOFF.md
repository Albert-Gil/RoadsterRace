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

### 2026-12-23 — Claude Code (PM) — Audit findings sorted (AUD-01.1.1.1); Q215–Q220 open

- **Commits.** Claim `fa8632b` on `559fe45`, records `27ef826` and `17fbd4a`, then this release. `[skip ci]`, documentation only, **no Pages or Render deployment**.
- **Completed.** AUD-01.1 and U2.REV-2 are closed as a review pass; their findings are open. All eight have a [task, role and exit gate](docs/plans/PROGRESS.md#audit-findings-aud-011). Next periodic audit: AUD-01.2, due 2027-01-06.
- **P1.** F1 and F2 (gate checker): AUD-01.1.1.2, Unity. F3 (allocation while racing): AUD-01.1.1.3 sets the boundary, AUD-01.1.6 does the Core work after the gate, so the `335eb28` candidate stays valid. AUD-01.1.1 is complete when AUD-01.1.1.2 is verified and AUD-01.1.1.3 is recorded.
- **P2.** F4: AUD-01.1.2 and [OI-18](docs/OPEN_ISSUES.md). F5: AUD-01.1.3. F6 and F8: AUD-01.1.4, then NET-03.1. F7: AUD-01.1.5, then U3.
- **Proposed, not in force.** Amendments to the [U3](docs/plans/pending/unity-u3-delivery.md#amendment-from-the-audit-aud-01113-and-aud-0115) and [NET-03.1](docs/plans/pending/net-03-1-prototype-server.md#amendment-from-the-audit-aud-0114) plans. The approved text is unchanged. Q189, Q191, Q199, Q209 and Q214 stay as decided.
- **Verified.** The local gate IPA matches the recorded SHA-256 and its evidence says PASS (GitHub's copy expires 2026-12-23 18:13 UTC). Read in the code: the causes of F1 to F5 and the missing owners of F7. In the app code, only the compact checkpoint and the single-car wrapper restore a race. The audit's own measurements were not repeated.
- **Not done, outside the PM's files.** `docs/reviews/README.md` still says AUD-01.1 may start, and the report's response section is still pending; both are in Q215.
- **Checks.** All links and anchors in the changed files, `git diff --check`, finding-to-task trace. Not run: every code suite (documentation only).
- **Unresolved.** [Q215–Q220](docs/plans/PROGRESS.md#questions-q215q220-as-asked); F1 to F8; U2.1-G, U2.0.2.3; OI-8, OI-12 to OI-16, OI-18.
- **Next action.** Owner answers [Q215–Q220](docs/plans/PROGRESS.md#questions-q215q220-as-asked) ("recommended for all" accepts A; only Q215–Q217 hold the gate), then `claude --agent pm` records them (row 1). Meanwhile a Developer can take [OI-14.2](docs/plans/PROGRESS.md#next-queue): `claude --agent developer`.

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
