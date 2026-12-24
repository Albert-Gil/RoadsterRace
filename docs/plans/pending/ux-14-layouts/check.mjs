// Layout checks for the UX-14 mockups, in the Chrome of this machine. Without arguments: every screen on every iPhone, upright and
// sideways, at normal and large text. One group: node check.mjs '' 3000 Setup. A picture of some states:
// node check.mjs <out.png> <width> <screen:device:p|l:text> ...
import { createRequire } from 'node:module';
const { chromium } = createRequire(import.meta.url)('@playwright/test');
const [, , out, width = 3000, ...asked] = process.argv;
const b = await chromium.launch({ channel: 'chrome' });
const p = await b.newPage({ viewport: { width: +width, height: 900 } });
p.on('pageerror', e => console.log('ERROR', e.message)); p.on('console', m => m.type() === 'error' && console.log('CONSOLE', m.text()));
await p.goto(new URL('bare.html', import.meta.url).href); const fontsReady = () => p.evaluate(async () => { await Promise.all([...document.fonts].map(f => f.load())); await document.fonts.ready; const bad = [...document.fonts].filter(f => f.status !== 'loaded').length; if (bad || !document.fonts.size) throw Error('fonts not loaded: ' + bad); }); await fontsReady();
const only = asked.length === 1 && !asked[0].includes(':') ? asked[0] : ''; // one group, for example Setup
const specs = asked.length && !only ? asked : await p.evaluate(only => Object.keys(SCREENS).filter(id => only ? SCREENS[id].group === only : SCREENS[id].group !== 'App icon').flatMap(id => Object.keys(DEVICES).flatMap(d => ['p', 'l'].flatMap(o => (SCREENS[id].group === 'Style' ? [1] : [1, 1.35]).map(ts => `${id}:${d}:${o}:${ts}`)))), only);
await p.evaluate(list => { document.body.innerHTML = list.map(s => { const [id, device, o, ts] = s.split(':'); return drawPhone(id, { device: device || 'promax', land: o === 'l', ts: +(ts || 1) }); }).join(''); }, specs);
await p.waitForTimeout(700);
// Layout checks: inside the safe area, at least 44 points, no overlap, no cut text.
const bad = await p.evaluate(() => [...document.querySelectorAll('.phone')].flatMap(ph => {
  const r0 = ph.getBoundingClientRect(), cs = getComputedStyle(ph), px = n => parseFloat(cs.getPropertyValue(n)), res = [], name = `${ph.dataset.screen} ${r0.width}x${r0.height} ts${px('--ts')}`;
  const ctl = [...ph.querySelectorAll('button,input')].filter(e => !e.closest('[inert]') && e.offsetParent && !(ph.querySelector('.ask') && !e.closest('.ask')));
  const seen = (e, r = e.getBoundingClientRect()) => { const s = e.closest('.scroll')?.getBoundingClientRect(); return s ? { left: r.left, right: r.right, top: Math.max(r.top, s.top), bottom: Math.min(r.bottom, s.bottom) } : r; }; // what a scrolling list shows of it
  const boxes = ctl.map(e => ({ e, r: e.getBoundingClientRect(), v: seen(e), scr: e.closest('.scroll') }));
  const label = e => (e.getAttribute('aria-label') || e.textContent).trim().slice(0, 26);
  for (const { e, r, scr } of boxes) {
    if (r.height < 43.5 || r.width < 43.5) res.push(`${name}: small ${label(e)} ${r.width.toFixed(0)}x${r.height.toFixed(0)}`);
    if (!scr && (r.left < r0.left + px('--sl') - 13 || r.right > r0.right - px('--sr') + 13 || r.top < r0.top + px('--st') - (e.matches('.pad') ? 9 : 1) || r.bottom > r0.bottom - px('--sb') + 1)) res.push(`${name}: outside ${label(e)}`);
    if (!e.getAttribute('aria-label') && !e.textContent.trim()) res.push(`${name}: no label`);
  }
  boxes.forEach((a, i) => boxes.slice(i + 1).forEach(c => { const x = Math.min(a.v.right, c.v.right) - Math.max(a.v.left, c.v.left), y = Math.min(a.v.bottom, c.v.bottom) - Math.max(a.v.top, c.v.top); if (x > 13 && y > 1 && !a.e.contains(c.e)) res.push(`${name}: overlap ${label(a.e)} / ${label(c.e)}`); }));
  for (const e of ph.querySelectorAll('.dsp,.cap,p,span,button')) if (e.scrollWidth > e.clientWidth + 2 && e.clientWidth && getComputedStyle(e).display !== 'inline' && !e.matches('.ok-cut')) res.push(`${name}: cut "${e.textContent.trim().slice(0, 30)}" ${e.scrollWidth}>${e.clientWidth}`);
  for (const e of ph.querySelectorAll('button .dsp, button .cap, h1, h2, p')) { const r = e.getBoundingClientRect(); if (!r.width || !r.height) continue; for (let q = e.parentElement; q && q !== ph; q = q.parentElement) if (q.matches('.scroll')) break; else if (getComputedStyle(q).overflowY !== 'visible') { const c = q.getBoundingClientRect(); if (r.bottom > c.bottom + 1.5 || r.top < c.top - 1.5 || r.left < c.left - 1.5) res.push(`${name}: hidden text "${e.textContent.slice(0, 24)}"`); } }
  for (const s of ph.querySelectorAll('.safe')) { const low = Math.max(...[...s.querySelectorAll('*')].filter(e => !e.closest('.scroll > *, .hero-art, .garage > .podium, .passing > .podium, svg')).map(e => e.getBoundingClientRect().bottom)), end = s.getBoundingClientRect().bottom; if (low > end + 1) res.push(`${name}: too tall by ${(low - end).toFixed(0)}`); }
  for (const e of ph.querySelectorAll('.scroll')) if (e.scrollHeight > e.clientHeight + 1) res.push(`(scrolls) ${name}: ${e.className.replace('scroll', '').trim()} shows ${e.clientHeight} of ${e.scrollHeight}`);
  return res;
}));
const lists = bad.filter(t => t.startsWith('(scrolls)')), faults = bad.filter(t => !t.startsWith('(scrolls)')); if (lists.length) console.log(lists.join('\n'));
console.log(faults.length ? faults.join('\n') : `layout checks: ok, ${specs.length} combinations`); process.exitCode = faults.length ? 1 : 0;
if (out) await p.screenshot({ path: out, fullPage: true });
await b.close();
