// RESP-01 (docs/plans/pending/responsive-ui.md): responsive layout audit. Visits every screen in screens.mjs at each
// iPhone class and both orientations and reports text that wraps where it should not, clipped or off-screen
// controls, small touch targets and sideways page scroll (inspect.mjs). Start the game (`pnpm dev`) and, for the
// Private Race and Speed Cup screens, a room server on port 2567 with Speed Cup storage in memory:
//   pnpm duel:build && PORT=2567 CUP_MEMORY=1 VOICE_PROVIDER=off node dist-server/index.js
// then:
//   node tools/ui-audit/responsive-audit.mjs [--base http://127.0.0.1:5173] [--out artifacts/ui-audit] [--no-server]
//     [--long-names] [--only screen,screen] [--sizes small-se,max-17]
// CHROME_PATH picks a Chromium build when the default one is not installed.
import { chromium } from "@playwright/test";
import { mkdirSync, writeFileSync } from "node:fs";
import { inspectLayout } from "./inspect.mjs";
import { LONG_NAME_INIT, SCREENS, SIZES } from "./screens.mjs";

const arg = (name, fallback) => { const i = process.argv.indexOf("--" + name); return i > 0 ? process.argv[i + 1] : fallback; };
const flag = name => process.argv.includes("--" + name);
const base = arg("base", "http://127.0.0.1:5173"), out = arg("out", "artifacts/ui-audit");
const only = arg("only", "")?.split(",").filter(Boolean), sizesWanted = arg("sizes", "")?.split(",").filter(Boolean);
const screens = SCREENS.filter(s => (!flag("no-server") || !s.server) && (!only.length || only.includes(s.name)));
const sizes = SIZES.filter(s => !sizesWanted.length || sizesWanted.includes(s.name));

const browser = await chromium.launch(process.env.CHROME_PATH ? { executablePath: process.env.CHROME_PATH } : {});
const report = [];
mkdirSync(out, { recursive: true });
// Each screen opens once per size in portrait and is inspected again after turning to landscape (rooms and cups
// are rate-limited per address; a turned phone is also the real case).
for (const size of sizes) for (const screen of screens) {
  const context = await browser.newContext({ viewport: { width: size.width, height: size.height }, deviceScaleFactor: 2, isMobile: true, hasTouch: true });
  if (flag("long-names")) await context.addInitScript(LONG_NAME_INIT, "Maximiliano Wright");
  const page = await context.newPage();
  try {
    await page.goto(base + "/", { waitUntil: "load" });
    await page.waitForSelector(".mode-menu", { timeout: 30000 });
    await screen.open(page);
    for (const landscape of [false, true]) {
      const viewport = landscape ? { width: size.height, height: size.width } : { width: size.width, height: size.height }, id = `${size.name}-${landscape ? "landscape" : "portrait"}-${screen.name}`;
      if (landscape) { await page.setViewportSize(viewport); await page.waitForTimeout(700); }
      const findings = await page.evaluate(inspectLayout);
      await page.screenshot({ path: `${out}/${id}.png` });
      report.push({ id, size: size.name, landscape, screen: screen.name, viewport, findings });
      console.log(id, findings.length, findings.map(f => `${f.kind}:${f.text ?? ""}`).join(" | ").slice(0, 220));
    }
  } catch (error) {
    report.push({ id: `${size.name}-${screen.name}`, size: size.name, screen: screen.name, error: String(error).slice(0, 300) });
    console.log(`${size.name}-${screen.name}`, "error", String(error).slice(0, 160));
  } finally { await context.close(); }
}
await browser.close();
writeFileSync(`${out}/report.json`, JSON.stringify(report, null, 1));
const total = report.reduce((n, r) => n + (r.findings?.length ?? 0), 0), errors = report.filter(r => r.error).length;
console.log(`findings ${total}, screens with errors ${errors}`);
process.exitCode = total || errors ? 1 : 0;
