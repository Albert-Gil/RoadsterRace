// RESP-01 screens: each opens from Home ("/" already loaded) with Playwright. `server` screens need a room and cup
// server (dev default host:2567, or the duel test servers).
const byName = (page, name) => page.getByRole("button", { name, exact: true }).first();
const settle = page => page.waitForTimeout(700);
export const SCREENS = [
  { name: "home", open: async () => {} },
  { name: "solo-setup", open: async page => { await byName(page, "Solo Race").click(); await settle(page); } },
  { name: "multiplayer-menu", open: async page => { await byName(page, "Multiplayer").click(); await settle(page); } },
  { name: "time-trial-setup", open: async page => { await byName(page, "Time Trial").click(); await settle(page); } },
  { name: "collection", open: async page => { await byName(page, "Collection").click(); await settle(page); } },
  { name: "challenges", open: async page => { await byName(page, "Challenges").click(); await settle(page); } },
  { name: "settings", open: async page => { await page.locator('[data-action="settings"]').first().click(); await settle(page); } },
  { name: "drawing", open: async page => {
    await byName(page, "Time Trial").click(); await byName(page, "1 lap").click(); await byName(page, "Draw racing line").click();
    await page.waitForFunction(() => window.__roadster?.getState().phase === "drawing", null, { timeout: 30000 }); await settle(page);
  } },
  { name: "race-hud", open: async page => {
    await byName(page, "Time Trial").click(); await byName(page, "1 lap").click(); await byName(page, "Draw racing line").click();
    await page.waitForFunction(() => window.__roadster?.getState().phase === "drawing", null, { timeout: 30000 });
    await page.evaluate(() => window.__roadster.usePracticeLine()); await byName(page, "Race this line").click();
    await page.waitForFunction(() => window.__roadster?.getState().phase === "racing", null, { timeout: 60000 }); await settle(page);
  } },
  { name: "private-entry", server: true, open: async page => { await byName(page, "Multiplayer").click(); await page.locator('[data-action="private-duel"]').first().click(); await settle(page); } },
  { name: "private-lobby", server: true, open: async page => {
    await byName(page, "Multiplayer").click(); await page.locator('[data-action="private-duel"]').first().click();
    await byName(page, "Create room").click();
    await page.getByRole("dialog").getByText("Private room", { exact: true }).waitFor({ timeout: 45000 }); await settle(page);
  } },
  { name: "cup-create", server: true, open: async page => { await byName(page, "Multiplayer").click(); await page.locator('[data-action="weekend-cup"]').first().click(); await page.getByLabel("Cup name").waitFor({ timeout: 20000 }); await settle(page); } },
  { name: "cup-home", server: true, open: async page => {
    await byName(page, "Multiplayer").click(); await page.locator('[data-action="weekend-cup"]').first().click();
    await page.getByLabel("Cup name").fill("Weekend Cup"); await byName(page, "Create cup").click();
    await page.locator(".cup-code-value").waitFor({ timeout: 20000 }); await settle(page);
  } },
];
/** The device matrix (docs/plans/pending/responsive-ui.md). */
export const SIZES = [
  { name: "small-se", width: 375, height: 667 },
  { name: "standard-13", width: 390, height: 844 },
  { name: "pro-17", width: 402, height: 874 },
  { name: "max-17", width: 440, height: 956 },
];
/** RESP-09: the longest driver name the game accepts, stored before the page loads (stress for cards and tables). */
export const LONG_NAME_INIT = name => {
  // Every driver gets the longest accepted name (18 characters); other saved choices are kept or defaulted.
  try {
    const key = "roadster-race.preferences.v1", saved = JSON.parse(localStorage.getItem(key) || "null") || { version: 1, laps: 2, ghost: true, circuitId: "coastal-launch" };
    saved.version = 1; saved.drivers = [0, 1, 2, 3].map(i => ({ ...(saved.drivers?.[i] ?? {}), name }));
    localStorage.setItem(key, JSON.stringify(saved));
  } catch { /* storage unavailable */ }
};
