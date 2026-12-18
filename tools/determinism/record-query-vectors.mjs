import { readFileSync, mkdirSync, writeFileSync } from 'node:fs';
import { runDeterministicTask } from './harness.ts';

const dir = new URL('../../fixtures/net/query-vectors/',import.meta.url);
const {result} = await runDeterministicTask(new URL('./query-vectors.ts',import.meta.url));
if (process.argv.includes('--write')) mkdirSync(dir,{recursive:true});
for (const track of result) {
  const file = new URL(track.id+'.json',dir);
  // Shortest round-tripping decimal, preserving the sign bit JSON.stringify drops.
  const json = JSON.stringify(track,(_,n)=>{
    if (typeof n==='number' && !Number.isFinite(n)) throw Error('Non-finite query value');
    return Object.is(n,-0) ? JSON.rawJSON('-0') : n;
  }).replaceAll(']],[[',']],\n[[')+'\n';
  if (process.argv.includes('--write')) writeFileSync(file,json);
  else if (readFileSync(file,'utf8').replaceAll('\r\n','\n')!==json) throw Error('Stale '+track.id);
  console.log(track.id,track.rows.length,track.edges.length,track.rows.filter(([,v])=>v[26]).length);
}
