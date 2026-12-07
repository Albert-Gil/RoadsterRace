// Room workload for profile-duel-rooms.mjs. A spec is comma-separated runs; "+" joins rooms that race together, and
// each room names its own circuit, e.g. "golden-gate:6+coastal-launch:4" races a six-seat Golden Gate room beside a
// four-seat Newport room. Returns one array of { circuit, seats } per run.
export function parseRoomMatrix(spec) {
  return spec.split(",").map((run) => run.trim()).filter(Boolean).map((run) => run.split("+").map((room) => {
    const [circuit, count, extra] = room.trim().split(":");
    const seats = Number(count);
    if (!circuit || extra !== undefined || !Number.isInteger(seats) || seats < 1) throw new Error(`Bad room "${room}" in DUEL_AUDIT_MATRIX (expected circuit:seats)`);
    return { circuit, seats };
  }));
}

/** Run label for the log, e.g. "golden-gate:6+coastal-launch:4". */
export const runLabel = (rooms) => rooms.map((r) => `${r.circuit}:${r.seats}`).join("+");
