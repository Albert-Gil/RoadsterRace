// Pictures of some states: node look.mjs <out.png> <width> <screen:device:p|l:text> ...
import { createRequire } from 'node:module'; const { chromium } = createRequire(import.meta.url)('@playwright/test'), [, , out, width, ...asked] = process.argv;
const b = await chromium.launch({ channel: 'chrome' }), p = await b.newPage({ viewport: { width: +width, height: 900 }, reducedMotion: 'reduce' }); p.on('pageerror', e => console.log('ERROR', e.message)); p.on('console', m => m.type() === 'error' && console.log('CONSOLE', m.text()));
await p.goto(new URL('bare.html', import.meta.url).href); await p.evaluate(list => { document.body.innerHTML = list.map(s => { const [id, device, o, ts] = s.split(':'); S = { ...start(), ...SCREENS[id].state }; return drawPhone(id, { device: device || 'promax', land: o === 'l', ts: +(ts || 1) }); }).join(''); }, asked);
await p.waitForTimeout(900); await p.screenshot({ path: out, fullPage: true }); await b.close();
