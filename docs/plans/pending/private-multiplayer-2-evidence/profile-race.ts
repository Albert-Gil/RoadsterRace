import { findCircuit } from '../../../../src/content/circuits';
import { compileRoute, createPracticeSamples } from '../../../../src/core/route';
import { RaceSimulation } from '../../../../src/core/simulation';
import { stepRacers, createContactLog } from '../../../../src/core/stepping';
import { gridPose } from '../../../../src/core/local-race';
const track = findCircuit(process.argv[2] ?? 'lax').track;
const r = compileRoute(createPracticeSamples(track), track); if (!r.ok) throw Error(r.message);
console.log('barriers', track.barriers?.length, 'centerline', track.centerline.length, 'terrain', !!track.terrain, 'hazards', (track as any).hazards?.length);
for (let rep = 0; rep < 3; rep++) {
  const racers = Array.from({ length: 6 }, () => new RaceSimulation(r.route, track, 3));
  racers.forEach((racer, i) => { const p = gridPose(track, 0, (i % 4 - 1.5) * 3.36, Math.floor(i / 4)); racer.state.position = { x: p.x, z: p.z }; racer.state.heading = p.heading; racer.gridPending = true; });
  const log = createContactLog();
  for (let tick = 0; tick < 3000 && !racers.every(x => x.state.finished); tick++) stepRacers(racers, track, tick / 60, log);
}
