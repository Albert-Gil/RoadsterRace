# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-23 | DOC-04.6: shorten the files every session reads (owner request); text moves only | `AI_HANDOFF.md`, `docs/handoff-archive/2026-12.md`, `docs/plans/PROGRESS.md`, `docs/plans/DECISIONS.md`, `docs/plans/CLOSED_ITEMS.md` |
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
