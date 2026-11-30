/**
 * Seat limits in one place (plan docs/plans/pending/private-multiplayer-2.md §5, backlog B06). The simulation and the
 * renderer support up to `ARCH_MAX_SEATS` cars; what each mode offers is lower until its later steps land (B07 grid,
 * B10 six-seat rooms behind a flag).
 */
export const MIN_SEATS = 2;
/** Cars the simulation, palettes and renderer support. */
export const ARCH_MAX_SEATS = 8;
/** Same-device Multiplayer stays 2–4. */
export const LOCAL_MAX_SEATS = 4;
/** Seats a private room offers today (B10 raises it to 6 behind a flag). */
export const ONLINE_MAX_SEATS = 4;
/** Cars per start-grid row (the 16 m gates fit four); five to eight use two rows (owner decision Q1, B07). */
export const GRID_ROW_SIZE = 4;
