import { readdirSync, readFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
import { describe, expect, it } from 'vitest';
import corpusIndex from '../../fixtures/net/corpus-u2/index.json';
import { findCircuit } from '../../src/content/circuits';
import { runDeterministicTask } from '../../tools/determinism/harness';
import { currentVersions, type CorpusRace } from '../../tools/duel-audit/net-corpus';
import { decodeLine, encodeLine, lineProblem, MAX_LINE_SAMPLES, SAMPLE_CHARS, type WireSample } from '../../tools/duel-audit/net-lines';
import { checkMessage, MAX_STATE_CHARS, MESSAGES, PROTOCOL_VERSION } from '../../tools/duel-audit/net-messages';
import { checkpointShapeProblem } from '../../tools/duel-audit/net-trace';
import type { ServerTrace } from '../../tools/duel-audit/server-traces';

// NET-03.1.1: protocol version 2 (docs/NET_PROTOCOL_V1.md): its examples, its line form and the messages in the recorded
// server traces. The compact checkpoint is read in C# only: ProtocolExampleTests restores these same examples.
const dir = new URL('../../fixtures/net/server/', import.meta.url);
const load = (path: string) => JSON.parse(readFileSync(new URL(path, dir), 'utf8')) as unknown;
const files = (sub: string) => readdirSync(new URL(`${sub}/`, dir)).filter(f => f.endsWith('.json')).sort();
const corpusRace = (id: string) => JSON.parse(gunzipSync(readFileSync(new URL(`../corpus-u2/${id}.json.gz`, dir))).toString('utf8')) as CorpusRace;

describe('native room protocol version 2 examples', () => {
  it('covers every message type with a valid example', () => {
    const types = new Set(files('protocol/valid').map(f => (load(`protocol/valid/${f}`) as { t: string }).t));
    expect([...types].sort()).toEqual(Object.keys(MESSAGES).sort());
  });
  it.each(files('protocol/valid'))('valid/%s is well formed and round-trips through JSON unchanged', file => {
    const text = readFileSync(new URL(`protocol/valid/${file}`, dir), 'utf8');
    expect(checkMessage(JSON.parse(text))).toBeNull();
    expect(`${JSON.stringify(JSON.parse(text), null, 2)}\n`).toBe(text.replace(/\r\n/g, '\n'));
  });
  it.each(files('protocol/invalid'))('invalid/%s fails its stated check', file => {
    const { expect: reason, detail, needs, message } = load(`protocol/invalid/${file}`) as { expect: string; detail: string; needs?: string; message: unknown };
    // Marked examples pass every check that needs no race, so a receiver that skips the scratch restore would accept them.
    if (needs) expect({ needs, found: checkMessage(message) }).toEqual({ needs: 'restore', found: null });
    else expect(checkMessage(message)).toEqual({ reason, detail });
  });
  it('states the versions of this code, contact version 3 included', () => {
    const { versions } = load('protocol/valid/join-create.json') as { versions: unknown };
    const { rules, compiler, contact, track, stateHash } = currentVersions(findCircuit('coastal-launch').track);
    expect(versions).toEqual({ protocol: PROTOCOL_VERSION, rules, compiler, contact, track, stateHash });
    expect(contact).toBe(3);
  });
  it('takes its checkpoint from the recorded race, presses included', () => {
    const message = load('protocol/valid/checkpoint.json') as { tick: number; hash: string; state: string; acks: unknown; pending: unknown };
    const race = corpusRace('coastal-launch-2p-1l');
    expect(message.hash).toBe(race.hashes.slice(message.tick * 16, message.tick * 16 + 16));
    expect(message.state.length).toBeLessThan(MAX_STATE_CHARS);
    const judged = race.presses.filter(p => p.tick <= message.tick), count = (seat: number) => judged.filter(p => p.seat === seat).length;
    expect(message.acks).toEqual([0, 1].map(seat => ({ seat, sequence: count(seat) })));
    expect(message.pending).toEqual(judged.filter(p => p.tick === message.tick).map(p => ({ seat: p.seat, ability: p.ability, sequence: count(p.seat), tick: p.tick })));
  });
});

describe('version 2 line form', () => {
  it('is exact, for unusual numbers too, at 32 characters per sample', () => {
    const samples: WireSample[] = [[-0, 5e-324, 0], [0.1 + 0.2, -1499.9999999999998, 16.666666666666668], [Number.MAX_VALUE, -Number.MIN_VALUE, 3_600_000]];
    const text = encodeLine(samples), back = decodeLine(text);
    expect(text).toHaveLength(samples.length * SAMPLE_CHARS);
    expect(back.flat().every((v, i) => Object.is(v, samples.flat()[i]))).toBe(true);
  });
  it('refuses a line over the limit by its length alone, before decoding', () => {
    expect(lineProblem('A'.repeat(MAX_LINE_SAMPLES * SAMPLE_CHARS))).toBeNull();
    expect(lineProblem('*'.repeat((MAX_LINE_SAMPLES + 1) * SAMPLE_CHARS))).toBe('line: too many samples');
  });
  it('replays a race on every circuit from the wire form with every recorded hash', async () => {
    const races = corpusIndex.list.filter(entry => entry.seats === 2 && !entry.id.endsWith('hazard')).map(entry => corpusRace(entry.id));
    expect(new Set(races.map(race => race.circuit)).size).toBe(10);
    const { result } = await runDeterministicTask(new URL('../../tools/duel-audit/net-sizes.ts', import.meta.url), { mode: 'lines', races });
    expect(result).toEqual([]);
  }, 600_000);
});

describe('recorded server traces', () => {
  it.each(readdirSync(new URL('traces/', dir)).filter(f => f.endsWith('.json.gz')).sort())('%s holds version 2 messages', file => {
    const trace = JSON.parse(gunzipSync(readFileSync(new URL(`traces/${file}`, dir))).toString('utf8')) as ServerTrace;
    expect(trace.protocol).toBe(PROTOCOL_VERSION);
    const { state, hash } = load('protocol/valid/checkpoint.json') as Record<string, unknown>, welcome = load('protocol/valid/welcome.json') as Record<string, unknown>;
    for (const { message } of trace.boundaries.flatMap(b => b.sent)) {
      if (message.t === 'checkpoint') {
        // The reference sends its state as JSON; the C# room is held to the hash (README.md).
        expect(checkpointShapeProblem(message, trace.lines.length)).toBeNull();
        expect(checkMessage({ ...message, state, hash })).toBeNull();
        expect(message.hash).toBe(trace.hashes.slice((message.tick as number) * 16, (message.tick as number) * 16 + 16));
      } else expect(checkMessage(message.t === 'welcome' ? { ...welcome, ...message } : message)).toBeNull();
    }
    for (const { message } of trace.boundaries.flatMap(b => b.received)) if (message.t !== 'join') expect(checkMessage(message)).toBeNull();
  });
});
