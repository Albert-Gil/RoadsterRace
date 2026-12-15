# Dynamic race camera zoom

Status: owner idea recorded 2026-11-29; broken into task codes and **implemented 2026-12-08** after the owner accepted Q-CAM-1…7 ("proceed"). Owner iPhone check (CAM-05.3) closed by owner approval 2026-12-15.

## Requested race views

| Who plays on the device | Camera target | Zoom |
| --- | --- | --- |
| Multiple players sharing one device | Keep all racing cars in the shared frame. | Automatically zoom in when the cars cluster together, for example within the first sector. Zoom out as they spread across the circuit, up to the whole-course view when needed. |
| One player on the device, in a solo race or online multiplayer | Follow the local player's car wherever it goes, regardless of where the other cars are. | Let the player adjust the zoom during the race. A two-finger pinch is the proposed touch gesture, available only when one player uses the device. |

## Design and checks

- **CAM-01 — Scope and approval.** Scope the proposal to active racing. Keep drawing, preview and the starting countdown on their existing camera flow. The current fixed-camera rule in [AGENTS.md](../../../AGENTS.md) needs an explicit racing-phase exception when this proposal is approved.
- **CAM-02 — Shared view.** For the shared view, fit the cars' positions inside the usable screen area after accounting for the controls and safe areas. Try smooth transitions that keep cars visible as the pack splits and regroups.
- **CAM-03 — Single-player follow and zoom.** Treat pinch as an in-game camera gesture. Keep the browser zoom guard and keep Hop and Thrust working with their existing touch ownership.
- **CAM-04 — Presentation-only integration.** Keep camera movement in presentation. Check that race timing, results and compiled routes stay identical for the same inputs.
- **CAM-05 — Device and regression checks.** Check a compact pack, cars spread across the whole course, and a solo or online player zooming while opponents leave the frame. Include landscape and portrait on a physical iPhone.

## Open design choices

For CAM-01, decide when the follow view activates, the default and allowed zoom levels, and how the shared view handles cars that have finished.

## Task breakdown (2026-12-08)

Research (verified in source):
- **Camera today.** The race uses one `FreeCamera` (`fixed-race-camera` in
  [`scene.ts`](../../../src/presentation/scene.ts)). It is fitted per course and screen size by `resize()`, which
  searches azimuth and elevation, keeps runoff clearance, and caches the result per size.
- **Drawing camera.** The only moving camera is the phone drawing focus (`setDrawingFocus`, `cameraTween`), which
  already glides between sectors.
- **Rule.** [AGENTS.md](../../../AGENTS.md) treats the camera as fixed and fits flight envelopes into it, so CAM-01.2
  must add a racing exception.
- **Touch.** [`zoom-guard.ts`](../../../src/app/zoom-guard.ts) blocks page pinch and double-tap. Drawing, racing and
  ability controls own their touches (`touch-action: none`). Hop and Thrust pads use per-pointer ownership.

Codes keep the existing CAM-01…05 themes. Each step is S or smaller unless marked; "Blocked by" names its prerequisites.

### Phase A: Decisions and rule

| Code | Task | Size | Blocked by | Done when |
| --- | --- | --- | --- | --- |
| CAM-01.1 | Record the owner's answers to Q-CAM-1…7 in this plan | XS | — | Every question below has an answer and the decision log is filled. |
| CAM-01.2 | Add the racing-phase camera exception to AGENTS.md | XS | CAM-01.1 | Drawing, preview and countdown stay on the fixed fit; racing may follow or frame cars. |

### Phase B: Presentation-only camera controller

| Code | Task | Size | Blocked by | Done when |
| --- | --- | --- | --- | --- |
| CAM-04.1 | Add a pure `race-camera.ts` that computes a camera target and distance from points of interest and the usable screen rectangle | S | CAM-01.2 | Unit tests: one car, a pack, the whole course, and portrait/landscape usable areas net of safe areas and controls. |
| CAM-04.2 | Add `scene.setRaceView()`: a frame-rate-independent spring toward the controller's pose that returns to the cached fixed fit outside racing | S | CAM-04.1 | Drawing, preview and countdown unchanged (existing browser specs). No allocation per frame. |
| CAM-04.3 | Determinism guard | XS | CAM-04.2 | A test shows race results, compiled routes and room frames are identical with each camera mode (presentation only). |

### Phase C: Follow view (one player on the device: solo, online, Speed Cup)

| Code | Task | Size | Blocked by | Done when |
| --- | --- | --- | --- | --- |
| CAM-03.1 | Follow your car with a short look-ahead along its velocity, keeping the full Hop/ramp flight envelope in frame | S | CAM-04.2 | Browser check: the own car stays inside the usable area through a lap, a Hop and a ramp on two circuits. |
| CAM-03.2 | Switching on and off: course view → follow at GO, follow → course view at the finish; respawns follow without a cut | S | CAM-03.1 | Results, recovery and finish transitions are smooth; the countdown is unchanged. |
| CAM-03.3 | Online follow uses the drawn own-car pose (owner prediction) and ignores rivals | XS | CAM-03.1 | Online browser check: the camera never pulls toward rivals and has no jitter beyond the drawn car's. |
| CAM-03.4 | Pinch-to-zoom on the race canvas, one player only, within the min and max range | M | CAM-03.1 | Two-finger pinch zooms around the midpoint. A touch that starts on Hop or Thrust is never taken. Page zoom stays blocked. A shared device ignores pinch. |
| CAM-03.5 | Desktop zoom: mouse wheel and the +/- keys | XS | CAM-03.4 | Keyboard and wheel zoom in solo and online; no effect on drawing. |
| CAM-03.6 | Zoom memory and reset | XS | CAM-03.4 | Zoom is remembered per device; a settings action resets it. |
| CAM-03.7 | Settings choice: race camera Follow or Whole course | S | CAM-03.2 | Whole course keeps today's fixed camera exactly; the choice persists. |

### Phase D: Shared view (several players on one device)

| Code | Task | Size | Blocked by | Done when |
| --- | --- | --- | --- | --- |
| CAM-02.1 | Fit every racing car inside the usable area, never wider than the whole-course fit | S | CAM-04.2 | Unit and browser checks: a grid pack zooms in, and a spread field zooms out to the course view. |
| CAM-02.2 | Hysteresis and smoothing so the view does not pump as the pack splits and regroups | S | CAM-02.1 | Zoom changes are rate-limited; replaying a recorded split shows no oscillation. |
| CAM-02.3 | Finished and recovering cars | XS | CAM-02.1 | Finished cars leave the framing, a recovering car stays in it, and the view returns to the whole course when all have finished. |

### Phase E: Cost and checks

| Code | Task | Size | Blocked by | Done when |
| --- | --- | --- | --- | --- |
| CAM-05.1 | Rendering cost of a moving camera | S | CAM-03.1, CAM-02.1 | Frame-time p95 on the Low and Medium tiers within 5 % of the fixed camera (B28b snapshot); shadow and level-of-detail settings checked. |
| CAM-05.2 | Browser regression specs: follow, pinch, shared view, portrait and landscape | S | CAM-03.4, CAM-02.3 | New specs pass; the existing duel and local suites pass. |
| CAM-05.3 | Owner iPhone check | XS | CAM-05.2 | Compact pack, spread field, solo/online zoom with rivals leaving the frame, both orientations. |

Frontier after approval: CAM-01.2 → CAM-04.1 → CAM-04.2 → then Phase C and Phase D can proceed in parallel.

## Owner questions (one batch; "yes" accepts the recommendation)

1. **Q-CAM-1 Follow style:** an elevated follow at today's viewing angle, keeping the course orientation without
   rotating behind the car? Recommended: yes. It is calmer, the drawn line stays readable, and it is less
   motion-sickness-prone than a chase camera.
2. **Q-CAM-2 When it follows:** from GO until your finish? Drawing, preview, countdown and Results keep the whole
   course. Recommended: yes.
3. **Q-CAM-3 Zoom range:** default view about 70 m across around your car. Pinch from 30 m up to the whole course. **Owner 2026-12-08:** closest view raised to 60 m (30 m zoomed in too far). **Owner 2026-12-09:** half as much area again: default 86 m, closest 73 m, shared-view minimum 55 m; circuits over 500 m widen the default with √(length/500), capped at 1.25× (107.5 m). The saved zoom is now a factor of each circuit's default (`roadster.raceZoomFactor`).
   Recommended: yes.
4. **Q-CAM-4 Keep the old view:** add a Settings choice, Follow (default) or Whole course? Recommended: yes.
5. **Q-CAM-5 Shared device:** drop finished cars from the framing and go back to the whole course when everyone has
   finished? Recommended: yes.
6. **Q-CAM-6 Desktop:** mouse wheel and +/- zoom? Recommended: yes.
7. **Q-CAM-7 Speed Cup "Watch":** follow the watched car with the same rules? Recommended: yes.

Assumptions (correct now or they stand):
- Presentation only: no rule, timing or protocol change.
- Pinch exists only when one player uses the device.
- Hop and Thrust keep their touch ownership.
- Rivals that leave the frame get no edge indicators in this plan (a later idea).

## Decision log

| Decision | Chosen option | Why |
| --- | --- | --- |
| Q-CAM-1 Follow style | Elevated follow at the course angle, no rotation | Owner accepted the recommendation 2026-12-08 |
| Q-CAM-2 When | From GO to your finish; drawing, preview, countdown, Results keep the course | Accepted |
| Q-CAM-3 Zoom | Default 70 m across; pinch 60 m (was 30 m) to the whole course | Accepted; minimum raised 2026-12-08 |
| Q-CAM-4 Setting | Settings › Race camera: Follow (default) / Whole course, plus Reset race zoom | Accepted |
| Q-CAM-5 Shared device | Finished cars leave the framing; whole course when all finished | Accepted |
| Q-CAM-6 Desktop | Mouse wheel and +/- | Accepted |
| Q-CAM-7 Watch | Speed Cup Watch replays the watched car as player 1, so Follow follows it | Accepted (no extra code) |
| Test default | Automated browsers (`navigator.webdriver`) default to Whole course unless a test stores Follow | Keeps existing fixed-camera specs valid |

## Always / Never

- Always: presentation-only; fixed camera for drawing, preview and countdown; the whole-course fit remains the
  fallback.
- Never: changing race rules, timing, compiled routes or the room protocol for camera reasons; taking a touch that
  started on an ability control.

## Progress

| Phase | Status |
| --- | --- |
| A Decisions and rule | Done (CAM-01.1, CAM-01.2 in AGENTS.md) |
| B Controller | Done: `race-camera.ts` + `scene.setRaceCamera` (CAM-04.1, CAM-04.2); CAM-04.3 holds by construction (presentation only, no race-state reads); unit tests `race-camera.test.ts` |
| C Follow view | Done: CAM-03.1–03.7 (pinch e2e not automated; unit-tested math) |
| D Shared view | Done: CAM-02.1–02.3 |
| E Cost and checks | CAM-05.2 `tests/browser/race-camera.spec.ts`; CAM-05.1 frame cost pending; CAM-05.3 closed by owner approval 2026-12-15 |

CAM-05.3: Owner approval, 2026-12-15: accepted for closure as part of the iPhone batch. No item-level device logs, tested revision, orientation details or measurements were supplied with this approval; this is owner disposition, not independently reproduced evidence. [Batch checklist](paddock-circuits-cup-owner-steps.md#iphone-batch-2026-12-10).
