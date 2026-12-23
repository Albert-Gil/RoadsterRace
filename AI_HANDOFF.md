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

### 2026-12-23 — Claude Code (Unity) — U2.1-G.3: the iPhone gate met every limit; the owner's acceptance (Q227) is open

- **Commits.** Claim `5bc994c` on `98bf0f6`; `2c8615b` result and records; then this release (`[skip ci]`).
- **Result.** `ALL LIMITS MET` on four valid iPhone recordings of `unity-0.1.0-95cb5762`; none has to be repeated. [Record](docs/benchmarks/2026-12-23-u2-1-g-gate.md): 781.5 s, 59.994 fps, p95 and p99 16.668 ms, 304.5 MiB sustained, thermal nominal, launches of 2,447, 2,477 and 2,494 ms, 22 of 22 races equal to their recordings.
- **Not decided.** The gate is not accepted and U3 stays blocked until the owner answers [Q227](docs/benchmarks/2026-12-23-u2-1-g-gate.md#owner-decision-q227).
- **Also met.** U2.0.2.3: first stable frame 2,946.7, 2,976.5 and 2,993.0 ms (no limit). The phone confirmed the build ID.
- **Limits.** The app compares hashes at the start, once a second and at the end of each race, so not every tick is proven. The phone preparation is taken on trust.
- **Seen outside the gate run.** Each launch had one stall of 117 to 283 ms in the replay scenes. In the three cold launches it began about 0.1 s after the first touch; probably the first opening of Stats, not proven. [Points to watch](docs/benchmarks/2026-12-23-u2-1-g-gate.md#points-to-watch-from-2026-12-22)
- **Raw exports.** Not committed. The originals are in the owner's `Desktop\RoadsterRace Benchmarks`, copies in the ignored `unity/Builds/u21g-gate`. Keep both, and the IPA folder in `unity/Builds/u202-hosted`, until Q227 is answered.
- **CI.** The open run of the last entry passed: [51243368018](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51243368018) on `dbf8a7c`, x64 and arm64. Nothing else is outstanding.
- **Deployment.** None: only `docs/` and this file changed.
- **Checks run.** `pnpm test` 1,926 passed, 19 skipped, 0 failed, `pnpm typecheck`, `pnpm build`, the 42 tests of the PC tools, links, `git diff --check`.
- **Not run.** Browser, duel and `test:legacy` suites, `dotnet test` on this PC, Unity EditMode and PlayMode: no code, app or fixture changed.
- **For the PM.** Remove rows 1 to 3 and queue NET-03.1.5; after acceptance also the U3 rows. `unity/README.md` still says that no iPhone has run this build: it was left alone because a change there deploys Pages and builds the iOS test app. The milestone status in `native-unity-migration.md` is also older than this result.
- **Unresolved.** Q227; F3, F4, F7, F6 and the heavy-room part of F8 until NET-03.1.5; OI-8, OI-12 to OI-16, OI-18.
- **Next action.** The owner answers [Q227](docs/benchmarks/2026-12-23-u2-1-g-gate.md#owner-decision-q227). If accepted: `claude --agent pm` records it and refreshes the queue, then Netcode takes [row 5](docs/plans/PROGRESS.md#next-queue). While it is open, Netcode can take [NET-03.1.5](docs/plans/pending/net-03-1-prototype-server.md#tasks).

### 2026-12-23 — Claude Code (Netcode) — NET-03.1.3 and NET-03.1.4 done: prototype race server and bots, 100 real-time races without a mismatch

- **Commits.** Claim `d1ffe31` on `56c3b07`; `45b863f` server, `b548e8c` and `1ac8ede` bots, `cb0292d` review fixes, `a1095b3` records, `dbf8a7c` test fix; then this release (`[skip ci]`).
- **Completed.** The [server and the bots](dotnet/README.md#race-server-and-bots-net-0313-net-0314). Both gates are met: 100 Newport races in real time with 2 to 6 seats, 40 of them with a reconnect, all finished with 0 mismatches. [Evidence](docs/plans/pending/net-03-1-prototype-server.md#net-0313-and-net-0314-evidence-2026-12-23)
- **Contract.** New [section 5.3](docs/NET_PROTOCOL_V1.md#53-connections-and-limits) (connections and limits), and what a `pong` between two ticks means. No message field and no version changed. No package was added.
- **CI.** The [first run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51240892595) on `a1095b3` failed on arm64: one new test took a lost connection for a press that was still on its way. The fault was in the test, not in the server; it was reproduced and fixed. The [run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51243368018) on `dbf8a7c` passed on Linux x64 and arm64.
- **Deployment.** None: the pushes changed only `docs/` and `dotnet/`, so neither Pages, the iOS test app nor Render ran. `Core/**` and the gate build did not change.
- **Checks run.** On this PC and on both Linux machines: 176 room, server and bot tests, 89 Core tests, all 80 corpus races with 0 divergences, and the corpus negative control. On this PC also locked restore, a build without warnings, both test projects twice on two processor cores, links, `git diff --check`.
- **The 100 races** ran on `cb0292d`, on this PC only. Since then the server gained only a counter that the tests read. The raw report is local, in the ignored folder `artifacts/net-03-1-4/`.
- **Not run.** `pnpm` checks (Q208 A: no web code changed), duel and other browser suites, Unity EditMode and PlayMode, any device check. Render and real networks are not measured. No independent review yet; that is NET-03.1.6.
- **For NET-03.1.5.** `/stats` has most of the figures; bytes per player and per window are still missing. Both test projects still write `core.trx`, so the uploaded report holds only one of them; .5 may change `dotnet-core.yml`.
- **For NET-03.2.** The server listens on this PC only, so an iPhone cannot reach it yet. A client library must not send an `Origin` header.
- **For the PM.** Remove row 2 and queue NET-03.1.5. Still open: the 1,500-byte checkpoint target, the outdated NET-03.1 row in `native-unity-migration.md`, and for NET-04.1 whether a player who leaves during the race keeps a result.
- **iPhone gate.** No exports for `unity-0.1.0-95cb5762` were on the owner's Desktop or in Downloads.
- **Unresolved.** F6 and the heavy-room part of F8 until NET-03.1.5; F3, F4, F7; U2.1-G, U2.0.2.3; OI-8, OI-12 to OI-16, OI-18.
- **Next action.** Netcode takes [NET-03.1.5](docs/plans/pending/net-03-1-prototype-server.md#tasks): `claude --agent netcode` (Opus, High). If the owner's iPhone exports have arrived, [row 4](docs/plans/PROGRESS.md#next-queue) goes first.

### 2026-12-23 — Claude Code (Netcode) — NET-03.1.2 done: the race room runs in virtual time and matches every recording

- **Commits.** Claim `48480cb` on `316d874`; `b49debe` room, tests and contract, `c8ee378` records; then this release (`[skip ci]`).
- **Completed.** [`dotnet/RoadsterRace.Room`](dotnet/README.md#race-room-net-0312) holds the room rules of protocol version 2, without sockets, JSON or a clock. All 26 server traces match message by message. All 46 `corpus-u2` races, sent as `line` and `press` messages, keep every hash. All four failing controls are caught. [Evidence](docs/plans/pending/net-03-1-prototype-server.md#net-0312-evidence-2026-12-23)
- **Owner decision.** Q226 A: when a player leaves before the start, the race goes on without that player; seat numbers close up only at the start, and a second `welcome` tells each player the number. [Decision log](docs/plans/PROGRESS.md#decision-log-owner-decisions-from-2026-12-14)
- **Contract.** [Section 5.2](docs/NET_PROTOCOL_V1.md#52-before-the-start) and short additions elsewhere state what the text left open. No message field and no version changed. The Unity client (NET-03.2) must follow two new points: always use the seat of the newest `welcome`, and send the line again after a rejoin before the start.
- **CI.** The two runs the last entry left open passed: [.NET](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51219539375) and [Pages](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51219539254). This turn's [.NET run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51229059000) on `c8ee378` passed on Linux x64 and arm64.
- **Deployment.** None: the push changed only `docs/` and `dotnet/`, so neither Pages, the iOS test app nor Render ran. `Core/**` and the gate build did not change.
- **Checks run.** On this PC and on both Linux machines: 122 room tests, 89 Core tests, all 80 corpus races with 0 divergences, and the corpus negative control. On this PC also locked restore, a build without warnings, links, `git diff --check`.
- **Not run.** `pnpm` checks (Q208 A: no web code changed), duel and other browser suites, Unity EditMode and PlayMode, any device check. No independent review yet; that is NET-03.1.6.
- **For NET-03.1.3.** The [evidence](docs/plans/pending/net-03-1-prototype-server.md#net-0312-evidence-2026-12-23) lists what the host must do itself: drop a room everyone has disconnected from, contain a room that throws, and answer pings at once.
- **For the PM.** Remove row 2 and queue NET-03.1.3 with NET-03.1.4. Still open from NET-03.1.1: whether to restate the 1,500-byte checkpoint target, which this turn did not change, and the outdated NET-03.1 row in `native-unity-migration.md`. In `dotnet-core.yml` both test projects write `core.trx`, so the uploaded report holds only the Core results (the log says so). The totals in the log and the pass or fail result are not affected. That file is outside this task's scope; NET-03.1.5 may change it.
- **iPhone gate.** No exports for `unity-0.1.0-95cb5762` were on the owner's Desktop or in Downloads.
- **Unresolved.** F6 until NET-03.1.5; F3, F4, F7, F8; U2.1-G, U2.0.2.3; OI-8, OI-12 to OI-16, OI-18.
- **Next action.** Netcode takes [NET-03.1.3 with NET-03.1.4](docs/plans/pending/net-03-1-prototype-server.md#tasks) in one turn: `claude --agent netcode` (Opus, High). If the owner's iPhone exports have arrived, [row 4](docs/plans/PROGRESS.md#next-queue) goes first.

### 2026-12-23 — Claude Code (Netcode) — NET-03.1.1 done: sizes measured, protocol version 2, server traces recorded

- **Commits.** Claim `d4855ba` on `58aecf9`; `d22f4d0` server traces, examples and tools, `fd57876` sizes, `5ecf19a` contract and records, `2ffddd3` seat rule and corrections; then this release (`[skip ci]`).
- **Completed.** [Evidence](docs/plans/pending/net-03-1-prototype-server.md#net-0311-evidence-2026-12-23). The [contract](docs/NET_PROTOCOL_V1.md) now describes version 2, with [examples and 26 recorded server traces](fixtures/net/server/README.md). The game, `server/`, `src/` and C# `Core` did not change.
- **Owner decisions.** Q224 A: drawn lines travel as plain float64 numbers in base64 text. Q225 A: one `Core.Tests` file and a few `dotnet/README.md` lines. [Decision log](docs/plans/PROGRESS.md#decision-log-owner-decisions-from-2026-12-14)
- **Main finding.** The 1,500-byte checkpoint target of NET-02.4 does not hold in six-car, six-lap races: 157 of 518 scheduled checkpoints are larger, at most 1,714 bytes ([sizes](docs/benchmarks/2026-12-23-net-03-1-1-sizes.md)). By calculation, traffic stays near 0.9 KB/s of the 2 KB/s limit. The largest race start is 210,281 bytes, down from 302,013.
- **Plan corrected.** The rule for comparing messages could not have been met as written. The exceptions are now listed, and NET-03.1.2 must test the first `welcome` and `start`, and `finish`, itself.
- **Deployment.** The push rebuilds GitHub Pages and the iOS test app with an unchanged game. No Render deployment is expected. **Released at the owner's request before two runs finished:** [.NET x64 and arm64](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51219539375) and [Pages](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51219539254), both on `2ffddd3`. The next agent checks both first: the .NET run is the first Linux run of `ProtocolExampleTests`. The iOS test app run succeeded, and so did both Pages runs the previous entry left open.
- **Checks run.** `pnpm typecheck`, `pnpm build`, `pnpm test` 1,926 passed and 19 skipped, `pnpm test:legacy` 30 of 30, .NET tests 89 of 89, all 80 corpus races on this PC, recorder byte-identical twice, links. After the last documentation commit, only the version 2 and manifest tests ran again (93 passed).
- **Not run.** Duel browser suite and `pnpm duel:build` (no room server or client code changed), other browser suites, Unity EditMode and PlayMode, any device check. The 46-race check of the new line form ran in TypeScript only; C# does it in NET-03.1.2.
- **For the PM.** Remove row 2 and queue NET-03.1.2. Decide whether to restate the 1,500-byte target; `CheckpointTests` applies it to the recorded races, which are nearly all one lap. The NET-03.1 row in `native-unity-migration.md` is outdated.
- **Owner's PC.** `npx` fails because a file is missing from the installed npm (`node_modules/glob/dist/commonjs/index.min.js`), possibly from the duplicate cleaner. `pnpm` works, and nothing was repaired.
- **Unresolved.** How a room closes a seat gap when a player leaves before the start (NET-03.1.2). F6 until NET-03.1.5; F3, F4, F7, F8; U2.1-G, U2.0.2.3; OI-8, OI-12 to OI-16, OI-18.
- **Next action.** Netcode takes [NET-03.1.2](docs/plans/pending/net-03-1-prototype-server.md#tasks): `claude --agent netcode` (Opus, High). If the owner's iPhone exports have arrived, [row 4](docs/plans/PROGRESS.md#next-queue) goes first.

### 2026-12-23 — Claude Code (Unity) — Queue row 1 done: PC checkers fixed, gate build named, Q223 A

- **Commits.** Claim `fd0bea1` on `3e91746`; `bdad9a6` AUD-01.1.1.2 (F1, F2), `38b5833` AUD-01.1.3 (F5), `7aea31b` U2.1-G.2, `f116b9d` records, `ef0d8e4` clock rule; then this release (`[skip ci]`).
- **Completed.** F1, F2 and F5 are closed and [answered in the report](docs/reviews/2026-12-22-codex-audit-01-1.md#response-by-the-authors-of-the-reviewed-work). The gate build is the `335eb28` IPA, `unity-0.1.0-95cb5762`. [Evidence](docs/plans/pending/unity-u2-evidence.md#queue-row-1-verification-2026-12-23). PC tools and written steps only; the app did not change.
- **Owner decision.** Q223 A: a cold launch during which iOS adjusted the clock is repeated only if that could change whether it meets 3,000 ms. [Decision log](docs/plans/PROGRESS.md#decision-log-owner-decisions-from-2026-12-14)
- **Launch steps.** The previous entry's warning is lifted: the `unity/README.md` launch and gate steps are current.
- **Deployment.** Both pushes redeploy GitHub Pages with an unchanged game; no Render deployment. **Released at the owner's request before the Pages runs finished:** [51206849199](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51206849199) (`f116b9d`) and [51209492434](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51209492434) (`ef0d8e4`). The next agent checks both first.
- **Checks run.** Tool tests 42 of 42, `pnpm typecheck`, `pnpm build`, `test_hybrid.py` 49 of 49, committed Editor corpus export `0 DIVERGENCES`, links, `git diff --check`. `pnpm test` 1,815 passed, 19 skipped, before `ef0d8e4`, which changes no file those tests read.
- **Not run.** Browser, duel and `test:legacy` suites, `dotnet test`, Unity EditMode and PlayMode locally; **no device check**. No Codex re-check (Q215 A).
- **Owner's PC.** A duplicate-file cleaner removed project and program files during this turn. The owner restored them and the second restore run was clean. If a tool misbehaves, suspect a missing file first. The gate IPA is backed up on the owner's Desktop (SHA-256 matches); GitHub's copy expires 2026-12-23 18:13 UTC.
- **Unresolved.** U2.1-G and U2.0.2.3 (owner's iPhone run, row 3); F3, F4, F6, F7, F8; OI-8, OI-12 to OI-16, OI-18.
- **Next action.** Netcode takes [row 2](docs/plans/PROGRESS.md#next-queue), NET-03.1.1: `claude --agent netcode` (Opus, High). The owner can do the [iPhone gate run](unity/README.md#u21-g-gate-run) at the same time; when the exports arrive, row 4 goes first.

### 2026-12-23 — Claude Code (PM) — Q221, Q222 answered A; cold-launch rule and row 1 scope settled

- **Commits.** Claim `8372c51` on `686fadd`, records `7bf2200`, then this release. `[skip ci]`, documentation only, **no Pages or Render deployment**.
- **Owner decisions.** Q221 A: a cold launch with a valid launch time stands when only its first stable frame cannot be measured; it is repeated if the setup was wrong from the start. Q222 A: OI-12.1, then OI-14.2, in one Developer turn. [Decision log](docs/plans/PROGRESS.md#decision-log-owner-decisions-from-2026-12-14)
- **Queue.** Seven rows; rows 1 to 6 keep their order. Row 1 also covers the U2.0.2 launch steps, which files are checked after a repeat, and the full exported build ID `unity-0.1.0-95cb5762` ([scope](docs/plans/pending/unity-u2-delivery.md#checker-fixes-from-the-audit-aud-01112-and-aud-0113)).
- **Records corrected.** OI-13 is deferred until it happens again, because `fffc2c1` already logs the pause reason. The [migration plan](docs/plans/pending/native-unity-migration.md) shows the finished NET-02 rows. Four older entries are in the December archive.
- **Verified.** The local gate IPA matches its recorded SHA-256 and its evidence says PASS. GitHub's copy expires 2026-12-23 18:13 UTC; the owner has the commands for an optional backup. The build ID comes from the code and the project version, not from a phone export.
- **Outdated until row 1 is done.** `unity/README.md` still says to repeat a launch that is `unavailable`. Do not use its launch steps before then.
- **Checks.** All links and anchors in the changed files, `git diff --check`, archived text compared with the original. Not run: every code suite (documentation only).
- **Unresolved.** F1 to F8 stay open until their tasks have evidence. U2.1-G, U2.0.2.3; OI-8, OI-12 to OI-16, OI-18.
- **Next action.** Unity takes [row 1](docs/plans/PROGRESS.md#next-queue), AUD-01.1.1.2 with AUD-01.1.3 and U2.1-G.2: `claude --agent unity` (Opus, High).
