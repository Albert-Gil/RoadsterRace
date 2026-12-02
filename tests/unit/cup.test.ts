import { describe, expect, it } from 'vitest';
import { createServer } from 'node:http';
import type { AddressInfo } from 'node:net';
import { findCircuit } from '../../src/content/circuits';
import { compileRoute, createPracticeSamples } from '../../src/core/route';
import { LocalRace } from '../../src/core/local-race';
import { normalizeCupCode } from '../../src/cup/codes';
import { cupDrawingAtExpiry } from '../../src/cup/drawing-limit';
import { circuitPlaces, cupStandings, CUP_RETENTION_MS } from '../../src/cup/protocol';
import { checkRoomCode } from '../../src/duels/codes';
import { CupService } from '../../server/cup/service';
import { MemoryCupStore } from '../../server/cup/store';
import { cupHandler, CupRateLimiter } from '../../server/cup/http';
import { readPresses, simulateRun } from '../../server/cup/runs';

const day = 24 * 3600_000;
const line = (id: string, seconds = 8) => createPracticeSamples(findCircuit(id).track, seconds).map(p => [p.x, p.z, p.time]);
function setup(start = 1_000_000) {
  const clock = { t: start }, store = new MemoryCupStore(), service = new CupService(store, { now: () => clock.t });
  return { clock, store, service };
}
const circuits = ['coastal-launch', 'golden-gate', 'santa-monica'];

describe('Weekend Cup scoring', () => {
  it('shares a place for equal times and gives no place without a finish', () => {
    const places = circuitPlaces([{ player: 'a', time: 30 }, { player: 'b', time: 29.5 }, { player: 'c', time: 30 }, { player: 'd', time: null }, { player: 'e', time: 31 }]);
    expect(Object.fromEntries(places)).toEqual({ b: { place: 1, points: 10 }, a: { place: 2, points: 6 }, c: { place: 2, points: 6 }, e: { place: 4, points: 3 }, d: { place: null, points: 0 } });
    const many = circuitPlaces(Array.from({ length: 8 }, (_, i) => ({ player: 'p' + i, time: 20 + i })));
    expect([...many.values()].map(p => p.points)).toEqual([10, 6, 4, 3, 2, 1, 0, 0]);
  });
  it('ranks by total points, then circuits finished, then total time', () => {
    const runs = [
      { player: 'a', circuit: 'x', time: 30 }, { player: 'b', circuit: 'x', time: 31 }, { player: 'c', circuit: 'x', time: null },
      { player: 'a', circuit: 'y', time: 41 }, { player: 'b', circuit: 'y', time: 40 },
    ];
    const table = cupStandings(['a', 'b', 'c', 'd'], ['x', 'y', 'z'], runs);
    expect(table.map(r => [r.player, r.points, r.finished, r.totalTime])).toEqual([['a', 16, 2, 71], ['b', 16, 2, 71], ['c', 0, 0, 0], ['d', 0, 0, 0]]);
    const faster = cupStandings(['a', 'b'], ['x', 'y'], [...runs.slice(0, 2), { player: 'a', circuit: 'y', time: 40.5 }, { player: 'b', circuit: 'y', time: 40 }]);
    expect(faster.map(r => r.player)).toEqual(['a', 'b']);
    expect(faster[0].perCircuit.y).toEqual({ place: 2, points: 6, time: 40.5 });
  });
});

describe('Weekend Cup service', () => {
  it('creates a cup with its creator as the first driver and validates the settings', async () => {
    const { service } = setup();
    await expect(service.create({ name: 'Friday', circuits: ['coastal-launch', 'coastal-launch', 'lax'], laps: 1, deadlineDays: 3 })).rejects.toThrow('cup-invalid');
    await expect(service.create({ name: 'Friday', circuits, laps: 4, deadlineDays: 3 })).rejects.toThrow('cup-invalid');
    await expect(service.create({ name: '', circuits, laps: 1, deadlineDays: 3 })).rejects.toThrow('cup-invalid');
    await expect(service.create({ name: 'Friday', circuits, laps: 1, deadlineDays: 2 })).rejects.toThrow('cup-invalid');
    const made = await service.create({ name: ' Friday Cup ', circuits, laps: 2, deadlineDays: 3, driver: { name: 'Albert', paint: 'crimson' } });
    expect(made.cup).toMatchObject({ name: 'Friday Cup', circuits, laps: 2, closed: false, players: [{ id: made.player, name: 'Albert', paint: 'crimson' }] });
    expect(made.cup.deadline - made.cup.created).toBe(3 * day);
    expect(made.cup.drawSeconds).toBe(30);
    expect(checkRoomCode(made.cup.id).ok).toBe(true);
    await expect(service.create({ name: 'Friday', circuits, laps: 1, deadlineDays: 3, drawSeconds: 45 })).rejects.toThrow('cup-invalid');
    expect((await service.create({ name: 'Fast', circuits, laps: 1, deadlineDays: 1, drawSeconds: 15 })).cup.drawSeconds).toBe(15);
    expect(made.token.length).toBeGreaterThan(20);
    expect(made.cup.versions.tracks['golden-gate']).toBe(findCircuit('golden-gate').track.version);
  });

  it('one counted run per circuit: the line locks at the start and the server computes the time', async () => {
    const { service, clock } = setup();
    const { cup, token, player } = await service.create({ name: 'Cup', circuits, laps: 1, deadlineDays: 1, driver: { name: 'A' } });
    await expect(service.start(cup.id, { token: 'x'.repeat(32), circuit: 'coastal-launch', line: line('coastal-launch') })).rejects.toThrow('not-joined');
    await expect(service.start(cup.id, { token, circuit: 'lax', line: line('lax') })).rejects.toThrow('cup-invalid');
    await expect(service.start(cup.id, { token, circuit: 'coastal-launch', line: [[0, 0, 0]] })).rejects.toThrow('line-invalid');
    const started = await service.start(cup.id, { token, circuit: 'coastal-launch', line: line('coastal-launch') });
    expect(started.deadline).toBeGreaterThan(started.started);
    // Quitting and starting again cannot buy a retry.
    await expect(service.start(cup.id, { token, circuit: 'coastal-launch', line: line('coastal-launch', 7) })).rejects.toThrow('run-exists');
    expect((await service.view(cup.id)).runs).toEqual([{ player, circuit: 'coastal-launch', status: 'running', time: null }]);
    clock.t += 30_000;
    const presses = [{ tick: 200, ability: 'thrust' as const }, { tick: 700, ability: 'hop' as const }];
    const finished = await service.finish(cup.id, { token, circuit: 'coastal-launch', presses, time: 1 } as never);
    // The same line and presses raced locally give exactly the server's time (a claimed time is ignored).
    const track = findCircuit('coastal-launch').track, route = compileRoute(createPracticeSamples(track, 8), track);
    if (!route.ok) throw new Error(route.message);
    const local = new LocalRace([route.route], track, 1);
    while (!local.finished) { for (const p of presses) if (p.tick === local.tick) { if (p.ability === 'hop') local.pressHop(0); else local.pressThrust(0); } local.step(); }
    expect(finished.time).toBe(local.racers[0].state.finishTime);
    expect(finished.cup.standings[0]).toMatchObject({ player, points: 10, finished: 1 });
    // A repeated finish changes nothing.
    expect((await service.finish(cup.id, { token, circuit: 'coastal-launch', presses: [] })).time).toBe(finished.time);
    await expect(service.finish(cup.id, { token, circuit: 'golden-gate', presses: [] })).rejects.toThrow('run-not-found');
    await expect(service.finish(cup.id, { token, circuit: 'coastal-launch', presses: [{ tick: 5, ability: 'hop' }, { tick: 4, ability: 'thrust' }] })).rejects.toThrow('run-invalid');
  });

  it('shows another run only after your own counted run on that circuit, and never in the cup view', async () => {
    const { service } = setup();
    const a = await service.create({ name: 'Cup', circuits, laps: 1, deadlineDays: 1, driver: { name: 'A' } });
    const b = await service.join(a.cup.id, { name: 'B', paint: 'cobalt' });
    await service.start(a.cup.id, { token: a.token, circuit: 'golden-gate', line: line('golden-gate', 9) });
    await service.finish(a.cup.id, { token: a.token, circuit: 'golden-gate', presses: [] });
    await expect(service.watch(a.cup.id, { token: b.token, circuit: 'golden-gate', player: a.player })).rejects.toThrow('watch-locked');
    expect(JSON.stringify(await service.view(a.cup.id))).not.toMatch(/"(line|presses)"/);
    await service.start(a.cup.id, { token: b.token, circuit: 'golden-gate', line: line('golden-gate', 8) });
    await expect(service.watch(a.cup.id, { token: b.token, circuit: 'golden-gate', player: a.player })).rejects.toThrow('watch-locked');
    await service.finish(a.cup.id, { token: b.token, circuit: 'golden-gate', presses: [{ tick: 300, ability: 'thrust' }] });
    const watched = await service.watch(a.cup.id, { token: b.token, circuit: 'golden-gate', player: a.player });
    expect(watched).toMatchObject({ player: a.player, circuit: 'golden-gate', laps: 1, presses: [] });
    expect(watched.line).toEqual(line('golden-gate', 9));
  });

  it('races a run whose presses never arrive once its time is up, with the presses it received', async () => {
    const { service, clock } = setup();
    const { cup, token, player } = await service.create({ name: 'Cup', circuits, laps: 1, deadlineDays: 1, driver: { name: 'A' } });
    const started = await service.start(cup.id, { token, circuit: 'coastal-launch', line: line('coastal-launch') });
    await service.sweep();
    expect((await service.view(cup.id)).runs[0].status).toBe('running');
    clock.t = started.deadline + 1;
    await service.sweep();
    const run = (await service.view(cup.id)).runs[0];
    expect(run).toMatchObject({ player, status: 'done' });
    const track = findCircuit('coastal-launch').track, route = compileRoute(createPracticeSamples(track, 8), track);
    if (!route.ok) throw new Error(route.message);
    expect(run.time).toBe(await simulateRun(route.route, track, 1, []));
  });

  it('closes at the deadline, refuses runs from another version, and deletes cups 30 days after their deadline', async () => {
    const { service, store, clock } = setup();
    const { cup, token } = await service.create({ name: 'Cup', circuits, laps: 1, deadlineDays: 1, driver: { name: 'A' } });
    const newer = new CupService(store, { now: () => clock.t, versions: { physics: 999, compiler: 999 } });
    await expect(newer.start(cup.id, { token, circuit: 'coastal-launch', line: line('coastal-launch') })).rejects.toThrow('cup-version');
    clock.t = cup.deadline;
    expect((await service.view(cup.id)).closed).toBe(true);
    await expect(service.join(cup.id, { name: 'Late' })).rejects.toThrow('cup-closed');
    await expect(service.start(cup.id, { token, circuit: 'coastal-launch', line: line('coastal-launch') })).rejects.toThrow('cup-closed');
    clock.t = cup.deadline + CUP_RETENTION_MS - 1;
    expect(await service.sweep()).toBe(0);
    clock.t = cup.deadline + CUP_RETENTION_MS + 1;
    expect(await service.sweep()).toBe(1);
    await expect(service.view(cup.id)).rejects.toThrow('cup-not-found');
  });

  it('keeps a draft off the counted runs, and one lock still allows only one result', async () => {
    const { service, store } = setup();
    const { cup, token, player } = await service.create({ name: 'Cup', circuits, laps: 1, deadlineDays: 1, driver: { name: 'A' } });
    const partial = line('golden-gate').slice(0, 6);
    await service.saveDraft(cup.id, { token, circuit: 'golden-gate', line: partial });
    expect((await service.view(cup.id)).runs).toEqual([]);
    expect((await service.view(cup.id, token)).myDrafts).toEqual([{ circuit: 'golden-gate' }]);
    expect(JSON.stringify(await service.view(cup.id))).not.toMatch(/"line"/);
    expect((await service.draft(cup.id, { token, circuit: 'golden-gate' })).line).toEqual(partial);
    await service.clearDraft(cup.id, { token, circuit: 'golden-gate' });
    expect((await service.view(cup.id, token)).myDrafts).toEqual([]);
    await service.saveDraft(cup.id, { token, circuit: 'coastal-launch', line: partial });
    await service.start(cup.id, { token, circuit: 'coastal-launch', line: line('coastal-launch') });
    await expect(service.saveDraft(cup.id, { token, circuit: 'coastal-launch', line: partial })).rejects.toThrow('run-exists');
    await expect(service.start(cup.id, { token, circuit: 'coastal-launch', line: line('coastal-launch', 7) })).rejects.toThrow('run-exists');
    expect(await store.getDraft(cup.id, player, 'coastal-launch')).toBeUndefined();
    const settled = await service.finish(cup.id, { token, circuit: 'coastal-launch', presses: [] });
    expect((await service.finish(cup.id, { token, circuit: 'coastal-launch', presses: [] })).time).toBe(settled.time);
    expect((await service.view(cup.id)).runs.filter(r => r.circuit === 'golden-gate')).toEqual([]);
  });

  it('reads presses strictly', () => {
    expect(readPresses([{ tick: 1, ability: 'hop' }, { tick: 2, ability: 'thrust' }])).toHaveLength(2);
    expect(readPresses([{ tick: 2, ability: 'hop' }, { tick: 2, ability: 'thrust' }])).toHaveLength(2);
    expect(readPresses([{ tick: 2, ability: 'hop' }, { tick: 2, ability: 'hop' }])).toBeUndefined();
    for (const bad of [null, {}, [{ tick: -1, ability: 'hop' }], [{ tick: 1.5, ability: 'hop' }], [{ tick: 1, ability: 'boost' }], [{ tick: 2, ability: 'hop' }, { tick: 1, ability: 'hop' }], Array.from({ length: 401 }, (_, i) => ({ tick: i, ability: 'hop' }))])
      expect(readPresses(bad)).toBeUndefined();
  });
});

describe('Speed Cup drawing limit', () => {
  it('completes a usable partial and keeps a short one', () => {
    const track = findCircuit('coastal-launch').track;
    const full = createPracticeSamples(track, 8);
    const partial = full.slice(0, Math.max(2, Math.ceil(full.length * 0.2)));
    const raced = cupDrawingAtExpiry(partial, track);
    expect(raced.kind).toBe('race');
    if (raced.kind === 'race') expect(compileRoute(raced.samples, track).ok).toBe(true);
    expect(cupDrawingAtExpiry(full.slice(0, 2), track).kind).toBe('keep');
    expect(normalizeCupCode(' tiger-7 ')).toBe('TIGER7');
    expect(normalizeCupCode('ABCDEFGH')).toBe('ABCDEFGH');
  });
});

describe('Weekend Cup HTTP API', () => {
  it('serves the cup over open CORS with typed errors and rate limits', async () => {
    const { service } = setup(Date.now());
    const handle = cupHandler(service, new CupRateLimiter());
    const http = createServer((req, res) => { void handle(req, res).then(done => { if (!done) { res.writeHead(404); res.end(); } }); });
    await new Promise<void>(r => http.listen(0, '127.0.0.1', r));
    const base = `http://127.0.0.1:${(http.address() as AddressInfo).port}`;
    try {
      const preflight = await fetch(base + '/cup', { method: 'OPTIONS' });
      expect(preflight.status).toBe(204);
      expect(preflight.headers.get('access-control-allow-headers')).toContain('Content-Type');
      const created = await fetch(base + '/cup', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ name: 'HTTP cup', circuits, laps: 1, deadlineDays: 7, driver: { name: 'A' } }) });
      expect(created.status).toBe(201);
      expect(created.headers.get('access-control-allow-origin')).toBe('*');
      const body = await created.json() as { cup: { id: string }; token: string };
      const view = await (await fetch(`${base}/cup/${body.cup.id}`)).json() as { name: string };
      expect(view.name).toBe('HTTP cup');
      expect(await (await fetch(`${base}/cup/NOPE2345`)).json()).toEqual({ error: 'cup-not-found' });
      const start = await fetch(`${base}/cup/${body.cup.id}/start`, { method: 'POST', body: JSON.stringify({ token: body.token, circuit: 'coastal-launch', line: 'nope' }) });
      expect([start.status, await start.json()]).toEqual([400, { error: 'line-invalid' }]);
      expect((await fetch(base + '/elsewhere')).status).toBe(404);
      const statuses: number[] = [];
      for (let i = 0; i < 6; i++) statuses.push((await fetch(base + '/cup', { method: 'POST', body: '{}' })).status);
      expect(statuses.at(-1)).toBe(429);
      expect((await fetch(base + '/cup', { method: 'POST', body: '{}' }).then(r => r.json()))).toEqual({ error: 'too-many-requests' });
    } finally { await new Promise(r => http.close(r)); }
    const off = cupHandler(undefined);
    const http2 = createServer((req, res) => { void off(req, res); });
    await new Promise<void>(r => http2.listen(0, '127.0.0.1', r));
    try { expect((await fetch(`http://127.0.0.1:${(http2.address() as AddressInfo).port}/cup/ABCDEFGH`)).status).toBe(503); }
    finally { await new Promise(r => http2.close(r)); }
  });
});
