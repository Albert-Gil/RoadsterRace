# GAME-06 · Three-second starting ghost period

**Owner decision, 2026-12-14:** reduce the startup car-to-car no-contact period from five seconds to three. Schedule after U0.12 tags the current reference so the five-second fixtures and the U0.10 benchmark build remain reproducible.

Owner decision Q123 A (2026-12-15): the Developer may edit `src/core/vehicle-contact.ts`, the affected tests and fixtures, the binding duration in `AGENTS.md`, the current docs and `docs/CURRENT_RULES.md` (via `pnpm docs:rules`) for GAME-06. Nothing is pushed until GAME-06.1 is ready, so Pages and Render ship one start rule.

## Acceptance

- Multi-car races, including Solo Race against CPU drivers, local multiplayer, tournaments, and Private Duels, suppress car-to-car contact for the first **3.0 seconds of race time** (180 ticks at 60 Hz). Countdown time and time spent paused do not consume the window. A race, rematch or new round starts a new window. The HUD and ready text use the simulation duration.
- Barriers, terrain and abilities stay active. Keep pairs already overlapping at expiry ghosted until they separate, as under the current rule. Time Trial and the one-car Tutorial have no starting ghost period.
- Local simulation, online authority, client prediction and the HUD use the same duration. Mixed versions may not join the same race. Use the save compatibility policy for changed contact rules and preserve driver preferences and unaffected single-car records.

## Tasks

| ID | Work and files | Role | Exit gate |
| --- | --- | --- | --- |
| GAME-06 | Update the shared duration in `src/core/vehicle-contact.ts`, version the contact behavior and update affected tests and fixtures using their existing generators. Update the binding duration in `AGENTS.md`, the current multiplayer and vehicle docs, and regenerate `docs/CURRENT_RULES.md` via `pnpm docs:rules`. Coordinate online compatibility with GAME-06.1 before merging; confirm the scoped cross-role edit and release plan first. | Developer | Fixed-clock tests cover the boundary, pause, restarts, overlapping pairs, solid barriers and single-car behavior. Typecheck, full unit suite, build and multiplayer browser checks pass. Record the version and save effects. |
| GAME-06.1 | Verify the room and predictor, update compatibility in `src/duels/` and `server/` and their tests as needed, and coordinate the GitHub Pages and Render rollout with GAME-06. Avoid publishing different start rules under the same accepted room version. | Netcode | Duel build and suites pass. Both ends agree at three seconds and incompatible builds are rejected. Verify public Pages smoke and Render health before marking online release complete. |
| GAME-06.2 | Verify the released behavior on iPhone in local multiplayer and with a second client in a Private Duel. Record the revision and results here. | Owner | Three-second countdown and transition confirmed, including restart in local play. |
| GAME-06.3 | Carry the newer contact revision into the shared Unity simulation under `unity/` with U2 and update the current target in the parity matrix. Retain the tagged reference evidence. | Unity | Native fixtures cover the 180-tick transition and use the matching rule for later native online races. |

Reference: [U0.12](unity-u0-u1-delivery.md#u0-tasks--reference-baseline) and [Private Duels](../../PRIVATE_DUELS.md).
