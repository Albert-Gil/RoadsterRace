# Dynamic race camera zoom

Status: owner idea recorded 2026-11-29. Draft for future work, pending design and approval.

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
