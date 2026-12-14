import type { IncomingMessage, ServerResponse } from 'node:http';
import { clientAddress } from '../join-limiter';
import { CupError, type CupService } from './service';

/**
 * The Weekend Cup HTTP API on the room server (CORS open, no cookies; a device proves its seat with the
 * token it got when joining). JSON bodies up to 512 kB.
 *   POST /cup                         create (and join as its first driver)
 *   GET  /cup/:id                     the cup: drivers, runs (no lines), standings
 *   POST /cup/:id/join                join
 *   POST /cup/:id/start               lock a counted run's line (the countdown starts)
 *   POST /cup/:id/finish              send that run's presses; the server's time is recorded
 *   POST /cup/:id/draft               save a drawing that does not count yet
 *   POST /cup/:id/draft/clear         drop that drawing
 *   GET  /cup/:id/draft?circuit&token the saved drawing, for its owner
 *   GET  /cup/:id/watch?circuit&player&token   another run, after your own on that circuit
 */
const LIMITS: Record<string, { count: number; windowMs: number }> = {
  create: { count: 6, windowMs: 3600_000 }, join: { count: 30, windowMs: 3600_000 },
  run: { count: 60, windowMs: 3600_000 }, read: { count: 240, windowMs: 60_000 },
};
export class CupRateLimiter {
  private hits = new Map<string, number[]>();
  allow(ip: string, action: keyof typeof LIMITS, now = Date.now()) {
    const limit = LIMITS[action], key = action + '|' + ip;
    const list = (this.hits.get(key) ?? []).filter(t => now - t < limit.windowMs);
    if (list.length >= limit.count) { this.hits.set(key, list); return false; }
    list.push(now); this.hits.set(key, list);
    if (this.hits.size > 20_000) this.hits.clear();
    return true;
  }
}

function send(res: ServerResponse, status: number, body: unknown) {
  res.writeHead(status, { 'Content-Type': 'application/json', 'Cache-Control': 'no-store', 'Access-Control-Allow-Origin': '*' });
  res.end(JSON.stringify(body));
}
async function readJson(req: IncomingMessage): Promise<Record<string, unknown>> {
  let size = 0; const chunks: Buffer[] = [];
  for await (const chunk of req) { size += (chunk as Buffer).length; if (size > 512 * 1024) throw new CupError('run-invalid', 413); chunks.push(chunk as Buffer); }
  try { const value = JSON.parse(Buffer.concat(chunks).toString('utf8') || '{}'); return value && typeof value === 'object' ? value : {}; }
  catch { throw new CupError('run-invalid'); }
}

/** Handles /cup requests; returns false for any other path. */
export function cupHandler(service: CupService | undefined, limiter = new CupRateLimiter()) {
  return async (req: IncomingMessage, res: ServerResponse): Promise<boolean> => {
    const url = new URL(req.url ?? '/', 'http://local');
    if (url.pathname !== '/cup' && !url.pathname.startsWith('/cup/')) return false;
    if (req.method === 'OPTIONS') {
      res.writeHead(204, { 'Access-Control-Allow-Origin': '*', 'Access-Control-Allow-Methods': 'GET, POST, OPTIONS', 'Access-Control-Allow-Headers': 'Content-Type', 'Access-Control-Max-Age': '600' });
      res.end(); return true;
    }
    try {
      if (!service) throw new CupError('storage-unavailable', 503);
      const [, , id, action, extra] = url.pathname.split('/'), ip = clientAddress(req);
      const kind = req.method === 'GET' ? 'read' : !id ? 'create' : action === 'join' ? 'join' : 'run';
      if (!limiter.allow(ip, kind)) throw new CupError('too-many-requests', 429);
      if (req.method === 'POST' && !id) return send(res, 201, await service.create(await readJson(req))), true;
      if (req.method === 'GET' && id && !action) return send(res, 200, await service.view(id, url.searchParams.get('token') ?? undefined)), true;
      if (req.method === 'GET' && id && action === 'watch') return send(res, 200, await service.watch(id, Object.fromEntries(url.searchParams))), true;
      if (req.method === 'POST' && id && action === 'join') return send(res, 201, await service.join(id, (await readJson(req)).driver as object ?? {})), true;
      if (req.method === 'POST' && id && action === 'draft' && extra === 'clear') return send(res, 200, await service.clearDraft(id, await readJson(req))), true;
      if (req.method === 'POST' && id && action === 'draft' && !extra) return send(res, 200, await service.saveDraft(id, await readJson(req))), true;
      if (req.method === 'GET' && id && action === 'draft') return send(res, 200, await service.draft(id, Object.fromEntries(url.searchParams))), true;
      if (req.method === 'POST' && id && action === 'start') return send(res, 201, await service.start(id, await readJson(req))), true;
      if (req.method === 'POST' && id && action === 'finish') return send(res, 200, await service.finish(id, await readJson(req))), true;
      send(res, 404, { error: 'cup-not-found' });
    } catch (error) {
      if (error instanceof CupError) send(res, error.status, { error: error.reason });
      else { console.error(JSON.stringify({ type: 'cup-error', message: (error as Error)?.message })); send(res, 503, { error: 'storage-unavailable' }); }
    }
    return true;
  };
}
