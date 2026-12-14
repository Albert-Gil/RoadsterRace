import { groundHeight, jumpPoint, supported } from '../core/support';
import type { TrackDefinition, TrackJump } from '../core/types';
import { Geometry, hex, type Rgb } from './landscape/mesh';

/**
 * Owner 2026-12-09: the automatic crest jumps over Capitan Yosemite's rivers and the Grand Canyon gaps must read as
 * jumps, so players know no Hop is needed. A built launch ramp now covers the last metres of each approach.
 *
 * Presentation only: the deck lies flush on the authoritative approach (`groundHeight`, a few centimetres above the
 * road skin) and ends at the real support edge, so the car's path, launch, flight and landing are unchanged. It adds
 * no collision, support or physics; the fascia below the lip and the side stringers stay inside the road width.
 */
export interface LaunchRampStyle { deck: string; deckAlt: string; beam: string; stripe: string; stripeDark: string }
export const LAUNCH_RAMP_STYLES = {
  /** Yosemite: weathered timber with dark stringers. */
  timber: { deck: '#9a7650', deckAlt: '#86643f', beam: '#4c3622', stripe: '#f2c230', stripeDark: '#2a2622' },
  /** Grand Canyon: sun-bleached timber on rusted steel. */
  canyon: { deck: '#b48c5c', deckAlt: '#a07a4c', beam: '#6b3f26', stripe: '#f2c230', stripeDark: '#2a2622' },
} as const satisfies Record<string, LaunchRampStyle>;

/** Deck length before the lip (m), lift above the authoritative surface (m) and hazard band depth (m). */
export const LAUNCH_RAMP = { length: 7, lift: 0.16, band: 0.9, fascia: 1.6 } as const;

/** Where the approach stops being supported along the jump's centre line (the real lip), searching past `from`. */
export function launchLip(jump: TrackJump, track: TrackDefinition) {
  const reach = (jump.gap ?? 30) + 4;
  let last = -LAUNCH_RAMP.length;
  for (let d = -LAUNCH_RAMP.length; d <= reach; d += 0.05) {
    if (!supported(jumpPoint(jump, d, 0), track)) return last;
    last = d;
  }
  return 0;
}

export function launchRampGeometry(jump: TrackJump, track: TrackDefinition, style: LaunchRampStyle) {
  const g = new Geometry(), half = jump.width / 2, lip = launchLip(jump, track), start = lip - LAUNCH_RAMP.length;
  const top = (d: number, s: number) => groundHeight(jumpPoint(jump, d, s), track) + LAUNCH_RAMP.lift;
  const at = (d: number, s: number, y: number) => { const p = jumpPoint(jump, d, s); return [p.x, y, p.z]; };
  const face = (points: number[][], color: Rgb, both = false) => {
    const ids = points.map(p => g.vertex(p[0], p[1], p[2], color));
    g.triangle(ids[0], ids[1], ids[2]); g.triangle(ids[0], ids[2], ids[3]);
    // The back side gets its own vertices so computed normals do not cancel.
    if (both) { const back = points.map(p => g.vertex(p[0], p[1], p[2], color)); g.triangle(back[0], back[2], back[1]); g.triangle(back[0], back[3], back[2]); }
  };
  const colors = { deck: hex(style.deck), alt: hex(style.deckAlt), beam: hex(style.beam), stripe: hex(style.stripe), dark: hex(style.stripeDark) };
  // Planks across the road, 0.5 m deep, following the approach in 2 m strips across.
  for (let d = start, i = 0; d < lip - 1e-6; d += 0.5, i++) {
    const end = Math.min(lip, d + 0.5), band = end > lip - LAUNCH_RAMP.band;
    for (let s = -half; s < half - 1e-6; s += 2) {
      const side = Math.min(half, s + 2), stripe = Math.floor((s + half) / 2) % 2 === 0;
      const color = band ? (stripe ? colors.stripe : colors.dark) : i % 2 ? colors.alt : colors.deck;
      face([at(d, side, top(d, side)), at(end, side, top(end, side)), at(end, s, top(end, s)), at(d, s, top(d, s))], color);
    }
  }
  // Two white chevrons per lane pointing over the lip: drive straight on, the ramp does the jump.
  const white = hex('#f4f1e8'), arm = 0.55, paint = (d: number, s0: number) => at(d, s0, top(d, s0) + 0.012);
  for (const centre of [-half / 2, half / 2]) for (const tip of [lip - 2.2, lip - 3.6]) for (const sign of [-1, 1]) {
    const back = tip - 1.3, outer = centre + sign * 2.2;
    // Same winding as the planks: forward along the higher side, then back along the lower one.
    face(sign > 0 ? [paint(back - arm, outer), paint(back, outer), paint(tip, centre), paint(tip - arm, centre)]
      : [paint(tip - arm, centre), paint(tip, centre), paint(back, outer), paint(back - arm, outer)], white);
  }
  // Side stringers: a 0.5 m beam face along each edge, from the deck down into the approach.
  for (let d = start; d < lip - 1e-6; d += 0.5) {
    const end = Math.min(lip, d + 0.5);
    for (const side of [-half, half]) face([at(d, side, top(d, side)), at(end, side, top(end, side)), at(end, side, top(end, side) - 0.5), at(d, side, top(d, side) - 0.5)], colors.beam, true);
  }
  // The lip's built edge: a fascia hanging below the deck over the gap, so the drop reads as a ramp end.
  const steps = 8;
  for (let k = 0; k < steps; k++) {
    const s0 = -half + jump.width * k / steps, s1 = -half + jump.width * (k + 1) / steps;
    face([at(lip, s0, top(lip, s0)), at(lip, s1, top(lip, s1)), at(lip, s1, top(lip, s1) - LAUNCH_RAMP.fascia), at(lip, s0, top(lip, s0) - LAUNCH_RAMP.fascia)], colors.beam, true);
  }
  return g;
}
