import { chromium } from "@playwright/test";

/**
 * Draw calls, active meshes and per-car triangles for 1–8 cars in the drawing view (plan backlog B03).
 *
 *   pnpm dev   # in another terminal
 *   node tools/duel-audit/probe-car-draw-calls.mjs [--url http://127.0.0.1:5173/] [--circuits coastal-launch,lax] [--graphics low]
 *
 * Uses CHROME_PATH when set. Cars are added through the scene (`setPlayers`), so counts above four work before the
 * game allows those rooms; eight paints are set first because a fifth car without a paint crashes today
 * (docs/OPEN_ISSUES.md OI-1). Software WebGL gives relative numbers only; compare before/after on one machine.
 * The racing budget (150 draw calls for four cars with effects) is checked by tests/browser/car-effects-budget.spec.ts.
 */
const args = Object.fromEntries(process.argv.slice(2).reduce((pairs, value, i, all) => (value.startsWith("--") ? [...pairs, [value.slice(2), all[i + 1]]] : pairs), []));
const url = args.url ?? "http://127.0.0.1:5173/", graphics = args.graphics ?? "low";
const circuits = (args.circuits ?? "coastal-launch,lax").split(",");
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH || undefined, args: ["--use-angle=swiftshader", "--enable-unsafe-swiftshader"] });
try {
  for (const circuit of circuits) {
    const page = await (await browser.newContext({ viewport: { width: 1280, height: 720 } })).newPage();
    await page.goto(`${url}?circuit=${circuit}&graphics=${graphics}`);
    await page.waitForFunction(() => window.__roadster?.getGraphics().renderReady, undefined, { timeout: 120000 });
    await page.getByRole("button", { name: "Time Trial", exact: true }).click();
    await page.getByRole("button", { name: "Draw racing line" }).click();
    await page.waitForTimeout(4000);
    const rows = await page.evaluate(async () => {
      const world = window.__roadster.getWorld(), out = [];
      for (const n of [1, 2, 4, 6, 8]) {
        for (let attempt = 0; attempt < 2; attempt++) { try { world.setPlayers(n); } catch { /* OI-1 */ } world.setDriverPaints(Array(8).fill("#c0c4c8")); }
        world.showVehicles(null, n);
        await new Promise(resolve => setTimeout(resolve, 2500));
        const car = world.vehicles[0].root.getChildMeshes();
        out.push({ cars: n, drawCalls: world.drawCalls, activeMeshes: world.scene.getActiveMeshes().length,
          perCarMeshes: car.filter(m => m.isEnabled()).length, perCarTriangles: Math.round(car.reduce((sum, m) => sum + (m.getTotalIndices?.() ?? 0) / 3, 0)) });
      }
      return out;
    });
    const perCar = (rows.at(-1).drawCalls - rows[0].drawCalls) / (rows.at(-1).cars - rows[0].cars);
    console.log(JSON.stringify({ circuit, graphics, rows, drawCallsPerAddedCar: +perCar.toFixed(1) }));
    await page.context().close();
  }
} finally {
  await browser.close();
}
