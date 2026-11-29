import { chromium } from 'playwright';
const browser = await chromium.launch({ executablePath: '/opt/pw-browsers/chromium-1243/chrome-linux64/chrome', args: ['--use-angle=swiftshader','--enable-unsafe-swiftshader'] });
const page = await (await browser.newContext({ viewport: { width: 1280, height: 720 } })).newPage();
await page.goto('http://127.0.0.1:5173/?graphics=low'); await page.waitForFunction(() => window.__roadster?.getGraphics().renderReady, undefined, { timeout: 90000 });
await page.getByRole('button', { name: 'Time Trial', exact: true }).click(); await page.getByRole('button', { name: 'Draw racing line' }).click();
await page.waitForTimeout(4000);
const r = await page.evaluate(async () => {
  const w = window.__roadster.getWorld(); const out = [];
  w.setDriverPaints(Array(8).fill('#c0c4c8'));
  for (const n of [1, 2, 4, 6, 8]) { for (let k = 0; k < 2; k++) { try { w.setPlayers(n); } catch {} w.setDriverPaints(Array(8).fill('#c0c4c8')); } w.showVehicles(null, n); await new Promise(r => setTimeout(r, 2500));
    const v = w.vehicles[0].root.getChildMeshes(); out.push({ n, drawCalls: w.drawCalls, activeMeshes: w.scene.getActiveMeshes().length, perCarMeshes: v.filter(m => m.isEnabled()).length, perCarTris: v.reduce((s, m) => s + (m.getTotalIndices?.() ?? 0) / 3, 0) | 0 }); }
  return out;
});
console.log(JSON.stringify(r));
await browser.close();
