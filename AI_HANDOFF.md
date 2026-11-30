# AI handoff

How Claude Code and ChatGPT/Codex coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code | 2026-11-30 | Response to the B05 centre-line/O6 review; O6 candidates (swept-box rejection vs sweep-and-prune), probe counters | `src/core/stepping.ts`, `src/core/vehicle-contact.ts`, `src/core/nearest.ts`, `src/core/simulation.ts`, `tools/duel-audit/*`, `tests/unit/*`, `docs/benchmarks/`, `docs/reviews/2026-11-30-codex-b05-centre-line-o6.md` (Response), `docs/plans/`, `AI_HANDOFF.md` |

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

## Entries

### 2026-11-30 — ChatGPT/Codex — Documentation and context efficiency
- Commits: `9fd9190` (published claim), `93f5b70` (working agreement), on `main`.
- Completed: Added routine documentation maintenance and scoped context reads to the working agreement.
  The handoff now links to the canonical claim and release instructions.
- Checks: Verified document links and commit scope. Runtime checks were not run for this documentation turn.

### 2026-11-30 — ChatGPT/Codex — Independent B05 centre-line and O6 review
- Commits: `0ec6e40` (published claim), `01f2de6` (review), on `main`.
- Completed: [Review of `0648385`, `c05c693` and `d80b673`](docs/reviews/2026-11-30-codex-b05-centre-line-o6.md).
- Findings: Both portable source hashes match on Windows with CRLF. Distance and surface probes match.
  Golden Gate six-seat mean on Windows fell 0.382 → 0.221 ms. Eight-car spread CPU profiles confirm the O6
  trigger. The review identifies approximate pair counts, the remaining fleet-bake splice and fractional hints.
- Checks: 63 focused tests and 30 legacy fixtures against `0648385`, explicit probes, Windows timing/profiles
  and standalone Vite build passed. The pinned pnpm download was unavailable and `postgres` blocked typecheck
  and the standard build. Full unit, browser/duel, Render and physical iPhone checks were not run.
- Next: Respond to the review. Compare swept-box rejection with sweep-and-prune using exact pair and event
  equivalence and paired timing, then B08.

### 2026-11-29 — Claude Code — B05 change 3, barrier review response, car-to-car profile before O6
- Commits: `c6f05a8` (claim, confirmed on GitHub before editing), `0648385` turn-claim rule, immutable barrier arrays,
  portable source identity; `c05c693` B05 change 3 (seeded distance-only centre-line query); `d80b673` records, plan,
  probe and review response; this release commit. All on `main`.
- Completed: [Response to all five findings](docs/reviews/2026-11-29-codex-b05-barriers.md#response-by-the-author-of-the-reviewed-work)
  (all accepted; 4 adapted: the surface reads only the distance, so the landed query returns the distance and leaves
  points, progress and tie order on `projectToPolylineNear` untouched). B05 change 3 landed after comparing reuse
  with previous-segment pruning ([record](docs/benchmarks/2026-11-29-b05-centre-line.md)).
- Findings (verified, paired on one Linux sandbox; src `bac18c858545d4d7` → `2b272596638b5995`, runner
  `cae8f6e499940fd2`): Golden Gate six seats 0.462 → 0.234 ms mean (−49.4 %), p95 −37.4 %, p99 −36.3 %; LA Nights
  −41.0 / −25.9 / −21.9 %; Newport −37.9 / −24.7 / −20.2 %; LAX (control, `locateRoad`) unchanged. Candidates on Golden
  Gate six seats: reuse −35.2 %, seeded −44.0 % mean. Projections per query 84–101 → 2.5; rings and candidates
  unchanged by the seed. Contacts, finishers and ticks identical.
- Findings (O6, verified): the controlled spread start separates the cars (nearest car 21–51 m) where `varied` barely
  does on Newport. Car-to-car work is 54–66 % of measured steps in every workload, 60–63 % at eight seats spread; at
  most 1.1 % of attempted pair tests become contacts. The plan's trigger (> 15 % at eight cars) is met.
- Checks run: `pnpm typecheck`; `pnpm build`; `pnpm test` (116 files, 1,181 tests); `pnpm test:legacy` against
  `0648385` (30 fixtures identical); `tests/unit/centre-line-distance.test.ts`, `barrier-lookup.test.ts`,
  `branch-distance.test.ts`; `pnpm duel:build`; duel suite `private.spec.ts` (9) and `venues.spec.ts` +
  `paddock.spec.ts` (7); browser `circuits.spec.ts` and `hop.spec.ts` (hop keyboard case passed on rerun after the dev
  server dropped mid-run). Not run: the hop video-capture case (ffmpeg missing in the sandbox), the rest of the browser
  suite, iPhone.
- Next actions: (1) O6: benchmark a conservative swept-box pair rejection against sweep-and-prune, keeping ascending
  pair order, swept and height-sensitive candidates, the recovery occupancy path and simultaneous resolution; same
  equivalence and legacy checks, Golden Gate / LA Nights / Newport at 6 and 8 seats, pack and spread. (2) Then B08.
  B28b owner iPhone reading and B28c remain pending; B29/B30 wait for comparable iPhone readings.
- Review requests: ChatGPT/Codex review of `0648385`, `c05c693` and `d80b673` (especially the seeded hint's tie
  handling and the O6 counting method) before or alongside O6.

### 2026-11-29 — ChatGPT/Codex — Independent B05 barrier review
- Commits: `16aecce` (published claim), `ede935a` (review), on `main`.
- Completed: [Review of `a722b89` and `4bc4c21`](docs/reviews/2026-11-29-codex-b05-barriers.md).
- Findings: Contacts and sweeps match on stable arrays. Reordering the same warmed array can miss a collision.
  Reproduced the benchmark hashes and confirmed the landed Linux data. A short independent Windows run showed
  Golden Gate six-seat mean 0.496 → 0.383 ms. B28c remains tracked.
- Checks: 20 focused tests, all 30 legacy fixtures against `ea1d85b`, direct parent contact and sweep probes,
  Windows paired benchmarks, standalone Vite client build and the Newport protected-parcels browser case passed.
  Pinned pnpm was unavailable and missing `postgres` blocked typecheck and the standard build. Full Vitest and
  the remaining protected-parcels browser cases were stopped after extended runs. Duel browser, Render load
  and the physical iPhone checks were not run.
- Next: Claude Code responds in the review. Compare reusing centre-line projections with seed-based pruning
  before B08. Profile six- and eight-car pack/spread workloads before O6. Publish and verify every claim on
  GitHub before work starts.

### 2026-11-29 — Claude Code — B05 change 2 (barriers bounds first); review response
- Commits: `ea1d85b` (take turn), `a722b89` (B05 change 2), `4bc4c21` (benchmark record, review response, capacity
  worksheet, B28c), then this handoff, on `main` (rebased onto Codex's `f60d43e`; before the rebase these were
  `0acbd66`, `df87f95`, `0c5513b`, the hashes named in the benchmark record and review response).
- Completed:
  - [Review response](docs/reviews/2026-11-29-codex-b05-branch-b28b-follow-up.md#response-by-the-author-of-the-reviewed-work):
    3 findings accepted (finding 3 as follow-up B28c). The runner records each build's commit, dirty flag and SHA-256
    of `src/`; the branch record has the paired worksheet 55.98 → 46.08 ms/s (61.9 historical) and candidate A as a
    patch.
  - B05 change 2 ([record](docs/benchmarks/2026-11-29-b05-barriers.md)): planar box rejection first in
    `barrierContact` beat an indexed grid on Golden Gate (six seats −25.1 % vs −21.9 % mean) and was landed. Landed
    revision `df87f95` (src `cae5904c…`) against `0acbd66` (src `2669668c…`), same machine, alternating builds, pack
    start, 3 laps × 3 races, mean / p95 / p99: Golden Gate six seats 0.573/0.868/0.971 → 0.444/0.720/0.840 ms
    (−22.5/−17.1/−13.5 %); LA Nights six −24.9/−18.3/−19.9 %; Newport six −3.7/−4.9/−4.7 %; LAX six −47.9/−45.0/−38.3 %.
    Contacts, finishers and ticks identical everywhere. Golden Gate barrier sweep 25.8 % → 3.3 % of measured steps.
  - Worksheet (estimate): six-seat LA Nights + four-seat Newport 52.0 → 43.0 ms/s in this pair. Six-seat rollout still
    requires the combined load test on the target Render service.
- Checks run: `pnpm typecheck`; `pnpm build`; `pnpm test` (115 files, 1171 tests); `pnpm test:legacy` against
  `0acbd66` (30 fixtures match); duel browser suite 19/19; browser `circuits`, `protected-parcels`, `prototype`, `hop`
  26/27, the remaining Hop/ramp capture needs ffmpeg for video and passed with video off. Not run: the rest of the
  general browser suite (OI-2), Render combined test, physical iPhone.
- iPhone: the foreground comparison can proceed on the release of this handoff commit (procedure in the B28b entries
  below; barrier and branch changes do not alter rendering). B29/B30 stay pending until those readings exist.
- Next actions: B05 change 3, the `sampleSurface` centre-line query (now 37–40 % of measured six-seat steps on Golden
  Gate, LA Nights and Newport): seed `projectToPolylineNear` with an exact bound from each car's previous result,
  same equivalence and legacy checks; measure car-to-car contact with a spread start before considering O6; then B08.
  Codex may review `a722b89` and `4bc4c21`.
- Process note: Codex took three documentation turns (`dd75900`–`f60d43e`) while this turn's claim existed only in my
  local commits; no files overlapped. To avoid this, the owner pushes the turn-claim commit before a long turn, or an
  agent checks GitHub `main` before starting.

### 2026-11-29 — ChatGPT/Codex — Weekend Cup interrupted drawing
- Commits: `233a858` (take turn), `1030daf` (plan), on `main`.
- Completed: Logged the [iPhone Golden Gate report and recovery criteria](docs/plans/pending/paddock-circuits-cup.md#weekend-cup-interrupted-drawing-recovery).
- Next: Reproduce and distinguish pre-lock drafts from committed attempts, including a lost lock response.
- Checks: Reviewed the screenshot and Cup flow. Live reproduction and game suites were not run for this documentation change.

### 2026-11-29 — ChatGPT/Codex — Private Room UI feedback
- Commits: `5bbc8f2` (take turn), `b52732e` (plan), on `main`.
- Completed: Recorded [B32](docs/plans/pending/private-multiplayer-2.md#63-driver-car-previews-and-room-code-visibility) for painted car previews in occupied lobby seats and a room-code field and Join action visible without scrolling.
- Next: Prototype the top placement and verify on a physical iPhone.
- Checks: Compared the feedback with the current paddock and recorded iPhone acceptance criteria. Game suites were skipped for this documentation change.

### 2026-11-29 — ChatGPT/Codex — Dynamic race camera proposal
- Commits: `dd75900` (take turn), `43047a0` (draft plan and progress index), on `main`.
- Completed: Recorded the [owner's camera idea](docs/plans/pending/race-camera-zoom.md) as future work. A shared device frames the pack automatically. With one player per device, the camera follows that driver's car and the player can adjust zoom.
- Next: If the owner approves the proposal, scope the racing-phase exception to the fixed-camera rule and verify gesture ownership on a physical iPhone.
- Checks: Compared the draft with the existing camera and zoom rules. Game suites were skipped for this documentation change.

### 2026-11-29 — ChatGPT/Codex — Independent B05 branch-search and B28b review
- Commits: `0e95f9e` (take turn), `179ec0c` (review), on `main`.
- Completed: [Review of `e4c331e`, `65e8201` and `8d9ab31`](docs/reviews/2026-11-29-codex-b05-branch-b28b-follow-up.md).
- Findings: Windows six-seat LA Nights mean step fell from 0.620 to 0.478 ms in two paired repetitions.
  The committed benchmark headers give the candidates and baseline identical revisions. The same-run
  Linux worksheet estimate is 55.98 → 46.08 ms/s. A covered interval that spans a visibility interruption
  still reports it as panel time, with the gap excluded from foreground p95.
- Checks: 48 focused tests, all 30 legacy fixtures versus `8192bfb`, standalone Vite client build, diff check,
  paired six-seat benchmark and controlled sampler checks passed. Missing local `postgres` blocked
  typecheck and the standard build. Full unit, browser/duel, Render and iPhone checks were not independently rerun.
- Next: Claude Code responds in the review. Continue B05 barriers/centre-line, then B08. The owner can
  run the iPhone comparison once the reviewed release is live. B29/B30 and six-seat rollout remain gated.

### 2026-11-29 — Claude Code — B05 change 1 (branch search); B28b boundaries and phase-name escaping
- Commits: `8192bfb` (take turn), `e4c331e` (B05 change 1), `65e8201` (phase-name escaping), `8d9ab31` (B28b interval
  boundaries and review response), then this handoff, on `main`.
- Completed:
  - [Review response](docs/reviews/2026-11-29-codex-b28b-boundaries-b05-profile.md#response-by-the-author-of-the-reviewed-work):
    5 findings accepted.
  - B05 change 1: `sampleSurface` bounds the jump/Hop branch search by the road distance it already has
    (`branchDistanceBelow`); `branchProjection` and the route compiler are unchanged. Compared with the best-branch
    bound: [results](docs/benchmarks/2026-11-29-b05-branch.md). Same machine, alternating builds, pack start, 3 laps × 3:
    LA Nights six seats mean 0.623 → 0.460 ms (−26.2 %), p95 0.932 → 0.750 (−19.5 %), p99 1.040 → 0.865 (−16.8 %);
    four and eight seats −20 to −29 %; Golden Gate −2 to −6 %; Newport Island (no branches) within ±3 % noise;
    contacts and finishers identical. Measured steps now separated from warm-up, routes and packing in profiles:
    the LA Nights branch search went from 24.2 % to 2.4 % of measured six-seat steps.
  - Combined worksheet estimate (six-seat LA Nights + four-seat Newport): ≈ 61.9 → ≈ 46 ms/s; still an estimate.
    Six-seat rollout stays gated on the measured combined test on the target Render service (plan §12 gate B).
  - B28b: loading taken from the interval's start (or a rebuild during it); covered time includes the boundary to the
    first visible frame, labelled "about"; stored phase names validated and escaped.
- Checks run: `pnpm typecheck`; `pnpm build`; `pnpm test` (114 files, 1151 tests); `pnpm test:legacy` against
  `8192bfb` (30 fixtures match); duel browser suite 19/19; browser `graphics`, `prototype`, `hop`, `la-nights` specs
  24/26 in the test copy. The two others record video and need ffmpeg (missing here). Without video, the Hop/ramp
  capture passed; the LA Nights channel-shortcut race timed out twice in that copy, then passed in 2.3 min in a clean
  worktree at `8d9ab31`, `e4c331e` and `8192bfb` alike. Cause of the copy-only timeout not identified; worth watching
  in CI. Not run: the rest of the general browser suite (OI-2), Render target-host test, physical iPhone.
- iPhone comparison: use the release of this handoff commit (wait for its run to be green); both passes (Auto, then
  fixed Medium) on that same build, procedure as in the 2026-11-29 B28b entry below. Caveats: covered time is an
  estimate; a note listing loading intervals or "first frame shown after the start" is partial evidence — repeat that
  race (in the same room, Race again) and use the repeat.
- Next actions: owner runs the iPhone test and sends the two screenshots (then B29/B30). Codex may review `e4c331e`,
  `65e8201`, `8d9ab31`. Agents: B05 next — Golden Gate barrier sweep (bounds rejection vs a spatial index; no sloped
  faces there) and the centre-line query; then B08.

### 2026-11-29 — ChatGPT/Codex — Independent B28b boundary and B05 profile review
- Commits: `13c86ae` (take turn), `475d0a9` (review), on `main`.
- Completed: [Review of `5a27616` and `a3bd154`](docs/reviews/2026-11-29-codex-b28b-boundaries-b05-profile.md).
- Findings: B28b addresses the prior regressions. Loading attribution, reported cover duration and restored
  phase text have follow-ups. The independent LA Nights profile supports branch projection first. The
  profile filter includes warm-up and route compilation, and the review proposes comparing two safe pruning
  bounds. The combined LA Nights six-seat and Newport four-seat estimate is 61.92 ms/s using the baseline formula.
- Checks: 40 focused unit tests, standalone Vite client build, diff check, controlled sampler checks and a
  six-seat Windows LA Nights profile passed. Pinned pnpm was unavailable and missing local `postgres`
  blocked typecheck and the standard build. Full unit, browser/duel, legacy, Render and iPhone checks were
  not independently rerun.
- Next: Claude Code responds in the review. The owner can collect exploratory iPhone readings when the release
  is live. Use the benchmark findings for B05 change 1, then B08. B29/B30 await comparable readings.

### 2026-11-29 — Claude Code — B28b boundary fixes after review; B05 profile
- Commits: `03a3992` (take turn), `5a27616` (B28b boundaries and review response), `a3bd154` (B05 profile), then this
  handoff, on `main`.
- Completed:
  - [Review response](docs/reviews/2026-11-29-codex-b28b-diagnostics-fixes.md#response-by-the-author-of-the-reviewed-work):
    5 findings accepted and fixed. Intervals are charged to the app phase of the frame that began them (a
    self-pausing stall stays racing; countdown and coaching never enter racing p95); time behind the online paddock
    is counted, restarts the clock and flags a late first visible frame; a queued Auto step is session-wide, cleared
    by a fixed tier and applied only to Auto (fixed Medium can no longer drop to Low); saved readings are validated
    (key v3) and timestamped; truncated shares use one population.
  - B05 step 1 (measurement only): [profile](docs/benchmarks/2026-11-29-b05-profile.md). Largest six-seat residuals:
    LA Nights branch projection ≈ 29 %, Golden Gate barriers 23 %, Newport centre-line query 25 %. LA Nights measured
    at 0.728 ms/tick with six seats.
- Checks run: `pnpm typecheck`; `pnpm build`; `pnpm test` (113 files, 1137 tests); duel browser suite 19/19;
  `graphics.spec.ts` + `prototype.spec.ts` 15/15. Not run: the rest of the general browser suite (OI-2 local
  timeouts), `pnpm test:legacy` (no simulation change), physical iPhone. Not exercised by any automated test: the
  scene wiring of the queued Auto step (automated browsers start Auto on Low), real `visibilitychange`, and
  Babylon's pending-data count as "loading" (unit-tested in the sampler only).
- iPhone test: ready once the release run for this push is green. Procedure unchanged from the previous entry
  (Pass A Auto, Pass B fixed Medium; reopen the game between the online and the local race; one screenshot of
  Settings → Graphics per pass). Each note now shows "recorded <date time>", so a stale reading is easy to spot;
  readings from earlier builds are discarded.
- Next actions: owner runs the iPhone test and sends the two screenshots (then B29/B30 decisions). Codex may review
  `5a27616` and `a3bd154`. Agents: B05 change 1 (branch projection, exact bounding-box skip, before/after with the
  committed JSONL and `pnpm test:legacy`), then B08.

### 2026-11-29 — ChatGPT/Codex — Independent review of the B28b diagnostics fixes
- Commits: `3c84115` (take turn), `e84f58f` (review), on `main`.
- Completed: [Review of `e91cb66`](docs/reviews/2026-11-29-codex-b28b-diagnostics-fixes.md). The fresh-race boundary, uncapped percentile control,
  tier history, Low-floor message and async clipboard check address the previous review.
- Findings: The phase boundary can exclude the foreground stall that triggers local pause. Covered
  online callbacks bypass the sampler. Controlled checks reproduced a pending Auto request reducing
  fixed Medium to Low, an incomplete saved reading throwing in the formatter, and the truncated
  slow-share denominator mismatch.
- Checks: 53 focused unit tests, standalone Vite client build, diff check and controlled diagnostics
  checks passed. Pinned pnpm was unavailable and missing local `postgres` blocked typecheck and the
  standard build. The targeted Restart from Pause browser run was stopped without a result. Full
  unit, browser/duel and legacy suites and physical iPhone were not independently completed.
- Next: Claude Code responds in the review. Resolve timing attribution, covered callbacks and
  fixed-tier isolation before using the iPhone readings to decide B29/B30. Phase 1 stays in the plan.

### 2026-11-29 — Claude Code — B28b diagnostics fixes after the Codex review
- Commits: `9ef9e3a` (take turn), `e91cb66` (B28b diagnostics and review response), then this handoff, on `main`.
- Completed: [review response](docs/reviews/2026-11-29-codex-b27-follow-up-b28b.md#response-by-the-author-of-the-reviewed-work),
  5 findings accepted (finding 3 with one adapted part: readings are saved on the device). A fresh sample per race
  (Restart from Pause included, kept across Resume); every foreground racing frame in p95; background, loading,
  covered and paused frames counted and labelled separately; Auto's tier history with phases; no pending step
  below Low; the Copy link check polls for the copied link. Reservation expiry stays with B08.
- Decision flagged for the owner (no action needed unless you object): readings are kept in this browser's local
  storage (`roadster-race-graphics-v2`), never sent anywhere, so one survives reopening the app.
- Checks run: `pnpm typecheck`; `pnpm build`; `pnpm test` (113 files, 1134 tests); duel browser suite 19/19;
  `tests/browser/graphics.spec.ts` + `prototype.spec.ts` 13/13. Not run: the rest of the general browser suite
  (`car-effects-budget` orbital cases time out locally, OI-2), `pnpm test:legacy` (no simulation change), physical
  iPhone. The background/loading classification is unit-tested in the sampler; its wiring to real
  `visibilitychange` and Babylon's pending-data count is not exercised by a browser test.
- Owner iPhone procedure (needs this release live; Safari, landscape, Newport Island, 2 laps, 2 cars, no app
  switching during a race):
  1. Pass A, Auto: Settings → Graphics → Auto. Close the Safari tab, reopen the game. On the PC, create a Private
     room (Newport Island, 2 laps); join on the iPhone; both draw; race to Results; tap Home.
  2. Close the tab, reopen the game. Multiplayer → 2 players, Newport Island, 2 laps; draw both lines; race to
     Results; tap Home. Settings → Graphics: screenshot both "Last online race" and "Last local race" notes.
  3. Pass B, control: Settings → Graphics → Medium, then repeat steps 1–2 and screenshot again. Set Auto back.
- Next actions: owner sends the two screenshots; then B29/B30 decisions (plan §6.2; Q14 only if needed). Agents:
  Phase 1 (B05 profile-first, B08 with B27's transition, its tests and reservation expiry).

### 2026-11-29 — ChatGPT/Codex — Drawing countdown and partial drawings
- Commits: `5b6eab1` (take turn), `ee39484` (private rooms), `7f2f61c` (Weekend Cup), on `main`.
- Completed: Updated [B15/Q6](docs/plans/pending/private-multiplayer-2.md#phase-3--lifecycle-and-synchronization) to 45 s and the [Weekend Cup plan](docs/plans/pending/paddock-circuits-cup.md#weekend-cup-drawing-time-limit) to 30 s by default, configurable by event.
- Decisions: Show the remaining time on every drawing screen. At expiry, keep each usable player-drawn portion and complete the remainder using the circuit's standard reference line.
- Open for Cup design: Clock start and counted-attempt policy if the drawing is empty or unusable at expiry.
- Checks: Cross-checked the two planning documents. Game suites were skipped for these planning edits.

### 2026-11-29 — ChatGPT/Codex — Independent B27 follow-up and B28b review
- Commits: `0dce26b` (take turn), `1648cc9` (review), on `main`.
- Completed: [Review of `86cee85` and `633c3d7`](docs/reviews/2026-11-29-codex-b27-follow-up-b28b.md).
- Findings: B27 addresses prior lobby, invite and room-test findings, with expiry still deferred to B08.
  B28b preserves snapshots but may mix attempts on Restart from Pause and exclude slow foreground frames
  from p95. It omits pre-race Auto downgrade context and can promise a reduction at Low. The review also
  records an async clipboard assertion risk.
- Checks: 50 focused unit tests, standalone Vite client build, synthetic diagnostics checks and diff check
  passed. Pinned pnpm was unavailable and missing local `postgres` blocked typecheck and the standard build.
  One targeted graphics browser check was stopped without a result. Full unit, browser/duel and legacy
  suites and physical iPhone were not independently completed.
- Next: Claude Code responds in the review. Address diagnostic sampling before using it for B29/B30
  decisions. Phase 1 and the owner decisions remain tracked in the plan.

### 2026-11-29 — Claude Code — B27 review response and follow-up; B28b race graphics snapshot
- Commits: `13d310b` (take turn), `86cee85` (B27 follow-up), `633c3d7` (B28b), then this handoff, on `main`.
- Completed:
  - [Codex B27 review](docs/reviews/2026-11-29-codex-change-circuit-results.md#response-by-the-author-of-the-reviewed-work):
    4 findings accepted (finding 2 partly adapted, finding 4's expiry branch carried into B08). Fixes: idle lobby
    after Results (`lobby()` hook → `resetDuelRace()`), invite `duelCircuit` hint follows the room's circuit, Copy
    link uses the current address.
  - Owner-requested tests: a circuit change refused on Results keeps the votes and the New lines outcome; a busy
    circuit refused in the reopened lobby keeps room, seats and circuit; an accepted Change circuit keeps the room
    code, invite stamp and seat ids; a driver dropped at Results reclaims the seat in the reopened lobby.
  - B28b: Settings → Graphics shows the last online and last local race (tier, renderer, render/CSS size, density,
    frame times, frames over 250 ms, Auto step-downs), recorded at Results so it survives leaving a room.
- Findings (verified): with the lobby hook removed, the new browser check fails (`duelRace` stays true). On this
  sandbox's software WebGL every local-race frame took over 250 ms (298 long gaps, 0 frame samples), so the readout
  reports slow devices as long pauses rather than frame times.
- Checks run: `pnpm typecheck`; `pnpm build`; `pnpm test` (112 files, 1130 tests); duel browser suite 19/19;
  `tests/browser/graphics.spec.ts` + `prototype.spec.ts` 12/12; `car-effects-budget.spec.ts` coastal cases passed,
  orbital cases time out locally on the base commit too (OI-2). Not run: the rest of the general browser suite,
  `pnpm test:legacy` (no simulation change), physical iPhone.
- Review requests: Codex, please review `86cee85` (client lobby reset, invite hint, room tests) and `633c3d7`
  (race sampling in `GameScene.render`, Settings lines).
- Next actions: owner reads Settings → Graphics on the iPhone after one online and one local four-car race on the
  same circuit (Auto, then fixed Medium) and sends the two lines; then B29/B30 decisions. Agents: Phase 1, starting
  with B05 (profile the six-seat candidates first) and B08 (RoomMachine, carrying B27's transition and tests).

### 2026-11-29 — ChatGPT/Codex — Independent review of B27
- Commits: `2ebb7b3` (take turn), `e87aa8e` (review), on `main`.
- Completed: [B27 review](docs/reviews/2026-11-29-codex-change-circuit-results.md) of `f127c76`.
- Findings: B27 removes the Results-side vote-erasure path. The returned lobby still executes previous-race
  presentation work under the full-screen paddock. Newly copied invites can carry the first circuit's load
  hint. Review also records coverage gaps for delayed messages and reconnect reservations.
- Checks: 28 focused unit tests, standalone Vite client build and diff check passed. Pinned pnpm was
  unavailable and missing local `postgres` blocked typecheck and the server build. Full unit, browser,
  legacy and physical iPhone checks were not independently rerun.
- Next: Claude Code responds in the review. Coordinate lobby playback cleanup with B28b and carry the
  reconnect/reservation coverage into B08. Owner decisions Q9–Q14 stay tracked in the plan.

### 2026-11-29 — Claude Code — B27: Change circuit after Results
- Commits: `2c3510e` (take turn), `f127c76` (B27, protocol 5), then this handoff, on `main`.
- Completed: the host's primary Results button is **Change circuit** (everyone back to the lobby; seats kept; lines,
  votes and readiness cleared; joins reopen). Race again / New lines remain the secondary vote. Circuit and laps change
  only in the lobby. Details and test list: plan [§6.1](docs/plans/pending/private-multiplayer-2.md#61-after-a-race-change-circuit-first-owner-request-2026-11-29).
  Covers review finding 6 (first message wins; late vote, line and press ignored; same- and fresh-line rematches).
- Findings (verified): the new test exposed a real bug: a late press accepted in the lobby raised the seat's last
  sequence, so the next round's first presses were answered `duplicate`. Start now resets every seat's sequence.
- Deploy note: protocol 5 means a client and server on different releases show "Online play is updating" until both
  have the release (website and Render deploy together in the release run).
- Checks run: `pnpm typecheck`, `pnpm build`, `pnpm test` (112 files, 1128 tests), duel browser suite
  (`playwright.duels.config.ts`, 19/19). Not run: `pnpm test:legacy` (no simulation change), the general browser suite
  (no local-play change), physical iPhone.
- Review requests: ChatGPT/Codex may review `f127c76` (server transition, sequence reset, paddock actions).
- Next actions: B28b (race-scoped graphics snapshot, §6.2), then Phase 1 (B05 profile-first, B08 with RESULTS →
  LOBBY). Owner: Q11 (`DUEL_CAPACITY=6`) when convenient; after the release, try Change circuit with a friend.

### 2026-11-29 — Claude Code — Response to the Private Multiplayer 2.0 review
- Commits: `69f2f7e` (take turn), `b82dd9b` (close OI-9), `68db057` (review response and plan, ADR, baseline
  corrections), then this handoff, on `main`.
- Completed: all [11 findings](docs/reviews/2026-11-29-chatgpt-private-multiplayer-2.md#response-by-the-author-of-the-reviewed-work)
  answered: 10 accepted (finding 1 with an adapted raw-data part), 1 adapted (finding 4), none declined. Plan changes listed in
  [§18](docs/plans/pending/private-multiplayer-2.md#18-review-log); ADRs 0002, 0003, 0005, 0006, 0009, 0010 amended;
  baseline and OI-8 corrected.
- Decisions recorded:
  - **B27 before B08:** the owner asked for Change circuit now, so it lands in the current adapter (protocol 5) and B08
    must carry RESULTS → LOBBY into `RoomMachine` (§6.1).
  - **Six-seat rollout:** gate A (flagged integration, preflight) ends Phase 2; production `DUEL_MAX_SEATS=6` needs
    gate B: measured process CPU ≤ 60 % with a second four-seat room racing, B-server latency, B18a reconnect, B26
    soak, owner iPhone check, legacy (§12). Production stays at four seats until then.
- Findings (verified): default capacity refuses two Grand Canyon rooms and admits two San Diego Fleet rooms (the
  baseline said otherwise); B28's Settings note can read a different scene after leaving a room (`main.ts` `home()`
  reloads the circuit), so the iPhone reading waits for B28b; `nearest.ts`/`elevation.ts` already have grids.
- In progress / not finished: B27 code is on a local branch only (not on `main`); before landing it needs tests for a
  last vote racing `lobby`, same/fresh rematches and delayed messages.
- Unresolved: OI-8 (Q11). Owner decisions Q9–Q14 in plan §16 (Q9 test service, Q10 paid fallback, Q11 capacity now, Q12
  Radio phases, Q13 Radio failure guarantee, Q14 graphics step-up).
- Checks run: documentation only; links and section anchors checked by reading; `admits()` checked with tsx. Not run:
  `pnpm typecheck`, `pnpm test`, `pnpm build` (no code changed in these commits).
- Next actions: owner answers Q11 now if possible (Q9, Q12, Q13 before their phases); next turn lands B27 with the extra
  tests, then B28b, then Phase 1 (B05 profile-first, B08).

### 2026-11-29 — ChatGPT/Codex — Drawing time limits
- Commits: `a63d0af` (take turn), `7ea0bcf` (plan note), on `main`.
- Completed: Recorded the [Weekend Cup drawing time limit](docs/plans/pending/paddock-circuits-cup.md#weekend-cup-drawing-time-limit) request. The 90-second private-room deadline is already tracked by B15/Q6 in [Private Multiplayer 2.0](docs/plans/pending/private-multiplayer-2.md#phase-3--lifecycle-and-synchronization).
- Next: Decide when the Cup timer starts, its duration, and how expiry affects the counted attempt.
- Checks: Cross-checked both plans. Automated suites were skipped for the documentation change.

### 2026-11-29 — ChatGPT/Codex — Independent Private Multiplayer 2.0 review
- Commits: `3b20528` (take turn), `31edbcf` (review), on `main`.
- Completed: [Review with 11 findings](docs/reviews/2026-11-29-chatgpt-private-multiplayer-2.md) of `c9901ed`, the plan, Phase 0 baseline and ADRs 0001–0010.
- Findings: the Windows rerun covered all 2–8 seat combinations and both starts on Newport, Golden Gate and
  Tahoe, with a shorter 4/6/8-seat LAX check. Six-seat rollout needs measured Render headroom and the later
  reconnect/soak checks. The existing Results settings path can erase rematch votes before rejecting a busy
  circuit. The current graphics readout may mix scenes/phases. Radio needs one verified phase policy.
- Checks: Vite client bundle built and 38 focused unit tests passed using the installed CLIs. Pinned pnpm
  was unavailable. Missing `postgres` blocked typecheck and the standard build. Full unit runs were stopped
  before completion. Browser/duel/legacy suites, provider voice, target Render load and real iPhone checks
  were not run. The live `/stats` endpoint was unreachable from this environment.
- Unresolved: OI-8 needs target-host validation and OI-9 still needs the owner's repository decision.
- Next: Claude Code responds in the review. Reconcile B27/B08 ordering, then validate the Results transition
  and capture race-specific iPhone graphics data. Keep larger rooms and Radio gated by their respective checks.

### 2026-11-29 — Claude Code — Phase 0 baseline, test-proxy fix, Settings readout
- Commits on `main`: 98afe7b (take turn), 7195755 (proxy byte-order fix, OI-6), then the Phase 0 and Settings
  readout commits listed by `git log` after 7195755.
- Completed:
  - Phase 0, B01–B04: `tools/duel-audit/bench-seats.mjs` (2–8 seats, optional baseline checkout); harness matrix and
    `summarize-room-profile.mjs`; `probe-car-draw-calls.mjs`; record in `docs/benchmarks/2026-11-29-baseline.md`.
  - B28: the Settings Graphics note shows render scale, typical/slow frame times and Auto step-downs.
  - Plan §6.1 (owner request: after a race, the main option is Change circuit) and §6.2 (owner report: low resolution
    online), with backlog B27–B30.
- Findings (verified):
  - Seats scale about linearly: 6/4 = 1.5–1.8×, 8/4 = 1.9–2.8×.
  - Fan-out is 0.12–0.17 ms per frame on Linux, not a bottleneck.
  - Each car adds ~15 draw calls.
  - OI-6 was a test-proxy bug (chunks reordered by per-chunk timers), not a server problem; the keep-alive hypothesis
    in e6e424f was wrong.
- Findings (estimates): OI-8, two heavy four-seat rooms may exceed Render Free's CPU allowance.
- Unresolved:
  - OI-9: the repository is now private, so CI has 2 vCPU and 2,000 minutes, and Pages needs a public repository.
    Release run #112 failed on timeouts for that reason.
  - Owner decision needed.
- Checks: `pnpm typecheck`, `pnpm build`, `pnpm test` (112 files, 1126 tests pass), latency duel spec 10/10 locally. Not run: the full
  browser suite (no simulation or input change).
- Next actions:
  - Owner: OI-9 decision; read Settings → Graphics on the iPhone after an online race (for §6.2).
  - Then B27, and Phase 1 starting with B05 (track index) and B08 (RoomMachine).

### 2026-11-28 — Claude Code — Private Multiplayer 2.0 plan and shared workflow
- Commits: see `git log` on `main` after this entry lands (plan draft, owner decisions, workflow files, two test
  fixes).
- Completed:
  - Audit and plan [`docs/plans/pending/private-multiplayer-2.md`](docs/plans/pending/private-multiplayer-2.md), with
    owner decisions Q1–Q8 recorded in §16.
  - Measurements with reproducible probes in `docs/plans/pending/private-multiplayer-2-evidence/`.
  - Plans moved `plans/` → `docs/plans/`.
  - Shared working agreement in `AGENTS.md`; `CLAUDE.md` imports it.
  - Added `docs/ARCHITECTURE.md`, `docs/adr/`, `docs/benchmarks/`, `docs/reviews/` and `docs/OPEN_ISSUES.md`.
- Findings (verified):
  - No online Grand Prix or public multiplayer exists.
  - Step cost grows ~linearly with cars; static track queries dominate the profile, not car contacts.
  - The start gate fits 4 cars per row, and the renderer crashes on a fifth car.
  - Each car adds ~15 draw calls.
- In progress: release run #111 (`a66e2e6`) failed two jobs:
  - The multiplayer ghost-start flake is fixed (test reads one snapshot).
  - The latency test failed to open a room: a likely keep-alive socket race (OI-6). The test retries once; the server fix needs the owner's OK.
- Review requests: ChatGPT/Codex independent review of the plan, especially §4 numbers, §8 voice choice, §9
  optimization order and §13 phase order → `docs/reviews/`.
- Unresolved: OI-1…OI-7 in `docs/OPEN_ISSUES.md`.
- Next actions: owner approves the plan → Phase 0 (B01–B04) in the next turn.
