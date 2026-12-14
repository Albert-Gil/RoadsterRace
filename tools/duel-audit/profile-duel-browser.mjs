import "./register-source.mjs";
import { Client } from "@colyseus/sdk";
import { fork } from "node:child_process";
import { appendFileSync } from "node:fs";
import { setTimeout as sleep } from "node:timers/promises";
import { chromium } from "@playwright/test";
import { browserOptions } from "../browser-options.mjs";
import { preview } from "vite";
const { createPracticeSamples } = await import("../../src/core/route.ts");
const { findCircuit } = await import("../../src/content/circuits.ts");
const { latencyProxy } = await import("../../tests/duels/latency-proxy.ts");
const port = Number(process.env.DUEL_BROWSER_PORT || 2704), gamePort = Number(process.env.DUEL_PREVIEW_PORT || 5284);
const server = fork(new URL("./profile-room-server.mjs", import.meta.url), [], {
  env: {
    ...process.env,
    PORT: String(port)
  },
  execArgv: ["--experimental-transform-types"]
});
let browser, site;
try {
  site = await preview({
    configFile: "tests/duels/vite.config.ts",
    build: { outDir: process.env.DUEL_SITE || "artifacts/duel-test-site" },
    preview: {
      port: gamePort,
      host: "127.0.0.1",
      strictPort: true
    }
  });
  browser = await chromium.launch(browserOptions());
  const ids = [
    "coastal-launch",
    "golden-gate",
    "santa-monica"
  ];
  const scenarios = [
    [
      4,
      ids[0],
      0,
      0,
      4
    ],
    [
      4,
      ids[0],
      150,
      40,
      4
    ],
    [
      4,
      ids[0],
      0,
      0,
      1
    ],
    [
      2,
      ids[0],
      0,
      0,
      2
    ],
    [
      3,
      ids[0],
      0,
      0,
      3
    ],
    [
      4,
      ids[1],
      0,
      0,
      4
    ],
    [
      4,
      ids[2],
      0,
      0,
      4
    ]
  ];
  for (const [n, id, rtt, jitter, rendered] of scenarios.slice(Number(process.env.DUEL_FROM || 0), Number(process.env.DUEL_TO || 7))) {
    const proxy = await latencyProxy(port, rtt, jitter);
    const contexts = await Promise.all(Array.from({ length: rendered }, () => browser.newContext({
      viewport: {
        width: 800,
        height: 600
      },
      deviceScaleFactor: 1
    })));
    const pages = await Promise.all(contexts.map((c) => c.newPage()));
    const host = pages[0], peers = [];
    try {
      await host.goto("http://127.0.0.1:" + gamePort + "/?duelServer=" + encodeURIComponent("http://127.0.0.1:" + proxy.port));
      await host.getByRole("button", { name: "Multiplayer" }).click();
      await host.getByRole("button", { name: "Private Duel" }).click();
      await host.getByRole("dialog").getByLabel("Circuit", { exact: true }).selectOption(id);
      await host.getByRole("dialog").getByLabel("Race distance", { exact: true }).selectOption("3");
      await host.getByRole("button", { name: "Create room" }).click();
      await host.getByText("Private room", { exact: true }).waitFor();
      const invite = new URL(host.url());
      invite.searchParams.set("duelServer", "http://127.0.0.1:" + proxy.port);
      for (const guest of pages.slice(1)) {
        await guest.goto(invite.href);
        await guest.getByRole("button", {
          name: "Join room",
          exact: true
        }).click();
        await guest.getByText("Private room", { exact: true }).waitFor({ timeout: 6e4 });
      }
      const track = findCircuit(id).track;
      const lines = Array.from({ length: n }, (_, i) => createPracticeSamples(track, 7 + i * .15));
      const health = await (await fetch("http://127.0.0.1:" + port + "/health")).json();
      for (let i = rendered; i < n; i++) {
        const c = await new Client("http://127.0.0.1:" + proxy.port).joinById(await host.evaluate(() => window.__roadsterDuel.room.roomId), {
          protocol: health.protocol,
          physics: health.physics,
          compiler: health.compiler,
          versions: health.tracks
        });
        c.onMessage("room", (v) => {
          if (v.phase === "drawing" && !c.locked) {
            c.locked = true;
            c.send("line", {
              round: v.round,
              samples: lines[i].map((p) => [
                p.x,
                p.z,
                p.time
              ])
            });
          }
        });
        c.onMessage("frame", () => {});
        c.onMessage("cooldowns", () => {});
        peers.push(c);
      }
      await host.getByRole("button", { name: "Start drawing" }).click();
      await Promise.all(pages.map(async (p, i) => {
        await p.evaluate(() => {
          const d = window.__roadsterDuel, orig = d.hooks.frame, settle = d.settle.bind(d);
          const a = window.audit = {
            frames: [],
            clock: [],
            renders: [],
            acks: [],
            inputs: []
          };
          d.hooks.frame = function(f, view) {
            a.clock.push([
              f.tick,
              f.countdown,
              performance.now()
            ]);
            if (view.phase === "racing") a.frames.push([
              f.tick,
              performance.now(),
              f.cars[d.seatIndex].elevation
            ]);
            return orig.call(this, f, view);
          };
          d.settle = function(r) {
            a.acks.push({
              ...r,
              at: performance.now()
            });
            return settle(r);
          };
          document.addEventListener("pointerdown", (e) => {
            const button = e.target.closest("#hop-button,#thrust-button");
            if (!button) return;
            const input = [button.id, performance.now()];
            a.inputs.push(input);
          }, true);
          document.addEventListener("pointerdown", (event) => {
            const button = event.target.closest("#hop-button,#thrust-button");
            if (button) a.inputs.at(-1)?.push(performance.now(), button.hasPointerCapture(event.pointerId));
          });
          const inspect = (t) => {
            if (d.view?.phase === "racing" && d.latest?.tick > 0) {
              const w = window.__roadster.getWorld(), v = w.vehicles[d.seatIndex]?.root.position, s = d.hooks.ownShown?.()?.display;
              a.renders.push([
                t,
                d.latest.tick,
                v?.x,
                v?.y,
                v?.z,
                s?.catchingUp,
                s?.shownDistance,
                s?.serverDistance,
                s?.leadMs,
                w.scene.getFrameId(),
                w.vehicles.slice(0, d.latest.cars.length).map(car => {
                  const position = car.root.position;
                  return [position.x, position.y, position.z];
                })
              ]);
            }
            requestAnimationFrame(inspect);
          };
          requestAnimationFrame(inspect);
        });
        await p.waitForFunction(() => window.__roadster?.getState().phase === "drawing" && window.__roadster.getGraphics().renderReady);
        await p.evaluate((seat) => window.__roadster.usePracticeLine(false, 7 + seat * .15), i);
      }));
      await Promise.all(pages.map((p, i) => p.evaluate((line) => window.__roadsterDuel.lock(line), lines[i])));
      await Promise.all(pages.map((p) => p.waitForFunction(() => window.__roadsterDuel?.latest?.tick >= 90)));
      await host.locator("#hop-button").click();
      await host.locator("#thrust-button").click();
      await sleep(10500);
      const seats = await Promise.all(pages.map((p) => p.evaluate(() => {
        const d = window.__roadsterDuel, w = window.__roadster.getWorld(), gl = w.engine._gl, ext = gl.getExtension("WEBGL_debug_renderer_info");
        return {
          room: d.room.roomId,
          ...window.audit,
          commands: d.commandLog,
          graphics: window.__roadster.getGraphics(),
          renderer: ext && gl.getParameter(ext.UNMASKED_RENDERER_WEBGL),
          assets: performance.getEntriesByType("resource").reduce((sum, r) => sum + r.transferSize, 0)
        };
      })));
      appendFileSync(process.env.DUEL_BROWSER_LOG || "duel-browser.jsonl", JSON.stringify({
        n,
        id,
        rtt,
        jitter,
        rendered,
        seats
      }) + "\n");
      console.log(n, id, rtt, seats.map((s) => s.renders.length));
    } catch (error) {
      console.error(await Promise.all(pages.map((p) => p.locator("dialog[open]").allInnerTexts().catch(() => []))));
      throw error;
    } finally {
      await Promise.allSettled(peers.map((c) => c.leave()));
      await Promise.allSettled(pages.map((p) => p.evaluate(() => window.__roadsterDuel?.room?.leave())));
      await Promise.allSettled(contexts.map((c) => c.close()));
      await proxy.close();
    }
    // Normal leaves release seats; allow room disposal before the next fixture.
    await sleep(1e3);
  }
} finally {
  await browser?.close();
  await site?.close();
  server.kill();
}
