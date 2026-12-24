// Taps through the working phone like a player: node walk.mjs <picture folder>. Stops at the first step that does not arrive.
import { createRequire } from 'node:module'; const { chromium } = createRequire(import.meta.url)('@playwright/test'), out = process.argv[2], faults = [];
const b = await chromium.launch({ channel: 'chrome' });
for (const [w, h, name] of [[1440, 900, 'wide'], [390, 844, 'phone']]) {
  const p = await b.newPage({ viewport: { width: w, height: h }, hasTouch: name === 'phone' }); p.on('pageerror', e => faults.push(`${name} ERROR ${e.message}`)); p.on('requestfailed', r => faults.push(`${name} missing ${r.url()}`)); p.on('console', m => m.type() === 'error' && faults.push(`${name} ${m.text()}`));
  await p.goto(new URL('index.html', import.meta.url).href); await p.waitForTimeout(900);
  const tap = async (label, ms = 450) => { await p.locator(`#fit .phone button[aria-label^="${label}"], #fit .phone button:text-is("${label}")`).first().click({ timeout: 4000 }); await p.waitForTimeout(ms); };
  const at = async (id, what) => { const now = await p.evaluate(() => document.querySelector('#fit .phone').dataset.screen); if (now !== id) faults.push(`${name}: ${what}: on ${now}, not ${id}`); };
  const shot = n => out && p.screenshot({ path: `${out}/walk-${name}-${n}.png` });
  await shot('home'); await tap('Next circuit'); await tap('Previous circuit'); await tap('Time Trial'); await tap('Friends'); await tap('Solo'); await tap('Race options'); await at('options', 'options'); await tap('4 laps'); await tap('Hard'); await tap('Close'); await at('home', 'close options');
  if (!(await p.locator('#fit .options').innerText()).includes('4 laps')) faults.push(`${name}: laps not kept`);
  await tap('All ten circuits'); await at('circuits', 'circuits'); await tap('Golden Gate'); await at('home', 'pick'); await tap('Cups'); await at('cups', 'cups'); await tap('Garage'); await at('garage', 'garage'); await tap('Cobalt blue'); await tap('Crimson'); await tap('Settings'); await at('settings', 'settings'); await tap('Close');
  await tap('Draw', 350); await shot('fly'); await p.waitForTimeout(900); await at('draw', 'draw');
  // draw a lap by hand along the sample line
  const pts = await p.evaluate(() => { const s = document.querySelector('#fit .line-art'), m = s.getScreenCTM(); return LINES.p.filter((_, i) => i % 3 === 0).map(q => { const r = new DOMPoint(q[0] + 4, q[1] + 3).matrixTransform(m); return [r.x, r.y]; }); });
  await p.mouse.move(...pts[0]); await p.mouse.down(); for (const q of pts) { await p.mouse.move(...q); await p.waitForTimeout(8); } await shot('drawing'); await p.mouse.up(); await p.waitForTimeout(300); await at('preview', 'own line'); await shot('preview');
  await tap('Redraw', 300); await at('draw', 'redraw'); await p.waitForTimeout(6500); await at('preview', 'practice lap draws itself'); await tap('Race this line'); await at('race', 'race'); await tap('Pause race'); await at('paused', 'pause'); await tap('Resume'); await p.locator('#fit .phone .world').click({ position: { x: 60, y: 120 }, force: true }); await p.waitForTimeout(500); await at('results', 'finish'); await tap('Lap times'); await tap('Home'); await at('home', 'home again');
  await tap('Friends'); await tap('Draw', 8500); await at('preview', 'friends, first line'); await tap('Next player'); await at('handoff', 'pass the phone'); await tap('Maya, draw', 8000); await at('preview', 'second line'); await tap('Race this line'); await at('race', 'four'); await shot('four');
  await p.click('#compare'); await p.waitForTimeout(500); await shot('compare'); await p.click('#turn'); await p.waitForTimeout(500); await shot('sideways'); await p.click('#compare'); await p.click('#full'); await p.waitForTimeout(400); await shot('full'); await p.click('#leave');
  if (out) { await p.waitForTimeout(400); await p.screenshot({ path: `${out}/walk-${name}-page.png`, fullPage: true }); } const wide = await p.evaluate(() => document.documentElement.scrollWidth - innerWidth); if (wide > 0) faults.push(`${name}: page wider than the screen by ${wide}`); await p.close();
}
console.log(faults.length ? faults.join('\n') : 'walk: ok, both widths'); process.exitCode = faults.length ? 1 : 0; await b.close();
