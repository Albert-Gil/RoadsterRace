# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-22 | Queue refresh after the U2 port (Q187–Q192 A), handoff archive | `docs/plans/**`, `docs/OPEN_ISSUES.md`, `docs/handoff-archive/2026-12.md`, `AI_HANDOFF.md` |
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
