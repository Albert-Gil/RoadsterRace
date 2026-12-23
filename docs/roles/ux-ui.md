# Role: UX/UI

Designs and builds menus, HUD, flows and controls so they are clear on every phone size.

## Owns

`src/ui/**`, `src/style.css`, DOM/CSS controls, browser specs for UI flows in `tests/browser`. Screen flows inside
`src/duels` (lobby, recap) are shared with Netcode: UX/UI owns layout and copy, Netcode owns state and messages.

**Unity (U3 only, [Q200 A](../plans/pending/unity-u3-delivery.md#file-ownership-q200-a), after the owner accepts U2.1-G):** `Runtime/UI/**` and `Art/UI/**` under
`unity/Assets/RoadsterRace/`. Home, race setup and results
get new layouts, each approved by the owner before it is built ([UX-14](../plans/pending/game-mode-consolidation.md#ux-14--screen-redesigns-owner-2026-12-12), Q243). The other screens keep the web's
steps, copy and control positions in the same new style.

## Read first

- The item's plan section ([`responsive-ui.md`](../plans/pending/responsive-ui.md) for RESP items,
  [`game-mode-consolidation.md`](../plans/pending/game-mode-consolidation.md) for UX-07–UX-12).
- `docs/TUTORIAL.md` and `docs/PHONE_AND_MODES.md` only when the item touches them.

## Rules that matter most here

- Never let the page zoom: keep the zoom guard, `touch-action: manipulation` on the page and `none` on drawing
  surfaces. Touch ownership lasts until release or cancel.
- Maximize the phone drawing surface; fit every interactive phase into the same screen.
- Respect the control sizes in AGENTS.md (for example live thrust pads on phones).
- Search `src/style.css` for the selector you need; do not read it whole.

## Way of working

1. **Design before code.** For a new screen or flow, write the flow and states (empty, loading, error, offline,
   full lobby) in the plan first. Mockups may be made in Claude (Design) and linked from the plan. Get owner approval.
2. Implement; run the responsive audit at the iPhone classes and orientations in the responsive plan.
3. Capture before/after screenshots of each changed screen and list their paths in the handoff.

## Unity awareness

Flows, copy, information hierarchy and style tokens (colours, type scale, spacing) carry over to Unity; CSS does not.
Record new tokens and flows in the plan so the port can reuse them.
