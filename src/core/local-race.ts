import { clamp, lerp, modulo, projectToPolyline } from './geometry';
import { ARCH_MAX_SEATS, GRID_ROW_SIZE } from './seat-limits';
import { barrierContact } from './barriers';
import { projectCourse } from './route-cleanup';
import { vehicleContact, CONTACT_RULES } from './vehicle-contact';
import { createContactLog, stepRacers } from './stepping';
import { RaceSimulation, RULES } from './simulation';
import { DEFAULT_LAPS, validateLapCount } from './race-options';
import type { CompiledRoute, RaceEvent, TrackDefinition } from './types';
import { startGate } from './start-finish';
import { vehicleSupported } from './support';

export interface Standing {
  player: number;
  rank: number;
  progress: number;
  finished: boolean;
  finishTime: number | null;
}

export function gridPose(track: TrackDefinition, slot: number, across?: number, row = Math.floor(slot / 2)) {
  const gate = startGate(track), a = gate.center, heading = Math.atan2(gate.forward.x, gate.forward.z);
  const back = Math.max(3.2, track.carLength / 2 + .4) + row * (track.carLength + .5);
  const side = across ?? (slot % 2 ? 1 : -1) * Math.max(1.6, track.carWidth / 2 + .2);
  return { x: a.x - Math.sin(heading) * back + Math.cos(heading) * side, z: a.z - Math.cos(heading) * back - Math.sin(heading) * side, heading };
}
/**
 * Multi-car races start side by side, every car in a row the same distance behind the line. Up to `GRID_ROW_SIZE`
 * cars share one row; five to eight start in two rows of up to four (owner decision Q1), the back row's members
 * rotating with `rotation` (each race or Grand Prix round) so every driver takes it equally often while player
 * indices stay put. Within a row cars keep the lateral order of their drawn gate anchors (ties follow the rotation)
 * and stay as close to them as a car-width gap allows. If the rows are not clear and supported everywhere, they move
 * back together; only a gate too cramped for any row falls back to the staggered placement.
 */
export function startingGrid(track: TrackDefinition, routes: CompiledRoute[], rotation = 0) {
  const n = routes.length, players = routes.map((_, player) => player);
  const rows = n <= GRID_ROW_SIZE ? [players]
    : [players.filter(p => modulo(p + rotation, n) < GRID_ROW_SIZE), players.filter(p => modulo(p + rotation, n) >= GRID_ROW_SIZE)];
  const layouts = rows.map(members => rowLayout(track, routes, members, rotation));
  if (layouts.every(Boolean)) for (let base = 0; base < 4; base++) {
    const placed = layouts.map((layout, k) => layout!.across.map(value => gridPose(track, 0, value, base + k)));
    if (placed.every(row => row.every(p => clearStart(track, p)))) {
      const result = new Array<ReturnType<typeof gridPose>>(n);
      layouts.forEach((layout, k) => layout!.order.forEach((o, i) => { result[o.player] = placed[k][i]; }));
      return result;
    }
  }
  return staggeredGrid(track, routes, rotation);
}
/** One row's lateral positions: anchor order (ties by rotated slot), at least a car width plus a gap apart, inside the gate. */
function rowLayout(track: TrackDefinition, routes: CompiledRoute[], members: number[], rotation: number) {
  const gate = startGate(track), right = { x: gate.forward.z, z: -gate.forward.x };
  const limit = (gate.width - track.carWidth) / 2 - 0.2, gap = track.carWidth + 0.45;
  const order = members.map(player => {
    const anchor = routes[player].points[0];
    return { player, slot: modulo(player + rotation, routes.length), preferred: clamp((anchor.x - gate.center.x) * right.x + (anchor.z - gate.center.z) * right.z, -limit, limit) };
  }).sort((a, b) => a.preferred - b.preferred || a.slot - b.slot);
  const across = order.map(o => o.preferred);
  for (let i = 1; i < across.length; i++) across[i] = Math.max(across[i], across[i - 1] + gap);
  across[across.length - 1] = Math.min(across[across.length - 1], limit);
  for (let i = across.length - 2; i >= 0; i--) across[i] = Math.min(across[i], across[i + 1] - gap);
  return across[0] >= -limit - 1e-9 ? { order, across } : null;
}
function clearStart(track: TrackDefinition, p: ReturnType<typeof gridPose>) {
  return !barrierContact(p, p.heading, track, 0.15) && vehicleSupported(p, p.heading, track);
}
/** Fallback: each driver near their own crossing anchor, in staggered rows, without overlapping a neighbour. */
function staggeredGrid(track: TrackDefinition, routes: CompiledRoute[], rotation = 0) {
  const gate = startGate(track), right = { x: gate.forward.z, z: -gate.forward.x };
  const limit = (gate.width - track.carWidth) / 2 - 0.2;
  const occupied: ReturnType<typeof gridPose>[] = [], poses = new Array<ReturnType<typeof gridPose>>(routes.length);
  for (let slot = 0; slot < routes.length; slot++) {
    const player = modulo(slot - rotation, routes.length), anchor = routes[player].points[0];
    const preferred = clamp((anchor.x - gate.center.x) * right.x + (anchor.z - gate.center.z) * right.z, -limit, limit);
    const candidates = [preferred, ...Array.from({ length: Math.ceil(limit * 8) + 1 }, (_, i) => clamp(-limit + i * 0.25, -limit, limit))];
    candidates.sort((a, b) => Math.abs(a - preferred) - Math.abs(b - preferred));
    // Identical edge anchors may need four staggered rows. Prefer a clear row
    // behind that anchor over forcing a large sideways detour across the start.
    const rows = Array.from({length: 4 - Math.floor(slot / 2)}, (_,i)=>Math.floor(slot / 2)+i);
    const near = candidates.filter(across => Math.abs(across-preferred) <= .3);
    const options = [...rows.flatMap(row=>near.map(across=>gridPose(track,slot,across,row))), ...rows.flatMap(row=>candidates.map(across=>gridPose(track,slot,across,row)))];
    const pose = options.find(p => {
      const body = { position: p, velocity: { x: 0, z: 0 }, heading: p.heading };
      return clearStart(track, p)
        && !occupied.some(other => vehicleContact(body, { position: other, velocity: { x: 0, z: 0 }, heading: other.heading }, { ...track, carWidth: track.carWidth + 0.25 }));
    });
    if (!pose) throw new Error('The starting grid has no safe space for this driver.');
    poses[player] = pose; occupied.push(pose);
  }
  return poses;
}
/** Owns one shared clock; each car retains independent physics and ability state. */
export class LocalRace {
  readonly racers: RaceSimulation[];
  private courseMaps: number[][];
  tick = 0;
  private contacts = createContactLog();
  get contactCount() { return this.contacts.count; }

  constructor(readonly routes: CompiledRoute[], readonly track: TrackDefinition, readonly lapCount: number = DEFAULT_LAPS, readonly gridRotation = 0) {
    validateLapCount(lapCount);
    if (routes.length < 1 || routes.length > ARCH_MAX_SEATS) throw new Error(`A local race needs one to ${ARCH_MAX_SEATS} players.`);
    if (routes.some(route => route.trackId !== track.id)) throw new Error('All players must race on the same circuit.');
    this.racers = routes.map(route => new RaceSimulation(route, track, lapCount));
    const grid = routes.length > 1 ? startingGrid(track, routes, gridRotation) : [];
    if (routes.length > 1) this.racers.forEach((racer, i) => {
      const pose = grid[i];
      if (barrierContact(pose, pose.heading, track)) throw new Error('The starting grid is blocked.');
      racer.state.position = { x: pose.x, z: pose.z }; racer.state.heading = pose.heading; racer.gridPending = true;
    });
    // Rank by progress around the common circuit, not by metres along differently sized lines.
    this.courseMaps = routes.map(route => {
      const projected = route.points.map(point => track.jumps?.length || track.hopShortcuts?.length ? projectCourse(point, track).progress : projectToPolyline(point, track.centerline, track.distances).progress);
      let unwrapped = 0;
      const values = [0];
      for (let i = 1; i < projected.length; i++) {
        let delta = projected[i] - projected[i - 1];
        if (delta < -track.length / 2) delta += track.length;
        if (delta > track.length / 2) delta -= track.length;
        unwrapped += delta;
        values.push(Math.max(values[i - 1], unwrapped));
      }
      const length = values.at(-1)!;
      return values.map(value => clamp(value / Math.max(1e-9, length), 0, 1) * track.length);
    });
  }

  get time() { return this.tick * RULES.dt; }
  get ghostStartRemaining() { return this.racers.length > 1 ? Math.max(0, CONTACT_RULES.ghostStartSeconds - this.time) : 0; }
  get finished() { return this.racers.every(racer => racer.state.finished); }
  pressThrust(player: number) { return this.racers[player]?.pressThrust() ?? false; }
  pressHop(player: number) { return this.racers[player]?.pressHop() ?? false; }
  clearCommands() { this.racers.forEach(racer => racer.clearCommands()); }
  step() {
    if (this.finished) return;
    stepRacers(this.racers, this.track, this.time, this.contacts);
    this.tick++;
  }
  drainEvents(): (RaceEvent & { player: number })[] {
    return [...this.contacts.events.splice(0), ...this.racers.flatMap((racer, player) => racer.drainEvents().map(event => ({ ...event, player })))];
  }
  courseProgress(player: number) {
    const racer = this.racers[player], route = this.routes[player], values = this.courseMaps[player];
    if (racer.state.finished) return this.lapCount * this.track.length;
    const laps = Math.floor(racer.state.distance / route.length);
    const t = modulo(racer.state.distance, route.length) / route.length * (values.length - 1);
    const i = Math.min(values.length - 2, Math.floor(t));
    return laps * this.track.length + lerp(values[i], values[i + 1], t - i);
  }
  standings(): Standing[] {
    const ordered = this.racers.map((racer, player) => ({ player, progress: this.courseProgress(player), finished: racer.state.finished, finishTime: racer.state.finishTime, rank: 0 }));
    // Displayed hundredths define a tie; array order must never award a false winner.
    const hundredths = (value: number) => Math.round(value * 100);
    ordered.sort((a, b) => {
      if (a.finished !== b.finished) return a.finished ? -1 : 1;
      return a.finished ? hundredths(a.finishTime!) - hundredths(b.finishTime!) : b.progress - a.progress;
    });
    ordered.forEach((standing, i) => {
      const previous = ordered[i - 1];
      const tied = previous && standing.finished === previous.finished && (standing.finished
        ? hundredths(standing.finishTime!) === hundredths(previous.finishTime!)
        : Math.abs(standing.progress - previous.progress) < 0.01);
      standing.rank = tied ? previous.rank : i + 1;
    });
    return ordered;
  }
}
