import { readFile } from 'node:fs/promises';
import { setTimeout as delay } from 'node:timers/promises';
import { expect, test } from '@playwright/test';
import { RULES } from '../../src/core/rules';
import { waitForPhase } from '../browser/ui';
import { draw } from './draw';
import { leaveDuel, pickLaps } from './pick';
import { latencyProxy } from './latency-proxy';

// Real browsers and the real room server, with every socket routed through a delaying proxy.
// CI runs the 150 ms ± 40 ms case; DUEL_LATENCY=all runs every round trip locally.
const all: [rtt: number, jitter: number][] = [[0, 0], [50, 0], [150, 0], [250, 0], [150, 40]];
const scenarios = process.env.DUEL_LATENCY === 'all' ? all : [[150, 40] as [number, number]];
const roomPort = Number(process.env.DUEL_ROOM_PORT || 2661);

for (const [rtt, jitter] of scenarios) test(`latency ${rtt} ms ± ${jitter} ms: a two-device race completes, presses resolve and cars never run backwards`, async ({ browser }) => {
  test.setTimeout(360_000);
  const proxy = await latencyProxy(roomPort, rtt, jitter);
  const contexts = await Promise.all([0, 1].map(() => browser.newContext({ viewport: { width: 640, height: 440 }, deviceScaleFactor: 0.5 })));
  await Promise.all(contexts.map(c => c.addInitScript(() => {
    const timer = window.setInterval(() => { const engine = (window as any).__roadster?.getWorld()?.engine; if (engine) { engine.maxFPS = 15; window.clearInterval(timer); } }, 100);
  })));
  const [host, guest] = await Promise.all(contexts.map(c => c.newPage()));
  try {
    // Owner prediction is on by default; DUEL_OWN_PREDICT=0 runs the host with the previous display, DUEL_OWN_CONTACT=1 with SYNC-01.7 contact (off by default).
    const predictOwn = process.env.DUEL_OWN_PREDICT !== '0';
    let holdRoomMessages = false;
    const deferred: (() => void)[] = [];
    if (predictOwn) await host.routeWebSocket(url => url.port === String(proxy.port), socket => {
      const room = socket.connectToServer();
      room.onMessage(message => {
        if (holdRoomMessages) deferred.push(() => socket.send(message));
        else socket.send(message);
      });
    });
    await host.goto(`/?motionTrace${predictOwn ? '' : '&ownPredict=0'}${process.env.DUEL_OWN_CONTACT === '1' ? '&ownContact=1' : ''}&duelRivalBuffer=100&duelServer=${encodeURIComponent('http://127.0.0.1:' + proxy.port)}`); // host: the 100 ms control (80 ms is the default)
    await host.getByRole('button', { name: 'Multiplayer' }).click();
    await host.getByRole('button', { name: 'Private Race' }).click();
    await pickLaps(host, 1);
    // If a room is not reached, report what the dialog said (connection failures: docs/OPEN_ISSUES.md OI-6).
    const said = async (page: typeof host) => (await page.locator('.paddock-status, .duel-updating').allInnerTexts().catch(() => ['(no dialog)'])).join(' | ').replace(/\s+/g, ' ').slice(0, 300);
    // The entry form disables Create while it checks the server.
    const create = host.getByRole('button', { name: 'Create room' });
    await expect(create).toBeEnabled({ timeout: 30000 });
    await create.click();
    await expect(host.getByText('Private room', { exact: true })).toBeVisible({ timeout: 45000 })
      .catch(async error => { throw new Error(`No room opened. Dialog: ${await said(host)}`, { cause: error }); });
    const guestUrl = new URL(host.url());
    guestUrl.searchParams.set('duelRivalBuffer', '80');
    await guest.goto(guestUrl.href, { waitUntil: 'domcontentloaded' });
    await guest.getByRole('button', { name: 'Join room', exact: true }).click();
    await expect(host.getByRole('dialog').locator('p').filter({ hasText: 'Joined' })).toHaveCount(2, { timeout: 45000 })
      .catch(async error => { throw new Error(`The guest did not join. Guest dialog: ${await said(guest)}`, { cause: error }); });
    const starting = await host.evaluateHandle(() => {
      const status = document.querySelector('.paddock-status')!;
      const observed = { pending: false };
      const observer = new MutationObserver(() => {
        if (status.textContent === 'Starting drawing…' && document.querySelector('[data-phase-action][aria-disabled="true"]')) {
          observed.pending = true;
          observer.disconnect();
        }
      });
      observer.observe(status, { childList: true, characterData: true, subtree: true });
      return observed;
    });
    await host.getByRole('button', { name: 'Start drawing' }).click();
    await Promise.all([draw(host, false), draw(guest, true)]);
    expect(await starting.jsonValue()).toEqual({ pending: true });
    await starting.dispose();
    await Promise.all([host, guest].map(p => waitForPhase(p, 'racing', 30000)));
    // Each command gets exactly one private outcome (no player-facing toast).
    await host.waitForTimeout(1500);
    holdRoomMessages = predictOwn;
    try {
      const beforeHop = predictOwn ? await host.evaluate(() => {
        const w = window as any, world = w.__roadster.getWorld();
        return { y: world.vehicles[w.__roadsterDuel.seatIndex].root.position.y, frame: world.engine.frameId };
      }) : undefined;
      await host.locator('#hop-button').click();
      if (beforeHop) await expect.poll(() => host.evaluate(before => {
        const w = window as any, world = w.__roadster.getWorld();
        const duel = w.__roadsterDuel, seat = duel.seatIndex;
        const room = duel.latest.cars[seat], root = world.vehicles[seat].root;
        return world.engine.frameId > before.frame && root.isEnabled() && root.position.y > before.y + 0.001 &&
          room.movement === 'grounded' && room.hopCount === 0 && duel.commandLog.length === 0;
      }, beforeHop), { message: 'owner mesh lifts before any room Hop confirmation', timeout: 3000, intervals: [25, 50] }).toBe(true);
    } finally {
      holdRoomMessages = false;
      for (const send of deferred.splice(0)) send();
    }
    await host.locator('#thrust-button').click();
    const log = () => host.evaluate(() => (window as any).__roadsterDuel.commandLog as { ability: string; outcome: string; sequence: number }[]);
    await expect.poll(async () => (await log()).length, { timeout: 4000 + rtt * 4 }).toBeGreaterThanOrEqual(2);
    const outcomes = await log();
    expect(outcomes.map(o => o.ability).sort()).toEqual(['hop', 'thrust']);
    if (predictOwn) expect(outcomes.find(o => o.ability === 'hop')?.outcome).toBe('fired');
    expect(new Set(outcomes.map(o => o.sequence)).size).toBe(outcomes.length);
    for (const o of outcomes) expect(['fired', 'recharging', 'too-late', 'unavailable']).toContain(o.outcome);
    expect(await guest.evaluate(() => (window as any).__roadsterDuel.commandLog.length)).toBe(0);
    await expect(host.locator('.race-notice')).not.toContainText(/missed/i);
    // Your own car is drawn where the room will be when a press lands: measured against the server's car at
    // the tick each press was applied (Thrust only, so no flight interrupts the lead).
    await host.locator('body').focus();
    await host.waitForTimeout(1500);
    // Space is Thrust for the one driver on this device; a press while recharging still gets a reply with its tick.
    // Frames the page actually drew while pressing (Babylon counts drawn frames only; the cap above is 15 fps).
    const frames = () => host.evaluate(() => ({ id: (window as any).__roadster.getWorld().engine.frameId as number, at: performance.now() }));
    const before = await frames();
    for (let i = 0; i < 6; i++) { await host.keyboard.press('Space'); await host.waitForTimeout(400); }
    const after = await frames(), fps = (after.id - before.id) / ((after.at - before.at) / 1000);
    await expect.poll(async () => (await log()).length, { timeout: 4000 + rtt * 4 }).toBeGreaterThanOrEqual(8);
    type Entry = { displayErrorTicks?: number; bufferedErrorTicks?: number; roundTripMs?: number };
    const measured = ((await log()) as Entry[]).slice(2).filter(o => o.displayErrorTicks !== undefined && o.bufferedErrorTicks !== undefined);
    expect(measured.length).toBeGreaterThanOrEqual(4);
    const median = (values: number[]) => [...values].sort((a, b) => a - b)[Math.floor(values.length / 2)];
    const shown = median(measured.map(o => o.displayErrorTicks!)), buffered = median(measured.map(o => o.bufferedErrorTicks!)), roundTrip = median(measured.map(o => o.roundTripMs!));
    console.log(`display error at press, ${rtt} ms: drawn ${shown} ticks, buffer alone ${buffered} ticks, measured round trip ${roundTrip} ms, ${fps.toFixed(1)} frames/s`);
    // Per press: errors, round trip and the display's state (mode, catching up, route distances, lead).
    for (const o of measured) console.log(JSON.stringify(o));
    // Your car is always drawn closer to the room than the buffer alone would draw it.
    expect(shown).toBeLessThan(buffered);
    // When the page itself keeps up (round trip within 100 ms of the network's, and drawing near its 15 fps cap), the
    // drawn car is within 3 ticks. A stalled software renderer draws a car from an old frame, whatever the netcode.
    if (roundTrip <= rtt + jitter + 100 && fps >= 12) expect(shown).toBeLessThanOrEqual(3);
    // Sample both actual vehicle meshes. Mark recovery by the server count and visibility,
    // since a legitimate respawn can be shorter than 25 m.
    const motion = await host.evaluate(async () => {
      const w = window as any, game = w.__roadster;
      const duel = w.__roadsterDuel, engine = game.getWorld().engine;
      type Sample = {
        at: number; tick: number; meshX: number; meshZ: number; roomX: number; roomZ: number;
        travelHeading: number; visible: boolean; recovery: number; display?: unknown;
      };
      const samples: Sample[][] = [[], []];
      const start = performance.now();
      let rendered = -1;
      while (performance.now() - start < 4000) {
        await new Promise(requestAnimationFrame);
        if (rendered === engine.frameId || !duel.latest) continue;
        rendered = engine.frameId;
        for (let seat = 0; seat < samples.length; seat++) {
          const car = duel.latest.cars[seat], root = game.getWorld().vehicles[seat].root;
          samples[seat].push({ at: performance.now(), tick: duel.latest.tick, meshX: root.position.x, meshZ: root.position.z,
            roomX: car.position.x, roomZ: car.position.z, travelHeading: car.heading - (car.slipAngle ?? 0),
            visible: root.isEnabled(), recovery: car.recoveryCount,
            display: seat === duel.seatIndex ? duel.hooks?.ownShown?.()?.display : undefined });
        }
      }
      return { samples, own: duel.seatIndex };
    });
    for (const [seat, samples] of motion.samples.entries()) {
      const continuous = samples.slice(1).flatMap((sample, i) => {
        const prior = samples[i];
        if (!prior.visible || !sample.visible || prior.recovery !== sample.recovery) return [];
        // A nearest-route point can switch sides in a hairpin. Measure both displacements
        // along the same world-space axis, the room car's direction at the start of the step.
        const x = Math.sin(prior.travelHeading), z = Math.cos(prior.travelHeading);
        const shownTravel = (sample.meshX - prior.meshX) * x + (sample.meshZ - prior.meshZ) * z;
        const roomTravel = (sample.roomX - prior.roomX) * x + (sample.roomZ - prior.roomZ) * z;
        const extraBackward = Math.min(0, roomTravel) - shownTravel;
        return [{ ...sample, dt: sample.at - prior.at, shownTravel, roomTravel, extraBackward }];
      });
      expect(continuous.length).toBeGreaterThan(3);
      // Rival coast correction can gently move backwards, so apply the existing own-car bound there.
      if (seat === motion.own) {
        const unexpected = continuous.filter(s => s.extraBackward > 1.5);
        for (const step of unexpected) {
          const at = samples.findIndex(s => s.at === step.at);
          console.log('own car moved backwards: ' + JSON.stringify({ step, nearby: samples.slice(Math.max(0, at - 2), at + 2) }));
        }
        expect(unexpected).toEqual([]);
      }
      console.log(`seat ${seat}, ${continuous.length} visible render steps, longest interval ${Math.round(Math.max(...continuous.map(s => s.dt)))} ms`);
    }
    await Promise.all([host, guest].map(p => expect(p.getByRole('dialog').getByRole('heading', { name: 'Race results' })).toBeVisible({ timeout: 150000 })));
    for (const page of [host, guest]) {
      const [download] = await Promise.all([
        page.waitForEvent('download'),
        page.getByRole('button', { name: 'Save motion trace' }).click(),
      ]);
      const trace = JSON.parse(await readFile((await download.path())!, 'utf8'));
      expect(trace.version).toBe(2);
      expect(trace.rivalBuffer).toBe(page === host ? 100 : 80);
      expect(trace.samples.length).toBeGreaterThan(4);
      expect(trace.samples.length).toBeLessThanOrEqual(600);
      const moving = trace.samples.find((s: { steps: (number|null)[] }) => s.steps.length === 2 && s.steps.every(v => v !== null));
      expect(moving).toMatchObject({ dt: expect.any(Number), ageMs: expect.any(Number),
        gapMs: expect.any(Number), bufferMs: expect.any(Number), steps: [expect.any(Number), expect.any(Number)] });
      type Marker = { stage: string; ability: string; sequence?: number; at: number; seat: number; outcome?: string;
        round: number; tick?: number; sourceTick?: number; sampleTick?: number; roomTick?: number; serverTime?: number };
      type Sample = { now: number; round: number; motion: { sourceTick: number; visible: boolean; thrust: number | null }[] };
      const frames: Sample[] = [...trace.abilitySamples, ...trace.samples];
      const markers: Marker[] = trace.events;
      if (page === host) {
        for (const reply of outcomes) {
          const command = markers.filter(m => m.sequence === reply.sequence);
          expect(command.map(m => m.stage)).toEqual(['press','sent','reply']);
          expect(command[0].at).toBeLessThanOrEqual(command[1].at);
          expect(command[1].at).toBeLessThanOrEqual(command[2].at);
          expect(command[2].outcome).toBe(reply.outcome);
        }
      } else expect(markers.some(m => m.stage === 'press')).toBe(false);
      for (const fired of outcomes.filter(o => o.outcome === 'fired')) {
        const label = `${page === host ? 'host' : 'guest'} ${fired.ability}`;
        const start = markers.find(m => m.stage === 'snapshot' && m.seat === 0 && m.ability === fired.ability);
        expect(start, `${label}: authoritative start`).toBeDefined();
        const end = markers.find(m => m.stage === 'snapshot-end' && m.seat === 0 &&
          m.ability === fired.ability && m.round === start!.round && m.serverTime === start!.serverTime);
        expect(end, `${label}: authoritative end`).toBeDefined();
        const first = start!.tick!, last = end!.tick!;
        const roundFrames = frames.filter(s => s.round === start!.round);
        const ticks = roundFrames.map(s => s.motion[0].sourceTick);
        expect(ticks.some(t => t < first) && ticks.some(t => t >= last), `${label}: rendered frames bracket the interval`).toBe(true);
        const appearances = markers.filter(m => m.seat === 0 && m.round === start!.round && m.ability === fired.ability && m.stage === 'shown');
        if (page === host && predictOwn) {
          const press = markers.find(m => m.stage === 'press' && m.sequence === fired.sequence)!;
          const reply = markers.find(m => m.stage === 'reply' && m.sequence === fired.sequence)!;
          if (fired.ability === 'hop') {
            const rendered = markers.filter(m => m.seat === 0 && m.round === start!.round && m.ability === 'hop' &&
              (m.stage === 'shown' || m.stage === 'rise'));
            expect(rendered.map(m => m.stage)).toEqual(['shown', 'rise']);
            const [appearance] = rendered;
            expect(appearance.at).toBeLessThan(Math.min(start!.at, reply.at));
            expect(appearance.sourceTick).toBe(Math.ceil(appearance.sampleTick!));
            expect(appearance.sourceTick!).toBeGreaterThan(appearance.roomTick!);
          } else {
            // A reply can move a provisional burst, and the 20 Hz end snapshot can arrive after the burst expired.
            // After the reply, use the exact fixed-step interval, starting with the state after the firing step.
            const replyTick = reply.tick!;
            const endTick = Math.min(last, replyTick - 1 + Math.round(RULES.thrustDuration / RULES.dt));
            const activeStep = (tick: number) => tick >= replyTick && tick < endTick;
            const preview = roundFrames.some(s => s.now >= press.at && s.now < reply.at &&
              s.motion[0].visible && s.motion[0].thrust !== null);
            const confirmed = roundFrames.some(s => s.now >= reply.at && s.motion[0].visible &&
              activeStep(s.motion[0].sourceTick));
            if (preview || confirmed) {
              expect(appearances.some(m => m.at >= press.at && (m.at < reply.at
                ? m.roomTick! >= first - 60 && m.roomTick! < last
                : activeStep(m.sourceTick!))), `${label}: shown on a visible preview or confirmed step [${replyTick}, ${endTick})`).toBe(true);
            } else console.log(`${label}: renderer skipped the confirmed burst [${replyTick}, ${endTick}) without a visible preview`);
          }
          continue;
        }
        // Room-sourced displays use snapshot ticks for both the drawn pose and its markers.
        const earliest = page === host ? first - 60 : first;
        if (ticks.some(t => t >= first && t < last)) {
          expect(appearances.some(m => m.sourceTick! >= earliest && m.sourceTick! < last), `${label}: shown in a rendered frame`).toBe(true);
        } else console.log(`${label}: renderer skipped snapshot ticks ${first}–${last - 1}`);
      }
    }
  } finally {
    // Close both contexts even if the delayed socket never completes its leave handshake.
    await Promise.race([Promise.all([host, guest].map(leaveDuel)), delay(3000, undefined, { ref: false })]);
    await Promise.allSettled(contexts.map(c => c.close()));
    await proxy.close();
  }
});
