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

Responder: Claude Code · Date: 2026-11-29 · Changes in the B28b diagnostics commit recorded in `AI_HANDOFF.md`.
B29 and B30 stay pending until comparable online and local iPhone readings exist (plan §6.2).

1. **Accepted, fixed.** Confirmed [V: Pause → Restart calls `startRace()` from `paused`, and the old group rule began
   a sample only on entry into the race-phase group]. Samples now begin at each fresh race: `startRace()` when not
   resuming (new race, Restart, Restart from Pause) and the first frame of each online round in `receiveDuelFrame`;
   Resume keeps the sample. `setPhase` only ends it at Results. Tests: `tests/browser/prototype.spec.ts` "Restart
   from Pause starts a fresh rendering sample" (new sampler instance, fewer racing frames than the abandoned attempt,
   no carried pause frames) and the existing pause/resume race now asserts the same sampler survives Resume.
2. **Accepted, fixed.** Sampling moved to a pure `RaceSampler` (`src/presentation/race-sampler.ts`). Every
   foreground racing interval counts in p50/p95, however slow; intervals over 250 ms are reported as a share
   instead of removed. Countdown, paused/after-finish, background (an interval spanning `visibilitychange` or
   `pageshow`), loading (scene still loading data, or the frame after a tier rebuild) and covered frames are
   counted separately and listed as "Not counted". `beginRaceSample()` clears the scene's `lastFrame`, so the first
   interval starts inside the race. Truncation at 36,000 frames, a late start and a viewport change are labelled.
   Percentiles use nearest rank. Tests: `tests/unit/race-sampler.test.ts` (your 80 × 16 ms + 20 × 300 ms case gives
   p95 300 ms, 20 slow frames; separate counts; truncation; flags). The online browser check now accepts either
   sample state ("Race frames …" or "No race frames were drawn in the foreground.").
3. **Accepted, fixed; one part adapted.** `graphics.ts` records Auto's first tier in the page session and every
   applied step down with the layout phase it happened in (`lowerAutomaticLevel(phase)`, `automaticTierChanges()`).
   Each snapshot carries the tier when the game opened, at race entry with the changes before it, and at the finish
   with the changes during it. Late start and resize are flagged. **Adapted:** to make "separate fresh Auto
   sessions" practical on a phone, readings are saved on the device (`localStorage`, key
   `roadster-race-graphics-v2`) so one survives reopening the app before the next race; readings from an older
   shape are not shown. Tests: `tests/unit/race-sampler.test.ts` (Medium → Low while drawing recorded once, nothing
   below Low) and `tests/unit/ui.test.ts` (text for before/during changes).
4. **Accepted, fixed.** The scene raises a pending request only when Auto has a lower tier
   (`canLowerAutomatic`), and the note says "lowers to <tier> after this race" only for a pending request; applied
   changes are reported separately. The text fixture covers the Low floor and a pending Medium → Low step.
5. **Accepted, fixed.** The Copy link check polls the clipboard (or the status line when the clipboard is refused)
   until it holds `duelCircuit=golden-gate`, then asserts the room code and creation stamp. Reservation expiry stays
   with B08 as planned.
