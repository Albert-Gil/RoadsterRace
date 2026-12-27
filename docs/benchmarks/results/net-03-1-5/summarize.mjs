// NET-03.1.5: prints the tables of docs/benchmarks/2026-12-25-net-03-1-5-load.md from one results folder.
//   node docs/benchmarks/results/net-03-1-5/summarize.mjs docs/benchmarks/results/net-03-1-5/pc
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { gunzipSync } from 'node:zlib';

const folder = process.argv[2];
const lines = name => {
  const file = [join(folder, name), join(folder, `${name}.gz`)].find(existsSync);
  if (!file) return [];
  const bytes = readFileSync(file);
  return (file.endsWith('.gz') ? gunzipSync(bytes) : bytes).toString('utf8').split('\n').filter(Boolean).map(l => JSON.parse(l));
};
const table = (title, head, rows) => rows.length && console.log(`\n### ${title}\n\n| ${head.join(' | ')} |\n|${head.map(() => ' --- |').join('')}\n${rows.map(r => `| ${r.join(' | ')} |`).join('\n')}`);
const n = (value, digits = 0) => value == null || Number.isNaN(value) ? '–' : value.toLocaleString('en-US', { minimumFractionDigits: digits, maximumFractionDigits: digits });
const median = values => { const s = [...values].sort((a, b) => a - b); return s[Math.floor(s.length / 2)]; };
const span = (s, digits = 0) => s ? `${n(s.mean, digits)} / ${n(s.max, digits)}` : '–';
const MB = 2 ** 20;

for (const m of lines('machine.jsonl')) console.log(JSON.stringify(m));
table('Parts of a tick, microseconds', ['Circuit', 'Cars', 'Step mean / p99', 'Hash', 'Checkpoint', 'Checkpoint JSON', 'Create race, mean / max', 'Standings at the finish, mean / max'],
  lines('tick-costs.jsonl').map(c => [c.circuit, c.cars, `${n(c.step.meanUs)} / ${n(c.step.p99Us)}`, n(c.hash.meanUs, 1), n(c.checkpoint.meanUs), n(c.checkpointJson.meanUs, 1), `${n(c.createRace.meanUs)} / ${n(c.createRace.maxUs)}`, c.standings ? `${n(c.standings.meanUs)} / ${n(c.standings.maxUs)}` : '–']));
for (const s of lines('send-costs.jsonl')) console.log(`send ${s.bytes} bytes: ${s.meanUs} us mean, ${s.p99Us} p99`);
table('Six cars, six laps, without a clock, bytes per second', ['Circuit', 'Down, mean / worst', 'Up, mean / worst', 'Checkpoints', 'Pongs', 'Relays', 'Checksums', 'Results of own presses', '`start`, bytes'],
  lines('six-laps.jsonl').map(r => [r.race, span(r.racingDownBytesPerSecond), span(r.racingUpBytesPerSecond), ...['Checkpoint', 'Pong', 'Relay', 'Checksum', 'PressResult'].map(t => n(r.byType[t].mean)), n(r.startDownBytes.max)]));

const all = lines('scenarios.jsonl');
const groups = new Map();
for (const s of all) { const key = s.name.replace(/, round \d+$/, ''); groups.set(key, [...(groups.get(key) ?? []), s]); }
const worst = (runs, f) => Math.max(...runs.map(f));
const merge = (runs, field) => { const found = runs.map(r => r.summary[field]).filter(Boolean); return found.length ? { mean: found.reduce((a, s) => a + s.mean * s.n, 0) / found.reduce((a, s) => a + s.n, 0), max: Math.max(...found.map(s => s.max)) } : null; };

table('Traffic in three windows (mean / worst player)', ['Scenario', 'Runs', 'Racing down, B/s', 'Racing up, B/s', 'Start down, bytes', 'Join and line up, bytes', 'Session down, bytes', 'Session up, bytes', 'Session down per race second'],
  [...groups].map(([name, runs]) => [name, runs.length, ...['racingDownBytesPerSecond', 'racingUpBytesPerSecond', 'startDownBytes', 'startUpBytes', 'sessionSocketInBytes', 'sessionSocketOutBytes', 'sessionInPerRaceSecond'].map(f => span(merge(runs, f)))]));
table('Server time (medians of the runs; "at most" is the worst run)', ['Scenario', 'CPU, ms per second', 'CPU per room tick, us', 'Boundary mean / p99 / at most, ms', 'Late p99 / at most, ms', 'Discarded, ms', 'Allocated per room tick, bytes'],
  [...groups].map(([name, runs]) => [name, n(median(runs.map(r => r.whileAllRace?.cpuMsPerSecond)), 1), n(median(runs.map(r => r.whileAllRace?.cpuUsPerRoomTick))),
    `${n(median(runs.map(r => r.server.boundaries.run.meanUs)) / 1000, 2)} / ${n(median(runs.map(r => r.server.boundaries.run.p99Us)) / 1000, 2)} / ${n(worst(runs, r => r.server.boundaries.run.maxUs) / 1000, 1)}`,
    `${n(median(runs.map(r => r.server.boundaries.late.p99Us)) / 1000, 1)} / ${n(worst(runs, r => r.server.boundaries.late.maxUs) / 1000, 1)}`, n(worst(runs, r => r.server.boundaries.discardedMs), 1), n(median(runs.map(r => r.whileAllRace?.allocatedBytesPerRoomTick)))]));
table('Queues, reconnects and memory (worst run)', ['Scenario', 'Largest unsent, bytes', 'Lines waiting', 'Line check mean / max, ms', 'Last join to start, ms', 'Rejoin down, bytes', 'Rejoin to start, ms', 'Rejoin to state, ms', 'Closed', 'Heap before / most / after, MB', 'Working set most, MB', 'All pauses / longest seen, ms'],
  [...groups].map(([name, runs]) => { const closed = {}; for (const r of runs) for (const [k, v] of Object.entries(r.server.connections.closed)) closed[k] = (closed[k] ?? 0) + v; return [name, n(worst(runs, r => r.server.messages.largestUnsentBytes)), worst(runs, r => r.server.lines.largestBacklog),
    `${n(median(runs.map(r => r.server.lines.check.meanUs)) / 1000)} / ${n(worst(runs, r => r.server.lines.check.maxUs) / 1000)}`, span(merge(runs, 'lastPlayerJoinToStartMs')), span(merge(runs, 'rejoinDownBytes')), span(merge(runs, 'rejoinToStartMs')), span(merge(runs, 'rejoinToStateMs')),
    Object.entries(closed).map(([k, v]) => `${k} ${v}`).join(', '), `${n(worst(runs, r => r.memory.heapBefore) / MB)} / ${n(worst(runs, r => r.memory.heapMax) / MB)} / ${n(worst(runs, r => r.memory.heapAfter) / MB)}`, n(worst(runs, r => r.memory.workingSetMax) / MB), `${n(worst(runs, r => r.memory.pauseMs), 1)} / ${n(worst(runs, r => r.memory.largestPauseSeenMs), 1)}`]; }));

const races = all.flatMap(s => s.bots.races.map(r => ({ scenario: s, race: r, report: r.report })));
const by = {};
for (const { report } of races) { const key = `${report.kind}: ${report.recording}`; by[key] = (by[key] ?? 0) + 1; }
const sum = f => races.reduce((a, r) => a + f(r.report), 0);
console.log(`\n${all.length} scenarios, ${races.length} races, finished ${races.filter(r => r.report.finished).length}, problems ${sum(r => r.problems.length)}, rooms failed ${all.reduce((a, s) => a + s.server.rooms.failed, 0)}`);
console.log(by, { checksums: sum(r => r.checksums), checkpoints: sum(r => r.checkpoints), outcomes: sum(r => r.outcomes), planned: sum(r => r.planned), onTime: sum(r => r.onTime), retimed: sum(r => r.retimed), missed: sum(r => r.missed) });
// States given to returning players. Since NET-03.1.6.3 the test also replays the presses the room accepted, which no bot can see.
console.log('states after a reconnect', { confirmedByBots: sum(r => r.bootstrapsConfirmed), unconfirmedByBots: sum(r => r.bootstrapsUnconfirmed) });
for (const s of all) {
  const resumed = f => s.bots.races.reduce((a, r) => a + f(r.report), 0), check = s.summary.resumedStates;
  if (resumed(r => r.bootstrapsConfirmed + r.bootstrapsUnconfirmed)) console.log('  ', s.name, `confirmed ${resumed(r => r.bootstrapsConfirmed)}, unconfirmed ${resumed(r => r.bootstrapsUnconfirmed)}, unanswered presses ${resumed(r => r.unanswered)};`,
    check ? `replay of accepted presses: equal ${check.equalToAcceptedPresses}, different ${check.differentFromAcceptedPresses}` : 'not checked against accepted presses');
}
for (const s of all) {
  const steadyOff = s.bots.races.filter(r => r.report.kind === 'steady' && r.report.recording !== 'equal').map(r => [r.report.recording, r.report.retimed, r.report.refused, r.report.missed]);
  if (steadyOff.length) console.log('NOT EQUAL', s.name, JSON.stringify(steadyOff));
  if (s.summary.payloadSentByServer !== s.summary.payloadReceivedByBots && !s.summary.reconnects) console.log('BYTES DIFFER', s.name, s.summary.payloadSentByServer, s.summary.payloadReceivedByBots);
  if (s.server.boundaries.late.maxUs > 16700) console.log('MORE THAN A TICK LATE', s.name, s.server.boundaries.late.maxUs / 1000, 'ms; longest boundary', s.server.boundaries.run.maxUs / 1000, 'ms; discarded', s.server.boundaries.discardedMs);
  if (s.name.startsWith('load') || s.name.startsWith('blocked')) console.log(s.name, 'start offsets', JSON.stringify(s.summary.startOffsetsMs), 'cut', s.summary.cutByServer);
}
