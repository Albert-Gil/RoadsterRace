import { clamp, cumulative, distance, lerp, modulo,samplePolyline } from './geometry';
import{deckPlanningHeight,deckAt,deckElevation}from'./decks';
import type { HopShortcut, Point, RoadSection, TrackBarrier, TrackDefinition } from './types';
import { sampleTerrain,terrainRoadHeight } from './terrain';
import { insideBarrier } from './barriers';
import { nearbySegments, segmentGrid, type SegmentGrid } from './nearest';
const branchCache=new WeakMap<HopShortcut,number[]>();
function branchDistances(h:HopShortcut){let ds=branchCache.get(h);if(!ds){ds=cumulative(h.branch);branchCache.set(h,ds);}return ds;}
interface Bounds { minX: number; maxX: number; minZ: number; maxZ: number }
type Segment = Bounds & { a: Point; b: Point; from: number; to: number; branchId?: string };
type ProgressBin = Bounds & { segments: Segment[] };
function roadSegment(a: Point, b: Point, from: number, to: number, branchId?: string): Segment {
  // Include the rounded end of the same lerp used by the projection.
  const endX = lerp(a.x, b.x, 1), endZ = lerp(a.z, b.z, 1);
  return { a, b, from, to, branchId, minX: Math.min(a.x, endX), maxX: Math.max(a.x, endX),
    minZ: Math.min(a.z, endZ), maxZ: Math.max(a.z, endZ) };
}
const segmentCache=new WeakMap<TrackDefinition,{all:Segment[];bins:Map<number,ProgressBin>;grid:SegmentGrid}>();
const terrainBounds=new WeakMap<TrackDefinition,{min:number;max:number}>();
function segments(track:TrackDefinition){
 let result=segmentCache.get(track);if(result)return result;
 const all:Segment[]=[],bins=new Map<number,ProgressBin>();
 for(let i=1;i<track.centerline.length;i++)all.push(roadSegment(track.centerline[i-1],track.centerline[i],track.distances[i-1],track.distances[i]));
 for(const h of track.hopShortcuts??[]){const ds=branchDistances(h),n=ds.at(-1)!;for(let i=1;i<h.branch.length;i++)all.push(roadSegment(h.branch[i-1],h.branch[i],lerp(h.entryProgress,h.exitProgress,ds[i-1]/n),lerp(h.entryProgress,h.exitProgress,ds[i]/n),h.id));}
 for (const segment of all) for (let i = Math.floor(segment.from / 16); i <= Math.floor(segment.to / 16); i++) {
   const bin = bins.get(i);
   if (!bin) {
     const { minX, maxX, minZ, maxZ } = segment;
     bins.set(i, { minX, maxX, minZ, maxZ, segments: [segment] });
   } else {
     bin.segments.push(segment);
     bin.minX = Math.min(bin.minX, segment.minX); bin.maxX = Math.max(bin.maxX, segment.maxX);
     bin.minZ = Math.min(bin.minZ, segment.minZ); bin.maxZ = Math.max(bin.maxZ, segment.maxZ);
   }
 }
 result={all,bins,grid:segmentGrid(all.length,i=>[all[i].a,all[i].b])};segmentCache.set(track,result);return result;
}
export function sectionAt(track: TrackDefinition, progress: number): RoadSection | undefined {
  const p = modulo(progress, track.length);
  return track.sections?.find(s => p >= s.from - 1e-6 && p < s.to - 1e-6) ?? track.sections?.[0];
}
export function roadHeight(track: TrackDefinition, progress: number) {
  if(track.decks)return deckPlanningHeight(samplePolyline(track.centerline,track.distances,modulo(progress,track.length)),track)??0;
  if(track.terrain)return terrainRoadHeight(track,progress);
  const section = sectionAt(track, progress); if (!section) return 0;
  const p = clamp(modulo(progress, track.length) - section.from, 0, section.to - section.from), h = section.heights;
  for (let i = 1; i < h.length; i++) if (p <= h[i][0]) return lerp(h[i-1][1], h[i][1], clamp((p-h[i-1][0])/(h[i][0]-h[i-1][0] || 1),0,1));
  return h.at(-1)![1];
}
export function roadGrade(track: TrackDefinition, progress: number) { return (roadHeight(track, progress + .15) - roadHeight(track, progress - .15)) / .3; }

/** Road crown and continuous surrounding terrain share this exact physical surface. */
export function terrainElevation(p:Point,track:TrackDefinition){
  return terrainSurface(p,track).height;
}
/** One global physical sample, including its nearest driving corridor. */
export function terrainSurface(p:Point,track:TrackDefinition){
  // A heightfield has one physical height per x/z. Route progress can lag behind
  // an airborne/off-line car and must never select a different surface height.
  const location=locateRoad({x:p.x,z:p.z},track);
  for(const b of track.barriers){const r=barrierBox(b);if(p.x<r.minX||p.x>r.maxX||p.z<r.minZ||p.z>r.maxZ)continue;if(insideBarrier(p,b))return{height:b.baseHeight??0,roadDistance:location.distance,branchId:location.branchId};}
  // Finish the crown blend before adjacent roads' nearest-point regions meet.
  const t=clamp((location.distance-track.roadWidth/2-.15)/1.5,0,1),blend=t*t*(3-2*t);
  return{height:lerp(location.height,sampleTerrain(p,track),blend),roadDistance:location.distance,branchId:location.branchId};
}

export function roadSupportWidth(track: TrackDefinition, progress: number, ownSection?: RoadSection) {
  const section = ownSection ?? sectionAt(track, progress); if (!section) return track.roadWidth;
  const profile = section.supportWidths; if (!profile?.length) return section.supportWidth;
  const p = clamp((ownSection ? progress : modulo(progress, track.length)) - section.from, 0, section.to - section.from);
  for (let i = 1; i < profile.length; i++) if (p <= profile[i][0]) return lerp(profile[i - 1][1], profile[i][1], clamp((p - profile[i - 1][0]) / (profile[i][0] - profile[i - 1][0] || 1), 0, 1));
  return profile.at(-1)![1];
}

/** A point outside a footprint's bounding box is never inside it (identical to the polygon test alone). */
const barrierBoxes=new WeakMap<TrackBarrier,{minX:number;maxX:number;minZ:number;maxZ:number}>();
function barrierBox(b:TrackBarrier){
 let r=barrierBoxes.get(b);if(r)return r;
 const xs=b.footprint.map(p=>p.x),zs=b.footprint.map(p=>p.z);r={minX:Math.min(...xs),maxX:Math.max(...xs),minZ:Math.min(...zs),maxZ:Math.max(...zs)};barrierBoxes.set(b,r);return r;
}
/** Ordered association, including both visits to an x/z crossing. Never selects by height alone. */
export function locateRoad(p: Point, track: TrackDefinition, previous?: number, window = 12) {
  const hint = previous ?? p.courseProgress;
  let best: {distance:number;progress:number;score:number;point:Point;branchId?:string} = { distance: Infinity, progress: 0, score: Infinity, point: track.centerline[0] };
  let pruneScore = Infinity;
  const canBeat = (bounds: Bounds) => {
    // Horizontal distance alone can rule out a box because the progress penalty is nonnegative.
    const limit = pruneScore + 1e-9;
    return !(bounds.minX - p.x > limit || p.x - bounds.maxX > limit ||
      bounds.minZ - p.z > limit || p.z - bounds.maxZ > limit);
  };
  const consider = (segment: Segment) => {
    if (!canBeat(segment)) return;
    const { a, b, from, to, branchId } = segment;
    if(hint!==undefined){const middle=(from+to)/2,near=middle+Math.round((hint-middle)/track.length)*track.length;if(Math.abs(near-hint)>window+track.roadWidth*2+(to-from)/2)return;}
    const dx=b.x-a.x,dz=b.z-a.z,t=clamp(((p.x-a.x)*dx+(p.z-a.z)*dz)/(dx*dx+dz*dz||1),0,1);
    const point={x:lerp(a.x,b.x,t),z:lerp(a.z,b.z,t)}, gap=distance(p,point);
    let progress=lerp(from,to,t); if(hint!==undefined) progress+=Math.round((hint-progress)/track.length)*track.length;
    const delta=hint===undefined?0:Math.abs(progress-hint);
    const score=gap+Math.max(0,delta-window)*2;
    if (score < best.score) {
      best = { distance: gap, progress, score, point, branchId };
      pruneScore = Math.min(pruneScore, score);
    }
  };
  const cached=segments(track);
  if(hint===undefined){for(const i of nearbySegments(p,cached.grid))consider(cached.all[i]);}
  else {
    const near = modulo(hint, track.length), span = window + track.roadWidth * 2;
    const middle = cached.bins.get(Math.floor(near / 16));
    if (middle && span >= 0) {
      // An eligible segment in the central bin gives an upper bound before scanning.
      // Reset the winner so equal scores still follow the original scan order.
      const initial = best;
      consider(middle.segments[Math.floor(middle.segments.length / 2)]);
      best = initial;
    }
    for (const shift of [-track.length, 0, track.length]) {
      const first = Math.floor((near - span + shift) / 16), last = Math.floor((near + span + shift) / 16);
      for (let i = first; i <= last; i++) {
        const bin = cached.bins.get(i);
        if (bin && canBeat(bin)) for (const segment of bin.segments) consider(segment);
      }
    }
  }
  const section=sectionAt(track,best.progress);
  const branch=track.hopShortcuts?.find(h=>h.id===best.branchId);
  return {...best,section,height:(track.decks?deckPlanningHeight(p,track):undefined)??(branch?track.terrain?.branchHeights?.[branch.id]:undefined)??roadHeight(track,best.progress),supportWidth:branch?branch.width+2:section?roadSupportWidth(track,best.progress):0};
}
export function roadPoint(p: Point, track: TrackDefinition, previous?: number): Point {
  if(!track.sections&&!track.terrain)return p;
  const location=locateRoad(p,track,previous);
  return {...p,y:track.terrain?terrainElevation(p,track):location.height,sectionId:track.decks?deckAt(p,track)?.id??location.section?.id:location.section?.id,courseProgress:location.progress};
}
export function annotateRoad<T extends Point>(points: T[], track: TrackDefinition): T[] {
  if(!track.sections&&!track.terrain)return points;
  let progress=points[0]?.courseProgress ?? 0;
  return points.map((p,i)=>{const r=locateRoad(p,track,progress,i?Math.max(12,distance(p,points[i-1])*1.75+2):12);progress=r.progress;return {...p,y:track.terrain?terrainElevation(p,track):r.height,sectionId:r.section?.id,courseProgress:progress};});
}
export function roadSupported(p: Point, track: TrackDefinition) {
  const r=locateRoad(p,track);
  return !!r.section && !r.section.flight && r.distance <= r.supportWidth/2 + 1e-6;
}
/** Highest physical trail beneath the car; excludes the invisible flight planning surface. */
export function supportBelow(p:Point,elevation:number,track:TrackDefinition){
 if(track.decks){const d=deckAt(p,track,elevation);if(!d)return undefined;const h=deckPlanningHeight(p,track)??deckElevation(p,d);return h<=elevation+.05?h:deckElevation(p,d);}
 if(track.terrain){const h=terrainElevation(p,track);return h<=elevation+.05?h:undefined;}
 let height:number|undefined;
 for(let i=1;i<track.centerline.length;i++){
  const a=track.centerline[i-1],b=track.centerline[i],dx=b.x-a.x,dz=b.z-a.z,raw=((p.x-a.x)*dx+(p.z-a.z)*dz)/(dx*dx+dz*dz||1);if(raw<0||raw>1)continue;
  const t=clamp(raw,0,1),progress=lerp(track.distances[i-1],track.distances[i],t),s=sectionAt(track,progress);
  if(!s||s.flight||Math.hypot(p.x-lerp(a.x,b.x,t),p.z-lerp(a.z,b.z,t))>roadSupportWidth(track,progress)/2)continue;
  const y=roadHeight(track,progress);if(y<=elevation+.05&&(height===undefined||y>height))height=y;
 }
 if(roadSupported(p,track)){const y=locateRoad(p,track).height;if(y<=elevation+.05&&(height===undefined||y>height))height=y;}
 return height;
}

/** Inverse projection onto the next connected road/flight guide, including the lower visit. */
export function drawingRay(ray:{origin:{x:number;y:number;z:number};direction:{x:number;y:number;z:number}},track:TrackDefinition,previous?:Point):Point|null{
 if(track.terrain){
   if(ray.direction.y>=-1e-8)return null;
   let bounds=terrainBounds.get(track);
   if(!bounds){let min=0,max=0;for(const h of track.terrain.heights){min=Math.min(min,h);max=Math.max(max,h);}bounds={min,max};terrainBounds.set(track,bounds);}
   const at=(t:number)=>({x:ray.origin.x+ray.direction.x*t,z:ray.origin.z+ray.direction.z*t});
   const diff=(t:number)=>ray.origin.y+ray.direction.y*t-terrainElevation(at(t),track);
   // Bracket the first visible surface, then bisect. Fixed-point projection can
   // oscillate or switch slopes when the hill is as steep as the camera ray.
   const from=Math.max(0,(bounds.max+5-ray.origin.y)/ray.direction.y),to=(bounds.min-5-ray.origin.y)/ray.direction.y;
   const step=2/Math.hypot(ray.direction.x,ray.direction.y,ray.direction.z);let above=from;
   for(let t=from;t<=to+step;t+=step){
     const sample=Math.min(t,to),p=at(sample),raw=ray.origin.y+ray.direction.y*sample-sampleTerrain(p,track);
     if(raw>6){above=sample;continue;}
     if(diff(sample)>0){above=sample;continue;}
     let lo=above,hi=sample;
     for(let i=0;i<18;i++){const mid=(lo+hi)/2;if(diff(mid)>0)lo=mid;else hi=mid;}
     const hit=at((lo+hi)/2),point=roadPoint(hit,track,previous?.courseProgress);
     return{...point,y:terrainElevation(hit,track)};
   }
   return null;
 }
 const hint=previous?.courseProgress??0;let best:{score:number;point:Point}|undefined;
 const candidate=(a:Point,b:Point,from:number,to:number)=>{
  let middle=(from+to)/2;middle+=Math.round((hint-middle)/track.length)*track.length;if(Math.abs(middle-hint)>64)return;
  const dx=b.x-a.x,dz=b.z-a.z,len=Math.hypot(dx,dz)||1,ha=track.decks?deckPlanningHeight(a,track)??roadHeight(track,from):roadHeight(track,from),hb=track.decks?deckPlanningHeight(b,track)??roadHeight(track,to):roadHeight(track,to),grade=(hb-ha)/len;
  const nx=-grade*dx/len,nz=-grade*dz/len,den=nx*ray.direction.x+ray.direction.y+nz*ray.direction.z;if(Math.abs(den)<1e-8)return;
  const hit=(nx*(a.x-ray.origin.x)+ha-ray.origin.y+nz*(a.z-ray.origin.z))/den;if(hit<0)return;
  const p={x:ray.origin.x+ray.direction.x*hit,z:ray.origin.z+ray.direction.z*hit};
  const t=clamp(((p.x-a.x)*dx+(p.z-a.z)*dz)/(len*len),0,1),gap=Math.hypot(p.x-lerp(a.x,b.x,t),p.z-lerp(a.z,b.z,t));
  let progress=lerp(from,to,t);progress+=Math.round((hint-progress)/track.length)*track.length;
  const budget=previous?distance(p,previous)*1.75+2:16,score=gap+Math.max(0,Math.abs(progress-hint)-budget)*.8;
  if(!best||score<best.score)best={score,point:{...p,y:track.decks?deckPlanningHeight(p,track)??lerp(ha,hb,t):roadHeight(track,progress),courseProgress:progress,sectionId:track.decks?deckAt(p,track)?.id??'fleet-road':sectionAt(track,progress)!.id}};
 };
 for(let i=1;i<track.centerline.length;i++)candidate(track.centerline[i-1],track.centerline[i],track.distances[i-1],track.distances[i]);
 for(const h of track.hopShortcuts??[]){const ds=cumulative(h.branch),n=ds.at(-1)!;for(let i=1;i<h.branch.length;i++)candidate(h.branch[i-1],h.branch[i],lerp(h.entryProgress,h.exitProgress,ds[i-1]/n),lerp(h.entryProgress,h.exitProgress,ds[i]/n));}
 return best?.point??null;
}
