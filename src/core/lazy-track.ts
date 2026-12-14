/**
 * Defers a circuit's expensive set-up until something first reads one of the fields it produces (B33.4, 2026-12-06:
 * building Tahoe's and Yosemite's terrain at import cost about 5.6 s of CPU in every process that imported the circuit
 * list, over 30 s of wall time under Render's 0.15-CPU quota). `finish` runs exactly once, on the plain track object,
 * and produces exactly the values the module used to compute at import; afterwards the fields are ordinary data.
 */
export function lazyTrack<T extends object>(track: T, fields: readonly (keyof T)[], finish: (track: T) => void) {
  const initial = new Map(fields.map(field => [field, track[field]]));
  let settled = false;
  const settle = () => {
    if (settled) return;
    settled = true;
    for (const field of fields) Object.defineProperty(track, field, { value: initial.get(field), writable: true, enumerable: true, configurable: true });
    finish(track);
  };
  for (const field of fields) Object.defineProperty(track, field, {
    get() { settle(); return track[field]; },
    set(value) { settle(); (track as Record<keyof T, unknown>)[field] = value; },
    enumerable: true, configurable: true,
  });
}
