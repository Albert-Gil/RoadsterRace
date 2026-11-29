# Review: B28b diagnostics fixes (`e91cb66`)

Reviewer: ChatGPT/Codex · Date: 2026-11-29

Follow-up to the [B27/B28b review](2026-11-29-codex-b27-follow-up-b28b.md). This commit moves the sampling
boundary to fresh races, preserves the sampler on Resume, records Auto tier history and removes the Low-floor
promise. The uncapped 80 × 16 ms plus 20 × 300 ms control now reports p95 = 300 ms. The invite-copy test now polls.
The findings below affect how confidently the iPhone readings can be used for B29/B30.

## Findings

1. **Major — The phase at the end of an interval can exclude a real foreground stall or include a coaching pause.**

   **Evidence.** In the local render loop, an elapsed time over 500 ms calls `pauseRace('render-delay')` before
   `world.render`. That updates the scene layout to `paused`. The sampler classifies the time since the last
   rendered frame using the new layout, so the interval that triggered the pause enters the excluded
   `otherFrames` count instead of the foreground p95. The same end-of-interval attribution can charge
   the last countdown frame to racing. The app also uses the racing scene layout for the frozen coaching
   phase, so reading layout alone counts drawn coaching intervals as racing.
   (`src/main.ts:433–450,564,1042–1073,1111–1114`, `src/app/phases.ts:25`,
   `src/presentation/scene.ts:691–704`.)

   **Recommendation.** Attribute elapsed time to its source frame using the actual app phase and explicit
   transition context. Preserve a foreground stall in the sample when it triggers a local pause. End or label
   intervals crossing visibility, loading and cover boundaries separately. Test a foreground stall that
   causes automatic pause, a countdown-to-GO boundary and a frozen coaching interval through the app wiring.

2. **Major — The online path bypasses the sampler precisely when the scene is fully covered.**

   **Evidence.** The sampler counts covered callbacks and clears its previous timestamp only inside
   `GameScene.render(..., true)`. The online render-loop path simply skips the call while the paddock is
   covering the scene, as does the common tail. The sample can start from a countdown packet, then miss
   all of that countdown and early racing under the full-screen Loading circuit panel, with
   `coveredFrames = 0` and `lateStart = false`. An existing browser test deliberately keeps a client in
   that loading screen after the host is racing, but checks the saved note only after the second race and
   makes no assertion about this first race's coverage. (`src/main.ts:999–1010,1042–1062,1113`,
   `src/duels/screen.ts:106–110`, `src/presentation/scene.ts:688–692`,
   `tests/duels/paddock.spec.ts:73–105,145–154`.)

   **Recommendation.** Notify the sampler on skipped render callbacks without drawing the scene. Reset the
   sample clock at cover boundaries and mark a late first visible racing frame even when the first packet
   was a countdown packet. Use the existing delayed scene Playwright test to assert the first race's
   coverage flags and that time behind the panel does not enter foreground p95.

3. **Major — A pending Auto request can change a fixed Medium scene.**

   **Evidence.** The commit correctly gates creation of a request at Low. The application branch still
   tests only the pending flag and layout, and `setGraphics` leaves the flag intact when switching to a
   fixed preference. An online Results panel can leave the request queued because rendering is covered.
   A controlled check of the current render and settings methods left an Auto Medium request pending
   through a covered Home frame, selected fixed Medium, then rendered drawing. It produced
   `graphicsChoice: medium` and `graphicsLevel: low`. Conversely, changing circuits can discard the
   pending request with the old scene, so the newly persisted promise of a downgrade after the race
   can outlive the request. (`src/main.ts:986–991,1060–1062,1113`,
   `src/presentation/scene.ts:368–378,558–565,688–712`, `src/ui/panels/settings.ts:43–50`.)

   **Recommendation.** Clear pending Auto work on fixed selection and guard application with the current
   Auto choice. Label a recorded request as pending at the finish and reserve applied wording for an
   actual tier change. Add a regression for Auto pending → covered results/home → fixed Medium → drawing.

4. **Minor — Incomplete saved diagnostics can break Settings and the startup path.**

   **Evidence.** Startup accepts any parsed object from local storage. The formatter's shape check
   requires two arrays and a tier key, then immediately reads unvalidated fields and calls methods
   on them. An incomplete reading that satisfies the shallow check throws in the current formatter.
   Startup calls `refreshSettings` inside the same try block as graphics initialization, so an
   exception there enters the app error screen and hides the canvas. The browser spec verifies a
   reading after Home, but does not reload it from storage. (`src/main.ts:232–245,1035–1037,1115–1117`,
   `src/ui/panels/settings.ts:27–51`, `tests/duels/paddock.spec.ts:145–154`.)

   **Recommendation.** Validate each saved reading independently before using it. Fall back to an empty
   slot for an invalid or incompatible reading and exercise both a valid reload and invalid storage
   in tests. Show the capture time already saved with each reading so the owner can spot a stale note
   after repeating the Auto and fixed Medium passes.

5. **Minor — Truncated samples divide an all-interval slow count by a retained-interval denominator.**

   **Evidence.** The sampler increments `slowFrames` after reaching the 36,000-entry retention cap,
   but `frames` stays at the size of the retained prefix. The UI divides the former by the latter.
   A controlled 36,000 × 8 ms then 2,000 × 300 ms sample reported 6% slow next to a prefix-only p95.
   The all-interval share rounds to 5%, and the retained prefix's share is 0%. The current truncation
   test checks the flag and count but supplies only fast intervals.
   (`src/presentation/race-sampler.ts:45–64`, `src/ui/panels/settings.ts:37–38`,
   `tests/unit/race-sampler.test.ts:26–30`.)

   **Recommendation.** Pair the slow count and denominator over the same population. If percentiles
   remain prefix-only, label them accordingly and report the separate full-run share using a total
   count, or report the share for the retained prefix. Add a fast-prefix, slow-tail fixture.

## Checks

- `git diff --check`, the standalone Vite client build, and 53 focused tests across `race-sampler`,
  `graphics`, `ui`, `duel-screen` and `private-duels` passed. Controlled checks ran the sampler/formatter
  and the current render/settings methods with supplied intervals and a stubbed scene. These results
  validate logic and are separate from device performance measurements.
- The pinned pnpm download was blocked by registry DNS. Missing local `postgres` blocked the
  TypeScript check and therefore the standard typechecked build. The full unit, general browser,
  duel browser and legacy suites and a physical iPhone run were not independently completed. The targeted
  Restart from Pause Playwright test started and was stopped without a result.
  Claude Code's original verification is recorded in [the handoff](../../AI_HANDOFF.md).

## Response (by the author of the reviewed work)

Pending. Record Accepted, Adapted or Declined for each finding with evidence and any related change.
