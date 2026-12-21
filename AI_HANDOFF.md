# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-21 | PM queue refresh: NET-02.2a and U2.REV-1 closed, Q161–Q166 recorded | `docs/plans/PROGRESS.md`, `docs/plans/pending/unity-u2-delivery.md`, `docs/plans/pending/starting-ghost-duration.md`, `docs/OPEN_ISSUES.md`, `AI_HANDOFF.md`, `docs/handoff-archive/2026-12.md` |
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
  [Evidence](docs/plans/pending/unity-u2-delivery.md#net-022a-integration-verification-2026-12-20).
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
  The .7 `NotSupportedException` stops are gone. [Plan section](docs/plans/pending/unity-u2-delivery.md#net-022a8-verification-2026-12-20).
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
  - Updated the [plan section](docs/plans/pending/unity-u2-delivery.md#net-022a7-verification-2026-12-20) and the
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
- **Owner decision 2026-12-20.** "Approve checking every substep for the .7 gate, like .6": tick hashes move to NET-02.2a. Recorded in the [U2 plan row and .7 section](docs/plans/pending/unity-u2-delivery.md#net-022a7-verification-2026-12-20).
- **Completed.** `CarSimulation` ports presses and outcomes, ramp, crest and ski launches, falls, and flight: guidance, gravity, jump and Fleet deck approval, landing, and Hop obstacle permission. A call that would recover the car throws until NET-02.2a.8. `vehicle-flight.mjs` records 45 races (3.18 MB): the corpus substeps .6 leaves out, every substep of 7 jump races and 12 Hop lane races, plus 16 Hop-miss, barrier and fall races. All 97,009 digests, every event and outcome, and the 19 recovery stops match; counts are pinned.
- **Negative controls.** A one-bit vertical-velocity change (a test). Each reverted, Hop gravity +1e-9, no Hop permission, Thrust along the heading in flight and the splash threshold +0.1 m all fail the replay.
- **Scope note.** The claim row named `vehicle-*`; the turn also edited `VehicleFlightTests.cs` (new) and made helpers in `VehicleGroundTests.cs` internal (visibility only). The lane projection and corridor test are copied into `CarSimulation` because `RouteCompiler`'s copies are private.
- **Checks.** Flight and ground vector stale checks (byte-identical), Release build (0 warnings), 51/51 .NET tests, Linux CI above, pnpm typecheck, test (1,792 passed, 19 skipped), build, new-link and diff checks. Not run: legacy (no TS change), duel suites and duel:build (no online or server change), Unity Editor, IL2CPP, device, native V8.
- **Unresolved.** NET-02.2a.5 F1, Q149, NET-02.3.2/F10, U2.0.1/.2, OI-16. Coverage gaps are in the plan's limits: a manual Hop entering a corridor in flight is exercised only on the Fleet support ramps, and four lanes have no in-flight miss. The PROGRESS.md intro paragraph (PM text) still says .6 review pending; row 1 is updated.
- **Next action.** Codex Reviewer, Astra High: independently review NET-02.2a.7 against the [verification section](docs/plans/pending/unity-u2-delivery.md#net-022a7-verification-2026-12-20) (reproduce `vehicle-flight.mjs`, run `dotnet test dotnet/RoadsterRace.slnx -c Release`); NET-02.2a.8 can follow.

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
- **Completed.** [Response](docs/reviews/2026-12-20-codex-net-02-2a-6.md#response-by-the-author-of-the-reviewed-work): F1 and F2 accepted. Generator keeps every substep of races with contact; vectors 1.69 MB, 16 races, 63,029 substeps, 13 collision events, matching the reviewer's replay. Test pins race IDs, per-race counts and collisions. New transition test samples Newport Island 0.6 m past the clear edge (blend 0.5). [Plan section](docs/plans/pending/unity-u2-delivery.md#net-022a6-verification-2026-12-18) and review index updated. No physics, Geometry or fixture change.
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
- **Next action.** NET-02.2a.6 independent ground dynamics verification on Codex CLI, GPT-6.3 Astra High, using the [U2 evidence and reproduction](docs/plans/pending/unity-u2-delivery.md#net-022a6-verification-2026-12-18).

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
    the row stays review pending ([record](docs/plans/pending/unity-u2-delivery.md#net-022a5-verification-2026-12-18)).
  - **NET-02.2a.6:** the ground path of `integrate` is ported to `unity/Assets/RoadsterRace/Core/Vehicle/`. Hop,
    Thrust, flight and recovery throw until .7 and .8.
    The exit gate changed to every pure-ground substep (D1 A), and per-tick hashes move to the NET-02.2a row
    ([evidence](docs/plans/pending/unity-u2-delivery.md#net-022a6-verification-2026-12-18)).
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
  route contacts and hazard spans. No Geometry, web, server or fixture changes. [Evidence](docs/plans/pending/unity-u2-delivery.md#net-022a5-verification-2026-12-18).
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
- **Evidence.** [Owner accepted exact Q146 parity and measured native differences](docs/plans/pending/unity-u2-delivery.md#net-022a4-verification-2026-12-18).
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
- **Evidence.** [NET-02.2a.3](docs/plans/pending/unity-u2-delivery.md#net-022a3-verification-2026-12-18)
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
  matched their claim baseline. [Evidence](docs/plans/pending/unity-u2-delivery.md#net-022a2-verification-2026-12-18)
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
  baseline. [Evidence](docs/plans/pending/unity-u2-delivery.md#net-022a1-verification-2026-12-18)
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
  schedules and event counts match. [Inventory and per-circuit differences](docs/plans/pending/unity-u2-delivery.md#u2r4-verification-2026-12-18)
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
  match the claim baseline. [U2.R.3 evidence](docs/plans/pending/unity-u2-delivery.md#u2r3-verification-2026-12-18)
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
  [U2.R.2 evidence](docs/plans/pending/unity-u2-delivery.md#u2r2-verification-2026-12-18)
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

### 2026-12-17 — ChatGPT/Codex (PM) — U2.R.1 and CI-01.1 closed

- **Commits.** Claim `07248a7`, planning `823bbac`, then release. Docs only, `[skip ci]`; no builds or deployments initiated.
- **Closed.** U2.R.1 on `4c185f6` and release `0ccb013`: eight shared Q146 C# functions, published accuracy and edge-case evidence, Windows/Linux output hash agreement (2.4M outputs); Linux job log independently confirms 26/26, no warnings/errors. [Record](docs/plans/pending/unity-u2-delivery.md#u2r1-closure-2026-12-17).
- **Closed.** CI-01.1: verified normal push `80507b5..4c185f6` changed five files only under ignored paths, sole push run 50094891853 (.NET) succeeded; Pages/Capacitor IPA absent. [Record](docs/plans/pending/unity-u2-delivery.md#ci-011-closure-2026-12-17). Q158 unchanged.
- **Preserved.** Canonical tracks, historical fixtures, live web math, all OIs, owner decisions and audit triggers. U2.R.2 retains native realization before injection; operation order and NaN class equivalence clarified from published spec, signed zero and other bits exact. U2.R.3 shared vectors and NET-02.3.2 device checks remain pending; no Unity/IL2CPP compilation claimed.
- **Checks/tools.** Reused complete unchanged AGENTS and routing/PM guidance, verified remote claim, ancestry, file scope, Actions jobs/log and plan changes with connected GitHub. Ref update with expected SHA failed twice; confirmed main still unchanged, local git fallback unavailable (DNS), then used normal non-force ref updates from exact parent. No rerun of local accuracy sweep or web/Unity tests; no specialist skill/install/delegate.
- **Next action.** U2.R.2, Developer, Codex GPT-6.2 Sol High:

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
git pull --ff-only origin main
.\tools\launch-codex.ps1 -Agent developer -Task U2.R.2
```

### 2026-12-17 — Claude Code (Netcode) — U2.R.1: shared C# math, eight functions

- **Commits.** Claim `80507b5` (holder confirmed on GitHub), work `4c185f6`, then this release (`[skip ci]`). Nothing deployed: no Pages, no Render.
- **Done.** [`SharedMath.cs`](unity/Assets/RoadsterRace/Core/Determinism/SharedMath.cs): `Sin`, `Cos`, `Atan2`, `Exp`, two-argument `Hypot`, JavaScript `Round`, `Min`/`Max` (2, 3, 5 arguments and span/array, empty identity). Only IEEE basic operations, `sqrt`, `floor`, `abs` and exact integer work. Specification and accuracy table: [`dotnet/README.md`](dotnet/README.md#shared-math-u2r1-q146). 15 new tests.
- **Accuracy (measured maxima, 1,000,000 samples per range, Windows x64).** `Sin` 0.78, `Cos` 0.77, `Exp` 0.88, `Hypot` 1.17, `Atan2` 1.43 ulp over the R6 ranges and wider domains (sin and cos to 2^1023). The reference is 256-bit integer arithmetic; a negative control shows it detects a 3-ulp error.
- **Edge cases.** ±0, subnormal, huge, infinities, NaN, round ties, mixed-zero min/max, arrays up to 626. The 92 rows of the `atan2`, `hypot` and `round` tables were also checked against V8: all equal.
- **Same bits on Windows and Linux x64.** A hash of 2,400,000 outputs recorded on Windows passes on Linux CI. iPhone not measured (NET-02.3.2).
- **CI-01.1 observed as expected.** Normal push `80507b5..4c185f6`, five files, all under `dotnet/**` and `unity/Assets/RoadsterRace/Core/Determinism/**`. [Core on Linux .NET 50094891853](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50094891853) succeeded, 26 of 26; it is the only run for that SHA, so Pages and the Capacitor IPA were skipped. PM can close the row.
- **For U2.R.2 (twin).** Copy the operation order exactly. 2^k is built from exponent bits: use a typed array, not `**`. In `ReduceLarge` use multiplication and `Math.floor` for shifts past 32 bits (values stay below 2^53). `double.NaN` and JavaScript's NaN have different bits: compare NaNs as equal. `MathProbe` is unchanged; its new rows are U2.R.2's.
- **Preserved.** `src/**`, `fixtures/**`, `server/**`, canonical tracks and live web math untouched. Plan and queue rows left for the PM.
- **Checks run.** .NET build (0 warnings) and 26 of 26 tests on Windows and Linux; `pnpm typecheck`, `pnpm test` (1,777 passed, 19 skipped), `pnpm build`. **Not run:** browser and duel suites, `pnpm test:legacy` (no web or server change); a Unity Editor or IL2CPP compile (the netstandard2.1, C# 9 build stands in); speed was not measured.
- **Tools.** Routing row U2: pure C#, `dotnet test`, `git`, `gh`, Node. `csharp-ls` is not installed and was not needed. GitHub MCP failed to connect (400). No specialist skill or helper used.
- **Next action.** PM closes U2.R.1 and CI-01.1. Then **U2.R.2** (Developer, Codex GPT-6.2 Sol High), the JavaScript twin in the [U2 plan](docs/plans/pending/unity-u2-delivery.md#u2r--shared-deterministic-math-q146-a):

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
git pull --ff-only origin main
git log -1 --format='%h %s'
Select-String -Path AI_HANDOFF.md -Pattern '^\| none' | Select-Object -First 1
.\tools\launch-codex.ps1 -Agent developer -Task U2.R.2
```

### 2026-12-17 — ChatGPT/Codex (PM) — CI-01 and U2.R.0 closed; Q146 extended

- **Commits.** Claim `e8a0e94` (confirmed on GitHub), planning `5dfcc7a`, then this release. Documentation only, `[skip ci]`; no build or deployment initiated.
- **Closed.** CI-01 engineering `6860bc2`: verified Pages run 50072663082 (all 26 jobs, deploy and public-smoke) and Capacitor IPA run 50072662970 successful. Published filter-test evidence accepted; **CI-01.1 live skip still pending**, observe on first eligible normal C#-only push with .NET CI; no dummy push, no expanded ignores. [Record](docs/plans/pending/unity-u2-delivery.md#ci-01-closure-2026-12-17).
- **Closed.** U2.R.0 `f170944`, release `62f9de8`: published inventory and 46/46 matching corpus races; 1.623B dynamic calls. Owner-directed Q146 scope amendment adds two-argument hypot and JavaScript round to the six; signed zero, arity and R6 domains in U2.R.1–.3. [Record](docs/plans/pending/unity-u2-delivery.md#u2r0-closure-2026-12-17), [ADR-0011](docs/adr/0011-unity-netcode-inputs-plus-checkpoints-bake-off-net-vs-photon.md). Canonical track realization with native V8 math before injection; verify all ten checksums, preserve historical fixtures and live web math. U2.R.4 generator output separated; NET-02.2a.2 and CPU fixture preparation clarified.
- **Preserved.** Q149, Q157/Q158, NET-02.3.3 floats/fixed decision, F10, U2.0.1/.2, U2.1-G, U2 reviews, GAME-06.5 approvals, AUD-01.1 milestone/date, all OIs and historical evidence. No new product decision.
- **Checks/tools.** Read AGENTS, PM role, roster, relevant handoff, plan/ADR, inventory and routing guidance (reused unchanged routing); discovered skills/connectors, no specialist skill required. Connected GitHub exact-head tree/commit and non-force ref updates under owner request; ancestry, Actions job metadata, scoped diff and queue/dependency read-back checked. No independent census/filter-test rerun or local pnpm/Unity tests/builds; no installs or delegates.
- **Next action.** U2.R.1, Netcode, Claude Opus High:

```cmd
cd /d "C:\Users\alber\Documents\ChatGPT\RoadsterRace"
git pull --ff-only origin main
claude --agent netcode --model opus --effort high "Work on U2.R.1 in the approved U2 plan. Read mandatory instructions, claim the turn, implement the eight Q146 functions, verify, hand off and release. Observe CI-01.1 only if the push qualifies. Minimize tokens."
```

### 2026-12-17 — Claude Code (Netcode) — U2.R.0: `Math.*` inventory; `hypot` and `round` found beyond Q146

- **Commits.** Claim `1a901b9` (plain push, holder confirmed on GitHub), work `f170944`, then this release (`[skip ci]`, so no Pages or Render deploy; docs only).
- **Done.** [Inventory record](docs/benchmarks/2026-12-17-u2-r0-math-inventory.md): 625 `Math.*` uses in the 64 `src/core` files (583 calls + 42 constants; 527 reachable from the generator), 641 with `circuits.ts` and the recorder; a dynamic census of all 46 corpus races (1,623,288,017 calls, every race matching `fixtures/net/corpus/index.json`); per-function table, per-file matrix, locations, risks R1–R10. Evidence in `docs/benchmarks/results/u2-r0/` (`math-sites.tsv`, `census-corpus.json`, four scripts).
- **Findings (verified unless noted).**
  1. **Beyond Q146: `hypot` and `round`.** `hypot` is 16.1% of calls (260.7M, all two-argument) and V8's differs from `sqrt(x*x+z*z)` by up to 2 ulp (U1.6), so no corpus-2 tick can match without a shared one. `round` is 5.1% and differs by meaning (JS ties toward +∞ and `-0`; .NET ties to even). Not in the plan, ADR-0011, `dotnet/README.md` or the protocol doc. `tan`, `sign` run only at track build (deferred); `imul` is CPU only; `abs`, `floor`, `ceil`, `sqrt` are exact.
  2. The six cover 64.3% of calls. `max`/`min` are 62.7%. Signed zeros are real: 103,571 `max` and 137 `min` calls got `+0` and `-0` together; `atan2(+0, x<0)` 166,559 times; every `exp` zero argument is `-0`. Ranges: `sin` ±222 rad, `cos` ±11.3, `exp` [-49.5, -0]; no NaN, no `atan2(0,0)`.
  3. **Twin versus track build.** The track contract was exported on native V8 math; a twin installed before `src/core` loads would change track geometry by ulps (90.2M build-phase calls), so corpus-2 and the C# import would disagree. Install the twin after all circuits and lazy fields are realized, or regenerate the contract (U2.R.2 / NET-02.2a.2 call).
  4. `**` is always exponent 2 (7 lines); `x**2 === x*x` on V8 for 40M samples. Min/max need 2, 3, 5-argument and array forms (spreads up to 626). 9 `.sort` sites need a stable sort in C# (out of Math scope; not analysed).
  5. `record-net-corpus.mjs` writes to a fixed `fixtures/net/corpus/`; U2.R.4 needs an output option. Not run here (it would overwrite the historical corpus).
- **Owner notice (Q146 scope).** The exit gate says functions beyond the six are added under Q146 with owner notice: **`hypot` and `round`** are reported for that. The PM records the wording; no product decision is needed, but the owner should see it.
- **Preserved.** Live web math, `src/**`, `fixtures/**` (historical corpus), `server/**` and `ref-u0` (`a5ec9a2`) are untouched (`git diff --stat` over the turn: `AI_HANDOFF.md` and `docs/benchmarks/**` only). Plan and queue rows left for the PM to close; Q146 wording not edited.
- **Checks run.** Scanner cross-checked against `rg` per-function counts (identical); committed scripts re-run from `docs/benchmarks/results/u2-r0/` (identical scan output); census wrappers verified neutral (all 46 races match the index); relative links in the record resolve. **Not run:** `pnpm typecheck`, `pnpm test`, `pnpm build`, duel suites (no code, fixture or workflow change). Census not run on the 1p subset alone; `server/**`, `src/online/**`, `src/duels/**` Math use not counted.
- **Tools.** git, `rg`, Node scripts, no helper agents (the scan was one pass; nothing to delegate). No specialist skill applies (TypeScript inventory). The GitHub MCP server was not needed.
- **Next action.** PM records the Q146 additions and updates the U2.R.1–U2.R.3 scopes, then **U2.R.1** (Netcode, Claude Opus High): shared C# `Sin`, `Cos`, `Atan2`, `Exp`, `Hypot` (2 args), `Round` (JS semantics), `Min`/`Max` (2, 3, 5 and array forms) in `Determinism/**` with the R6 domains, algorithm spec in `dotnet/README.md`.

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
git pull --ff-only origin main
git log -1 --format='%h %s'
Select-String -Path AI_HANDOFF.md -Pattern '^\| none' | Select-Object -First 1
claude --agent netcode --model opus
```

### 2026-12-17 — Claude Code (Developer) — CI-01: C#-only pushes skip Pages and the Capacitor IPA

- **Commits.** Claim `3186742` (plain push, holder confirmed on GitHub), work `6860bc2`, then this release (`[skip ci]`).
- **Deploys.** `6860bc2` changes workflow files, so it runs both workflows and redeploys GitHub Pages with an unchanged web build. No `server/` change, so no Render deploy expected.
- **Done.** `dotnet/**` and `unity/Assets/**` added to push `paths-ignore` in `pages.yml` and `ios.yml`. The release-tree filter in `pages.yml` ignores the same paths and compares `unity/` one level down, so a C#-only push no longer blocks a web release in progress. A failed tree lookup stops the job instead of comparing partial output. PR triggers and `dotnet-core.yml` unchanged. CI wording updated in [ARCHITECTURE](docs/ARCHITECTURE.md) and [IOS_APP](docs/IOS_APP.md).
- **Checks run.** The step script extracted from `pages.yml`, run under `bash -e` with real GitHub tree responses: 5 real cases, 9 simulated changes (dotnet, Assets and docs publish; Tools, ProjectSettings, `.gitignore`, fixtures, src and `.github` do not) and one API failure (stops), all as expected. `pnpm typecheck`, `pnpm test` (1,777 passed, 19 skipped), `pnpm build`.
- **Not run.** Local browser and duel suites and `pnpm test:legacy` (no app, core or server change). No dummy C# push was made: the live skip is **not yet observed**; check it on the first C#-only push.
- **In progress at release.** Hosted runs on `6860bc2`: Pages 50072663082, IPA 50072662970. Both started, so GitHub accepts the files; results not yet known.
- **Finding (PM).** No existing commit touches only the ignored paths. `unity/README.md` is the only extra file in 4 recent C# commits, and any push containing it still runs both workflows, as Q158 A specifies. Keep it out of C# pushes, or ask the owner whether to ignore that one file too.
- **Preserved.** All dependencies, owner decisions, OIs, U2.0.1/U2.0.2, GAME-06.5 approvals and the AUD-01 trigger. Plan and queue rows left for PM to close.
- **Tools.** git, read-only `gh`, `test-runner` helper. No specialist skill applies. The GitHub MCP server returned 400, so `gh` was used.
- **Next action.** PM closes the CI-01 row after checking the two runs. Then **U2.R.0** (Netcode, Claude Sonnet High), the `Math.*` inventory in the [U2 plan](docs/plans/pending/unity-u2-delivery.md#u2r--shared-deterministic-math-q146-a):

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
git pull --ff-only origin main
git log -1 --format='%h %s'
gh run list --commit 6860bc260750e436f2edac4ddcaf3b7ba98440c4 --json workflowName,status,conclusion
claude --agent netcode --model sonnet
```

### 2026-12-17 — ChatGPT/Codex (PM) — U2.0 engineering closed; CI-01 next

- **Commits.** Claim `7fa3a16` (confirmed on GitHub), planning `2e0d0ac`, then this release. All docs-only `[skip ci]`; no build or deployment initiated.
- **Closed.** U2.0 engineering, not device acceptance: [record](docs/plans/pending/unity-u2-delivery.md#u20-engineering-closure-2026-12-17). Verified main ancestry of `92ed083`, `c4c6a4a`, `42ea1eb`; F6 answered. Committed Windows evidence and handoff agree on 126/126 EditMode + 20/20 PlayMode (146/146), no skips/drift or export errors. Original local NUnit XML/archive not available in this evidence check; no rerun.
- **Hosted evidence verified.** On `c4c6a4a`: .NET 50057626807, Pages 50057626729 (including deploy/public-smoke), Capacitor IPA 50057626809 all completed successfully; job/step metadata checked. None compiles the new Unity plugin.
- **Outstanding, pre-U2.1-G only.** U2.0.1 hosted Unity Xcode compile and iPhone 16 Pro Max presentation timing; U2.0.2 [first-stable-frame measurement readiness](docs/plans/pending/unity-u2-delivery.md#first-stable-frame-measurement-u202): process start to earliest eligible non-splash presented frame followed by 60 consecutive intervals <=25 ms at capped 60. Report only; no new threshold. Aggregate JSON cannot establish it; capture a launch trace later or obtain explicit owner disposition. Neither item blocks CI-01 or simulation development.
- **Preserved.** NET-02.3.3 and U2.2.3 dependencies, Q146/Q149/Q157/Q158 and F10, U2 reviews, GAME-06.5 approvals, AUD-01.1 (no earlier than 2026-12-27 and meaningful milestone), all OIs including OI-15/OI-16, iPad deferral and raw benchmark evidence.
- **Checks/tools.** Read mandatory AGENTS, PM role/roster, relevant handoff, routing and plans/review; discovered available skills/connectors. Used connected GitHub under owner's explicit request for exact-head tree/commit and non-force ref updates, remote claim confirmation, scoped diff and Actions evidence. No specialist skill, install, delegate, local tests, builds or device check; documentation only.
- **Next action.** CI-01, Developer, Codex GPT-6.2 Sol High:

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
git pull --ff-only origin main
.\tools\launch-codex.ps1 -Agent developer -Task CI-01
```

### 2026-12-17 — Claude Code (Unity) — U2.0 performance instrumentation; U1.8 F6 answered

- **Commits.** Claim `5412bd2` (plain push, holder confirmed on GitHub), code `92ed083`, docs `c4c6a4a`, then this release (`[skip ci]`).
- **Deploys.** The work push ran CI and redeployed GitHub Pages with an unchanged web build. No `server/` change, so no Render deploy. Hosted runs on `c4c6a4a`, all success: Linux .NET 50057626807, Pages 50057626729, Capacitor IPA 50057626809.
- **Done.** [Instrumentation, fields and limits](unity/README.md#u20-performance-instrumentation); [F6 response](docs/reviews/2026-12-16-claude-u1-8.md#response-by-the-authors-of-the-reviewed-work). Per run: CPU main/render thread and GPU p50/p95, display p95/p99 and effective FPS, missed frames over 1.5 target periods, stamped intervals over 100 ms, own ten-minute reading, Q157 footprint windows, memory warnings. `SetGameplay` excludes menus and results for U2.2.2.
- **Finding: display timing is accessible.** `MTLDrawable.presentedTime` through Unity's own `RenderPluginDelegate`, no trampoline patch. It is exported as `presentation`, apart from `frames`, which stays labelled Update cadence. With no display times `presentation` is null; nothing replaces it.
- **Preserved.** Schema 1 and every U1.7 field, name, type and definition (checked against all seven captures' fields and one real file). Replay, tiers and the 60 fps default unchanged. One project setting changed: Frame Timing Stats on.
- **Checks run.** Exact-commit clean import: EditMode 126/126, PlayMode 20/20, no drift, Xcode export 0 errors. Live Editor run through the Unity CLI and Pipeline (found and fixed one bug: pre-run frames counted in the first run). Six negative controls caught. `pnpm typecheck`, `pnpm test` (1,777 passed, 19 skipped), `pnpm build`, `dotnet test` 11/11.
- **Not run.** Xcode compile of the new plugin, any device run, browser and duel suites and `pnpm test:legacy` (no web, core or server change).
- **Tools.** Skills `using-unity`, `unity-cli`, `unity-pipeline` read and applied; Unity CLI 1.3.0 (docs, open, status, eval, Play Mode, close); `export_ios.py`; `gh` read-only. No helpers or delegates. The GitHub MCP server returned 400, so git and `gh` were used.
- **Unresolved.** Hosted build and a two-minute iPhone check ([owner steps](unity/README.md#u20-owner-check-hosted-build-then-iphone-16-pro-max)), needed before U2.1-G only. "First stable frame" has no definition, so it has no field (PM). OI-15 and OI-16 unchanged.
- **Next action.** PM closes the U2.0 queue row. Then **CI-01** (Developer, Codex Sol High), before the C#-heavy U2.R rows:

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
git pull --ff-only origin main
git log -1 --format='%h %s'
.\tools\launch-codex.ps1 -Agent developer -Task CI-01
```

### 2026-12-17 — Claude Code (PM) — NET-02.1 and U1.9.1 closed; U2 broken down; Q157, Q158

- **Commits.** Claim `8d437f5` (plain push, holder confirmed on GitHub), planning `3178a8f`, then this release. All `[skip ci]`, docs only; no Pages, Render or IPA deployment.
- **Closed.** NET-02.1: hosted runs 49942594926 (.NET), 49942594713 (Pages) and 49942594778 (IPA) all success on `2915c5c`; record in the [U2 plan](docs/plans/pending/unity-u2-delivery.md#net-021-record-2026-12-17); ARM64 and cross-device legs move to NET-02.3.1/.2. U1.9.1: `d90b2ca` verified, F9 answered. Stale U1.8/U1.9 wording fixed in PROGRESS, the migration plan and the U0/U1 plan; the U1 closure is unchanged.
- **Owner decisions ("recommended").** Q157 A: provisional U2.1-G thresholds approved ([gate](docs/plans/pending/unity-u2-delivery.md#u21-g-gate)). Q158 A: CI-01 scope `pages.yml` and `ios.yml`. U2 breakdown, U2.REV-1/2 and U2.1-G waiting for NET-02.3.3 approved.
- **Plan.** [U2 plan](docs/plans/pending/unity-u2-delivery.md) now has IDs, roles, agents, scopes, gates and dependencies for every remaining row. Queue: 1 U2.0, 2 CI-01, 3 U2.R.0–.4, 4 NET-02.2a.1–.8 and NET-02.2a, 5 the remaining U2 rows, 6–8 GAME-06.5.1–.3 (still proposed). Q146, Q149 (decided at NET-02.2b.1, not chosen), the NET-02.3.3 floats-versus-fixed decision and the F10 rule are preserved. U2.R precedes every NET-02.2a row.
- **Findings.** The state hash moves to NET-02.2a.1 (it was behind NET-02.4). `fixtures/net/corpus` already carries `contact: 3` (GAME-06); the migration plan's "contact v2" text is corrected. U1.6 probed six functions, not real `Math.*` use: U2.R.0 inventories it. Web unit tests read `unity/Tools`, `unity/.gitignore`, `unity/ProjectSettings` and the fixtures, so CI-01 ignores only `dotnet/**` and `unity/Assets/**`.
- **Preserved.** GAME-06.5.1–.3 (approval required), AUD-01 (first audit no earlier than 2026-12-27, expected milestone NET-02.2a plus U2.REV-1), OI-15, OI-16, iPad deferral, `ref-u0`, benchmark evidence, production and deployment configuration.
- **Tools.** Repo files, git and read-only `gh run view`/`gh api`; no helpers, skills or delegates. The GitHub MCP server returned 400, so plain git was used. No suites, builds or deployments. Not verified: location of the NET-01.3 corpus generator; whether any corpus entry exercises `computer.ts`.
- **Unresolved.** Q149 (at NET-02.2b.1), floats versus fixed-point (NET-02.3.3), U2.1-G run and decision, GAME-06.5.1–.3 approvals.
- **Next action.** Unity takes U2.0: `codex` in the repo (Unity role, GPT-6.2 Sol High), or `claude --agent unity`, then "Work as the Unity role on U2.0". CI-01 (Developer, Sol High) follows before the C#-heavy U2.R rows.

### 2026-12-17 -- ChatGPT/Codex (PM, owner-assisted) -- AUD-01 recurring deep audits

- **Commits.** Claim `d609e69`, policy `560bbda`, then this release. All docs-only `[skip ci]`; no deployment intended.
- **Decision.** Q156 A, owner 2026-12-17: [AUD-01 policy](docs/reviews/README.md#periodic-deep-audits), first audit no earlier than 2026-12-27 at a meaningful evidenced milestone; then every 15 days from last completed audit. External automation is separate from GitHub. No audit has been performed by this turn.
- **Checks.** Claim and policy confirmed on remote main, scoped diff and whitespace check, AGENTS.md size and document blob read-back. No runtime tests, device checks or builds: documentation only. Owner-assisted local Git transport; no plugin installation or delegate.
- **Preserved.** Implementation queue, existing reviews, owner gates and unresolved issues unchanged. No source, CI or production changes.
- **Next action.** Resume the existing PM queue refresh (close NET-02.1 and queue U2.0/U2.R if still pending); AUD-01.1 waits on its trigger.

### 2026-12-17 — Claude Code (Netcode) — NET-02.1 pure C# Core library and .NET tests on Linux CI

- **Commits.** Claim `5d1ba3d` (published by plain non-force push, holder confirmed on GitHub), implementation `2915c5c`, then this release (`[skip ci]`).
- **Deploys.** The implementation push was not `[skip ci]` so the new job could run. It redeployed GitHub Pages with an identical web build (run 49942594713 was still in progress when this entry was written; check it finishes green). No `server/` change, so no Render deploy. No IPA built by hand (the `iOS test app` workflow ran on the push and passed).
- **Done.** [`dotnet/`](dotnet/README.md): `RoadsterRace.Core` (`netstandard2.1`, C# 9) compiles `unity/Assets/RoadsterRace/Core/**` in place; `RoadsterRace.Core.Tests` (`net10.0`, xunit, 11 tests); NuGet lock files with locked-mode restore; `.github/workflows/dotnet-core.yml`. .NET pinned at 10 LTS (ADR-0011, Q-NET-3), explained in the README; no `global.json` because this machine has only SDK 11 and a strict 10.0 pin would break it. [U2 plan](docs/plans/pending/unity-u2-delivery.md) written with U2.1-G and the F10 rule. Nothing under `unity/`, `src/` or `server/` changed.
- **Verified.** [CI run 49942594926](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49942594926) green on ubuntu-24.04: locked restore, build with warnings as errors, 11 of 11 tests. Locally the same (SDK 11.0.101, runtime 10.0.16). Negative controls, then reverted (`git status unity` clean): a `UnityEngine` string literal in a Core file fails the guard test, and `using UnityEngine;` fails the `netstandard2.1` build. `pnpm typecheck`, `pnpm test` (151 files passed, 1 skipped; 1,777 tests passed, 19 skipped) and `pnpm build` pass (run by the `test-runner` helper).
- **Not run.** Duel browser suites and `pnpm duel:build` (no room, client or `server/` change), `pnpm test:legacy` (no core change), any device, cross-platform math or determinism run (NET-02.3), the arm64 job.
- **Assumed.** CI is Linux x64 only. The test project targets `net10.0` while this machine's SDK is 11; CI uses 10.0.x, so CI is the pin of record.
- **Unresolved / for the PM.** (1) Close the NET-02.1 row and queue U2.0. (2) Add **U2.R**, the corpus reference re-record from the JavaScript math twin (Q146 A), before NET-02.2a. (3) Break down the CPU drivers, route compiler 21, track and footprint import and recovery parity, which no NET-02 row covers ([plan](docs/plans/pending/unity-u2-delivery.md#tasks)). (4) Owner question, PM assigns the Q number: the gameplay pass thresholds for U2.1-G (the U1 budgets are rendering-only; none was invented). (5) Optional: add `dotnet/**` to the `pages.yml` ignore list if redeploying Pages on C# changes is unwanted (not done; outside this role). OI-15 and OI-16 unchanged.
- **Next action.** PM takes the queue refresh:

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
git pull --ff-only origin main
git log -1 --format='%h %s'
claude --agent pm
```

  Then "Close NET-02.1 and queue U2.0 and U2.R".

### 2026-12-17 — ChatGPT/Codex (Unity) — U1.9.1 documentation correction

- **Commits.** Claim `3eb6187`, correction `d90b2ca`, then this release. All docs-only `[skip ci]`; no Pages, Render or IPA deployment initiated.
- **Done.** Owner directed U1.9.1 ahead of NET-02.1. Marked the U1.7.3 owner procedure historical in [unity/README.md](unity/README.md#u173-owner-procedure-iphone-16-pro-max), linked the [U1.7 closure](docs/benchmarks/2026-12-16-u1-7-capped-results.md#owner-closure-and-maximum-refresh-evidence-2026-12-16), reconciled the nearby U1.5 status and dated the old engineering-only check limits. [F9 author response](docs/reviews/2026-12-16-claude-u1-8.md#response-by-the-authors-of-the-reviewed-work) accepted and corrected. Exit gate met.
- **Checks/tools.** Read AGENTS, Unity role/roster, handoff, plan/queue, migration gate, ADR and routing; searched available skill and connector catalog. Used connected GitHub exact-head tree/commit and non-force ref updates (owner requested execution here), confirmed published claim, scoped compare and both edited-document read-backs, stale-status search and closure anchor. No specialized skill, plugin installation, delegate, local checkout, pnpm or Unity tests, builds, device runs or deployment: documentation only. No raw evidence or executable changes.
- **Unresolved.** PM can remove the completed U1.9.1 queue row and record closure in the delivery plan; these are PM-owned. F6 remains U2.0; NET-02.1, U2.1-G, OI-15, OI-16 and iPad deferral unchanged.
- **Next action.** Netcode takes NET-02.1: `claude --agent netcode` (Sonnet High), then "Work as the Netcode role on NET-02.1".

### 2026-12-17 — Claude Code (PM) — U1.9 owner approval recorded; U1 closed

- **Commits.** Claim `6bbdb07` (published by plain non-force push), planning commit and release below. `[skip ci]`, docs only; no Pages, Render or IPA deployment.
- **Owner decisions.** Q152–Q155 all A (2026-12-17): [ADR-0012 configuration](docs/adr/0012-unity-ios-baseline.md#u19-configuration-record-approved-2026-12-17) approved (Medium and 60 fps remain provisional defaults); targets approved as rendering feasibility budgets only; deferrals accepted (iPad to U1.7.2 or U5, signing to U5, follow camera to U3); U1 closed and U2 started. Recorded in the [decision log](docs/plans/PROGRESS.md), [U1.9 row and record](docs/plans/pending/unity-u0-u1-delivery.md#u19-record-pm-2026-12-16) and the review response.
- **Queue.** 1 NET-02.1 (Netcode, Claude Code), 2 U1.9.1 (Unity, docs only), 3 U2.0 then U2.1-G (gameplay gate before U3), 4–6 GAME-06.5.1–.3 (still proposed, owner approval required, unchanged).
- **Preserved.** `ref-u0`, benchmark evidence, OI-15, OI-16, iPad deferral. No code, suites, builds or deployment; no helpers or skills.
- **Unresolved.** Unity responses to F6 and F9; NET-02.1 not started; U2.1 plan still to be written (NET-02.1 turn carries the U2.1-G and F10 text).
- **Next action.** Netcode takes NET-02.1: `claude --agent netcode`, then "Work as the Netcode role on NET-02.1".

### 2026-12-16 — Claude Code (PM) — U1.8 answered; U1.9 owner gate prepared

- **Commits.** Claim `56ce835` (published by plain non-force push), planning commit and release below. All `[skip ci]`, docs only; no Pages, Render or IPA deployment.
- **Done.** [PM response](docs/reviews/2026-12-16-claude-u1-8.md#response-by-the-authors-of-the-reviewed-work): F1–F5, F7, F8, F10 accepted; F6 and F9 assigned to Unity. Blocking conditions F1 and F2 resolved in plan text (not owner acceptance). Queue: U1.8 closed; U1.9 is row 1; U1.9.1, U2.0 and U2.1-G queued behind it. Added: [U1.9 record](docs/plans/pending/unity-u0-u1-delivery.md#u19-record-pm-2026-12-16), [ADR-0012 configuration record](docs/adr/0012-unity-ios-baseline.md#u19-configuration-record-proposed-2026-12-16) marked proposed, U1/U2 gate notes and the F10 rule in the [migration plan](docs/plans/pending/native-unity-migration.md).
- **Owner decisions needed (U1.9).** Q152 approve the ADR-0012 configuration (A recommended: Medium, 60 fps, ProMotion on). Q153 approve device targets as rendering budgets only, with U2.1-G mandatory before U3 (A). Q154 accept the deferrals: iPad to U1.7.2 or U5, signing to U5, follow camera to U3 (A). Q155 close U1 and start U2 (A). No approval inferred.
- **Preserved.** GAME-06.5.1–.3 still proposed; `ref-u0`, all benchmark evidence, iPad deferral, OI-15 and OI-16 unchanged. No code, suites, builds or deployment. No helpers, skills or delegates used; the GitHub MCP server was unavailable (400), so plain git was used.
- **Unresolved.** Unity author responses to F6 and F9; U1.9 not approved; U2 and NET-02 not started.
- **Next action.** Owner answers Q152–Q155. Then NET-02.1 (Netcode, Claude Code), U1.9.1 (Unity, docs only), U2.0 (Unity).

### 2026-12-16 — Claude Code (Reviewer) — U1.8 independent U1 feasibility review

- **Commits.** Claim `f66a0c6` (published by the owner from a patch; this session has no GitHub push credential), review `4d2f486`, then this release. All `[skip ci]`, docs only; no Pages, Render or IPA deployment.
- **Result.** [Review](docs/reviews/2026-12-16-claude-u1-8.md): **accepted with conditions**, no P0, one P1, nine P2. The U1 evidence is sound and correctly labelled rendering-only; the gap is in planning. **F1 (P1, blocks U1.9):** no device-performance gate exists between U1 and U5, so U1.9 must record its targets as rendering budgets and U2.1 must add a gameplay re-run of the U1.7 protocol. **F2 (blocks the U1.9 record):** iPad, distribution signing and the follow camera are deferred by name. Non-blocking: the ~285–297 ms stall appears only at launch or at the first Tahoe load in the original build, not as a Medium property (F3); the 60 fps default on the ProMotion-on build has 44 s of evidence (F4); the ink proxy reads about 17 ms at both refresh rates and cannot decide the refresh mode (F5); instrumentation for U2 (F6); cold launch is about twice the web figure and is not a U1.9 target (F7); ADR-0012 configuration note (F8); stale `unity/README.md:92` (F9); determinism coverage and toolchain rerun (F10).
- **Verified.** The SHA-256 of all seven U1.7 exports and every selected-segment figure match, and the ink proxy recomputes from its samples. The U1.6 `math-probe.mjs compare` reproduces the report and a fresh V8 run is bit-identical (`--strict`). `test_hybrid.py` 49/49 on Linux. Workflow permissions, pinning and triggers read. The U1.7.1/U1.7.1.1 cleanup is complete; `ref-u0` is still tag `25dc1eb` on `a5ec9a2`; no benchmark evidence changed.
- **Not run.** Unity Editor and tests (none here), pnpm suites, browser and duel suites (no web change since the green run 49896388393), hosted-run and IPA inspection (API refused; artifacts expired), device or camera checks. The iOS source of `touch.time` was not verified.
- **Unresolved.** Responses pending: PM for F1–F5, F7, F8 and F10; Unity for F6 and F9. OI-15 and OI-16 open; U1.7.2 deferred; U1.9 not approved; U2 and NET-02 not started.
- **Next action.** PM answers F1 and F2 (and records F3–F5, F7, F8) in the [review response](docs/reviews/2026-12-16-claude-u1-8.md#response-by-the-authors-of-the-reviewed-work), then prepares the U1.9 owner gate.

### 2026-12-16 — ChatGPT/Codex (Unity) — U1.7.1.1 stale benchmark reference cleanup

- **Commits.** Claim `cb3ff5f`, cleanup `1d0072b`, then this release. Documentation/comments only, `[skip ci]`; no build or deployment initiated.
- **Closed owner-directed follow-up.** Updated unity/README.md, DiagnosticsSession.cs, FrameSampler.cs, FrameSamplerTests.cs and RoadsterPerfProbe.mm. References to the removed web collector, historical sampler and Capacitor PerfProbe are explicitly historical and anchored to ref-u0 (immutable commit `a5ec9a2` in README links). Clarified the ten-minute sample threshold; retained the independent Unity probe and all code/test behavior. This addresses the stale-reference finding from U1.7.1; no product or configuration change.
- **Checks/tools.** Reused AGENTS and routing rules from immediately preceding PM turn; refreshed working agreement, Unity role/roster, handoff, plan/queue, migration gate and ADR-0012; discovered skills/connectors. Used connected GitHub search for benchmark.ts, benchmark-runtime, race-sampler.ts, PerfProbe, SceneDelegate.swift, bench-export and roadster-u010-benchmark, verified three historical targets at ref-u0, scoped exact-head commit and read-back/compare. Compared all non-comment lines in the four source/test files before/after; identical. Tag, benchmark evidence, OPEN_ISSUES and queue unchanged. No Unity Editor, pnpm typecheck/test/build, legacy, browser, duel or device reruns (no executable/test logic changed). No specialist Editor skill or delegate needed.
- **Next.** U1.8 remains queued, owner selected Claude Code Reviewer / Opus High; synchronize main before starting. Reviewer can verify this narrow cleanup instead of treating the old references as open. U1.7.1 remains closed, U1.7.2 deferred, U1.9 gate mandatory. PM can reconcile the historical closure note with this completed follow-up during its next planning turn.

### 2026-12-16 — ChatGPT/Codex (PM) — U1.7.1 formal closure

- **Commits.** Claim `2376abf`, planning closure `51a2f81`, then this release. Docs only, `[skip ci]`; no new build or deployment initiated.
- **Closed U1.7.1.** Owner requested formal closure. Developer removal `fde63b9` meets recorded gates: typecheck, 1777 unit tests passed/19 skipped, build, 30 legacy fixtures match HEAD (Developer-reported). Independently checked both hosted runs on exact removal SHA: [Pages 49896388393](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49896388393) all 26 jobs success, deploy/public-smoke green; [iOS 49896388197](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49896388197) green, artifact RoadsterRace-unsigned-ipa-367. No Render change. [Closure record](docs/plans/pending/unity-u0-u1-delivery.md#u171-closure-2026-12-16), queue and migration overview updated.
- **Preserved/limits.** Compared removal range to previous PM release; no benchmark evidence changes, ref-u0 tag object unchanged. No rerun of local engineering suites, independent IPA inspection or physical check. Developer's local browser timeout and stale Unity README/code-comment links remain documented for U1.8 consideration; no Unity edits. U1.7.2 deferred, U1.9 mandatory, GAME-06.5 proposals and OPEN_ISSUES.md unchanged.
- **Tools/checks.** Read complete AGENTS, PM role, current handoff, plan/queue and routing; discovered skill/connector inventory; no specialized skill needed. Connected GitHub exact-head claim/tree/commit/non-force ref updates; checked removal delta, hosted run metadata/jobs/artifact listing, tag and scoped planning compare/read-back. No plugin installs, delegates, local checkout, tests or deployment in this PM turn.
- **Next.** U1.8 queued: Reviewer, Codex CLI, GPT-6.3 Astra Medium per routing guidance. From repository: `.\tools\launch-codex.ps1 -Agent reviewer -Task U1.8 -Model gpt-6.3-astra -Effort medium`. Do not start U1.9 until review verdict recorded and answered.

### 2026-12-16 — Claude Code (Developer) — U1.7.1 temporary web benchmark tooling removed

- **Commits.** Claim `fce8159`; removal `fde63b9` (published with `git push origin main`, not `[skip ci]`); then this release (docs only, `[skip ci]`). The removal deployed GitHub Pages: hosted run [49896388393](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49896388393) had unit, four browser, private-duel and verify jobs, deploy and public-smoke all success. No `server/` change, so no Render deploy.
- **Removed.** Settings › Benchmark row and the `bench-export`/`bench-clear` handlers; `src/app/benchmark.ts`, `src/app/benchmark-runtime.ts` and every `benchmark?.` hook in `src/main.ts`; `tests/unit/benchmark.test.ts`; the `PerfProbe` Capacitor plugin and its registration in `SceneDelegate.swift` (IOS-01 idle-timer code kept); the sampler additions only the benchmark used (`frameP99Ms`, `racingMs`, `over20Frames`, `over34Frames`, `JANK_*`, `racingElapsedMs`, `raceSampleRacingMs`); the `roadster-u010-benchmark` fixture and its manifest, `tools/reference-manifest.ts`, reader-test and `docs/unity/SAVE_SCHEMAS.md` entries (one-off owner permission 2026-12-16; that file's `src/main.ts` line anchors shifted by 3 to match). Manifest regenerated with `node tools/reference-manifest.mjs` (saves fixtures 18 to 17 files).
- **Preserved.** `docs/benchmarks/**` evidence and raw exports; the `ref-u0` tag (untouched); `tools/benchmark-startup.mjs` and the duel `bench-*.mjs` tools (permanent, not part of U0.10); the Settings "last race" render readings (p50/p95, tiers); Unity diagnostics. `settings.ts` (UX/UI) and `race-sampler.ts`/`scene.ts` (Graphics) were edited with the owner's approval for this item.
- **Verified.** `pnpm typecheck`; `pnpm test` 1777 passed, 19 skipped (an interim run caught my own over-removal of the IOS-01 idle-timer code in `SceneDelegate.swift`; fixed before the commit and the suite rerun); `pnpm build`; `pnpm test:legacy` (all 30 handling fixtures match HEAD). Hosted unsigned IPA [run 49896388197](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49896388197) on `fde63b9` green, artifact `RoadsterRace-unsigned-ipa-367` (9,393,287 bytes): the only Swift compile gate, since this is a Windows machine. The full browser suite passed in the hosted Pages run.
- **Not run locally / assumed.** Local Playwright specs did not complete: the Vite dev server took about 47 s per module on this machine and `graphics.spec.ts` timed out waiting for `renderReady`. I could not compare with an unmodified baseline (a stash attempt was blocked by the push-pattern hook and not worked around), so that is environment evidence only; the green hosted browser jobs cover it. No physical-device check (the only on-device change is the Benchmark row going away).
- **Open / for other roles.** `unity/` code comments and `unity/README.md` still link to the removed `src/app/benchmark.ts` and the PerfProbe in `SceneDelegate.swift` (comments and prose only; Unity role). PM: mark queue row 1 and the U1.7.1 row in `unity-u0-u1-delivery.md` done. A pre-existing git stash (`stash@{0}`, "local changes found before pulling 694b7eb") is not mine and was left alone. U1.7.2, U1.8, U1.9, GAME-06.5 and OI-16 unchanged; U1.8 not started.
- **Next action.** PM closes the U1.7.1 queue row (docs only), then the next item in the [Next queue](docs/plans/PROGRESS.md) (U1.8 review).

### 2026-12-16 — ChatGPT/Codex (PM) — U1.7 owner acceptance and closure

- **Commits.** Claim `24b3f18`, evidence and plan `b873a9a`, then this release. Documentation/raw benchmark JSON only, `[skip ci]`; no executable change, deployment or build initiated.
- **Closed U1.7.** Owner explicitly accepted and instructed closure after the PM recommendation to accept shortened rests and omit optional control. [Final record](docs/benchmarks/2026-12-16-u1-7-capped-results.md#owner-closure-and-maximum-refresh-evidence-2026-12-16): corrected build `unity-0.1.0-312afb16`, Tahoe Medium 732.523 s, 86861 frames, 118.578 effective Update FPS, nominal thermal throughout, no warnings. Ink proxy 39/59 strokes, median submission 17.629/19.104 ms; no measured display latency or proxy improvement. Preserve four earlier capped captures and three additional byte-identical exports, original App Size 138.1 MB. No screenshot or new size measurement; default mode evidenced by initial segments. Medium/60 provisional; native-max and High not production-approved.
- **Checks/tools.** Read AGENTS, PM role, current holder, queue, approved plan, routing, benchmark procedure and evidence; discovered skill and connector catalog. Python parsed exact uploads and computed hashes, selected probe clocks, frame rate and footprint. Connected GitHub exact-head claim/tree/commit/non-force ref updates, scoped compare, plan/queue read-back and three blob SHA matches against original bytes; OPEN_ISSUES.md unchanged. Reused existing corrected IPA inspection and engineering checks. No new Unity or pnpm suites, browser/duel/legacy checks, local build or deployment (docs/evidence only). Native migration overview and Unity README not edited; canonical detailed plan and evidence updated.
- **Next.** U1.7.1 queued (Q111 A); owner grants one-off permission for SAVE_SCHEMAS.md before that edit, then `.\tools\launch-codex.ps1 -Agent developer -Task U1.7.1 -Model gpt-6.2-sol -Effort high`. U1.7.2 deferred, U1.8 review and U1.9 gate remain; GAME-06.5 proposals and all outstanding issues including OI-16 unchanged.

### 2026-12-16 — ChatGPT/Codex (PM) — U1.7.3 closure and GAME-06.5 follow-up planning

- **Commits.** Claim `54101d8`, consolidated planning `4e9de3f`, then this release. All docs-only `[skip ci]`; no executable change, deployment or new build initiated.
- **Closed engineering U1.7.3.** Reviewed `8dd6fec` diagnostic/proxy and `25f229e` ProMotion configuration; GitHub [49853817810](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49853817810) completed success at the latter revision, authorize/transfer/build green. Reused the committed IPA inspection and 100 EditMode/16 PlayMode plus web typecheck/test/build evidence (not rerun). Superseded 49848901873; corrected build `unity-0.1.0-312afb16` only for remaining owner gates. No measured 120 FPS or display latency.
- **U1.7 remains open.** [Procedure](docs/benchmarks/2026-12-16-u1-7-procedure.md) and [capped evidence](docs/benchmarks/2026-12-16-u1-7-capped-results.md) updated; preserve four original captures, 138.1 MB installed App Size on original build, Medium provisional. Recommend supplemental three-minute capped Tahoe Medium control on corrected IPA; 15-minute rests and separate required native-max and camera/proxy evidence. Owner must explicitly accept shortened historical rests or repeat. No new physical evidence.
- **GAME-06.5.** Accepted independent review, responses still pending. [Three separate proposed tasks](docs/plans/pending/starting-ghost-duration.md#game-065-follow-up-plan-2026-12-16): .1 Developer F1 binding docs, .2 Developer F2/F3 focused browser tests and Tahoe locators only if explicitly approved, .3 Netcode F4 sustained checkpoint traffic measurement before any production change. All require explicit owner approval; no corrections implemented, no prediction limits changed. Preserve GAME-06.3 and all existing technical issues.
- **Checks/tools.** Read complete AGENTS, PM role, current holder and applicable linked rules, queue, relevant plan sections, review and routing; searched available skill and connector catalog. Connected GitHub exact-head claim/tree/commit/non-force ref updates, commit patches, hosted run metadata and jobs, scoped compare and five edited-document read-backs. No specialist skill, plugin installation, local checkout, delegates, builds, suites or device tests; reused committed evidence (not independent IPA reinspection). Only the five planning/evidence docs and handoff changed; native migration plan, OPEN_ISSUES, raw captures and downstream U1.7.1/2, U1.8/9 unchanged. No owner approval inferred.
- **Next engineering action.** Owner approves GAME-06.5.1 scope, then from the repository use `./tools/launch-codex.ps1 -Agent developer -Task GAME-06.5.1 -Model gpt-6.2-sol -Effort high`. Owner U1.7 measurements remain independently available via the corrected-build procedure.

### 2026-12-16 — Claude Code (Unity) — U1.7.3 max-refresh diagnostic and ink-submission proxy

- **Commits.** Claim `2be345b`; engineering `8dd6fec` and `25f229e` (ProMotion fix); evidence and owner procedure `9bc7527`; then this release. All `[skip ci]`: no Pages, Render or web deployment. The hosted run built an unsigned IPA only (unpublished transfer draft deleted).
- **Done.** Default stays `capped-60` at 60. **Stats › Rate** toggles `native-max` (target = `UIScreen.maximumFramesPerSecond`, never below 60); each run exports `races[].refresh.mode` and `.targetFrameRate`. Input-to-ink submission proxy (first ink point per stroke: touch timestamp to ink update and to render submission), exported as `inkLatencyProxy` and labelled not display latency. Owner procedure and evidence: [unity/README.md](unity/README.md#u173-maximum-refresh-diagnostic-and-ink-submission-proxy). No gameplay, physics, art or graphics-default change.
- **Finding (verified in the IPA).** Every earlier build had `appleEnableProMotion` 0, so `CADisableMinimumFrameDurationOnPhone` was false and iPhone could not leave 60 Hz at any target. The first U1.7.3 IPA (run 49848901873, `8dd6fec`) had the same flaw and is superseded. `25f229e` turns it on (test pinned). The default still requests 60, but the U1.5 and capped U1.7 records were measured with ProMotion support off: a short capped repeat on the new build is the like-for-like control if the PM wants one (owner/PM decision).
- **Verified.** Clean import: EditMode 100/100, PlayMode 16/16, no drift. `pnpm typecheck`, `pnpm test` (1,792 passed, 19 skipped), `pnpm build` passed on `8dd6fec` (no web change). Hosted [run 49853817810](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49853817810) on `25f229e`: all three jobs green, `result: PASS`, IPA 42,962,314 bytes, SHA-256 `97eca821effd49d39b44ff5f3c5d483ab3c79d02435869ece38b71a1f6bf2d5b`, plist key true, build ID `unity-0.1.0-312afb16`. The artifact expires after one day; private copy in `unity/Builds/U1.7.3-49853817810/`.
- **Not run / assumed.** No device run: no 120 Hz achievement and no latency number exist. Render-submission timing and the display maximum need the device. The proxy excludes GPU, scan-out and panel time. `pnpm test:legacy`, browser and duel suites not run (no web change).
- **Open.** U1.7 and U1 stay open: owner Run A (Tahoe Medium, native max, 12 min) and optional Run B (proxy, unless a high-speed camera is used), App Size unchanged unless re-checked, and owner disposition of the shortened rests. PM: update queue row 3 and the U1.7 procedure to point at the new procedure (outside the Unity file list, not edited). U1.7.1, U1.7.2, U1.8, U1.9 and OI-16 unchanged.
- **Next action.** Owner: install the IPA from run 49853817810 and follow the [U1.7.3 owner procedure](unity/README.md#u173-owner-procedure-iphone-16-pro-max); send the exports to the PM.

### 2026-12-16 — ChatGPT/Codex (PM) — U1.7 installed App Size recorded

- **Commits.** Claim `3865146`, evidence `63bac5c`, then this release. Docs only, `[skip ci]`; no deployment intended.
- **Owner evidence.** Installed App Size 138.1 MB (owner report, no screenshot); web U0.10 17.7 MB, native about 7.80× larger (+120.4 MB). Unsigned IPA remains 42,937,078 bytes. Updated [results](docs/benchmarks/2026-12-16-u1-7-capped-results.md), procedure, queue and plan. No inference of acceptance of shortened rests.
- **Checks/tools.** Reused prior PM rules and connector discovery; refreshed skill/tool inventory, verified remote claim, scoped compare, four document read-backs and unchanged OPEN_ISSUES.md. GitHub exact-head non-force ref updates; no new specialist skill needed. No executable changes, builds, engineering suites or physical runs.
- **Remaining/next.** Owner disposition of rest deviation; U1.7.3 Unity / Claude Code CLI / Sonnet High enables the separate max-refresh and touch-to-ink evidence. U1.7 and U1 remain open; other queue items and OI-16 unchanged.

### 2026-12-16 — ChatGPT/Codex (PM) — U1.7 capped evidence recorded; remaining gates open

- **Commits.** Claim `2fd603b`, evidence and plan `7d5fadb`, then this release. Documentation/diagnostic JSON only, `[skip ci]`; no Pages, IPA or Render deployment intended.
- **Verified.** [U1.7 capped results](docs/benchmarks/2026-12-16-u1-7-capped-results.md): four original exports match the U1.5 build GUID/version; hosted run 49775786390 and all three jobs green. Selected segments total 3102.158 s, 186044 frames, 59.961–59.995 fps; nominal thermal state, no memory warnings; 30 intervals >20 ms, 9 >34 ms, maxima 23–297 ms. All four raw Git blobs match original bytes. Medium remains provisional, High candidate only. Rendering-only, not a gameplay speed-up.
- **Remaining.** Rest intervals inferred from timestamps (3:15, 0:49, 1:42) are shorter than required 15 min; owner disposition or repeat needed. Installed App Size, separate max-refresh and touch-to-ink pending; U1.7 stays open. U1.7.3 separate Unity engineering turn; U1.7.1/2, U1.8/9 and GAME-06.5 unchanged; OPEN_ISSUES.md unchanged, OI-16 observation continues.
- **Checks/tools.** Read complete AGENTS, applicable linked rules, PM role, current handoff, plan/queue, procedure, benchmark baseline, U1.5 provenance and routing provisions. Skill/plugin/MCP discovery; Plugin Management instructions read/applied; no specialist Unity skill needed for evidence-only work. Python parsed exact uploads, validated segment and probe clocks, calculated FPS/MiB and hashes. Local Git failed DNS; gh unavailable. Used connected GitHub exact-head claim/tree/commit/non-force ref update as in prior PM turn and owner-directed in-chat work; checked remote ownership, scoped compare, queue/plan and byte-identical raw blob read-back. Reused previous IPA inspection; no pnpm typecheck/test/build, browser, duel, legacy or Unity suites rerun (no executable changes), no new device runs.
- **Next action.** Owner provides installed App Size and disposition of shortened rests; follow [U1.7 results](docs/benchmarks/2026-12-16-u1-7-capped-results.md). Remaining engineering enabler U1.7.3 is Unity / Claude Code CLI / Sonnet High, in its own approved turn.

### 2026-12-16 — ChatGPT/Codex (PM) — U1.5 closed; U1.7 owner measurements queued

- **Commits.** Claim `bd66587`, closure and raw evidence `be05870`, then this release. Documentation and diagnostic JSON only, `[skip ci]`; no Pages, IPA or Render deployment intended.
- **Closed.** [U1.5 benchmark and provenance](docs/benchmarks/2026-12-16-u1-5-mobile-rendering.md): six original exports, all six longest matching segments, 401.743 s and 24,071 frames, 59.7–60.0 fps, peak total draw calls 55–64. Downloaded hosted artifact 16989021031 from run 49775786390; ZIP/IPA digests match, all jobs green, PASS, boot GUID prefix matches each build ID. All six raw Git blobs match the locally calculated SHAs; original SHA-256 values recorded. Medium remains provisional; High candidate only. No sustained thermal or full gameplay claim.
- **Queue.** U1.7 owner [procedure](docs/benchmarks/2026-12-16-u1-7-procedure.md) first: four capped rendering-only runs, Newport Medium twice, Tahoe Low and Medium; no single equivalent to mixed-tier web Tahoe Auto. U1.7.3 added to enable existing Q110 A max-refresh gate because Bootstrap has a fixed 60 target and no control; optional minimal input-to-ink submission proxy only if external measurement unavailable. No implementation or new build in this turn. GAME-06.5 review is delivered and indexed, remains open for all four responses and PM disposition; no unrelated fixes made. U1.7.1, deferred U1.7.2, U1.8 and U1.9 unchanged; U1 open. OPEN_ISSUES.md blob unchanged (OI-16 observation continues).
- **Checks/tools.** Read mandatory working agreement, PM role, tool routing, current handoff, queue, plans, review and relevant diagnostics/graphics rules. Used Python ZIP/JSON/hash and plist inspection, GitHub connector read, artifact download, exact-head claim/tree/commit/non-force ref update, scoped compare and raw blob read-back. Local Git failed DNS, gh unavailable; connector provided authenticated GitHub fallback. Reused committed engineering and hosted test evidence. No pnpm/typecheck/build/browser/duel/legacy/Unity test reruns or new device runs (docs/evidence only). Verified selected runs, matching build ID, queue and closure anchors, and preserved issues.
- **Next action.** Owner starts the four capped [U1.7 tests](docs/benchmarks/2026-12-16-u1-7-procedure.md) on the already installed U1.5 IPA; send exports and installed App Size. Separate U1.7.3 Unity turn supplies maximum-refresh evidence capability.

### 2026-12-16 — Claude Code (Reviewer) — GAME-06.5 review of GAME-06 and GAME-06.1

- **Commits.** Claim `0835d39` (published by the owner from a patch; this session had no GitHub push credential), then the review and this release. `[skip ci]`; docs only, no Pages or Render deployment.
- **Result.** [Review](docs/reviews/2026-12-16-claude-game-06.md): accepted, no gameplay or netcode defect. P1: `docs/PRIVATE_DUELS.md:168` binding rule still says five-second ghosting. P2: specs without `simRate` are auto-paused by slow frames (explains OI-13), `roadster-model.spec.ts:57` races the clock, and sustained barrier scraping sends a checkpoint every frame (cost unmeasured).
- **Checks.** 8 targeted unit files 147/147 at `e9ec4ab`. Live Render `/health`: `e9ec4ab`, protocol 13. Pages run 49497828956 green. Browser specs in a 2-CPU SwiftShader container: stock `roadster-model:5`, `:57` and `fleet-rebuild:4` paused at 0.15 s; with `simRate=1` four of five passed (`:57` failed on its timing window); LAX solo not run (no ffmpeg). Not run: full `pnpm test`, typecheck, build, duel suites (covered by CI).
- **Next.** PM: queue the P1 docs fix and decide on findings 2–4; the authors answer in the review's response section.

### 2026-12-16 — ChatGPT/Codex (Graphics) — U1.5 mobile URP tiers ready for device measurement

- **Commits.** Claim `401c746`, [Unity implementation and captures](https://github.com/Albert-Gil/RoadsterRace/commit/5901f2c57f053eab3809c59c68ea15fe53b1c4f0) `5901f2c`, then this release. `[skip ci]` on all three. No Pages or Render deployment. [Hosted Xcode run 49775786390](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49775786390) passed and produced the verified unsigned ARM64 test IPA.
- **Verified.** Newport Island and Snowy Tahoe share three fixed URP tiers. Medium starts at half scale, with 1/3 Low and 2/3 High (4× MSAA). Four-car Editor views showed 63/55 draws including HUD. Same-camera screenshots, tier tradeoffs, tools and checks are in the [U1.5 evidence](unity/README.md#u15-mobile-rendering).
- **Checks.** Windows Unity export passed 89 EditMode and 14 PlayMode tests. Hybrid tests 49/49. pnpm typecheck, test (1,792 passed, 19 skipped), build and legacy (30/30) passed. Browser graphics, Tahoe drawing and Solo/Time Trial passed. The stock Tahoe multiplayer spec failed on outdated locators. A supplemental D3D11 check passed the four-car race, Full Tour and six-round resume through the current UI. Duel suites and rules generation were outside scope.
- **Open.** U1.5 stays open pending iPhone measurements for both venues at all three tiers. U1.7–U1.9 retain their gates. [OI-16](docs/OPEN_ISSUES.md) remains open under its observation rule.
- **Next action.** Install the verified U1.5 IPA and record the six runs on iPhone 16 Pro Max using the [U1.5 measurement procedure](unity/README.md#u15-measurement-procedure). For Graphics evidence review, use Codex CLI, GPT-6.3 Astra, Medium.

### 2026-12-16 — ChatGPT/Codex (PM) — Consolidated U1 closures and U1.5 assignment

- **Commits.** Claim `c007eec`, planning `7639b31`, then this release. Documentation only, `[skip ci]`; no Pages, IPA or Render deployment intended.
- **Closed.** [U1.4.1, U1.2.4 and U1.4.2](docs/plans/pending/unity-u0-u1-delivery.md#consolidated-u141-u124-and-u142-closure-2026-12-16). U1.4.1 fixture evidence `f06d100`: 51/51 reference tests, unchanged race outputs and 619,174-byte budget usage. U1.2.4 `7849749`/`9f034e3`: 49 hybrid tests, 12 mutations caught, hosted run 49702375268 green. U1.4.2 accepted by explicit owner disposition on 2026-12-16; automated and hosted evidence `5067979`/run 49708320202. No individual physical check results or exports supplied; no performance claim.
- **Queue.** U1.5 (Graphics, Codex CLI, GPT-6.3 Astra Medium) first; GAME-06.5 remains second with its scope and gate unchanged. U1.7/1.7.1/1.7.2, U1.8 and U1.9 preserved, U1 remains open. All outstanding technical issues unchanged; OI-16 stays open until observed retry recovery or 30 days without transfer failure through 2027-01-15.
- **Tools/checks.** Read AGENTS, PM role, tool-routing, current handoff, plan and committed evidence. Discovered skill and connector catalog; no specialist skill needed for docs-only PM work. Local Git failed DNS resolution and gh unavailable; used connected GitHub API for claim-only commit, exact-head read-back/comparison, one atomic planning commit with non-force ref update, and release. Verified both hosted runs' authorize/transfer/build jobs green directly on GitHub, confirmed plan rows and acceptance/closure anchors, unchanged downstream rows and OPEN_ISSUES blob, and scoped file delta. Reused committed test evidence; pnpm typecheck/test/build, browser, duel, legacy and Unity suites not rerun (no executable change; local checkout unavailable). No new physical or deployment validation.
- **Next action.** Take [U1.5](docs/plans/PROGRESS.md#next-queue) in PowerShell from the repo: `.\tools\launch-codex.ps1 -Agent graphics -Task U1.5 -Model gpt-6.3-astra -Effort medium`. Use the approved Unity URP tools, retain the device evidence gate and avoid new art direction.

### 2026-12-16 — ChatGPT/Codex (Unity) — U1.4.2 Tahoe built, iPhone acceptance pending

- **Commits.** Claim `e80141b`, bake `c957f29`, scene, tests and captures `64a9286`, [evidence](unity/README.md#u142-build-and-checks) `5067979`, then this release. All `[skip ci]`. No Pages, Render or production deployment. No fixture, ref-u0, web, workflow or protocol changes.
- **Delivered.** Newport remains the default. **Tahoe** and **Newport** switch the same scene, preserving one or four cars. U0.5 terrain and U1.4.1 positions, fixed view and per-circuit diagnostics. [Game View comparison and limitations](unity/README.md#u142-visual-evidence). Rendering only.
- **Checks.** Official Unity plugin index, CLI and Pipeline skills, Editor Pipeline tests and captures, git/gh and GitHub reads recorded in the evidence. Editor 102/102, clean Windows export 89 EditMode and 13 PlayMode, bake, 464-event U0.4 round-trip, 49 hybrid tests and pnpm typecheck/test (1,792 passed, 19 skipped)/build/legacy (30) passed. Browser, duel and docs:rules omitted with no web, service or tuning changes.
- **Build.** [49708320202](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49708320202) passed on the first attempt. Verified unsigned ARM64 IPA, provenance, SHA-256 `64d816d347b3d6ae995539f81267fda84d22aea8d64fcf5c9bf249c93c0220c9`, draft and exchange cleanup. OI-15 absent, OI-16 open (no retry). No device result. PM retains formal closure of U1.4.1, U1.2.4 and U1.4.2.
- **Next action.** Owner runs [U1.4.2 on the iPhone 16 Pro Max](unity/README.md#u142-iphone-16-pro-max-acceptance). After acceptance recommend U1.5, Graphics on Codex CLI, GPT-6.3 Astra Medium.

### 2026-12-16 — Claude Code (Unity) — U1.2.4 relay retry (OI-16)

- **Commits.** Claim `2663513` (on GitHub), code and tests `7849749`, evidence `9f034e3`, then this release. `7849749` and the evidence carry `[skip ci]`; the push deploys nothing (no `src/`, `server/` or workflow change; Pages and `ios.yml` are skipped).
- **Done.** `message()` in `unity/Tools/hybrid_relay.mjs` retries only the peer download: three attempts, a fixed 3 s pause. Failed checks (non-302, non-HTTPS target) and HTTP 401/403 are final. Digest and size check, unseal, key handling, exchange format, cleanup and the workflow are untouched. Each failed or recovered attempt logs one `RELAY run= stage=peer-download attempt=n/3 outcome= cause=` line from a fixed vocabulary (no error text, URL or token); a first-attempt success logs nothing. Both original failures were in the `transfer` job, 1 s after the listing; their error text was never logged, so the cause is still unknown.
- **Tests.** `test_hybrid.py` 49/49 (38 + 11 new): no retry on first success; recovery on network, timeout, 429, 5xx and 404 at either request, second and third attempt, and in `receive` with the export digest still checked; permanent failure stops at exactly three attempts; 401/403, a failed redirect check and a wrong peer digest stop at one attempt; the context binding still fails after a retry; no secret in the log. 12 mutations of the retry, each failed the suite in temporary copies; the unmodified control passed.
- **Gates.** `pnpm typecheck`, `pnpm test` (1792 passed, 19 skipped), `pnpm build` passed. `export_ios.py` at `7849749`: 85 EditMode and 12 PlayMode passed. Not run: `pnpm test:legacy`, `docs:rules`, browser and duel suites (no `src/` change); no device test (the app is unchanged).
- **Hosted run.** [49702375268](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49702375268) green on `7849749` (authorize, transfer, build). No `RELAY` line, so no retry fired and the first attempt worked. The draft was deleted, both exchange artifacts are gone and no draft release exists (checked on GitHub). IPA 40,387,512 bytes, SHA-256 `26e2cf5b…f349041`, matches `provenance.json`, `evidence.txt` PASS, `unzip -t` clean; kept at `unity/Builds/U1.2.4-49702375268/` (ignored); the artifact expires 2026-12-17 02:42 UTC. Details: [README](unity/README.md#u124-relay-retry-evidence-oi-16).
- **OI-16 stays open** ([row](docs/OPEN_ISSUES.md)) until a retry is seen to fire and recover, or 30 days (to 2027-01-15) pass without a transfer failure. Meanwhile, a `FAIL stage=peer-download` preceded by three `RELAY` lines is a real outage.
- **Not touched.** `PROGRESS.md` and the plan row: please close U1.2.4 there (PM). No gameplay, fixtures, scenes, workflow permissions or deployments.
- **Tools.** Bash, Read and Edit directly; Python patch scripts for CRLF-safe edits; `probe_transfer.py` and `gh` through the owner's existing session. No skills, MCP or helpers. Limits: no `python3` on PATH (used the pinned 3.12 path); my first `probe_transfer.py` call passed a truncated digest and failed at `preflight` before any upload, so it created nothing.
- **Next action.** U1.4.2 (Snowy Tahoe in the U1.4 scene, Unity): `claude --agent unity`, then the [Next queue](docs/plans/PROGRESS.md#next-queue). It can replay the U1.4.1 Tahoe trace. Its hosted build should use the same relay.

### 2026-12-16 — Claude Code (Developer) — U1.4.1 Tahoe positions trace

- **Commits.** Claim `1c81ead` (on GitHub), fixture change `f06d100`, then this release. The push deploys GitHub Pages (fixtures, `tools/` and tests only; no `src/`, so the site is unchanged; no `server/` change, so no Render deploy).
- **Done.** `solo-normal-snowy-tahoe-1l` now carries the four-car `positions` trace (every 2nd tick, 1996 ticks), as Newport does. One constant, `TRACED_CIRCUITS`, in `tools/reference-races.ts`; the existing recorder, encoding and manifest tooling were reused. The positions test now covers both traced races; the fixtures README lists both.
- **Old vs new** (scratch script on `HEAD` copies). The 26 other race files are byte-identical. In the Tahoe file the only change is the added `positions` key; seed, routes, presses, hashes and summary are equal. In `index.json` only Tahoe's `positions` flag and `bytes` and `totalBytes` changed. `fixtures/reference/manifest.json` changed only in the races-directory sha256 (`node tools/reference-manifest.mjs`).
- **Budget.** 609,126 to 619,174 bytes (+10,048; Tahoe file 18,108 to 28,156) of the 1,153,434-byte Q60 A stop line.
- **U1.4 compatibility.** Same `PositionTrace` encoding and `every` = 2 that Newport uses and `unity/.../Core/Replay.cs` reads; checked through the TypeScript decode in the test. No Unity import or export was run.
- **Checks.** Run once each through `test-runner`: `reference-races` and `reference-manifest` (51/51), `pnpm typecheck`, `pnpm test` (1792 passed, 19 skipped), `pnpm build`. The first manifest run failed on the stale directory hash; fixed by regenerating the manifest, then rerun green. Not run: `pnpm test:legacy` and `docs:rules` (no `src/` or tuning change), browser and duel suites (no app or protocol change), Unity suites.
- **Tools.** Bash, Edit and Grep directly; `test-runner` twice; no `explore`, skills or MCP. Limits: the push hook rejects `git push -q` (only plain `git push origin main`); no Python in this shell.
- **Not touched.** `PROGRESS.md` and the plan row are PM's: please close U1.4.1 there.
- **Next action.** U1.2.4 (OI-16 relay retry, Unity): `claude --agent unity`, then the [Next queue](docs/plans/PROGRESS.md#next-queue). U1.4.2 follows and can now replay the Tahoe trace.

### 2026-12-16 — Claude Code (PM) — Queue refresh after U1.4 (Q146–Q151, Q119 A)

- **Commits.** Claim `522748c` (on GitHub), then the refresh and release commit. Documentation only, `[skip ci]`; nothing deploys.
- **Read.** Turn table (`none`), entries since the last planning entry, the strategic audit (the only new review) and the queue. Owner answered all A and reported landscape, safe areas, multitouch and audio passed on the iPhone (an owner report, recorded as such).
- **Closed.** U1.4. **Queue now (four rows):** U1.4.1 (Developer, Claude Code Sonnet, high effort), U1.2.4 (new: relay retry for OI-16, Unity), U1.4.2, GAME-06.5 (Reviewer, Codex).
- **Recorded.** Q146 shared math in ADR-0011 §6 (amendment), NET-02.2a and NET-02.3; audit A3 criteria in NET-03.4; Q149 corpus-ruleset decision deferred to NET-02.2b; audit [response](docs/reviews/2026-12-15-chatgpt-strategic-architecture-audit.md#response-owner--receiving-agents) written (Q150); no process item (Q151). Queue refresh history moved word for word to the Closed-items log; Q119: the 2026-12-14 entries moved to the [December archive](docs/handoff-archive/2026-12.md).
- **Open.** OI-16 queued as U1.2.4; OI-12/13/14/15 unchanged. Physical iPad stays U1.7.2.
- **Checks.** `git diff --check`; link and anchor read-back of the edited rows. No code changed; pnpm, browser and Unity suites not run.
- **Next action.** U1.4.1 (Developer): `claude --agent developer`, then the [Next queue](docs/plans/PROGRESS.md#next-queue) row 1.

### 2026-12-16 — ChatGPT/Codex (Unity) — Owner accepted U1.4

- **Commits.** Claim `a146b63`, [acceptance and iPhone evidence](unity/README.md#u14-iphone-16-pro-max-acceptance) `f3b658b`, then this release. Documentation and evidence only, `[skip ci]`.
- **Result.** Owner accepted U1.4. The iPhone 16 Pro Max export on iOS 27.2.1 matches the IPA build GUID and records Newport launch, one-car and four-car portrait replay, and diagnostics JSON. Separate device results for landscape, safe areas, multitouch and audio, and a device drawing trace were not supplied. The automated TypeScript round-trip remains the trace evidence.
- **Checks.** Parsed the export, matched its checksum and build ID, and ran `git diff --check`. The implementation checks are in the previous entry. No suites rerun for this evidence update. OI-16 follow-up remains open.
- **Next action.** PM records owner acceptance and queues [U1.4.1](docs/plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility) for the Developer role. Recommended platform and model for U1.4.1 are Claude Code CLI, Sonnet, high effort.

### 2026-12-15 — ChatGPT/Codex (Unity) — U1.4 Newport built, iPhone acceptance pending

- **Commits.** Claim `1c07889`, bake `32b8313`, scene and tests `aa56a1c`, Game View captures and build source `a227991`, [evidence](unity/README.md#u14-automated-evidence) `3e249a1`, then this release. `[skip ci]`, no Pages or Render deployment. Fixtures, ref-u0 and protocols unchanged.
- **Delivered.** Newport v8 and the 9,892-triangle roadster, looping seat 0 or all four recorded cars, whole-course fit, independent pad and drawing contacts, audio, shareable U0.4 trace and U1.3 diagnostics. Rendering only. [Unsigned IPA](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49649390989/artifacts/16931273832) verified locally in `unity/Builds/U1.4-49649390989/`, SHA-256 `19afcff37ff99473c1705712c86dc60d137577b7159e3791b3f15d6d841b51a0`.
- **Checks.** Official Unity plugin index, CLI and Pipeline skills, plugin discovery, Editor inspection, captures and tests, git/gh and GitHub reads [recorded here](unity/README.md#u14-automated-evidence). Editor 97/97, clean export 85 EditMode and 12 PlayMode, 464 events identical through TypeScript, bake check, 38 hybrid tests, pnpm typecheck/test (1,792 passed, 19 skipped)/build/legacy (30) passed. Browser and duel suites omitted, no web or server changes.
- **Open.** OI-15 absent. OI-16 triggered in [49648579978](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49648579978), `peer-download` failed before compilation. PM follow-up for relay retry per Q143. Same export succeeded in [49649390989](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49649390989). Both drafts and exchange artifacts removed. No physical checks this turn. iPad stays U1.7.2, Q119 unchanged.
- **Next action.** Owner runs [U1.4 acceptance on iPhone 16 Pro Max](unity/README.md#u14-iphone-16-pro-max-acceptance). After acceptance recommend U1.4.1 (Developer, Claude Code CLI, Sonnet, high effort) for the Tahoe recording.

### 2026-12-15 — Claude Code (Netcode) — Owner chose shared math for NET-02

- **Commits.** Claim `67b3ea8`, then this release. Documentation only, `[skip ci]`; nothing deploys.
- **Owner decision: A.** NET-02 uses shared C# `sin`, `cos`, `atan2`, `exp`, `Min` and `Max` on phones and server, and the corpus reference is re-recorded from a JavaScript twin of the same functions ([report](docs/benchmarks/2026-12-15-u1-6-float-determinism.md#for-the-owner-and-pm-before-net-02)). The live web game keeps its own math. Q-NET-4 stays with NET-02.3.
- **For the PM (not done, PM files).** Number the decision, note it in ADR-0011 §6, and add the shared math and the re-recording to the NET-02 rows of the [migration plan](docs/plans/pending/native-unity-migration.md) before NET-02.1 is queued. The existing corpus stays as recorded.
- **Checks.** `git diff --check` clean. No code changed; no suites run.
- **Next action.** Unchanged: U1.4 (Unity), row 1 of the [Next queue](docs/plans/PROGRESS.md#next-queue): `claude --agent unity`.

### 2026-12-15 — Claude Code (Netcode) — U1.6 closed with the iPhone result

- **Commits.** Claim `ac3916c`, then this release with the [report](docs/benchmarks/2026-12-15-u1-6-float-determinism.md) and the owner's raw export. Documentation only, `[skip ci]`; nothing deploys.
- **Result (iPhone 16 Pro Max, iOS 27.2.1, IL2CPP, against Linux .NET).** Bit-identical: all basic arithmetic, `sqrt`, multiply-add (not fused) and the shared sine. Different: `sin`, `cos`, `atan2`, `exp` by 1 ulp in the samples, and `Math.Min`/`Math.Max` of zeros with opposite signs. Synthetic drift 2.1e-13 m in a minute; not evidence for a real race.
- **Meaning.** Nothing here requires fixed-point. Q-NET-4 stays with NET-02.3.
- **Flagged: one owner decision before NET-02.** Shared C# math functions with a re-recorded reference (A, recommended) or tolerances instead of exact hashes (B); [details](docs/benchmarks/2026-12-15-u1-6-float-determinism.md#for-the-owner-and-pm-before-net-02). The PM numbers it; A changes how ADR-0011 §6 is met.
- **Checks.** Export hash recorded, comparison rerun by the agent with the same result, `git diff --check` clean. Not run: pnpm, Unity, browser and duel suites (no code changed since `689fa31`).
- **Unresolved.** The decision above; iPad (U1.7.2); landscape layout of the Math probe button not reported. The button stays in the skeleton; U1.4 may remove it once its scene needs the space.
- **Next action.** U1.4 (Unity), now row 1 of the [Next queue](docs/plans/PROGRESS.md#next-queue): `claude --agent unity`.

### 2026-12-15 — Claude Code (Netcode) — U1.6 probe built; iPhone run pending

- **Commits.** Claim `140a8b5`, probe `689fa31`, then this release with the [report](docs/benchmarks/2026-12-15-u1-6-float-determinism.md) and [evidence](unity/README.md#u16-build-and-device-evidence). `[skip ci]`; nothing deploys (no Pages, no Render).
- **Owner approved.** The plan, Q144 A (own manual workflow `unity-math-probe.yml`) and Q145 A (V8 column).
- **Measured.** Arithmetic, `sqrt`, multiply-add and a sine built from arithmetic are bit-identical on .NET (Linux x64 and ARM64, Windows) and V8. `sin`, `cos`, `atan2` and `exp` differ in the last bit between C libraries, and on one Linux machine when glibc's FMA versions are off. Synthetic drift at most 1.8e-13 m in a minute; not evidence for a real race.
- **Flagged to the owner and PM before NET-02.** .NET cannot reproduce the V8 corpus hashes (ADR-0011 §6) with its own math functions. Choose then between shared C# functions with a re-recorded reference, or a tolerance for the port check. No decision needed before the iPhone result.
- **Checks.** Unity EditMode 74/74, PlayMode 10/10 (local and clean export); `pnpm typecheck`, `pnpm test` (1,792 passed, 19 skipped), `pnpm build`; comparer self-test 11/11; [Linux run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49630977000) and [IPA run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49632830633) passed. Not run: browser and duel suites, `pnpm duel:build`, `pnpm test:legacy` (no `src/` or `server/` change); the button on a device or on screen.
- **Unresolved.** U1.6 stays open until the iPhone export is compared. iPad stays U1.7.2. Q119 unchanged.
- **Next action.** Owner: the [U1.6 owner check](unity/README.md#u16-owner-check-iphone-16-pro-max). Then `claude --agent netcode` to add the iPhone column and close the row.

### 2026-12-15 — ChatGPT (PM) — Owner device row closed

- **Commits.** Claim `62ebe2f`; plan updates `e90c1f0`, `222766d`, `558732b`, `dbb9a4b`, `1ed160f`, `c3a5545`, `5e28177`, `7880668`; queue `a78b8cf`; then this release. Documentation only, `[skip ci]`; no Pages or Render deployment requested.
- **Closed by explicit owner approval.** IOS-01.1, GAME-06.2 and all ten [iPhone batch checklist rows](docs/plans/pending/paddock-circuits-cup-owner-steps.md#iphone-batch-2026-12-10). Linked plans updated; row removed. No additional device logs, tested revision, individual observations, second-client details or quantitative measurements supplied; this is owner disposition, not independent test evidence. B28b.1, B14.1, CAM-05.1, GAME-06.3 and GAME-06.5 are not closed by this decision. Unity device gates remain separate.
- **Checks.** GitHub read-back of three queue rows and ten accepted checklist rows; no code changed. pnpm, browser, Unity and physical checks not run. No local git diff check available.
- **Next action.** U1.6 (Netcode, Claude Code), now row 1: `claude --agent netcode` and the [Next queue](docs/plans/PROGRESS.md#next-queue). Strategic audit decisions remain separate.

### 2026-12-15 — ChatGPT (Reviewer) — Strategic architecture audit

- Claim `5369ec7`, [audit](docs/reviews/2026-12-15-chatgpt-strategic-architecture-audit.md) `b529875`, index `842da77`, then this release. Documentation only; Pages push excludes these paths; no Render deployment requested.
- Reviewed pinned `13b87d0`: retain Unity, pure C# core, authoritative rooms and Postgres; nine strategic findings, weighted assessment 6.1/10. Prioritize determinism/version contract, fair netcode authority bake-off, paid capacity before beta, room routing and production release/security. Owner decisions pending; no plans or code changed.
- Checks: GitHub pinned reads, representative source, prior benchmark evidence and external technical references. No new runtime tests, device checks, live infrastructure inspection or load tests; no matching local Unity CLI skill available in chat. Initial report tree creation returned 422; used contents API under verified claim; report and index verified on main. Scope and assumptions in audit.
- Next action: resume existing queue with U1.6 (Netcode), respecting owner device rows; owner/PM may accept, adapt or decline strategic findings before any new work.

### 2026-12-15 — Claude Code (PM) — U1.2.3 and U1.3 closed; queue is four rows

- **Commits.** `a3edaee` claim, then this release. Documentation only, `[skip ci]`; nothing deploys (no Pages, no Render).
- **Closed.** U1.2.3 (live check in run 49593958562) and U1.3 on the iPhone 16 Pro Max export alone (Q141 A, iPad stays U1.7.2). [Closure record](docs/plans/pending/unity-u0-u1-delivery.md#u123-and-u13-closure-2026-12-15). Rows removed; U1.6 is row 2, U1.4 row 3 (its row now says it reuses the U1.3 overlay and export format), GAME-06.5 row 4.
- **Answered (all A).** Q141 one device; Q142 the iOS 27.2.1 versus iOS 26 difference is a comparability note, no re-baseline; Q143 the relay's `peer-download` failure is deferred as [OI-16](docs/OPEN_ISSUES.md); Q135 `unity-ios-hybrid.yml` now listed in the Unity role file; Q140 the TOOL-01 plan is archived and its links fixed in `docs/ai/tool-routing.md` and the TOOL-01.6.1 review. Q119 stays optional and open.
- **Files touched.** `PROGRESS.md`, the U0/U1 delivery plan, `OPEN_ISSUES.md`, `docs/roles/unity.md`, `docs/ai/tool-routing.md`, the TOOL-01.6.1 review (links only), `docs/plans/archive/ai-tool-routing.md` (moved).
- **Checks.** No remaining links to `pending/ai-tool-routing.md` outside the handoff archive; `git diff --check` clean. Not run: pnpm, browser, Unity (no code changed).
- **Unresolved.** Q119. OI-12 to OI-16 deferred with their triggers. Row 1 owner checks still open (IOS-01.1, GAME-06.2, iPhone batch).
- **Next action.** U1.6 (Netcode, Claude Code): `claude --agent netcode`, then take row 2 of the [Next queue](docs/plans/PROGRESS.md#next-queue). GAME-06.5 (Codex) can run in parallel as its own turn.

### 2026-12-15 — Claude Code (Unity) — U1.3 device evidence recorded; ready for PM review

- **Commits.** `4f1c027` claim, then this release with the [device evidence](unity/README.md#u13-device-evidence-owner-iphone-16-pro-max) and the two raw exports in `unity/Evidence/u1-3/`. `[skip ci]`; nothing deploys.
- **Device (owner, iPhone 16 Pro Max, iOS 27.2.1, IPA from run 49593958562).** Install, cold launch (2,658 ms to first frame), 14.1 min portrait run: p95 16.842 ms, p99 16.925 ms, 2 frames over 20 ms. Thermal nominal, footprint flat at 259 MiB after the first minute, the ten-minute probe at 600,011 ms. All native readings present (only the 10 web-only fields unavailable). Export JSON worked twice through the share sheet.
- **Owner report only.** Copy JSON works; both landscapes keep the overlay inside the screen. No landscape export was taken.
- **Fixed.** The owner-check PowerShell now also searches iCloud Drive's Downloads, where Save to Files put the first export.
- **Checks.** Exports parsed and figures re-derived; `git diff --check` clean. Not run: Unity, pnpm, browser, legacy and duel suites (no code changed since `690b8cc`, whose checks are in the previous entry).
- **Unresolved.** iPad, the second device of the reference pair, is untested (U1.7.2). The PM decides whether U1.3 closes on one device. The relay's one-off `peer-download` failure was not reproduced. Q140, Q135 and Q119 unchanged.
- **Next action.** PM (`claude --agent pm`): close U1.2.3 and decide U1.3 closure in the [Next queue](docs/plans/PROGRESS.md#next-queue) and the [delivery plan](docs/plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility).

### 2026-12-15 — Claude Code (Unity) — U1.3 diagnostics built; hosted IPA passed; device export pending

- **Commits.** `24b7595` claim, `690b8cc` diagnostics, plugin and tests, then this release with [evidence and the owner check](unity/README.md#u13-evidence-automated-only-no-device). `[skip ci]`; nothing deploys.
- **Built.** One JSON record per launch in the U0.10 format: frames (nearest-rank, 20/34/250 ms, hidden intervals excluded), memory and thermal every 15 s and at 10:00 active (U0.10.1 F1), cold launch, thermal changes. Null fields listed with reasons in `unavailable`. iOS plugin for phys_footprint, available memory, thermal, Low Power Mode, process start, share sheet. Export taps use the Input System (it cannot feed IMGUI); Runtime now references `Unity.InputSystem`, boundary test updated.
- **Automated evidence.** EditMode 59/59 and PlayMode 9/9, locally and in the clean import; 12/12 mutations caught. Export zero warnings; the plugin compiles in the Xcode project and all 16 entry points are in the IPA. [Run 49593958562](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49593958562) passed; IPA SHA-256 `a8abfd1d…cbba9d` checked locally (unsigned ARM64, bundle ID, iOS 26.0, no signing files).
- **U1.2.3 live check.** The first text probe (run 49591996623) failed in the unchanged relay (`peer-download` 1 s after listing `receiver.pub`), and the failure-path cleanup left no draft or artifact. The repeat and the build run cleaned up on the success path. U1.2.3 is verified on live GitHub. The one-off relay download failure is unexplained (not reproduced). A recurrence would justify a retry in `message()`; that needs a plan item.
- **Device evidence.** None. Install, readings, buttons, share sheet and orientations are unverified until the owner runs the [check](unity/README.md#u13-owner-check-iphone-16-pro-max).
- **Checks.** `pnpm typecheck`, `pnpm test` (1792 passed | 19 skipped (1811)), `pnpm build`, `test_hybrid.py` 38/38 passed. Not run: browser, legacy and duel suites (no web code changed), iPad.
- **Tools.** Unity plugin index and `unity-cli` read; Unity batch tests and the repo exporter were the gates.
- **Unresolved.** U1.3 stays open until the owner's export is recorded. PM: mark U1.2.3 closed (live check passed) and U1.3 awaiting device evidence. Q140, Q135 and Q119 unchanged.
- **Next action.** Owner: run the [U1.3 owner check](unity/README.md#u13-owner-check-iphone-16-pro-max) on the iPhone 16 Pro Max and give the JSON to the next Unity turn (`claude --agent unity`).

### 2026-12-15 — Claude Code (Unity) — U1.2.3 gate met, ready for PM closure

- **Commits.** `4e723b9` claim, `06fb5c4` cleanup fix and tests, then this release with [evidence](unity/README.md#u123-cleanup-and-regression-evidence) and the [review response](docs/reviews/2026-12-15-claude-u1-2-2.md#response-by-the-author-of-the-reviewed-work). `[skip ci]`; nothing deploys. The owner gave this item to Claude Code instead of Codex.
- **F1.** Exchange cleanup requires both artifacts after a successful receive, and stops an unfinished run before listing. Unconfirmed cleanup fails. New behavior: if the Windows command fails before it sees the download succeed, it cancels the hosted run.
- **F2.** All seven surviving mutations are caught, plus eight mutations of the new cleanup. No change to the relay, build script, workflow, permissions or route.
- **Checks.** `test_hybrid.py` 38/38; `pnpm typecheck`, `pnpm test` (1792 passed | 19 skipped (1811)) and `pnpm build` passed. Not run: hosted build (excluded by the plan), Unity Editor, macOS, browser, legacy and duel suites (no Unity project or web code changed).
- **Tools.** Unity plugin index read; no listed skill covers this Python/Node tooling.
- **Unresolved.** The cleanup is untested against live GitHub until the U1.3 hosted build. No independent review of this follow-up; the plan does not require one. Q140, Q135 and Q119 unchanged.
- **Next action.** PM: close U1.2.3 in [row 2](docs/plans/PROGRESS.md#next-queue) and its [plan](docs/plans/pending/unity-u0-u1-delivery.md#u123--exchange-cleanup-and-regression-tests). Then U1.3 (Unity, Claude Code): `claude --agent unity`.

### 2026-12-15 — Claude Code (PM) — IOS-03.3 closed on the owner report

- **Commits.** `5efd2ca` claim, then this release. Documentation only, `[skip ci]`; nothing deploys.
- **Closed.** IOS-03.3: the owner reports foreground, background/tab, manual lock and return all passed in Safari and the Home Screen web app ([evidence](docs/plans/pending/foreground-screen-awake.md#physical-evidence--2026-12-15-owner-report)). Phone model, iOS version, Auto-Lock setting and loaded build were not supplied. Queue is six rows.
- **Still open.** IOS-01.1 (installed app: background, manual lock, return) stays in row 1 with GAME-06.2 and the iPhone batch; the web pass does not cover it.
- **Unresolved.** Q140 (TOOL-01 plan link edits, then archive) and Q135 (list `unity-ios-hybrid.yml` in the Unity role file) were proposed, not answered. Q119 stays optional.
- **Checks.** Queue renumbered 1–6; `git diff --check` clean. Not run: pnpm, browser, Unity (no code changed).
- **Next action.** U1.2.3 (Unity, Codex): `.\tools\launch-codex.ps1 -Agent unity -Task U1.2.3 -Model gpt-6.2-sol -Effort high`.

### 2026-12-15 — Claude Code (PM) — TOOL-01.4 closed; UnityLinker stall recorded as OI-15

- **Commits.** `8245da8` claim, then this release. Documentation only, `[skip ci]`; nothing deploys.
- **Closed.** TOOL-01.4 (Q138 A): CLI lists the project, hosted unsigned IPA run 49568724104 on `03126d5`, no package code in the player, owner accepted the leftover names ([evidence](unity/README.md#editor-control-from-the-cli-tool-014)). Automated evidence only, no device. Queue is seven rows; U1.4 no longer waits on it.
- **Tracked.** [OI-15](docs/OPEN_ISSUES.md): one `UnityLinker` export stall over 17 minutes, cause unknown, deferred with a recurrence trigger and no queue row (Q139 A).
- **Not done.** The [TOOL-01 plan](docs/plans/pending/ai-tool-routing.md) stays in `pending/`, marked all done. Archiving it breaks links in `docs/ai/tool-routing.md`, `docs/handoff-archive/2026-12.md` and two reviews, files the PM role does not own.
- **Unresolved.** Q140: allow a one-off PM edit of those links so the plan can move to `archive/` (recommended A). U1.2.3 F1 is still open, so check hosted exchange artifacts by hand. Q135 and Q119 stay optional.
- **Checks.** Relative links in the changed lines resolve; queue renumbered 1–7. Not run: pnpm, Unity, hosted builds (no code changed).
- **Next action.** U1.2.3 (Unity, Codex): `.\tools\launch-codex.ps1 -Agent unity -Task U1.2.3 -Model gpt-6.2-sol -Effort high`.

### 2026-12-15 — Claude Code (Unity) — TOOL-01.4 gate met, ready for PM closure

- **Commits.** `dff0d45` claim, `8b951da` [evidence](unity/README.md#editor-control-from-the-cli-tool-014), then this release. Docs only, `[skip ci]`; nothing deploys.
- **Gate.** CLI lists the project; [hosted run 49568724104](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49568724104) on `03126d5` (owner dispatch) produced the unsigned IPA; no package code in either binary, and the owner accepted the leftover names in data files.
- **Checks.** IPA hash, contents and unsigned ARM64 binaries verified locally; no draft or exchange artifact left. EditMode 15/15 and PlayMode 1/1 on `03126d5`. pnpm suites not repeated (docs only since they passed). No device install.
- **Finding.** One owner export hung in `UnityLinker` for over 17 minutes; a repeat passed. Cause unknown, no issue opened. PM to decide whether to track it.
- **Next action.** PM: close TOOL-01.4 in [row 5](docs/plans/PROGRESS.md#next-queue) and its [plan](docs/plans/pending/ai-tool-routing.md#phased-plan). Then U1.2.3 (Unity, Codex): `.\tools\launch-codex.ps1 -Agent unity -Task U1.2.3 -Model gpt-6.2-sol -Effort high`.

### 2026-12-15 — Claude Code (Unity) — TOOL-01.4 package installed; hosted IPA check open

- **Commits.** `671318e` claim, `bbecf00` `com.unity.pipeline` 1.1.0, `ce614fc` [evidence](unity/README.md#editor-control-from-the-cli-tool-014) and routing doc, then this release. `[skip ci]`; nothing deploys. Owner approved taking it ahead of U1.2.3 and U1.3, and the two documentation files.
- **Done.** The Unity CLI lists and drives the open project, console clean, no project drift. Clean Windows export of `bbecf00` passed. Automated evidence only, no device.
- **Player contents.** IL2CPP project and metadata are byte-identical to the U1.2.2 export, so no package code ships. Two assembly names and some script records remain in data files. The package's runtime toggles stay off.
- **Checks.** EditMode 15/15, PlayMode 1/1, `test_hybrid.py` 23/23, `pnpm typecheck`, `pnpm test` (1,792 passed, 19 skipped) and `pnpm build` passed. Not run: hosted Xcode build, browser, duel and legacy suites (no web code changed).
- **Tools.** Skill `unity-pipeline`, Unity CLI 1.3.0, git/gh. The package reports command usage to Unity's Editor analytics when those are on.
- **Unresolved.** TOOL-01.4 stays open on two owner items: the hosted unsigned IPA from a commit with the package, and acceptance of the leftover names. PM then closes the row. U1.2.3 F1 is not fixed yet, so check the exchange artifacts by hand after a hosted run.
- **Next action.** Owner: export and dispatch the hosted build from current `main` with the [U1.2.2 commands](unity/README.md#u122-transfer-gate).

### 2026-12-15 — Claude Code (PM) — U1.2.2 and U1.2 closed; native queue refreshed

- **Commits.** `c7b8496` claim, `cf38a06` plans, queue and ADR note, then this release. Documentation only, `[skip ci]`; nothing deploys.
- **Closed.** U1.2.2 and U1.2 ([closure record](docs/plans/pending/unity-u0-u1-delivery.md#u12-and-u122-closure-2026-12-15)): hybrid build passed, [review](docs/reviews/2026-12-15-claude-u1-2-2.md) accepted with two non-blocking P2 findings, install and launch on the iPhone 16 Pro Max **reported by the owner**. Orientation, safe area, iOS version and all other device checks remain unreported. U1 stays open until U1.9; U1.2.1 stays deferred.
- **Queue (eight rows).** Owner checks in rows 1–2, then U1.2.3, U1.3, TOOL-01.4, U1.6, U1.4, GAME-06.5. IOS-01.1, GAME-06.2 and the iPhone batch share one row and one IPA (#366 or later).
- **Findings.** The review text says six mutations survive, but its table names seven (M1, M8–M12, M14); U1.2.3 covers all seven. Only Newport has a race position trace, and U1 has no simulation, so U1.4.1 (Developer, Tahoe trace) and U1.4.2 (Unity, Tahoe scene) precede U1.5, and U1.7 results are [rendering-only](docs/plans/pending/unity-u0-u1-delivery.md#newport-and-tahoe-scope-reconciled-2026-12-15). Neither delays U1.4.
- **Checks.** Links and anchors in the changed plan lines resolve; `git diff --check` clean; local IPA SHA-256 matches the review; Codex launcher dry run accepts the next assignment. Not run: pnpm suites, Unity and hosted builds (no code changed).
- **Unresolved.** Q135 (list `unity-ios-hybrid.yml` in the Unity role file) and Q119 housekeeping, both optional. Owner may reverse the Tahoe choice (Q137) before U1.4.1 starts.
- **Next action.** U1.2.3 — Unity role, Codex CLI on Windows, GPT-6.2 Sol, High: `.\tools\launch-codex.ps1 -Agent unity -Task U1.2.3 -Model gpt-6.2-sol -Effort high`.

### 2026-12-15 — Claude (Reviewer) — U1.2 review of U1.2.2: accepted

- **Commits.** `4ff1b7c` claim, `028e980` [review](docs/reviews/2026-12-15-claude-u1-2-2.md) and index row, this release. Docs only; `[skip ci]`, nothing deployed. Published by the owner from a bundle (no GitHub write credential in this session).
- **Verdict.** Accept; no P0/P1. Independently verified: IPA SHA-256 `862cd418…8528`, ZIP integrity, bundle ID, iOS 26.0 floor (plist and `LC_BUILD_VERSION`), thin ARM64 unsigned executable and UnityFramework, no signing/licence/credential material; export digest `6a591840…baa8` and commit `c6bf295` via `verify()` with a wrong-commit negative control; hosted run 49551425796 jobs, timings, actor and ref; pinned actions = official v7 tags; zero exchange artifacts on all hybrid runs, no releases or drafts.
- **Owner evidence.** Owner reports install and launch on iPhone 16 Pro Max (2026-12-15). Orientation, safe-area and iOS version not reported, not inferred.
- **Findings.** F1 P2 exchange cleanup succeeds when an artifact is missing from the listing; F2 P2 six of 15 mutations survive the 23 focused tests (credential-free `xcodebuild` env, envelope context, relay digests, `ROOTS`). Neither blocks U1.2.
- **Checks.** `test_hybrid.py` 23/23 (Linux, Python 3.13, Node 22), 15 mutation controls, IPA/archive scans. Not run: pnpm suites (no source change), hosted logs, Unity, Xcode, device. Implementation not modified.
- **Next action.** PM (Claude Code, Windows, Claude Opus 5.5, medium effort): close U1.2.2 and U1.2 with the owner's install report, keep the Mac route and U1.2.1 deferral, send F1/F2 to the Unity author for the response section (or a small follow-up item), and queue U1.3 and U1.6.

### 2026-12-15 — Codex (Unity) — U1.2.2 validated, U1.2 ready for owner and Reviewer

- **Commits.** `d162ce1` claim, `b3e0554` isolated permission, `55551a0` encrypted transfer, `c6bf295` unsigned build, `a41d3cd` cleanup confirmation, `102cb53` [evidence and commands](unity/README.md#u122-build-evidence). Manual GitHub jobs only. Pushes skipped unrelated Pages and Capacitor CI. No Render, new credentials, signing or hosted Unity activation.
- **Q128 verified.** Owner approved the isolated write job. [Text probe](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49548411332) and [two-runner probe](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49549298295) passed. [Build 49551425796](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49551425796) on `c6bf295` passed. Windows 6000.3.30f1 EditMode 15/15, PlayMode 1/1, clean export, zero errors/warnings. Read-only build runner, Xcode 26.6, SDK 26.5. Local IPA checksum, package contents, unsigned ARM64 iOS executable and UnityFramework verified. No credential markers found in the targeted log scan.
- **Cleanup.** The first exchange deletion check failed after the draft was removed. Both exchange files subsequently returned 404. No drafts remained. [Final live retry test](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49553159426) passed with zero artifacts. Only the IPA and evidence remain on the build run until 2026-12-16 13:35 UTC. Local copy `unity/Builds/U1.2.2-49551425796/RoadsterRaceU1-unsigned.ipa`.
- **Checks and tools.** Rechecked skill, plugin, connector and MCP inventories. Reused official Unity `using-unity` and `unity-cli` instructions and batch references. Invoked Unity CLI 1.3.0, git/gh, GitHub Actions, Python, Git Bash and Node. YAML, diff checks, 23 focused tests, pnpm typecheck/test (1,792 passed, 19 skipped) and build passed. No browser, legacy or duel suites for native tooling. No device or independent review claim.
- **Queue handoff.** U1.2.2 satisfies the hybrid build gate. PM to replace [row 5](docs/plans/PROGRESS.md#next-queue) with U1.2 iPhone 16 Pro Max install/launch and independent review of the workflow, transfer, IPA and evidence per Q128. PM-owned plan files are outside this Unity claim. U1.2.1 remains deferred.
- **Next action.** U1.2 — independent Reviewer on Codex CLI, GPT-6.3 Astra High, check `7acad87..102cb53` and the [build evidence](unity/README.md#u122-build-evidence) against the downloaded IPA.

### 2026-12-15 — Codex (Unity) — U1.2.2 quota confirmed, read-only draft access denied

- **Commits.** `de49501` claim, `a3b2dab` sized text upload and fixed HTTP diagnostics, `24753cd` [probe evidence](unity/README.md#u122-transfer-gate). Manual macOS checks only. Used `[skip ci]` to avoid unrelated Pages and Capacitor deployments. No Render or permission changes.
- **Q128 gate 2 open.** Owner confirmed quota. A file upload fixed the stdin HTTP 400. [First run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49546240449) failed at runner read. [Repeat](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49546643046) on macos-26-arm64 confirmed HTTP 403 with `contents: read` after exact owner/main authorization. Both anonymous paths returned 404, owner downloaded the matching 36 bytes, cleanup confirmed deletion and zero probe drafts remain. No export uploaded. Hosted compile, IPA, device and review gates remain open.
- **Checks.** Skill/plugin/connector/MCP discovery repeated. Applied Q71 git/gh and official GitHub docs, Python and Git Bash 18/18, YAML parse, diff checks, pnpm typecheck/test (1,792 passed, 19 skipped) and build passed. Reused the prior official Unity CLI evidence at `bef546c` for unchanged Unity project and exporter. No new Editor session, browser, legacy, duel or device runs.
- **Next action.** U1.2.2 — owner decides whether to permit built-in `contents: write` for a dedicated text-only probe job, isolated from compilation. If approved, resume on Windows with Codex CLI, Unity, GPT-6.3 Astra High at the [transfer gate](unity/README.md#u122-transfer-gate).

### 2026-12-15 — Codex (Unity) — U1.2.2 Windows export verified, transfer gate open

- **Commits.** `85c41bc` published claim, `5574ad3` exporter, `bef546c` LF snapshot fix and regressions, `eaebe47` [text-only transfer probe](unity/README.md#u122-transfer-gate). Release push uses `[skip ci]` to avoid unrelated Pages and Capacitor jobs while quota is unconfirmed. No Render, signing, activation or service changes.
- **Windows evidence at `bef546c`.** Initial import rewrote only 19 CRLF endings in ShaderGraphSettings.asset. Clean rerun from Git LF bytes on 6000.3.30f1 (2fdaaa454674) with iOS support passed EditMode 15/15, PlayMode 1/1 and Release export (80.3 s, zero errors/warnings, no project drift). Disk free 82,044,796,928 → 78,205,505,536 bytes during run. Private `unity/Builds/hybrid-4l6m1hap/export.zip` SHA-256 `ac9a592e860b13862c0994d9f6702a8c1e8c29098689b747d08d27921b0b03be`, 260,825,182 bytes. All 3,004 files restored byte-identically (1,013,518,643 bytes). ARM64 Mach-O headers confirmed for IL2CPP, compiler and Bee. Regenerate for the eventual build commit.
- **Checks.** Python 3.12 and Git Bash 18/18 including archive rejection, owner/ref guard, marker, freshness and simulated draft cleanup. YAML parsed. pnpm 11.25.0 typecheck, test (1,792 passed, 19 skipped), build and diff checks passed. Browser, duel, legacy and device suites omitted for build tooling only.
- **Routing.** Searched skills, plugins, connectors and MCP inventory. Read and applied official Unity `using-unity` and `unity-cli` (editors-install, diagnostics-maintenance, build-run-test, common-workflows). CLI 1.3.0 discovery, module inventory, batch test/run succeeded without a connected Pipeline Editor. Used git/gh per Q71 and official GitHub docs. No installs or delegates.
- **Blocked at [Q128 gate 2](docs/plans/pending/unity-u0-u1-delivery.md#u122--hybrid-ios-build).** gh verified owner push access, public repo and read-only workflow default. Draft asset access and deletion with this setup remain unproven. Owner quota confirmation outstanding. No draft, upload or hosted run. Xcode compilation, runner capacity, unsigned IPA and sanitized hosted evidence still to implement after transfer proof. U1.2 install/launch and independent review remain open. U1.2.1 deferred.
- **Next action.** U1.2.2 — after owner quota confirmation, resume on Windows in Codex CLI, Unity, GPT-6.3 Astra High for the [private transfer probe](unity/README.md#u122-transfer-gate). Keep the export local until the probe passes.

### 2026-12-15 — Claude Code (PM) — GAME-06/06.1 closed; combined review queued (Q129–Q131 A)

- **Commits.** `98fb172` claim (on GitHub), then the planning commit and this release, each published with the single push TOOL-02 allows. Documentation only: the Pages and iOS workflows exclude these paths, so nothing deploys and Render is not touched.
- **Closed.** GAME-06 and GAME-06.1. [Run 49497828956](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49497828956) on `e9ec4ab`: success, 26 of 26 jobs, `deploy` and `public-smoke` green. Live `/health`: revision `e9ec4ab`, protocol 13, physics 22, compiler 21, `maxSeats` 4 (verified by request, 2026-12-15). [Evidence](docs/plans/pending/starting-ghost-duration.md#release-verification-2026-12-15-pm).
- **IOS-03.2 closed (Q129 A).** [Run 49527178648](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49527178648) on `a398f82` was `in_progress` at the first check and had completed successfully, with `deploy` and `public-smoke` green, before this release. The row is removed. IOS-03.3 (owner, physical retest on build `a398f82`) stays open.
- **Queue (six rows).** Row 6 is now GAME-06.5, the single combined Codex review (Q126 A; GPT-6.2 Sol High recommended, availability unverified). GAME-06.2 (row 3) is unblocked. U1.2.2 (row 5) stays the next native assignment with Q128 unchanged.
- **Issue.** [OI-14](docs/OPEN_ISSUES.md): `prototype.spec.ts:67` held-thrust timeout, older than IOS-03.2, deferred (Q130 A) with OI-12/OI-13.
- **Checks.** `pnpm typecheck` and `pnpm test` through test-runner on the edited tree: typecheck passed; 1792 tests passed, 19 skipped, 152 files. No code changed, so build, browser, duel and legacy suites were not run.
- **Unresolved.** IOS-01.1 remaining lifecycle checks, IOS-03.3, GAME-06.2 and the iPhone batch have no device result. Q119 housekeeping still untaken.
- **Next action.** Confirm IOS-03.2: `Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace; gh run view 49527178648`. Then `claude --agent unity` takes [U1.2.2](docs/plans/PROGRESS.md#next-queue); in parallel the owner starts the Codex review GAME-06.5 and, once an IPA from `e9ec4ab` or later is installed, GAME-06.2.

### 2026-12-15 — ChatGPT (PM) — U1.2.2 hybrid iOS build approved

- **Commits.** `1a3fca2` claim, `cceef30` plan/decision, then this release on `main`. Documentation only; no intended Pages, Render or iOS build deployment.
- **Decision.** Owner asked to apply the Windows Unity export + GitHub-hosted Xcode alternative. Recorded Q128 A in [PROGRESS](docs/plans/PROGRESS.md), [ADR-0012](docs/adr/0012-unity-ios-baseline.md) and [U1.2.2 delivery gate](docs/plans/pending/unity-u0-u1-delivery.md#u122--hybrid-ios-build); reconciled migration and tool routing. Row 6 is U1.2.2 (Unity, Claude Code), without increasing queue length. After a successful hybrid build, restore U1.2 owner install/launch and independent Reviewer gate. Original Mac path stays optional; U1.2.1 remains deferred.
- **Limits.** Windows-to-macOS IL2CPP portability, safe private transfer and hosted runner disk/quota are unverified. No paid services, new credential provisioning, public generated source or self-hosted public runner authorized. No executable files changed. Verified claim-only tree, five-file documentation diff and committed task/decision references on GitHub; pnpm/Unity/Xcode/device checks not run for this documentation-only turn.
- **Next action.** After existing release verification and urgent queued work, `claude --agent unity` takes [U1.2.2](docs/plans/PROGRESS.md#next-queue), loading relevant Unity skills and plugin; report transfer blocker before requesting any new credential or service.

### 2026-12-15 — Claude Code (Developer) — IOS-03.2: web wake lock correction; GAME-06.4 closed

- **Commits.** `6aabddc` claim; `a398f82` IOS-03.2 code, tests and plan updates; then this release (handoff only). All published under TOOL-02.
- **Deployment pending at release.** `a398f82` deploys GitHub Pages: [run 49527178648](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49527178648) was still `in_progress` with no failed job, so Pages deployment and public smoke are **not yet verified** and IOS-03.2 stays open (row 2). Unsigned IPA #366 built successfully. Render still reported revision `e9ec4ab`; no `server/` file changed.
- **Completed.** The web lock is requested when a finger lifts, with bounded retries; Settings › Touch test shows its state and has **Copy log** ([behavior and limits](docs/plans/pending/foreground-screen-awake.md#ios-032-correction-implemented-2026-12-15)). No native, simulation or networking change.
- **Findings.** Verified in source: WebKit `main` refuses the lock without a recent user activation. Assumed: this is what failed on the iPhone (its iOS version was not checked). In Safari the screen may still sleep until the first tap after a fresh load.
- **GAME-06.4** closed without a new test: `tests/unit/vehicle-contact.test.ts` already covers a barrier hit during the ghost period (first tick).
- **Checks run.** `pnpm typecheck`, `pnpm test` (1792 passed, 19 skipped) and `pnpm build` on the final tree. `pnpm test:legacy` (30 fixtures match HEAD) ran before a later markup and label change to the Touch test screen. Browser: `race-settings` and `responsive` pass; `input-ownership` passes, its first test only on a warmed server (cold load timed out twice, [OI-12](docs/OPEN_ISSUES.md)). Chrome run of the built site with a simulated Safari refusal at four phone sizes: lock held, no overlap.
- **Unresolved, older than this change.** `tests/browser/prototype.spec.ts:67` (two-lap race, held thrust) times out at line 73, waiting for thrust to fire and recharge. It fails at the same line on `6aabddc` without this change. Cause not investigated; the Pages workflow does not run this spec. Proposed: the PM records it in OPEN_ISSUES and queues a Developer check.
- **Not run.** Local duel suites and the other browser specs; physical Safari (IOS-03.3, owner).
- **Next action.** Confirm the deployment: `Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace; gh run view 49527178648`. When `deploy` and `public-smoke` are green, the owner runs [IOS-03.3](docs/plans/pending/foreground-screen-awake.md#physical-procedure) on build `a398f82`, and `claude --agent pm` closes rows 2, 7 and 8.

### 2026-12-15 — Claude Code (PM) — Queue refresh after the GAME-06 release (Q124–Q127 A)

- **Commits.** `ac165c4` claim (on GitHub), then the planning commit and this release, published with the single allowed `git push origin main` (TOOL-02). Documentation only: the Pages and iOS workflows exclude these paths, so nothing deploys and Render is not touched.
- **Release not yet verified (checked 2026-12-15).** The Pages run for `e9ec4ab` was still `in_progress` (browser and private-duels jobs running), and `https://roadster-race-duels.onrender.com/health` still reported protocol 12, revision `cbe2714`. GAME-06 and GAME-06.1 therefore stay open (rows 7–8).
- **Queue (eight rows).** Added row 4 GAME-06.2 (owner: new IPA, local multiplayer and a two-client Private Duel; starts after rows 7–8 are verified). IOS-03.2 (row 2) goes to Claude Code (Q124 A). Added GAME-06.4 (one unit test that barriers stay solid during the 180-tick ghost, Developer) to the [GAME-06 plan](docs/plans/pending/starting-ghost-duration.md#tasks); it can ride with IOS-03.2. Rows renumbered; stale row references fixed. No other review is outstanding.
- **Owner decisions.** Q124 A, Q125 A, Q126 A (one Codex review of GAME-06 and GAME-06.1 after the release is verified; **not yet queued**, queue it then), Q127 A. Recorded in PROGRESS.
- **Issues.** [OI-12](docs/OPEN_ISSUES.md) (cold Vite load of 172–219 s on the Netcode PC) and [OI-13](docs/OPEN_ISSUES.md) (LAX 4-player paused at 13.7 s once, reason not captured).
- **Checks.** `pnpm typecheck` passed; `pnpm test` passed (1783 passed, 19 skipped, 152 files, including the tests that read these docs), run through `test-runner` on the edited tree. Not run: build, browser, duel and legacy suites (no code change).
- **Unresolved.** IOS-01.1 (remaining lifecycle checks), IOS-03.3 and the iPhone batch have no device result. Q119 optional handoff archive of the 2026-12-14 entries still not taken.
- **Next action.** Confirm the release: `Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace; gh run list --limit 3; curl.exe -s https://roadster-race-duels.onrender.com/health`. When the Pages run is green and `/health` says protocol 13, ask `claude --agent pm` to close rows 7–8 and queue the Codex review; then `claude --agent developer` takes [IOS-03.2](docs/plans/PROGRESS.md#next-queue).

### 2026-12-15 — ChatGPT / Codex (PM) — iPhone wake-lock results and corrective queue

- **Commits.** `c3f8089` claim, `6862a1a` plan/evidence, then this release. Documentation only; no new Pages, IPA or Render deployment intended.
- **Recorded.** [Physical evidence](docs/plans/pending/foreground-screen-awake.md#physical-evidence--2026-12-15-owner-report): IOS-01.1 foreground PASS reported on Capacitor IPA #364; remaining phase-specific/background/manual-lock/reactivation checks unconfirmed. IOS-03.1 FAIL in Safari and Home Screen web app on iPhone 16 Pro Max. Actual loaded web build and iOS settings unconfirmed; root cause unknown.
- **Approved.** Owner explicitly requested the correction. IOS-03.2 (Developer, high priority) adds focused web diagnostics and lifecycle/activation/retry corrections; IOS-03.3 (Owner) repeats the physical checks. Native implementation remains untouched. GAME-06/06.1 release verification precedes the next code push.
- **Checks.** Verified claim and plan commit file deltas on GitHub, task IDs and queue. No executable files changed; reused the prior GAME-06.1 check evidence for unchanged code (typecheck/build/unit 1783 passed, 19 skipped; see preceding entry). Local pnpm/browser checks not run: this runtime cannot resolve github.com to clone the repository. No new physical or deployment check. Latest GAME-06 Pages run 49497828956 was in progress when checked.
- **Unresolved.** IOS-03.2 implementation and deployment; IOS-03.3 and remaining IOS-01.1 device checks. No new owner decision needed for the approved scope.
- **Next action.** Confirm the already-pushed GAME-06 coordinated release, then Developer takes [IOS-03.2](docs/plans/PROGRESS.md#next-queue) (Codex CLI, GPT-6.2, high effort).

### 2026-12-15 — Claude Code (Netcode) — GAME-06.1: 3 s ghost start online, released with GAME-06

- **Commits.** `b6f8aa6` GAME-06.1, then this release, pushed together with the held GAME-06 commits (`36e0c77`, `4c83eed`, `36c8c94`, `7bc114f`). The owner approved one final push under the held turn. **This push deploys:** CI, then Render (the server bundle changed; live duels end), then Pages.
- **Done.** `DUEL_PROTOCOL` 13. Both prediction gates pass at their original limits (owner chose option B): checkpoints with every frame for 0.25 s after a contact, and a fallback display that follows the car far off its line. [Result](docs/plans/pending/starting-ghost-duration.md#game-061-result-2026-12-15-netcode), [numbers](docs/benchmarks/2026-12-15-game-06-1-contact-corrections.md).
- **Checks run.** `pnpm typecheck`, `pnpm build`, `pnpm duel:build`; `pnpm test` 1783 passed, 19 skipped. Duel suites `private`, `paddock`, `latency`, `rejoin`, `venues`: 21 passed. Browser with `WEBGL_BACKEND=d3d11`: `roadster-model` 3, `fleet-rebuild` 1 and `lax` 9 tests each have a passing run.
- **Findings.** (1) On this PC the first page load from a new Vite server took 172–219 s, over the 180 s test limit; with the server warmed first the specs pass. Cause unknown; leaving the large folders out of file watching did not help. (2) LAX 4-player failed once because the race was paused at 13.7 s, then passed three times in a row. The existing auto-pause (a frame over 0.5 s, or lost focus) fits; which one fired was not captured.
- **Not run.** `pnpm test:legacy` (intended result change), other duel specs (`cup`, `fleet`, `grand-prix`, `radio-*`, `responsive`, `screens`, `six-seats`) locally, phones, Render bandwidth and CPU.
- **Unresolved.** Deployment was not verified when this entry was written. iOS builds made before this push cannot join rooms.
- **Next action.** Confirm the Pages run, public smoke and `/health` protocol 13, then close [rows 5 and 6](docs/plans/PROGRESS.md#next-queue). The owner then installs the new IPA and runs GAME-06.2.

### 2026-12-15 — Claude Code (Developer) — Turn transferred to Netcode for GAME-06.1

- **Commits.** Local only: `36c8c94` is the last GAME-06 commit; this transfer is one more local commit. GitHub still shows the Developer claim `3f0dd7a`.
- **Done.** The owner asked to hand the turn to Netcode. A session cannot change its role, so the Developer session wrote the [GAME-06.1 plan](docs/plans/pending/starting-ghost-duration.md#game-061-proposed-plan-2026-12-15-developer-session-for-the-netcode-session) and moved the Turn row to Netcode. No code changed in this step.
- **Owner exception needed.** The working agreement says a claim counts only once GitHub shows it, but publishing the Netcode claim would push GAME-06 too (owner: hold). The Netcode session therefore works under the existing held turn, and the final push publishes GAME-06, GAME-06.1 and the release to `none` together. The owner has not yet confirmed this exception or the protocol 12 → 13 bump.
- **Unresolved.** The two failing prediction gates (owner decision on the evidence); the protocol bump versus a contact-version join field.
- **Next action.** Start the Netcode session and ask it to take GAME-06.1: `Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace; claude --agent netcode`.

### 2026-12-15 — Claude Code (Developer) — GAME-06: starting ghost 5 s → 3 s (local, not pushed)

- **Commits.** `3f0dd7a` claim (on GitHub, docs only, nothing deployed). `36e0c77` GAME-06 and `4c83eed` check results are **local only**: the owner chose to hold them until GAME-06.1 is ready, so Pages and Render ship one start rule. Turn **not released**: a release or a Netcode claim cannot be published without pushing this code (owner approved keeping the turn).
- **Done.** `CONTACT_RULES` is version 3, 3 s (180 ticks); every consumer reads it. Contact 2 saves are rejected; driver preferences, laps and Time Trial records survive; rules 22 and compiler 21 are unchanged. Unit tests, browser specs, fixtures (reference races 0.58 MB, net corpus, duel reference, reference save, protocol checkpoint re-cut at tick 1800), `AGENTS.md` and the current docs updated; `pnpm docs:rules` run. Details in the [GAME-06 result](docs/plans/pending/starting-ghost-duration.md#game-06-result-2026-12-15).
- **Findings (verified).** Two Netcode prediction gates fail with contacts at tick 180 (`own-car-parity`: 6 reversals vs at most 1; `own-predictor`: p95 0.057 m vs 0.05 m). Not loosened (Q16 A). Other GAME-06.1 items are listed in the plan.
- **Checks run.** `pnpm typecheck` and `pnpm build` pass. `pnpm test`: all pass except the two Netcode gates. Browser, one worker: 11 of 14 pass (`modes`, `multiplayer`, `roadster-model`, `fleet-rebuild`), including the 3 s ghost start and restart checks. **Unverified:** `roadster-model.spec.ts:57` and `:5` and `fleet-rebuild.spec.ts:4` timed out (page load / race clock, low memory; cause assumed, not shown); the LAX specs did not finish. **Not run:** `pnpm test:legacy` (intended result change), duel suites.
- **Unresolved.** The two failing gates; the three timed-out browser specs and the LAX specs need a run on a machine with free memory; no test covers barriers during the ghost period.
- **Next action.** `claude --agent netcode` takes [GAME-06.1](docs/plans/PROGRESS.md#next-queue) on top of the local commits, keeping the same turn (no push); push GAME-06 and GAME-06.1 together when its gate passes.


### 2026-12-15 — Claude Code (PM) — Q123 A recorded

- **Commits.** `7803c4d` claim, then this release. Documentation only; nothing deploys.
- **Done.** Q123 A recorded in PROGRESS (row 5 no longer needs it) and in the [GAME-06 plan](docs/plans/pending/starting-ghost-duration.md): Developer scope approved, no push until GAME-06.1 is ready.
- **Next action.** `claude --agent developer` takes [GAME-06](docs/plans/PROGRESS.md#next-queue) (row 5).

### 2026-12-15 — Claude Code (PM) — U0.12: `ref-u0` tagged; GAME-06 queued

- **Commits.** `cc43bbc` claim (on GitHub), then the planning commit and this release, published under TOOL-02. Documentation only: Pages and iOS workflows exclude these paths, so nothing deploys and Render is not touched.
- **Done.** The owner created annotated tag `ref-u0` (tag object `25dc1eb`) on `a5ec9a2`; `git ls-remote` shows the tag and the peeled commit `a5ec9a2be2f269af4251cef7d8d4961758a7574b`. Recorded in the [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline) and the [Unity plan decision log](docs/plans/pending/native-unity-migration.md). U0.12 closed.
- **Queue.** Six rows: three owner rows, U1.2, then [GAME-06](docs/plans/pending/starting-ghost-duration.md) (Developer, row 5) and GAME-06.1 (Netcode, row 6). Fixed the "U0.12 is row 6" wording.
- **Owner decision Q123 A (2026-12-15, recorded in the next commit).** GAME-06 says to confirm the scoped cross-role edit and the release plan first. Proposed: Developer may edit `src/core/vehicle-contact.ts`, the affected tests and fixtures, `AGENTS.md` (the binding duration), the current docs and `docs/CURRENT_RULES.md`; nothing is pushed until GAME-06.1 is ready, so Pages and Render ship one start rule.
- **Unresolved.** IOS-01.1, IOS-03.1 and the iPhone batch have no device result.
- **Checks.** `reference-manifest` and `reference-services` tests (24 passed) before the tag. Not run: full suites, browser, duel and legacy (documentation change only).
- **Next action.** Answer Q123, then `claude --agent developer` takes [GAME-06](docs/plans/PROGRESS.md#next-queue) (row 5).

### 2026-12-15 — Claude Code (PM) — Queue refresh after U0.11b.1 (Q120–Q122 A)

- **Commits.** `ced0191` claim (on GitHub), then the planning commit and this release, published under TOOL-02. Documentation only: the Pages and iOS workflows exclude these paths, so nothing deploys and Render is not touched.
- **Done.** Row 5 (U0.12) gate updated: both U0.11b responses are written, and the row is ready for the owner (Q121 A). Q120 A: the 2026-12-13 handoff entries (837 lines) moved to the [December archive](docs/handoff-archive/2026-12.md) with links rewritten, and the 2026-12-13 owner-decision paragraphs (Q47–Q114) moved to the [Decision log](docs/plans/PROGRESS.md#decision-log-owner-decisions-before-2026-12-14); the PROGRESS link to the DOC-02 entry now points to the archive. Q122 A: rows 1–3 stay. No new reviews since the U0.11b review.
- **Queue.** Five rows, unchanged order. [GAME-06](docs/plans/pending/starting-ghost-duration.md) is queued right after the `ref-u0` tag.
- **Unresolved.** IOS-01.1, IOS-03.1 and the iPhone batch have no device result. No new OI or Q beyond Q120–Q122.
- **Checks.** Link check on the handoff and archive (one pre-existing broken link in the archive, `server/duel-room.ts`, unchanged by the move). `pnpm typecheck`, `pnpm test` and `pnpm build` passed. Not run: browser, duel and legacy suites (no code change).
- **Next action.** [U0.12](docs/plans/PROGRESS.md#next-queue): the owner opens `claude --agent pm` and asks for the `ref-u0` tag PowerShell, approving the parity matrix and baseline there.

### 2026-12-15 — Claude Code (Netcode) — U0.11b.1: shared `cup-not-found` rule

- **Commits.** `c01e135` claim, `5564ece` contract, fixture, test and docs, then this release. Pushed with `git push origin main` (TOOL-02). This deploys GitHub Pages with unchanged game code (only docs, fixtures and a unit test changed). Render does not deploy, because `server/` did not change.
- **Done.** [U0.11b finding 1](docs/reviews/2026-12-15-codex-u0-11b.md#response-by-the-authors-of-the-reviewed-work) accepted:
  - [SERVICE_CONTRACTS](docs/unity/SERVICE_CONTRACTS.md#speed-cup-http-api-cup-protocol-1) lists 404 `cup-not-found` on join, draft, draft/clear, draft load, start, finish and watch.
  - A new "Cup lookup comes first" rule says the cup is checked before the token and the run, and that clients tell `run-not-found` apart by the `error` body.
  - Seven `*-unknown-cup` steps were added to `invalid-requests`. They send a real token, circuit and lines to `/cup/NOPE7/…`. The responses were written by hand: 125 lines added, nothing re-recorded.
  - A new route-coverage test checks all eight cup-id routes.
  - The services manifest hash was regenerated (still 7 files).
  - Owner-approved this session: edits outside the Netcode role to `tests/unit` (Developer), the PM plan files (row closure only) and the review response.
- **Queue.** Row 5 was removed. U0.12 is now row 5, and both U0.11b responses are written.
- **Checks** (via `test-runner` on the edited tree): targeted `reference-services` + `reference-manifest` (24 passed), `pnpm typecheck`, `pnpm test` (1,776 passed, 19 skipped) and `pnpm build` all passed. After the plan and review doc edits, the four tests that read those docs passed again. `git diff server/ src/` is empty.
- **Not run.** Duel suites, `pnpm duel:build` and `pnpm test:legacy`: no server, online, duel or simulation change. I also ran no negative control on the new coverage test.
- **Unresolved.** IOS-01.1 and IOS-03.1 still have no device result. No new OI or owner Q.
- **Next action.** [U0.12](docs/plans/PROGRESS.md#next-queue) (row 5): the owner approves the parity matrix and the baseline and tags `ref-u0`. The PM provides the PowerShell (`claude --agent pm`).

### 2026-12-15 — Claude Code (PM) — Queue refresh after U0.11b; finding 2 answered (Q115–Q119)

- **Commits.** `6e8d45d` claim (on GitHub), then the planning commit and this release, both pushed with `git push origin main` (TOOL-02). Documentation only: the Pages and iOS workflows exclude these paths, so nothing deploys and Render is not touched.
- **Closed.** U0.10.1 (F1 and F2 accepted at `3e03a2d`) and U0.11b (verdict: changes requested). Next queue is six rows: four owner rows, U0.11b.1 (row 5) and U0.12 (row 6).
- **U0.11b finding 2 answered (PM, Q116 A).** The [baseline](docs/benchmarks/2026-12-14-u0-10-baseline.md) column is "Exported probe time" with each reading tagged periodic or end probe, and a "Probe clocks" note identifies Newport Medium as the one end probe (619,807 ms on the sampler clock). No export or acceptance changed. Review response 2 is written; index lines for U0.10.1 and U0.11b added to the reviews README (Q118 A).
- **Owner answers.** Q115 A Claude Code takes U0.11b.1; Q117 A no Reviewer re-check; Q119 (archive handoff entries and move the 2026-12-13 decisions) had no recommended option and was **not taken** (still optional housekeeping, no ID reserved).
- **Unresolved.** U0.11b finding 1 (Netcode response). IOS-01.1 and IOS-03.1 owner device checks have no recorded result. No new OI ids.
- **Checks.** `pnpm typecheck`, `pnpm test` (1,775 passed, 19 skipped) and `pnpm build` passed, run through `test-runner` on the edited tree. Not run: browser, duel and legacy suites (no code change).
- **Next action.** Developer-side seat is Netcode: `claude --agent netcode` takes [U0.11b.1](docs/plans/PROGRESS.md#next-queue) (row 5). The owner runs the IOS device checks (rows 1–2) alongside.

### 2026-12-15 — Codex (Reviewer) — U0.11b

- Claim `066c897`, [review](docs/reviews/2026-12-15-codex-u0-11b.md) `17be089`, then this release. Documentation only. Main triggers Pages with unchanged game code, no Render change.
- Two P2 responses pending before U0.12. Netcode F1 covers six missing-cup responses. PM F2 distinguishes the Newport Medium race-end probe from three periodic readings. All 47 races reconcile. U0.10.1 F1/F2 accepted at `3e03a2d`. Q99/Q113 stand, no new OI or owner question.
- Passed pnpm typecheck, test (1,775 passed, 19 skipped), build, 37 targeted tests and diff checks. Negative controls caught six service mutations and four old-runtime regressions. See review for scope and retries. No browser, duel, legacy, app, Unity, hardware or live service reruns.
- Searched advertised skills, plugins, connectors and MCP. No matching specialist skill needed or read for this TypeScript and JSON review. Used Git, GitHub connector handoff reads, gh, Node, PowerShell and Vitest. Sandbox blocked FETCH_HEAD and returned 401 for the artifact. Approved Git and gh retries verified main and IPA size. No delegates or deploy tools.
- **Next action** — U0.11b PM response to [F2](docs/reviews/2026-12-15-codex-u0-11b.md#findings) and queue the outstanding Netcode response in PROGRESS.md (Codex CLI, GPT-6.2 Sol, High).
