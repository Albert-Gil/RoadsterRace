import { expect, test, type Page } from '@playwright/test';
import { resultRows, waitForPhase, voteEveryone, softwareBudget, REAL_SPEED } from './ui';
import{CONTACT_RULES}from'../../src/core/vehicle-contact';
import { formatTime } from '../../src/ui/format';

const state = (page: Page) => page.evaluate(() => (window as any).__roadster.getState());
/** `REAL_SPEED` (simRate=1): real-time races that catch up after slow software-WebGL frames instead of pausing. */
async function planFriends(page: Page, count: number, steelPaint = false, search = '') {
  await page.goto('/' + search); await page.waitForFunction(() => Boolean((window as any).__roadster));
  await page.getByRole('button', { name: 'Multiplayer' }).click();
  await page.getByRole('button', { name: `${count} players`, exact: true }).click();
  if(steelPaint)for(let i=1;i<=count;i++)await page.getByRole('group',{name:`Driver ${i} paint`}).getByRole('button',{name:'Stainless steel gray',exact:true}).click();
  await page.getByRole('button', { name: 'Plan your lines' }).click();
  for (let i = 0; i < count; i++) {
    if (i > 0) {
      const handoff = await state(page);
      expect(handoff.phase).toBe('handoff'); expect(handoff.turn).toBe(i);
      expect(handoff.confirmedCount).toBe(i); expect(handoff.visibleRouteCount).toBe(0); expect(handoff.route).toBeNull();
      // Changing presentation during a handoff cannot reveal a previous plan.
      await page.keyboard.press('KeyT'); expect((await state(page)).visibleRouteCount).toBe(0);
      await page.getByRole('button', { name: `I'm Player ${i + 1}` }).click();
    }
    expect((await state(page)).visibleRouteCount).toBe(0);
    await page.evaluate(() => (window as any).__roadster.usePracticeLine());
    expect((await state(page)).visibleRouteCount).toBe(1);
    await page.getByRole('button', { name: 'Lock in my line' }).click();
  }
  await expect(page.getByRole('heading', { name: 'Take your corner.' })).toBeVisible();
  expect((await state(page)).visibleRouteCount).toBe(0);
}

test('four-player ghost start uses race time, survives pause and resets on rematch', async ({ page }) => {
  test.setTimeout(softwareBudget(180_000)); // two four-car races at real speed (the test watches the ghost period)
  const errors: string[] = []; page.on('pageerror', error => errors.push(error.message));
  await planFriends(page, 4, false, REAL_SPEED);
  await expect(page.locator('#panel')).toContainText(`first ${CONTACT_RULES.ghostStartSeconds} s`);
  await page.waitForFunction(() => (window as any).__roadster.getGraphics().renderReady);
  for (const key of ['KeyA', 'KeyL', 'KeyQ', 'KeyP']) await page.keyboard.press(key);
  await page.waitForFunction(() => { const s = (window as any).__roadster.getState(); return s.phase === 'racing' && s.race.time > 0.4; });
  const opening = await state(page);
  expect(opening.ghostStartRemaining).toBeGreaterThan(0); expect(opening.contactCount).toBe(0);
  await expect(page.locator('#pace-label')).toHaveText('GHOST START');
  await page.keyboard.press('KeyA');
  await page.keyboard.press('Escape');
  const paused = await state(page); await page.waitForTimeout(250);
  expect((await state(page)).ghostStartRemaining).toBe(paused.ghostStartRemaining);
  await page.getByRole('button', { name: 'Resume', exact: true }).click();
  await page.waitForFunction(() => { const s = (window as any).__roadster.getState(); return s.phase === 'racing' && s.ghostStartRemaining === 0; });
  await expect(page.locator('#pace-label')).toHaveText('FINISHED');
  await waitForPhase(page, 'results', 120000);
  const result = await state(page); expect(result.players.every((p: any) => p.finished)).toBe(true);
  // The visible table must match the simulation: one row per car, in finishing order, with displayed times.
  const rows = await resultRows(page);
  expect(rows.map(r => r.time)).toEqual(result.standings.map((s: any) => formatTime(s.finishTime)));
  expect(rows.map(r => r.place.replace('=', ''))).toEqual(result.standings.map((s: any) => String(s.rank)));
  await voteEveryone(page, 'Race again');
  for (const key of ['KeyA', 'KeyL', 'KeyQ', 'KeyP']) await page.keyboard.press(key);
  await page.waitForFunction(() => { const s = (window as any).__roadster.getState(); return s.phase === 'racing' && s.race.time > 0.1; });
  // A fresh ghost period on the new race clock, read from one snapshot: with the catch-up test clock one slow frame
  // can advance the race by up to a second, so two separate reads could straddle it.
  const rematch = await state(page);
  expect(rematch.ghostStartRemaining).toBeCloseTo(CONTACT_RULES.ghostStartSeconds - rematch.race.time, 2);
  expect(rematch.ghostStartRemaining).toBeGreaterThan(CONTACT_RULES.ghostStartSeconds - 2.5);
  expect(rematch.contactCount).toBe(0); expect(errors).toEqual([]);
});

test('two-player handoff, ready check, independent thrust, finish order and fresh rematch', async ({ page }) => {
  const errors: string[] = []; page.on('pageerror', error => errors.push(error.message));
  await planFriends(page, 2, false, REAL_SPEED);
  await page.getByRole('button', { name: 'Player 1 thrust', exact: true }).click();
  expect((await state(page)).phase).toBe('ready'); expect((await state(page)).readyPlayers).toEqual([true, false]);
  await page.getByRole('button', { name: 'Player 2 thrust', exact: true }).click();
  expect((await state(page)).phase).toBe('countdown'); expect((await state(page)).players.map((p: any) => p.time)).toEqual([0, 0]);
  await waitForPhase(page, 'racing');
  expect((await state(page)).visibleRouteCount).toBe(0);
  await page.keyboard.press('KeyT');
  expect((await state(page)).visibleRouteCount).toBe(0);
  expect((await state(page)).players.map((p: any) => p.thrustCount)).toEqual([0, 0]);
  await page.keyboard.down('KeyA');
  await page.waitForFunction(() => { const s = (window as any).__roadster.getState().players[0]; return s.thrustCount > 0 && s.time > s.thrustReadyAt + 0.1; });
  await page.keyboard.up('KeyA');
  expect((await state(page)).players.map((p: any) => p.thrustCount)).toEqual([1, 0]);
  await page.keyboard.press('Escape');
  const paused = (await state(page)).players.map((p: any) => p.time); await page.waitForTimeout(200);
  expect((await state(page)).players.map((p: any) => p.time)).toEqual(paused);
  await page.getByRole('button', { name: 'Resume', exact: true }).click();
  await waitForPhase(page, 'racing');
  await page.screenshot({ path: 'artifacts/multiplayer-race.png' });
  await waitForPhase(page, 'results', 120000);
  const finished = await state(page);
  expect(finished.players.every((p: any) => p.finished && p.lapTimes.length === 2)).toBe(true);
  expect(finished.standings[0].player).toBe(0); expect(finished.best).toBeNull();
  await expect(page.locator('.standings tbody tr')).toHaveCount(2);
  await page.screenshot({ path: 'artifacts/multiplayer-results.png' });
  await voteEveryone(page, 'Race again');
  expect((await state(page)).phase).toBe('ready'); expect((await state(page)).readyPlayers).toEqual([false, false]);
  expect((await state(page)).visibleRouteCount).toBe(0);
  await page.keyboard.press('KeyA'); await page.keyboard.press('KeyL');
  const fresh = await state(page); expect(fresh.players.map((p: any) => p.time)).toEqual([0, 0]); expect(fresh.players.map((p: any) => p.thrustCount)).toEqual([0, 0]);
  await page.keyboard.press('Escape'); await page.getByRole('button', { name: 'Home', exact:true }).click();
  await expect(page.getByRole('button', { name: "Time Trial" })).toBeVisible();
  expect((await state(page)).playerCount).toBe(1); expect((await state(page)).confirmedCount).toBe(0);
  expect(errors).toEqual([]);
});

test('four simultaneous corner touches on a phone retain ownership, never auto-repeat, and clear on interruption', async ({ browser }) => {
  const context = await browser.newContext({ viewport: { width: 844, height: 390 }, deviceScaleFactor: 3, isMobile: true, hasTouch: true });
  const page = await context.newPage(), errors: string[] = []; page.on('pageerror', error => errors.push(error.message));
  await planFriends(page, 4, true, REAL_SPEED);
  expect((await state(page)).drivers.every((d:any)=>d.paint==='glacier')).toBe(true);
  // Pads follow each driver's car paint, so all-steel cars give all-steel pads.
  for(let i=0;i<4;i++)await expect(page.locator(`.racer-${i} .racer-pad`)).toHaveCSS('color','rgb(174, 180, 184)');
  const points = await page.locator('.racer-pad').evaluateAll(pads => pads.map((pad, i) => { const r = pad.getBoundingClientRect(); return { x: r.x + r.width / 2, y: r.y + r.height / 2, id: i + 1 }; }));
  const hits = await page.evaluate(points => points.map(p => document.elementFromPoint(p.x, p.y)?.closest<HTMLElement>('.racer-pad')?.dataset.racer), points);
  expect(hits).toEqual(['0', '1', '2', '3']);
  // Seats run counterclockwise from Player 1 at the bottom left.
  expect(points.map(p => `${p.y > 195 ? 'bottom' : 'top'}-${p.x > 422 ? 'right' : 'left'}`)).toEqual(['bottom-left', 'bottom-right', 'top-right', 'top-left']);
  expect(await page.evaluate(() => document.documentElement.scrollHeight <= innerHeight + 1 && document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  await page.screenshot({ path: 'artifacts/multiplayer-ready-phone.png' });
  const cdp = await context.newCDPSession(page);
  await cdp.send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 10 });
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: points });
  expect((await state(page)).readyPlayers).toEqual([true, true, true, true]);
  await waitForPhase(page, 'racing');
  expect((await state(page)).players.map((p: any) => p.thrustCount)).toEqual([0, 0, 0, 0]);
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: points });
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: points.map((p, i) => ({ ...points[3 - i], id: p.id })) });
  expect((await state(page)).raceInputs.active).toEqual([1, 1, 1, 1]);
  await page.waitForFunction(() => (window as any).__roadster.getState().players.every((s: any) => s.thrustCount > 0 && s.time > s.thrustReadyAt + 0.1));
  expect((await state(page)).players.map((p: any) => p.thrustCount)).toEqual([1, 1, 1, 1]);
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchCancel', touchPoints: [] });
  await expect.poll(async () => (await state(page)).raceInputs.active).toEqual([0, 0, 0, 0]);
  await page.waitForTimeout(200); // Allow canceled-touch button paint to settle before the still.
  await page.screenshot({ path: 'artifacts/multiplayer-four-phone.png' });
  const photographed=await state(page);
  if(photographed.phase==='paused'){
    expect(photographed.pauseReason).toBe('render-delay');
    console.log('High-density screenshot triggered the frame-gap pause safeguard');
    await page.getByRole('button',{name:'Resume',exact:true}).click();
    await waitForPhase(page, 'racing');
  }

  // A fresh touch in just P3's corner must only activate that player.
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [points[2]] });
  await page.waitForFunction(() => (window as any).__roadster.getState().players[2].thrustCount === 2);
  await page.evaluate(() => window.dispatchEvent(new Event('blur')));
  const paused = await state(page); expect(paused.phase).toBe('paused'); expect(paused.raceInputs.active).toEqual([0, 0, 0, 0]);
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchCancel', touchPoints: [] });
  await page.getByRole('button', { name: 'Resume', exact: true }).click();
  await waitForPhase(page, 'racing');
  expect((await state(page)).players.map((p: any) => p.thrustCount)).toEqual([1, 1, 2, 1]);
  await page.keyboard.press('Escape'); await page.getByRole('button', { name: 'Restart race' }).click();
  await page.getByRole('button', { name: 'Draw new lines' }).click();
  expect((await state(page)).phase).toBe('drawing'); expect((await state(page)).turn).toBe(0); expect((await state(page)).confirmedCount).toBe(0);
  expect(errors).toEqual([]); await cdp.detach(); await context.close();
});

test('three players require three ready pads and expose only their three controls', async ({ page }) => {
  await planFriends(page, 3, false, REAL_SPEED);
  await expect(page.locator('.racer-pad')).toHaveCount(3);
  await page.keyboard.press('KeyA'); await page.keyboard.press('KeyL');
  expect((await state(page)).phase).toBe('ready');
  await page.keyboard.press('KeyP'); expect((await state(page)).phase).toBe('ready');
  await page.evaluate(() => window.dispatchEvent(new Event('blur')));
  expect((await state(page)).readyPlayers).toEqual([false, false, false]);
  await page.keyboard.press('KeyA'); await page.keyboard.press('KeyL');
  await page.keyboard.press('KeyQ'); expect((await state(page)).phase).toBe('countdown');
  await waitForPhase(page, 'racing');
  await page.keyboard.press('KeyL');
  await page.waitForFunction(() => (window as any).__roadster.getState().players[1].thrustCount === 1);
  expect((await state(page)).players.map((p: any) => p.thrustCount)).toEqual([0, 1, 0]);
});

/** Ends the current race quickly: both cars finish their practice lines at full speed. */
async function raceToResults(page: Page, keys: string[]) {
  for (const key of keys) await page.keyboard.press(key);
  await waitForPhase(page, 'racing');
  await waitForPhase(page, 'results', 120000);
}
const seatButton = (page: Page, seat: number, label: string) => page.locator(`[data-action="vote"][data-seat="${seat}"]`).filter({ hasText: label });

test('the results vote waits for every seat, can be changed, and any redraw or Home vote decides', async ({ page }) => {
  // Real-time race to Results: catch up after slow frames on CI.
  test.setTimeout(720_000); // three complete races on the software renderer
  await planFriends(page, 3, false, REAL_SPEED);
  await raceToResults(page, ['KeyA', 'KeyL', 'KeyQ']);
  await expect(page.locator('.ballot-seat')).toHaveCount(3);
  // Repeated taps are idempotent, and keyboard activation counts like a tap.
  await seatButton(page, 0, 'Race again').click(); await seatButton(page, 0, 'Race again').click();
  await seatButton(page, 1, 'New lines').focus(); await page.keyboard.press('Enter');
  await expect(page.locator('.ballot-status')).toHaveText(/Waiting for 3/);
  await expect(seatButton(page, 0, 'Race again')).toHaveAttribute('aria-pressed', 'true');
  expect((await state(page)).phase).toBe('results');
  // Seat 2 changes its mind; the unanimous vote reuses the lines and opens a fresh ready check.
  await seatButton(page, 1, 'Race again').click();
  await seatButton(page, 2, 'Race again').click();
  let s = await state(page); expect(s.phase).toBe('ready'); expect(s.readyPlayers).toEqual([false, false, false]); expect(s.confirmedCount).toBe(3); expect(s.visibleRouteCount).toBe(0);
  // One redraw vote sends everyone back through private drawing.
  await raceToResults(page, ['KeyA', 'KeyL', 'KeyQ']);
  await expect(page.locator('.ballot-option[aria-pressed="true"]')).toHaveCount(0);
  await seatButton(page, 0, 'Race again').click(); await seatButton(page, 1, 'Race again').click(); await seatButton(page, 2, 'New lines').click();
  s = await state(page); expect(s.phase).toBe('drawing'); expect(s.turn).toBe(0); expect(s.confirmedCount).toBe(0); expect(s.visibleRouteCount).toBe(0);
  for (let i = 0; i < 3; i++) {
    if (i) await page.getByRole('button', { name: `I'm Player ${i + 1}` }).click();
    await page.evaluate(() => (window as any).__roadster.usePracticeLine()); await page.getByRole('button', { name: 'Lock in my line' }).click();
  }
  // Any Home vote returns the group to the main menu, whatever the others chose.
  await raceToResults(page, ['KeyA', 'KeyL', 'KeyQ']);
  await seatButton(page, 0, 'New lines').click(); await seatButton(page, 1, 'Home').click(); await seatButton(page, 2, 'Race again').click();
  expect((await state(page)).phase).toBe('welcome');
});

test('numbered chips identify identical cars on the grid and for the first two seconds of racing', async ({ page }) => {
  await planFriends(page, 4, true, REAL_SPEED);
  const chips = () => page.evaluate(() => {
    const pads = [...document.querySelectorAll<HTMLElement>('.racer-pad')].map(p => p.getBoundingClientRect());
    return [...document.querySelectorAll<HTMLElement>('.vehicle-label')].filter(l => !l.hidden && getComputedStyle(l).display !== 'none').map(l => {
      const r = l.getBoundingClientRect();
      return { text: l.textContent, x: r.x, y: r.y, w: r.width, h: r.height, onPad: pads.some(p => r.right > p.left && r.left < p.right && r.bottom > p.top && r.top < p.bottom) };
    });
  });
  const separate = (list: { x: number; y: number; w: number; h: number }[]) => list.every((a, i) => list.every((b, j) => i >= j || a.x + a.w <= b.x || b.x + b.w <= a.x || a.y + a.h <= b.y || b.y + b.h <= a.y));
  let grid = await chips();
  expect(grid.map(c => c.text).sort()).toEqual(['1', '2', '3', '4']); expect(separate(grid)).toBe(true); expect(grid.some(c => c.onPad)).toBe(false);
  for (const key of ['KeyA', 'KeyL', 'KeyQ', 'KeyP']) await page.keyboard.press(key);
  await page.waitForFunction(() => { const s = (window as any).__roadster.getState(); return s.phase === 'racing' && s.race.time > 0.3 && s.race.time < 1.6; }, undefined, { polling: 50 });
  const early = await chips();
  expect(early.map(c => c.text).sort()).toEqual(['1', '2', '3', '4']); expect(separate(early)).toBe(true); expect(early.some(c => c.onPad)).toBe(false);
  await page.waitForFunction(() => (window as any).__roadster.getState().race.time > 2.3);
  expect(await chips()).toEqual([]);
});
