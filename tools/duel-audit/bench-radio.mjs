// B-voice: drive ordinary game seats and use a single Chromium page for the LiveKit connections.
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { setTimeout as sleep } from 'node:timers/promises';
import { Client } from '@colyseus/sdk';
import { chromium } from '@playwright/test';
import './register-source.mjs';

const origin = 'https://roadster-race-radio-test.onrender.com';
const { findCircuit } = await import('../../src/content/circuits.ts');
const { COMPILER_VERSION, createPracticeSamples } = await import('../../src/core/route.ts');
const { RULES } = await import('../../src/core/simulation.ts');
const { DUEL_PROTOCOL } = await import('../../src/duels/protocol.ts');
const track = findCircuit('coastal-launch').track;
const capacity = 8;
const options = { circuit: track.id, paint: 'glacier', laps: 1, capacity, protocol: DUEL_PROTOCOL,
  physics: RULES.version, compiler: COMPILER_VERSION, versions: { [track.id]: track.version } };
const report = { scenario: 'eight-seat-radio', circuit: track.id, windows: [], cutoffs: [] };
let step = 'health';

async function until(check, label, timeout = 10_000) {
  const deadline = performance.now() + timeout;
  do {
    const value = await check();
    if (value) return value;
    await sleep(50);
  } while (performance.now() < deadline);
  throw new Error('Timed out: ' + label);
}

function observe(room) {
  const seat = { room, request: 0 };
  room.onMessage('room', view => { seat.view = view; });
  room.onMessage('voice-grant', grant => { seat.grant = grant; });
  room.onMessage('voice-state', state => {
    if (state.kind === 'closed') seat.closed = { generation: state.generation, at: Date.now() };
    else if (state.kind === 'mic') seat.mic = state;
    else if (state.kind === 'unavailable') seat.unavailable = state;
  });
  for (const type of ['seat', 'frame', 'cooldowns', 'ownLine', 'error']) room.onMessage(type, () => {});
  room.send('sync');
  return seat;
}

async function ask(seat, generation, retries = 0) {
  for (let i = 0; i <= retries; i++) {
    const request = ++seat.request;
    seat.room.send('voice-join', { generation, request });
    await until(() => seat.grant?.request === request || seat.unavailable?.request === request, 'voice grant');
    if (seat.grant?.request === request && seat.grant.generation === generation) return seat.grant;
    await sleep(350);
  }
  throw new Error('Radio grant was refused');
}

async function joinMedia(page, grant, slot) {
  return page.evaluate(async ({ grant, slot }) => {
    const sdk = window.LivekitClient;
    const room = new sdk.Room(), record = { room, tracks: new Set(), disconnected: null };
    window.voiceSlots[slot] = record;
    room.on(sdk.RoomEvent.TrackSubscribed, (track, publication) => {
      if (publication.source === sdk.Track.Source.Microphone) record.tracks.add(track);
    });
    room.on(sdk.RoomEvent.TrackUnsubscribed, track => record.tracks.delete(track));
    room.on(sdk.RoomEvent.Disconnected, reason => {
      record.tracks.clear();
      record.mic?.stop();
      record.disconnected = { at: Date.now(), removed: reason === sdk.DisconnectReason.PARTICIPANT_REMOVED };
    });
    const began = performance.now();
    await room.connect(grant.url, grant.token, { autoSubscribe: true });
    return { ms: Math.round(performance.now() - began), muted: room.localParticipant.permissions?.canPublish === false };
  }, { grant, slot });
}

async function talk(page, seats, generation) {
  const host = seats[0];
  const attempt = host.request;
  host.room.send('voice-mic', { generation, enabled: true, attempt });
  await until(() => host.mic?.enabled && host.mic.attempt === attempt && host.mic.generation === generation, 'mic permission ack');
  await page.evaluate(async () => {
    const sdk = window.LivekitClient, host = window.voiceSlots[0];
    const end = performance.now() + 4_000;
    while (!host.room.localParticipant.permissions?.canPublish && performance.now() < end) {
      await new Promise(resolve => setTimeout(resolve, 25));
    }
    if (!host.room.localParticipant.permissions?.canPublish) throw new Error('Provider did not enable mic publishing');
    host.mic = await sdk.createLocalAudioTrack();
    await host.room.localParticipant.publishTrack(host.mic, { source: sdk.Track.Source.Microphone });
  });
  await until(() => page.evaluate(() => window.voiceSlots.slice(1).every(slot => slot.tracks.size === 1)), 'all seven subscriptions');
}

async function cut(page, seats, generation, label, advance) {
  const before = Date.now();
  advance();
  await until(() => seats.every(s => s.closed?.generation === generation), 'all game cutoff notices');
  const provider = await until(() => page.evaluate(() => {
    const slots = window.voiceSlots;
    return slots.every(slot => slot.disconnected) ? slots.map(slot => ({ ...slot.disconnected, subscriptions: slot.tracks.size })) : null;
  }), 'all LiveKit disconnections');
  const gameMs = seats.map(s => s.closed.at - before), providerMs = provider.map(s => s.at - before);
  report.cutoffs.push({ label, gameMs, providerMs, allRemoved: provider.every(s => s.removed), subscriptionsAfter: provider.map(s => s.subscriptions) });
}

async function run() {
  const response = await fetch(origin + '/health', { signal: AbortSignal.timeout(30_000) });
  assert.equal(response.ok, true, 'Staging health unavailable');
  const health = await response.json();
  assert.equal(health.voice, 'livekit', 'Staging must use LiveKit');
  assert.equal(health.maxSeatsByCircuit?.[track.id], capacity, 'Staging Newport must offer eight seats');
  assert.equal(health.protocol, DUEL_PROTOCOL, 'Staging protocol mismatch');
  report.revision = health.revision;
  const browser = await chromium.launch({ args: ['--use-fake-device-for-media-stream', '--use-fake-ui-for-media-stream'] });
  const seats = [];
  try {
    step = 'browser setup';
    const context = await browser.newContext({ permissions: ['microphone'] });
    const page = await context.newPage();
    const fixture = 'http://127.0.0.1:4321/';
    await page.route(fixture, route => route.fulfill({ contentType: 'text/html', body: '<!doctype html><title>Radio gate</title>' }));
    await page.goto(fixture);
    await page.addScriptTag({ path: createRequire(import.meta.url).resolve('livekit-client') });
    await page.evaluate(() => { window.voiceSlots = []; });
    step = 'room seats';
    const client = new Client(origin);
    const host = observe(await client.create('private_duel', { ...options, name: 'Radio probe 1' }));
    seats.push(host);
    for (let slot = 1; slot < capacity; slot++) {
      seats.push(observe(await client.joinById(host.room.roomId, { ...options, name: 'Radio probe ' + (slot + 1) })));
    }
    await until(() => seats.every(s => s.view?.drivers.length === capacity), 'eight drivers');

    async function openWindow(phase) {
      const offer = await until(() => host.view?.phase === phase && host.view?.radio?.generation, phase + ' radio offer');
      const grants = await Promise.all(seats.map(s => ask(s, offer)));
      const media = await Promise.all(grants.map((grant, slot) => joinMedia(page, grant, slot)));
      report.windows.push({ phase, media });
      assert(media.every(s => s.muted), phase + ' participants did not arrive muted');
      return offer;
    }

    step = 'lobby media';
    const lobby = await openWindow('lobby');
    await talk(page, seats, lobby);
    step = 'drawing cutoff';
    await cut(page, seats, lobby, 'Start drawing', () => host.room.send('start'));
    await until(() => seats.every(s => s.view?.phase === 'drawing' && !s.view.radio), 'drawing without voice');
    const round = host.view.round;
    for (let i = 0; i < capacity; i++) {
      const samples = createPracticeSamples(track, 8 + .1 * i).map(p => [p.x, p.z, p.time]);
      seats[i].room.send('line', { round, samples });
    }
    step = 'race progression';
    await until(() => seats.every(s => s.view?.phase === 'staging'), 'staging', 30_000);
    for (const seat of seats) seat.room.send('loaded', { round });
    await until(() => seats.every(s => s.view?.phase === 'results'), 'results', 120_000);

    step = 'results media and rejoin';
    const results = await openWindow('results');
    assert.notEqual(results, lobby, 'Results reused the lobby grant generation');
    const last = seats.at(-1), slot = capacity - 1;
    await page.evaluate(slot => window.voiceSlots[slot].room.disconnect(), slot);
    last.room.send('voice-leave', { generation: results });
    const retry = await ask(last, results, 8);
    report.rejoin = await joinMedia(page, retry, slot);
    assert.equal(report.rejoin.muted, true, 'Rejoining participant did not arrive muted');
    await talk(page, seats, results);
    step = 'restart cutoff';
    for (const seat of seats.slice(1)) seat.room.send('rematch', { round, vote: 'same' });
    await until(() => host.view?.drivers.filter(d => d.vote === 'same').length === 7, 'seven Restart votes');
    await cut(page, seats, results, 'Restart', () => host.room.send('rematch', { round, vote: 'same' }));
    await until(() => seats.every(s => s.view?.phase === 'staging' && !s.view.radio), 'restart staging without voice');
    step = 'cutoff gate';
    assert(report.cutoffs.every(c => c.allRemoved && c.providerMs.every(ms => ms < 1_000)
      && c.subscriptionsAfter.every(n => n === 0)), 'Provider cutoff missed the one-second gate');
  } finally {
    await Promise.allSettled(seats.map(s => s.room.leave()));
    await browser.close();
  }
}

try { await run(); report.passed = true; }
catch (error) {
  report.passed = false;
  report.failedStep = step;
  // Library errors may include a signaling URL. Keep output to controlled diagnostic fields.
  report.error = error.code === 'ERR_ASSERTION' || error.message.startsWith('Timed out:') || error.message === 'Radio grant was refused'
    ? error.message : error.name;
  process.exitCode = 1;
}
console.log('B-voice ' + JSON.stringify(report));
