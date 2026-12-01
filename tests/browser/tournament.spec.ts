import { circuits } from '../../src/content/circuits';
import { test, expect, type Page } from '@playwright/test';
import { mkdirSync, writeFileSync } from 'node:fs';
import { createTournament, finalizeRound } from '../../src/core/tournament';
import { waitForPhase, voteEveryone, RACE_SPEED } from './ui';
mkdirSync('artifacts/golden-gate', { recursive: true });
const state = (page: Page) => page.evaluate(() => (window as any).__roadster.getState());
test('older three-circuit championships are explained as incompatible after widening',async({page})=>{
 const saved={state:{version:1,rulesVersion:8,compilerVersion:8,playerCount:2,laps:3,rounds:[{circuitId:'coastal-launch',trackVersion:2},{circuitId:'golden-gate',trackVersion:2}],results:[]},drivers:[{name:'Avery',paint:'crimson'},{name:'Jordan',paint:'cobalt'}]};
 await page.addInitScript(value=>localStorage.setItem('roadster-race.tournament.v1',JSON.stringify(value)),saved);
 await page.goto('/');await expect(page.getByRole('button',{name:'Resume tournament',exact:false})).toHaveCount(0);
 await expect(page.locator('#panel')).toContainText('previous tournament cannot resume');
});
async function drawAndRace(page: Page, count = 2) {
  await page.getByRole('button', { name: 'Draw your lines', exact: false }).click();
  for (let i = 0; i < count; i++) {
    if (i) await page.locator('[data-action=take-turn]').click({ timeout: 15000 });
    await page.evaluate(() => (window as any).__roadster.usePracticeLine());
    await page.getByRole('button', { name: 'Lock in my line', exact: false }).click();
  }
  await page.waitForFunction(() => (window as any).__roadster.getGraphics().renderReady);
  for (const key of ['KeyA', 'KeyL', 'KeyQ', 'KeyP'].slice(0, count)) await page.keyboard.press(key);
  await waitForPhase(page, 'racing');
  await page.keyboard.press('KeyA'); await page.keyboard.press('KeyL');
}
test('a v1 save upgrades in place and scores the final race as a v2 series', async ({ page }) => {
  test.setTimeout(240_000);
  const track = circuits.find(c => c.id === 'coastal-launch')!.track;
  const circuit = { circuitId: track.id, trackVersion: track.version };
  const first = finalizeRound(createTournament([circuit, circuit], 2, 1), 0, circuit, [
    { player: 0, rank: 1, finishTime: 25 }, { player: 1, rank: 2, finishTime: 26 },
  ]);
  const saved = { state: first, drivers: [{ name: 'Avery', paint: 'crimson' }, { name: 'Jordan', paint: 'cobalt' }] };
  await page.addInitScript(value => {
    const key = 'roadster-race.tournament.v1';
    if (!localStorage.getItem(key)) localStorage.setItem(key, JSON.stringify(value));
  }, saved);
  await page.goto('/?circuit=coastal-launch&' + RACE_SPEED);
  await page.getByRole('button', { name: 'Resume tournament', exact: false }).click();
  const readSaved = () => page.evaluate(() => JSON.parse(localStorage.getItem('roadster-race.tournament.v1')!).state);
  expect(await readSaved()).toMatchObject({ version: 2, seats: ['p0', 'p1'], results: [{ points: { p0: 10, p1: 6 } }] });
  expect((await state(page)).roundIndex).toBe(1);
  await drawAndRace(page);
  await waitForPhase(page, 'results', 120000);
  const completed = await readSaved();
  expect(completed.results).toHaveLength(2);
  expect(completed.results[0].points).toEqual({ p0: 10, p1: 6 });
  for (const finish of completed.results[1].finishes) expect(completed.results[1].points[finish.seat]).toBe([10, 6][finish.rank - 1]);
  await expect(page.locator('.championship-table tbody tr')).toHaveCount(2);
  await expect(page.locator('.championship-table')).toContainText('Avery');
  await expect(page.locator('.championship-table')).toContainText('Jordan');
  await expect(page.locator('.round-breakdown tbody tr')).toHaveCount(2);
});
test('Full Tour scores all registered circuits, survives refresh and ends with a championship', async ({ page }) => {
  test.setTimeout(process.env.WEBGL_BACKEND === 'd3d11' ? 540_000 : 1_500_000); // ten venue loads on software WebGL
  const errors: string[] = []; page.on('pageerror', e => errors.push(e.message));
  await page.goto('/?circuit=golden-gate&' + RACE_SPEED);
  await page.getByRole('button', { name: 'Multiplayer', exact: false }).click();
  await page.getByRole('button', { name: '4 players', exact: true }).click();
  await page.getByRole('button', { name: 'Tournament', exact: true }).click();
  await page.getByRole('button', { name: '1 lap', exact: true }).click();
  await page.screenshot({ path: 'artifacts/golden-gate/tournament-setup.png' });
  await page.getByRole('button', { name: 'Start tournament', exact: false }).click();
  const reports = [];
  for (let round = 0; round < circuits.length; round++) {
    const intro = await state(page); expect(intro.roundIndex).toBe(round); expect(intro.confirmedCount).toBe(0);
    expect(intro.circuitId).toBe(circuits[round].id);
    await drawAndRace(page, 4);
    if (round === 2) {
      await page.waitForTimeout(350); await page.screenshot({ path: 'artifacts/golden-gate/thrust-race.png' });
      reports.push({ graphics: await page.evaluate(() => (window as any).__roadster.getGraphics()), audio: await page.evaluate(() => (window as any).__roadster.getAudio()) });
    }
    await waitForPhase(page, 'results', 120000);
    const done = await state(page); expect(done.tournament.results).toHaveLength(round + 1);
    for (const finish of done.tournament.results[round].finishes) expect(done.tournament.results[round].points[finish.seat]).toBe([10, 6, 4, 0][finish.rank - 1]);
    expect(done.players.every((p: any) => p.finished)).toBe(true); reports.push({ round, contactCount: done.contactCount, results: done.tournament.results[round] });
    if (!round) {
      await page.reload(); await page.getByRole('button', { name: 'Resume tournament', exact: false }).click();
      expect((await state(page)).tournament.results).toHaveLength(1);
      await page.reload(); await page.getByRole('button', { name: 'Resume tournament', exact: false }).click();
      expect((await state(page)).confirmedCount).toBe(0);
    } else if (round < circuits.length - 1) await page.getByRole('button', { name: 'Next race', exact: false }).click();
  }
  await expect(page.locator('#panel .eyebrow')).toHaveText('TOURNAMENT COMPLETE');
  await expect(page.locator('.championship-table tbody tr')).toHaveCount(4);
  await page.screenshot({ path: 'artifacts/golden-gate/championship-results.png' });
  expect(reports.some((r: any) => r.contactCount > 0)).toBe(true);
  expect(errors).toEqual([]); writeFileSync('artifacts/golden-gate/tournament-report.json', JSON.stringify({ reports, errors }, null, 2));
  await page.reload(); await page.getByRole('button', { name: 'Resume tournament', exact: false }).click();
  await expect(page.locator('#panel .eyebrow')).toHaveText('TOURNAMENT COMPLETE'); expect((await state(page)).tournament.results).toHaveLength(circuits.length);
  await voteEveryone(page, 'Replay championship'); expect((await state(page)).tournament.results).toHaveLength(0);
});
test('custom schedule supports repeated circuits, 12 races, reorder, save/exit and discard', async ({ page }) => {
  await page.goto('/?circuit=golden-gate'); await page.getByRole('button', { name: 'Multiplayer', exact: false }).click();
  await page.getByRole('button', { name: '4 players', exact: true }).click();
  await page.getByRole('button', { name: 'Tournament', exact: true }).click(); await page.getByRole('button', { name: 'Custom Tour', exact: true }).click();
  await page.getByLabel('Number of tournament races').selectOption('12');
  await page.getByLabel('Round 1 circuit', { exact: true }).selectOption('golden-gate'); await page.getByLabel('Round 2 circuit', { exact: true }).selectOption('golden-gate');
  await page.getByRole('button', { name: 'Move round 3 up', exact: true }).click();
  await page.getByLabel('Number of tournament races').selectOption('2');
  await page.getByRole('button', { name: '6 laps', exact: true }).click(); await page.getByRole('button', { name: 'Start tournament', exact: false }).click();
  const ready = await state(page); expect(ready.tournament.rounds.map((r: any) => r.circuitId)).toEqual(['golden-gate', 'golden-gate']); expect(ready.tournament.laps).toBe(6); expect(ready.tournament.seats).toEqual(['p0', 'p1', 'p2', 'p3']);
  await page.getByRole('button', { name: 'Save and exit', exact: true }).click(); await page.getByRole('button', { name: 'Keep playing', exact: false }).click();
  expect((await state(page)).phase).toBe('tour-intro');
  await page.getByRole('button', { name: 'Save and exit', exact: true }).click(); await page.getByRole('button', { name: 'Save and exit', exact: true }).click();
  await page.reload(); await page.getByRole('button', { name: 'Resume tournament', exact: false }).click(); expect((await state(page)).tournament.seats).toEqual(['p0', 'p1', 'p2', 'p3']);
  await page.getByRole('button', { name: 'Save and exit', exact: true }).click(); await page.getByRole('button', { name: 'Save and exit', exact: true }).click();
  await page.getByRole('button', { name: 'Discard tournament', exact: true }).click(); await page.getByRole('button', { name: 'Discard tournament', exact: true }).click();
  await expect(page.getByRole('button', { name: 'Resume tournament', exact: false })).toHaveCount(0);
});
test('Golden Gate solo and responsive garage preserve layout and clear projection', async ({ page }) => {
  const errors: string[] = []; page.on('pageerror', e => errors.push(e.message));
  await page.goto('/?circuit=golden-gate&' + RACE_SPEED); await page.getByRole('button', { name: "Time Trial", exact: false }).click();
  await expect(page.getByRole('button', { name: 'Golden Gate circuit', exact: true })).toHaveAttribute('aria-pressed', 'true');
  for (const viewport of [{ width: 390, height: 844 }, { width: 844, height: 390 }, { width: 1024, height: 768 }, { width: 1440, height: 900 }]) {
    await page.setViewportSize(viewport); await expect(page.getByRole('button', { name: 'Draw racing line', exact: false })).toBeInViewport();
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
    await page.screenshot({ path: `artifacts/golden-gate/setup-${viewport.width}.png` });
  }
  await page.getByRole('button', { name: '1 lap', exact: true }).click(); await page.getByRole('button', { name: 'Draw racing line', exact: false }).click(); await page.evaluate(() => (window as any).__roadster.usePracticeLine());
  await page.waitForFunction(() => (window as any).__roadster.getGraphics().renderReady); await page.screenshot({ path: 'artifacts/golden-gate/circuit-preview.png' });
  expect(await page.evaluate(() => (window as any).__roadster.getProjectionError())).toBeLessThan(0.01);
  await page.getByRole('button', { name: 'Race this line', exact: false }).click(); await waitForPhase(page, 'results', 90000);
  expect((await state(page)).race.lapTimes).toHaveLength(1); expect(errors).toEqual([]);
});
