# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-22 | Queue refresh Q195–Q198 | `docs/plans/**`, `docs/adr/0011*`, `docs/handoff-archive/2026-12.md`, `AI_HANDOFF.md` |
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

### 2026-12-22 — Claude Code (Unity) — U2.0.2 first stable frame: capture and PC extractor prepared

- **Commits.** Claim `c809898` on `7c184fb`, `0329043` (work), then this records and release commit (`[skip ci]`). Owner Q186 A: advance
  U2.0.2 while the physical iPhone verification is pending.
- **Completed (U2.0.2.1).** The Stats export now carries the raw first 1,200 frames of the launch (`launchTrace`), and
  `unity/Tools/first-stable-frame.mjs` computes the figure from it ([rules and procedure](unity/README.md#u202-first-stable-frame)).
- **Not closed.** Xcode has not compiled the changed plugin (U2.0.2.2) and no iPhone has produced a trace (U2.0.2.3). U2.1-G stays blocked.
- **Deploys.** `0329043` redeployed **Pages** ([run 51084040305](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51084040305)) because
  `unity/README.md` and `unity/Tools` changed, and ran the .NET (`51084040309`) and Capacitor (`51084040724`) builds, all success, with no change
  under `src/`. **Render did not redeploy** (same contract). This commit deploys nothing.
- **Checks.** EditMode 143/143, PlayMode 26/26, extractor 8/8, clean export with 0 errors and 0 warnings, `dotnet test` 86/86, `pnpm typecheck`,
  `pnpm test` (1,815 passed, 19 skipped), `pnpm build` ([evidence](docs/plans/pending/unity-u2-evidence.md#u202-engineering-2026-12-22)).
  Not run: browser, duel and `test:legacy` suites locally (no `src/` or `server/` change).
- **Pending physical verification.** NET-02.3.2.3, U2.2.3, U2.0.1, U2.0.2.3 and NET-02.2a.5.1.3. Nothing from this turn has run on an iPhone.
- **Unresolved.** The approved definition asks for a monotonic process start; iOS gives it on the wall clock, so it is converted to the display
  clock. The owner accepts this or not when U2.0.2 closes. Also NET-02.3.3, U2.1-G and OI-16. No independent review of this turn yet.
- **Next action.** Unchanged. Owner: the [iPhone session](unity/README.md#owner-iphone-session-u201-u223-net-0232) with the `c3f929f` IPA.
  Then Unity records it (NET-02.3.2.4, `claude --agent unity`).

### 2026-12-22 — Claude Code (Unity) — NET-02.3.2.1–.2: all 80 races in the app, hosted IPA verified

- **Commits.** Claim `d7cadf0` on `e26a9ab`, `26d4133` (exact track numbers, Q185 A), `5269082` (corpus run and PC checker), `c3f929f` (test
  fix), then this records and release commit (`[skip ci]`). The owner answered A to Q183, Q184 and Q185.
- **Completed.** **Stats > Corpus** replays the 80 recorded races, compares every tick hash and exports a file that
  `unity/Tools/corpus-result.mjs` checks on the PC ([how it works](unity/README.md#net-0232-full-corpus-run)).
- **Finding (verified on the PC).** Unity's `double.Parse` reads 13 track contract numbers one bit wrong; 17 of 80 races diverged in the
  Editor. Fixed in `TrackContractReader.cs`: now 80 of 80, 194,615 hashes, 195 CPU presses. That the phone had the same fault is assumed.
- **Hosted build.** [Run 50987389375](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50987389375) passed on `c3f929f`. IPA
  `0720b85d…9d89e`, 50,588,665 bytes (3.1 MB more), every pack inside byte for byte
  ([evidence](docs/plans/pending/unity-u2-evidence.md#net-02322-verification-2026-12-22)).
- **Deploys.** The `5269082` push redeployed **Pages** and ran the .NET and Capacitor builds, all success, with no change under `src/`.
  **Render did not redeploy.** This commit deploys nothing.
- **Checks.** EditMode 142/142, PlayMode 24/24, `dotnet test` 86/86, `test_hybrid.py` 49/49, `pnpm typecheck`, `pnpm test` (1,815 passed,
  19 skipped), `pnpm build`. Not run: browser, duel and `test:legacy` suites locally (no `src/` or `server/` change).
- **Pending physical verification.** NET-02.3.2.3, U2.2.3, U2.0.1 and NET-02.2a.5.1.3. Nothing from this turn has run on an iPhone.
- **Next action.** Owner: the [iPhone session](unity/README.md#owner-iphone-session-u201-u223-net-0232). Then Unity records it
  (NET-02.3.2.4, `claude --agent unity`).

### 2026-12-22 — Claude Code (Unity) — NET-02.3.2 plan (no code), hook path fix

- **Commits.** Claim `0f5ff22` on `96c88e9`, `8d68d51` (hook path), then this records and release commit. All `[skip ci]`:
  nothing deploys.
- **Completed.** [Plan for the full-corpus run in the hosted IPA](docs/plans/pending/unity-u2-delivery.md#net-0232-full-corpus-run-on-the-iphone):
  loader, packed fixtures (about 2.8 MB, against 5.8 MB unpacked), result export, PC checker, gates, owner session, file scope.
  [Measurements](docs/plans/pending/unity-u2-evidence.md#net-0232-planning-evidence-2026-12-22). U1.1 acceptance (2026-12-12)
  and the queue row were confirmed first.
- **Waiting for the owner.** Q183 (approve the plan and file scope) and Q184 (math vectors in the app). **No answer yet.**
- **Tooling, owner request.** `.claude/settings.json` now finds `block-dangerous.mjs` from any folder. Before, it crashed when
  the shell was in a subfolder such as `unity/`, and a crashed hook lets the command through. Checked from `unity/`: a banned
  text is blocked. Python 3.12 was also added to the owner's user PATH (machine setting, not in git).
- **Checks.** `pnpm test` (1,815 passed, 19 skipped), new plan links, the .NET `corpus` run on the PC (80 of 80). Not run, because only
  documentation and one Claude setting changed: `pnpm typecheck`, `pnpm build`, Unity, `dotnet test`, browser and duel suites.
- **Pending physical verification.** NET-02.3.2, U2.2.3, U2.0.1 and NET-02.2a.5.1.3. Under the plan the iPhone session uses the
  new IPA for all native checks, so the `a574848` IPA in `unity/README.md` need not be installed first.
- **Next action.** Owner: answer Q183 and Q184. Then Unity takes NET-02.3.2.1–.2 (`claude --agent unity`,
  [Next queue row 2](docs/plans/PROGRESS.md#next-queue)).

### 2026-12-22 — Claude Code (Netcode) — NET-02.3.1 full-corpus runner, x64 and arm64

- **Commits.** Claim `bc2dc9b` on `28cdee6`, scope record `4b5fd65`, `8c235d3` (runner), `0486ea5` (two CI legs), then this
  records and release commit (`[skip ci]`). The owner approved the plan, the `dotnet/` and workflow files and the push.
- **Completed.** `corpus` replays all 80 U2 races, keeps going after a failure and writes a report per leg;
  [dotnet-core.yml](.github/workflows/dotnet-core.yml) runs it on x64 and arm64. **0 divergences on both**: 80 of 80 races,
  194,615 tick hashes, 195 CPU presses, 86/86 tests
  ([run 50956404364](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50956404364) ·
  [evidence](docs/plans/pending/unity-u2-evidence.md#net-0231-verification-2026-12-22) ·
  [how to run](dotnet/README.md#full-corpus-run-net-0231)). A negative control on each leg lists its four tampered runs.
- **Deploys.** The push redeployed **Pages** (run `50956404540`) and built the Capacitor IPA (`50956404348`), both
  success, with no change under `src/`. **Render did not redeploy** (the room server already runs the same contract).
- **Checks.** `pnpm typecheck`, `pnpm test` (1,815 passed, 19 skipped), `pnpm build`, `dotnet test` (86/86), local Windows
  corpus run. Not run locally: browser, duel and `test:legacy` suites (no `src/` or `server/` change; Pages CI ran its own).
- **Pending physical verification.** The U2.2.3 iPhone hash run and NET-02.3.2 are still **pending**. The arm64 leg uses the
  .NET runtime, not IL2CPP, so it does not stand in for the phone.
- **For the next role (verified).** The runner and its fixture loader are in `dotnet/RoadsterRace.Divergence/`; Core has no
  corpus loader. The app needs its own, plus the two fixture sets (about 5.1 MB compressed).
- **Unresolved.** NET-02.3.2, NET-02.3.3 (owner: floats or fixed-point), U2.2.3 and U2.0.1 (iPhone). Independent review not
  requested; U2.REV-2's scope does not name this runner, so the PM decides.
- **Next action.** Unity: plan the NET-02.3.2 full-corpus run in the hosted IPA (`claude --agent unity`,
  [Next queue row 2](docs/plans/PROGRESS.md#next-queue)), before the owner iPhone session.

### 2026-12-22 — Claude Code (Unity) — U2.2.1–.3 live simulation, four-car Tahoe run and hash self-check

- **Commits.** Claim `09e8ccd` on `b232d85`, scope record `fa55218`, `e67de6d` (.1), `1038348` (.2), `d295d09` (.3), records
  `a574848`, then this release (`[skip ci]`, documentation only). The work push deployed **Pages** and ran the Capacitor IPA and
  .NET CI, all green. `src/` and `server/` are unchanged, so Render did not redeploy. One turn under Q174 A; the owner approved the
  plan, the files and keeping the turn for the hosted build.
- **Completed.** **Live** on Tahoe runs the C# race through a 60 Hz host with interpolated views and no Unity physics; Replay stays
  the default. Four cars loop the recorded easy, normal and hard Solo races. Each race is checked against its recorded hashes, on
  screen and in the export, with step times. [How it works](unity/README.md#u22-live-simulation-on-tahoe) ·
  [evidence](docs/plans/pending/unity-u2-evidence.md#u2213-verification-2026-12-21).
  - All four races match every compared hash and finish time in the Editor, at several frame rates.
  - Step time in the Editor (Mono), four cars: p50 1.57 ms, p99 2.48 ms. Not a phone figure.
  - Hosted build [50924455370](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50924455370) passed on `a574848`; IPA verified,
    SHA-256 `286af74d…52b7a1`. This also covers the compile half of U2.0.1.
- **Checks.** EditMode 137/137 and PlayMode 22/22 (also in the clean export), `test_hybrid.py` 49/49, `pnpm typecheck`, `pnpm test`
  (1,815 passed, 19 skipped), `pnpm build`, `pnpm test:legacy` (30/30), `dotnet test` (86/86). Not run: any device, and the browser
  and duel suites locally (Pages CI ran its own).
- **Pending physical verification.** U2.2.3 still needs the iPhone to produce the hashes
  ([owner check](unity/README.md#u223-owner-check-iphone-16-pro-max)), in the same session as U2.0.1.
- **Limits.** Tapping Live with four cars plans the CPU routes on the main thread: about 2.3 s without response in the Editor,
  not measured on the phone. One circuit, one lap; the full corpus is NET-02.3.2. Pads do not control the scripted car.
  Independent review not requested; U2.REV-2's scope (multi-car, CPU, rules) does not name this host code, so the PM decides.
- **Next action.** Netcode: NET-02.3.1 full-corpus runner with x64 and arm64 CI legs (`claude --agent netcode`,
  [Next queue row 2](docs/plans/PROGRESS.md#next-queue)); row 1 (AUD-01.1) opens on 2026-12-27.

### 2026-12-21 — Claude Code (Netcode) — NET-02.2c.1–.2 rules and NET-02.4 checkpoints

- **Commits.** Claim `b79c186` on `23a78e4`, scope record `c4ee139`, standings `b46a746` (.2c.1), points and series
  `52d9139` (.2c.2), compact checkpoint `7926152` (.4), then this release. The push deploys **Pages** and runs the
  Capacitor IPA and .NET CI, because `tools/`, `tests/` and `fixtures/` changed. `src/` and `server/` are unchanged, so
  Render does not redeploy. One turn under Q174 A at contact v3 (Q173 A), with Q181 A (one-off scope) and Q182 A (what
  the size gate covers).
- **Completed.** C# `Rules/` (course standings, shared ranks, both points tables, series and round ranks) and
  `CompactCheckpoint` (lossless binary, state hash included, verified before the race changes;
  [layout](dotnet/README.md#compact-checkpoint-net-024)). Vectors from the TypeScript code are in `fixtures/net/rules-u2`.
  - Gates met: standings match at all 194,615 ticks of the 80 U2 races; 342 series and the stored `tournament.json`
    results match; restored races keep identical hashes over 196,892 checkpoints.
  - Size: largest recorded checkpoint 1,391 B (six cars; limit 1,500).
  - The CPU pace limit is outside `stateHash` and the NET-01.2 fields but is needed: without it all 34 Solo races
    diverged. The compact format carries it.
  - [Evidence](docs/plans/pending/unity-u2-evidence.md#net-022c12-and-net-024-verification-2026-12-21).
- **Above the limit (not gated, Q182 A).** A built six-car, six-lap worst case is 2,159 B, above the plan's 1.7 KB
  estimate. Two simulated six-car, six-lap races without presses peak at 1,340 B. NET-03 should measure long six-car
  races before relying on 1.5 KB.
- **Checks.** `pnpm typecheck`, `pnpm test` (1,815 passed, 19 skipped), `pnpm build`, `pnpm test:legacy` (30/30 match
  HEAD), `dotnet build` (0 warnings), `dotnet test -c Release` (86/86) and all ten vector generators in verify mode
  passed. Not run: duel browser suites and `duel:build` (no `src`, `server/` or protocol change), browser specs, Unity
  Editor/IL2CPP/device (NET-02.3.2). The new `.meta` files have not been opened in Unity.
- **Limits.** No TypeScript checkpoint implementation; encode and restore time not measured; the wire message still
  sends `state` as JSON and keeps `acks` and `pending` outside the checkpoint (NET-03.1 decides). Independent review:
  U2.REV-2 within AUD-01.1 (Q175 A).
- **Next action.** Unity: U2.2.1–.3, one turn (`claude --agent unity`,
  [Next queue row 2](docs/plans/PROGRESS.md#next-queue)); row 1 (AUD-01.1) opens on 2026-12-27.

### 2026-12-21 — Claude Code (Netcode) — NET-02.5.2–.3 CPU planner and Solo parity

- **Commits.** Claim `e092f9c` on `fc733b4`, planner, profiles and planned grip `52d1321` (.2), Solo recording `d96e144`
  C# Solo replay `23a5c30` (.3) and manifest exclusion `f90fa73`, then this release. The push deploys **Pages** and runs the Capacitor IPA and .NET CI,
  because `tools/`, `tests/` and `fixtures/` changed. `src/` and `server/` are unchanged, so Render does not redeploy.
  One turn under Q174 A at contact v3 (Q173 A), with Q178 A (one-off scope), Q179 A (34 Solo races) and Q180 A (tick order).
- **Completed.** `Computer/` in the C# core ports `computer.ts`: `ComputerPlanner`, `DriverProfiles`, `PlannedGrip` (read
  only by the Thrust decision; a source test guards the car's real surface query) and `ComputerController`.
  - The 34 Solo races were recorded under the Q146 twin in `fixtures/net/solo-u2` (1.41 MB). A second recording matched
    all 35 files byte for byte.
  - Gates met: all 90 NET-02.5.1 routes (88,187 points) match bit for bit. All 34 Solo races match every tick hash
    (75,049 ticks), all 102 CPU route digests, all 195 CPU presses in order, 274 snapshots field by field and the finish
    times.
  - Twin vectors also match: 27,690 planned-grip values, 55,152 Thrust decisions, 384,173 seat-ticks of controller
    decisions in multi-car traffic, and 7,746 synthetic Hop predictions.
  - The divergence tool gains `solo`: the Solo step takes 135 µs and the controller 0.65 µs per tick on this PC.
    Capitan Yosemite Solo is the heaviest at about 0.56 ms per step (desktop JIT; for U2.1-G awareness).
  - [Evidence](docs/plans/pending/unity-u2-evidence.md#net-02523-verification-2026-12-21) includes the negative controls.
- **Gate failure, fixed with owner approval.** The first full `pnpm test` failed in `reference-manifest.test.ts`, because
  the new `fixtures/net/solo-u2` was not excluded from the historical U0.2 manifest. With one-off approval outside the
  Q178 scope, `f90fa73` adds it to the U2 exclusion list in `tools/reference-manifest.ts`, as `9c17744` did for `cpu`.
  `manifest.json` is unchanged.
- **Checks.** `pnpm typecheck`, `pnpm test` after the fix (1,814 passed, 19 skipped), `pnpm build`, `pnpm test:legacy`
  (30/30 match HEAD), `dotnet build` (0 warnings) and `dotnet test -c Release` (78/78) passed. All nine vector generators
  passed in verify mode (drawing-stage, drawing-route, race-ticks, multi-car, computer, controller, vehicle-flight,
  -ground and -recovery). Not run: duel suites and
  `duel:build` (no `src`, `server/` or protocol change), browser specs (OI-12, no `src` change), Unity
  Editor/IL2CPP/device (NET-02.3.2). The hand-written `.meta` files have not been opened in Unity.
- **Limits.** Four Hop flight details (minimum flight, barrier sweep, landing margin, heading tolerance) are not
  discriminated by any race or vector. Neither are the third braking pass or the 22 m/s crest floor, which are no-ops on
  every fixture line. The CPU lines never cross a surface transition, so drawn and weaving lines test the planned-grip
  lookup. Independent review: U2.REV-2 within AUD-01.1 (Q175 A).
- **For the PM.** `fixtures/reference/races/README.md` (U0.3) still says five seconds of ghosting for the Solo races; its
  index says contact v3.
- **Next action.** Netcode: NET-02.2c.1–.2 plus NET-02.4 rules and checkpoints, one turn
  ([Next queue row 1](docs/plans/PROGRESS.md#next-queue)).

### 2026-12-21 — Claude Code (Netcode) — NET-02.2b.2–.4 multi-car C# port

- **Commits.** Claim `ab7442a` on `52abd26`, corpus recording `b785222` (.4), grid, stepping, ghost and occupancy
  `fceed18` (.2), swept contacts, impulses and scrapes `d4a69ca` (.3), replay, tool and docs `fc32144` (.4), then this
  release. The push deploys **Pages** (and runs the Capacitor IPA and .NET CI, as `tools/`, `tests/` and `fixtures/`
  changed). `src/core` and `server/` are unchanged, so Render does not redeploy. One turn under Q174 A, contact v3
  with the 3 s ghost (Q173 A), with the owner-approved one-off scope, no A-param loader and the shared stepper.
- **Completed.** `StartingGrid`, `VehicleContact` and `LocalRace`/`RaceStepper` port the multi-car grid and fixed
  step. `SingleCarRace` is now a one-car `LocalRace`. The 36 multi-car corpus-2 races were recorded under the Q146 twin.
  A second recording reproduced all 47 files byte for byte, and the historical corpus and manifest are unchanged.
  - Gates met: all 36 races match every tick hash (96,693 ticks), the 342 snapshots field by field, and finish times bit
    for bit. Grid (452), ghost (20 races), contact-function (2,040) and resolved-pair (12,642) vectors match.
  - 4 cars run at 95–96 µs per step in .NET Release on this PC (two clean runs; desktop JIT, not the IL2CPP gate).
  - [Evidence](docs/plans/pending/unity-u2-evidence.md#net-022b24-verification-2026-12-21) includes the negative
    controls and the historical comparison: Grand Canyon 2-car differs by 49 ticks, the others by at most 6.8e-10 s.
- **OI-12 (Q176 A), for the PM to put in the OI-12 row.** A fresh Vite dev server and one headless Chrome load took 419 s
  cold (DOMContentLoaded 414 s); a second load reached `load` in 226 s. The PC had 58 GB free. The cause is still not
  established; details are in the evidence. I did not edit OPEN_ISSUES.md.
- **Checks.** `pnpm typecheck`, `pnpm test` (1,809 passed, 19 skipped), `pnpm build`, `pnpm test:legacy` (30/30 match
  HEAD), `dotnet build` of the solution (0 warnings) and `dotnet test -c Release` (70/70; each commit built and tested
  in its own worktree: 63, 64, 68 and 70). The five vector generators passed in verify mode, and the divergence tool matched
  all 46 races. Not run: duel suites and `duel:build` (no `src/core`, `server/` or protocol change), browser specs (OI-12),
  Unity Editor/IL2CPP/device (NET-02.3.2). The hand-written Unity `.meta` files have not been opened in Unity.
- **Limits.** An unstable staggered-grid sort is not detectable by the vectors (the port's sort is stable by
  construction). Seven- and eight-car races are not covered. Independent review is U2.REV-2 within AUD-01.1 (Q175 A).
- **Next action.** Netcode: NET-02.5.2–.3 CPU planner and Solo parity, one turn
  ([Next queue row 1](docs/plans/PROGRESS.md#next-queue)).

### 2026-12-21 — Claude Code (Netcode) — NET-02.2a.5.1.2 F1 author response

- **Commits.** Claim `331fbf0` on `68fa8a6`, fix `cc34337`, [response](docs/reviews/2026-12-21-codex-net-02-2a-5-1-2.md#response-by-the-author-of-the-reviewed-work) and queue `616119d`, then this release. The push deploys **Pages only**. `src/core` and `server/` are unchanged, so Render does not redeploy.
- **F1 accepted and fixed** (owner Q172 A again for `tools/drawing-traces.ts`, `tests/unit/reference-drawing.test.ts` and the fixtures). Of 80 notes that state a verdict, only Golden Gate `lift-road-41` was wrong: it read rejected but is accepted, because its 29.79 m step is within the 32 m limit. The generator now accounts for the step limit, and a new test checks every stated verdict against its stored outcome; it failed on the old fixture. After regeneration only that note changed. No event, result, outcome or route digest changed, and nine circuit files are byte-identical.
- **Closed.** NET-02.2a.5.1.2 is in the closed-items log, and the Next queue is renumbered 1–6. NET-02.2a.5.1.3 stays pending in the owner device session.
- **Checks.** Typecheck, unit tests (1,809 passed, 19 skipped), build, legacy (30/30), both drawing vector generators in verify mode (193/183/124/18/124,156, the same as the review) and Release .NET (63/63) passed. Not run: duel suites and `duel:build` (no online or `src/core` change). Browser drawing specs are left to CI (OI-12). I did not wait to verify the CI, Pages deploy or public-smoke results for this push.
- **Next action.** Netcode: NET-02.2b.2–.4 multi-car, one turn ([Next queue row 1](docs/plans/PROGRESS.md#next-queue)).

### 2026-12-21 — Codex (Reviewer) — NET-02.2a.5.1.2 early-lift review

- **Commits.** Claim `68a7f6e` on `be797a2`, [review and index](docs/reviews/2026-12-21-codex-net-02-2a-5-1-2.md) `d74f93c`, then this release. Documentation only, no Pages or Render deployment.
- **Verdict.** `f60b907` passes the runtime checks. Both compilers accepted Launchsite 448/452 and exactly 40 m on ten tracks. All 285 prior acceptances were identical. Q146 matched C# on 371 inputs per revision. OI-17 and PAR-072 stay closed. One P2 concerns the incorrect rejection note for Golden Gate's accepted 41 m fixture.
- **Checks.** Typecheck, unit (1,799 passed, 19 skipped), build, legacy (30/30), both vector generators, 90 CPU routes, Release .NET (63/63), ten race replays, duel build, 36 server probes and local duels (31 passed, three Radio skips, manual server teardown) passed. Verified [CI including browser groups, deploy and public smoke](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50817475748) and live Render `dc13b80` against the local contract.
- **Limits.** Used CI for drawing specs (OI-12). No Unity Editor, IL2CPP or hardware run. NET-02.2a.5.1.3 remains optional and pending in the owner iPhone session.
- **Next action.** Netcode author to answer [NET-02.2a.5.1.2 F1](docs/reviews/2026-12-21-codex-net-02-2a-5-1-2.md#response-by-the-author-of-the-reviewed-work) before NET-02.2b.2.

### 2026-12-21 — Claude Code (PM) — Queue consolidated (Q174–Q177 A); handoff archived

- **Commits.** Claim `4181f71` on `3f4c269`, then the edits, this entry and the release in one commit. `[skip ci]`, docs
  only, **no Pages or Render deployment**.
- **Owner decisions (all A, the recommended options).** Q174 group the remaining U2 work into fewer turns. Q175 merge
  U2.REV-2 into AUD-01.1 and keep the early-lift review first. Q176 record the OI-12 cold page-load time inside row 2's
  checks. Q177 archive the older handoff entries. [Decision log](docs/plans/PROGRESS.md#decision-log-owner-decisions-from-2026-12-14)
- **Completed.**
  - The [Next queue](docs/plans/PROGRESS.md#next-queue) is seven rows. Rows 2 to 4 and 6 are grouped Netcode and Unity
    turns: NET-02.2b.2–.4, NET-02.5.2–.3, NET-02.2c.1–.2 with NET-02.4, and U2.2.1–.3. Each is one claim, one commit per
    sub-task, full gates and one push at the end, and a stop-and-hand-off rule if a sub-task gate fails.
  - Row 5 is AUD-01.1 combined with U2.REV-2, not before 2026-12-27 and after row 4. Row 7 holds NET-02.3.x, U2.0.1/.2,
    U2.1-G and one owner iPhone session. Every ID and exit gate is kept; the U2 plan and the early-lift plan carry the
    same grouping note.
  - NET-02.2a.5.1.1 and NET-02.5.1 are in the Closed-items log. NET-02.2a.5.1.3 (optional iPhone check) moved into the
    owner device session and stays pending physical verification.
  - DOC-04.5: 27 entries from 2026-12-18 to 2026-12-21 (the "NET-02.2a.5 F1 early-lift response" entry and older) moved
    word for word to the [December archive](docs/handoff-archive/2026-12.md), newest first, links rewritten.
    `AI_HANDOFF.md` went from 79 KB to about 27 KB.
- **Open.** OI-12 (timing goes into row 2), OI-13/OI-14 (deferred, Q130 A), OI-8 (Q164 A). No review is waiting for
  an answer. GAME-06.5.3 stays deferred.
- **Checks run.** `pnpm typecheck`, `pnpm test` (157 files and 1,799 tests passed, 1 file and 19 tests skipped),
  `pnpm build` and `git diff --check` passed. **Not run:** browser and duel suites, `pnpm test:legacy`, `dotnet test`;
  no source changed. The moved entries' relative links were rewritten by pattern and the only anchor link into
  `AI_HANDOFF.md` (`#entries`) is unchanged.
- **Next action.** Codex Reviewer takes NET-02.2a.5.1.2 (queue row 1):
  [review task](docs/plans/pending/early-lift-closure.md#tasks).
