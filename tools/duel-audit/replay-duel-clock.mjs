// Replay recorded browser arrivals and presentation timestamps through FramePlayback.
import { readFileSync } from "node:fs";
import { pathToFileURL } from "node:url";
import { resolve } from "node:path";
const { FramePlayback, OTHER_EXTRAPOLATE_MS } = await import(pathToFileURL(resolve(process.env.DUEL_CLOCK_SOURCE || "src/duels/playback.ts")));
const extrapolateTicks = OTHER_EXTRAPOLATE_MS * 60 / 1000;
const lines = readFileSync(process.argv[2], "utf8").trim().split("\n");
for (const line of lines) {
  const run = JSON.parse(line);
  for (const [seat, trace] of run.seats.entries()) {
    if (!trace.clock) continue;
    const p = new FramePlayback(), lead = [], clock = trace.clock;
    let i = 0, extra = 0, held = 0, normal = 0;
    for (const [stamp, tick] of trace.renders) {
      while (i < clock.length && clock[i][2] <= stamp) {
        const [t, countdown, at] = clock[i++];
        p.push({
          round: 1,
          tick: t,
          countdown,
          cars: [],
          order: [],
          events: []
        }, at);
      }
      if (!p.latest || p.latest.tick < 12 || tick < 12) continue;
      const sample = p.sample(stamp);
      if (sample.alpha > 1) {
        extra++;
        if ((sample.alpha - 1) * (sample.to.tick - sample.from.tick) >= extrapolateTicks - 1e-6) held++;
      } else normal++;
      lead.push(p.aheadOf(p.latest, stamp, 0));
    }
    lead.sort((a, b) => a - b);
    console.log(JSON.stringify({
      n: run.n,
      rendered: run.rendered,
      circuit: run.id,
      rtt: run.rtt,
      seat,
      frames: lead.length,
      extra,
      held,
      normal,
      ageMedian: lead[Math.floor(lead.length * .5)],
      ageP95: lead[Math.floor(lead.length * .95)]
    }));
  }
}
