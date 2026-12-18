import { readFile, writeFile, mkdir } from 'node:fs/promises';
import { join } from 'node:path';
import { tmpdir } from 'node:os';
import { execFile } from 'node:child_process';
import { promisify } from 'node:util';
const runFile = promisify(execFile);

export const root = new URL('../../', import.meta.url);
const cachePath = join(tmpdir(), 'roadsterrace-dashboard', 'github.json');
export const sources = ['AI_HANDOFF.md', 'docs/plans/PROGRESS.md', 'docs/plans/pending/native-unity-migration.md', 'docs/plans/pending/unity-u2-delivery.md', 'docs/OPEN_ISSUES.md', 'docs/reviews/2026-12-16-claude-game-06.md', 'docs/reviews/README.md'];
export function section(text, heading) {
  const lines = text.split(/\r?\n/); const start = lines.findIndex(line => line === `## ${heading}`);
  if (start < 0) return null;
  const end = lines.findIndex((line, i) => i > start && /^## /.test(line));
  return lines.slice(start + 1, end < 0 ? undefined : end).join('\n').trim();
}
export function table(text) {
  return text.split(/\r?\n/).filter(line => /^\|/.test(line) && !/^\|\s*[-:]+/.test(line)).map(line => line.slice(1, -1).split('|').map(cell => cell.trim()));
}
export function extractQueue(text) {
  const rows = table(section(text, 'Next queue') ?? '').filter(row => /^\d+$/.test(row[0]));
  return rows.sort((a,b) => Number(a[0])-Number(b[0])).map(([order,id,work,role,agent,gate]) => ({order:Number(order),id,work,role,agent,gate}));
}
export async function readLocal(read = p => readFile(new URL(p, root), 'utf8')) {
  const entries = await Promise.all(sources.map(async path => { try { return [path, {text: await read(path)}]; } catch(e) { return [path, {error: e.message}]; } }));
  const files = Object.fromEntries(entries); const get = p => files[p]?.text ?? '';
  const progress = get(sources[1]);
  return {files, turn: table(section(get(sources[0]), 'Turn') ?? '').slice(1)[0] ?? null,
    handoff: section(get(sources[0]), 'Entries')?.split(/\n(?=### )/).filter(Boolean).slice(0,2).join('\n') ?? null,
    queue: extractQueue(progress), roadmap: section(progress, 'Active plans') ?? null, longTerm: section(progress, 'Very long-term plans') ?? null,
    migration: get(sources[2]).split(/\n## Rules and open decisions/)[0],
    issues: table(get(sources[4])).slice(1), review: section(get(sources[5]), 'Findings'),
    progressIntro: (section(progress, 'Next queue') ?? '').split('\n\n')[0]};
}
export async function refreshGithub({fetcher = fetch, readCache = () => readFile(cachePath, 'utf8'), writeCache = async data => { await mkdir(join(tmpdir(), 'roadsterrace-dashboard'), {recursive:true}); await writeFile(cachePath, JSON.stringify(data)); }} = {}) {
  let previous = null; try { previous = JSON.parse(await readCache()); } catch {}
  try {
    const headers = {'Accept':'application/vnd.github+json', 'User-Agent':'RoadsterRace-local-dashboard'};
    const all = await Promise.all(['issues','pulls'].map(async type => {
      const items = [];
      for (let page=1; page<=10; page++) {
        const endpoint = `repos/Albert-Gil/RoadsterRace/${type}?state=open&per_page=100&page=${page}`;
        let batch;
        try {
          const response = await fetcher(`https://api.github.com/${endpoint}`, {headers, signal:AbortSignal.timeout(10000)});
          if (!response.ok) throw new Error(`GitHub ${type}: HTTP ${response.status}`);
          batch = await response.json();
        } catch (error) {
          if (fetcher !== fetch) throw error;
          try { const result = await runFile('gh', ['api', endpoint], {timeout: 10000, maxBuffer: 8 * 1024 * 1024}); batch = JSON.parse(result.stdout); }
          catch (fallback) { throw new Error(`GitHub ${type} unavailable (HTTP: ${error.message}; gh: ${fallback.message})`); }
        }
        if (!Array.isArray(batch)) throw new Error(`GitHub ${type}: invalid response`);
        items.push(...batch.filter(item => type !== 'issues' || !item.pull_request).map(({number,title,html_url,updated_at}) => ({number,title,url:html_url,updated_at})));
        if (batch.length < 100) return items;
      }
      throw new Error(`GitHub ${type}: pagination limit reached`);
    }));
    const data = {issues:all[0], pulls:all[1], fetchedAt:new Date().toISOString()};
    try { await writeCache(data); } catch (e) { return {...data, stale:false, warning:`Cache could not be saved: ${e.message}`}; }
    return {...data, stale:false};
  } catch(e) { return {issues:previous?.issues ?? [], pulls:previous?.pulls ?? [], fetchedAt:previous?.fetchedAt ?? null, stale:true, error:e.message}; }
}

