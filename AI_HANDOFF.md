# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-21 | Queue consolidation (Q174–Q177), DOC-04.5 handoff archive | `AI_HANDOFF.md`, `docs/handoff-archive/2026-12.md`, `docs/plans/PROGRESS.md`, `docs/plans/pending/unity-u2-delivery.md`, `docs/plans/pending/early-lift-closure.md` |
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

### 2026-12-21 — Claude Code (Netcode) — NET-02.2a.5.1.1 early-lift closure (OI-17)

- **Commits.** Claim `ae397ad` on `c09a00b`, fix and fixtures `f60b907`, evidence and status `dc13b80`, then this
  release. **The push deployed both services:** Pages run 50817475748 (browser, duel, verify, deploy and public-smoke
  all green), and Render redeployed because the bundled `src/core` changed. `/health` reports revision `dc13b80`,
  contract `b45e869606734e2a5d8593a50311b57a`, compiler 21, protocol 13. Live Private Duels ended at that moment.
- **Completed.** An early-lift closing step over 32 m now closes the lap with at most 40 m of road left. With more
  road left the lap is rejected as "Complete one lap…". Recorded gaps stay "Part of your line is missing". The change
  is the same in the web compiler, the room server and C# `Route/**`.
  - Road left is the lap-progress projection followed along the stroke (`roadLeftToLine`). The nearest-only form
    jumped to another leg for off-road lifts on LAX and LA nights.
  - Compiler 21 kept (Q169 A): 332 of 335 compiles are identical and no accepted line changed. The only changes are
    the three curved-gate `lift-too-early` messages (PAR-072 closed). The 90 CPU routes are also byte-identical.
  - The Launchsite prefixes 440/444/448/451/452 give the plan's table in TypeScript and C#.
  - U0.4 adds `lift-road-35/40/41` (193 cases). The Q146 vectors are regenerated. AGENTS.md wording per Q171, OI-17
    deleted. [Evidence](docs/plans/pending/unity-u2-evidence.md#net-022a511-verification-2026-12-21)
- **Checks.**
  - Local: `pnpm typecheck`, `pnpm test` (1,799 passed, 19 skipped), `pnpm build`, `pnpm test:legacy` (30/30 match
    HEAD), `dotnet test -c Release` (63 passed), and both vector generators in verify mode.
  - Duels, local: `pnpm duel:build`, then the full duel suite in shards: 31 passed, 3 Radio specs skipped.
  - Browser drawing specs: **not run locally** (OI-12: on this PC the dev server took over 9 min per page load, with
    the timings recorded in the OI-12 row). By the owner's choice they ran in CI before the deploy, and all four
    browser groups passed.
- **Unresolved.** OI-12 (local browser specs). NET-02.2a.5.1.3 iPhone check pending (optional, not a release gate).
- **Next action.** Codex Reviewer takes NET-02.2a.5.1.2:
  [review task](docs/plans/pending/early-lift-closure.md#tasks).

### 2026-12-21 — ChatGPT/Codex (Developer) — NET-02.5.1 CPU fixtures validated

- **Commits.** Claim `86b5f42` on `c4e43b8`, fixtures and evidence `88e8c09`, historical manifest scope `9c17744`,
  then this release. The fixture and recorder paths trigger Pages verification and deployment and the Capacitor IPA
  workflow on push. The room server release inputs are unchanged.
- **Completed.** Recorded 90 Q146 routes from computer v4 across all ten native-realized canonical circuits, all three
  CPU drivers and all three difficulties, with seed `20261213`. Reproduced all eleven file hashes and checked the
  stored routes against the expected matrix. Historical fixtures and runtime source match the base revision.
  [U2 verification](docs/plans/pending/unity-u2-evidence.md#net-0251-verification-2026-12-21)
- **Checks.** `pnpm typecheck`, `pnpm test` (156 files and 1,792 tests passed, 1 file and 19 tests skipped), `pnpm build`,
  recorder typecheck, `pnpm test:legacy` (30/30), fixture coverage and reproduction, `git diff --check` and the
  targeted Solo Race Chromium test passed. The browser test's first attempt
  timed out during page load and passed on retry. The first unit run identified the missing U2 manifest exclusion.
  With the CPU directory excluded alongside the other U2 fixture sets, all nine manifest tests passed and the
  historical manifest's bytes were preserved.
- **Limits.** Broader browser and duel suites, C# parity and device tests were outside this fixture task. C# CPU
  planner and Solo race parity remain NET-02.5.2 and NET-02.5.3. [OI-17](docs/OPEN_ISSUES.md) remains open.
- **Next action.** Netcode takes NET-02.2a.5.1.1. [Approved OI-17 fix](docs/plans/pending/early-lift-closure.md#tasks)

### 2026-12-21 — Claude Code (PM) — GAME-06.5 status row corrected

- **Commits.** Claim `8ba7672` on `dff2389`, then the fix, this entry and the release in one commit. `[skip ci]`, docs only, **no Pages
  or Render deployment**.
- **Completed.** In the [GAME-06.5 plan](docs/plans/pending/starting-ghost-duration.md) table, the GAME-06.5 row no longer
  says "F2/F3 await GAME-06.5.2". It now says they were answered and closed by GAME-06.5.2 (`fffc2c1`) and links the
  closure section. The owner asked for this fix after the previous record turn. No other text changed; the GAME-06.5.1
  closure keeps its historical "next item" line.
- **Checks run.** `pnpm typecheck`, `pnpm test` (156 files and 1,792 tests passed, 1 file and 19 tests skipped) and
  `pnpm build` passed; `git diff --check` passed; the new `#game-0652-closure-2026-12-21-pm` anchor matches the heading.
- **Checks not run.** Browser and duel suites and `pnpm test:legacy`. No source changed.
- **Not done.** DOC-04.5 archiving is still left for the next queue refresh.
- **Open.** OI-12/13/14 unchanged; GAME-06.3 stays with U2; GAME-06.5.3 (F4) stays deferred under Q164 A.
- **Next action.** Developer takes queue row 1, NET-02.5.1
  ([U2 plan](docs/plans/pending/unity-u2-delivery.md#net-022b--multi-car-then-cpu-rules-checkpoints)).

### 2026-12-21 — Claude Code (PM) — GAME-06.5.2 recorded; NET-02.5.1 is next

- **Commits.** Claim `e804759` on `7a040d8`, record `f57be18`, then this release. All `[skip ci]`, docs only, **no Pages or
  Render deployment**.
- **Completed.** Verified GAME-06.5.2 and recorded its
  [closure](docs/plans/pending/starting-ghost-duration.md#game-0652-closure-2026-12-21-pm). `fffc2c1` touches only the
  approved specs, `tests/browser/ui.ts` diagnostics, the Q164 A Tahoe rider, the plan and the review: no `src/`,
  `server/`, fixture or timeout changes. F3 is non-vacuous: a user pause asserts a positive remainder equal to
  `ghostStartSeconds - race.time`, then expects an unchanged snapshot after 300 ms. Tahoe assertions are kept and
  tightened (resumed rounds equal the first six). The
  [F2/F3 responses](docs/reviews/2026-12-16-claude-game-06.md#response-by-the-authors-of-the-reviewed-work) are in;
  F4 stays pending. Next queue: GAME-06.5.2 removed, NET-02.5.1 (unblocked since U2.R.2) is row 1, rows moved up one,
  the AUD-01.1 "row 4" reference is now "row 3", and the GAME-06 status line and Closed-items log are updated. Four rows.
- **Evidence.** The local `artifacts/` files are ignored by Git: `lax-v5/gameplay.webm` and
  `snowy-tahoe/multiplayer-tour-report.json` (finished, 10 new rounds, 6 resumed rounds matching the first six).
  The release push `7a040d8` is green: Pages run 50743385024 (`deploy` and `public-smoke` passed) and the iOS
  unsigned IPA run 50743384729.
- **Checks run.** On `f57be18`: `pnpm typecheck`, `pnpm test` (156 files and 1,792 tests passed, 1 file and 19 tests
  skipped) and `pnpm build` passed. `git diff --check` passed. A scratch link-and-anchor check of `PROGRESS.md`,
  the plan, the review and this file found 328 links and 0 problems.
- **Checks not run.** Browser suites (the Developer's 15 passes on warmed Vite are the record), duel suites and
  `pnpm test:legacy`. No source changed in this turn.
- **Not done.** DOC-04.5 archiving is left for the next queue refresh, as in the previous record turn. The claimed
  archive file was not edited.
- **Open.** OI-12 (cold Vite over 180 s, seen again), OI-13 (cause still unknown; the new diagnostics would capture
  it) and OI-14 are unchanged. GAME-06.3 stays with U2, and GAME-06.5.3 (F4) stays deferred under Q164 A.
- **Next action.** Developer takes queue row 1, NET-02.5.1: CPU route fixtures for all ten circuits and three drivers
  ([U2 plan](docs/plans/pending/unity-u2-delivery.md#net-022b--multi-car-then-cpu-rules-checkpoints)).

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
git pull --ff-only origin main
.\tools\launch-codex.ps1 -Agent developer -Task NET-02.5.1
```

### 2026-12-21 — Codex (Developer) — GAME-06.5.2 browser checks verified

- **Commits.** Claim `bbda7fd`, browser tests and evidence `fffc2c1`, then this release. The test and release commits
  publish together. This push starts the Pages verification and deployment workflow and the unsigned iOS test build.
  The Render server contract is unchanged.
- **Completed.** [F2 and F3 responses](docs/reviews/2026-12-16-claude-game-06.md#response-by-the-authors-of-the-reviewed-work).
  The racing specs use `REAL_SPEED` and failed phase waits report the available pause reason. The Solo Race spec
  observed a user pause inside the active three-second ghost window, verified that both clocks froze for 300 ms, and
  checked expiry and restart. Tahoe finished four drivers and resumed the exact six saved rounds.
- **Checks.** All 15 targeted browser cases passed, including Fleet, all nine LAX cases, the multiplayer ghost/rematch
  reference, Roadster Model and the Tahoe rider. `pnpm typecheck`, `pnpm test` (1,792 passed, 19 skipped), `pnpm build`,
  `pnpm test:legacy` (30 fixtures match HEAD) and `git diff --check` passed. Cold startups hit the 180 s limit. The pass
  used warmed Vite with file watching disabled, Chrome D3D11 and one worker. LAX solo recorded video with Playwright
  ffmpeg. Local duel and physical-device tests were not run.
  [Verification and environment](docs/plans/pending/starting-ghost-duration.md#game-0652-verification-2026-12-21-developer).
- **Open.** OI-12/13/14 remain open. GAME-06.3 remains with U2. GAME-06.5.3 (F4) stays deferred under Q164 A.
- **Next action.** PM records GAME-06.5.2 completion and advances the [Next queue](docs/plans/PROGRESS.md#next-queue)
  to NET-02.5.1.

### 2026-12-21 — Claude Code (PM) — GAME-06.5.1 recorded; GAME-06.5.2 is next

- **Commits.** Claim `48ce950` on `ca98009`, record `624c7ea`, then this release. All `[skip ci]`, docs only, **no Pages or
  Render deployment**.
- **Completed.** Verified GAME-06.5.1 and recorded its
  [closure](docs/plans/pending/starting-ghost-duration.md#game-0651-closure-2026-12-21-pm). F1: in `fd0e957`, both
  passages now say 3 s/contact v3. They match `AGENTS.md` and `CONTACT_RULES` (`version: 3`, `ghostStartSeconds: 3`).
  The commit touches only those two lines and the F1 response; F2–F4 stay pending. Launcher: `4550840` changes only
  `tools/launch-codex.ps1` (BOM plus task-ID pattern, per Q165 B). The GAME-06.5 task row, the queue preamble and the
  Closed-items log are updated. GAME-06.5.1 left the Next queue, rows 2–6 moved up one, and the live "row 4" and "row 5"
  references were updated. Five rows.
- **Findings (verified).** Remaining five-second wording is historical or unrelated, and was not edited:
  - the rules-17 verification paragraph and the browser-check bullet in `CAR_SIZE_AND_AERO.md`;
  - the B35.3 "final window" in `PRIVATE_DUELS.md:54`;
  - PAR-080/PAR-081, still under GAME-06.3.
- **Checks run.**
  - `git diff --check`, and the diffs of `fd0e957`, `4550840` and this turn.
  - Targeted search of current docs for five-second wording, and for inbound links to the old title anchor (none outside
    the frozen `artifacts/` snapshot).
  - Windows PowerShell 5.1 parse of the launcher: 0 errors. `U2.R.4` and `GAME-06.5.1` match the new pattern.
  - A scratch link-and-anchor check of `PROGRESS.md`, the plan, the review and this file: 318 links, 0 problems.
- **Checks not run.** `pnpm typecheck`, `pnpm test` and `pnpm build`, browser and duel suites, and `pnpm test:legacy`.
  No source changed in this turn or in the commits it verifies.
- **Not done.** DOC-04.5 archiving of entries older than the previous PM refresh is left for the next queue refresh;
  this narrow record turn did not claim the archive.
- **Open.** GAME-06.3 (Unity parity wording), OI-12/13/14, and F2/F3 under GAME-06.5.2. F4 is deferred as GAME-06.5.3
  (Q164 A).
- **Next action.** Developer takes queue row 1, GAME-06.5.2: the F2/F3 browser-test corrections with the Tahoe rider,
  per the [approved follow-up](docs/plans/pending/starting-ghost-duration.md#game-065-follow-up-plan-2026-12-16).

### 2026-12-21 — Codex (Developer) — GAME-06.5.1 starting-ghost wording

- **Commits.** Claim `c4cdcda` on `1e5cf05`, docs and F1 response `fd0e957`, Q165 B launcher edit `4550840`, then this
  release. All `[skip ci]` per the approved no-deployment gate for this turn (Pages, Render and iOS).
- **Completed.** The [Private Duels binding rule](docs/PRIVATE_DUELS.md#binding-rules-moved-from-agentsmd-2026-12-13)
  and [car and aero title](docs/CAR_SIZE_AND_AERO.md) state the shared three-second starting ghost and contact rules v3.
  Historical five-second references are preserved. [F1 author response](docs/reviews/2026-12-16-claude-game-06.md#response-by-the-authors-of-the-reviewed-work).
  The existing launcher edit was committed by itself. Its working-copy bytes and staged content matched the original edit.
- **Checks.** Read both passages against `AGENTS.md` and `CONTACT_RULES`, searched for contradictory current wording
  and old title anchors, ran `git diff --check`, and parsed the launcher in Windows PowerShell 5.1 with zero errors.
  Reused `c491fbb` evidence for `pnpm typecheck`, `pnpm test` (156 files, 1792 passed, 19 skipped), and `pnpm build`.
  This turn did not rerun those checks, browser or duel suites, `pnpm test:legacy`, hardware checks, or an interactive
  launcher run. The changes cover documentation and local tooling.
- **Open.** GAME-06.3 still tracks the Unity parity wording (PAR-080, PAR-081 and the mode table). F2/F3 and OI-12/13/14
  stay open for GAME-06.5.2. F4 remains deferred under Q164 A pending OI-8 capacity or Render cost.
- **Next action.** PM records GAME-06.5.1 completion and advances the queue to GAME-06.5.2 in the
  [approved follow-up](docs/plans/pending/starting-ghost-duration.md#game-065-follow-up-plan-2026-12-16).

### 2026-12-21 — Claude Code (Netcode) — Q149 answered: Option A, contact v3 with 3 s (Q173 A)

- **Commits.** Claim `97aaf2b` on `541d5bc`, record `d2db868`, then this release. All `[skip ci]`, docs only, **no Pages or
  Render deployment**. The `tools/launch-codex.ps1` edit is untouched (Q165 B).
- **Completed.** The owner answered the [Q149 memo](docs/benchmarks/2026-12-21-net-02-2b-1-q149-memo.md) with Option A:
  contact rules v3 with the 3 s (180-tick) starting ghost, as shipped. Recorded as Q173 A in the
  [U2 plan](docs/plans/pending/unity-u2-delivery.md#standing-decisions-preserved-not-reopened) (Q149 text, NET-02.2b.1 closed,
  NET-02.2b.2 unblocked), the PROGRESS decision and closed-items logs, and the memo status. Row 1 left the Next queue and
  rows 2–7 moved up one (the live "row 4" and "row 5" references were updated; historical log entries keep their old numbers).
- **Scope note.** The files are plan docs normally owned by the PM; this was the exit gate of my own item and was claimed
  explicitly. No source, fixture, server or Unity file changed.
- **Not decided.** The optional "A-param" loader in the memo (version and ghost seconds as data, to replay the `ref-u0` v2
  corpus) was not part of the answer, so it is not adopted. NET-02.2b.2 may ask the owner. Rule for that turn: compute the
  ghost clock as `tick * dt`, so contacts first apply at tick 180, substep 0.
- **Follow-up (Unity role, GAME-06.3), not done.** `docs/unity/PARITY_MATRIX.md` PAR-080, PAR-081 and the mode table (line 189)
  still say contact v2 and a five-second ghost.
- **Checks.** Links and anchors in the three changed docs, `git diff --check`. Code checks reused from the earlier turn
  (typecheck, 156 files / 1792 tests, build, all green at `c491fbb`; nothing but docs changed since). Not run: duel
  suites, browser suites, `pnpm test:legacy` (no source change).
- **Open.** Q-NET-4, NET-02.3.2/F10, U2.0.1/.2, U2.1-G, OI-16, OI-17.
- **Next action.** Queue row 1: Developer (Codex CLI, GPT-6.2 Sol High) takes GAME-06.5.1
  ([plan](docs/plans/pending/starting-ghost-duration.md#game-065-follow-up-plan-2026-12-16)); the Netcode path continues at
  row 4 (NET-02.2a.5.1.1, OI-17) and then NET-02.2b.2.

### 2026-12-21 — Claude Code (Netcode) — NET-02.2b.1: Q149 decision memo filed, owner decision pending

- **Commits.** Claim `e521fb0` on `c491fbb`, memo `ea7612f`, then this release. All `[skip ci]`, docs only: **no Pages or
  Render deployment** (no `src/**`, `server/**` or fixture change). The `tools/launch-codex.ps1` edit is untouched (Q165 B).
- **Completed.** [Q149 memo](docs/benchmarks/2026-12-21-net-02-2b-1-q149-memo.md) with three options and a trade-off table.
  It chooses and recommends nothing. A: contact v3, 3 s (as shipped). B: contact v2, 5 s (`ref-u0`). C: a new revision
  decided now. Index line in `docs/benchmarks/README.md`; U2 NET-02.2b.1 row and PROGRESS row 1 say "memo filed, decision
  pending".
- **Findings (verified at HEAD and tag `ref-u0`).**
  - v2 and v3 differ in one constant line (`ghostStartSeconds` 5 → 3, `version` 2 → 3); stepping, contact and local-race
    code are identical, so a C# port needs the same code for either.
  - Same lines, different races: of the 36 multi-car races in both corpora, 33 change length (e.g. `canyon-south-rim-2p-1l`
    3085 → 3929 ticks); contacts 405 → 536. A v2 fixture cannot verify a v3 port or the reverse.
  - Contacts first apply at tick 180, substep 0, because `time = tick * dt` is multiplied. Accumulating `dt` would flip
    one substep late (2.9999999999999942 at tick 180). NET-02.2b.2 must use `tick * dt`.
  - B or C means reversing or redoing GAME-06: `DUEL_PROTOCOL` 14, Render redeploy, saved series and tournaments rejected,
    five fixture sets, prediction-gate remeasure (3 s moved the first own-car collision from tick 720 to 325).
  - `docs/unity/PARITY_MATRIX.md` still says contact v2 and a five-second ghost (PAR-080, PAR-081, line 189). That is
    GAME-06.3 scope (Unity), not edited here.
- **Owner decision pending (proposed Q173).** Pick A, B or C, and whether to take the optional A-param loader (version and
  ghost seconds as data, so the `ref-u0` v2 corpus can also be replayed). Only NET-02.2b.2 onward waits on it.
- **Not measured.** How far native-math historical multi-car races differ from the Q146 twin (the NET-02.2b.4 re-record finds
  out); B and C costs come from the GAME-06 precedent, not a rehearsal. The live Render service was not contacted.
- **Checks run.** `pnpm typecheck` pass; `pnpm test` 156 files, 1792 passed, 19 skipped, 0 failed; `pnpm build` pass
  (all by the test-runner helper); memo reproduce commands re-run with the expected output; links and anchors in the four
  changed docs; `git diff --check`. **Not run:** duel suites and `pnpm duel:build` (nothing under `server/` or `src/duels/`
  changed), browser suites, `pnpm test:legacy` (no source change).
- **Next action.** PM: record the owner's Q149 answer as Q173 in the plan, U2 row and PROGRESS (and, for A, queue the
  PARITY_MATRIX correction under GAME-06.3). Then NET-02.2b.2 is unblocked. The next queue row after that is 2, GAME-06.5.1
  (Developer, Codex): `docs/plans/PROGRESS.md#next-queue`.

### 2026-12-21 — Claude Code (PM) — NET-02.2a.5.1 plan approved (Q169–Q172 A)

- **Commits.** Claim `cfe9d75` on `af6133c`, approval record `666b357`, then this release. All `[skip ci]`, docs only, no
  deployment. The `tools/launch-codex.ps1` edit is untouched (Q165 B).
- **Completed.** The owner approved the [plan](docs/plans/pending/early-lift-closure.md) with the recommended answers.
  Q169 A keep compiler 21, gated on byte-identical output for every currently accepted line. Q170 A add 35/40/41 m U0.4
  cases. Q171 A the drafted AGENTS.md wording. Q172 A one Netcode turn with one-off permission for the listed
  Developer files, the C# route port and `dotnet/**`. Recorded in the plan, U2 row, OI-17 and the PROGRESS decision log.
  The plan row left the queue; NET-02.2a.5.1.1 is row 5.
- **Checks.** Links and anchors in changed docs, `git diff --check`. Code checks reused from `121a9c1` (no code changed).
- **Open.** Q149, NET-02.3.2/F10, Q-NET-4, U2.0.1/.2, U2.1-G, OI-16, OI-17.
- **Next action.** Queue row 1: Netcode (Claude Code, Sonnet High) writes the NET-02.2b.1 Q149 memo
  ([U2 plan](docs/plans/pending/unity-u2-delivery.md#net-022b--multi-car-then-cpu-rules-checkpoints)); start with
  `claude --agent netcode`.

### 2026-12-21 — Claude Code (PM) — NET-02.2a.5.1 plan drafted

- **Commits.** Claim `0aab1e2` on `19ba676`, [plan](docs/plans/pending/early-lift-closure.md) and links `fd533f8`, then this release. All
  `[skip ci]`, docs only, no deployment. The `tools/launch-codex.ps1` edit is untouched (Q165 B).
- **Completed.** Proposed plan for [OI-17](docs/OPEN_ISSUES.md): 40 m measured as road left to drive (Q160 A); only the
  synthetic closing step over 32 m changes (exempt at 40 m or less of road left, otherwise "Complete one lap…"), so every
  line accepted today compiles identically. Code facts verified by the explore helper: the 40 m is measured along the gate
  axis today (`start-finish.ts` `trimDrawing`), the 32 m step check is in `route.ts`, and the room server compiles with the
  same `compileRoute`. The server release contract hashes bundled `src/core`, so a compiler change redeploys Render
  before Pages publishes, with no `server/` edit.
- **Owner questions.** Q169 keep compiler 21 (recommended) or bump to 22 (invalidates records, tours, series, Speed Cup
  runs); Q170 extend U0.4 fixtures with 35/40/41 m cases (recommended); Q171 AGENTS.md wording; Q172 one Netcode turn
  with one-off `src/core`/tests/tools permission (recommended) or a Developer then Netcode split.
- **Checks.** Relative links and anchors in changed docs, `git diff --check`. typecheck, test and build reused from
  `121a9c1` (no code changed since). **Not run:** browser, duel, legacy, .NET (plan only).
- **Open.** Q149, Q169–Q172, NET-02.3.2/F10, Q-NET-4, U2.0.1/.2, U2.1-G, OI-16, OI-17.
- **Next action.** Owner answers Q169–Q172 in the [plan](docs/plans/pending/early-lift-closure.md#owner-decisions-needed);
  then Netcode (Claude Code, Opus High) takes NET-02.2b.1 (queue row 2) or, once approved, NET-02.2a.5.1.1.

### 2026-12-21 — Claude Code (PM) — Queue refresh, DOC-04 documentation slimming, DASH-01.1

- **Commits.** Claim `023af1c` on `6ba1bfe`; queue refresh `22d7836`; handoff archive `1cbc6f0`; DASH-01.1 `2e7a2b1`;
  DOC-04.1 `3b770da`; DOC-04.2 `1a88661`; DOC-04.3/.5 record `9a5edee`; DOC-04.4 `121a9c1`; then this release. One push;
  the head is `[skip ci]`, so no Pages, IPA or Render run (docs plus the deleted `tools/dashboard/`, not in the release tree).
  The uncommitted `tools/launch-codex.ps1` edit is untouched (Q165 B: GAME-06.5.1 commits it).
- **Queue refresh (Q161–Q166, owner chose the recommended options).** NET-02.2a.5–.8 closed, NET-02.2a validated and
  U2.REV-1 closed. NET-02.2a.5 closed without a re-check (Q161 A). The new queue starts with the NET-02.2a.5.1 plan (PM), then
  the Q149 memo, the approved GAME-06.5.1 and .2 (Q164 A; .3 deferred behind OI-8), CPU fixtures NET-02.5.1, the
  NET-02.2a.5.1 fix before NET-02.2b.2 (Q162 A) and AUD-01.1 from 2026-12-27 (Q163 A). Handoff entries 2026-12-15 to 12-17
  archived (Q166 A). [Queue](docs/plans/PROGRESS.md#next-queue).
- **DOC-04 (Q167 A, Q168 A; owner asked for it in this session; claim scope widened by that instruction, not republished
  before the edits).** Word-for-word moves for token efficiency:
  - DOC-04.1: PROGRESS.md section above the queue table went from about 30 KB to 7 KB.
  - DOC-04.2: U2 plan went from 78 KB to 26 KB, with records in [unity-u2-evidence.md](docs/plans/pending/unity-u2-evidence.md).
    58 inbound links were rewritten (reviews and archive edited for links only).
  - DOC-04.4: the owner reviewed the list. AGENTS.md went from 31.7 KB to 26.5 KB; 12 paragraphs moved to 2026-12-21
    binding sections in six docs, and a diff confirms identical text.
  - DOC-04.3 found no plan safe to archive cheaply (reasons in the PROGRESS decision log).
  - DOC-04.5 added the handoff-archiving step to `docs/roles/pm.md`.
  - Handoff went from 180 KB to 54 KB. Over 40 older broken links were repaired.
- **DASH-01.1 (owner instruction).** `tools/dashboard/` deleted; nothing else ran it. [Record](docs/plans/archive/local-dashboard.md).
- **Checks run.** `pnpm typecheck`, `pnpm test` (1,792 passed, 19 skipped), `pnpm build` on the final tree; `git diff --check`;
  relative links and anchors in every changed doc (no new breaks; GitHub `#L` line links checked by content).
  **Not run:** legacy, browser, duel, .NET and device checks (no code, rules or fixture change).
- **Open.** Q149, NET-02.3.2/F10, Q-NET-4, U2.0.1/.2, U2.1-G, OI-16, OI-17.
- **Next action.** PM (Claude Code, Opus High) drafts the
  [NET-02.2a.5.1 plan](docs/plans/pending/unity-u2-delivery.md#net-022a--single-car) for owner approval (queue row 1).

### 2026-12-21 — Claude Code (Netcode) — NET-02.2a.5 F1 early-lift response

- **Commits.** Claim `326286d` on `e0dd6c6`, [response](docs/reviews/2026-12-18-codex-net-02-2a-5.md#response-by-the-author-of-the-reviewed-work)
  and records `18a38ab`, then this release. All `[skip ci]`. Documentation only, no deployment. The existing
  `tools/launch-codex.ps1` edit is untouched and uncommitted.
- **Completed.** F1 reproduced identically in `compileRoute` and `RouteCompiler.Compile`. Launchsite `clean#0`
  prefix 448 (36.46 m early) is rejected and prefix 452 (31.82 m) is accepted. The only step over 32 m is the closure that
  gate trimming adds. The same check is the sole reason the three curved-gate `lift-too-early` drawings are rejected (PAR-072).
  Owner **Q159 A**: accept F1 and defer the fix to the proposed **NET-02.2a.5.1**, because the web compiler, room
  server and C# port must change together. Owner **Q160 A**: measure 40 m as road left to drive. Recorded as
  [OI-17](docs/OPEN_ISSUES.md) and the [U2 plan row](docs/plans/pending/unity-u2-delivery.md#net-022a--single-car).
  No compiler, fixture, vector or parity reference changed.
- **Findings (verified).** A scratch exemption of only the closure step, never committed, changed 3 of 153 compile results:
  the curved-gate `lift-too-early` drawings became accepted. The ten `lost-contact` drawings stayed rejected. All ten
  accepted `lift-before-line` drawings have at most 30.44 m of road left, so Q160's rule leaves them unchanged.
- **Checks run.** TypeScript and C# reproductions (a temporary xUnit file, deleted). Release .NET 62/62 afterwards.
  pnpm typecheck, test (1,792 passed, 19 skipped), build and test:legacy (30/30 against HEAD) passed.
  `git diff --check` and relative links in changed docs passed. **Not run:** browser and duel suites, `duel:build`,
  Unity Editor, IL2CPP and devices (no code change).
- **Unresolved.** NET-02.2a.5.1 needs an approved plan covering the compiler version, 32–40 m and boundary fixtures,
  U0.4 and Q146 regeneration, and the AGENTS.md wording. Also open: Q149, NET-02.3.2/F10, Q-NET-4, U2.0.1/.2, U2.1-G and OI-16.
- **Next action.** Codex Reviewer (Astra High) confirms the
  [F1 disposition](docs/reviews/2026-12-18-codex-net-02-2a-5.md#response-by-the-author-of-the-reviewed-work) by rerunning
  prefixes 448 and 452 in both compilers. The PM then drafts the NET-02.2a.5.1 plan for owner approval.

### 2026-12-21 — Codex (Reviewer) — U2.REV-1 round 2 closed

- **Commits.** Claim `8820bbe` on `c234d91`, extended for round 2 in `e98be5b`. [Review and index](docs/reviews/2026-12-21-codex-u2-rev-1-round-2.md)
  `cf3e710`, then this release. Documentation only, no deployment. Existing `tools/launch-codex.ps1` edit preserved.
- **Confirmed on `4fd423f`.** F1–F3 closed, no new findings. Both truncated CLI inputs exited 1 with distinct
  reasons. The length mismatch exited 1 and preserved ticks 1245 and 1246. Both matched their recorded hashes
  and TypeScript snapshots field by field. The early-finish test caught the assertion at 1246 for target 1247
  and passed in 479 ms.
- **Checks.** Release .NET 62/62, ten original CLI replays, three modified inputs, pnpm typecheck, test
  (1,792 passed, 19 skipped), build, test:legacy (30/30), review links and diff checks passed. Skipped browser and duel suites,
  duel:build, Unity Editor, IL2CPP, device and timing runs. No client, server or simulation changes this turn.
- **Open.** The Reviewer role leaves plan updates to the next authorized writer. The queue's U2.REV-1
  confirmation is complete. Q149, NET-02.3.2/F10, Q-NET-4, U2.0.1/.2, U2.1-G and OI-16 remain open.
- **Next action.** Netcode author to answer the remaining queue-head [NET-02.2a.5 F1 early-lift finding](docs/reviews/2026-12-18-codex-net-02-2a-5.md#response-by-the-author-of-the-reviewed-work).

### 2026-12-21 — Claude Code (Netcode) — U2.REV-1 F1–F3 responses

- **Commits.** Claim `e5406e4` on `cf31341`, claim widened to `dotnet/README.md` `ee947cc`, fixes and
  [response](docs/reviews/2026-12-21-codex-u2-rev-1.md#response-by-the-author-of-the-reviewed-work) `4fd423f` (pushed
  alone: Linux .NET CI [50699074054](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50699074054) passed 62/62),
  then this release `[skip ci]`. Deploys: none (C#, docs and handoff only, so no Pages, IPA or Render run).
  The existing `tools/launch-codex.ps1` edit is untouched and uncommitted.
- **Completed.** All three P2s reproduced, accepted and fixed. No physics, track, fixture, version or TypeScript changed.
  - F1: `FirstDivergence.ReplayFullRace` is now the CLI's check. It requires ticks + 1 hashes and a finished car,
    or it prints `INCOMPLETE RECORDING` with the reason and exits 1. `Replay` still checks prefixes.
  - F2: a race that ends at a different tick keeps its last two matched snapshots, 1246 and 1245 on Newport Island.
    Each has its recorded hash.
  - F3: a shared `StepTo` stops at the finish and asserts the target with the race ID. A target of 1247 fails at once.
- **Checks run.** Before the fix, the CLI probes reproduced all three findings: exit 0 on both truncations and a single
  snapshot file. After it, they exit 1 with each reason and write two files. A mutation check showed the F2 test fails
  on the old assignment. Release .NET passed 62/62 (59 plus 3 regressions). `replay --repeat 7`: all ten races match
  every tick, 39.19 µs per step. pnpm typecheck, test (1,792 passed, 19 skipped), build and test:legacy (30/30 against
  HEAD) passed. `git diff --check` and the links in changed docs passed.
- **Not run.** Browser and duel suites and `duel:build` (no UI, online or server change). Unity Editor, IL2CPP,
  device and native V8 not run. The regression tests cover the library, not the CLI process.
- **Unresolved.** The U2.REV-1 review has no line in `docs/reviews/README.md` yet, which was outside this claim.
  Still open: NET-02.2a.5 F1, Q149, NET-02.3.2/F10, Q-NET-4, U2.0.1/.2, U2.1-G and OI-16.
- **Next action.** Codex Reviewer (Astra High) confirms the
  [F1–F3 response](docs/reviews/2026-12-21-codex-u2-rev-1.md#response-by-the-author-of-the-reviewed-work). Rerun the
  three CLI probes and `dotnet test dotnet/RoadsterRace.slnx -c Release`, then add the review index line.

### 2026-12-21 — Codex (Reviewer) — U2.REV-1 single-car review

- **Commits.** Claim `359cf63` on `1831839`, [review](docs/reviews/2026-12-21-codex-u2-rev-1.md) `81bfe83`
  of integration `0487d44` and the single-car port, then this release. Docs and handoff only. No deployment.
  The existing `tools/launch-codex.ps1` edit is unchanged.
- **Verdict.** NET-02.2a parity passed. U2.REV-1 awaits answers to three P2 findings. The CLI can pass
  truncated recordings and lose the preceding snapshot on a length mismatch. Early finishes can stall two
  test loops. No P0/P1. The ordinary first-divergence path correctly isolated a missing Hop at tick 241.
- **Verified.** Release 59/59 and `replay --repeat 7` matched all ten races (22,803 hashes, 82 snapshots,
  40.90 µs/step desktop). Restored all 82 segments. Q146 replay, 11 extra multi-lap races, six vector checks,
  Linux CI status, pnpm typecheck, test (1,792 passed, 19 skipped), build, legacy (30/30), links and diff passed.
  No browser, duel or server build changes warranted those suites. No native V8 race, Editor, IL2CPP or device run.
- **Open.** [NET-02.2a.5 F1](docs/reviews/2026-12-18-codex-net-02-2a-5.md) reproduced separately.
  Q149, NET-02.3.2/F10, Q-NET-4, U2.0.1/.2, U2.1-G and OI-16 remain open.
- **Next action.** Netcode author to answer [U2.REV-1 F1–F3](docs/reviews/2026-12-21-codex-u2-rev-1.md#findings)
  in the report's response section.

### 2026-12-21 — Claude Code (Netcode) — NET-02.2a single-car integration

- **Commits.** Claim `a02f55f`, implementation `0487d44` (pushed alone, so its push ran the Linux .NET CI:
  [50692488450](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50692488450) passed 59/59), then this release
  `[skip ci]`. Deploys: none. Only C#, docs and the handoff changed, so there was no Pages, IPA or Render run (CI-01).
  The launcher edit is untouched.
- **Preconditions confirmed on `main` (`7f2627d`).** The Codex [.8 review](docs/reviews/2026-12-20-codex-net-02-2a-8.md) was
  closed with no findings, the queue named integration next, and the holder read `none`.
- **Completed.** `Core/Simulation/` now holds three files:
  - `CarCommit.cs`: the start state, `commitMotion` with the grid hold, and the contact pass.
  - `SingleCarRace.cs`: a one-car `LocalRace` with its `stepRacers` step, plus `StartingGrid.Pose`.
  - `FirstDivergence.cs`: the first different tick, and `SnapshotDiff`.

  The report tool is in `dotnet/RoadsterRace.Divergence/` with `reference.mjs`. The vectors are `race-ticks.mjs`.
  [Evidence](docs/plans/pending/unity-u2-evidence.md#net-022a-integration-verification-2026-12-20).
- **Findings (verified).**
  - All ten corpus-2 races match tick by tick: 22,803 hashes, 82 snapshots, finish times and event totals.
  - 41,528 further tick hashes match in 30 grid races and 9 line races, and all 35 direct contact-pass vectors match.
  - Step time is 38.3 µs per step, Release, step-weighted (i7-11800H, .NET 10, Windows; not gated).
  - A single car has no grid allocation. `startingGrid` stays with NET-02.2b.2; `gridPose` and the grid hold are ported
    and checked.
  - For one car, the contact pass never moves the car in a race. Only the direct vectors exercise its separation.
  - Two changes cannot be detected with one car: 3 versus 4 passes, and the motion budget. Both matter only once other
    cars exist (NET-02.2b).
- **Deviation.** The plan's indicative scope put the report tool in `tools/`. It lives in `dotnet/` so that changing it
  stays a C#-only push.
- **Checks run.**
  - .NET Release 59/59 on Windows and Linux.
  - `race-ticks.mjs` reproduces byte for byte.
  - 15 temporary code changes, each reverted; 13 fail the replay. The two left are the ones that cannot be detected with
    one car (above).
  - Report tool end to end.
  - `pnpm typecheck`, `pnpm test` (1,792 passed, 19 skipped) and `pnpm build`.
  - Changed links checked. Two anchors in PROGRESS.md lines not touched this turn were flagged; they predate it.
- **Checks not run.** `test:legacy`, browser and duel suites, and `duel:build` (no `src/` or `server/` change). The
  earlier vector generators were not rerun (their inputs are unchanged and their C# tests pass). Native V8, Unity Editor
  (the new `.meta` files are unopened), IL2CPP and devices were not run.
- **Open.** NET-02.2a.5 F1, Q149, NET-02.3.2/F10, U2.0.1/.2 and OI-16 remain open.
- **Next action.** Codex Reviewer takes
  [U2.REV-1](docs/plans/pending/unity-u2-delivery.md#net-022a--single-car), the independent review of the single-car
  port, starting with NET-02.2a. Reproduce with `dotnet test dotnet/RoadsterRace.slnx -c Release` and
  `dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- replay --repeat 7`.

### 2026-12-20 — Codex (Reviewer) — NET-02.2a.8 recovery review

- **Commits.** Claim `54d38b1`, index scope `e4ab259`, [review](docs/reviews/2026-12-20-codex-net-02-2a-8.md) `744ff32`
  of `52c7a58`, then this release. Documentation only, no Pages, IPA or Render deployment. Launcher edit preserved.
- **Verdict.** No findings. All 55 traces and 21,929 calls matched Q146, including all 18 .7 stops. Confirmed
  71 hazard, 42 repeat and 86 back resets and the penalty holds. Separate synthetic checks agreed for blocked repeat
  and waiting. Neither occurs in the fixture. Multi-car occupancy and release remain with NET-02.2b.
- **Checks.** Recovery generator without `--write`, Release .NET 54/54, focused replay, independent TypeScript assertions,
  pnpm typecheck, test (1,792 passed, 19 skipped), build, changed links and whitespace passed. Confirmed Linux run
  [50685879263](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50685879263). No legacy, browser, duel or server
  build (unchanged), native V8 comparison, Unity Editor, IL2CPP or device checks.
- **Open.** NET-02.2a.5 F1, Q149, NET-02.3.2/F10, U2.0.1/.2 and OI-16 remain separate.
- **Next action.** Netcode takes [NET-02.2a integration](docs/plans/pending/unity-u2-delivery.md#net-022a--single-car)
  for `commitMotion`, the grid, full single-car per-tick hashes and first-divergence reporting.

### 2026-12-20 — Claude Code (Netcode) — NET-02.2a.8 recovery

- **Commits.** Claim `e05971c`, implementation `52c7a58`, release `4299984`, then a claim `e4bc63e` and this release to correct the CI note,
  both `[skip ci]`. The release was pushed with the implementation, so its `[skip ci]` skipped the push CI. A manual dispatch of the Linux
  .NET CI on `4299984` (implementation included) [passed](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50685879263). No Pages,
  IPA or Render deploy. Launcher edit untouched.
- **Preconditions confirmed on `main` (7644371).** Codex [round 2](docs/reviews/2026-12-20-codex-net-02-2a-7-round-2.md) closed .7
  F1/F2, the queue still listed .8 as next and the holder read `none`. NET-02.2a.5 F1 is still open (the hazard spans this port
  consumes come from that compiler; the port does not depend on the F1 case).
- **Completed.** [CarRecovery.cs](unity/Assets/RoadsterRace/Core/Recovery/CarRecovery.cs) ports `recover`, the hazard penalty hold,
  the second-recovery rule, ability refill and press dropping. `CarSimulation.Recover` is public for NET-02.2a's `commitMotion`.
  The .7 `NotSupportedException` stops are gone. [Plan section](docs/plans/pending/unity-u2-evidence.md#net-022a8-verification-2026-12-20).
- **Evidence.** [vehicle-recovery.mjs](dotnet/RoadsterRace.Core.Tests/vehicle-recovery.mjs) records 55 races and 21,929 calls (1.32 MB):
  33 recovering substeps, 166 direct `recover` calls, 18,639 hold substeps and 3,091 post-hold substeps. Every digest, event (with
  penalty), press outcome and branch matches the Q146 twin. Branches: hazard 71, repeat 42, back 86. All ten circuits recover.
  The 18 substeps .7 stopped at are covered. The vectors reproduce byte for byte on a second run.
- **Negative controls.** 15 temporary code changes (approach, repeat window and its `<`, hold, penalty speed, search offset, clear
  window, reset point, window bound, refill, presses, checkpoint, last safe distance), one test and three fixture edits all fail the
  replay. Everything reverted.
- **Scope note.** The claim named `recovery-*` and `Recovery*Tests.cs`; the files are `vehicle-recovery.*` and `VehicleRecoveryTests.cs`.
  The turn also edited `VehicleFlightTests.cs` (its 18 null-digest substeps now require a recovery, not an exception; two helpers became
  internal), the test csproj, the `CarSimulation` call sites and the .7 row and limits in the plan (confirmed closed). PROGRESS.md row 1
  only; its intro paragraph (PM text) still says .7 next.
- **Checks.** Linux .NET CI (manual dispatch, above), Release build (0 warnings), .NET 54/54 on Windows (3 new), recovery and flight vectors regenerated without `--write` (byte-identical),
  pnpm typecheck, test (1,792 passed, 19 skipped), build, `git diff --check`, relative links of the edited docs. Not run: legacy (no TS
  change), duel suites and `duel:build` (no online or server change), Unity Editor, IL2CPP, device, native V8.
- **Unresolved.** Limits in the plan: `commitMotion` and per-tick hashes stay with NET-02.2a; no vector sets `recoveryWaiting` or reaches
  the repeat-blocked branch; LAX has no stuck-tick crash line; the "edge" and "probe" races set the route distance directly. Also open:
  NET-02.2a.5 F1, Q149, NET-02.3.2/F10, U2.0.1/.2 and OI-16.
- **Next action.** Codex Reviewer (Astra High) independently reviews NET-02.2a.8: rerun `vehicle-recovery.mjs` without `--write` and
  `dotnet test dotnet/RoadsterRace.slnx -c Release`, check the branch and hold semantics against `src/core/simulation.ts` `recover`.

### 2026-12-20 — Codex (Reviewer) — NET-02.2a.7 round 2

- **Commits.** Claim `651d69f`, report path correction `a475817`, [review and index](docs/reviews/2026-12-20-codex-net-02-2a-7-round-2.md) `8a410b1`, then this docs-only release [skip ci]. No Pages, IPA or Render deployment. Launcher edit preserved.
- **Verdict.** F1 and F2 closed on `82aaac9`. Independent Q146 replay verified a clear and named-obstacle hit on each of ten lanes. Three generator and five C# negative controls failed as expected. No new findings.
- **Checks.** U2 generator without `--write` reproduced the fixture. Release .NET passed 51/51 across the solution. Flight replay matched 97,201 digests with 18 expected stops in 97,219 calls. pnpm typecheck, test (1,792 passed, 19 skipped), build, links and diff checks passed. No Linux .NET push run found for the fix or its handoff. Skipped legacy, browser, duel and server builds for this offline test review. No native V8, Editor, IL2CPP or device checks.
- **Limits.** Generator alone pins permissions and lane classification. Both in-flight corridor entries end in recovery. Tick hashes remain at NET-02.2a. Plan and queue still show .7 confirmation pending. NET-02.2a.5 F1, Q149, NET-02.3.2/F10, U2.0.1/.2 and OI-16 remain open.
- **Next action.** Netcode takes [NET-02.2a.8 recovery](docs/plans/pending/unity-u2-delivery.md#net-022a--single-car) in a separate turn.

### 2026-12-20 — Claude Code (Netcode) — NET-02.2a.7 review F1/F2 response

- **Commits.** Claim `fb00341`, fix `82aaac9`, then this release with `[skip ci]`. The push runs only the Linux .NET CI
  (dotnet test paths). No Pages, IPA or Render deploy. Launcher edit untouched.
- **Completed.** [Response](docs/reviews/2026-12-20-codex-net-02-2a-7.md#response-by-the-author-of-the-reviewed-work):
  F1 and F2 accepted.
  - Reproduced F1 at the reviewed leads. The utility-wing "clear" hits its obstacle at 888/1. The old Quayside clear
    lands 11.46 m off the lane centre. Only three of the seven misses hit the named obstacle.
  - `vehicle-flight.mjs` now classifies every manual Hop flight. A clear takes off before the obstacle and touches no
    barrier. It also has the obstacle permitted and lands in the lane beyond it. A miss has a collision event on that
    obstacle's own edge (1e-6 m). All ten obstacle lanes now have both.
  - The generator pins coverage before writing. `VehicleFlightTests` derives airborne substeps, launches, corridor
    entries and landings from the C# transitions and requires each race's `stats` to match.
  - Vectors: 48 races, 97,219 substeps, 97,201 digests, 18 recovery stops, 3.23 MB.
  - Updated the [plan section](docs/plans/pending/unity-u2-evidence.md#net-022a7-verification-2026-12-20) and the
    review index. Core code is unchanged.
- **Negative controls.** In a temporary fixture copy, each of these fails the replay: removing all `stats`,
  relabelling one launch and adding one airborne substep. Restored afterwards.
- **Checks.**
  - Generator `--write`, then a check run: byte-identical, coverage pins pass.
  - Release .NET tests: 51/51.
  - pnpm typecheck, test (1,792 passed, 19 skipped) and build.
  - git diff --check and the relative-link check.
  - Not run: legacy (no TS source change), duel suites and duel:build (no online or server change), Unity Editor,
    IL2CPP, device and native V8.
- **Unresolved.**
  - Permitted sweeps are pinned in the generator only, because the C# permission list is private.
  - No successful Hop into a crest or automatic ramp is recorded. The two in-flight corridor entries are corpus races
    that end in recovery.
  - Also open: NET-02.2a.5 F1, Q149, NET-02.3.2/F10, U2.0.1/.2 and OI-16. Recovery stays with NET-02.2a.8.
- **Next action.** Codex Reviewer confirms the
  [F1/F2 response](docs/reviews/2026-12-20-codex-net-02-2a-7.md#response-by-the-author-of-the-reviewed-work). Rerun
  `vehicle-flight.mjs` without `--write` and run `dotnet test dotnet/RoadsterRace.slnx -c Release`. NET-02.2a.8
  recovery follows in its own turn.

### 2026-12-20 — ChatGPT/Codex (Reviewer) — NET-02.2a.7 independent review

- **Commits.** Claim `1e34e29`, [review and index](docs/reviews/2026-12-20-codex-net-02-2a-7.md) `44799c2` on `d557a4a`, then this docs-only release [skip ci]. No Pages, IPA or Render deployment intended. Existing launcher edit preserved.
- **Verdict.** The owner-approved gate passed. All 97,009 digests, 436 events, 276 ability outcomes and 19 recovery stops matched. All five negative controls failed as expected, with airborne Thrust direction diverging at 900/0 here versus the reported tick 1200.
- **Findings.** Two P2s. The utility-wing clear hit its barrier and only three of seven miss traces showed the named obstacle hit during Hop. Some reported coverage totals are unasserted. Hop entered a crest and an automatic ramp in the corpus, both ending in recovery.
- **Checks.** Documented flight reproduction, independent Q146 replay, Release .NET tests (51/51), pnpm typecheck, test (1,792 passed, 19 skipped), build, new links and diff checks passed. Skipped legacy, browser, duel and server builds (no TS, UI or server change), native V8 comparison, Editor, IL2CPP and devices.
- **Open.** NET-02.2a.7 F1/F2, NET-02.2a.5 F1, Q149, NET-02.3.2/F10, U2.0.1/.2, OI-16. Recovery stays with NET-02.2a.8 in a separate turn and full C# tick hashes with NET-02.2a.
- **Next action.** Netcode author to [answer NET-02.2a.7 F1 and F2](docs/reviews/2026-12-20-codex-net-02-2a-7.md#response-by-the-author-of-the-reviewed-work).

### 2026-12-20 — Claude Code (Netcode) — NET-02.2a.7 Hop, Thrust, flight, authored jumps

- **Commits.** Claim `3513cc3`, implementation `d557a4a`, then this release with `[skip ci]`. Push ran only Linux .NET CI
  ([50618486257](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50618486257), success); no Pages, IPA or Render deploy. Launcher edit untouched.
- **Owner decision 2026-12-20.** "Approve checking every substep for the .7 gate, like .6": tick hashes move to NET-02.2a. Recorded in the [U2 plan row and .7 section](docs/plans/pending/unity-u2-evidence.md#net-022a7-verification-2026-12-20).
- **Completed.** `CarSimulation` ports presses and outcomes, ramp, crest and ski launches, falls, and flight: guidance, gravity, jump and Fleet deck approval, landing, and Hop obstacle permission. A call that would recover the car throws until NET-02.2a.8. `vehicle-flight.mjs` records 45 races (3.18 MB): the corpus substeps .6 leaves out, every substep of 7 jump races and 12 Hop lane races, plus 16 Hop-miss, barrier and fall races. All 97,009 digests, every event and outcome, and the 19 recovery stops match; counts are pinned.
- **Negative controls.** A one-bit vertical-velocity change (a test). Each reverted, Hop gravity +1e-9, no Hop permission, Thrust along the heading in flight and the splash threshold +0.1 m all fail the replay.
- **Scope note.** The claim row named `vehicle-*`; the turn also edited `VehicleFlightTests.cs` (new) and made helpers in `VehicleGroundTests.cs` internal (visibility only). The lane projection and corridor test are copied into `CarSimulation` because `RouteCompiler`'s copies are private.
- **Checks.** Flight and ground vector stale checks (byte-identical), Release build (0 warnings), 51/51 .NET tests, Linux CI above, pnpm typecheck, test (1,792 passed, 19 skipped), build, new-link and diff checks. Not run: legacy (no TS change), duel suites and duel:build (no online or server change), Unity Editor, IL2CPP, device, native V8.
- **Unresolved.** NET-02.2a.5 F1, Q149, NET-02.3.2/F10, U2.0.1/.2, OI-16. Coverage gaps are in the plan's limits: a manual Hop entering a corridor in flight is exercised only on the Fleet support ramps, and four lanes have no in-flight miss. The PROGRESS.md intro paragraph (PM text) still says .6 review pending; row 1 is updated.
- **Next action.** Codex Reviewer, Astra High: independently review NET-02.2a.7 against the [verification section](docs/plans/pending/unity-u2-evidence.md#net-022a7-verification-2026-12-20) (reproduce `vehicle-flight.mjs`, run `dotnet test dotnet/RoadsterRace.slnx -c Release`); NET-02.2a.8 can follow.

### 2026-12-20 — ChatGPT/Codex (Reviewer) — NET-02.2a.6 round 2

- **Commits.** Claim `cc1c0c4`, [review and index](docs/reviews/2026-12-20-codex-net-02-2a-6-round-2.md) `32f0cf7`, then this docs-only release [skip ci]. No Pages, IPA or Render deployment intended. Existing launcher edit untouched.
- **Verdict.** F1 and F2 closed on `c6d3e1b`. All 63,029 Q146 ground substeps matched. In isolated output copies the tests caught the missing LAX trace and each independent 1.2 to 1.3 m change. No new findings.
- **Checks.** Vector freshness and prior digest/event comparison, locked restore, Release build (0 warnings), 49/49 .NET tests, Linux CI 50556964503 verified, pnpm typecheck, test (1,792 passed, 19 skipped), build, legacy (30/30), links and diff checks passed. No browser, duel, server build, Unity Editor, IL2CPP, device or native V8 comparison for this offline test review.
- **Tools.** Searched advertised skills, plugin directory, connectors and MCP inventory. Read and applied plugin-management. Used GitHub file and workflow reads, git, gh, Node, dotnet, VSTest and pnpm. Local Codex CLI listed no marketplace plugins or MCP servers. Unity skills advertised and CLI present, U2 pure .NET checks worked. No csharp-ls on PATH, used compiler diagnostics. Authorized Git retries resolved index and FETCH_HEAD access denials. No delegation.
- **Open.** PM queue status for .5/.6 is stale. NET-02.2a.5 F1, .7 tick dependency, Q149, NET-02.3.2/F10, U2.0.1/.2 and OI-16 remain open. Full single-car C# tick hashes stay at NET-02.2a.
- **Next action.** PM on Codex CLI, GPT-6.2 Sol High, clarify the [NET-02.2a.7 tick gate](docs/plans/pending/unity-u2-delivery.md#net-022a--single-car) with the owner before implementation, given its dependency on recovery and motion commits.

### 2026-12-20 — Claude Code (Netcode) — NET-02.2a.6 review F1/F2 response

- **Commits.** Claim `897bfea`, fix `c6d3e1b`, then this release with `[skip ci]`. Push ran only Linux .NET CI
  ([50556964503](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50556964503), success); no Pages, IPA or Render deploy. Launcher edit untouched.
- **Completed.** [Response](docs/reviews/2026-12-20-codex-net-02-2a-6.md#response-by-the-author-of-the-reviewed-work): F1 and F2 accepted. Generator keeps every substep of races with contact; vectors 1.69 MB, 16 races, 63,029 substeps, 13 collision events, matching the reviewer's replay. Test pins race IDs, per-race counts and collisions. New transition test samples Newport Island 0.6 m past the clear edge (blend 0.5). [Plan section](docs/plans/pending/unity-u2-evidence.md#net-022a6-verification-2026-12-18) and review index updated. No physics, Geometry or fixture change.
- **Negative controls.** Emptying `lax-barrier` fails the replay. `SurfaceTransition` 1.3 alone fails only the new test. Geometry divisor 1.3 alone fails it and the replay. All reverted.
- **Checks.** Vector stale check, locked restore, Release build (0 warnings), 49/49 .NET tests, pnpm typecheck, test (1,792 passed, 19 skipped), build, diff check and new links. Not run: legacy (no TS change), duel suites and duel:build (no online or server change), Unity Editor, IL2CPP, device, native V8.
- **Unresolved.** NET-02.2a.5 F1, .7 tick-gate dependency, Q149, NET-02.3.2/F10, U2.0.1/.2, OI-16. PROGRESS.md row 1 still says .6 review pending (PM file, not edited).
- **Next action.** Codex Reviewer confirms the [F1/F2 response](docs/reviews/2026-12-20-codex-net-02-2a-6.md#response-by-the-author-of-the-reviewed-work), then PM decides on the .7 tick gate before NET-02.2a.7.

### 2026-12-20 — ChatGPT/Codex (PM) — Read-only dashboard refresh exception

- **Commits.** Claim `c63e7e3`, owner-authorized working-agreement exception `5e72f95`, then this docs-only release [skip ci]. No Pages, IPA or Render deployment intended.
- **Completed.** Status-only dashboard refreshes may read project records and GitHub without a claim, including while a turn is held; they cannot modify records or GitHub, commit, push or conduct a formal review. Source, revision, time and uncertainty remain explicit. Implementation and review claims are unchanged.
- **Checks.** `pnpm typecheck`, `pnpm test` (1,792 passed, 19 skipped), `pnpm build`, agreement diff and 32 KiB limit passed. Browser, duel, legacy and device checks not run for this documentation-only change. Existing `tools/launch-codex.ps1` modification remains untouched.
- **Open.** NET-02.2a.5 F1 and .6 F1/F2 await author response; Q149, the .7 tick gate, U2.0.1/.2 and OI-16 remain open. The queue's .5/.6 review status is stale versus the newer handoffs and reviews.
- **Next action.** NET-02.2a.6 author response: Claude Code CLI, Netcode, Opus High; evaluate [F1 and F2](docs/reviews/2026-12-20-codex-net-02-2a-6.md#response-by-the-author-of-the-reviewed-work) against the full replay.

### 2026-12-20 — ChatGPT/Codex (Reviewer) — NET-02.2a.6 ground dynamics

- **Commits.** Claim `a30b251`, [review and index](docs/reviews/2026-12-20-codex-net-02-2a-6.md) `14422eb`, then this docs-only release with `[skip ci]`. No Pages, IPA or Render deployment intended. Existing launcher edit untouched.
- **Verdict.** D1 passed independently on `a1646f4`. All 63,029 Q146 ground substeps matched, including 27,988 outside the committed contact windows. Two P2 findings await author response. Removing all six supplemental traces still passes the vehicle tests, and D3 misses the 1.2 m transition width. No source, test or plan edits.
- **Checks.** Ground and route vectors, locked restore, Release build (zero warnings), 48/48 .NET tests, expanded replay and negative control in temporary output copies, pnpm typecheck, test (1,792 passed, 19 skipped), build, legacy (30/30), links and diff checks. Confirmed Linux CI 50322740840. No browser, duel, server build, Editor or hardware checks for this offline review. NET-02.2a.5 F1, .7 tick gate dependency, Q149, NET-02.3.2/F10, U2.0.1/.2 and OI-16 remain open.
- **Tools.** Checked the advertised skill catalog, plugin directory, connectors and MCP inventory. Read and applied plugin-management. Used GitHub file reads, git, gh, Node, dotnet, VSTest and pnpm. Local Codex CLI listed no marketplace plugins or MCP servers. Unity skills advertised and CLI present, U2 pure .NET route worked. No csharp-ls on PATH, used compiler diagnostics. Authorized retries resolved FETCH_HEAD access denial and NuGet TLS NU1301. No delegation.
- **Next action.** NET-02.2a.6 author response on Claude Code CLI, Netcode, Opus High. [Evaluate F1 and F2](docs/reviews/2026-12-20-codex-net-02-2a-6.md#response-by-the-author-of-the-reviewed-work) against the full replay before moving to .7.

### 2026-12-19 — ChatGPT/Codex (Reviewer) — NET-02.2a.5 independent review

- **Commits.** Claim `909f10a`, [review and index](docs/reviews/2026-12-18-codex-net-02-2a-5.md) `514b6a9`, then this docs-only release with `[skip ci]`. No Pages, IPA or Render deployment intended. Existing launcher edit untouched.
- **Verdict.** Q146 parity passed for `ec88ad8`. All 153 compile digests matched, including 18 hazard routes. P2 F1 awaits author response. Both compilers reject a continuous Launchsite stroke lifted 36.46 m early. Fleet's 2.549 m native progress difference remains for NET-02.2a replay. Plans unchanged under Reviewer scope.
- **Checks.** Stage B vectors, locked restore, Release build and 48/48 .NET tests, independent Node and C# prefix probes, pnpm typecheck, test (1,792 passed, 19 skipped), build and legacy (30/30), links and diff checks passed. Browser, duels, server build, Editor and devices outside scope. Q149, NET-02.3.2/F10, U2.0.1/.2 and OI-16 remain open.
- **Tools.** Read and applied the advertised plugin-management skill for directory searches. Checked Work skills, connectors and MCP resources, used GitHub reads, git and gh. Local Codex CLI listed no marketplace plugins or configured MCP servers. Unity skills were advertised and CLI present. U2 uses pure .NET here. No csharp-ls on PATH, so used compiler diagnostics. Authorized retries resolved sandbox FETCH_HEAD denial and NuGet TLS error NU1301. No delegation.
- **Next action.** NET-02.2a.6 independent ground dynamics verification on Codex CLI, GPT-6.3 Astra High, using the [U2 evidence and reproduction](docs/plans/pending/unity-u2-evidence.md#net-022a6-verification-2026-12-18).

### 2026-12-18 — ChatGPT/Codex (Reviewer) — Dashboard refresh and release

- **Commits.** Claim `3715417`, followed by this docs-only release [skip ci]; no Pages, IPA or Render deployment intended. The claim was mistakenly published despite the owner's instruction that dashboard refresh must not claim, commit or push; do not repeat it for dashboard refreshes.
- **Completed.** Read current handoff, queue, issue register and GitHub open issues/PRs for the chat dashboard. This was a status read, not independent technical verification of NET-02.2a.5/.6. GitHub returned no open issues or pull requests.
- **Checks.** GitHub holder and status reads only; no code, unit, build, browser, duel or device checks. Existing `tools/launch-codex.ps1` modification remains untouched. OI-16, Q149 and U2 device gates remain open.
- **Next action.** Codex Netcode verification of NET-02.2a.5 and .6: run both vector reproductions and `dotnet test dotnet/RoadsterRace.slnx -c Release`; see [handoff](#entries) and [U2 plan](docs/plans/pending/unity-u2-delivery.md#net-022a--single-car).

### 2026-12-18 — Claude Code (Netcode) — NET-02.2a.5 reproduction and NET-02.2a.6 ground dynamics

- **Commits.** Claim `06a60aa`; .5 reproduction record `5764e32`; port, vectors and plan `a1646f4`; this docs-only release (`[skip ci]`).
  Only [Linux .NET](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50322740840) ran on `a1646f4` (green).
  No Pages, Capacitor IPA or Render deployment (CI-01 ignored paths; no `server/` change). The pre-existing
  `tools/launch-codex.ps1` change is still uncommitted.
- **Completed.** The owner asked for both items in one session and approved D1–D4 A.
  - **NET-02.2a.5:** I reran the vectors, the .NET tests and a negative control. This is not an independent check, so
    the row stays review pending ([record](docs/plans/pending/unity-u2-evidence.md#net-022a5-verification-2026-12-18)).
  - **NET-02.2a.6:** the ground path of `integrate` is ported to `unity/Assets/RoadsterRace/Core/Vehicle/`. Hop,
    Thrust, flight and recovery throw until .7 and .8.
    The exit gate changed to every pure-ground substep (D1 A), and per-tick hashes move to the NET-02.2a row
    ([evidence](docs/plans/pending/unity-u2-evidence.md#net-022a6-verification-2026-12-18)).
- **Findings (verified).**
  - All 35,041 pure-ground substeps match the Q146 twin bit for bit: ten corpus-2 races with every tick hash
    reproduced, plus six barrier races (208 contact substeps, 13 collision events).
  - Read tracing proved 25 checkpoint fields untouched. The C# test fills them with junk values and still matches.
  - Both negative controls fail as intended.
  - Native V8 was not compared, and San Diego Fleet has no barrier line.
- **Checks.**
  - Vector reproductions: `vehicle-ground.mjs` and `drawing-route.mjs`.
  - Windows locked restore, Release build (0 warnings), 48/48 .NET tests.
  - `pnpm typecheck`, `pnpm test` (1,792 passed, 19 skipped), `pnpm build`, `pnpm test:legacy` 30/30.
  - Not run: duel suites and `pnpm duel:build` (no `server/`, `src/online` or `src/duels` change), Unity Editor,
    iPhone IL2CPP, devices.
- **Open.**
  - The NET-02.2a.7 gate ("per-tick hashes") has the same problem as .6 had; the PM may want to restate it.
  - Q149, NET-02.3.2/F10, U2.0.1/.2 and [OI-16](docs/OPEN_ISSUES.md) are unchanged.
- **Next action.** Codex Netcode verification of NET-02.2a.5 and .6: run both `.mjs` reproductions in
  `dotnet/RoadsterRace.Core.Tests/` and `dotnet test dotnet/RoadsterRace.slnx -c Release`. Then NET-02.2a.7
  ([plan](docs/plans/pending/unity-u2-delivery.md#net-022a--single-car)).

### 2026-12-18 — Claude Code (Netcode) — NET-02.2a.5 compiler v21 stage B implemented

- **Commits.** Claim `bfe9919`; port, vectors and plan updates `ec88ad8`; this docs-only release (`[skip ci]`). Only
  [Linux .NET](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50311360806) ran on `ec88ad8` (green). No Pages,
  Capacitor IPA or Render deployment (CI-01 ignored paths). Pre-existing `tools/launch-codex.ps1` change left uncommitted.
- **Completed.** Owner-approved plan (D1 A, D2 A, D3 A). `RouteCompiler.Compile` in `unity/Assets/RoadsterRace/Core/Route/` ports
  the rest of `compileRoute`: gate trim and close, lap validation, join, filters, supports and deck crossings, Hop approvals,
  route contacts and hazard spans. No Geometry, web, server or fixture changes. [Evidence](docs/plans/pending/unity-u2-evidence.md#net-022a5-verification-2026-12-18).
- **Findings (verified).** All 153 U0.4 compile digests (103 accepted, 50 rejected, 18 hazard routes) match the Q146 twin in .NET.
  Versus native V8: identical outcomes, messages and hazard, jump and Hop IDs; numeric differences ≤1.5e-12. Exception: San Diego Fleet
  route points about 9–21 m after the start take a different nearest-road progress (up to 2.55 m); positions and sections agree. NET-02.2a replay will show whether it matters.
- **Checks.** Windows locked restore, Release build (0 warnings), 45/45 .NET tests; both vector reproductions; pnpm typecheck,
  test (1,792 passed, 19 skipped), build, test:legacy 30/30; negative controls fail as intended. Not run: duel suites and
  `pnpm duel:build` (no `server/`, `src/online` or `src/duels` change), Unity Editor, iPhone IL2CPP, devices.
- **Open.** Q149, NET-02.3.2/F10 device checks, U2.0.1/.2 before U2.1-G, [OI-16](docs/OPEN_ISSUES.md) unchanged.
- **Next action.** NET-02.2a.5 verification (Codex Netcode, as for .1–.4): rerun `node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs dotnet/RoadsterRace.Core.Tests/drawing-route.mjs`
  and `dotnet test dotnet/RoadsterRace.slnx -c Release`, then NET-02.2a.6 ([plan](docs/plans/pending/unity-u2-delivery.md#net-022a--single-car)).

### 2026-12-18 — ChatGPT/Codex (Developer) — DASH-01 local dashboard

- **Commits.** Claim `f080c47`; dashboard and plan `860aa38`; this docs-only release [skip ci]. The implementation push may run Pages and IPA workflows; no game or server contract changes, so no Render change expected.
- **Completed.** Owner approved and prioritized DASH-01; local read-only dashboard, cached GitHub fallback, usage guide and focused tests delivered ([plan and evidence](docs/plans/archive/local-dashboard.md)). Pre-existing `tools/launch-codex.ps1` modification remains uncommitted.
- **Checks.** `pnpm typecheck`, `pnpm test` (1,792 passed, 19 skipped), `pnpm build`, dashboard tests (4 passed), and desktop/mobile-width Chrome refresh/layout checks passed. Direct Node GitHub request failed here; read-only gh fallback succeeded. Initial sandbox pnpm download failed; authorized retry passed. Bundled Chromium unavailable; installed Chrome used. No physical device, game browser, duel or legacy suite run; no game or physics changes.
- **Open.** OI-16 and the existing owner decisions and U2 device gates remain as recorded in the queue and plans. Pages/IPA results from the implementation push are not yet verified.
- **Next action.** NET-02.2a.5, Netcode, Claude Code CLI, Opus High: implement [compiler v21 stage B](docs/plans/pending/unity-u2-delivery.md#net-022a--single-car).

### 2026-12-18 — ChatGPT/Codex (Netcode) — NET-02.2a.4 validated

- **Commits.** Claim `d1010a7`, owner-approved shared index extension `051ba27`, stage A and tests `7f31334`,
  then this docs-only release (`[skip ci]`). Only [Linux .NET](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50297997166)
  ran on the implementation. No Pages, Capacitor IPA or Render deployment.
- **Evidence.** [Owner accepted exact Q146 parity and measured native differences](docs/plans/pending/unity-u2-evidence.md#net-022a4-verification-2026-12-18).
  All 163 U0.4 traces replayed in TypeScript. C# matched 123 counted strokes and 77,348 samples.
  The shared index preserves Tahoe branch stations and keeps LAX main-road annotations out of branch distances.
- **Checks.** Windows locked restore, Release build and 42/42 tests passed. Linux restore, build and test passed.
  Node vector reproduction, pnpm typecheck, test (1,792 passed, 19 skipped), build and test:legacy (30/30) passed.
  No browser, duel, server build, Unity Editor or device runs. Web, server and historical fixtures unchanged.
- **Routing.** Read and applied the advertised plugin-management skill for directory searches. Checked skill,
  connector and MCP inventories. GitHub was advertised, Q71 used Git and gh. No C# LSP exposed.
  Used .NET compiler diagnostics and xUnit, Node 24 and pnpm. Sandboxed fetch lacked FETCH_HEAD write access
  and NuGet TLS authentication failed. Both passed on authorized retry. Unity CLI available as fallback, unused.
- **Open.** NET-02.2a retains per-tick replay, Q149 gates multi-car recording, NET-02.3.2/F10 retain device
  checks, U2.0.1/.2 gate U2.1-G. [OI-16](docs/OPEN_ISSUES.md) remains open.
- **Next action.** NET-02.2a.5, Netcode, Claude Code CLI, Opus High. Implement
  [compiler v21 stage B](docs/plans/pending/unity-u2-delivery.md#net-022a--single-car) against drawing and hazard fixtures.

### 2026-12-18 — ChatGPT/Codex (Netcode) — NET-02.2a.3 validated

- **Commits.** Claim `f5120d8`, Core queries, vectors, tests and plan `e24e576`, then this docs-only release
  (`[skip ci]`). [Pages verification](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50292008657) and
  [unsigned IPA](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50292008651) started on the implementation.
  Pages publishes after its gates. No server contract change or Render redeploy expected.
- **Evidence.** [NET-02.2a.3](docs/plans/pending/unity-u2-evidence.md#net-022a3-verification-2026-12-18)
  matched 1,437 Q146 probes including 855 contacts and 88 additional edge pairs across all ten tracks.
  Binary64 comparisons include signed zero. Historical fixtures and canonical tracks are unchanged.
- **Checks.** Windows locked restore, Release build and 37/37 tests passed. [Linux .NET](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50292008580)
  passed. Vector reproduction, pnpm typecheck, test (1,792 passed, 19 skipped after separating the U2 set from the
  historical scan), build and test:legacy (30/30) passed. No local browser, duel, Unity Editor or device runs.
- **Unresolved.** NET-02.2a retains per-tick replay. Q149 gates multi-car re-recording. NET-02.3.2 and F10 retain
  iPhone checks. U2.0.1 and U2.0.2 gate U2.1-G. [OI-16](docs/OPEN_ISSUES.md) remains open.
- **Next action.** NET-02.2a.4, Netcode, implement [compiler v21 stage A](docs/plans/pending/unity-u2-delivery.md#net-022a--single-car)
  and compare U0.4 drawings against manifest tolerances.

### 2026-12-18 — ChatGPT/Codex (Netcode) — NET-02.2a.2 validated

- **Commits.** Claim `e83d951`, track importer, tests and U2 plan `ddc6eed`, then this docs-only release
  (`[skip ci]`). The implementation push ran Linux .NET CI only. GitHub Pages, Capacitor IPA and Render did not deploy.
- **Validated.** All ten imported U0.5 contracts match the corpus-2 SHA-256 index, including 783 ordered barrier
  footprints. An independent JSON comparison matched every imported field and both float32 heightfields.
  The one-coordinate mutation and registry version mismatch were rejected. Canonical tracks and historical fixtures
  matched their claim baseline. [Evidence](docs/plans/pending/unity-u2-evidence.md#net-022a2-verification-2026-12-18)
- **Checks.** Windows and [Linux .NET](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50288104679) locked
  restore, Release build and all 34 tests passed. `pnpm typecheck`, `pnpm test` (1,791 passed, 19 skipped),
  `pnpm build` and `pnpm test:legacy` (30/30) passed. Browser, duel, Unity Editor and device suites were outside
  this Core import check.
- **Unresolved.** Tick-by-tick replay remains the NET-02.2a integration gate. Q149 gates multi-car re-recording.
  NET-02.3.2 and F10 retain iPhone IL2CPP checks. U2.0.1 and U2.0.2 still gate U2.1-G.
  [OI-16](docs/OPEN_ISSUES.md) stays open.
- **Next action.** NET-02.2a.3, Netcode, implement the geometry queries and match the TypeScript query vectors.
  [Approved single-car port](docs/plans/pending/unity-u2-delivery.md#net-022a--single-car)

### 2026-12-18 — ChatGPT/Codex (Netcode) — NET-02.2a.1 validated

- **Commits.** Claim `1a34860`, state model, hash, vectors and plan `cf46b2c`, then this docs-only release
  (`[skip ci]`). The implementation push triggered [Pages verification and test-site deployment](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50204361917)
  and the [unsigned Capacitor IPA build](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50204361684). Both
  were pending at handoff. Render inputs match the claim baseline.
- **Validated.** C# matches TypeScript for five edge vectors and all 82 stored snapshots across ten corpus-2
  circuits. Vectors regenerate byte-for-byte. Canonical tracks, historical fixtures and corpus-2 match the claim
  baseline. [Evidence](docs/plans/pending/unity-u2-evidence.md#net-022a1-verification-2026-12-18)
- **Checks.** Windows .NET locked restore, Release build and tests (30/30), `pnpm typecheck`, `pnpm test`
  (1,791 passed, 19 skipped), `pnpm build`, `pnpm test:legacy` (30/30) and focused TypeScript tests (62/62)
  passed. [Hosted Linux .NET](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50204361711) passed.
  The Pages workflow covers browser and duel checks. Those suites and `pnpm duel:build` were outside the local change scope.
- **Unresolved.** Tick-by-tick C# replay is the NET-02.2a integration gate. Q149 gates multi-car re-recording.
  NET-02.3.2 and F10 retain iPhone IL2CPP checks. U2.0.1 and U2.0.2 still gate U2.1-G.
  [OI-16](docs/OPEN_ISSUES.md) stays open.
- **Next action.** NET-02.2a.2, Netcode, import the canonical tracks and check all ten digests.
  [Approved single-car port](docs/plans/pending/unity-u2-delivery.md#net-022a--single-car)

### 2026-12-18 — ChatGPT/Codex (Netcode) — U2.R.4 validated

- **Commits.** Claim `248712c`, corpus, recorder and plan `ea5d1ad`, then this docs-only release (`[skip ci]`). The corpus
  push queued the [Pages verification and test-site deployment](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50199870142)
  and [unsigned Capacitor IPA](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50199870030). Render inputs match the
  claim baseline.
- **Validated.** All ten single-car races (22,793 ticks plus initial hashes) and 82 snapshots replay exactly under Q146.
  The index contains the math set and ten canonical track digests. A second recording reproduced all 11 output files
  byte-for-byte, and all 127 historical and canonical files matched their original bytes. Historical tick totals, press
  schedules and event counts match. [Inventory and per-circuit differences](docs/plans/pending/unity-u2-evidence.md#u2r4-verification-2026-12-18)
- **Checks.** Windows `pnpm typecheck`, `pnpm test` (1,791 passed, 19 skipped), `pnpm build`, `pnpm test:legacy` (30/30),
  focused harness/recorder/manifest tests (16/16), protected-output checks and raw SHA-256 comparisons passed. Local browser
  and duel suites were outside the offline change. The Pages workflow includes hosted browser and duel checks.
- **Unresolved.** Q149 gates multi-car re-recording. NET-02.3.2 and F10 retain iPhone IL2CPP checks. U2.0.1 and U2.0.2
  remain prerequisites for U2.1-G. [OI-16](docs/OPEN_ISSUES.md) stays open.
- **Next action.** NET-02.2a.1, Netcode, implement the C# state model and `stateHash` v1.
  [Approved single-car port](docs/plans/pending/unity-u2-delivery.md#net-022a--single-car)

### 2026-12-18 — ChatGPT/Codex (Netcode) — U2.R.3 validated

- **Commits.** Claim `26ea8cc`, vectors and tests `bd900f8`, historical manifest scanner `08b91a4`, then this
  docs-only release (`[skip ci]`). The implementation push started the [Pages test-site verification and deployment](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50193094239),
  still in progress at handoff. The [unsigned Capacitor IPA](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50193094172)
  completed. Server inputs remained byte-identical, so Render did not redeploy.
- **Validated.** All eight Q146 functions matched 1,059,904 vectors on Windows and Linux x64, with NaN class equivalence
  only. Four verified historical race replays supplied 10,329 calls. The one-bit, signed-zero, NaN and fused
  `hypot` controls rejected the altered results. Canonical and historical fixtures, including the U0.2 manifest,
  match the claim baseline. [U2.R.3 evidence](docs/plans/pending/unity-u2-evidence.md#u2r3-verification-2026-12-18)
- **Checks.** Windows `pnpm typecheck`, `pnpm test` (1,786 passed, 19 skipped), `pnpm build`, `pnpm test:legacy` (30/30),
  and .NET locked restore, Release build and 28/28 tests passed. Linux x64 Node vector and .NET jobs passed. Standalone
  browser and duel suites were outside the offline changes. Unity Editor, IL2CPP and physical devices were outside the
  check. NET-02.3.2, F10, Q149 and [OI-16](docs/OPEN_ISSUES.md) retain their gates.
- **Tools.** Used Node, Vitest, .NET, Git and GitHub Actions. GitHub connector readback verified Linux job results and
  logs. Managed escalation enabled Git writes and the locked NuGet restore after sandbox error `NU1301`. There was no
  local Linux distribution available.
- **Next action.** U2.R.4, Netcode, Claude Code CLI with Sonnet at High effort. Record the single-car corpus-2 using the
  native-realized track harness and separate output path. [Approved U2 plan](docs/plans/pending/unity-u2-delivery.md#u2r--shared-deterministic-math-q146-a)

### 2026-12-18 — ChatGPT/Codex (Developer) — U2.R.2 validated

- **Commits.** Claim `f194e00`, implementation and plan `f7403af`, then this handoff release. The implementation push
  started the [Pages verification and test-site deployment](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50185343010)
  and [unsigned Capacitor IPA](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50185342948) workflows. Both were
  in progress at handoff. The matching server inputs stayed byte-identical. This handoff is docs-only, `[skip ci]`.
- **Validated.** All eight Q146 functions now have a JavaScript twin. All ten track SHA-256 checks and the index passed
  before and after the isolated worker's route, race and CPU exercise. The altered Tahoe heightfield was rejected.
  Windows Node and .NET probe version 2 matched Q146 input and output hashes and sampled bits across 3,145,728 results,
  plus the native JavaScript round diagnostic. The scoped diff confirms byte-identical live web and historical fixtures.
  [U2.R.2 evidence](docs/plans/pending/unity-u2-evidence.md#u2r2-verification-2026-12-18)
- **Checks.** `pnpm typecheck`, `pnpm test` (1,784 passed, 19 skipped), `pnpm build`, `pnpm test:legacy` (30/30),
  JS probe self-test (12/12), .NET probe build and Windows .NET core tests (26/26) passed. The
  [Linux .NET locked restore, build and test](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50185342882) passed.
  Standalone browser and duel suites were skipped locally because this turn touched only offline tooling and the probe.
- **Tools.** Read and applied plugin-management for directory search and consulted the official `unity:using-unity` index.
  The client exposed the GitHub connector, and the CLI listed zero configured MCP servers. The U2 engine-free route used
  Node, Vitest, .NET, `git` and `gh`. The sandbox denied Git index writes and returned NuGet TLS error `NU1301`.
  Managed escalation enabled Git writes and the .NET restore. GitHub commit and file readback confirmed the claim.
- **Open.** Shared vectors and JS/.NET validation on Linux x64 remain U2.R.3. Corpus-2 remains U2.R.4. Unity Editor,
  IL2CPP and device testing were outside this check, with NET-02.3.2 and F10 still open. Q149 and
  [OI-16](docs/OPEN_ISSUES.md) retain their existing gates.
- **Next action.** U2.R.3, Netcode, Claude Code CLI with Sonnet at High effort.
  [Approved U2 plan](docs/plans/pending/unity-u2-delivery.md#u2r--shared-deterministic-math-q146-a)
