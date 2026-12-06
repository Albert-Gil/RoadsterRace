# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code | 2026-12-06 | Independent review 5d053c7..694b7eb (review-only) | docs/reviews/ |

Follow the [working agreement](AGENTS.md#working-agreement-for-every-coding-agent-claude-code-chatgptcodex) to claim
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

### 2026-12-04 — Codex — Four-seat Canyon replay after batching

- The deployed `eeac5af` replay finished 4/4 and discarded 51 ms. All four clients saw a roughly 390 ms gap at ticks 936–939. The server recorded 100.319 ms wall time for step 939 with 2.847 ms thread CPU. The visible cgroup throttled in seven of eight sampled periods. [Measurements](docs/benchmarks/2026-12-03-grand-canyon-online.md#four-seat-render-replay-after-batching).
- The [isolated GitHub Actions replay](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47351341623) passed and the room closed. It used a different client host from the prior run. Four-seat playability, six-seat qualification and physical-device checks are still open.
- Next action is a matched Linux replay with and without a 15 ms / 100 ms cgroup limit to profile the bursts. This verification changed documentation only on `main`.

### 2026-12-04 — Codex — Grand Canyon catch-up transport

- `eeac5af` batches writes only during multi-step catch-up. Three matched four-client bursts cut socket writes from 50 to 12 with identical ordered WebSocket bytes. The regression covers all due frames and the final frame before Results. [Evidence](docs/benchmarks/2026-12-03-grand-canyon-online.md#websocket-catch-up-batching).
- Typecheck, both builds, focused transport and stats checks, and the three Canyon handling fixtures passed locally. The [26-job release](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47346577831), public Newport room smoke and [unsigned iOS build](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47346577868) passed. Render reports this revision and four Canyon seats.
- The Windows runner's automatic review interrupted longer checks over an unexpected external telemetry request. The full handling sweep, live dense Canyon replay and physical-device playability were not verified this turn. Run the matched four-seat replay from a runner without that egress before a Canyon six-seat trial.

### 2026-12-04 — Codex — Render stall attribution

- `abe2b9c` adds bounded `duel-stall` events with phase timing, thread CPU, overlapping GC and cgroup counter deltas. The live service reported a 15 ms / 100 ms CPU quota.
- All four dense Canyon racers finished. Three clients shared a roughly 283 ms gap around tick 139. That step used 3.74 ms of main-thread CPU across 103.45 ms wall time, with all 9 sampled cgroup periods throttled. [Evidence](docs/benchmarks/2026-12-03-grand-canyon-online.md#render-replay-with-stall-diagnostics).
- Typecheck, builds, 69 focused tests, 30 legacy fixtures, the injected-stall fixture, [Pages and public room smoke](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47340766129), and unsigned iOS CI passed. Next action is reducing peak CPU to stabilize target four-seat runs before Canyon six-seat qualification. Physical iPhone playback is pending.

### 2026-12-04 — Codex — Measured Canyon projection optimization and dense replay

- `d584071` prunes ordered road bins. Mean Canyon fixed-step cost fell 58–63% across four and six cars. The capped Windows four-seat workload used 91.56 → 67.02 CPU ms/s.
- Live dense four-seat testing finished at 59.94 Hz with 56 ms discarded clock time and one shared 350 ms snapshot gap. Both local capped six-seat runs completed. The first had a shared 297 ms gap, while the completed repeat had a 167 ms maximum. [Benchmark and traces](docs/benchmarks/2026-12-03-grand-canyon-online.md#four-dense-seats-on-render-after-ordered-bin-pruning).
- Typecheck, builds, 54 focused tests, 38,824 exact projections, 30 legacy fixtures, [Pages and public smoke](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47303696404), and unsigned iOS CI passed. Target-service concurrent and six-seat capacity and physical device playback are pending. Investigate shared server stalls next.

### 2026-12-04 — Codex — Dense drawing cutoff verified

- `1e5c87d` queues eligible full drawings for a shared server worker and starts the final window on acceptance. All four 721-point Canyon lines reached the live grid. The worker's cold first validation took about 13.4 s.
- Typecheck, builds, 62 focused tests, 30 legacy fixtures, a local delayed-worker stress case, [Pages and public room smoke](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47299093719), and unsigned iOS CI passed. Physical iPhone remains pending.
- Stopped the live race after 1.093 s of discarded clock time and verified room cleanup. [Evidence](docs/benchmarks/2026-12-03-grand-canyon-online.md#2026-12-04-drawing-cutoff-retest). Next action is profiling dense Canyon racing under the target CPU quota before B33.4 capacity qualification.

### 2026-12-04 — Codex — Grand Canyon live four-seat replay

- On live `63c3e7d`, four SDK clients finished matched compact-stroke laps at 60 Hz with zero discarded clock time. Grand Canyon used 103.11 CPU ms/s versus Newport's 40.82. [Live results](docs/benchmarks/2026-12-03-grand-canyon-online.md#2026-12-04-live-result).
- Two dense Canyon attempts failed the four-active-racer condition. One directly showed a connected seat sitting out in staging. The compact replay confirms the first countdown view loses time to synchronous processing. Investigate B35.3 before a six-seat Canyon trial.
- Confirmed live revision, caps and empty rooms after cleanup. Physical iPhone Radio and concurrent-room capacity remain unverified.

### 2026-12-03 — Codex — Radio mic prompts and Grand Canyon server cost

- `635b68d6` limits automatic mic restore to browser-reported `granted`. Confirm the return to lobby on physical iPhone Safari.
- `63c3e7d2` reduces elevated-road projection cost. Render hit its 0.15 CPU limit around the reported four-seat Canyon race and discarded up to 49.099 s of clock time per minute. Canyon room-step time fell about 30% at four and 32% at six on loopback. [Incident and measurements](docs/benchmarks/2026-12-03-grand-canyon-online.md).
- Typecheck, client/server build, 104 focused tests, isolated Radio browser test, 38,824 projection comparisons, 30 legacy fixtures, [Pages and public release smoke](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47290590103), [Render contract check](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47290590103/job/144904380584), and unsigned iOS build passed.
- Next action is the matched four-seat Canyon/Newport target-service replay. B33.4 and six-seat Canyon qualification remain open.

### 2026-12-03 — Codex — Grand Prix recap released

- `16dd5832` compares the placements. `125458f7` records owner approval for both screens. `67248592` adds the local recap and `5c72808` keeps the standings clear of the action bar in landscape.
- Typecheck, unit, production build, two-device Grand Prix, 30 legacy handling fixtures, and the results-view fixture passed. [Pages release and public room smoke](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47254070233) and the [unsigned iOS build](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47254070206) passed.
- Next action is [physical iPhone verification of the recap](docs/plans/pending/private-multiplayer-2.md#b361--recap-placement-and-skip-behavior).

### 2026-12-03 — Codex — Speed Cup, final drawing window and Home navigation released

- `24f153df` and `8a39fd78` put Speed Cup code entry first and fix portrait layout and Enter. `bb1f4ff3` records Q15. `d05f2c30` starts the shared final window. `e88f3276` standardizes Home. Verified Pages and Render revision `1cc3a98` through [release CI](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47225568080) and [public smoke](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47225568080/job/144699395729).
- Typecheck, unit tests, production and unsigned iOS builds, browser suites and 30 legacy fixtures passed. The browser suites include portrait and landscape joins and Home, the 150 ± 40 ms race, and six-device Newport. The real two-client socket test confirmed the same final-window cutoff. Physical iPhone checks remain open.
- Owner approved public six seats before Gate B. Render's configuration update briefly deployed `c191e8b`. Restored verified `b945e83` with the flag before release CI deployed `1cc3a98`. [Public health](https://roadster-race-duels.onrender.com/health) now confirms six on Newport Island and Golden Gate and four on the other offered circuits. Gate B and B26.3 evidence remain open.
- Next action: [verify the released menu and drawing flow on a physical iPhone](docs/plans/pending/private-multiplayer-2.md#b344--release-and-device-verification).

### 2026-12-03 — Codex — Private Race final drawing window

- `bb1f4ff3` records the approved Q15 rule. `d05f2c30` starts one server-owned final window on the first valid line, capped at the prior cutoff, and preserves partial completion and reconnect timing. The protocol 11 view change is additive.
- All 34 focused room-machine tests passed locally. The fixture suite uses the production timing rule. The existing software-rendered browser suite retains its test-only extended timer and the new two-client transport case checks the real five-second broadcast. Full [release checks](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47222592024) were queued at handoff. Physical iPhone remains pending.
- Next action: implement UX-13 and verify the combined release, including CUP-07 and the B35.3 transport test. Production six-seat expansion still depends on Gate B.

### 2026-12-03 — Codex — Speed Cup mobile join and lobby

- `24f153df` places Join before cup creation, fits circuit actions and standings on narrow phones, and uses the Private Race Home control in Speed Cup. `8a39fd78` handles Enter explicitly after the first phone test exposed a keyboard submission failure.
- Parsed the TypeScript and CSS. The existing counted-cup browser case passed on the first candidate. All 30 legacy fixtures passed with matching runner and source inputs. The [corrected candidate CI](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47221855544) is running typecheck, unit, build and browser release checks. Physical iPhone remains open. CUP-07 shared Home checks across the remaining menus depend on UX-13.
- Next action: record Q15 and implement B35.3. Check the corrected Speed Cup browser case before calling CUP-07 verified.

### 2026-12-03 — Codex — Gate B measurement readiness and Speed Cup readback

- [B14.1](docs/benchmarks/2026-12-03-b14-gate-a-review.md#gate-b-measurement-readiness) documents the 60 ms/s ceiling, B31 lag excess convention, quota and stall evidence. Live protocol 11 at `b945e838` reported four seats. Gate B and B26.3 remain open. No load, configuration changes or new runtime suite for this documentation turn.
- CUP-01–CUP-04 already shipped from `957658158` with follow-up `bc8b96cb`; the [Speed Cup browser spec](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47204821176/job/144614313046) passed on live build `a9d3c77`'s revision. Physical Safari acceptance is pending.
- Next action: implement the approved [CUP-05–CUP-07](docs/plans/pending/paddock-circuits-cup.md#speed-cup-mobile-usability-follow-up-owner-feedback-2026-12-03) follow-up in a separate turn.

### 2026-12-03 — Codex — Speed Cup and shared menu planning
- Commits: `63faa58`, `f6d881c`, `6f760a5`, `410d2ef` record CUP-05–CUP-07 and UX-13 in the plans and roadmap.
- Checks: documentation review only; no runtime or physical iPhone tests run.
- Next: follow the existing [Next queue](docs/plans/PROGRESS.md#next-queue); implement and verify the new tasks when scheduled.


### 2026-12-03 — Codex — B35.1 drawing guidance released

- `98a411a3d` groups the shared timer and guidance and labels the submission **Send line**. `a9d3c77f` fixes the Playwright fixture and is live on Pages. [Public smoke](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47204821176/job/144634604276) verified two clients could join and leave the live room.
- Typecheck, unit tests, production and unsigned iOS builds, browser suites and all three private-duel shards passed. Launchsite passed on retry after the first run repeatedly paused before Hop registered. All 30 legacy fixtures passed against `10625c6` using a snapshot whose runner and 46 loaded sources match the candidate.
- Next action: check the [B35.1 drawing guidance and B34.4 transitions on a physical iPhone](docs/plans/pending/private-multiplayer-2.md#b344--release-and-device-verification). Q15 remains open.

### 2026-12-03 — Codex — B34.4 desktop verification

- Verified build `3a0c1d5` against the release browser logs and passed 47 focused tests, including three timed room replays. The replayed controller matches the released server source.
- [B34.4 evidence and iPhone procedure](docs/plans/pending/private-multiplayer-2.md#b344--release-and-device-verification) record the delayed-seat timing, migration, restart, redraw and Grand Prix evidence. A separate legacy rerun was blocked by automatic review because it detected possible Visual Studio telemetry.
- Remaining check is a physical iPhone session in portrait and landscape with Radio and Reduce Motion.

### 2026-12-03 — Codex — B34.3 released

- `3a0c1d5` releases input before the visual fade, shows scores immediately, and shows pending Start drawing and Next race requests. Reduced motion skips the fades.
- Type check, unit tests, browser suites, unsigned iOS build and [Pages release and public smoke](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47177627366) passed. The local legacy check has no result because automatic review blocked its build command over possible telemetry and the execution environment is now unavailable.
- Next is [B34.4 transition verification on physical devices](docs/plans/pending/private-multiplayer-2.md#64-private-race-phase-flow-drawing-guidance-and-grand-prix-recap).

### 2026-12-03 — Codex — B34.2 released

- `b945e83` fixes own-car lag after slow render frames and repairs the Cup, Grand Prix and six-player browser checks. [Release and public smoke passed](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47162579176).
- Type check, production build, 1,343 unit tests and 30 legacy handling fixtures passed. The six-seat browser check kept six frames with at most 87 draw calls. Physical device verification remains in B34.4.
- Next action is [B34.3 phase transitions](docs/plans/pending/private-multiplayer-2.md#64-private-race-phase-flow-drawing-guidance-and-grand-prix-recap).

### 2026-12-03 — Codex — B34.2 latency release gate
- `e815fb2` records the full authoritative ability interval and exact rendered source ticks. The latency check requires an appearance on a rendered ability frame and evidence bracketing a skipped interval when the browser draws none.
- Passed typecheck, 33 playback/owner-car tests, the normal 150 ± 40 ms software-rendered browser spec and a local forced Hop blackout. The optional fast D3D11 runs hit the existing three-tick display error bound before the trace checks.
- Next action: verify the new Pages run and public smoke before B34.3.

### 2026-12-03 — Codex — B14.1 and B26.3 review
- `d1b3afc` archives 15 historical Render room traces and host evidence. [B14.1 review](docs/benchmarks/2026-12-03-b14-gate-a-review.md) corroborated protocol 10 revision `13a8bfe`. Concurrent Newport used 66.3–78.3 ms/s. The plan assumes 0.10 CPU and Render reports 0.15. One shared Golden Gate receive gap reached 261.78 ms. Gate B remains open.
- [B26.3](docs/benchmarks/2026-12-03-b26-soak-windows.md) refit reproduces +9.294 MiB/h formal fail and +0.399 MiB/h after minute 75. A future canonical checklist is ready. No new load was started.
- Next action: reconcile the quota and lag definitions and capture current health before scheduling Gate B. Verified archived blobs, links, raw gap quantiles and regressions.

### 2026-12-03 — Codex — B26.3 Windows soak evidence
- `d23a9ee` archives the raw run and records the [B26.3 review](docs/benchmarks/2026-12-03-b26-soak-windows.md). Formal RSS +9.294 MiB/h failed. From minute 75 RSS was +0.399 MiB/h, with unchanged idle resources and no backlog. Reproduced the protocol 10 local bundle. Main at test time used protocol 11, and the runners differ.
- Recomputed timestamp-bounded OLS and verified GitHub evidence and status. B26.3 acceptance remains open. Next action is owner review of the measurement protocol before any repeat. No new soak was run.

### 2026-12-03 — Codex — B34.2 pre-drawing readiness
- `c05cbcf` implements the 10-second preparation gate and full 30-second drawing window. Protocol 11 readiness opts in per seat. Late seats sit out, and failed attempts return to the lobby or previous Results for retry.
- Passed typecheck, production build, 86 focused unit/integration tests, and five browser checks including timeout, intro leave/update and a complete Grand Prix. Hosted release and physical-device verification remain pending.
- Next action: [B34.3 phase transitions](docs/plans/pending/private-multiplayer-2.md#64-private-race-phase-flow-drawing-guidance-and-grand-prix-recap).

### 2026-12-03 — Codex — B34.1 drawing timing and readiness
- `3563df7` records the [phase baseline and approved rule](docs/plans/pending/private-multiplayer-2.md#b341--measured-phase-baseline-and-approved-readiness-rule). Two local Chromium clients had about 28 s left after the intro. Owner approved up to 10 s of preparation, a two-ready-seat minimum, and a fresh 30 s drawing window.
- Passed the two-browser timing check and the separate timing replay. Planning and measurement only. Next action is B34.2 implementation.

### 2026-12-03 — Codex — Very long-term roadmap tags
- `dc29976` defers UX-07–UX-12, VEH-01–VEH-06 and GAME-01–GAME-05 to the [very long-term roadmap](docs/plans/PROGRESS.md#very-long-term-plans). B36 can use the existing podium and standings independently of UX-07.1. Verified GitHub readback. Documentation only.

### 2026-12-03 — Codex — Remaining playtest backlog
- `1fbcda3` adds 32 proposed, numbered tasks for private phase flow and drawing (B34–B35), Grand Prix recap (B36), mode discovery, vehicle variety (VEH-01–VEH-06), future gameplay and conditional contact timing. [Next queue](docs/plans/PROGRESS.md#next-queue).
- Checks: new links/anchors, task IDs and GitHub readback verified. Documentation only. Gameplay tests were not run. B32.3 still needs a physical iPhone.
- Next action when the new playtest work is scheduled: B34.1 phase/readiness baseline. Q15 needs the owner’s definition of Done before any five-second drawing rule changes.

### 2026-12-03 — Codex — Private lobby playtest follow-ups
- `dffd1e9` implements UX-03.1 lobby autosave, UX-04.1 custom-only Private Grand Prix, and B32.4 larger car previews in the [Next queue](docs/plans/PROGRESS.md#next-queue).
- Passed typecheck, production build, 80 focused tests, two-browser phone-size lobby and reconnect, a complete two-round Grand Prix, the six-player browser race at both lobby orientations, and local release smoke. Full verification and deployment are tracked in [Pages run 47068319512](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47068319512).
- Next action: after Pages serves the build, complete [B32.3 on a physical iPhone](docs/plans/pending/private-multiplayer-2.md#63-driver-car-previews-and-room-code-visibility).

### 2026-12-03 — Codex — Private driver parity plan
- `0e582ac` adds eight proposed tasks and links the [driver-parity plan](docs/plans/pending/online-prediction-refresh.md#private-driver-feel-compared-with-local-racing) in the Next queue. First deliverable is SYNC-04.3 baseline plus SYNC-01.1 zero-lead fix. Reassess before implementing SYNC-01.2–SYNC-01.5. SYNC-04.4 and SYNC-04.5 cover cost, iPhone feel and rollout. Verified task IDs, queue link and GitHub contents. Planning only. Gameplay tests were not run.

### 2026-12-03 — Codex — Private driver feel compared with local racing
- On build dd8b9c6, the two Uniou traces show 84–95 ms from press to Hop rise and 97–107 ms to the first Thrust speed increase. The room uses LocalRace. Owner rendering projects along the line and waits for confirmed flight and abilities. The 80 ms parameter targets rivals.
- A synthetic Newport practice-line replay at 60 FPS and 20 Hz snapshots used matching source blobs, one grounded car and no abilities. With immediate aligned delivery, zero lead repeatedly selected buffered playback. Keeping the grounded timeline active in the experiment reduced p95 absolute step-length error against local from 0.902 m to 0.013 m. With 50 ms RTT and uniform arrivals the current renderer measured 0.020 m. Device prevalence remains unmeasured.
- Suggested order for [SYNC-01 and SYNC-04](docs/plans/pending/online-prediction-refresh.md): cover the zero-lead boundary, then trial shared owner physics and tick-based ability reconciliation against local on real hardware. Keep the 20 Hz broadcast during comparison. Investigation only.

### 2026-12-03 — Codex — Private Room playtest tasks
- `2372ca1` records UX-03.1 lobby autosave, UX-04.1 custom Private Grand Prix setup, B32.4 larger car images, and B32.3 phone verification in the [Next queue](docs/plans/PROGRESS.md#next-queue). Next implementation item in this P2 batch is UX-03.1.

### 2026-12-03 — Codex — Speed Cup release gate
- `dd8b9c6` keeps the manual lock retry and accepts a completed deadline start in the guest browser check. The Cup test passed locally. The previous hosted latency and room capacity checks passed.
- Private Duels verification runs in three isolated shards. Await [Pages and smoke](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47037978311).

### 2026-12-03 — Codex — Fix public smoke for lobby profiles
- `30d3632` moves profile edits into the lobby and verifies the guest name reaches the host. The smoke passed against the local client and room server. Both seats left and /stats reported zero rooms.
- Next action is the [queued Pages verification](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47030933843). Deploy the verified room server if the Render hook is still unavailable.

### 2026-12-03 — Codex — Fix Private Duels release gate
- `ff7ba55` releases test rooms on consented leave and bounds rendered own-car corrections. The CI evidence showed a full test server at room creation. The low-FPS backwards motion was reproduced locally.
- Typecheck, 33 focused tests, two intro cases with a one-room server, and the 150 ± 40 ms browser race passed. Await [Pages verification and public smoke](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47029901945).

### 2026-12-02 — Codex — Private room and race setup UX
- `915f586` implements B32 and UX-01 through UX-05. UX-06 is closed because the existing attenuation meets the owner’s need.
- Typecheck and 66 room tests passed. Four local two-browser tests passed, including phone layouts, lobby updates and a complete Grand Prix. Solo random selection and format toggling passed. Next action is B32.3 on a physical iPhone after Pages deploys.

### 2026-12-02 — Codex — 20 Hz rival buffer trial
- `88799e7` adds an opt-in 80 ms base and retains per-ability frame windows. Typecheck, build, 32 focused tests and the two-browser 150 ± 40 ms comparison passed locally. The matched replay and handset protocol are in the SYNC plan. The handset adoption gate remains open.

### 2026-12-02 — Codex — Rival buffer experiment
- `fb97b41` records paired phone results and the proposed 100/80 ms trial in the SYNC plan. Planning only.

### 2026-12-02 — Codex — SYNC-04 ability timing
- `5fb60af` adds on-device Hop/Thrust timestamps and per-seat observed motion. Typecheck, 27 focused tests and the two-browser 150 ± 40 ms race with both trace downloads passed. Physical traces pending.

### 2026-12-02 — Codex — 20 Hz jitter follow-up
- `98039b4` stabilizes own-car timing, adapts remote buffering, and records optional handset motion. `408dcc5` keeps trace export available in the modal paddock. [Measurements and device check](docs/plans/pending/online-prediction-refresh.md#sync-04--checks).
- 27 focused tests and 30 handling fixtures passed. Typecheck and production build passed in the local fixture. A two-browser race at 250 ms passed including trace download. The [final Pages run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46975800068) and physical iPhone acceptance were pending at handoff.

### 2026-12-02 — Codex — Both-car jitter follow-up
- Commit: `3cd680e` records residual owner jitter on both cars and the controlled trace in [SYNC-04](docs/plans/pending/online-prediction-refresh.md#sync-04--checks). A sustained 200 ms delay step pauses both render paths; the smaller ordered jitter control pauses only the own-car lead. The physical trigger remains unknown.
- The [removal release](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46921465441) passed Private Duels, Pages and public smoke.
- Checks: exact playback and pose modules exercised in the synthetic trace. Documentation only. Next physical check is whether both cars pause on the same frame during steady driving.

### 2026-12-02 — Codex — Host removal and SYNC-04 feedback
- Commits: `b8af8f6` confirms removal from a driver card and makes it terminal with immediate seat and reconnect revocation. `1e032ca` keeps the selection tied to new arrivals.
- Checks: 74 focused tests, typecheck, production build, 30 legacy fixtures and three rejoin/removal browser cases passed. A focused browser check confirmed selection, cancellation and confirmation with six seats. The full six-device race passed the removal assertions, then hit the local drawing timeout. The full local unit run had not returned. [Pages verification](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46921465441) is pending.
- The [previous Pages release](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46870787852) succeeded on attempt 2 after the verified server was deployed through Render. The workflow deploy-hook setting still needs correction for future automatic server changes.
- Owner playtest: significantly smoother online, some jitter remains. SYNC-04 stays open pending a specific car and race moment to reproduce.

### 2026-12-02 — Codex — SYNC-04 device check ready after Pages
- The [Pages run for b9f4939](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46870787852) had 15 successful jobs and no failures when checked. Private Duels verification and publication were pending. The automatic unsigned iOS build did not include a room-server origin, so use the published site in Safari for this test.
- Pending physical check: host and join one Newport Island lap on two devices, including an iPhone. Use Auto and record its tier. Watch both cars on a straight and a bend, and through Hop, Thrust, contact and recovery. Record both build labels, iPhone/iOS, FPS and RTT if available, and where any visible jumps remain. See the [SYNC-04 acceptance](docs/plans/pending/online-prediction-refresh.md#sync-04--checks).

### 2026-12-02 — Codex — Identified the previous Pages latency failure
- The [private-duels job on ecbc433](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46864263921/job/143418290799) had 25 passing scenarios and one failure. At 150 ± 40 ms the own-car median error was 64.5 ticks versus 24.3 buffered, at 6.1 FPS. The lead fell further behind on successive rendered frames.
- The later smoothing commit `b9f4939` preserves normal travel while easing only the correction, with a low-FPS regression test. The same local latency scenario passed with 17.0 ticks versus 29.8 buffered.
- The [current Pages run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46870787852) was in progress with no failing jobs at this check. This turn inspected CI logs and made no runtime changes.

### 2026-12-02 — Codex — Smoothed Private Race playback
- Commit: `b9f4939` continuous room playback clock, coast reconciliation, own-car cross-track and flight smoothing and cached route projection. See the [SYNC plan](docs/plans/pending/online-prediction-refresh.md).
- Decision: keep 20 Hz and the existing line contract. The [local four-seat trials](docs/benchmarks/2026-12-02-private-race-motion.md) measured about 46% more snapshot traffic at 30 Hz and millimetre-scale gains from shared paths on Newport.
- Checks: typecheck, production build, 22 focused unit tests on the published files, 1,325 tests in the full run started before the last focused regression, and 30 legacy fixtures passed. The five browser latency scenarios passed at 0/50/150/250 and 150 ± 40 ms. The software browser ran below 12 FPS, so the 3-tick low-latency assertion was not exercised. [Unsigned iOS build](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46870787720) passed.
- Next: [Pages verification](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46870787852) is queued. Finish SYNC-04 on physical iPhone hardware once the build is available. B14 remains a separate capacity gate.

### 2026-12-02 — Codex — Private Race motion review
- Commit: `fe312fb` [review and reproducible traces](docs/reviews/2026-12-02-codex-race-smoothing.md), [coordinated SYNC plan](docs/plans/pending/online-prediction-refresh.md#coordinated-implementation-and-verification).
- Findings: a lasting delay increase produced 40 holds in 60 render frames on a moving straight. A late brake rewound a rival 1.47 m. Own-car lateral corrections and confirmed flight also stepped. These are code reproductions. The owner’s phone has not been traced.
- Next within SYNC: capture both rendered cars, fix clock and pose reconciliation at 20 Hz, compare shared locked path geometry, then compare snapshot rates with four seats and concurrent rooms. Existing P1/P2 order and capacity gates still apply. No production setting or runtime change this turn.
- Checks: typecheck, production build, 15 focused unit tests and 30 legacy fixtures passed. Full unit and browser/duel suites were not rerun in this documentation turn. Physical verification is pending.

### 2026-12-02 — Codex — Fixed all five Cursor review findings
- Commits: `edc0b2a` host kick and Away cleanup, `bc8b96c` Cup expiry and whole-lap resume, `961cf8a` first lead correction, `ecbc433` [review response](docs/reviews/2026-12-02-codex-cursor-handoff.md#response).
- Local checks: typecheck, 1,319 unit tests, production build and 30 legacy handling fixtures passed. The focused Chromium flow confirmed a rejected Cup lock leaves the timer visible and a retry starts the race. The full local Cup test did not return a result in this session.
- Hosted checks: [unsigned iOS build](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46864263726) passed. [Pages verification](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46864263921) was pending behind an earlier run. Physical Cup and prediction checks were not run.
- Next: verify the [Pages workflow](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46864263921) and public smoke. B14.1 remains the next capacity item.

### 2026-12-02 — Codex — Independent review of Cursor handoff
- Commit: `64a6cc1` [review and evidence](docs/reviews/2026-12-02-codex-cursor-handoff.md).
- Findings: Protocol 11 left a failing Pages assertion. A kicked Away seat can return in the next lobby. Speed Cup can lose the drawing deadline after a failed lock. Whole-lap draft continuation and the first SYNC-01 lead correction also need follow-up.
- Checks: GitHub Actions logs and three isolated code checks reviewed. The latest Pages run was pending. Full local typecheck, test, build, browser, duel and legacy suites were not run against this older, modified checkout.
- Next: resolve [findings 1 and 2](docs/reviews/2026-12-02-codex-cursor-handoff.md#findings) and verify the protocol 11 release. B14.1 evidence remains the next capacity item.

### 2026-12-02 — Cursor — SYNC-02 other cars
- Commits: `5b2a9f4` claim; `7224578` other-car coast (main).
- Completed: **SYNC-02.** Other cars still interpolate by server tick and snap on recovery. A missing snapshot coasts along the last segment for at most 50 ms (`OTHER_EXTRAPOLATE_MS`, one 20 Hz broadcast), then holds. The 100 ms buffer still advances a late or bunched packet, and a packet that arrives during the coast still moves the field. No snapshot-rate change. No physics, pace, or results change. SYNC-03–SYNC-04 not started.
- Unresolved: B14 raw Gate A. Q11 stays 9.2. B26.3 soak stays deferred. SYNC-03 rate still unmeasured.
- Checks run: `pnpm typecheck`; `pnpm exec vitest run tests/unit/duel-playback.test.ts` (5 passed). Not run: full `pnpm test`, build, duel/browser, `test:legacy`.
- Next actions: When a turn is free, take [B14.1](docs/plans/pending/private-multiplayer-2.md#remaining-reliability-and-capacity-tasks). Do not start [SYNC-03–SYNC-04](docs/plans/pending/online-prediction-refresh.md), the 4 h soak, or B32.

### 2026-12-02 — Cursor — SYNC-01 own-car lead
- Commits: `c737024` claim; `9e49cad` own-car lead (main).
- Completed: **SYNC-01.** A grounded lead the room has not reached eases onto the next pose over the existing 1.5× window. No surge, freeze, or step. Landing still takes the lead at once. Lip hold, flight pose, recovery snap, finish buffer, section search, and the 4 m lost-track rule stay. No physics, pace, or results change. SYNC-02–SYNC-04 not started.
- Unresolved: B14 raw Gate A. Q11 stays 9.2. B26.3 soak stays deferred. SYNC-03 rate still unmeasured.
- Checks run: `pnpm typecheck`; `pnpm exec vitest run tests/unit/own-car.test.ts` (10 passed). Not run: full `pnpm test`, build, duel/browser, `test:legacy`.
- Next actions: When a turn is free, take [B14.1](docs/plans/pending/private-multiplayer-2.md#remaining-reliability-and-capacity-tasks). Do not start [SYNC-02–SYNC-04](docs/plans/pending/online-prediction-refresh.md), the 4 h soak, or B32.

### 2026-12-02 — Cursor — B26.1 idle retention and non-lobby Away
- Commits: `ed60d53` claim; `72c7d80` idle cap; `083914f` Away bench; `48dd01e` record (main).
- Completed: B26.1. A connected lobby with no Away seat still closes after 15 min. An empty room, a reservation, or an Away seat closes only through `retire()`. Non-lobby Away at 300 s: drawing 3/3 (resumed in lobby), racing 3/3 (resumed in results), results 1/1. Extra results trials not required. Phone app-close is the existing 2026-12-02 OI-3 owner confirmation. Local Playwright rejoin passed before protocol 11 and was not re-run.
- In progress / not finished: 4 h B-soak, owner-deferred. Not the 50-trial Gate B Away bar.
- Unresolved: B14 raw Gate A. Q11 stays 9.2. B26.3 soak stays deferred.
- Checks run: `pnpm typecheck`; `pnpm exec vitest run tests/unit/private-duels.test.ts -t B26.1` (1 passed). Not run: full `pnpm test`, build, `test:legacy`, soak, token 200/200, WAN, SIGTERM.
- Next actions: When a turn is free, take [B14.1](docs/plans/pending/private-multiplayer-2.md#remaining-reliability-and-capacity-tasks). Do not start the 4 h soak.

### 2026-12-02 — Cursor — Private-room host kick
- Commits: `5fb5b6c` claim; `b81acdb` host kick (main).
- Completed: A private-room host can kick any other seat. Reuses `remove` → close `4002` → no reconnect, and the seat key is dropped. The host cannot kick themselves. An Away lobby seat is still freed in place. A seat with no socket is dropped now; a running car is withdrawn. `DUEL_PROTOCOL` 11. Not added to local multiplayer or public modes. No Radio, CUP, B26, or soak.
- Unresolved: B26.1 retention; B26.2/B26.3; B14 raw Gate A. Q11 stays 9.2.
- Checks run: `pnpm typecheck`; `pnpm exec vitest run tests/unit/room-machine.test.ts` (27 passed). Not run: full `pnpm test`, build, duel/browser, `test:legacy`.
- Next actions: When a turn is free, take [B26.1](docs/plans/pending/private-multiplayer-2.md#remaining-reliability-and-capacity-tasks). Do not start the 4 h soak, B32, or [SYNC-01–SYNC-04](docs/plans/pending/online-prediction-refresh.md).

### 2026-12-02 — Cursor — Speed Cup CUP-01 through CUP-04
- Commits: `9323424` claim; `9576581` Speed Cup (main).
- Completed: **CUP-01** saves an unlocked drawing as a draft (resume or draw again; it does not count). A locked line stays the one attempt; **Record this run** settles it. **CUP-02** drawing limit is 15/30/60 s, default 30. The clock starts with that drawing visit, including sector view. A usable partial is completed with the reference line and locked. An empty or unusable drawing does not count (assumption; the plan left this open). **CUP-03** player-facing name is Speed Cup. **CUP-04** new join codes are one word plus a digit; older cup ids still open.
- Unresolved: B26.1 retention; B26.2/B26.3; B14 raw Gate A. Q11 stays 9.2. iPhone Safari for this cup flow was not run.
- Checks run: `pnpm typecheck`; `pnpm test` (1314); `pnpm build`. Not run: duel/browser, `test:legacy`, physical Safari.
- Next actions: When a turn is free, take [B26.1](docs/plans/pending/private-multiplayer-2.md#remaining-reliability-and-capacity-tasks). Do not start the 4 h soak, B32, or [SYNC-01–SYNC-04](docs/plans/pending/online-prediction-refresh.md).

### 2026-12-02 — Cursor — Speed Cup before prediction in the Next queue
- Commits: `6a99828` claim; `5403356` queue order (main).
- Completed: Owner order 2026-12-02 (America/Los_Angeles): remaining P1, then P2, then Speed Cup, then SYNC. **CUP-03** renames Weekend Cup to Speed Cup. **CUP-04** makes join codes one everyday word plus a digit, like private-race codes. SYNC-01–SYNC-04 stay approved, not in progress, and not assigned. Neither was implemented.
- Unresolved: B26.1 retention; B26.2/B26.3; B14 raw Gate A. Q11 stays 9.2. Soak remains owner-deferred.
- Checks run: none (docs only). Not run: typecheck, unit, build, duel/browser, `test:legacy`.
- Next actions: When a turn is free, take remaining P1 at [B26.1](docs/plans/pending/private-multiplayer-2.md#remaining-reliability-and-capacity-tasks). Do not implement [CUP-03/CUP-04](docs/plans/pending/paddock-circuits-cup.md#cup-03-speed-cup-name) or [SYNC-01–SYNC-04](docs/plans/pending/online-prediction-refresh.md) yet, and do not start the 4 h soak.

### 2026-12-02 — Cursor — Public Radio health is livekit
- Commits: `9e8b411` claim; `911d6e8` health correction (main).
- Completed: Corrected the handoff and Radio status docs that still said public `/health.voice` was off. Rechecked `https://roadster-race-duels.onrender.com/health` before writing: `voice` `livekit`, revision `eb9fc7e`, `maxSeats` 4. No secrets in git. No P1 and no netcode.
- Findings: The `a43a096` deploy had reported `off` before the dashboard Cloud credentials were active. The later reading is `livekit` (verified).
- Unresolved: B26.1 retention; B26.2/B26.3; B14 raw Gate A; public GP and six-seat flags. SYNC-03 is approved and not in progress. Q11 stays 9.2.
- Checks run: public `/health` only. Not run: typecheck, unit, build, duel/browser (docs only).
- Next actions: When a turn is free, the open engineering item is [B26.1](docs/plans/pending/private-multiplayer-2.md#remaining-reliability-and-capacity-tasks). Do not start the 4 h soak, B32, Speed Cup, or SYNC-01–SYNC-04.

### 2026-12-02 — Cursor — Q11 keep 9.2; prediction plan approved
- Commits: `05de2ac` claim; `bfbadc9` decisions (main).
- Completed: Q11 decided (owner 2026-12-02, America/Los_Angeles): keep `DUEL_CAPACITY` 9.2 and watch `/stats` `behindMs`. Do not set it to 6. No Render change. [Online prediction plan](docs/plans/pending/online-prediction-refresh.md) is **approved, not in progress**. No netcode.
- Unresolved: SYNC-03 rate still unmeasured; B26.1 retention; B26.2/B26.3; B14 raw Gate A. Soak, B32 and Speed Cup not started. Public Radio health was corrected after this entry.
- Checks run: none (docs only). Not run: typecheck, unit, build, duel/browser, `test:legacy`.
- Next actions: Do not implement [SYNC-01–SYNC-04](docs/plans/pending/online-prediction-refresh.md) yet. When a turn is free, the open engineering item is [B26.1](docs/plans/pending/private-multiplayer-2.md#remaining-reliability-and-capacity-tasks). Do not set `DUEL_CAPACITY` to 6, and do not start the 4 h soak, B32, or Speed Cup.

### 2026-12-02 — Cursor — Online jumpiness plan; Q11 unchanged
- Commits: `b694af2` claim; `f649709` plan and status (main).
- Completed: Recorded the owner's 2026-12-02 (America/Los_Angeles) OI-3 pass. Online jumpiness is trajectory prediction and low server refresh, not client FPS. Auto may step down but not below Low; iPhones must still choose Medium or higher. No graphics-tier retune. Proposed [online-prediction-refresh.md](docs/plans/pending/online-prediction-refresh.md) (SYNC-01–SYNC-04). Not approved for code.
- Findings: Q11 was not changed. The written question still offers `DUEL_CAPACITY=6` or keep the default 9.2 and watch `/stats` `behindMs`. No written decision names a new limit, so none was invented. Current setting remains 9.2 Newport-rooms.
- Unresolved: Q11; SYNC-03 snapshot rate (30 Hz is the first candidate to measure, not a decision); B26.1 retention; B26.2/B26.3; B14 raw Gate A. Soak, B32 and Speed Cup were not started. Public `/health.voice` was `off` at this entry; the later recheck is `livekit`.
- Checks run: none (docs only). Not run: typecheck, unit, build, duel/browser, `test:legacy`.
- Next actions: Owner writes the Q11 choice in [plan §16](docs/plans/pending/private-multiplayer-2.md#16-owner-decisions-2026-11-28-and-remaining-approval) and says whether [the prediction plan](docs/plans/pending/online-prediction-refresh.md) is approved for code. Do not start the 4 h soak, B32, or Speed Cup.

### 2026-12-02 — Cursor — B25.3 public Radio flag
- Commits: `a43a096` claim; `9d168af` docs and `render.yaml` (main).
- Completed: Owner confirmed remaining B25.1 (Single Race cutoff, Grand Prix cutoff, installed app) and approved B25.3. Public service `roadster-race-duels` `VOICE_PROVIDER` set to `livekit`. `render.yaml` records that non-secret flag. LiveKit URL, API key and secret were not written to git.
- Findings: Env deploy `dep-dc7svqrlkjfs73bk8dj0` (revision `a43a096`) first reported `voice: off`. Later recheck of the same URL reported `voice: livekit` on revision `eb9fc7e`, `maxSeats` 4.
- Unresolved: B26.1 retention, B26.2/B26.3, B14 raw Gate A, public GP and six-seat flags. OI-3 later passed. Public Radio credentials are no longer outstanding.
- Checks run: public and staging `/health` after the env deploy. Not run: typecheck, unit, build, duel/browser (no application code change). P1 not started.
- Next actions: Superseded by the public health recheck (`voice: livekit` on `eb9fc7e`). Do not start the 4 h soak or B32.

### 2026-12-02 — Cursor — B24.1 revised pass and B25.1 Safari passes
- Commits: `1a6c8d5` claim; `e44b812` docs (main).
- Completed: Owner revised B24.1 to HTTP 200 `DeleteRoom` + unused/departed revocation acks; cited `cffd014` / CI 46830913381 as meeting it (under-1 s gate dropped). Recorded B25.1 Safari Bluetooth, cellular, and drawing voice-cut passes. Public Radio left off.
- In progress / not finished: B25.1 Single Race + Grand Prix cutoff and installed-app; B25.3 owner release decision. B26.1 retention fix deferred (not in this docs turn).
- Findings: LiveKit offers no cross-region timing guarantee; measured unused-grant acks 1,390–1,434 ms remain valid evidence under the revised gate (verified from existing staging record).
- Unresolved: remaining B25.1 device cases; B25.3; OI-3 hardware; B14 raw Gate A evidence; B26.2/B26.3.
- Checks run: docs-only review of tip evidence; not run: typecheck, unit, build, duel/browser (no code change).
- Next actions: owner finishes [B25.1 Single/GP + installed-app](docs/PRIVATE_DUELS.md#remaining-radio-release-tasks), then B25.3; agents may take P1 B26.1 retention next if free.

### 2026-12-01 — Codex — B25.1 Drawing cutoff and device staging
- Commit: `c714fd1` records the owner's drawing cutoff pass with the race format unspecified and links the staging setup.
- Checks: verified live deploys for the Safari site and room service in Render. Browser and local GitHub access were unavailable, so the staging iOS workflow was not dispatched and health was not verified. Runtime suites were not run for this documentation change.
- Next: finish the [B25.1 checks](docs/PRIVATE_DUELS.md#remaining-radio-release-tasks) on Safari and the installed app. B24.1 and B25.3 still gate public activation.

### 2026-12-01 — Codex — B24.1 LiveKit timing and B25.1 device checks
- Commit: `41672ce` records the provider timing constraint and updates the release status.
- B24.1 remains blocked. LiveKit documents the explicit cutoff and offers no cross-region timing guarantee. The staging acknowledgements exceeded 1 s. [Evidence](docs/benchmarks/2026-12-01-b-voice-staging.md#b241-provider-revocation-acknowledgements).
- Checks: provider guidance and published documentation diff verified. No runtime changes. Typecheck, unit, build, duel and staging suites were not run in this docs-only turn because the Windows environment disconnected.
- Next: owner completes the remaining [B25.1 physical checks](docs/PRIVATE_DUELS.md#remaining-radio-release-tasks). Public activation stays gated by B24.1 and B25.3.

### 2026-12-01 — Codex — P0 Radio staging and usage efficiency
- Start: [P0 release tasks](docs/PRIVATE_DUELS.md#remaining-radio-release-tasks).
- Commits: `1771499` B25.2 isolated LiveKit check, `cffd014` B24.1 acknowledgement run, `90e68ca` evidence, restore wiring, and usage rule.
- Checks: both typechecks and targeted staging jobs passed. B25.2 passed; B24.1 missed the timing gate (1,390–1,434 ms). Owner confirmed three Safari cases. Staging restored live. Full suites and remaining devices not run.
- Next: obtain B24.1 provider timing guidance and complete the open B25.1 hardware cases before B25.3.

### 2026-12-01 — Codex — B25.2 outage regression and task IDs
- Start: [numbered roadmap](docs/plans/PROGRESS.md#next-queue); [B25.2 release checks](docs/PRIVATE_DUELS.md#remaining-radio-release-tasks).
- Commits: `0c70459` isolated outage test, `a6def3f` task ID requirement and short-term IDs, `c9449a3` evidence, active-plan IDs and workflow restore.
- Checks: [CI](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46828852865) passed typecheck, 19 focused tests and one browser case. Full suite, standard build, live-provider outage and remaining hardware cases not run.
- Next: collect live B25.2 evidence in the isolated environment and record remaining Radio checks by task ID.


### 2026-12-01 — Codex — Expired Rejoin and short-term task breakdown
- Start: [short-term queue](docs/plans/PROGRESS.md#next-queue); [Radio checks](docs/PRIVATE_DUELS.md#remaining-radio-release-tasks) remain first.
- Commits: `4b556a8` expired Rejoin, `8b8d922` UX-01/02, `385cee5` P0–P2 task breakdown, `ca575db` workflow/checklist cleanup.
- Checks: Typecheck, focused units and two [rejoin browser cases](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46827512768) passed. Full suite and hosted Rejoin deploy pending. Owner confirmed mic behavior works.
- Next: finish the remaining isolated Radio release evidence; keep rollout flags gated.



### 2026-12-01 — Codex — Restore Radio mic choice per seat
- Start: [Radio checklist](docs/PRIVATE_DUELS.md#roadster-radio). Run `pnpm exec vitest run tests/unit/radio.test.ts tests/unit/held-seat.test.ts`.
- Commits: `cbf455e` client/plan; `6388778` and `1c5d439` hosted smoke harness; `3aad143` docs/manual workflow; `0730fdf` smoke teardown.
- Checks: 11 focused tests and [two-player staged Chromium check](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46825721439/attempts/2) passed. Cleared staging rooms on request. Full suite and physical Safari pending.
- Next: physical Safari/iPhone, unused/departed-grant and outage evidence. Public Radio stays off.




### 2026-12-01 — Codex — Independent reviews and Radio DeleteRoom restage
- Start: [Radio evidence and device checklist](docs/PRIVATE_DUELS.md#roadster-radio). Connected command `node --experimental-transform-types tools/duel-audit/bench-radio.mjs --connected-only` needs eight-seat staging.
- Commits: `48d3fcc` cutoff measurement, `ba166ba` review/responses, `4d434c0` manual workflow, `8e2f99a` evidence.
- Checks: hosted Radio 8/8, 155 ms drawing and 560 ms Restart, zero subscriptions; staging four-seat restore live. Audited existing B26/Pages records; no repeats.
- Next: provider-confirmed unused-grant cutoff <1 s, departed grant, physical Safari/iPhone and outage; public Radio off. Then OI-3 retention finding and B14 raw evidence. Soak remains deferred.




