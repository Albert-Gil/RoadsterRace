import { afterAll, describe, expect, it } from 'vitest';
import { MemoryCupStore, type CupStore, type StoredRun } from '../../server/cup/store';
import { PostgresCupStore } from '../../server/cup/postgres';

// The same storage contract for the in-memory store and Postgres. The Postgres half runs when
// CUP_TEST_DATABASE_URL names a disposable database (it creates and deletes its own rows).
const url = process.env.CUP_TEST_DATABASE_URL;
const stores: [string, () => CupStore][] = [['memory', () => new MemoryCupStore()]];
if (url) stores.push(['postgres', () => new PostgresCupStore(url)]);

describe.each(stores)('cup storage (%s)', (_kind, make) => {
  const store = make();
  afterAll(() => store.close());
  const id = 'T' + Math.random().toString(36).slice(2, 9).toUpperCase();
  const run = (player: string, circuit: string, deadline = 5000): StoredRun => ({ cup: id, player, circuit, line: [[0, 0, 0], [1, 2, 30.5]], started: 1000, deadline, status: 'running', presses: null, time: null, finished: null });

  it('keeps cups, drivers and runs, one run per driver and circuit, finished once', async () => {
    await store.init(); await store.init();
    await store.createCup({ id, name: 'Contract', circuits: ['a', 'b', 'c'], laps: 2, deadline: 10_000, created: 1, drawSeconds: 30, versions: { physics: 22, compiler: 21, tracks: { a: 1, b: 2, c: 3 } } });
    expect(await store.getCup(id)).toEqual({ id, name: 'Contract', circuits: ['a', 'b', 'c'], laps: 2, deadline: 10_000, created: 1, drawSeconds: 30, versions: { physics: 22, compiler: 21, tracks: { a: 1, b: 2, c: 3 } } });
    expect(await store.getCup('NOPE')).toBeUndefined();
    await store.addPlayer({ cup: id, id: 'P1', name: 'One', paint: 'crimson', tokenHash: 'h1', joined: 2 });
    await store.addPlayer({ cup: id, id: 'P2', name: 'Two', paint: 'cobalt', tokenHash: 'h2', joined: 3 });
    expect((await store.players(id)).map(p => [p.id, p.name, p.tokenHash, p.joined])).toEqual([['P1', 'One', 'h1', 2], ['P2', 'Two', 'h2', 3]]);
    expect(await store.startRun(run('P1', 'a'))).toBe(true);
    expect(await store.startRun(run('P1', 'a'))).toBe(false);
    expect(await store.startRun(run('P2', 'a', 900))).toBe(true);
    expect((await store.overdueRuns(1000)).map(r => r.player)).toEqual(['P2']);
    expect(await store.finishRun(id, 'P1', 'a', { presses: [{ tick: 3, ability: 'hop' }], time: 31.25, finished: 4000 })).toBe(true);
    expect(await store.finishRun(id, 'P1', 'a', { presses: [], time: 1, finished: 4001 })).toBe(false);
    expect(await store.finishRun(id, 'P1', 'b', { presses: [], time: 1, finished: 4001 })).toBe(false);
    const runs = (await store.runs(id)).sort((x, y) => x.player.localeCompare(y.player));
    expect(runs[0]).toEqual({ cup: id, player: 'P1', circuit: 'a', line: [[0, 0, 0], [1, 2, 30.5]], started: 1000, deadline: 5000, status: 'done', presses: [{ tick: 3, ability: 'hop' }], time: 31.25, finished: 4000 });
    expect(runs[1]).toMatchObject({ player: 'P2', status: 'running', presses: null, time: null, finished: null });
    await store.saveDraft({ cup: id, player: 'P1', circuit: 'b', line: [[0, 0, 0], [1, 1, 10]], updated: 3 });
    expect(await store.getDraft(id, 'P1', 'b')).toMatchObject({ circuit: 'b', updated: 3 });
    await store.clearDraft(id, 'P1', 'b');
    expect(await store.getDraft(id, 'P1', 'b')).toBeUndefined();
    expect(await store.finishRun(id, 'P2', 'a', { presses: [], time: null, finished: 5000 })).toBe(true);
    expect((await store.runs(id)).find(r => r.player === 'P2')).toMatchObject({ status: 'done', time: null });
  });

  it('deletes expired cups with their drivers and runs', async () => {
    expect(await store.purge(10_000)).toBe(0);
    expect(await store.purge(10_001)).toBeGreaterThanOrEqual(1);
    expect(await store.getCup(id)).toBeUndefined();
    expect(await store.players(id)).toEqual([]);
    expect(await store.runs(id)).toEqual([]);
    expect(await store.drafts(id)).toEqual([]);
  });
});
