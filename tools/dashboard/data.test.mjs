import { test } from 'node:test';
import assert from 'node:assert/strict';
import { extractQueue, section, refreshGithub, readLocal } from './data.mjs';
test('extracts and orders numeric queue rows and preserves gates', () => {
 const text = '## Next queue\n| Order | ID | Work | Role | Preferred agent | Exit gate |\n| --- | --- | --- | --- | --- | --- |\n| 2 | B | Work B | Netcode | Agent B | Gate B |\n| 1 | A | Work A | Developer | Agent A | Gate A |\n## Later\n| 0 | Z | wrong | x | x | x |';
 assert.deepEqual(extractQueue(text).map(x=>[x.id,x.gate]), [['A','Gate A'],['B','Gate B']]); assert.equal(section(text,'Missing'),null);
});
test('read errors are exposed and missing queue is not invented', async()=> { const result=await readLocal(async()=>{throw new Error('unreadable')}); assert.equal(result.queue.length,0); assert.match(result.files['AI_HANDOFF.md'].error,/unreadable/); });
test('successful refresh filters PRs from issues and caches both lists', async()=> { let cache; const response=await refreshGithub({readCache:async()=>{throw Error('missing')},writeCache:async d=>{cache=d},fetcher:async url=>({ok:true,json:async()=>url.includes('/pulls?')?[{number:2,title:'PR',html_url:'https://github.com/x/2'}]:[{number:1,title:'Issue'},{number:2,pull_request:{}}]})}); assert.equal(response.stale,false); assert.equal(cache.issues.length,1); assert.equal(cache.pulls.length,1); assert.ok(cache.fetchedAt); });
test('failed refresh keeps last success and timestamp', async()=> {const old={issues:[{number:3}],pulls:[],fetchedAt:'2026-01-01'};const result=await refreshGithub({readCache:async()=>JSON.stringify(old),writeCache:async()=>{throw Error('must not write')},fetcher:async()=>{throw Error('offline')}}); assert.equal(result.stale,true); assert.deepEqual(result.issues,old.issues); assert.equal(result.fetchedAt,old.fetchedAt); assert.match(result.error,/offline/);});
