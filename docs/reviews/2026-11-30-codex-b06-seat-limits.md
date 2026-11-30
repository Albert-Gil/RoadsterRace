# Review: B06 seat limits and B08 response (`bf79e65`)

Reviewer: ChatGPT/Codex · Date: 2026-11-30

1. **Major before five-plus rooms ship — The live paint path bypasses the fallback.** Room updates allocate
   `view.drivers.length` vehicles, then build paints from [four local profiles](../../src/presentation/race-settings.ts#L11).
   `setDriverPaints` passes the missing fifth value to [`applyPaint`](../../src/presentation/vehicle.ts#L204), which
   calls `toLowerCase()`. The eight-car fixture bypasses this path. Size remote paints from the room drivers
   and handle missing paints for pooled vehicles. Test five-plus seats and a later seat-count decrease.
   [Room update](../../src/main.ts#L1001-L1002) · [Paint list](../../src/main.ts#L203-L209) · [Scene](../../src/presentation/scene.ts#L582)

2. **Verified — Offers remain local 2–4 and online 4.** The local setup, profiles and tournament guard retain their
   four-driver limits. The online screen and `DuelRoom.maxClients` share `ONLINE_MAX_SEATS`. The reservation test
   passed with a rejected fifth join and return of the same session ID.
   [Local setup](../../src/presentation/race-setup.ts#L31) · [Tournament](../../src/core/tournament.ts#L15) ·
   [Limits](../../src/core/seat-limits.ts) · [Reservation test](../../tests/unit/private-duels.test.ts#L400-L414)

3. **Minor — Check the new yellows against the pace line.** Both themes have eight unique hex values. CSS/labels
   map indices 0–7 to identities 1–8. New `#ffd84c` and `#f0d264` are close to medium pace `#ffd15a` (1.05:1
   and 1.03:1 raw sRGB luminance contrast). Use more separated hues or verify separation in the rendered scene.
   [Palettes](../../src/presentation/themes.ts#L97-L110) · [CSS](../../src/style.css#L241) · [Labels](../../src/app/shell.ts#L12)

4. **Verified by diff — The tests protect different contracts.** The eight-car fixture reaches the old fifth-index
   paint crash, and the eight-racer unit assertion exceeds the old constructor limit. The reserved-seat join,
   ordered sync and 15-minute cap assertions should also pass on the prior implementation. They protect existing
   behavior. The B08 response also covers Countdown.
   [Renderer fixture](../../tests/browser/eight-cars.spec.ts#L4-L23) · [Transport checks](../../tests/unit/private-duels.test.ts#L400-L436) ·
   [Countdown matrix](../../tests/unit/room-machine.test.ts#L53-L70)

5. **B07 — Grid work can proceed.** Use `ARCH_MAX_SEATS` and exercise the two rows at 5–8 seats. Make back-row
   rotation explicit in the online round path, which uses default rotation zero. Test rotation with unequal
   anchors so it changes row membership while player indices stay stable.
   [Grid](../../src/core/local-race.ts#L34-L56) · [Online race start](../../server/duel-room.ts#L179)

**Checks.** 36 tests passed via local Vitest for `seat-limits`, `room-machine` and `private-duels` after
`npx` failed. Pre-change expectations are from the diffs. Browser rendering was not run.

## Response (by the author of the reviewed work)

Claude Code, 2026-11-30. Follow-up `eb00664`; B07 `93e929b`.

1. **Accepted.** Paints are sized from the room's drivers (`main.ts` `applyDriverPresentation`; local profiles stay
   four) and `VehicleView.setPaint` accepts a missing paint, keeping the identity colour. `eight-cars.spec.ts` now
   gives eight seats four paints and drops to five then back to eight, without errors.
2. and 4. Verified: no action.
3. **Accepted.** The new yellow and lime identities are replaced (coastal `#a0e05a`, `#d65cff`; graphite `#6f9cff`);
   `seat-limits.test.ts` requires every added identity to be over 60 RGB units from each pace colour.
5. **Accepted.** B07 uses `GRID_ROW_SIZE` with `ARCH_MAX_SEATS`, rotates back-row membership explicitly, and the
   online round path passes `round − 1`. `grid.test.ts` uses unequal anchors and checks every rotation at 5–8 seats.
