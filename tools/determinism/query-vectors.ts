import type { DeterministicContext } from './harness.ts';
import { sharedMath } from './shared-math.ts';
import { projectToPolylineNear } from '../../src/core/nearest';
import { roadEdges } from '../../src/core/road-geometry';
import { locateRoad, roadGrade, roadHeight, roadSupportWidth, supportBelow } from '../../src/core/elevation';
import { sampleTerrain } from '../../src/core/terrain';
import { groundHeight, supported, vehicleSupported, jumpPoint } from '../../src/core/support';
import { sampleSurface } from '../../src/core/simulation';
import { barrierContact } from '../../src/core/barriers';
import { mix, samplePolyline } from '../../src/core/geometry';
import type { Point } from '../../src/core/types';

export default function vectors({ circuits, trackChecksums }: DeterministicContext) {
  for (const [key, fn] of Object.entries(sharedMath))
    if (Reflect.get(Math, key) !== fn) throw Error('Missing twin ' + key);
  return circuits.map(({ id, track: t }) => {
    const rows: unknown[] = [];
    function probe(at: Point, hint?: number, elevation = 0, flight = false, permit?: string) {
      const heading = (rows.length % 17 - 8) * .37, clearance = rows.length % 3 ? 0 : .18;
      const p = { x: at.x, z: at.z, courseProgress: hint, sectionId: at.sectionId, y: at.y };
      const near = projectToPolylineNear(p, t.centerline, t.distances);
      const r = locateRoad(p, t), s = sampleSurface(p, t);
      const hit = barrierContact(p, heading, t, clearance, elevation, flight, permit ? [permit] : []);
      rows.push([[p.x, p.z, p.y, p.sectionId, hint, heading, clearance, elevation, flight, permit],
        [near.distance, near.progress, near.point.x, near.point.z,
         r.distance, r.progress, r.score, r.point.x, r.point.z, r.branchId, r.section?.id, r.height, r.supportWidth,
         roadHeight(t,r.progress), roadGrade(t,r.progress), roadSupportWidth(t,r.progress),
         t.terrain && sampleTerrain(p,t), groundHeight(p,t), supported(p,t), vehicleSupported(p,heading,t),
         supportBelow(p,elevation,t), s.sandAmount, s.grip, s.response, s.drag, s.surface,
         hit?.barrier.id, hit?.depth, hit?.point.x, hit?.point.z, hit?.normal.x, hit?.normal.z]]);
    }
    const edges: unknown[] = [];
    function edge(path: Point[], width: number, closed: boolean, key: string) {
      const [left,right] = roadEdges(path,width,closed);
      for (const i of new Set([0,1,Math.floor(path.length/2),path.length-1]))
        edges.push([key,i,left[i].x,left[i].z,right[i].x,right[i].z]);
    }
    edge(t.centerline,t.roadWidth,true,'');
    probe(t.start); probe(t.start,-2); probe(t.start,t.length+2); probe({x:900,z:-800});
    for (let k=0;k<12;k++) {
      const i=Math.floor(k*(t.centerline.length-1)/12), a=t.centerline[i], b=t.centerline[i+1];
      const h=Math.atan2(b.x-a.x,b.z-a.z), p=mix(a,b,.5);
      for (const d of [0,7.1,8.9,-14]) probe({x:p.x+d*Math.cos(h),z:p.z-d*Math.sin(h)});
    }
    for (const section of t.sections ?? []) for (const d of [section.from,(section.from+section.to)/2]) {
      const p=samplePolyline(t.centerline,t.distances,d);
      probe({...p,sectionId:section.id},d,roadHeight(t,d));
    }
    for (const j of t.jumps ?? []) for (const d of [j.rampLength/2,j.rampLength+j.gap/2])
      probe(jumpPoint(j,d),j.entryProgress,10,true);
    for (const h of t.hopShortcuts ?? []) {
      edge(h.branch,h.width,false,h.id);
      probe(h.branch[Math.floor(h.branch.length/2)]);
    }
    for (const d of [...(t.decks ?? []),...(t.waterOpenings ?? []),...(t.pavedAreas ?? []).map(footprint=>({footprint}))])
      probe(mix(d.footprint[0],d.footprint[2],.5),undefined,20);
    for (const b of t.barriers) {
      const p=mix(b.footprint[0],b.footprint[1],.5), y=b.baseHeight ?? 0;
      probe({...p,y},undefined,y);
      if (b.slopedFace || b.kind==='cliff-face' || b.deckSurfaceId || b===t.barriers[0]) {
        probe({...p,y},undefined,y+b.height+1,true);
        probe({...p,y},undefined,y+b.height+1,true,b.id);
      }
    }
    return {id,checksum:trackChecksums[id],edges,rows};
  });
}
