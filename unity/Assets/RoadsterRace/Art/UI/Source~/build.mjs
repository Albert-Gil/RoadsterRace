// Makes the pictures in ../Resources/UI from the approved UX-14 layouts and the web's own assets, in the Chrome of this machine:
//   node build.mjs [folder with coastal-launch.png and car-<paint>.png]
// That folder holds the two sets rendered larger than the mockup's: see README.md. Without it the cars and the circuit stay as they are.
// Unity cannot read WebP, so the rest is only converted.
import { createRequire } from 'node:module';
import { readFile, writeFile, copyFile } from 'node:fs/promises';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
const { chromium } = createRequire(import.meta.url)('@playwright/test');
const repo = fileURLToPath(new URL('../../../../../../', import.meta.url)), out = fileURLToPath(new URL('../Resources/UI/', import.meta.url));
const mock = join(repo, 'docs/plans/pending/ux-14-layouts'), large = process.argv[2];
const ARTS = ['thruster-hop', 'drivers-grid', 'door-to-door', 'water-jump', 'canyon-jump'], TILES = ['solo', 'multi', 'trial', 'tutorial'], PAINTS = ['steel', 'crimson', 'cobalt', 'solar', 'verdant', 'ultraviolet'], CIRCUITS = ['coastal-launch'];
const ICONS = ['home', 'gear', 'go', 'back', 'close', 'restart', 'draw', 'undo', 'warn', 'sound', 'helmet', 'people', 'watch', 'setup', 'up', 'pause', 'flag'];
const stroke = { go: 2.5, up: 2.6, check: 3 };
const extra = { check: '<path d="m5 12.5 4.5 4.5L19 7.5"/>', lap: '<ellipse cx="12" cy="12.5" rx="9" ry="6.5"/><path d="M12 3v6"/>',
  less: '<path d="M5 12h14"/>', more: '<path d="M5 12h14M12 5v14"/>', higher: '<path d="m6 14 6-6 6 6"/>', lower: '<path d="m6 10 6 6 6-6"/>',
  example: '<path d="M9 18h6m-5 3h4M12 3a6 6 0 0 0-3.5 10.9c.6.4 1 1.1 1 1.9V16h5v-.2c0-.8.4-1.5 1-1.9A6 6 0 0 0 12 3Z"/>' };

const browser = await chromium.launch({ channel: 'chrome' });
try {
  const page = await browser.newPage();
  const draw = (url, w, h, type, quality) => page.evaluate(async ([url, w, h, type, quality]) => {
    const image = new Image(); image.src = url; await image.decode();
    const canvas = document.createElement('canvas'); canvas.width = w || image.naturalWidth; canvas.height = h || image.naturalHeight;
    const pen = canvas.getContext('2d'); pen.imageSmoothingQuality = 'high'; pen.drawImage(image, 0, 0, canvas.width, canvas.height);
    return canvas.toDataURL(type, quality).split(',')[1];
  }, [url, w, h, type, quality]);
  const data = async (file, type) => `data:${type};base64,${(await readFile(file)).toString('base64')}`;
  const svg = text => 'data:image/svg+xml;base64,' + Buffer.from(text).toString('base64');
  const save = async (name, base64) => { await writeFile(join(out, name), Buffer.from(base64, 'base64')); console.log(name); };

  const kit = await readFile(join(mock, 'kit.js'), 'utf8');
  for (const name of [...ICONS, ...Object.keys(extra)]) {
    const body = extra[name] ?? kit.match(new RegExp(`\\b${name}: I\\('([^']+)'`))?.[1];
    if (!body) throw Error('No icon ' + name);
    await save(`icon-${name}.png`, await draw(svg(`<svg xmlns="http://www.w3.org/2000/svg" width="96" height="96" viewBox="0 0 24 24" fill="none" stroke="#fff" stroke-width="${stroke[name] ?? 1.8}" stroke-linecap="round" stroke-linejoin="round">${body}</svg>`), 96, 96, 'image/png'));
  }
  const logo = (await readFile(join(mock, 'app-icon/logo.svg'), 'utf8')).replace('<svg ', '<svg width="258" height="216" ');
  await save('logo.png', await draw(svg(logo), 258, 216, 'image/png'));
  for (const art of ARTS) {
    await save(`home-${art}.jpg`, await draw(await data(join(repo, `public/assets/hero/${art}-tall.webp`), 'image/webp'), 0, 0, 'image/jpeg', .9));
    for (const tile of TILES) await save(`${tile}-${art}.jpg`, await draw(await data(join(mock, `pictures/tile-${tile}-${art}.webp`), 'image/webp'), 0, 0, 'image/jpeg', .92));
  }
  // The small ones in lists.
  for (const id of CIRCUITS) await save(`thumb-${id}.jpg`, await draw(await data(join(repo, `public/assets/circuits/${id}.webp`), 'image/webp'), 288, 162, 'image/jpeg', .92));
  if (large) for (const paint of PAINTS) await save(`car-${paint}.png`, await draw(await data(join(large, `car-${paint}.png`), 'image/png'), 1440, 720, 'image/png'));
  if (large) for (const id of CIRCUITS) await save(`circuit-${id}.jpg`, await draw(await data(join(large, id + '.png'), 'image/png'), 1440, 810, 'image/jpeg', .9));
} finally { await browser.close(); }
for (const font of ['Barlow-Regular', 'BarlowCondensed-BoldItalic']) await copyFile(join(repo, `public/assets/fonts/${font}.ttf`), join(out, font + '.ttf'));
await copyFile(join(repo, 'public/licenses/Barlow.txt'), join(out, 'Barlow-OFL.txt'));
await copyFile(join(mock, 'app-icon/icon-1024.png'), fileURLToPath(new URL('../AppIcon.png', import.meta.url)));
