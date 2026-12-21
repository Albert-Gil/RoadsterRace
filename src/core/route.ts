import { clamp, cumulative, distance, lerp, mix, modulo, projectToPolyline, samplePolyline } from './geometry';
import type { CompiledRoute, DrawSample, Point, RouteResult, TrackDefinition } from './types';
import { cleanDrawnRoute, DRAWING_RULES, projectCourse } from './route-cleanup';
import { canStartDrawing, GATE_RULES, roadLeftToLine, trimDrawing, joinLap, gateCoordinates, gatePoint } from './start-finish';
import { routeContacts } from './barriers';
import { assessSupports,vehicleSupported } from './support';
const vehicleSupportedForRoute=(ps:Point[],i:number,t:TrackDefinition)=>{const a=ps[Math.max(0,i-1)],b=ps[Math.min(ps.length-1,i+1)];return vehicleSupported(ps[i],Math.atan2(b.x-a.x,b.z-a.z),t);};
import { assessHopShortcuts } from './hop-shortcuts';
import { annotateRoad } from './elevation';
import{deckCrossings}from'./decks';
import { hazardSpans } from './hazards';
import { compressDrawingPauses, gestureSpeeds, PACE_FILTER, prepareDrawingSamples } from './drawing-pace';
export { gestureSpeeds, paceToSpeed, PACE_RANGE, PACE_FILTER } from './drawing-pace';

export const COMPILER_VERSION = 21;

/**
 * Lap-level checks only: the right direction, enough of the circuit and one lap. Barriers,
 * water and runoff never reject a line; they become hazards the car crashes into.
 * Also returns each point's unwrapped circuit distance from the first point.
 */
function validateLap(points: Point[], track: TrackDefinition): { error: RouteResult | null; course: number[] } {
  let unwrapped = 0, backwards = 0, previous = projectCourse(points[0], track);
  const drawnDistances = cumulative(points), drawnLength = drawnDistances.at(-1)!, course = [0];
  for (let i = 1; i < points.length; i++) {
    const p = points[i], projection = projectCourse(p, track, { point: points[i - 1], progress: previous.progress }, drawnDistances[i] / drawnLength * track.length);
    const delta = projection.progress - previous.progress;
    if (delta < 0) backwards -= delta;
    unwrapped += delta; course.push(unwrapped);
    previous = projection;
  }
  const fail = (message: string, point: Point) => ({ error: { ok: false as const, message, point }, course });
  if (backwards > track.length * DRAWING_RULES.backwardShare) return fail('Draw the way the big arrows in the start box point. Try the other direction.', points[0]);
  if (unwrapped < track.length * DRAWING_RULES.minimumLapProgress || lapCoverage(points, drawnDistances, track) < DRAWING_RULES.minimumLapProgress) return fail('Continue around the circuit before crossing the finish line.', points[points.length - 1]);
  if (unwrapped > track.length * 1.08) return fail('Draw just one lap, then lift near the start.', points[points.length - 1]);
  return { error: null, course };
}

/**
 * Share of the circuit the line actually visits: evenly spaced stations on the centerline
 * count when the line passes within `coverageRoadWidths` of the asphalt, or when it takes an
 * authored branch spanning them. Off-road wandering still covers the circuit; jumping
 * straight across the infield past most of it does not.
 */
function lapCoverage(points: Point[], drawnDistances: number[], track: TrackDefinition) {
  const near = track.roadWidth / 2 + track.roadWidth * DRAWING_RULES.coverageRoadWidths, n = DRAWING_RULES.coverageBins;
  const branches = [...(track.jumps ?? []), ...(track.hopShortcuts ?? [])].filter(b => { const ds = cumulative(b.branch); return projectToPolyline(samplePolyline(b.branch, ds, ds.at(-1)! / 2), points, drawnDistances).distance <= track.roadWidth / 2; });
  let covered = 0;
  for (let i = 0; i < n; i++) {
    const at = (i + 0.5) / n * track.length, station = samplePolyline(track.centerline, track.distances, at);
    if (passesWithin(station, points, near) || branches.some(b => at >= b.entryProgress && at <= b.exitProgress)) covered++;
  }
  return covered / n;
}

/** Lap coverage needs only the first segment inside the station's radius. */
function passesWithin(station: Point, points: Point[], radius: number) {
  const minX = station.x - radius - 1e-8, maxX = station.x + radius + 1e-8;
  const minZ = station.z - radius - 1e-8, maxZ = station.z + radius + 1e-8;
  for (let i = 1; i < points.length; i++) {
    const a = points[i - 1], b = points[i];
    if ((a.x < minX && b.x < minX) || (a.x > maxX && b.x > maxX) ||
        (a.z < minZ && b.z < minZ) || (a.z > maxZ && b.z > maxZ)) continue;
    const dx = b.x - a.x, dz = b.z - a.z;
    const t = clamp(((station.x - a.x) * dx + (station.z - a.z) * dz) / (dx * dx + dz * dz || 1), 0, 1);
    if (Math.hypot(station.x - lerp(a.x, b.x, t), station.z - lerp(a.z, b.z, t)) <= radius) return true;
  }
  return false;
}

/**
 * Lost contact and early-lift closure on a trimmed lap. A finger cannot cover more than two road widths between two
 * touch events. The synthetic early-lift closing step is not a touch step (OI-17, Q160 A): a closing step over that
 * limit closes the lap only with at most `GATE_RULES.closeDistance` of road left to the line, otherwise the lap is
 * incomplete. A closing step within the limit is accepted as before, whatever the road left.
 */
export function continuityError(trimmed: { samples: DrawSample[]; closing: boolean }, track: TrackDefinition): RouteResult | null {
  const longestStep = track.roadWidth * DRAWING_RULES.longestStepRoadWidths, recorded = trimmed.samples.length - (trimmed.closing ? 1 : 0);
  if (trimmed.samples.some((p, i) => i > 0 && i < recorded && distance(trimmed.samples[i - 1], p) > longestStep)) return { ok: false, message: 'Part of your line is missing. Draw one continuous lap.', point: trimmed.samples[0] };
  if (trimmed.closing && distance(trimmed.samples[recorded - 1], trimmed.samples[recorded]) > longestStep) {
    const drawn = trimmed.samples.slice(0, recorded);
    if (roadLeftToLine(drawn, track) > GATE_RULES.closeDistance) return { ok: false, message: 'Complete one lap and finish anywhere across the start/finish line.', point: drawn[recorded - 1] };
  }
  return null;
}

export function compileRoute(input: DrawSample[], track: TrackDefinition): RouteResult {
  if (input.some(p => !Number.isFinite(p.x) || !Number.isFinite(p.z) || !Number.isFinite(p.time))) return { ok: false, message: 'The drawing was interrupted. Please redraw your lap.' };
  if (input.length < 12) return { ok: false, message: 'Start on the line or just behind it. Draw one lap.' };
  if (!canStartDrawing(input[0], track)) return { ok: false, message: `Start anywhere across the line or up to ${GATE_RULES.leadIn} metres behind it.`, point: track.start };
  if (input.some((p, i) => i > 0 && p.time < input[i - 1].time)) return { ok: false, message: 'The drawing was interrupted. Please redraw your lap.' };
  const trimmed = trimDrawing(input, track);
  if (!trimmed.ok) return trimmed;
  const gap = continuityError(trimmed, track);
  if (gap) return gap;
  let samples = compressDrawingPauses(trimmed.samples);
  if (samples.length < 12) return { ok: false, message: 'Draw all the way around the circuit.' };
  if (track.sections || track.terrain) samples = annotateRoad(samples, track);
  const rawDuration = samples.at(-1)!.time / 1000;
  const cleaned = cleanDrawnRoute(samples, track, true);
  // Erase corrections before resampling so their clocks cannot contaminate a retained segment.
  samples = prepareDrawingSamples(cleaned.samples);
  if (samples.length < 12) return { ok: false, message: 'Start in the glowing box and draw one complete lap the way its arrows point.', point: input[0] };
  const rawError = validateLap(samples, track).error;
  if (rawError) return rawError;
  const speeds = gestureSpeeds(samples, track.length);
  const connection = joinLap(samples, track);
  const joinedError = validateLap(connection.samples, track).error; if (joinedError) return joinedError;
  const smoothed = connection.samples.map((p, i) => {
    if (i === 0 || i === samples.length - 1) return p;
    const blended = mix(p, mix(connection.samples[i - 1], connection.samples[i + 1], 0.5), 0.3);
    return { ...blended, time: p.time };
  });
  const positions = smoothed, ds = cumulative(positions), total = ds[ds.length - 1];
  const count = Math.max(120, Math.ceil(total / 0.7));
  let index = 0;
  let points = Array.from({ length: count + 1 }, (_, i) => {
    const s = total * i / count;
    while (index < ds.length - 2 && ds[index + 1] < s) index++;
    const t = clamp((s - ds[index]) / Math.max(1e-6, ds[index + 1] - ds[index]), 0, 1);
    return { ...mix(positions[index], positions[index + 1], t), distance: s, desiredSpeed: lerp(speeds[index], speeds[index + 1], t), curvature: 0 };
  });
  const original = points.map(p => ({ ...p }));
  // Filter tiny direction changes in metres; keep the player's intended line within 0.8 m.
  for (let pass = 0; pass < 3; pass++) {
    const previous = points;
    points = previous.map((p, i) => {
      if (i === 0 || i === count) return p;
      const neighbors = [-3, -1, 1, 3].map(offset => previous[modulo(i + offset, count)]);
      const average = { x: neighbors.reduce((sum, n) => sum + n.x, 0) / 4, z: neighbors.reduce((sum, n) => sum + n.z, 0) / 4 };
      const candidate = mix(p, average, 0.4), gap = distance(candidate, original[i]);
      return { ...p, ...mix(original[i], candidate, Math.min(1, 0.8 / Math.max(1e-9, gap))) };
    });
  }
  // Lock a short forward tangent after filtering, before distance resampling. Otherwise
  // filtering can tilt the two sides differently even though their shared anchor agrees.
  const anchorAcross = gateCoordinates(points[0], track).across;
  points = points.map(p => p.distance < 1.5 || total - p.distance < 1.5
    ? { ...p, ...gatePoint(track, anchorAcross, gateCoordinates(p, track).along) } : p);
  const geometry = points;
  const radius = Math.max(2, Math.round(PACE_FILTER.compiledRadius / (total / count)));
  const filteredSpeeds = points.map((_, i) => {
    let sum = 0, weights = 0;
    for (let offset = -radius; offset <= radius; offset++) {
      const weight = radius + 1 - Math.abs(offset);
      sum += original[modulo(i + offset, count)].desiredSpeed * weight; weights += weight;
    }
    return sum / weights;
  });
  // Recompute distances after smoothing so sampling and physical route progress agree.
  const smoothDistances = cumulative(geometry), smoothLength = smoothDistances.at(-1)!;
  index = 0;
  points = Array.from({ length: count + 1 }, (_, i) => {
    const s = smoothLength * i / count;
    while (index < count - 1 && smoothDistances[index + 1] < s) index++;
    const t = clamp((s - smoothDistances[index]) / Math.max(1e-9, smoothDistances[index + 1] - smoothDistances[index]), 0, 1);
    return { ...mix(geometry[index], geometry[index + 1], t), distance: s, desiredSpeed: lerp(filteredSpeeds[index], filteredSpeeds[index + 1], t), curvature: 0 };
  });
  points=annotateRoad(points,track);
  const lap = validateLap(points, track);
  if (lap.error) return lap.error;
  for (let i = 0; i < count; i++) {
    const a = points[modulo(i - 6, count)], b = points[i], c = points[(i + 6) % count];
    const ab = distance(a, b), bc = distance(b, c), ac = distance(a, c);
    points[i].curvature = 2 * Math.abs((b.x - a.x) * (c.z - a.z) - (b.z - a.z) * (c.x - a.x)) / Math.max(1e-6, ab * bc * ac);
  }
  points[count].curvature = points[0].curvature;
  const seamSpeed = (points[0].desiredSpeed + points[count].desiredSpeed) / 2;
  points[0].desiredSpeed = points[count].desiredSpeed = seamSpeed;
  // Accept the line as drawn. Stretches the car cannot drive become hazards: it crashes or
  // falls there and is reset just past them (see RaceSimulation.recover).
  const support = assessSupports(points, track), shortcuts = assessHopShortcuts(points, track);
  if(track.decks){const retained=new Set(deckCrossings(samples,track).map(c=>c.id));support.jumps=support.jumps.filter(id=>retained.has(id));const final=deckCrossings(points,track).filter(c=>support.jumps.includes(c.id));for(let i=0;i<points.length;i++)if(!support.unsupported[i]&&!vehicleSupportedForRoute(points,i,track)&&!final.some(c=>points[i].distance>=c.entryDistance-track.carLength&&points[i].distance<=c.exitDistance))support.unsupported[i]=true;}
  const hazards = hazardSpans(points, routeContacts(points, track, shortcuts.obstacles), support.unsupported, lap.course, track, smoothLength);
  return { ok: true, drawing: { leadIn: trimmed.leadIn, tail: trimmed.tail, joined: connection.joined }, route: { version: COMPILER_VERSION, trackId: track.id, trackVersion: track.version, points, length: smoothLength, drawingDuration: rawDuration, ...(support.jumps.length ? { jumps: support.jumps } : {}),...(track.decks?{crossings:deckCrossings(points,track).filter(c=>support.jumps.includes(c.id))}:{}), ...(shortcuts.traversals.length ? { hopShortcuts: shortcuts.traversals } : {}), ...(hazards.length ? { hazards } : {}), ...(cleaned.removedPoints ? { cleanup: { removedPoints: cleaned.removedPoints, removedSeconds: cleaned.removedSeconds } } : {}) } };
}

export function sampleRoute(route: CompiledRoute, value: number) {
  const s = modulo(value, route.length), index = clamp(Math.floor(s / route.length * (route.points.length - 1)), 0, route.points.length - 2);
  const a = route.points[index], b = route.points[index + 1], t = clamp((s - a.distance) / (b.distance - a.distance || 1), 0, 1);
  return { ...mix(a, b, t), desiredSpeed: lerp(a.desiredSpeed, b.desiredSpeed, t), curvature: lerp(a.curvature, b.curvature, t), heading: Math.atan2(b.x - a.x, b.z - a.z) };
}

/** Used for route fixtures and a clearly labelled optional practice line. */
export function createPracticeSamples(track: TrackDefinition, durationSeconds = 7, jumpBranch: boolean | string = false): DrawSample[] {
  const selected = typeof jumpBranch === 'string' ? track.hopShortcuts?.find(s => s.id === jumpBranch) : jumpBranch ? track.jumps?.[0] : undefined;
  if (selected) {
    const j = selected, a = track.distances.findIndex(d => d >= j.entryProgress), b = track.distances.findIndex(d => d >= j.exitProgress), branchDistances = cumulative(j.branch);
    const branch = Array.from({ length: 78 }, (_, i) => samplePolyline(j.branch, branchDistances, i / 77 * branchDistances.at(-1)!));
    const points = [...track.centerline.slice(0, a), ...branch, ...track.centerline.slice(b)], ds = cumulative(points);
    return annotateRoad(points,track).map((p, i) => ({ ...p, time: ds[i] / ds.at(-1)! * durationSeconds * 1000 }));
  }
  return track.centerline.map((p, i) => ({ ...p, time: track.distances[i] / track.length * durationSeconds * 1000 }));
}
