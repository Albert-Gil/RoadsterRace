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

### 2026-12-22 — Claude Code (Developer) — OI-14.1: held-thrust test timeout diagnosed, no gameplay defect found

- **Commits.** Claim `9c8fc08` on `581c548`, then these records and the release in one commit. `[skip ci]`, documentation only, **no Pages or Render deployment**. No change to `src/**`, tests or timeouts.
- **Verified: OI-14.** The race pauses itself (`render-delay`) when a software-rendered frame takes over 0.5 s, so the test waits for a stopped clock. The test never adopted the later `simRate=1` test clock.

  | Run | Result |
  | --- | --- |
  | Unmodified test, software rendering (default) | Failed 2/2 at line 73; screenshot shows PAUSED at 00:00.30 |
  | Unmodified test, `WEBGL_BACKEND=d3d11` | Passed 2/2, 44.8 s each |
  | Probe, software | One thrust at 0.15 s, 900 ms frame, paused at 0.30 s |
  | Probe, software with only `?simRate=1` | One thrust, recharged, second press fired, both laps finished (38.50 s) |
  | Probe, GPU | Same, 38 s race (37.86 s), about 100 frames per second |
  | Probe, GPU with repeated key-down events, headless and visible window | One thrust only, still one 3 s after recharge |

- **Verified: OI-12.** Vite's file watcher causes the slow page loads (`load` 799 s stock, 1.4 s without it, 28.9 s ignoring `unity/` and `artifacts/`). Figures: [OI-12](docs/OPEN_ISSUES.md).
- **Assumed.** The 2026-12-15 failure had the same cause; it recorded no pause reason.
- **Verified: interactive check in the owner's Chrome** (local server, normal focused window, practice line, Newport Island). A simulated 9 s Space hold fired once at 0.53 s and did not fire again after recharge at 5.52 s. Real Space taps fired at 10.30 s and 17.35 s; the tap at 11.32 s, during recharge, did nothing.
- **Limitation.** The browser tool cannot hold a key down, so the hold used page key events. A physically held key is the optional owner check OI-14.1.1. The race may have saved a best lap for `127.0.0.1:5173` in that Chrome profile.
- **Reproduce OI-14** (the scratch config turns off file watching; the last command clears the variable):

  ```powershell
  Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
  $cfg = "$env:TEMP\vite-nowatch.config.mjs"
  "export default { root: '$($PWD.Path -replace '\\','/')', define: { __BUILD_ID__: JSON.stringify('local') }, server: { watch: null } };" | Set-Content $cfg
  $vite = Start-Process node -ArgumentList "node_modules/vite/bin/vite.js --config `"$cfg`" --host 127.0.0.1 --port 5173 --strictPort" -PassThru
  Start-Sleep 5
  node node_modules/@playwright/test/cli.js test tests/browser/prototype.spec.ts:67   # fails at line 73
  $env:WEBGL_BACKEND = 'd3d11'
  node node_modules/@playwright/test/cli.js test tests/browser/prototype.spec.ts:67   # passes
  Stop-Process -Id $vite.Id; Remove-Item Env:WEBGL_BACKEND
  ```

- **OI-14.1.1 owner steps (optional).**

  ```powershell
  Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
  (Invoke-WebRequest https://albert-gil.github.io/RoadsterRace/ -UseBasicParsing).StatusCode   # 200
  Start-Process https://albert-gil.github.io/RoadsterRace/
  ```

  Choose Time Trial, draw a lap on the road and start the race. Hold Space for 10 seconds, release, then press it again. Expected: one burst, Thrust ready after about 5 s, no second burst while held, and a new burst on the new press. Keep the game window in front, because losing focus pauses the race. If PAUSED appears or the car crashes (recovery refills Thrust early), repeat the check; neither is a thrust fault.
- **Working tree, not from this turn's commands.** `fixtures/net/query-vectors/lax.json` disappeared from the local folder at 22:08:37, during a page-load timing; what removed it is unknown. It is intact on `main`. I did not restore or commit it. `pnpm test` will probably fail locally until it is restored:

  ```powershell
  Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
  git restore fixtures/net/query-vectors/lax.json
  git status --short   # prints nothing when restored
  ```

- **Checks.** The runs above, links in the changed files, `git diff --check`. Not run: typecheck, unit tests, build, legacy and duel suites (documentation only).
- **Unresolved.** OI-14.1.1 (optional); OI-14.2 and OI-12.1 (proposed, need owner approval); U2.1-G, AUD-01.1 (not before 2026-12-27), U2.0.2.3, OI-8, OI-13, OI-15, OI-16. No independent review of this turn.
- **Next action.** Owner decides on [OI-14.2 and OI-12.1](docs/OPEN_ISSUES.md).

### 2026-12-22 — Claude Code (PM) — NET-03.1 plan approved (Q208–Q211 A)

- **Commits.** Claim `696df3a` on `7607c23`, then these records and the release in one commit. `[skip ci]`, documentation only, **no Pages or Render deployment**.
- **Owner decisions.** "Recommended for all": Q208–Q211 A. [Decision log](docs/plans/PROGRESS.md#decision-log-owner-decisions-from-2026-12-14)
- **Completed.** The [NET-03.1 plan](docs/plans/pending/net-03-1-prototype-server.md) is approved. ADR-0011 and the migration plan now measure the .NET server first; Photon (NET-03.3) is built only if it is needed.
- **Queue.** NET-03.1.1 (Netcode) is row 5, after the audit answers and the named gate build. OI-14.1 stays row 1.
- **Checks.** Links and anchors in the changed files, `git diff --check`. Not run: every code suite (documentation only).
- **Unresolved.** U2.1-G, AUD-01.1 (not before 2026-12-27), U2.0.2.3, OI-8, OI-12 to OI-16. The NET-03.1 plan has had no independent review; the audit covers it.
- **Next action.** Developer takes [OI-14.1](docs/plans/PROGRESS.md#next-queue): `claude --agent developer`.

### 2026-12-22 — Claude Code (PM) — NET-03.1 plan filed for approval (NET-03.0); Q205–Q207 A

- **Commits.** Claim `0963b21` on `5854141`, then the plan, these records and the release in one commit. `[skip ci]`, documentation only, **no Pages or Render deployment**.
- **Owner decisions.** "Recommended for all": Q205–Q207 A. [Decision log](docs/plans/PROGRESS.md#decision-log-owner-decisions-from-2026-12-14)
- **Completed.** [NET-03.1 plan](docs/plans/pending/net-03-1-prototype-server.md), **proposed, not approved**: prototype .NET race server in six tasks, four work turns and one review. No iPhone session or hosted build.
- **Findings (verified by temporary scripts, not committed; NET-03.1.1 repeats them).**
  - All 46 `corpus` races replayed in TypeScript match every hash when lines carry only `[x, z, ms]`. The C# compiler was not tested this way.
  - JSON checkpoints put six seats at 2,178 B/s on average, over the 2 KB/s limit of Q-NET-7. The plan sends the compact form as protocol version 2.
- **Findings (read in the code).** A search found no writable static state in `Core`, so several rooms should be able to share a process. The protocol sets no race time limit; the plan uses a test default, and NET-04.1 needs a product decision.
- **Records.** Queue: OI-14.1 (Developer) is row 1, the owner's answers are row 2, the audit is row 3 with both plans added to its scope. The status line of `NET_PROTOCOL_V1.md` and the GAME-06.2 row are corrected.
- **Checks.** Links and anchors in the changed files, `git diff --check`. Not run: every code suite (documentation only).
- **Unresolved.** Q208–Q211. U2.1-G, AUD-01.1 (not before 2026-12-27), U2.0.2.3, OI-8, OI-12 to OI-16. No independent review of this plan; it is in the audit scope.
- **Next action.** Developer takes [OI-14.1](docs/plans/PROGRESS.md#next-queue) (`claude --agent developer`). The owner can answer [Q208–Q211](docs/plans/pending/net-03-1-prototype-server.md#owner-decisions) at any time; "recommended" accepts A for all.

### 2026-12-22 — Claude Code (PM) — U3 plan approved (Q199–Q204 A)

- **Commits.** Claim `3702195` on `d38970a`, then these records and the release in one commit. `[skip ci]`, documentation only, **no Pages or Render deployment**.
- **Owner decisions.** "Recommended for all": Q199–Q204 A. [Decision log](docs/plans/PROGRESS.md#decision-log-owner-decisions-from-2026-12-14)
- **Completed.** The [U3 plan](docs/plans/pending/unity-u3-delivery.md) is approved. U3 folder ownership and the lighter checks are in the role files and [tool routing](docs/ai/tool-routing.md).
  Keyboard and pointer support (PAR-064 and part of PAR-065) moved to U5 in the parity matrix.
- **Still blocked.** U3 code waits for the owner to accept U2.1-G. The PM then queues U3.1.1 to U3.1.6.
- **Queue.** Row 1 is now NET-03.0, the NET-03.1 plan draft allowed by Q198 A. Rows 2 to 6 are unchanged.
- **Not edited.** `AGENTS.md` still asks every agent for the `pnpm` checks; Q200 A is the owner's exception for Unity-only U3 turns.
- **Checks.** 73 U3 matrix rows each have one closing task, dependencies have no loops, `git diff --check`, links and anchors in the changed files. Not run: every code suite (documentation only).
- **Unresolved.** U2.1-G, AUD-01.1 (not before 2026-12-27), U2.0.2.3, OI-8, OI-12 to OI-16. No independent review of the U3 plan.
- **Next action.** PM takes [NET-03.0](docs/plans/PROGRESS.md#next-queue) (`claude --agent pm`), or wait for the audit on 2026-12-27.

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
