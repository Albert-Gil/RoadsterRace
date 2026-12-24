// node render.mjs [samples] [names, for example solo-drivers-grid]
import http from 'node:http'; import { readFile, writeFile } from 'node:fs/promises'; import { createRequire } from 'node:module'; import { fileURLToPath } from 'node:url';
const { chromium } = createRequire(import.meta.url)('@playwright/test'), repo = new URL('../../../../../', import.meta.url), [, , samples = 220, ...asked] = process.argv;
const where = u => u === '/' ? new URL('studio.html', import.meta.url) : u === '/geo.js' ? new URL('src/presentation/roadster-geometry.js', repo) : u.startsWith('/three/') ? new URL('node_modules' + u, repo) : new URL('.' + u, import.meta.url);
const server = http.createServer(async (q, r) => { const u = new URL(q.url, 'http://x').pathname; try { const f = await readFile(fileURLToPath(where(u))); r.writeHead(200, { 'content-type': u.endsWith('.js') ? 'text/javascript' : u.endsWith('.png') ? 'image/png' : 'text/html' }); r.end(f); } catch { r.writeHead(404); r.end(); } });
await new Promise(ok => server.listen(0, '127.0.0.1', ok));
const b = await chromium.launch({ channel: 'chrome', args: ['--enable-gpu', '--ignore-gpu-blocklist'] });
try {
  const p = await b.newPage(); p.on('pageerror', e => console.log('ERROR', e.message)); await p.goto(`http://127.0.0.1:${server.address().port}/`); await p.waitForFunction('window.ready', null, { timeout: 60000 });
  for (const name of asked.length ? asked : await p.evaluate('window.names')) { const url = await p.evaluate(([n, k]) => window.shoot(n, k), [name, +samples]); await writeFile(new URL(`../pictures/${/^(car|icon)-/.test(name) ? '' : 'tile-'}${name}.webp`, import.meta.url), Buffer.from(url.split(',')[1], 'base64')); console.log(name); }
} finally { await b.close(); server.close(); }
