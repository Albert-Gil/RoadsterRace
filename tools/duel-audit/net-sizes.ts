/**
 * NET-03.1.1 (a) and (d): runs in the determinism worker (shared math, Q146). `lines` replays corpus-u2 races from the
 * version 2 line form and reports the first tick that differs; `six-laps` records six-car, six-lap races with the
 * corpus press schedule on every circuit, with the size of each scheduled checkpoint message in its JSON form. The C#
 * tool replays those files and adds the compact sizes. Command: measure-net-sizes.mjs.
 */
import type { DeterministicContext } from '../determinism/harness.ts';
import { encodeSnapshot, raceSnapshot, replayRace, runRace, SNAPSHOT_EVERY_TICKS, type CorpusRace } from './net-corpus.ts';
import { decodeLine, drawSamples, encodeLine, wireSamples } from './net-lines.ts';
import { PROTOCOL_VERSION } from './net-messages.ts';

export type SizeInput = { mode: 'lines'; races: CorpusRace[] } | { mode: 'six-laps'; races: CorpusRace[] };
const MAX_TICKS = 60_000, LAPS = 6;

const wireRace = (race: CorpusRace): CorpusRace => ({ ...race, lines: race.lines.map(line => drawSamples(decodeLine(encodeLine(wireSamples(line))))) });

/** Bytes of a scheduled checkpoint message at `tick`, with an empty `state`, and of the JSON `state` it would carry. */
function checkpointBytes(race: Parameters<typeof raceSnapshot>[0], hash: string, seats: number, presses: CorpusRace['presses']) {
  const tick = race.tick, judged = presses.filter(p => p.tick <= tick);
  const sequence = new Map<number, number>();
  const numbered = judged.map(p => { sequence.set(p.seat, (sequence.get(p.seat) ?? 0) + 1); return { seat: p.seat, ability: p.ability, sequence: sequence.get(p.seat)!, tick: p.tick }; });
  const envelope = { ns: 'rr-native', v: PROTOCOL_VERSION, t: 'checkpoint', round: 1, reason: 'scheduled', tick, hash, state: '',
    acks: Array.from({ length: seats }, (_, seat) => ({ seat, sequence: sequence.get(seat) ?? 0 })), pending: numbered.filter(p => p.tick === tick) };
  return { tick, envelope: Buffer.byteLength(JSON.stringify(envelope)), jsonState: Buffer.byteLength(JSON.stringify(encodeSnapshot(raceSnapshot(race)))) };
}

export default function sizes(_context: DeterministicContext, input: SizeInput) {
  if (input.mode === 'lines') {
    return input.races.flatMap(race => {
      const divergence = replayRace(wireRace(race));
      return divergence ? [{ id: race.id, tick: divergence.tick, expected: divergence.expected, actual: divergence.actual }] : [];
    });
  }
  return input.races.map(race => {
    const seats = race.lines.length, hashes: string[] = [], wire = wireRace(race);
    // The schedule is only known as the race runs, so the first run records it and the checkpoints are measured in the second.
    const first = runRace(race.circuit, LAPS, race.gridRotation, wire.lines, 'schedule', (_tick, hash) => hashes.push(hash), MAX_TICKS);
    if (!first.race.finished) throw new Error(`${race.circuit}: not finished within ${MAX_TICKS} ticks`);
    const checkpoints: ReturnType<typeof checkpointBytes>[] = [];
    runRace(race.circuit, LAPS, race.gridRotation, wire.lines, first.used, (tick, hash, r) => {
      if (hash !== hashes[tick]) throw new Error(`${race.circuit}: the second run differs at tick ${tick}`);
      if (tick && tick % SNAPSHOT_EVERY_TICKS === 0) checkpoints.push(checkpointBytes(r, hash, seats, first.used));
    }, MAX_TICKS);
    return { id: `${race.circuit}-${seats}p-${LAPS}l`, circuit: race.circuit, laps: LAPS, gridRotation: race.gridRotation, lines: wire.lines,
      presses: first.used, ticks: first.race.tick, hashes: hashes.join(''), checkpoints, summary: first.summary };
  });
}
