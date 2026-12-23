/**
 * NET-03.1.1 (c): the 26 protocol traces (fixtures/net/protocol/traces) as the C# room must reproduce them. Runs in the
 * determinism worker, so every simulation uses the shared math (Q146), from the corpus-u2 lines cut to what a `line`
 * message carries. Each trace and each of its negative controls also returns its outcome, which
 * tests/unit/net-trace.test.ts holds against the trace's own expectations. Format: fixtures/net/server/README.md.
 */
import { readdirSync, readFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
import type { CorpusRace } from './net-corpus.ts';
import { drawSamples, encodeLine, wireSamples } from './net-lines.ts';
import { PROTOCOL_VERSION } from './net-messages.ts';
import { DRAFT_TIMING, runTrace, type Timing, type TraceSpec, type WireBoundary, type WireMessage } from './net-trace.ts';
import type { DrawSample } from '../../src/core/types.ts';

const COUNTDOWN = 60;
const TRACES = new URL('../../fixtures/net/protocol/traces/', import.meta.url);

interface TraceFile { name: string; corpus: string; ticks: number; timing?: Partial<Timing>; arrival?: TraceSpec['arrival'];
  clients: TraceSpec['clients']; controls?: { ablate: NonNullable<TraceSpec['ablate']> }[] }
export interface ServerTrace {
  trace: string; protocol: number; race: string; circuit: string; laps: number; gridRotation: number; countdownTicks: number;
  timing: Timing; lines: string[]; lastBoundary: number; boundaries: WireBoundary[]; ticks: number; hashes: string;
}
type Run = ReturnType<typeof runTrace>;
export type TraceOutcome = Pick<Run, 'results' | 'recoveries' | 'stats' | 'server' | 'bootstraps' | 'agreement' | 'appliedOrder' | 'judged' | 'sentSequences'>;
export interface TraceRun { file: string; ablate: string | null; error: string | null; outcome: TraceOutcome | null }

/** The reference speaks version 1 without its envelope; the recording adds the version 2 envelope and line form. */
function versionTwo({ seat, connection, message }: WireMessage): WireMessage {
  const lines = message.t === 'start' && { lines: (message.lines as { seat: number; samples: DrawSample[] }[])
    .map(line => ({ seat: line.seat, samples: encodeLine(wireSamples(line.samples)) })) };
  return { seat, connection, message: { ns: 'rr-native', v: PROTOCOL_VERSION, ...message, ...lines } };
}

export default function recordServerTraces(): { recordings: { file: string; trace: ServerTrace }[]; runs: TraceRun[] } {
  const recordings: { file: string; trace: ServerTrace }[] = [], runs: TraceRun[] = [];
  for (const name of readdirSync(TRACES).filter(f => f.endsWith('.json')).sort()) {
    const file = name.slice(0, -'.json'.length);
    const trace = JSON.parse(readFileSync(new URL(name, TRACES), 'utf8')) as TraceFile;
    const race = JSON.parse(gunzipSync(readFileSync(new URL(`../../fixtures/net/corpus-u2/${trace.corpus}.json.gz`, import.meta.url))).toString('utf8')) as CorpusRace;
    const lines = race.lines.map(line => drawSamples(wireSamples(line)));
    const play = (ablate?: TraceSpec['ablate'], record?: TraceSpec['record']) => runTrace({ lines, circuit: race.circuit, laps: race.laps,
      gridRotation: race.gridRotation, countdown: COUNTDOWN, ticks: trace.ticks, timing: trace.timing, arrival: trace.arrival, clients: trace.clients, ablate, record });
    const keep = (ablate: string | null, run: () => Run): Run | null => {
      try {
        const out = run();
        const { results, recoveries, stats, server, bootstraps, agreement, appliedOrder, judged, sentSequences } = out;
        runs.push({ file, ablate, error: null, outcome: { results, recoveries, stats, server, bootstraps, agreement, appliedOrder, judged, sentSequences } });
        return out;
      } catch (error) {
        runs.push({ file, ablate, error: (error as Error).message, outcome: null });
        return null;
      }
    };
    const boundaries: WireBoundary[] = [];
    const out = keep(null, () => play(undefined, b => boundaries.push({ ...b, received: b.received.map(versionTwo), sent: b.sent.map(versionTwo) })));
    if (out) recordings.push({ file, trace: { trace: trace.name, protocol: PROTOCOL_VERSION, race: race.id, circuit: race.circuit, laps: race.laps,
      gridRotation: race.gridRotation, countdownTicks: COUNTDOWN, timing: { ...DRAFT_TIMING, ...trace.timing }, lines: race.lines.map(line => encodeLine(wireSamples(line))),
      lastBoundary: trace.ticks, boundaries, ticks: out.serverTick, hashes: [...out.hashes.entries()].sort(([a], [b]) => a - b).map(([, hash]) => hash).join('') } });
    for (const { ablate } of trace.controls ?? []) keep(ablate, () => play(ablate));
  }
  return { recordings, runs };
}
