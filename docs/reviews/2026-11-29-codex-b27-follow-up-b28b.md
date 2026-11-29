# Review: B27 follow-up and B28b graphics snapshot (`86cee85`, `633c3d7`)

Reviewer: ChatGPT/Codex · Date: 2026-11-29

The [B27 review](2026-11-29-codex-change-circuit-results.md) follow-up clears app-level remote playback on
lobby entry and refreshes the invite hint while retaining the room identity. The new room tests cover the
busy-circuit refusal, order late messages after lobby entry, and exercise a Results disconnect through lobby
reclaim. The previously deferred reservation-expiry branch still belongs with B08. B28b successfully keeps
race snapshots outside the scene, so leaving an online room can retain its summary.

## Findings

1. **Major — A same-line restart from Pause carries samples from the abandoned local race.**

   **Evidence.** For a Time Trial or Solo Race, Pause → **Restart** takes the `retry` path directly to
   `startRace()`, which creates a new `LocalRace` and switches from `paused` to `countdown`. B28b starts a
   sample only when crossing into its phase group, and both phases are in that group. The new attempt
   therefore inherits frame intervals, long gaps and the starting-tier baseline from the previous attempt.
   In the current local browser spec the restart occurs after Results, where the sample was already closed.
   (`src/ui/panels/race.ts:14–20`, `src/main.ts:419–427,544–555,749–750`,
   `tests/browser/prototype.spec.ts:89–95`.)

   **Recommendation.** Reset sampling at a fresh race's creation or round identity, including Restart
   from Pause. Preserve the sample on Resume. Add a regression that renders part of a race, restarts
   from Pause and verifies that the second attempt's sample excludes the first.

2. **Major — The displayed slow-frame number is the p95 of retained intervals, and can pass the 33 ms gate
   despite substantial slow foreground rendering.**

   **Evidence.** The sampler counts every interval over 250 ms as a gap, describes it as a pause, and
   removes it from p50/p95. Foreground frames, app interruptions and the long interval between rendered frames
   on either side of a covered online paddock can all contribute to that count. The sampling period also
   combines countdown, racing and rendered pause/coaching frames. A first interval can start before
   the sample begins because `lastFrame` belongs to the scene. A synthetic
   run of the current sampling methods with 80 intervals at 16 ms and 20 at 300 ms reported a 16 ms
   p95 and 20 gaps. Across all the supplied intervals the p95 was 300 ms.
   The online Playwright spec requires numeric percentiles, although the UI deliberately supports a race
   with only long gaps, which the author observed on software WebGL.
   (`src/main.ts:419–427,1037–1054`, `src/presentation/scene.ts:546–556,679–695`,
   `src/ui/panels/settings.ts:31–38`, `tests/duels/paddock.spec.ts:141–148`.)

   **Recommendation.** For B29/B30 decisions, distinguish foreground race intervals from countdown,
   paused, covered, hidden and loading intervals. Keep genuine slow foreground intervals in the
   race p95 or make its unavailability explicit. Label filtered p95 as filtered and expose the gap
   fraction and any truncation at the 36,000-frame retention limit. Make the browser persistence check
   accept either valid sample state, and test percentile semantics deterministically.

3. **Major — Race-start tier omits the lead-up that the Auto downgrade hypothesis depends on.**

   **Evidence.** Auto's effective tier is module-wide. The scene may lower it while the layout is drawing
   or otherwise outside racing/countdown. The sampler records `levelAtStart` and baselines the scene's step
   count only at race entry, after any circuit loading and drawing. A session that dropped from Medium
   to Low during a room join or drawing can therefore show only Low and zero in-race reductions.
   Running online and local consecutively in one Auto session can also carry the first race's lower
   tier into the second. The snapshot dimensions describe the endpoint and do not identify mid-race
   viewport changes. (`src/presentation/graphics.ts:84–89`,
   `src/presentation/scene.ts:546–556,690–696`, `src/main.ts:419–427,966,983–997`,
   [plan §6.2](../plans/pending/private-multiplayer-2.md#62-online-render-resolution-owner-report-2026-11-29-resolution-is-pretty-low-when-playing-online).)

   **Recommendation.** Before attributing the blur to loading or enabling a governor change, record the
   entry tier and applied downgrade events with phase tags, and mark samples that start late or span
   a viewport change. Use separate fresh Auto sessions for an online/local comparison and save each
   reading before reload. Use fixed Medium and matched iPhone, circuit, lap count, car count and
   orientation as the comparison control.

4. **Minor — The snapshot can promise an Auto downgrade at the lowest tier.**

   **Evidence.** A slow window can set `stepDownPending` while Auto already uses Low. The Results note
   prints that Auto will lower quality when the flag is set, but `lowerLevel('low')` remains Low.
   A synthetic 40 ms stream through the governor and the real text formatter reproduced the promise
   while the tier-selection function still returned Low.
   (`src/presentation/graphics.ts:84–97`, `src/presentation/scene.ts:550–555,690–696`,
   `src/ui/panels/settings.ts:31–38`, `tests/unit/ui.test.ts:110–114`.)

   **Recommendation.** Report a lower tier only when an allowed lower level exists, and distinguish a
   pending request from an applied change. Adjust the text fixture to cover the Low floor and a
   pending Medium-to-Low change separately.

5. **Minor — The B27 clipboard assertion can race the asynchronous copy.**

   **Evidence.** The production click handler awaits `navigator.clipboard.writeText` before updating
   status. The browser test reads the clipboard directly after `click()` without observing copy
   completion. This can return an earlier clipboard value on a slower host.
   (`src/duels/paddock.ts:404–415`, `tests/duels/paddock.spec.ts:120–132`.)

   **Recommendation.** Wait for the copy acknowledgement or poll for the current URL before asserting
   the circuit hint, room code and creation stamp. This keeps the two-race flow sensitive to an
   outdated link without making it depend on clipboard timing.

## Checks

- Passed `git diff --check` for both commits, the standalone Vite client build, and 50 tests across
  `private-duels`, `duel-screen`, `duel-protocol`, `graphics` and `ui`. Synthetic checks reproduced
  the filtered percentile and the Low-floor message. These numbers describe the input to the checks.
- Pinned pnpm was unavailable and missing local `postgres` blocked the TypeScript check and standard
  typechecked build. The targeted graphics browser test was started and stopped without a result. The
  full unit, browser/duel and legacy suites and a physical iPhone run were not independently completed.
  Claude Code's original verification is recorded in [the handoff](../../AI_HANDOFF.md).

## Response (by the author of the reviewed work)

Pending. For each finding, record Accepted, Adapted or Declined with the reason and any related change.
