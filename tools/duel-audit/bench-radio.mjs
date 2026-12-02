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
const providerAckOnly = process.argv.includes('--provider-ack-only');
const capacity = providerAckOnly ? 4 : 8;
const connectedOnly = process.argv.includes('--connected-only');
const options = { circuit: track.id, paint: 'glacier', laps: 1, capacity, protocol: DUEL_PROTOCOL,
  physics: RULES.version, compiler: COMPILER_VERSION, versions: { [track.id]: track.version } };
const report = { scenario: 'eight-seat-radio', circuit: track.id, mode: providerAckOnly ? 'provider-ack-only' : connectedOnly ? 'connected-only' : 'full', windows: [], cutoffs: [] };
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
      record.mic?.stop();
      const providerCutoff = reason === sdk.DisconnectReason.ROOM_DELETED || reason === sdk.DisconnectReason.PARTICIPANT_REMOVED;
      record.disconnected = { at: Date.now(), reason: sdk.DisconnectReason[reason] ?? String(reason), providerCutoff };
    });
    const began = performance.now();
    await room.connect(grant.url, grant.token, { autoSubscribe: true });
    return { ms: Math.round(performance.now() - began), muted: room.localParticipant.permissions?.canPublish === false };
  }, { grant, slot });
}

async function talk(page, seats, generation, listenerSlots) {
  const host = seats[0];
  const listeners = listenerSlots ?? seats.map((_, i) => i).slice(1);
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
  await until(() => page.evaluate(indexes => indexes.every(i => window.voiceSlots[i]?.tracks.size === 1), listeners),
    'listener subscriptions');
}

async function cut(page, seats, generation, label, advance, connectedSlots) {
  const before = Date.now();
  advance();
  await until(() => seats.every(s => s.closed?.generation === generation), 'all game cutoff notices');
  const slots = connectedSlots ?? seats.map((_, i) => i);
  const provider = await until(() => page.evaluate(indexes => {
    const chosen = indexes.map(i => window.voiceSlots[i]).filter(Boolean);
    return chosen.length === indexes.length && chosen.every(slot => slot.disconnected)
      ? chosen.map(slot => ({ ...slot.disconnected, subscriptions: slot.tracks.size }))
      : null;
  }, slots), 'LiveKit disconnections for connected grants');
  const gameMs = seats.map(s => s.closed.at - before), providerMs = provider.map(s => s.at - before);
  report.cutoffs.push({
    label, gameMs, providerMs, connectedSlots: slots,
    allProviderCutoffs: provider.every(s => s.providerCutoff),
    reasons: provider.map(s => s.reason),
    subscriptionsAfter: provider.map(s => s.subscriptions),
  });
  return before;
}

async function rejectUnused(page, grant, before) {
  const result = await page.evaluate(async ({ grant }) => {
    const sdk = window.LivekitClient;
    const room = new sdk.Room();
    const began = Date.now();
    try {
      await room.connect(grant.url, grant.token, { autoSubscribe: false });
      await room.disconnect();
      return { joined: true, ms: Date.now() - began };
    } catch (error) {
      return { joined: false, ms: Date.now() - began, name: error?.name ?? 'Error' };
    }
  }, { grant });
  result.afterCutoffMs = Date.now() - before;
  return result;
}

async function run() {
  const response = await fetch(origin + '/health', { signal: AbortSignal.timeout(90_000) });
  assert.equal(response.ok, true, 'Staging health unavailable');
  const health = await response.json();
  assert.equal(health.voice, 'livekit', 'Staging must use LiveKit');
  assert.equal(health.maxSeatsByCircuit?.[track.id], capacity, 'Staging Newport capacity does not match the test');
  assert.equal(health.protocol, DUEL_PROTOCOL, 'Staging protocol mismatch');
  report.revision = health.revision;
  if (process.env.RADIO_EXPECTED_REVISION) assert.equal(health.revision, process.env.RADIO_EXPECTED_REVISION, 'Staging revision mismatch');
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
    await until(() => seats.every(s => s.view?.drivers.length === capacity), 'all test drivers');

    if (providerAckOnly) {
      step = 'administrative acknowledgement only';
      const lobby = await until(() => host.view?.phase === 'lobby' && host.view.radio?.generation, 'lobby radio offer');
      await joinMedia(page, await ask(host, lobby), 0);
      await joinMedia(page, await ask(seats[1], lobby), 1);
      await ask(seats[2], lobby); // This authorized grant is issued, then never used.
      await page.evaluate(() => window.voiceSlots[1].room.disconnect());
      seats[1].room.send('voice-leave', { generation: lobby });
      await sleep(1_000); // Give the staged admin request time to finish before the cutoff.
      host.room.send('start');
      await until(() => host.view?.phase === 'drawing', 'drawing after cutoff');
      await sleep(1_200); // Allow provider responses to be recorded before test cleanup.
      report.connectedAtCutoff = 1;
      report.departedBeforeCutoff = 1;
      report.issuedUnused = 1;
      return;
    }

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

    if (connectedOnly) {
      step = 'results media';
      const results = await openWindow('results');
      assert.notEqual(results, lobby, 'Results reused the lobby grant generation');
      await talk(page, seats, results);
      step = 'restart cutoff';
      for (const seat of seats.slice(1)) seat.room.send('rematch', { round, vote: 'same' });
      await until(() => host.view?.drivers.filter(d => d.vote === 'same').length === capacity - 1, 'Restart votes from guests');
      await cut(page, seats, results, 'Restart', () => host.room.send('rematch', { round, vote: 'same' }));
    } else {
      step = 'results media with unused and departed grants';
      const results = await until(() => host.view?.phase === 'results' && host.view?.radio?.generation, 'results radio offer');
      assert.notEqual(results, lobby, 'Results reused the lobby grant generation');
      const grants = await Promise.all(seats.map(s => ask(s, results)));
      const unusedSlot = capacity - 1;
      const departedSlot = capacity - 2;
      const connectedSlots = seats.map((_, i) => i).filter(i => i !== unusedSlot);
      const media = await Promise.all(connectedSlots.map(slot => joinMedia(page, grants[slot], slot)));
      report.windows.push({ phase: 'results', media, unused: true, departedProbe: true });
      assert(media.every(s => s.muted), 'results participants did not arrive muted');
      await page.evaluate(slot => window.voiceSlots[slot].room.disconnect(), departedSlot);
      seats[departedSlot].room.send('voice-leave', { generation: results });
      report.departed = { slot: departedSlot, at: Date.now() };
      const listening = connectedSlots.filter(i => i !== 0 && i !== departedSlot);
      await talk(page, seats, results, listening);
      step = 'restart cutoff';
      for (const seat of seats.slice(1)) seat.room.send('rematch', { round, vote: 'same' });
      await until(() => host.view?.drivers.filter(d => d.vote === 'same').length === 7, 'seven Restart votes');
      const restartAt = await cut(page, seats, results, 'Restart', () => host.room.send('rematch', { round, vote: 'same' }),
        connectedSlots.filter(i => i !== departedSlot));
      report.unused = await rejectUnused(page, grants[unusedSlot], restartAt);
      assert.equal(report.unused.joined, false, 'Unused grant still joined after Restart cutoff');
    }
    await until(() => seats.every(s => s.view?.phase === 'staging' && !s.view.radio), 'restart staging without voice');
    step = 'cutoff gate';
    assert(report.cutoffs.every(c => c.allProviderCutoffs && c.providerMs.every(ms => ms < 1_000)
      && c.subscriptionsAfter.every(n => n === 0)), 'Provider cutoff missed the one-second gate');
    if (!connectedOnly) assert(report.unused.afterCutoffMs < 1_000, 'Unused-grant rejection missed the one-second gate');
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
