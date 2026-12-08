// RESP-01 (docs/plans/pending/responsive-ui.md): responsive layout audit. Visits menus at each iPhone class and both
// orientations and reports text that wraps where it should not, horizontal overflow, controls outside the screen and
// touch targets under 44 px. Start the game first (`pnpm dev`), then:
//   node tools/ui-audit/responsive-audit.mjs [--base http://127.0.0.1:5173] [--out artifacts/ui-audit]
import { chromium } from "@playwright/test";
import { mkdirSync, writeFileSync } from "node:fs";

const arg = (name, fallback) => { const i = process.argv.indexOf("--" + name); return i > 0 ? process.argv[i + 1] : fallback; };
const base = arg("base", "http://127.0.0.1:5173"), out = arg("out", "artifacts/ui-audit");
const sizes = [
  { name: "small-se", width: 375, height: 667 },
  { name: "standard-13", width: 390, height: 844 },
  { name: "pro-17", width: 402, height: 874 },
  { name: "max-17", width: 440, height: 956 },
];
// Each screen is reached from Home by clicking buttons by accessible name (or a CSS selector prefixed with "css=").
const screens = [
  { name: "home", steps: [] },
  { name: "solo-setup", steps: ["Solo Race"] },
  { name: "multiplayer-menu", steps: ["Multiplayer"] },
  { name: "time-trial-setup", steps: ["Time Trial"] },
  { name: "collection", steps: ["Collection"] },
  { name: "settings", steps: ["css=[data-action=\"settings\"], [aria-label=\"Settings\"]"] },
];

// Runs in the page: every visible control or label whose text wraps, overflows, leaves the screen or is too small.
function inspect() {
  const findings = [], vw = innerWidth, vh = innerHeight;
  const label = el => (el.getAttribute("aria-label") || el.textContent || "").replace(/\s+/g, " ").trim().slice(0, 60);
  const visible = el => { const r = el.getBoundingClientRect(), s = getComputedStyle(el); return r.width > 0 && r.height > 0 && s.visibility !== "hidden" && s.display !== "none" && +s.opacity > 0.05; };
  // Text checks per text node, so a control's deliberate second line (a name and a note) is not counted as wrapping.
  const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  for (let node = walker.nextNode(); node; node = walker.nextNode()) {
    const text = node.textContent.replace(/\s+/g, " ").trim(), el = node.parentElement;
    if (!text || !el || !visible(el) || el.closest("[hidden], [aria-hidden=true], script, style")) continue;
    const range = document.createRange(); range.selectNodeContents(node);
    const tops = new Set([...range.getClientRects()].filter(r => r.width > 1).map(r => Math.round(r.top)));
    if (tops.size < 2) continue;
    const words = text.split(" ").length, control = el.closest("button, [role=button], label, h1, h2, h3, .segmented, .tag, .chip, .setting-name, th, td");
    if (words === 1) findings.push({ kind: "word-split", text: text.slice(0, 60), lines: tops.size });
    else if (control && words <= 4) findings.push({ kind: "wrapped", text: text.slice(0, 60), lines: tops.size });
  }
  const controls = document.querySelectorAll("button, [role=button], a");
  for (const el of controls) {
    if (!visible(el) || el.closest("[hidden], [aria-hidden=true]")) continue;
    const r = el.getBoundingClientRect(), text = label(el);
    if (el.scrollWidth > el.clientWidth + 1 && getComputedStyle(el).overflowX !== "visible") findings.push({ kind: "clipped", text });
    if ((r.right > vw + 1 || r.left < -1) && !el.closest("[data-scroll-x], .circuit-picker, .circuit-list")) findings.push({ kind: "offscreen", text, rect: [Math.round(r.left), Math.round(r.top), Math.round(r.width), Math.round(r.height)] });
    if ((r.width < 44 || r.height < 44) && !el.closest(".text-button") && !el.matches(".text-button")) findings.push({ kind: "small-target", text, size: [Math.round(r.width), Math.round(r.height)] });
  }
  if (document.documentElement.scrollWidth > vw + 1) findings.push({ kind: "page-overflow", width: document.documentElement.scrollWidth });
  return findings;
}

const browser = await chromium.launch(process.env.CHROME_PATH ? { executablePath: process.env.CHROME_PATH } : {});
const report = [];
mkdirSync(out, { recursive: true });
for (const size of sizes) for (const landscape of [false, true]) {
  const viewport = landscape ? { width: size.height, height: size.width } : { width: size.width, height: size.height };
  const context = await browser.newContext({ viewport, deviceScaleFactor: 2, isMobile: true, hasTouch: true });
  for (const screen of screens) {
    const page = await context.newPage(), id = `${size.name}-${landscape ? "landscape" : "portrait"}-${screen.name}`;
    try {
      await page.goto(base + "/", { waitUntil: "load" });
      await page.waitForSelector(".mode-menu", { timeout: 30000 });
      for (const step of screen.steps) {
        const target = step.startsWith("css=") ? page.locator(step.slice(4)).first() : page.getByRole("button", { name: step, exact: true }).first();
        await target.click({ timeout: 8000 });
        await page.waitForTimeout(600);
      }
      await page.waitForTimeout(400);
      const findings = await page.evaluate(inspect);
      await page.screenshot({ path: `${out}/${id}.png` });
      report.push({ id, size: size.name, landscape, screen: screen.name, viewport, findings });
      console.log(id, findings.length);
    } catch (error) {
      report.push({ id, size: size.name, landscape, screen: screen.name, viewport, error: String(error).slice(0, 200) });
      console.log(id, "error", String(error).slice(0, 120));
    } finally { await page.close(); }
  }
  await context.close();
}
await browser.close();
writeFileSync(`${out}/report.json`, JSON.stringify(report, null, 1));
