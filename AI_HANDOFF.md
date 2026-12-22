# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-22 | U3.0: draft the U3 native presentation delivery plan (documentation only) | `docs/plans/pending/unity-u3-delivery.md`, `docs/plans/PROGRESS.md`, `docs/plans/pending/native-unity-migration.md`, `AI_HANDOFF.md`, `docs/handoff-archive/` |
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

### 2026-12-22 — Claude Code (Netcode) — F10 now requires all 80 races (Q194 A)

- **Commits.** Claim `73dda55` on `4fca976`, then this records and release commit (`[skip ci]`). Documentation only, **no Pages or Render deployment**.
- **Owner decision Q194 A.** All 80 corpus races, with the math probe, must match on the iPhone before a Unity or Xcode version change is accepted, and on Android
  IL2CPP before U7 acceptance. [Rule](docs/plans/pending/unity-u2-delivery.md#f10-determinism-rule-u18-accepted-by-the-pm-2026-12-16). This settles the proposal in
  the entry below.
- **Updated:** the U2 plan, migration plan, ADR-0012 regression row, `dotnet/README.md`, NET-02.3.3 report and decision log.
- **Checks.** `git diff --check`, links and anchors in the changed files. Not run: every code suite. Only documentation changed since `4fca976`, whose
  typecheck, tests and build passed.
- **Unresolved.** Unchanged from the entry below.
- **Next action.** PM takes [U3.0](docs/plans/PROGRESS.md#next-queue) (`claude --agent pm`).

### 2026-12-22 — Claude Code (Netcode) — Ordinary floats kept, F10 wording confirmed (NET-02.3.3)

- **Commits.** Claim `aaee902` on `8d25a13`, then this records and release commit (`[skip ci]`). Documentation only, **no Pages or Render deployment**.
- **Completed.** [Determinism report](docs/benchmarks/2026-12-22-net-02-3-3-determinism.md): Linux x64, Linux ARM64, Unity Editor and iPhone 16 Pro Max each match
  80 of 80 races and 194,615 tick hashes, with 0 divergences.
- **Decision.** Ordinary floats are kept (Q-NET-4, Q189 A). No new owner question.
- **F10.** The three obligations are unchanged. The iPhone probe is now run with **Stats › Corpus**, because the U1.6 button is no longer in the app.
- **Verified:** the Linux reports of run `51128184947` (`335eb28`) and the committed Editor export, checked again. **Taken from the record:** the iPhone result; the
  owner keeps the raw export.
- **Limits.** iPad, Android, the Render host and races over 2 laps are not measured. The `335eb28` gate candidate has not run on an iPhone.
- **Proposed (PM and owner):** require all 80 races, not only the math probe, after a Unity or Xcode change and for Android at U7.
- **For other roles, not edited:** `unity/README.md` (U2.1-G section) still says the gate waits for NET-02.3.3 (Unity). ADR-0011 §4 could link the result (PM).
  The PM also removes queue rows 1 to 4.
- **Checks.** `pnpm typecheck`, `pnpm test` (1,815 passed, 19 skipped), `pnpm build`, `git diff --check`, links and anchors in the changed files. Not run: browser,
  duel, `test:legacy`, `dotnet test`, Unity tests (no code change).
- **Unresolved.** U2.1-G still waits for the answers to the AUD-01.1 P0 and P1 findings (Q191 A; audit not before 2026-12-27). Also U2.0.2.3, the optional
  NET-02.2a.5.1.3, OI-8 and OI-12 to OI-16. No independent review of this turn.
- **Next action.** PM takes [U3.0](docs/plans/PROGRESS.md#next-queue) (`claude --agent pm`): draft the U3 plan. Documentation only; U3 code stays blocked by U2.1-G.

### 2026-12-22 — Claude Code (Unity) — iPhone session recorded: 80 of 80 races, 0 divergences (NET-02.3.2.4)

- **Commits.** Claim `900c93d` on `04f2e8a`, then this records and release commit (`[skip ci]`). Documentation only, **no Pages or Render deployment**.
- **Closed.** U2.0.1, U2.2.3, NET-02.3.2.3, NET-02.3.2.4 and NET-02.3.2. [Evidence](docs/plans/pending/unity-u2-evidence.md#owner-iphone-session-verification-2026-12-22).
- **Measured** on the iPhone 16 Pro Max with the `c3f929f` IPA, matched by build GUID:
  - Corpus: 80 of 80 races, 194,615 tick hashes, 195 CPU presses, recomputed from `fixtures/`. Live: 4 of 4 races.
  - Tahoe Live with four cars, 107 s: 59.994 fps shown, p99 16.668 ms, 0 missed frames, main thread p95 5.620 ms, GPU p95 6.145 ms.
  - Thermal state nominal; no memory warning in the diagnostics exports.
- **Owner reported, not measured:** 59.9 fps on screen and no operational problem.
- **To watch at U2.1-G, causes not established:** a 300 ms stall in the Newport replay, render thread p95 of 15.154 ms in the Tahoe replay, a slow 15 s
  replay after the first export, and a 351.5 MiB footprint peak.
- **Owner instruction.** Raw exports are not committed; the plan and queue gates now ask for the checker output and SHA-256 values. The owner keeps the files. The PM
  adds this to the decision log and removes queue rows 1 to 3.
- **Checks.** `corpus-result.mjs` 0 divergences, and `INVALID` on two altered copies; `pnpm typecheck`, `pnpm test` (1,815 passed, 19 skipped), `pnpm build`,
  `git diff --check`, links and anchors in the changed files. Not run: browser, duel, `test:legacy`, `dotnet test`, Unity tests (no code change).
- **Pending physical verification.** U2.0.2.3 and the optional NET-02.2a.5.1.3, which the owner did not report.
- **Unresolved.** NET-02.3.3, U2.1-G, AUD-01.1 with U2.REV-2, OI-8, OI-12 to OI-16. No independent review of this turn.
- **Next action.** Netcode takes [NET-02.3.3](docs/plans/PROGRESS.md#next-queue) (`claude --agent netcode`): record that ordinary floats are kept (Q189 A) and the F10 wording.

### 2026-12-22 — Claude Code (Unity) — Queue row 3: gate checker, launch capture compiled, contact v3 documents

- **Commits.** Claim `01da829` on `d3f8561`, `84c8a58` (U2.0.2.2), `904c4b0` (U2.1-G.1), `335eb28` (GAME-06.3), then this records and release
  commit (`[skip ci]`).
- **Completed.** [Evidence](docs/plans/pending/unity-u2-evidence.md#queue-row-3-verification-2026-12-22).
  - U2.0.2.2: "before main" wording corrected; Xcode compiled the launch capture.
  - U2.1-G.1: `unity/Tools/gate-result.mjs` applies the Q157 limits; [owner steps](unity/README.md#u21-g-gate-run). No app change was needed.
  - GAME-06.3: 20 existing races already cover tick 180; PAR-080, PAR-081, the mode table and the race README corrected.
- **Hosted build.** [Run 51131003302](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51131003302) passed on `335eb28`. IPA `ca4b3c37…f5e50d`,
  50,612,359 bytes, build ID `95cb5762`. It is only a **candidate** gate build.
- **Owner decision Q193 A (this turn).** One checksum in `fixtures/reference/manifest.json`, because the README is hashed with its folder. The PM adds
  it to the decision log and removes queue row 3.
- **Deploys.** The work push redeployed **Pages** ([run 51128184732](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51128184732), success with public
  smoke) and ran the .NET (`51128184947`) and Capacitor (`51128185275`) builds, both success. No change under `src/`. **Render did not
  redeploy.** This commit deploys nothing.
- **Checks.** Gate checker 15/15, first stable frame 8/8, EditMode 143/143, PlayMode 26/26, `dotnet test` 86/86, `test_hybrid.py` 49/49,
  `pnpm typecheck`, `pnpm build`; `pnpm test` 1,834 of 1,834 in the Pages run (locally the 3 manifest failures were fixed and only the fixture tests
  repeated). Not run locally: browser, duel and `test:legacy` suites (no `src/` or `server/` change).
- **Pending physical verification.** U2.0.1, U2.2.3, NET-02.3.2.3, U2.0.2.3 and NET-02.2a.5.1.3. Nothing from this turn has run on an iPhone.
- **Unresolved.** NET-02.3.3, U2.1-G, OI-8, OI-12 to OI-16. The checker has had no independent review; U2.REV-2 does not list it yet (PM).
- **Next action.** Owner: the [iPhone session](unity/README.md#owner-iphone-session-u201-u223-net-0232) with the `c3f929f` IPA, not the new one. Then Unity
  records it (NET-02.3.2.4, `claude --agent unity`).

### 2026-12-22 — Claude Code (PM) — Queue split into seven rows (Q187–Q192 A); handoff archived

- **Commits.** Claim `df92701` on `0d20a7f`, then the edits, this entry and the release in one commit. `[skip ci]`, documentation only,
  **no Pages or Render deployment**.
- **Owner decisions (all A).** Q187 queue and edits, Q188 converted process start for U2.0.2, Q189 floats kept if the iPhone shows 0
  divergences, Q190 one Unity turn for row 3, Q191 gate after the audit's P0 and P1 answers, Q192 draft the U3 plan now.
  [Decision log](docs/plans/PROGRESS.md#decision-log-owner-decisions-from-2026-12-14)
- **Completed.**
  - The [Next queue](docs/plans/PROGRESS.md#next-queue) has one role per row. **Rows 3 and 7 need no phone and can start now.**
  - New IDs: [U2.1-G.1](docs/plans/pending/unity-u2-delivery.md#u21-g1-gate-preparation) (gate checker and owner steps) and U3.0 (U3 plan draft).
  - Closed: NET-02.3.1, NET-02.3.2.1 and .2. The U2.REV-2 scope now covers the Unity host and determinism work of 2026-12-22.
  - OI-12 has its cold-load figures, and the OI-12 to OI-16 handoff links point to the archive. NET-03.1 measures long six-car checkpoints first.
  - DOC-04.5: 12 entries of 2026-12-21 moved word for word to the [December archive](docs/handoff-archive/2026-12.md), links rewritten.
- **Checks.** `pnpm typecheck`, `pnpm test` (1,815 passed, 19 skipped), `pnpm build`, `git diff --check`, and relative links
  and anchors in every changed file. Not run: browser, duel, `test:legacy`, `dotnet test` and Unity (no code change).
- **Pending physical verification.** U2.0.1, U2.2.3, NET-02.3.2.3, U2.0.2.3 and NET-02.2a.5.1.3. No iPhone export of this session was found on the PC.
- **Unresolved.** NET-02.3.3, U2.1-G, OI-8, OI-12 to OI-16. No review is waiting for an answer.
- **Next action.** Unity takes [queue row 3](docs/plans/PROGRESS.md#next-queue) (`claude --agent unity`). In parallel, the owner runs the
  [iPhone session](unity/README.md#owner-iphone-session-u201-u223-net-0232) with the `c3f929f` IPA; it needs no turn.
