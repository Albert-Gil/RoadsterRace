# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-15 | Queue refresh after U0.11b.1 (Q120–Q122 A); U0.12 row, handoff archive | `AI_HANDOFF.md`, `docs/plans/PROGRESS.md`, `docs/handoff-archive/2026-12.md` |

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

### 2026-12-14 - Claude Code (Developer) - U0.10.1 F1 and F2: benchmark clock and stale reads fixed

- **Commits.** `32e494c` claim, `3e03a2d` fix, tests, baseline note and review response, then this release (documentation only). All pushed together with `git push origin main`: this deploys GitHub Pages (web bundle changes only by the benchmark module, which is inactive outside the iOS app, and a read-only sampler accessor); a fresh unsigned IPA workflow also runs. No Render deployment.
- **F1 fixed.** Readings are stamped and scheduled on the race sampler's accumulated racing time (`RaceSampler.racingElapsedMs`, `GameScene.raceSampleRacingMs()`, passed from `main.ts`). The wall-clock `RacingClock` is gone; a one-second check reads when `nextProbeDue` says (15 s of racing time, or exactly 600 s). Loading, covered, hidden and paused time no longer count.
- **F2 fixed.** Native reads are bound to the record that started them; a snapshot resolving after Clear is dropped, `raceEnded` checks the record, and `clear()` drops the pending race-start reading and saves at once.
- **Regression tests.** Six new cases in `tests/unit/benchmark.test.ts`, including a race-end snapshot resolving after Clear. Four fail on the old runtime, and all 14 pass on the fix.
- **Historical versus corrected.** The four accepted build 357 captures are kept as recorded and are not repeated (Q113 A); the limitation is in the [baseline capture notes](docs/benchmarks/2026-12-14-u0-10-baseline.md). Exports from the next build use the corrected clock. The cause of Newport Medium's 19.807 s delay is still unverified.
- **Permissions.** One-off owner approval this session to add the read-only accessor in the Graphics-owned `src/presentation/race-sampler.ts` and `scene.ts`, and a note in the PM-owned baseline doc. No other files outside the Developer role.
- **Checks.** `pnpm typecheck`, `pnpm test` (1,775 passed, 19 skipped), `pnpm build`, `pnpm build:app` and `pnpm test:legacy` (30 of 30 fixtures match HEAD) passed before the push; run through `test-runner`, except `build:app` run directly. Not run locally: browser and duel suites (no UI, rule or protocol change; CI runs them), Swift compile (no native change), a fresh iPhone capture.
- **Tools.** No skills or plugins needed. `test-runner` twice; `explore` not used.
- **Unresolved.** No new OI or owner Q ids. [Response](docs/reviews/2026-12-14-codex-u0-10-cup-08.md#response-by-the-authors-of-the-reviewed-work) awaits the Reviewer's acceptance; Next-queue row 5 (U0.10.1) can close with it.
- **Next action.** Reviewer takes U0.11b (row 6): concisely re-check F1 and F2 in `3e03a2d` while reconciling the four exports with the baseline note (`ChatGPT / Codex`, Reviewer role).

### 2026-12-14 — ChatGPT / Codex (Reviewer) — U0.10.1 benchmark export and CUP-08

- **Commits.** `24efcb9` claim, then this review and release. Reviewed `844e4c8`, `ebccef8` and `3b74855`. The documentation-only push is excluded from GitHub Pages and Capacitor iOS builds. No Render deployment.
- **Verdict.** [U0.10.1 review](docs/reviews/2026-12-14-codex-u0-10-cup-08.md) requests two P2 benchmark corrections. F1 reproduces an early ten-minute probe and a separate late probe. F2 reproduces a pending race sample restoring data after Clear. The Swift source sends a temporary JSON file to the user-controlled iOS share sheet. CUP-08 passed review. The watched run cannot award progression and the own-run control earns Clean.
- **Checks.** Passed `pnpm typecheck`, `pnpm test` (1,770 passed, 19 skipped), `pnpm build`, `pnpm build:app`, 53 focused tests and `pnpm test:legacy` (all 30 fixtures against `844e4c8^`). Three local race-settings cases passed on the first run. The startup timeout passed on a warm retry with both selected prototype cases. The production Chrome Settings smoke passed. Verified Pages run 49336695070 including Private Duels and unsigned IPA compilation in runs 49139981940 and 49336695103. No local duel rerun, live Cup watch, fresh iPhone run or Unity check.
- **Tools.** Read the Playwright skill and workflows reference. The standalone CLI route hit a missing npm `glob` module. Used the pinned repo Playwright runner and a production smoke with installed Chrome. Used Git and `gh`, plugin and MCP discovery, pnpm and Node checks. No delegates, installs or deploy tools.
- **Unresolved.** F1 and F2 await the export author's response. No new OI or owner Q IDs. Q113 keeps this review non-blocking for the accepted U0.10 measurements. U0.11b remains queued before U0.12.
- **Next action.** The export author responds to [F1 and F2](docs/reviews/2026-12-14-codex-u0-10-cup-08.md#response-by-the-authors-of-the-reviewed-work) as Developer in Claude Code CLI (`claude --agent developer`, Sonnet, high effort).

### 2026-12-14 - Claude Code (Developer) - IOS-01: native idle timer in the Capacitor iOS app

- **Commits.** `ea83430` claim, `bcb7d5a` implementation, tests, docs and queue, then this release (documentation only).
- **Deployed.** `bcb7d5a` pushed with `git push origin main`. GitHub Pages workflow run 49336695070 green (unit, browser, private-duels, verify groups, deploy, public-smoke); the web bundle is unchanged apart from the rebuild. iOS unsigned IPA workflow run 49336695103 green, so the Swift compiles and a fresh IPA is in that run's artifacts. No Render deployment.
- **Implemented.** `ios/App/App/SceneDelegate.swift`: `sceneDidBecomeActive` sets `UIApplication.shared.isIdleTimerDisabled = true`; `sceneWillResignActive` and `sceneDidEnterBackground` set it to `false`. The app uses scenes, so the `AppDelegate` stubs carry no policy. The device-wide Auto-Lock setting is untouched. Details in the [plan](docs/plans/pending/foreground-screen-awake.md#ios-01-behavior-and-limits-implemented-2026-12-14) and [IOS_APP.md](docs/IOS_APP.md).
- **Checks.** `pnpm typecheck`, `pnpm test` (1,770 passed, 19 skipped, includes 3 new in `tests/unit/ios-idle-timer.test.ts`) and `pnpm build` passed, run through `test-runner`. The new test is a source guard (Swift cannot be compiled on Windows). Not run: `pnpm test:legacy` and local browser suites (no `src/` change; CI browser suites ran green).
- **Tools.** No skills or plugins. `test-runner` for the checks; `explore` not used.
- **Limits.** Compilation is verified by the IPA workflow; behavior on a device is not (IOS-01.1). An iOS Low Power Mode or system policy could still affect the screen. The Capacitor web view may also run the IOS-03 web lock; the two do not conflict.
- **Unresolved.** No OI or owner Q ids.
- **Next action.** Owner runs [IOS-01.1](docs/plans/PROGRESS.md#next-queue): download the IPA from run 49336695103, install it with Sideloadly ([steps](docs/IOS_APP.md#3-install-with-sideloadly)) and follow the [physical procedure](docs/plans/pending/foreground-screen-awake.md#physical-procedure); IOS-03.1 can run in the same session. No Developer item is queued after this one.

### 2026-12-14 - Claude Code (Developer) - IOS-03: screen wake lock on GitHub Pages

- **Commits.** `80db348` claim, `ac2f90d` helper, tests and plan/queue, then this release (documentation only, no deployment).
- **Deployed.** `ac2f90d` on GitHub Pages: workflow run 49326057757 green (unit, browser, private-duels, 14 verify groups, deploy, public-smoke). The iOS unsigned IPA workflow (49326057807) also ran green; no native code changed. No Render deployment.
- **Implemented.** `src/app/screen-wake-lock.ts` (wired in `src/main.ts`): one lock and one in-flight request at most; request while visible, release on hidden and `pagehide`, request again on visible and `pageshow`; late locks handed back; revoked locks not retried at once; denied requests retried only on a visibility change or a touch at most every 5 s; unsupported browsers do nothing. Details in the [plan](docs/plans/pending/foreground-screen-awake.md#ios-03-behavior-and-limits-implemented-2026-12-14).
- **Checks.** `pnpm typecheck`, `pnpm test` (1,767 passed, 19 skipped, includes 14 new), `pnpm build` and `pnpm test:legacy` (30 fixtures match HEAD) passed. A throwaway Chrome run on the built site confirmed acquire, release on hidden, one new lock on return and no page errors (spec deleted). Not run locally: `pnpm test:pages` (dev-server fixture timed out on this machine; CI ran it). `early-home.spec.ts` test 1 fails identically on baseline `main` with this change stashed (dev server stalls on this machine), so IOS-03 does not cause it.
- **Tools.** No skills or plugins were needed: repo docs, `gh` and the repo checks only. `explore` and `test-runner` were not used.
- **Limits.** Implementation and deployment are verified; physical iPhone behavior is not (IOS-03.1). The lock lasts only while visible; the browser or iOS may deny or revoke it (for example Low Power Mode). The Capacitor web view may not expose the API; IOS-01 covers the native app.
- **Next action.** Owner runs IOS-03.1 on the iPhone 16 Pro Max (Safari tab and Home Screen separately, [procedure](docs/plans/pending/foreground-screen-awake.md#physical-procedure)). Developer takes [IOS-01](docs/plans/PROGRESS.md#next-queue) next.

### 2026-12-14 - ChatGPT / Codex (PM) - Hosted and Capacitor wake lock priority

- **Commits.** `d8b82d2` claim, `e4694d9` plan and queue, then this release. Documentation-only paths are excluded by the GitHub Pages and Capacitor iOS build workflows. No Render deployment.
- **Recorded.** Owner moved IOS-03 to the top of the queue and approved IOS-01 for the sideloaded Capacitor app. IOS-01 follows IOS-03. [IOS-03.1 and IOS-01.1](docs/plans/pending/foreground-screen-awake.md#tasks) verify the hosted and installed builds on hardware after the respective release.
- **Checks.** Verified the two documentation changes and queue order. Reused the typecheck, build and full unit results for identical executable code (1,753 passed, 19 skipped). No browser or device checks in this PM turn.
- **Next action.** Developer takes [IOS-03](docs/plans/PROGRESS.md#next-queue).

### 2026-12-14 - ChatGPT / Codex (PM) - Owner accepted U0.10 baseline

- **Commits.** `d2b6d81` claim, `f0f5f9f` owner acceptance and queue, then this release. Documentation-only paths do not trigger GitHub Pages or Capacitor iOS builds. No Render deployment.
- **Closed.** Owner accepted the four [U0.10 captures](docs/benchmarks/2026-12-14-u0-10-baseline.md) without Newport repeats. The original exports and recorded visibility interruptions and delayed Newport Medium probe remain evidence for the U1.7 comparison.
- **Checks.** Verified the planning and benchmark documentation diff. Reused prior typecheck, build and full unit results for identical executable code (1,753 passed, 19 skipped). No new device runs.
- **Next action.** Reviewer takes [U0.11b](docs/plans/PROGRESS.md#next-queue) in queue order to review the U0.9 service contracts and U0.10 baseline before U0.12.

### 2026-12-14 - ChatGPT / Codex (PM) - U0.10 app sizes recorded

- **Commits.** `22665aa` claim, `5cfa56c` benchmark note, then this release. Documentation-only changes do not trigger the Pages or Capacitor iOS push workflows. No Render deployment.
- **Recorded.** [U0.10 evidence](docs/benchmarks/2026-12-14-u0-10-baseline.md) now includes 17.7 MB installed App Size as reported by the owner and the 9,501,095-byte unsigned IPA. Verified `CFBundleVersion` 357 and app version 1.0 inside the local IPA. Kept the GitHub artifact ZIP size separate.
- **Checks.** Verified the three documentation changes and reused typecheck, production build and full unit results on identical code (1,753 passed, 19 skipped). No additional browser, duel or device runs.
- **Next action.** Owner repeats both [Newport configurations](docs/benchmarks/2026-12-13-u0-10-procedure.md#the-four-configurations) using build 357 in portrait.

### 2026-12-14 - ChatGPT / Codex (PM) - U0.10 benchmark captures archived

- **Commits.** `eb4b1eb` claim, `1a8cc18` evidence and status, then this release. Documentation-only paths are excluded by the GitHub Pages and Capacitor iOS push workflows. No Render deployment.
- **Evidence.** [U0.10 capture record](docs/benchmarks/2026-12-14-u0-10-baseline.md) and four unmodified exports from iPhone 16 Pro Max, build 357. All 47 races are portrait. Tahoe captures pass the export checks. Both Newport captures have hidden intervals before the thermal probe, and Medium's probe is 19.807 s after the ten-minute target. App Size and IPA file size are not exported; the GitHub artifact ZIP size is recorded separately.
- **Checks.** Verified all eight published file contents against the prepared changes, including the four source JSON files. Reused typecheck, build and full unit results on identical executable code (1,753 passed, 19 skipped). No additional browser or physical runs.
- **Next action.** Owner repeats both Newport configurations using build 357 in portrait and includes the app sizes with the [replacement exports](docs/benchmarks/2026-12-13-u0-10-procedure.md). U0.10 stays open ahead of U0.11b and U0.12.

### 2026-12-14 - ChatGPT / Codex (PM) - Three-second starting ghost period

- **Commits.** `be57c95` claim, `9ffed43` tree restoration, `9cfb925` plan, then this release. The initial claim briefly omitted other repository files. The restoration's tree was verified against the prior head and differed only in the claim header. The final tree changes only documentation; no intended Pages, iOS or Render deployment.
- **Recorded.** [GAME-06](docs/plans/pending/starting-ghost-duration.md) applies the owner's three-second starting contact window after U0.12 freezes the reference. GAME-06.1 coordinates online compatibility and deployment, GAME-06.2 covers device checks, and GAME-06.3 carries the rule into Unity.
- **Checks.** Compared the restoration and final trees with the prior published head. Reused typecheck, build and unit results for identical executable code (1,753 passed, 19 skipped). No browser, duel or device checks in this planning turn.
- **Next action.** Queue [GAME-06](docs/plans/pending/starting-ghost-duration.md#tasks) when U0.12 records the reference tag.

### 2026-12-14 - ChatGPT / Codex (PM) - U0.10 portrait orientation recorded

- **Commits.** `8128745` claim, `e7479de` orientation decision, then this release. Documentation-only paths are excluded by the GitHub Pages and Capacitor iOS push workflows. No Render deployment.
- **Recorded.** Owner chose portrait for all four U0.10 iPhone 16 Pro Max runs. The [procedure](docs/benchmarks/2026-12-13-u0-10-procedure.md#the-four-configurations), delivery plan and Next queue agree. The iPhone U1.7 comparison uses the same orientation.
- **Checks.** Verified the three-file planning diff and agreement across the procedure, U0.10, and U1.7. Reused typecheck, build and full unit results for identical code (1,753 passed, 19 skipped). This turn did not run browser, duel or physical device checks.
- **Next action.** Owner completes the remaining [U0.10 configurations](docs/benchmarks/2026-12-13-u0-10-procedure.md#the-four-configurations) in portrait and sends the exports for the baseline record.

### 2026-12-14 - ChatGPT / Codex (PM) - GitHub Pages wake lock queued

- **Commits.** `545608b` claim, `6ec77c8` plan and queue, then this release. Documentation-only paths are excluded by the GitHub Pages and Capacitor iOS push workflows. No Render deployment.
- **Recorded.** Owner approved adding the hosted web app. [IOS-03](docs/plans/pending/foreground-screen-awake.md#tasks) is queue row 5 for the Developer. IOS-03.1 verifies a Safari tab and the Home Screen web app separately on the iPhone 16 Pro Max after verified deployment. The native work keeps its proposed status.
- **Checks.** Verified the two-file planning diff, task IDs and links. Reused typecheck, production build and the full unit suite from the preceding documentation-only turn on identical code (1,753 passed, 19 skipped). No new browser or device checks were run.
- **Next action.** Developer takes [IOS-03](docs/plans/PROGRESS.md#next-queue) when it reaches the head of the agent queue.

### 2026-12-14 - ChatGPT / Codex (PM) - Foreground screen auto-lock plan

- **Commits.** `2782ef8` claim, `92d95f1` plan, then this release. Published on `main` via a non-force GitHub ref update. Documentation and handoff paths are excluded by the Pages and Capacitor iOS push workflows. No Render deployment.
- **Recorded.** [IOS-01 and IOS-01.1](docs/plans/pending/foreground-screen-awake.md) cover the installed Capacitor build and physical iPhone check. IOS-02 and IOS-02.1 cover Unity at U5, and IOS-02.2 covers the U7 Android check. The policy applies while the app is active in the foreground, with normal idle behavior on exit to the background and manual lock available.
- **Checks.** Verified task IDs, roadmap links and a docs-only diff. Typecheck and Vite production build passed. Full Vitest run passed 1,753 tests, with 19 skipped. Used the installed tools directly because Corepack could not fetch the pinned pnpm version. Browser, duel and device checks were outside this planning turn.
- **Unresolved.** Owner approval for the proposed plan and priority; implementation and physical verification remain pending.
- **Next action.** On owner approval, add [IOS-01](docs/plans/pending/foreground-screen-awake.md#tasks) to the Next queue for the Developer.

### 2026-12-13 — Claude Code (PM) — iPhone 16 Pro Max reconciled in U0/U1; U0.10.1 queued (Q110–Q114)

- **Commits.** `f01d83a` claim (on GitHub); this release commit. Both published with `git push origin main` (TOOL-02).
  **Deploys:** GitHub Pages only (documentation; no `src/` or `server/` change).
- **Planning.** Read the Turn table (`none`), the two U0.10 entries (Claude's export, Codex's Pages fix) and the queue;
  no new files in `docs/reviews/`. Owner answered Q110 A, Q111 A, Q112 A, Q113 A, Q114 B, and asked for the iPhone 16
  Pro Max to be reconciled throughout U0/U1.
- **Reconciled.** Only reference device is the iPhone 16 Pro Max; four runs; Solo Race, 3 laps, Whole course; iPad
  deferred. Edited: queue row 2, the U0/U1 plan (status line, U0.10, U1.3, U1.6, U1.7, Q31 note), ADR-0012 (dated note,
  original wording kept), parity matrix "device" definition, `unity/README.md` Sideloadly step (the owner's "throughout
  U0/U1" covered this Unity-role file), `docs/benchmarks/README.md` (procedure row, Q112 A). Left as history: Q31 original
  text, the 2026-12-12 decision log, the ADR's original sentence, and the product-level "iPhone and iPad" wording.
- **New IDs.** U0.10.1 (Reviewer, queue row 4, non-blocking, Q113 A); U1.7.1 (Developer: remove U0.10 tooling after U1.7,
  Q111 A); U1.7.2 (owner: deferred iPad checks). U1.7 now carries the 60 fps cap plus one uncapped run, the same race
  setup, and the memory caveat.
- **Not done / dropped.** The `SAVE_SCHEMAS.md` note was already added by Codex (`ebccef8`). Q114 B: no role-file change; the
  lesson is that Claude's U0.10 push went out with `pnpm test` failing on the missing benchmark save fixture (Pages failed;
  fixed in `ebccef8`). Developers should run the full `pnpm test` to green before `git push origin main`.
- **Local folder.** Before claiming, I confirmed the owner's uncommitted copies of `SAVE_SCHEMAS.md`, `manifest.json`,
  `reference-saves.test.ts` and the benchmark fixture were byte-identical to `ebccef8`, restored them and fast-forwarded.
- **Checks.** Documentation only; no code checks run. **Not verified:** the Pages run for `8ef8ab0` (Codex reports
  a Chromium package-feed 403 in a separate job).
- **Unresolved.** U0.10 runs (owner); U0.11b and U0.12 wait on them; U1.2 owner Mac build; TOOL-01.4; U1.2.1.
- **Next action.** Owner: install IPA #357 or newer and run the four configurations by
  [the procedure](docs/benchmarks/2026-12-13-u0-10-procedure.md). In parallel a Reviewer turn can take U0.10.1:
  `codex` as Reviewer, "Take U0.10.1 per docs/plans/PROGRESS.md".

### 2026-12-13 — Codex (Developer) — U0.10: restore the Pages release gate

- Claim `98ac498`. Fix `ebccef8` adds the missing benchmark save fixture, loads it through the production reader, and refreshes the manifest inventory and [save schema](docs/unity/SAVE_SCHEMAS.md). The push triggers GitHub Pages and the unsigned Capacitor iOS build.
- The [failed Pages run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49139981956) found the missing fixture. In a separate job, Ubuntu received a Microsoft package-feed HTTP 403 while installing Chromium dependencies.
- Local typecheck, production build and diff checks passed. The full unit run passed 1,750 tests and skipped 19. All three failures were in the fixture inventory before regeneration. The reference-manifest, reference-save and benchmark rerun passed all 37 tests after regeneration. Checks used the installed tools because Corepack could not reach npm. Browser and duel checks are covered by the fresh Pages run.
- U0.10 physical-device measurements remain pending under Q31. Next verify that the new Pages run completes both deploy and public smoke.

### 2026-12-13 — Claude Code (Developer) — U0.10: iOS-app benchmark export (iPhone 16 Pro Max)

- **Commits.** `6f3dc9a` claim; `844e4c8` export, native probe and tests; `5fb75f8` procedure and plan/queue status;
  this release commit. All pushed with `git push origin main` (TOOL-02). **Deploys:** GitHub Pages only. The website
  doesn't change visibly, because the export runs only where the native plugin exists. Render is untouched.
- **Owner decisions this session.**
  - **Device:** the iPhone 16 Pro Max is the only physical reference device for U0 and U1. iPad support stays a
    product requirement; physical iPad checks are deferred.
  - **Matrix:** four runs: Newport Island and Snowy Tahoe, each at Auto and Medium.
  - **Race setup:** Solo Race, 3 laps, Whole course camera.
  - **120 Hz:** measured as shipped; U1.7 caps Unity at 60 fps and also records an uncapped run.
  - **One-time file permissions:** `src/presentation/race-sampler.ts`, `src/ui/panels/settings.ts`, the procedure
    doc, U0.10 plan/queue status notes, and a regenerated `fixtures/reference/manifest.json`.
- **Completed.**
  - **Sampler:** the race sampler adds p99, racing time and frame counts over 20 ms and 34 ms.
  - **Record:** `src/app/benchmark.ts` (pure) and `benchmark-runtime.ts` keep one record across races and
    relaunches. It holds per-race frames and effective FPS, total racing time, 15 s readings while racing, the
    ten-minute reading, cold launch, circuit loads, tiers, renderer and render size, device and build. The JSON
    export states its own limits.
  - **Native probe:** the `PerfProbe` plugin in `ios/App/App/SceneDelegate.swift`, registered through
    `capacitorDidLoad`, with no Xcode project edits. It reads the app's own memory footprint, the memory iOS still
    allows, memory warnings, thermal state and its changes, Low Power Mode, process start, hardware model, iOS and app
    build, and opens a share sheet.
  - **Settings:** a temporary **Benchmark (U0.10)** row in the iOS app only, with Export JSON and Clear.
  - **Manifest:** the U0.2 manifest lists the new storage key as temporary and not ported.
  - **Procedure:** [docs/benchmarks/2026-12-13-u0-10-procedure.md](docs/benchmarks/2026-12-13-u0-10-procedure.md).
- **Limits (also in the procedure).**
  - **Memory:** covers the app process only. WKWebView's WebContent and GPU processes can't be read from the app, so
    this is not a total and can't be compared with Unity's single-process footprint. A total needs Xcode Instruments.
  - **Thermal:** Apple's four levels, not a temperature.
  - **Frame times:** page-timer intervals in WKWebView, about 1 ms resolution.
  - **Readings:** cold launch and circuit load end at Babylon `executeWhenReady` (about 100 ms polling). The
    ten-minute reading can be up to 15 s late.
- **Checks run.**
  - `pnpm typecheck`; `pnpm build`; `pnpm build:app`; `pnpm test:legacy` (30 handling fixtures match HEAD).
  - `pnpm test`: 1751 passed, 1 failed, 19 skipped. The failure was the U0.2 manifest missing the new storage key;
    after fixing it, the manifest and benchmark test files pass.
  - Browser: `race-settings.spec.ts` (4 tests), plus prototype "saved race readings" and "Restart from Pause starts a
    fresh rendering sample". The Restart test passed only against a pre-warmed dev server. On a cold server it timed
    out twice at the first page load: this PC served new and changed modules in 18–98 s while iCloud Photos and the
    antivirus were busy.
  - Unsigned IPA workflow [run #357](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49139981940) succeeded
    on `5fb75f8` (artifact `RoadsterRace-unsigned-ipa-357`), so the Swift plugin compiles.
- **Not run.** The full browser and duel suites. Physical-device behaviour of the plugin and share sheet is pending
  the owner's run. Not reviewed.
- **For the PM (recommended, not done).**
  - In the U0/U1 plan (Q31, U0.10, U1.3, U1.7) and queue row 2, replace iPhone 15 / iPad Air with the iPhone 16 Pro
    Max and the four-run matrix, and record physical iPad checks as deferred.
  - Add U1.7 notes: cap Unity at 60 fps, use the same race setup, and treat memory as single-process versus app
    process only.
  - Add a `docs/benchmarks/README.md` row for the procedure, and a `docs/unity/SAVE_SCHEMAS.md` note that
    `roadster-u010-benchmark` is temporary.
  - Queue a cleanup task to remove the U0.10 tooling after U1.7.
- **Unresolved.** U0.10 results (owner); U0.11b and U0.12 wait on them; U1.2 owner Mac build; TOOL-01.4; U1.2.1.
- **Next action.** Owner: install IPA #357 and run the four configurations by
  [the procedure](docs/benchmarks/2026-12-13-u0-10-procedure.md). A PM turn can do the reconciliation above in
  parallel.

### 2026-12-13 — Claude Code (Developer) — CUP-08: watched Speed Cup runs award no lap evidence

- **Commits.** `ab181f1` claim; `3b74855` fix and unit test; `a42211c` plan and queue; this release commit. All published
  with `git push origin main` (TOOL-02). **Deploys:** GitHub Pages only (no `server/` change, Render untouched).
- **Completed.** [CUP-08](docs/plans/pending/paddock-circuits-cup.md#cup-08--watched-speed-cup-runs-award-no-lap-evidence-queued-2026-12-13-q107-a):
  new `evidenceSource` in `src/core/progression.ts` returns `ghost` while `cupReplay` is set; `src/main.ts` uses it for
  lap and finish evidence (the two copies of the source expression are now one). `awardProgression` already ignores
  non-`live` evidence, so a watched clean lap awards nothing; the viewer's own counted run still earns `clean` (test control).
- **Checks run.** `pnpm typecheck`, `pnpm test` (1743 passed, 19 skipped; the new CUP-08 test passes), `pnpm build`,
  `pnpm test:legacy` (30 handling fixtures match HEAD). **Not run:** browser and duel suites; no browser case covers the
  cup watch path (it needs the cup server), so the watched-run behaviour is verified by the unit test only.
- **Queue.** Three owner rows left (iPhone batch, U0.10, U1.2); no agent row. The [parity matrix](docs/unity/PARITY_MATRIX.md)
  F3 text already names CUP-08 as the web fix (PM file, unchanged).
- **Unresolved.** U0.10 (owner, next per Q109); U0.11b and U0.12 wait on it; U1.2 owner Mac build; TOOL-01.4; U1.2.1.
- **Next action.** Owner runs U0.10 ([plan](docs/plans/pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline));
  optionally a Reviewer turn on `3b74855` in `docs/reviews/`.

### 2026-12-13 — Claude Code (PM) — CUP-08 queued; U5.1 recorded (Q107–Q109)

- **Commits.** `51de8de` claim (on GitHub), and this release commit, both published with the single push form that
  TOOL-02 allows. **Deploys:** GitHub Pages only (documentation change; no `src/` or `server/` change, Render untouched).
- **Planning.** Read the Turn table (`none`), the U0.11a.1 entry (the only one since the last PM entry) and the Next
  queue; there were no new files in `docs/reviews/`. Owner answered Q107 A, Q108 A, Q109 yes.
- **Queue (4 rows).** iPhone batch, U0.10, U1.2 (owner rows); new **CUP-08** (Developer): a watched Speed Cup run must
  award no lap evidence ([plan](docs/plans/pending/paddock-circuits-cup.md#cup-08--watched-speed-cup-runs-award-no-lap-evidence-queued-2026-12-13-q107-a),
  exit gate in the row). U0.11a.1 is closed (its status was already correct in the U0/U1 plan).
- **Recorded.** [Parity matrix](docs/unity/PARITY_MATRIX.md) F3 text now says the watch-path bug is confirmed and fixed by
  CUP-08, with Unity porting the intended rule. **U5.1** (owner: confirm the ElevenLabs plan covers native distribution)
  is in the [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#owner-decision-and-open-question-2026-12-13-q79q80),
  not queued until U5 is near.
- **Unresolved.** U0.10 (owner, next per Q109); U0.11b and U0.12 wait on it; U1.2 owner Mac build; TOOL-01.4; U1.2.1.
- **Checks.** Documentation only: no code checks run. Searched `tests/` for tests that read the planning docs: none.
- **Next action.** Developer takes CUP-08: `claude --agent developer`, "Take CUP-08 per docs/plans/PROGRESS.md". The
  owner can start U0.10 in parallel.

### 2026-12-13 — Claude Code (Developer) — U0.11a.1: U0.11a findings 1 and 5 fixed, finding 3 checked

- **Commits.** `9f2d3e0` claim, `cdfaba6` F1 (replay from the stored header), `45a2cab` F5/F3 and records, and this
  release commit, all published with `git push origin main` (TOOL-02). **Deploys:** GitHub Pages only. Nothing in `src/`
  or `server/` changed, so the site is functionally unchanged and Render does not redeploy.
- **F1 fixed.** `tools/reference-races.ts`: `scenarioFromRace` reads the stored inputs; `compareReference` checks the
  header (inputs and versions) before the outputs (`compareOutputs`). The test replays from the stored header, checks every
  stored input against `referenceScenarios()`, and adds controls that mutate the **stored** seed (fails replay and header
  check) and a stored rules version. Fixture bytes unchanged; manifest not regenerated.
- **F5 fixed.** [`SAVE_SCHEMAS.md`](docs/unity/SAVE_SCHEMAS.md): the omitted-controller rule and a per-save version-gate list.
- **F3 checked (read-only), confirmed.** Watching a Speed Cup run (`watch`, `src/main.ts:1156`) keeps lap evidence as
  `source: 'live'` (`:1456`, no `cupReplay` guard), so a watched clean lap gives the **viewer** that circuit's `clean`
  medal (`progression.ts:33–35`). Details in the [review response](docs/reviews/2026-12-13-codex-u0-11a.md#response-by-the-authors-of-the-reviewed-work).
- **Proposed (not done):** a new Developer item to skip, or mark as `ghost`, lap evidence while `cupReplay` is set, with a
  test. The PM gives it an ID.
- **Checks run:** reference-races suite (42 tests); `pnpm typecheck`, `pnpm test` (148 files passed, 1 skipped; 1,742 tests
  passed, 19 skipped), `pnpm build`, `git diff --check`. **Not run:** `pnpm test:legacy`, browser and duel suites (no
  `src/` change). The test-runner helper was stopped before it reported, so I ran the checks directly.
- **Unresolved.** U0.10; U1.2 owner Mac build; TOOL-01.4; U1.2.1; the F3 fix (no ID yet).
- **Next action.** PM: give the F3 watch-path fix an ID and queue it ([review response](docs/reviews/2026-12-13-codex-u0-11a.md#response-by-the-authors-of-the-reviewed-work));
  the owner rows (iPhone batch, U0.10, U1.2) are unchanged.

### 2026-12-13 — Claude Code (PM) — U0.11a answered; TOOL-02 push permission; Q80 answered (Q102–Q106)

- **Commits.** `830900e` claim (on GitHub), `2144b3a` work (hook, settings, rules, matrix, plans, review response),
  and this release commit. The owner publishes them, because the session's own push deny rules are still in force.
  Known hook limit: it blocks any command with `git ... push` in one segment, including a commit message that contains
  those words; write such messages to a file and use `git commit -F`.
- **Planning.** Read the Turn table, the U0.9 and U0.11a entries and the [U0.11a review](docs/reviews/2026-12-13-codex-u0-11a.md)
  (verdict: changes requested; two P1, three P2). Owner answered Q102 A, Q103 B, Q104 A, Q105 A, Q106 A and Q80
  (the owner holds an ElevenLabs licence; no terms are in the repository).
- **U0.11a.2 done (PM).** Findings 2, 3, 4 and the PAR-058 part of 5 are fixed in
  [`PARITY_MATRIX.md`](docs/unity/PARITY_MATRIX.md): PAR-124 is the absolute 38.4 m/s²; the cross-mode grid states the
  Private Race isolation rule and the Speed Cup counted-run path and flags the watch path; PAR-005 cites
  `challenges.test.ts` and the three-round Frontier schedule; PAR-058 gates per save. PAR-011 and PAR-012 point at
  `SERVICE_CONTRACTS.md`. Dispositions are in the review's response section. The inventory availability note and the
  Q80 text are corrected (Q105 A).
- **TOOL-02.1–02.4 done (PM, Q103 B).** [Plan](docs/plans/pending/git-push-permission.md). Claude Code may run exactly
  `git push origin main` (also `git -C <path> push origin main`), with no confirmation prompt (owner choice). The hook
  `.claude/hooks/block-dangerous.mjs` now allows only that form; `.claude/settings.json` swaps the two `git push` deny
  rules for deny rules on force, delete, tag, `--all` and `--mirror` forms plus one allow rule; `AGENTS.md` (30,845 bytes)
  and `CLAUDE.md` carry the exception. **A push to `main` deploys**: `pages.yml` publishes GitHub Pages and a
  `server/` change redeploys Render, so push only after the item's checks pass and say so in the handoff.
- **Verified.** 24 hook cases by script (4 allowed push forms, 14 blocked push forms, 6 other commands) all matched,
  including `git -C . push`, `+main`, `:main`, `--delete`, `--tags`, `-c core.hooksPath=...`, a chained second push and
  `bash -c "git push --force ..."`. `pnpm test` passed (148 files, 1 skipped; 1,739 tests, 19 skipped; helper: test-runner).
  Link check on 8 changed files: 278 links, all targets exist; the only anchor misses are the Reviewer's `#L<n>`
  line anchors in its own review. **Assumed:** the live behaviour of the new allow rule in a Claude Code session (the
  hook was tested directly, not through a session).
- **Q106 done.** The long "Closed since 2026-12-10" paragraph moved word for word to the
  [Closed-items log](docs/plans/PROGRESS.md#closed-items-log-since-2026-12-10), with a short stub in the queue section.
- **TOOL-02.5 done (PM, same turn).** The owner answered "TOOL-02.5 yes" before the commits reached GitHub, so
  GitHub still showed this PM claim (`830900e`) and no second claim was needed. The five `.claude/agents/*.md` role
  definitions, the Unity definition, `docs/roles/README.md`, `netcode.md` and `unity.md` now carry the TOOL-02
  exception; the Unity claim-first order is kept. A search of `.claude`, `docs/roles`, `docs/ai`, `CLAUDE.md` and
  `AGENTS.md` for the old wording finds only the README line saying other agents still hand bundles to the owner.
  Commit: the TOOL-02.5 commit after `d64b8ff` (see `git log`).
- **Queue (4 rows).** iPhone batch, U0.10, U1.2 (owner rows); U0.11a.1 (Developer: F1 stored-seed replay, F5 save
  schema, F3 watch-path check). U0.11b waits on U0.10.
- **Owner steps.** (1) Publish the commits (PowerShell below in the chat). (2) The project change takes effect only
  after you remove the `Bash(git push *)` / `Bash(git push)` deny rules and the auto-mode push rule in your user,
  organization or app settings. (3) Later, before U5, confirm the ElevenLabs plan covers distribution in a native app.
- **Unresolved.** U0.10; U1.2 owner Mac build; TOOL-01.4; U1.2.1.
- **Not run.** typecheck, build, browser, duel, legacy (no code change).
- **Next action.** Owner: publish. Then Developer takes U0.11a.1:
  `claude --agent developer`, "Take U0.11a.1 per docs/plans/PROGRESS.md".

### 2026-12-13 — Claude Code (Netcode) — U0.9 service contracts

- **Commits.** `9d5e667` published claim, `f3d7534` contracts, fixtures, test and manifest, this commit (plan and
  queue status, entry, release).
- **Completed.** [U0.9](docs/unity/SERVICE_CONTRACTS.md): Speed Cup HTTP API (cup protocol 1, all 10 routes, tokens,
  limits, storage), LiveKit Radio grant JWT and admin calls, Radio room messages (web protocol 12), `/health` and
  `/stats`. There are 7 [fixture files](fixtures/reference/services/README.md) (0.15 MB) that
  `tests/unit/reference-services.test.ts` replays against the current handlers: cup requests on 127.0.0.1 with an
  in-memory store and a fixed clock, fake LiveKit credentials with a stubbed `fetch`, `RoomVoice` with a fake
  provider, and a fresh `ServerStats`. Owner choices: Q1 A, the manifest was regenerated by `tools/reference-manifest.mjs`
  (new `fixtures/reference/services` entry only); Q2 A, `/health` is rebuilt from the same inputs and the
  `server/index.ts` builder is pinned by key list and expressions, with no `server/` change and so no Render redeploy.
- **Findings (verified).** `run-not-yours` is declared in `CupErrorReason` but never sent; the test fails if a new
  server reason lacks a fixture. Radio has no HTTP route: grants travel as the `voice-grant` room message, and
  `NET_PROTOCOL_V1` §10 leaves Radio out of v1. The [parity matrix](docs/unity/PARITY_MATRIX.md) rows PAR-011 and
  PAR-012 still say "U0.9 (planned)" (PM file, not edited).
- **Negative controls.** Six fixture mutations each failed the test: a cup status, a finish time (+1e-12), a JWT `exp`,
  a `/health` `cup` value, a pinned message name, a `/stats` p95. Restored files pass; check mode passed on three
  separate runs with fresh random ids.
- **Checks.** `pnpm typecheck` pass; `pnpm test` 148 files passed, 1 skipped; 1,739 tests passed, 19 skipped; `pnpm build`
  pass; focused `reference-services`, `reference-manifest`, `cup`, `voice` 44 passed. Not run: duel suites and
  `pnpm duel:build` (no `server/`, `src/duels/` or `src/online/` change), `pnpm test:legacy` (no simulation change),
  the Postgres store test (needs `CUP_TEST_DATABASE_URL`), anything live. Assumed from source: the bundled `/health`
  `revision` and `contract`, the overdue-run sweep, real LiveKit behaviour (B24/B25 evidence).
- **Owner request (2026-12-13, for the PM).** Add a Next-queue item allowing Claude Code to make normal, non-force
  `git push` to `main`. Today it is blocked by deny rules in `.claude/settings.json` and by
  `.claude/hooks/block-dangerous.mjs`, and the working agreement in `AGENTS.md` and `CLAUDE.md` says the owner
  publishes. The item should keep force pushes, branch deletion, tag pushes, releases and deploys blocked, and should
  record that pushing `server/` changes redeploys Render.
- **Unresolved.** Q80; U0.10; U0.11b (now waits only on U0.10); U1.2 owner Mac build; PAR-011/012 status text.
- **Next action.** PM (`claude --agent pm`): add the Claude Code push item above to the [Next queue](docs/plans/PROGRESS.md#next-queue)
  with an ID and owner questions, and update PAR-011/PAR-012 to point at `docs/unity/SERVICE_CONTRACTS.md`.

### 2026-12-13 — ChatGPT/Codex (Reviewer) — U0.11a review complete

- **Commits.** `1bb1ffb` published claim, `46708ad` [review of U0.2–U0.8](docs/reviews/2026-12-13-codex-u0-11a.md), this commit releases the turn.
- **Verdict.** Changes requested before U0.12. Two P1 findings cover race replay accepting a mismatched fixture seed and PAR-124 misstating current dirt grip. Three P2 findings cover online progression, challenge evidence and save compatibility. Author responses belong in the review.
- **Verified.** All 73 reference files matched after regeneration in a scratch export. Checked 163 drawing traces, 27 races, 10 track round trips, 16 save examples by key/store, and the 10-entry asset sample. The review records deliberate mutations, author decisions and proof limits.
- **Checks.** `pnpm typecheck`, `pnpm test` (147 files, 1,725 tests passed, 19 skipped), `pnpm build`, five targeted suites (157 tests), `pnpm test:legacy` against `cbe2714^` (30 cases), production bake and review links passed. Browser, duel, Unity and physical-device suites were outside this item. Plugin Management discovery and the approved Git/Node/pnpm route are recorded in the review.
- **Unresolved.** Q80 remains open. U0.11b still depends on U0.9 and U0.10. U0.12 waits for both review parts and disposition of the findings.
- **Next action.** Netcode takes [U0.9](docs/plans/PROGRESS.md#next-queue) in Claude Code CLI (`claude --agent netcode`), with Sonnet 5.5 and High effort recommended for the service contracts and handler fixtures.

### 2026-12-13 — Claude Code (PM) — TOOL-01.6.1 closed; U0.11 split; handoff archived (Q98–Q101 A)

- **Commits:** `e123796` (claim, on GitHub), `0f971cc` (queue, plans, review response, review index), this commit
  (handoff archive, entry, release).
- **Planning:** read the U0.7 and TOOL-01.6.1 entries and the [new review](docs/reviews/2026-12-13-codex-tool-01-6-1.md);
  no other new reviews. Owner answered Q98–Q101 all A (recorded in [PROGRESS](docs/plans/PROGRESS.md#next-queue)).
- **Completed:** TOOL-01.6.1 closed (no findings; review response written; [TOOL-01 plan](docs/plans/pending/ai-tool-routing.md#tool-016--persistent-codex-specialists)
  and the Active plans row updated). **U0.11 split** (Q99 A): **U0.11a** (Reviewer, U0.2–U0.8, includes the U0.3, U0.4, U0.7
  and matrix checks and the 10-entry asset spot-check) is queue row 4; U0.11b (U0.9, U0.10) follows them; U0.12 needs both.
  The stale "U0.7 open" text in the Active plans row is corrected. Ten owner-decision paragraphs dated before 2026-12-13
  moved word for word to a [Decision log](docs/plans/PROGRESS.md#decision-log-owner-decisions-before-2026-12-13) at the
  bottom of PROGRESS (Q101 A). The 42 entries dated 2026-12-10 to 2026-12-12 moved to the
  [December archive](docs/handoff-archive/2026-12.md) (`AI_HANDOFF.md` 122,745 → 64,663 bytes before this entry; Q100 A), with their
  relative links rewritten and the two PROGRESS anchors that pointed at them repointed. `docs/reviews/README.md` has a
  new December index (it had none).
- **Findings:** none new. No `src/`, test, tool or fixture file was touched. (verified)
- **Unresolved:** Q80 (audio licence terms); iPhone batch; U0.10; U1.2 owner Mac build, then Reviewer; U1.2.1; TOOL-01.4.
  Untested per the review, to be exercised on first real use: launcher TUI rendering, model generation through the launcher,
  a live delegate.
- **Checks:** `pnpm test` passed (147 files, 1 skipped; 1,725 tests passed, 19 skipped; same as before; helper: test-runner).
  Link check on the 7 changed files: 580 links; 4 flagged, all quoted text in the review and in an archived entry (the
  same text flagged before the move). Not run: typecheck, build (docs only), browser, duel, legacy, devices.
- **Next action:** Reviewer (ChatGPT/Codex) takes **U0.11a** ([Next queue](docs/plans/PROGRESS.md#next-queue) row 4):
  `pwsh tools/launch-codex.ps1 -Role Reviewer -Task U0.11a`, or in Work Mode "Work as the Reviewer role: take U0.11a per
  docs/plans/pending/unity-u0-u1-delivery.md". Netcode (Claude Code) takes **U0.9** next.

### 2026-12-13 — ChatGPT/Codex (Reviewer) — TOOL-01.6.1 checks complete

- **Commits.** `07f78c3` claim, `ba6e7e4` [review](docs/reviews/2026-12-13-codex-tool-01-6-1.md), this commit releases the turn.
- **Completed.** No findings. Reproduced the seven launcher defaults, three overrides, input and runtime error
  handling, native argument passing and the seven CLI roles in the trusted configuration. The signed-in
  CLI showed both models with the approved efforts and initialized an ephemeral Sol High session.
  The owner confirmed the final `AGENTS.md` rule in a fresh Work Mode chat (Q84 A).
- **Checks.** `pnpm typecheck`, `pnpm test` (147 files passed, 1 skipped, 1,725 tests passed, 19 skipped),
  `pnpm build`, `git diff --check` and review link checks passed. Browser, duel, legacy and device checks
  were outside the tooling diff. Interactive TUI rendering, launcher model generation and a live
  delegate were outside the runtime checks. The review records capability and skill use.
- **Unresolved.** Q80 remains open. U0.7's independent check remains with U0.11.
- **Next action.** PM records TOOL-01.6.1 closure in the [Next queue](docs/plans/PROGRESS.md#next-queue)
  and [TOOL-01 plan](docs/plans/pending/ai-tool-routing.md#tool-016--persistent-codex-specialists) from the review.

### 2026-12-13 — Claude Code (Developer) — U0.7 save schema reference

- **Commits:** `2eda63d` (claim, on GitHub), `ab10e78` U0.7 work, this commit (PROGRESS, plan note, entry, release).
- **Completed:** [`docs/unity/SAVE_SCHEMAS.md`](docs/unity/SAVE_SCHEMAS.md) documents all 16 web saves in the
  manifest (14 localStorage keys, one sessionStorage key, the `roadster-race-laps` IndexedDB store): fields, versions,
  category, reader with file and line, behaviour on invalid or old data. [`fixtures/reference/saves/`](fixtures/reference/saves/README.md)
  holds 17 files (24 KB) of examples; `tests/unit/reference-saves.test.ts` loads every one through the current reader
  (tournament: Solo Pacific Cup series v2 round trip, legacy v1 migration, older-rules rejection). Owner plan answers:
  Q-A A (the five readers inline in `src/main.ts` or private in `src/cup/client.ts` are documented only, source pinned),
  Q-B A (synthetic four-frame lap record), Q-C yes (manifest regenerated; `reference-manifest` test expects `saves`).
  No `src/` change. U0.7 is off the [Next queue](docs/plans/PROGRESS.md#next-queue) (five rows).
- **Findings:** `roadster-race-graphics-v3` is readable through the exported `readRaceGraphics`, so only five readers are
  document-only, not six. All tokens and seat keys in the fixtures are fake. (verified)
- **Negative controls:** an older `rulesVersion` in the tournament fixture, a wrong expected zoom, a missing coach
  fixture and a changed pinned source string each failed the test; all restored.
- **Unresolved:** Q80; iPhone batch; U0.10; U1.2 owner Mac build, then Reviewer; U1.2.1; TOOL-01.4; TOOL-01.6.1.
  U0.7's independent check is part of U0.11.
- **Checks:** `pnpm typecheck` pass; `pnpm test` pass (147 files, 1,725 passed, 19 skipped); `pnpm build` pass;
  relative links in the two new docs resolve. Not run: `test:legacy`, browser, duel, devices (no `src/` change).
- **Next action:** Reviewer (ChatGPT/Codex) takes **TOOL-01.6.1** ([Next queue](docs/plans/PROGRESS.md#next-queue) row 4),
  per [the plan](docs/plans/pending/ai-tool-routing.md#tool-016--persistent-codex-specialists).

### 2026-12-13 — Claude Code (PM) — U0.8 closed: D1–D7 answered (Q90–Q97 A)

- **Commits:** `c4b1687` (claim, on GitHub), this commit (answers, queue, OI-11 deletion, entry, release). Matrix itself: `13ff267`.
- **Completed:** owner answered all seven decision groups of the [parity matrix](docs/unity/PARITY_MATRIX.md#decisions-for-the-owner)
  with A (Q90–Q96) and added Q97, "keep current version on the web". I read Q97 as: "drop" and "after U6" mean *not
  ported to Unity*, and the web client keeps its current version and features unchanged until U6 cutover. Recorded in the
  matrix (status, legend, decisions table), [PROGRESS](docs/plans/PROGRESS.md#next-queue) and the
  [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#owner-decisions-2026-12-13-q90q97). U0.8 is closed and off the
  queue (six rows); the OI-11 row is deleted from `docs/OPEN_ISSUES.md` (its (a)/(b) are PAR-071/072 "fix in Unity").
- **Findings:** none new. No web code, test or fixture was touched; no web behaviour changes from the matrix.
- **Unresolved:** Q80 (audio licence terms); iPhone batch; U0.10; U1.2 owner Mac build, then Reviewer; U1.2.1; TOOL-01.4;
  TOOL-01.6.1. The matrix's independent check is part of U0.11. PAR-052 (persist the Sound switch in Unity) stays the
  default "same as web" unless you ask otherwise.
- **Checks:** link check on the 4 edited docs: 171 links, 0 broken. `pnpm test` not re-run: this session's earlier run
  (146 files, 1,707 passed, 19 skipped) covered the matrix, and no unit test reads these docs (grep of `tests/` and `tools/`).
  Not run: typecheck, build, browser, duel, legacy, devices (docs only).
- **Next action:** Developer (Claude Code) takes **U0.7** save schema reference ([Next queue](docs/plans/PROGRESS.md#next-queue)
  row 4): `claude --agent developer`, then "Take U0.7 per docs/plans/pending/unity-u0-u1-delivery.md".

### 2026-12-13 — Claude Code (PM) — U0.8 feature inventory and parity matrix (draft)

- **Commits:** `4e61a09` (claim, on GitHub), this commit (matrix, plan updates, entry, release).
- **Completed:** [`docs/unity/PARITY_MATRIX.md`](docs/unity/PARITY_MATRIX.md), 106 rows (`PAR-001`–`PAR-143`, Q88 A):
  modes, screens, settings, input and accessibility, simulation, presentation and audio, web-only plumbing, ten circuits,
  a cross-mode grid (absorbs UX-08.1) and what is not shipped. OI-11 (a)/(b) are PAR-071/072 "fix in Unity" (Q58 A).
  Seven decision groups D1–D7 hold every "drop" and "after U6" row, each with a recommendation (Q89 A).
  [PROGRESS](docs/plans/PROGRESS.md#next-queue) row 4 and the [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#owner-decisions-2026-12-13-q87q89)
  record Q87–Q89; the UX-08.1 row points to the matrix; the OI-11 row points to it too and stays until you accept.
- **Findings (verified):** Sound is not persisted on the web (in-memory `audio.muted`); there is no haptic code in `src/` or
  `ios/App/App`; `Info.plist` has the Private Race microphone string and full-screen, hidden status bar and orientation lists.
  *Assumed or from helper searches, not re-read:* the screen, input, online and presentation tables; a dust effect exists
  (hit in `vehicle.ts`); tutorial progress is not persisted; 44 px targets come from CSS, not read. Listed in the matrix's
  "Verified and assumed" section.
- **Proposed changes (not done):** none beyond the matrix. Possible product choice for you: persist the Sound switch in
  Unity (PAR-052); web does not.
- **Unresolved:** owner answers on D1–D7 (Q90 onward); Q80; iPhone batch; U0.10; U1.2 owner Mac build, then Reviewer; U1.2.1;
  TOOL-01.4; TOOL-01.6.1; OI-11 (a)/(b) until the matrix is accepted.
- **Checks:** `pnpm test` passed (146 files, 1 skipped; 1,707 tests passed, 19 skipped; same as before). Link check on the 5
  changed docs: 181 links, 0 broken. Not run: typecheck, build (docs only), browser, duel, legacy, devices. Helpers: 2 explore, 1 test-runner.
- **Next action:** owner reads [Decisions for the owner](docs/unity/PARITY_MATRIX.md#decisions-for-the-owner) and answers
  D1–D7 (all recommended A is one word). Then a short PM turn records them as Q90 onward, deletes the OI-11 row and takes row 4
  off the queue. The next agent row is **U0.7** (Developer, Claude Code): `claude --agent developer`, then "Take U0.7 per docs/plans/pending/unity-u0-u1-delivery.md".

### 2026-12-13 — Claude Code (PM) — DOC-03 correction and archive (Q83–Q86 A)

- **Commits:** `915459d` (claim, on GitHub), this commit (correction, archive, queue, entry, release).
- **Planning (Q86 A, no separate commit):** read the DOC-03 entries and the [Codex review](docs/reviews/2026-12-13-codex-doc-03.md);
  no other new reviews. Owner answered Q83–Q86 all A (recorded in [PROGRESS](docs/plans/PROGRESS.md#next-queue)).
- **Completed:** review [F1](docs/reviews/2026-12-13-codex-doc-03.md#response-by-the-author-of-the-reviewed-work): the
  rules v22 paragraph is back in `AGENTS.md` after the v21 rule (its pre-DOC-03 place) and removed from
  `docs/PHONE_SECTOR_DRAWING.md`; the compiler v18 "14%" sentence stays (Q83 A). F2: "device defaults" now links the
  phone sector binding section. `docs/ai/tool-routing.md` line 26 records the slimmed size (Q85 A). The Work Mode quote
  joins the TOOL-01.6.1 exit gate in PROGRESS and the [AI tooling plan](docs/plans/pending/ai-tool-routing.md#tool-016--persistent-codex-specialists)
  (Q84 A). DOC-03 closed; plan moved to [archive](docs/plans/archive/agents-md-slimming-doc-03.md); queue now seven rows.
  Links to the old plan path fixed in PROGRESS, this file and the review (links only).
- **Verified (script):** the v22 line equals the `e33c1ae` original, appears once in `AGENTS.md` and 0 times in the
  phone sector doc. `AGENTS.md` 30,661 bytes LF (2,107 below 32,768). Links in the 8 changed files: 429 checked; the one
  flagged is quoted text in the review's loading evidence, not a link.
- **Unresolved:** Q80; iPhone batch; U0.10; U1.2 owner Mac build, then Reviewer; U1.2.1; TOOL-01.4; TOOL-01.6.1 (now
  including the Work Mode quote); OI-11 (a)/(b) (U0.8).
- **Checks:** `pnpm test` passed (146 files, 1 skipped; 1,707 tests passed, 19 skipped; same as before). Not run: typecheck, build (docs only), browser, duel, legacy, devices. Helper: test-runner.
- **Next action:** PM (Claude Code) takes **U0.8** feature inventory and parity matrix ([Next queue](docs/plans/PROGRESS.md#next-queue)
  row 4): `claude --agent pm`, then "Take U0.8 per docs/plans/pending/unity-u0-u1-delivery.md".

### 2026-12-13 — ChatGPT/Codex (Reviewer) — DOC-03 independent load check

- **Commits** `a63eb9a` claim, `cddedc2` [review](docs/reviews/2026-12-13-codex-doc-03.md), and this release.
  Reviewed `3dd5aac` against `e33c1ae` within the Q81/Q82 scope.
- **Verified** The CLI startup quote, captured before any repository read, matched the committed last line. A private
  Codex CLI 0.177.4 prompt-input probe matched through that line at the 32,768-byte setting. The committed blob is
  30,313 bytes, down from 73,854. The 67 listed rule openings and their text match across 29 linked destinations. All 36 changed
  local link occurrences resolve. The launcher checks file existence and refers to it in its generated prompt.
- **Open** F1 (P1) restores the global rules-v22 directive from the phone sector binding section to the root. F2 (P2)
  points the retained Auto rule to the relocated defaults. ChatGPT Work still needs a fresh automatic startup quote
  after the correction. DOC-03 stays open and archival remains with PM. Q80, OI-11 (a)/(b) and the existing owner
  checks remain open. No new OI or owner decision.
- **Routing** Searched advertised skills and connector tools, `codex plugin list` and `codex mcp list`. No marketplace
  plugin or CLI MCP server surfaced for this check. Used the approved Git and `gh` route under Q71, plus PowerShell,
  Node, `rg`, Codex CLI and pnpm. The sandbox denied Git index writes, and approved escalation enabled the commits.
  No skill was read or applied. No Work startup evidence was exposed by the available tools.
- **Checks** `pnpm typecheck`, `pnpm build`, `pnpm test` (146 files passed, 1 skipped, 1,707 tests passed, 19 skipped)
  and `git diff --check` passed.
  Browser, duel, legacy, Unity, device and deployment checks were outside this docs-only diff.
- **Next** DOC-03 correction by the PM in Claude Code CLI, Opus High (`claude --agent pm`). Use the
  [review findings](docs/reviews/2026-12-13-codex-doc-03.md#findings) for the correction. U0.8 follows the DOC-03 gate.

### 2026-12-13 — Claude Code (PM) — DOC-03: AGENTS.md below 32 KiB

- **Commits:** `e33c1ae` (claim, on GitHub), this commit (moves, plan, queue, entry, release).
- **Completed:** [DOC-03](docs/plans/archive/agents-md-slimming-doc-03.md) moves (Q81 A): `AGENTS.md` 246 lines /
  73,854 bytes → 180 lines / 30,313 bytes (LF, as on GitHub; 2,455 below 32,768). 68 rule lines moved word for word to
  a `## Binding rules (moved from AGENTS.md, 2026-12-13)` section at the end of 29 docs (9 venue, 12 feature, 8 topic);
  one short linked index line each under **Venue and milestone rules** (visual passes share one); TOOL-01.5's 32 KiB
  note removed; Q82 A rule added after **Where things live**. Deviations recorded in the plan: heading not renamed
  (keeps `docs/roles/reviewer.md`'s check and the REV-01 anchor valid), index links without anchors (long labels left
  10 bytes to spare), note was lines 7–9 not 5–9.
- **Verification (script, against `HEAD` before the edit):** "checked 68 moved nonblank lines in 29 destinations;
  removed 72 lines; failures 0; AGENTS.md 30313 bytes (LF)". It also confirms every other original line is still
  present and each destination keeps its old text as a prefix; `git diff --numstat` shows additions only in the 29
  docs (`AGENTS.md` +31/−97). Links in the 30 changed files: 60 checked, 0 broken. No test, tool or workflow reads
  `AGENTS.md` (`tools/launch-codex.ps1` only checks it exists).
- **Not verified:** that Codex Work Mode now loads the whole file (DOC-03 exit gate, Codex).
- **Rider for the next PM turn (outside this claim):** `docs/ai/tool-routing.md` line 26 still says the note stays
  "until DOC-03 brings the file below 32 KiB"; change it to past tense with the new size.
- **Unresolved:** Q80 (audio licence terms); iPhone batch; U0.10; U1.2 owner Mac build, then Reviewer; U1.2.1;
  TOOL-01.4; OI-11 (a)/(b) (U0.8).
- **Checks:** `pnpm test` passed (146 files, 1,707 passed, 19 skipped; same as before). Not run: typecheck, build (docs only), browser, duel, legacy, devices. Helper: test-runner.
- **Next action:** Reviewer (ChatGPT/Codex) does the DOC-03 load check: in Work Mode and in the CLI, quote the last rule
  in `AGENTS.md` (the "Private Duels" index line) and spot-check the moved rules against the plan's table. Then
  Claude Code PM takes **U0.8** ([Next queue](docs/plans/PROGRESS.md#next-queue) row 5).

### 2026-12-13 — Claude Code (PM) — Queue refresh after U0.6; DOC-03 move list approved (Q79–Q82)

- **Commits:** `ace5672` (claim, on GitHub), this commit (queue, plans, entry, release).
- **Completed:** read the TOOL-01.6 and U0.6 entries; no new reviews. [Next queue](docs/plans/PROGRESS.md#next-queue),
  eight rows: U0.6 closed (`fc313ae`), its 10-entry spot-check joins U0.11 (Q79 A); TOOL-01.6 recorded as implemented
  (`c9de6f0`), TOOL-01.6.1 stays; U0.9 rejoins at row 8 (Q76 A). DOC-03 proposal approved:
  [move list](docs/plans/archive/agents-md-slimming-doc-03.md) of 29 destinations (venue, feature and topic docs,
  Q81 A), 45,595 bytes plus the TOOL-01.5 note, projected `AGENTS.md` ≈ 31.0 KB; one working-agreement rule keeps it
  ≤ 32 KiB (Q82 A). Q79–Q82 recorded in PROGRESS and the [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#owner-decision-and-open-question-2026-12-13-q79q80).
- **Findings (verified):** all 21 WAV masters are on the owner's machine in git-ignored `artifacts/audio/source/`, and
  `asset-sources/kenney` and `asset-sources/polyhaven` exist; the inventory's "availability unverified" note can be
  corrected by the next Graphics turn. Block sizes measured by script on `AGENTS.md` at `ace5672` (73,854 bytes).
  *Assumed:* about 115 bytes per index line in the size projection.
- **Unresolved:** **Q80** (licence terms of the 21 recordings; options A/B/C in the U0/U1 plan); iPhone batch; U0.10;
  U1.2 owner Mac build, then Reviewer; U1.2.1; TOOL-01.4; OI-11 (a)/(b) (U0.8).
- **Checks:** 145 links in the three edited plan files resolve (0 broken). Not run: typecheck, test, build (docs only,
  no code or generated docs), browser, duel, legacy, devices.
- **Next action:** PM (Claude Code) does the **DOC-03** moves, [Next queue](docs/plans/PROGRESS.md#next-queue) row 4:
  `claude --agent pm`, then "Take DOC-03 moves per docs/plans/archive/agents-md-slimming-doc-03.md".

### 2026-12-13 — ChatGPT/Codex (Graphics) — U0.6 asset inventory

- **Commits:** `d73d037` claim, `fc313ae` [inventory](docs/unity/ASSET_INVENTORY.md), this release. Q41 A, no dependencies. Graphics documentation only.
- **Verified:** Node compared 98 file rows with disk and the production catalog, checked 40 packed model keys, ten light frames, generator paths and links. `pnpm bake:production` exported 12 parts plus catalog without rewriting rails. `pnpm typecheck`, `pnpm test` (1,707 passed, 19 skipped), `pnpm build` and diff checks passed.
- **Open:** All 21 MP3s have owner-supplied provenance but unverified licence terms. Local masters unconfirmed. U0.11 independent ten-entry check pending. No new OI or Q. PM owns queue status.
- **Routing:** Searched advertised skills, plugin catalog, connectors and MCP resources/templates. Unity skills advertised, no Unity MCP tool exposed. U0.6 specifies repo search only, so no skill read or applied. Used plugin discovery, Git fetch/push, gh version, rg, PowerShell, Node and pnpm. Sandbox blocked FETCH_HEAD writes, approved Git access worked. No delegates, deploy, Unity, browser/screenshots, duel, legacy, device or performance runs (no runtime or visual change).
- **Next:** [DOC-03](docs/plans/PROGRESS.md#next-queue) — Claude Code PM, Opus High recommended, `claude --agent pm` to propose the move list and sizes.

### 2026-12-13 — ChatGPT/Codex (PM) — TOOL-01.6 persistent Codex specialists

- **Commits:** `d1dbbe7` claim, `2412087` approved scope (Q78), `c9de6f0` implementation, this commit releases the turn.
- **Completed:** seven native read-only delegates, `tools/launch-codex.ps1` for primary sessions, and
  [CLI and Work instructions](docs/ai/tool-routing.md#launch-a-codex-specialist). Sol High is the default
  except Graphics (Astra Medium). Explicit Astra High is available. The [tooling plan](docs/plans/pending/ai-tool-routing.md#tool-016--persistent-codex-specialists)
  preserves the TOOL-01.5 review response, TOOL-01.4 and DOC-03.
- **Evidence:** Codex CLI 0.177.4 bundled catalog lists both model IDs with the required efforts. Parsed all
  seven agent files with Python 3.12 TOML. PowerShell 7.7 dry runs passed all seven defaults, Astra High and
  Sol High overrides, role paths, required prompt safeguards and six invalid inputs. Windows PowerShell
  5.1 parsed the script and passed the generated arguments through a native command shim. Script execution
  in that host was blocked by its policy. Verified repository file contents against the tested sources.
- **Capability use:** Work's attachment-reading and plugin-selection skill instructions were read and
  applied. Used the Library reader for the owner's scope, the existing GitHub integration to read branches
  and publish parent-checked, non-force updates, and official OpenAI web docs plus the installed CLI to
  check the custom-agent schema, model IDs and flags. Used Q78's transport exception after local
  `git`/`gh` were blocked. No plugin install, login or account setting changes were needed.
- **Checks:** `pnpm typecheck`, `pnpm test` (1,707 passed, 19 skipped) and `pnpm build` passed using cached,
  pinned pnpm 11.25.0 on the local application baseline. Browser, duel, legacy, device and deployment
  checks were outside this tooling change. Model entitlement, a live interactive launch and native delegate
  discovery remain for TOOL-01.6.1. The local CLI probe was blocked before it could establish them.
- **Next action:** Graphics (ChatGPT/Codex), **U0.6** asset inventory, with GPT-6.3 Astra Medium.
  From the updated checkout, run `.\tools\launch-codex.ps1 -Agent graphics -Task U0.6`.

### 2026-12-13 — Claude Code (PM) — TOOL-01.5: TOOL-01.3 F1–F3 answered

- **Commits:** `6043720` (claim, on GitHub), this commit (docs, response, queue, entry, release).
- **Completed:** planning check first: nothing new since `bf125d9` (Q50 A, no files). Then
  [TOOL-01.5](docs/plans/pending/ai-tool-routing.md#phased-plan) under the Q75 A one-off permission, all findings
  accepted ([response](docs/reviews/2026-12-13-codex-tool-01-3.md#response-by-the-author-of-the-reviewed-work)); TOOL-01.3 closed.
  - F1: 3-line note after the intro of `AGENTS.md` (read the rest if your copy ends before **Venue and milestone rules**;
    DOC-03 removes it); same check in `docs/roles/reviewer.md`; `CLAUDE.md` calls `/codex:review` the optional
    Claude-side pre-check; [routing](docs/ai/tool-routing.md) rows for `.codex/config.toml` and the Reviewer state the
    measured CLI (full file) and Work Mode (32,768 bytes) results; stale 73,454 figure gone.
  - F2: owner action 2 is idempotent (adds only missing entries, reports duplicates and conflicts without changing
    them, timestamped backup only before a change, UTF-8-safe read, narrow read-back).
  - F3: 37 Unity skills plus `developing-with-streamlit`; local presence separate from Work Mode's 7 advertised entries.
  - Queue: TOOL-01.5 row deleted, seven rows; closed list, plan status and active-plans row updated.
- **Findings (verified):** your `~/.codex/config.toml` has **one** entry per deploy skill (lines 186–192) and one
  backup, `config.toml.bak-tool-01-2`; the duplicates in the review were probably in its own environment. Both
  scripts tested on copies in the scratchpad: as-is (no change, no backup), duplicate (removes extras only, rest
  byte-identical, rerun no-op), conflict (reported, untouched), empty, and non-ASCII text (preserved). `AGENTS.md` is
  now 73,854 bytes. *Not verified:* whether Codex Work Mode now follows the note (DOC-03's exit gate re-checks).
- **Owner action (Q77), optional because nothing is duplicated now:** removes duplicate disabled entries only, keeps
  the first, backs up only if it changes something, then reads back:

  ```powershell
  Set-Location "$env:USERPROFILE\.codex"
  $file = "config.toml"
  $text = [IO.File]::ReadAllText((Join-Path (Get-Location) $file))
  $new = $text
  foreach ($n in "cloudflare-deploy", "vercel-deploy") {
    $path = "$env:USERPROFILE\.codex\skills\$n\SKILL.md"
    $block = "(\r?\n)*\[\[skills\.config\]\][ \t]*\r?\npath\s*=\s*'" + [regex]::Escape($path) + "'[ \t]*\r?\nenabled\s*=\s*false[ \t]*(?=\r?\n|$)"
    $count = [regex]::Matches($new, $block).Count
    if ($count -le 1) { "${n}: $count entry, nothing to remove"; continue }
    $script:seen = 0
    $new = [regex]::Replace($new, $block, { param($m) $script:seen++; if ($script:seen -eq 1) { $m.Value } else { "" } })
    "${n}: removed $($count - 1) duplicate entries"
  }
  if ($new -ne $text) {
    $backup = "config.toml.bak-" + (Get-Date -Format "yyyyMMdd-HHmmss")
    Copy-Item $file $backup
    [IO.File]::WriteAllText((Join-Path (Get-Location) $file), $new, (New-Object Text.UTF8Encoding $false))
    "backup: $backup"
  }
  Select-String -Path $file -Pattern "-deploy\SKILL.md" -SimpleMatch -Context 1,1
  ```

  Expected today: "1 entry, nothing to remove" for both, and two read-back blocks each ending `enabled = false`.
- **Unresolved:** iPhone batch; U0.10; U1.2 owner Mac build, then Reviewer; U1.2.1; TOOL-01.4 (Unity CLI install);
  OI-11 (a)/(b) (U0.8).
- **Checks:** links in the seven edited docs resolve (127, 0 broken); `pnpm typecheck`, `pnpm test`, `pnpm build`:
  passed (test: 1,707 passed, 19 skipped, 146 files; same as U0.3). Not run: browser, duel, legacy (docs only), `pnpm docs:rules` (no constant change), devices. Helper: test-runner.
- **Next action:** Graphics (ChatGPT/Codex) takes **U0.6** asset inventory,
  [Next queue](docs/plans/PROGRESS.md#next-queue) row 4. Claude Code's next row is DOC-03 (row 5, `claude --agent pm`).

### 2026-12-13 — Claude Code (PM) — Planning refresh after TOOL-01.3; owner Q75–Q77

- **Commits:** `63fbd48` (claim, on GitHub), this commit (queue, plan, entry, release).
- **Completed:** read the U0.3 and TOOL-01.3 entries and the [TOOL-01.3 review](docs/reviews/2026-12-13-codex-tool-01-3.md).
  Owner answered Q75–Q77, all A. [Next queue](docs/plans/PROGRESS.md#next-queue), eight rows: new **TOOL-01.5** (row 4,
  PM) answers F1–F3, all accepted, with a one-off file permission (Q75); **DOC-03** moves from waiting to row 6 (Q76);
  U0.9 goes back to waiting (Q76). The [AI tooling plan](docs/plans/pending/ai-tool-routing.md#phased-plan) gains the
  TOOL-01.5 row and the Q75–Q77 decisions; TOOL-01.3's review is recorded as done in the closed list.
- **Findings (verified):** `AGENTS.md` is 73,561 bytes; GitHub head was `cbe2714` before the claim. OPEN_ISSUES has
  OI-8 (accepted, Q51) and OI-11 (a)/(b) (U0.8), so nothing is untriaged. DOC-03 only moves text, so it is not thrown away at Unity cutover.
- **Unresolved:** iPhone batch; U0.10; U1.2 owner Mac build, then Reviewer; U1.2.1; TOOL-01.4 (Unity CLI install);
  duplicate Codex deploy-skill entries in the owner's `~/.codex/config.toml` (cleanup in the TOOL-01.5 handoff, Q77).
- **Checks:** docs only; links in the edited sections checked by hand. Not run: typecheck, test, build (no code or
  generated docs changed), browser, duel, legacy, devices.
- **Next action:** PM (Claude Code) takes **TOOL-01.5**, [Next queue](docs/plans/PROGRESS.md#next-queue) row 4:
  `claude --agent pm`, then "Take TOOL-01.5".

### 2026-12-13 — Claude Code (Developer) — U0.3 offline race fixtures

- **Commits:** `835d58d` (claim, on GitHub), this commit (riders, fixtures, recorder, test, manifest, docs, entry, release).
- **Completed:** [U0.3](docs/plans/pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline), owner approved the lean set, the position trace and the extra tool file.
  - [`fixtures/reference/races/`](fixtures/reference/races/README.md): 27 races, 605,823 bytes of race data plus README (about 0.62 MB on disk). Solo Race vs 3 CPU drivers: `normal` on all 10 circuits, `easy` and `hard` on the 5 with a ramp, crest, deck or Hop lane; 3 Time Trials (3 laps; 2 laps; a Hop-lane line with a hazard crash); a 4-round tournament (rotation `r % 4`, seed + round); one 4-car position trace (Newport Island). Per-tick `stateHash` 1, press log (human and CPU), results, standings, event counts. `tournament.json`: the four rounds through `finalizeRound` and `finalizeSeriesRound`, and 12 hand-derived championship rule cases (ties, shared title, commit once and in order, bad circuit, bad places, missing driver, incompatible rules, local and online tables).
  - `tools/reference-races.ts` (shared driver, extra file approved), `tools/record-reference-races.mjs` (`--estimate` dry run, stops above 1.1 MB, Q60 A), `tests/unit/reference-races.test.ts` (48 tests across it and the manifest test: tick-exact replay on the registered **and** the U0.5 contract tracks, 4 negative controls). Manifest regenerated; `reference-manifest.test.ts` lists `drawing` and `races` (Q59 A).
  - Riders (Q65 A): OI-4 comment path in `src/core/computer.ts`; OI-11 (c) message in `src/core/route.ts` now built from `GATE_RULES.leadIn` (30 m). OI-4 row deleted, OI-11 (c) marked fixed (row stays for (a)/(b), U0.8). The stale line in the drawing README is updated.
  - Queue: U0.3 row deleted, rows renumbered (seven), closed list and plan updated.
- **Findings (verified):** estimate 0.58 MB against the 1.1 MB line (my plan guessed 0.8 MB; hashes dominate at about 8.7 bytes a tick, no snapshots). The recorder is byte-identical across two runs. **Grid rotation has no effect on any recorded round** (the CPU lanes are spread, so anchors never tie); my first negative control for it passed vacuously and was replaced by a difficulty control, and the README says so. Rotation therefore stays verified only by the NET corpus. CPU routes are not stored (digest only) and the CPU pace limits are not logged, so a port must reproduce `computerRoute` and `computerPaceLimit` to match the hashes. *Assumed:* Time Trial lap times and the Time Trial setup are checked only through `LocalRace` with one car (`src/main.ts` also wires a ghost recorder, which these fixtures do not cover).
- **Review requests:** none now; U0.11 checks U0.2–U0.10 together.
- **Unresolved:** iPhone batch; U0.10; U1.2 owner Mac build and install, then Reviewer; U1.2.1; OI-11 (a)/(b) (U0.8). Waiting: TOOL-01.3 follow-ups F1–F3 (PM), TOOL-01.4, DOC-03. Q60 headroom: races 0.62 MB, drawing 1.30 MB, tracks 2.38 MB, about 0.7 MB of the 5 MB left for U0.7.
- **Checks:** `pnpm typecheck`, `pnpm test` (1,707 passed, 19 skipped, 146 files; baseline 1,668), `pnpm build` passed; `pnpm test:legacy` matched HEAD (all 30 fixtures) with the riders applied; reference-races and reference-manifest tests 48/48; relative links in the edited docs resolve (107, 0 broken). Not run: browser and duel suites (no UI or room change), `pnpm docs:rules` (no constant or version change), physical devices. Helpers: explore ×2, test-runner (resumed).
- **Next action:** the owner pushes this release (commands in the chat). Then the next agent row is **U0.6** asset inventory (Graphics, ChatGPT/Codex): [Next queue](docs/plans/PROGRESS.md#next-queue) row 4. Developer's next is **U0.7** (row 6).

### 2026-12-13 — ChatGPT/Codex (Reviewer) — TOOL-01.3 discovery and review

- Commits: a587f9b claim, 8d82596 review of 2469eea, 39cef53 decision audit, this release.
- [Findings and reproduction](docs/reviews/2026-12-13-codex-tool-01-3.md): Work Mode loaded 32,768/73,561 bytes, isolated trusted CLI read
  the full text. F1–F3 await PM response. Q66–Q74 reviewed, no new owner decision. No tooling or game changes.
- Checks on 2469eea: pinned pnpm typecheck, test (1,668 passed, 19 skipped), build passed. No browser, duel,
  legacy or device runs for docs only. Local git transport unavailable, GitHub updates non-force with parent checks.
- Next: Developer (Claude Code) read the full applicable rules and take [U0.3](docs/plans/pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline)
  offline fixtures including OI-4 and OI-11(c) under Q65. No tooling blocker.

### 2026-12-13 — Claude Code (PM) — TOOL-01.2 AI tooling implemented; owner Q72–Q74

- **Commits:** `2eb27ea` (claim, on GitHub), this commit (config, docs, queue, entry, release).
- **Completed:** owner answered **Q72–Q74 A**. TOOL-01.2 (M1, M5 Claude side, M6) is done under the one-off permission:
  - `.codex/config.toml` (new): `project_doc_max_bytes = 98304`; nothing else, and no path, token or URL.
  - `.claude/settings.json`: 25 synced plugins set to `false`; `codex`, `unity`, `github`, `code-review` stay on. The
    deny list, hook and Codex plugin entry are unchanged. **Tested (verified):** a fresh `claude plugin list` from the
    repo root shows the 25 as `disabled` and the four as enabled or loaded; built-ins unchanged (`sec-default` is
    org-required). So Q72 A worked and no `settings.local.json` or `.gitignore` change was needed. It applies from the
    next session, not this one.
  - [`docs/ai/tool-routing.md`](docs/ai/tool-routing.md) (new): rules for tool use, what is switched on, how each agent
    finds things, registry, routing matrix, owner actions. It is now the canonical copy; the plan keeps findings and
    decisions and points to it. `AGENTS.md` has one link line; the six role agent files have one routing line each.
  - Plan, [Next queue](docs/plans/PROGRESS.md#next-queue) (row 4 deleted, rows renumbered, 8 rows), Q72–Q74 recorded.
- **Not done / owner actions:** Q73 A: the Codex deploy-skill disables are yours. Run the PowerShell block in
  [owner actions](docs/ai/tool-routing.md#owner-actions) (it backs up `~/.codex/config.toml` and reads the result
  back), then open RoadsterRace in Codex and trust the project so `.codex/config.toml` loads.
- **Findings:** Codex docs show `[[skills.config]]` only at user level, and some reports say a disabled skill can still
  appear in the injected list (*unconfirmed*). `.codex/config.toml` is not parsed by any tool here (no TOML parser and
  the project is untrusted), only checked by eye: one `key = integer` line. Not tested: launching Claude Code from a
  subfolder (reports say project `enabledPlugins` may then be ignored).
- **Checks:** docs and config only. `.claude/settings.json` parses as JSON; links and anchors in the edited docs resolve
  (0 broken); no secret, token or credentialed URL in the new files. `pnpm typecheck/test/build` not run (no code
  changed).
- **Unresolved:** iPhone batch; U0.10; U1.2 owner Mac build and install, then Reviewer; U1.2.1; OI-4 and OI-11 (c)
  (U0.3); OI-11 (a)/(b) (U0.8). Waiting: TOOL-01.3, TOOL-01.4, DOC-03.
- **Next action:** owner runs the two owner actions above; then Developer (Claude Code) does **U0.3**
  (`claude --agent developer`, [Next queue](docs/plans/PROGRESS.md#next-queue) row 4).

### 2026-12-13 — Claude Code (PM) — TOOL-01.1 AI tooling plan approved; owner Q65–Q71

- **Commits:** `9b98707` (claim), this commit (plan, queue, OI, entry, release).
- **Completed:** planning check found no new entries or reviews since `98dec51`. Owner answered **Q65 A**: OI-4 and
  OI-11 (c) become riders on U0.3 (no queued Developer row was sure to edit `src/`). **TOOL-01.1** written as
  [`docs/plans/pending/ai-tool-routing.md`](docs/plans/pending/ai-tool-routing.md) and approved with **Q66–Q71 A**:
  - Q66: TOOL-01.2 raises Codex's `project_doc_max_bytes`; DOC-03 (slim `AGENTS.md` below 32 KiB) waits for a PM proposal.
  - Q67: primary Unity integration for both agents is Unity's official agent plugin with the Unity CLI and
    `com.unity.pipeline`; CoplayDev/unity-mcp is the fallback; the AI Assistant MCP is not used.
  - Q68: new TOOL-01.4 (Unity) adds `com.unity.pipeline` before U1.4.
  - Q69: RoadsterRace sessions keep only `codex`, `unity`, `github`, `code-review` and the Unity skills; Codex's
    deploy skills are turned off here. Q70: both Unity skill sources stay. Q71: no GitHub token.
  - Queue: 1 iPhone batch · 2 U0.10 · 3 U1.2 (owner, then Reviewer) · 4 TOOL-01.2 · 5 U0.3 (+ OI-4, OI-11 (c)) · 6 U0.6
    · 7 U0.8 · 8 U0.7 · 9 U0.9. Waiting: TOOL-01.3, TOOL-01.4, DOC-03.
- **Findings (verified on this machine, 2026-12-13):** `AGENTS.md` is 73,454 bytes, but by default Codex reads only
  the first 32 KiB of its instruction files, and `~/.codex/config.toml` does not raise that limit. So Codex has
  probably been working without the later product rules; TOOL-01.3 will measure what it actually loads. Claude Code
  loads 29 plugins synced from claude.ai, `unity@synced` among them; 38 Unity skills sit in `~/.agents/skills`.
  External facts come from official docs and repositories linked in the plan; two research helpers did the web
  searches, and the facts they could not confirm are marked *unconfirmed*.
- **Checks:** docs only. 108 relative links and anchors in the four edited plan/issue files resolve (0 broken).
  `pnpm typecheck/test/build` not run (no code changed). Nothing installed, configured or authenticated.
- **Unresolved:** iPhone batch; U0.10; U1.2 owner Mac build and install, then Reviewer; U1.2.1; OI-4 and OI-11 (c)
  (U0.3); OI-11 (a)/(b) (U0.8); owner actions M2/M3 (Unity CLI, Codex Unity plugin) in the
  [plan](docs/plans/pending/ai-tool-routing.md#owner-actions).
- **Next action:** PM (Claude Code) does **TOOL-01.2** in a new session (`claude --agent pm`,
  [Next queue](docs/plans/PROGRESS.md#next-queue) row 4).

### 2026-12-13 — Claude Code (PM) — Queue refresh after U0.4; owner Q58–Q64; TOOL-01 queued

- **Commits:** `ddd8fbe` (claim), this commit (plans, OI-11, entry, release).
- **Completed:** read the U0.4 entry (no new reviews since the last refresh). Owner answered **Q58–Q64 A**, applied in
  [PROGRESS](docs/plans/PROGRESS.md#next-queue) and the [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#owner-decisions-2026-12-13-q58q61):
  - U0.4 closed (`1f9f3df`); its independent check stays in U0.11.
  - Q58: new [OI-11](docs/OPEN_ISSUES.md) for U0.4's drawing-copy findings. (a) the unreachable arrow message and
    (b) the curved-gate `lift-too-early` copy go to U0.8 as "fix in Unity" (U0.8 exit gate updated). (c) is not a
    comment, as the U0.4 entry said, but an unreached message string at `src/core/route.ts:74` ("12 metres"). It joins
    OI-4 as a rider on the first Developer row that edits `src/`.
  - Q59/Q60: U0.3 gains the `reference-manifest` test rider and must estimate its gzipped size in its plan, stopping
    for the owner above about 1.1 MB.
  - Q61: U0.9 is queued (row 9).
  - Q62–Q64: the owner's AI tooling and skill-routing request becomes **TOOL-01**. TOOL-01.1 is a PM proposal
    (row 4, `docs/plans/pending/ai-tool-routing.md`, research only: no config, installs or authentication).
    TOOL-01.2 is the PM implementation after plan approval, with a one-off permission for `AGENTS.md`, `CLAUDE.md`,
    `.claude/**`, `.codex/**`, `.agents/**`, `.mcp.json`, `docs/ai/**`. TOOL-01.3 is a Codex discovery check
    and review. Both wait on the TOOL-01.1 plan.
  - Queue: 1 iPhone batch · 2 U0.10 · 3 U1.2 (owner, then Reviewer) · 4 TOOL-01.1 · 5 U0.3 · 6 U0.6 · 7 U0.8 · 8 U0.7
    · 9 U0.9 (nine rows until TOOL-01.1 closes).
- **Checks:** docs only. Relative links in the three edited plan/issue files resolve (0 broken). `pnpm typecheck/test/build` not
  run (no code changed).
- **Unresolved:** iPhone batch; U0.10; U1.2 owner Mac build and install, then Reviewer; U1.2.1; OI-4 and OI-11 (c)
  (first Developer row that edits `src/`); OI-11 (a)/(b) (U0.8).
- **Next action:** PM (Claude Code) does **TOOL-01.1** in a new session (`claude --agent pm`,
  [Next queue](docs/plans/PROGRESS.md#next-queue) row 4): research, then the plan for owner approval.

### 2026-12-13 — Claude Code (Developer) — U0.4 drawing traces and compiler fixtures

- **Commits:** `f9b38b8` claim, `1f9f3df` [drawing fixtures](fixtures/reference/drawing/README.md) + OI-10, this release.
- **Completed:** owner-approved plan: session-level traces (2A), full route points for the clean lap and SHA-256 column
  digests elsewhere (1A), shared `tools/drawing-traces.ts` (3A).
  - `node tools/record-drawing-traces.mjs` writes 163 cases on all 10 circuits: the world points and timestamps the page
    passes to `DrawingSession`, plus every expected step (begin-rejected, sector, compile: input digest, result, `accept()`).
  - `tests/unit/reference-drawing.test.ts` replays each case on the registered track and on the U0.5 contract track
    and requires bit-exact canonical equality. It also checks versions, sector settings and the `index.json` coverage table.
  - Events are delta-coded whole-number columns (mm, 0.01 ms), so decoding is exact. That halves their size: 1.30 MB
    committed, leaving about 1.3 MB of the 5 MB budget for U0.3 and U0.7 (tracks 2.38 MB). Manifest regenerated.
  - OI-10: the workflow test normalizes CRLF. It failed on a temporary CRLF copy before the fix and passes on CRLF and
    LF after it. Row deleted.
- **Findings (verified):**
  - No case reaches "Draw the way the big arrows…": backward laps report "Continue around…" or "Start in the glowing
    box…". No existing test reaches it either.
  - `lift-too-early` says "Part of your line is missing" where the gate sits on a curve (Launchsite, Santa Monica, Fleet).
  - `route.ts:74` still says "12 metres behind" against the 30 m `GATE_RULES.leadIn`; the session refuses those
    touches first.
  - These are recorded in the fixture README, not fixed: they would need a `src/` change. Possible OI for the PM.
- **Assumed:** the sectioned/terrain projection uses a top-down `drawingRay`, not the 42° camera ray. The trace
  stores the projected point, so U1.4 capture must store what its own projection returns.
- **Checks:** `pnpm typecheck` and `pnpm build` pass. Full `pnpm test` passed: 145 files, 1668 passed, 19 skipped,
  0 failed. That run was before a type-only cast fix; afterwards the drawing, manifest and workflow tests were re-run
  and pass. Recorder run twice gives byte-identical output. Two checks that the test catches changes, both failing as
  intended: moving one sample by 1 mm (Golden Gate; registered and contract replays both fail) and a fake compiler
  bump in `index.json`. Not run: `pnpm test:legacy` and the browser suites (no `src/` or flow change).
- **Unresolved:** OI-4 still waits for a Developer row that edits `src/`. Optional: add `fixtures/reference/drawing`
  to the `arrayContaining` list in `tests/unit/reference-manifest.test.ts`, which was outside this claim.
- **Next action:** PM refresh closes row 4 ([Next queue](docs/plans/PROGRESS.md#next-queue)); then Developer takes
  **U0.3** (`claude --agent developer`).

### 2026-12-13 — Claude Code (PM) — Queue refresh after U0.5; owner Q53–Q57

- **Commits:** `f3dfbb6` (claim), this commit (plans, OI, entry, release).
- **Completed:** Read the entries since DOC-02 and both new reviews ([DOC-02](docs/reviews/2026-12-13-codex-doc-02.md) accepted; [U1.2](docs/reviews/2026-12-13-codex-u1-2.md) rounds 1–2 fixed). Owner answered **Q53–Q57 A**, applied in [PROGRESS](docs/plans/PROGRESS.md#next-queue):
  - U0.5 closed (`0d5c127`). U1.2 row now reads Owner (Mac build, Sideloadly install), then Reviewer (evidence check); agent work is done.
  - Q53: OI-3 row deleted from [OPEN_ISSUES](docs/OPEN_ISSUES.md); OI-3.1–OI-3.4 marked closed (superseded by the iPhone batch and U0.10) in the [owner steps](docs/plans/pending/paddock-circuits-cup-owner-steps.md); [benchmarks README](docs/benchmarks/README.md) points at OI-3.3. Dated benchmark records that mention OI-3 are left as history.
  - Q54: the [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#next-queue-adopted-2026-12-12) queue copy is replaced by a link to PROGRESS plus its standing rules (heading kept for old anchors; last copy linked at `7313028`).
  - Q55: new **OI-10** (Windows CRLF checkout breaks a regex in `tests/unit/unity-ios-workflow.test.ts`) is a rider on U0.4; the plan's U0.4 file list now includes that test.
  - Q56: fixture budget counts bytes as committed; U0.3/U0.4 commit gzipped fixtures (about 2.6 MB left).
  - Q57: U0.7 takes row 8; U0.9 stays on the waiting list.
  - Queue: 1 iPhone batch · 2 U0.10 · 3 U1.2 (owner, then Reviewer) · 4 U0.4 · 5 U0.3 · 6 U0.6 · 7 U0.8 · 8 U0.7.
- **Checks:** docs only; relative links in the five edited files checked (0 broken). `pnpm typecheck/test/build` not run (no code changed).
- **Unresolved:** iPhone batch; U0.10; U1.2 owner Mac build and install, then Reviewer evidence check; U1.2.1 (Q47 A); OI-4 (first Developer row that edits `src/`); OI-10 (U0.4).
- **Next action:** Developer (Claude Code) does **U0.4** (`claude --agent developer`, [Next queue](docs/plans/PROGRESS.md#next-queue) row 4); the owner runs the U1.2 [Mac steps](unity/README.md#owner-gate-mac-build-and-sideloadly-install-u12) whenever convenient.

### 2026-12-13 — Claude Code (Developer) — U0.5 track contract export

- `1a088ef` claim, `0d5c127` [track contract](fixtures/reference/tracks/README.md), this release. Owner-approved plan:
  plain JSON with base64 float32 heightfields (decision 1 A), in-test schema validator (2 A), CRLF test fix left out (3 B).
- `tools/export-tracks.mjs` + `tools/track-contract.ts` write one file per circuit (`track` = registered
  `TrackDefinition`, `phoneDrawingSectors`, derived road/branch edges) and `index.json` (versions, `GATE_RULES`);
  hand-written `track.schema.json` (draft 2020-12). Manifest regenerated (`fixtures/reference/tracks`, 13 files).
  Rider Q44 A done (`.gitignore`). No `src/` change, so OI-4 stays with the next Developer row that edits `src/`.
- Findings (verified): Santa Monica has five `-0` values (written as `-0`, read back exactly); Tahoe/Yosemite points
  carry `sectionId: undefined` (omitted); several tracks share objects (`start` is `centerline[0]`, Fleet decks and
  barrier footprints), which core only uses as cache keys. Size 2.38 MB raw, 0.70 MB gzipped, above my 1.5 MB estimate
  (derived edges 0.53 MB, indentation 0.36 MB); leaves 2.6 MB of the 5 MB budget, so U0.3/U0.4 should gzip.
- `tests/unit/reference-tracks.test.ts` (40 tests): files current; exact round trip on all 10 (Object.is, heights
  byte-equal); practice samples, compiled routes and 900-tick two-car `stateHash` identical on original vs loaded
  track; schema validates all 10 and the index. Negative controls: schema (missing, wrong type, extra, bad enum),
  comparator, exporter (NaN, Infinity, Map, undefined), heights length, car-width change alters the hashes, and a
  hand-edited file fails three tests. Barrier/heightfield edits do not change the 15 s race (line stays on the road),
  so the exact round trip is the primary check.
- Checks (Windows): `pnpm typecheck`, `pnpm test` (144 files pass, 1 skipped; 1,617 pass, 19 skipped, 0 fail; the
  CRLF workflow failure did not reproduce this run), `pnpm build`. Not run: `pnpm test:legacy`, browser, duel (no
  `src/` change).
- Open: U1.2 Mac build and install (owner A), U1.2.1 (Q47 A), OI-4. No review requested beyond U0.11.
- Next: PM refreshes the Next queue (remove U0.5); then Developer takes [U0.4](docs/plans/pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline).

### 2026-12-13 — Claude Code (Unity) — U1.2 Windows verification and Mac gate steps

- `617d3ac` claim, `0e0c3b9` `unity/.gitattributes` (`*.sh` LF) and [owner Mac/Sideloadly steps](unity/README.md#owner-gate-mac-build-and-sideloadly-install-u12), this release.
- Round-2 fixes (`7af59d3`, `197bcaf`) re-read: fixed stages and codes only on fd 3/evidence, all tool output private,
  trap before path setup, no Bash 4-only syntax (static; Bash 3.2 not executed). No regression found.
- Linux CI [run 49060285995](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49060285995) at `197bcaf`: 20/20 targeted
  (script 9, workflow 11), all unit shards green. Windows: typecheck and build pass; `pnpm test` 1576 pass, 19 skips,
  1 fail = workflow regex vs CRLF checkout (`core.autocrlf=true`); passes with an LF copy. Developer: normalize `\r\n`
  in `tests/unit/unity-ios-workflow.test.ts`.
- Unity 6000.3.30f1 on Windows, old `Library/` moved aside: packages resolved, no compiler errors, EditMode 15/15,
  PlayMode 1/1, iOS export Succeeded (0 errors/warnings, `com.albertgil.roadsterrace.u1`, iOS 26.0, arm64, no team or
  profile). No tracked or `.meta` changes. Automated only: no Mac compile, IPA or device run.
- Not run: shellcheck, actionlint (install denied), browser, duel, legacy (no web code changed).
- Open: U1.2 Mac build plus install/launch (owner A), U1.2.1 (Q47 A). No review requested.
- Next: owner runs the [Mac steps](unity/README.md#owner-gate-mac-build-and-sideloadly-install-u12) and reports evidence.

### 2026-12-13 — ChatGPT/Codex (Developer) — U1.2 output regression coverage

- `2db51f5` claim, `197bcaf` tests for `7af59d3`, this release. Added marker checks for successful SDK,
  Xcode and Unity output, blocked directory and diagnostic log setup, and failed zip output.
- Windows targeted Vitest 1 pass, 19 platform skips. Typecheck and build passed after dependency copy.
  Full local suite running at handoff. [Linux CI](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49060285995)
  queued behind prior run. No local browser, duel, legacy, Mac, Unity or device checks.
- Open: U1.2 owner Mac build and deferred install/launch (owner A), U1.2.1 (Q47 A). No additional review requested.
- Next: Unity verifies all 20 tests on Linux/macOS before [Mac build preflight](unity/README.md).

### 2026-12-13 — ChatGPT/Codex (Unity) — U1.2 round 2 corrections

- `a0e3dd8` claim, `7af59d3` script and README, this release. Owner accepted both [findings](docs/reviews/2026-12-13-codex-u1-2.md#round-2).
- Bootstrap trap precedes filesystem operations. Raw streams and provenance stay private. Shared reports use fixed statuses.
- Checked output paths and published script statically. Local Bash blocked. Unit, typecheck and build verification pending.
  No device, Mac, Unity, browser, duel or legacy runs. U1.2 install (owner A) and U1.2.1 (Q47 A) remain open.
- Next: Developer adds U1.2 marker and bootstrap regressions in [the script tests](tests/unit/unity-ios-build-script.test.ts).

### 2026-12-13 — ChatGPT/Codex (Reviewer) — U1.2 round 2

- Commits: `75a658a` claim, `318ef45` [round 2](docs/reviews/2026-12-13-codex-u1-2.md#round-2), this release.
- F2 and F3 freshness verified. Xcode failure tail removed. P1 tool metadata still reaches shared output and
  evidence. P2 bootstrap diagnostics precede the EXIT trap. No actual disclosure observed.
- Windows targeted Vitest 1 pass, 15 skips. Verified 16 Linux passes in GitHub logs at `aafc998`. Diff check clean.
  No local Bash, actionlint, shellcheck, Mac build or device run. Owner reports Unity 6000.3.30f1 installed.
- U1.2 Mac build and Sideloadly install/launch remain open (owner A). U1.2.1 hosted CI still pending (Q47 A).
- Next action: owner decides the two [remaining findings](docs/reviews/2026-12-13-codex-u1-2.md#round-2) after round 2.

### 2026-12-13 — Claude Code (Unity) — U1.2 review response (findings 1–3)

- Commits: `57204bf` claim, `26a278f` F1/F3 private build output and fresh stage-only evidence, `7545f39` F2
  case-sensitive ref guard, `aaa4b3a` [response](docs/reviews/2026-12-13-codex-u1-2.md#response-by-the-author-of-the-reviewed-work) and README, this release.
- All three findings accepted and fixed in `unity/Tools/build-ios-mac.sh` and `.github/workflows/unity-ios.yml`. New
  regressions are `tests/unit/unity-ios-build-script.test.ts` (stub Mac tools, secret and private-path markers) and
  `tests/unit/unity-ios-workflow.test.ts`. They fail on the pre-fix files.
- Run on Linux: `bash -n`, `pnpm typecheck`, `pnpm test` (144 files, 1,592 tests) and `pnpm build`. Not run:
  shellcheck, actionlint (unavailable), macOS, Unity, Xcode, Actions, browser, duel and legacy gates (no web code
  changed). No credentials, licence, Hub session or signing material added.
- Open: U1.2 gate still needs the owner's Mac build and Sideloadly install (deferred, owner A). U1.2.1 waits (Q47 A)
  and now also needs trust enforced outside the workflow before any credential.
- Next action: Reviewer runs a round-2 check of `26a278f` and `7545f39` (`git diff aa3fdb8 aaa4b3a`). Then
  `pnpm exec vitest run tests/unit/unity-ios-build-script.test.ts tests/unit/unity-ios-workflow.test.ts` on Linux/macOS.

### 2026-12-13 — ChatGPT/Codex (Reviewer) — U1.2 independent check

- Commits: `625a793` claim, `4c73658` [review](docs/reviews/2026-12-13-codex-u1-2.md) of `a4534b3`, `9361cfc`, `fa9a3b9`, this release.
- Checked GitHub patches and addition counts (76 files, 6,213 lines), ignore rules, trust settings and planned outputs. No credentials, licence, Hub session or signing material found in U1.2 history. Keep PackageManager.policy local.
- Open: raw Xcode failure tail before U1.2.1 activation, case-insensitive branch filter and failure evidence paths. Q47 A still separates hosted CI. Device install deferred (owner A). Actual logs and IPA unverified.
- Local environment disconnected. No pnpm, browser, duel, legacy, Unity, Mac or Actions runs by Reviewer.
- Next action: U1.2 Unity author responds to [findings 1–3](docs/reviews/2026-12-13-codex-u1-2.md#findings).

### 2026-12-13 — Claude Code (Unity) — U1.2 Unity skeleton and unsigned iOS build script

- **Commits:** `a4534b3` (claim), `9361cfc` (U1.2 work), this commit (entry, release).
- **Completed:** [`unity/`](unity/README.md) project made from the Universal 3D template with the pinned Editor 6000.3.30f1. The ADR pin recheck on 2026-12-13 found no newer 6.3 patch, so the pin is unchanged.
  - The template was pruned by the idempotent `RoadsterRace.EditorTools.ProjectSetup.Apply`.
  - Direct packages: URP 17.3.0, Input System 1.20.1, Test Framework 1.6.0, with `packages-lock.json`.
  - Settings applied: bundle ID `com.albertgil.roadsterrace.u1`, iOS 26.0, IL2CPP ARM64, .NET Standard, Metal, Linear, Input System only, portrait and both landscapes, no signing, Forward/LDR URP on every quality level, a single bootstrap scene with a safe-area label.
  - Core has `noEngineReferences`; Runtime depends on Core only.
  - `BuildIOS.Build` does the batch export. `unity/Tools/build-ios-mac.sh` does the Mac build, app checks, IPA and sanitized evidence.
  - [`.github/workflows/unity-ios.yml`](.github/workflows/unity-ios.yml) runs manually from `main` only, records the runner, then stops at activation until U1.2.1.
- **Automated evidence (Windows 11 PC, supplemental, not device evidence):** on a clean clone of `9361cfc`:
  - import with 0 compile errors;
  - EditMode 15/15 and PlayMode 1/1 (NUnit XML);
  - iOS Xcode export succeeded with 0 errors and 0 warnings; the app target is arm64 with deployment target 26.0, an empty team and no profile;
  - no content changes after import, tests and export: 5 files were rewritten with LF endings only under `core.autocrlf`, and their blobs are identical.
- **Findings:**
  - (verified) `ProjectSettings/PackageManager.policy` is ignored in `unity/.gitignore`. It is an obfuscated, Editor-generated file whose contents can't be audited for account or entitlement data. The Reviewer should confirm.
  - (verified) `PlayerSettings.GetUseDefaultGraphicsAPIs(iOS)` returns true even though Metal-only is set explicitly; the test checks the API list instead.
  - (verified) Root `.gitignore` is unchanged; `Claude outputs/` stays with U0.5.
- **Checks:** run: Unity tests and export above, `bash -n` on the script, `pnpm typecheck`, `pnpm test` (142 files, 1,576 tests), `pnpm build`. Not run:
  - `xcodebuild`, the IPA and the iPhone install: these need the owner's Mac and phone.
  - actionlint: blocked in this session; the workflow was reviewed by hand only.
  - legacy, browser and duel suites: no web code changed.
- **Unresolved:** U1.2 gate still open: the owner's Mac build plus Sideloadly install and launch on iPhone, then the Reviewer's secrets/licence check of history, logs and artifacts. U1.2.1 stays waiting. PROGRESS row 3 is unchanged (outside this claim).
- **Next action:** the owner runs `unity/Tools/build-ios-mac.sh --with-tests` on the Mac, installs `unity/Builds/ios/RoadsterRaceU1-unsigned.ipa` with Sideloadly, launches it on the iPhone 15, and keeps `unity/Builds/ios/evidence.txt` for the Reviewer turn ([commands](unity/README.md#commands)).

### 2026-12-13 — ChatGPT/Codex (Reviewer) — DOC-02 independent review

- Commits: `1448bef` claim, `2a5dd03` [review](docs/reviews/2026-12-13-codex-doc-02.md) of `a44e859`, this release.
- Verdict: **accept**. Finding IDs: none. Q53 (OI-3 and PC benchmark) and Q54 (duplicate queue) remain with the owner.
- Checks: word diff, digit-normalized comparison, historical versions, manifest and CPU constant, queue comparison, Q50–Q52, relative links and OI-3 references passed. No pnpm typecheck/test/build, browser, duel or hardware checks needed or run for this docs-only review.
- Next action: Claude Code (Unity) takes [U1.2](docs/plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility).

### 2026-12-13 — Claude Code (PM) — DOC-02: AGENTS.md current version figures

- **Commits:** `c6b0239` (claim), this commit (DOC-02, PROGRESS, entry, release).
- **Completed:** DOC-02. Against [`fixtures/reference/manifest.json`](fixtures/reference/manifest.json) (rules 22, compiler 21, computer 4; `src/core/computer.ts` `COMPUTER_VERSION = 4`), three current-version claims in `AGENTS.md` were stale and now match: line 115 "Current handling uses rules v18" → v22; line 150 "Current physics is v18 and compiler v18" → v22 / v21; line 199 "COMPUTER_VERSION (currently 2)" → 4. Diff is numbers only (word diff: `v18→v22` ×2, `v18→v21`, `2→4`). Kept as history: line 162 "(compiler v18, rules v18)" (owner **Q52 A**), lines 121, 122, 126, 135, 141, 173, 177, 179, 187, 206, 208, 214 and every venue "vN" bullet; lines 228, 231, 240 already matched. Grep used: `rules v?N`, `compiler v?N`, `physics v?N`, `COMPUTER_VERSION`, `currently N`, `current…vN`. Owner **Q50 A** (a planning check with nothing new changes no files, no claim/commit/release) and **Q51** (keep the OI-8 row) recorded in [PROGRESS](docs/plans/PROGRESS.md#next-queue). Queue now 8 rows: 1 iPhone batch · 2 U0.10 · 3 U1.2 · 4 U0.5 · 5 U0.4 · 6 U0.3 · 7 U0.6 · 8 U0.8.
- **Not done:** the approved OI-3 row deletion. Its gate (no live links to the row) failed: [`docs/benchmarks/README.md`](docs/benchmarks/README.md) line 25 still cites "pending, `OPEN_ISSUES.md` OI-3" for the PC frame-time benchmark, and [owner steps](docs/plans/pending/paddock-circuits-cup-owner-steps.md) still list OI-3.1–OI-3.4 with no queue row. Both files were outside this claim. Also stale and outside the claim: the queue copy in the [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#next-queue-adopted-2026-12-12) still shows DOC-02 as row 3.
- **Proposed (owner questions):** **Q53** OI-3 cleanup: delete the row, point the benchmarks README at OI-3.3 in the owner-steps plan, and either keep OI-3.1–OI-3.4 as owner tasks or close them as superseded by the iPhone batch. **Q54** replace the U0/U1 plan's queue copy with a link to PROGRESS (one tracker).
- **Checks:** docs only; word diff confirmed numbers-only; new relative links checked. `pnpm typecheck/test/build` not run (no code changed).
- **Unresolved:** iPhone batch; U0.10; U1.2.1 waits on a supported Unity Personal activation; OI-4 rider on the first Developer row that edits `src/`; Q53, Q54.
- **Next action:** Unity (Claude Code) does **U1.2** (`claude --agent unity`, [Next queue](docs/plans/PROGRESS.md#next-queue) row 3); Q53/Q54 go to the next planning check.

### 2026-12-13 — Claude Code (PM) — Planning check; owner Q49 (ADR-0012 note)

- **Commits:** `2911572` (claim), this commit (ADR note, PROGRESS, entry, release).
- **Completed:** Planning check since `7f6244e`: no new handoff entries, reviews or OI; queue unchanged (9 rows; rows 1–2 are owner checks). Owner **Q49 A**: dated note under the gate line of [ADR-0012](docs/adr/0012-unity-ios-baseline.md) saying that under Q47 A the U1.2 gate is the Mac build, owner install and Reviewer check, and green hosted CI stays required for U1.2.1; original wording kept. Recorded in [PROGRESS](docs/plans/PROGRESS.md#next-queue). This closes the "Not done" item of the previous entry.
- **Checks:** docs only; relative link checked. `pnpm typecheck/test/build` not run (no code changed).
- **Unresolved:** iPhone batch; U0.10; U1.2.1 waits on a supported Unity Personal activation; OI-4 rider on the first Developer row that edits `src/`.
- **Next action:** PM (Claude Code) does **DOC-02** in a new session (`claude --agent pm`, [Next queue](docs/plans/PROGRESS.md#next-queue) row 3).

### 2026-12-13 — Claude Code (PM) — Planning check; owner Q47–Q48 (U1.2 split)

- **Commits:** `d587c7b` (claim), `b60c2f0` (plans), this commit (entry, release).
- **Completed:** Planning check since Q45–Q46: only U1.1 (Codex, `73f0e51`, accepted `e729471`); no new reviews or OI. Owner **Q47 A**: [U1.2](docs/plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility) closes on the skeleton, the workflow file, an unsigned build from the owner's Mac (Q28 B fallback), owner Sideloadly install and launch, and the Reviewer secrets/licence check; green hosted CI becomes **U1.2.1** on the waiting list until a supported unattended Personal activation exists. U1.3, U1.4 and U1.6 depend on U1.2, not U1.2.1. **Q48 A**: DOC-02 runs in its own PM session. Queue order unchanged (1 iPhone batch · 2 U0.10 · 3 DOC-02 · 4 U1.2 · 5 U0.5 · 6 U0.4 · 7 U0.3 · 8 U0.6 · 9 U0.8). Recorded in [PROGRESS](docs/plans/PROGRESS.md#next-queue) and the [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#next-queue-adopted-2026-12-12).
- **Not done:** [ADR-0012](docs/adr/0012-unity-ios-baseline.md) still says "Require green CI plus both checks" for U1.2; under Q47 A that CI requirement applies to U1.2.1. Not edited (outside this claim); the U1.2 Unity turn should read it that way, or a later PM turn adds a one-line note.
- **Checks:** docs only; edits applied by exact-match script, links reuse existing anchors. `pnpm typecheck/test/build` not run (no code changed).
- **Unresolved:** iPhone batch; U0.10; U1.2.1 waits on a supported Unity Personal activation; OI-8 decided (Q11); OI-4 rider on the first Developer row that edits `src/`.
- **Next action:** PM (Claude Code) does **DOC-02** in a new session (`claude --agent pm`, [Next queue](docs/plans/PROGRESS.md#next-queue) row 3).
