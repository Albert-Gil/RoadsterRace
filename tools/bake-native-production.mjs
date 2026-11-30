import{registerHooks,stripTypeScriptTypes}from'node:module';import{readFileSync,mkdirSync,writeFileSync}from'node:fs';
registerHooks({resolve(s,c,next){try{return next(s,c);}catch(e){if(s.startsWith('.'))return next(s+'.ts',c);if(s.startsWith('@babylonjs/'))return next(s+'.js',c);throw e;}},load(url,c,next){if(!url.endsWith('.ts'))return next(url,c);return{format:'module',shortCircuit:true,source:stripTypeScriptTypes(readFileSync(new URL(url),'utf8'),{mode:'transform'}).replace(/import\.meta\.env/g,'({DEV:false,BASE_URL:"/"})')};}});
const {productionCrown,productionFacade,PRODUCTION_KIT}=await import('../src/presentation/production-kit.ts'),{fleetGeometry}=await import('../src/presentation/fleet.ts'),{sanDiegoFleetTrack}=await import('../src/core/tracks/san-diego-fleet.ts');
const {deriveFleetRails}=await import('../src/core/tracks/fleet-rail-geometry.ts'),{fleetRails}=await import('../src/core/tracks/fleet-rails.ts');
const derived=deriveFleetRails(sanDiegoFleetTrack.decks,[sanDiegoFleetTrack.centerline,...sanDiegoFleetTrack.hopShortcuts.map(h=>h.branch)]);
// Bake from a copy whose barriers are a fresh array: published track arrays are frozen (review 2026-11-30, finding 2).
let bakeTrack=sanDiegoFleetTrack;
if(JSON.stringify(derived)!==JSON.stringify(fleetRails)){
 if(!process.argv.includes('--write-rails'))throw Error('Deck/road edit: run pnpm bake:production --write-rails, review track compatibility, and rerun fleet tests');
 writeFileSync(new URL('../src/core/tracks/fleet-rails.ts',import.meta.url),"import type {TrackBarrier} from '../types';\n/** Baked from fleet-rail-geometry.ts. Regenerate after deck/road edits; keep visible rails aligned. */\nexport const fleetRails:TrackBarrier[]="+JSON.stringify(derived)+";\n");
 const keep=sanDiegoFleetTrack.barriers.filter(b=>!b.id.startsWith('fleet-rail'));bakeTrack={...sanDiegoFleetTrack,barriers:[...keep,...derived]};console.log('Regenerated physical fleet rails; review track version before release');
}
const root='artifacts/production-kit';mkdirSync(root,{recursive:true});const parts={...fleetGeometry(bakeTrack)};for(let variant=0;variant<3;variant++){parts['roof-'+variant]=productionCrown(0,0,12,10,7,10,'#ad614b','#c7c9a8',variant);parts['facade-'+variant]=productionFacade(0,0,12,10,7,'#c7c9a8',variant);}
const catalog={...PRODUCTION_KIT,provenance:'Original Roadster Race generators; no downloaded models',parts:{}};
for(const[name,g]of Object.entries(parts)){const v=g.toVertexData();if(g.triangleCount>120000||!g.positions.every(Number.isFinite)||!v.normals.every(Number.isFinite))throw Error('Invalid native kit part '+name);const output={positions:Array.from(v.positions),normals:Array.from(v.normals),colors:Array.from(v.colors),indices:Array.from(v.indices)};writeFileSync(`${root}/${name}.json`,JSON.stringify(output));catalog.parts[name]={triangles:g.triangleCount,vertices:g.vertexCount,file:name+'.json',materialRole:/roof|facade/.test(name)?'architecture':name};}
writeFileSync(`${root}/catalog.json`,JSON.stringify(catalog,null,2));console.log('Baked and checked',Object.keys(parts).length,'native parts into',root);
