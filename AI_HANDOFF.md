# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-22 | U3.0.1: record Q199–Q204 (U3 plan approval) | `docs/plans/**`, `docs/roles/**`, `docs/ai/tool-routing.md`, `docs/unity/PARITY_MATRIX.md`, `AI_HANDOFF.md` |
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

### 2026-12-22 — Claude Code (PM) — U3 delivery plan filed for approval (U3.0)

- **Commits.** Claim `49a5f9f` on `94bb33b`, then the plan, these records and the release in one commit. `[skip ci]`, documentation only,
  **no Pages or Render deployment**.
- **Completed.** [U3 plan](docs/plans/pending/unity-u3-delivery.md), **proposed, not approved**: 36 tasks in six milestones, about 31 agent turns, 5 hosted builds,
  5 iPhone sessions and 3 review points. Newport Solo Race first (Q196 A); iPhone decides and iPad moves to U5 (Q197 A).
- **Findings (verified in the code).**
  - `RaceHost` runs recorded races only, so a playable race needs a new interactive session (U3.1.3).
  - `unity/Tools/newport.mjs` already runs the web's `buildTahoe` in Node. The plan extends that to one baker for all circuits; a Newport pilot must prove it (U3.1.4).
  - The preview's ramp-speed warnings (`src/main.ts:717`) have no parity row. The plan covers them; the matrix was not edited.
- **Assumed.** Fleet and LAX are the heaviest circuits to draw (from their contract size and stacked roads, not measured). VoiceOver support of Unity's UI frameworks was not checked; U3.1.5 does that.
- **Records.** Queue row 1 is now U3.0.1 (owner answers). DOC-04.5: five older entries moved to the [December archive](docs/handoff-archive/2026-12.md), links rewritten.
- **Checks.** Script: all 74 matrix rows targeting U3 have exactly one closing task, and task dependencies exist without loops. `git diff --check`, links and anchors in the changed
  files. Not run: every code suite, because only documentation changed since `94bb33b`.
- **Unresolved.** Q199–Q204. U2.1-G, AUD-01.1 and U2.0.2.3 are unchanged; OI-8 and OI-12 to OI-16 stay open. No independent review of this plan.
- **Next action.** Owner answers [Q199–Q204](docs/plans/pending/unity-u3-delivery.md#owner-decisions); "recommended" accepts option A for all.

### 2026-12-22 — Claude Code (PM) — Queue refreshed to six rows (Q195–Q198 A); handoff archived

- **Commits.** Claim `6e1bfe9` on `73eeadb`, then the edits, this entry and the release in one commit. `[skip ci]`, documentation only,
  **no Pages or Render deployment**.
- **Owner decisions.** The owner answered "approved" to the proposal; recorded as A, the recommended option, for all four.
  Q195 queue and record edits, Q196 U3 starts with one complete Solo Race on Newport Island, Q197 the iPhone decides U3 and the physical iPad check
  moves to U5, Q198 a NET-03.1 plan may follow U3.0. [Decision log](docs/plans/PROGRESS.md#decision-log-owner-decisions-from-2026-12-14)
- **Completed.**
  - The four finished rows left the [Next queue](docs/plans/PROGRESS.md#next-queue). **Only U3.0 can start before 2026-12-27.**
  - New IDs: AUD-01.1.1 (answers to the audit's P0 and P1 findings), [U2.1-G.2](docs/plans/pending/unity-u2-delivery.md#determinism-evidence-unity-integration-gate)
    (name the gate build) and U2.1-G.3 (record the result). U2.1-G itself is now only the owner's run.
  - The audit scope adds the gate checker, the NET-02.3.3 conclusion and the unexplained iPhone readings.
  - Recorded Q193 A and the instruction not to commit raw exports. ADR-0011 has the determinism result, and the migration plan has the current U2 prerequisites.
  - DOC-04.5: 11 entries of 2026-12-21 and 2026-12-22 moved to the [December archive](docs/handoff-archive/2026-12.md), links rewritten.
- **Verified.** The `335eb28` candidate gate IPA is on the owner's PC with the recorded SHA-256, so the GitHub copy may expire.
- **For Unity, not edited:** `unity/README.md` still says the gate waits for NET-02.3.3; U2.1-G.2 corrects it.
- **Checks.** `pnpm typecheck`, `pnpm test` (1,815 passed, 19 skipped), `pnpm build`, `git diff --check`, links and anchors in the changed files.
  Not run: browser, duel, `test:legacy`, `dotnet test`, Unity tests (no code change).
- **Pending physical verification.** U2.0.2.3, U2.1-G and the optional NET-02.2a.5.1.3.
- **Unresolved.** OI-8, OI-12 to OI-16. No review is waiting for an answer.
- **Next action.** PM takes [U3.0](docs/plans/PROGRESS.md#next-queue) (`claude --agent pm`): draft the U3 plan under Q196 A and Q197 A.
