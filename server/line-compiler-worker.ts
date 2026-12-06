import { parentPort } from 'node:worker_threads';
import { compileRoute } from '../src/core/route';
import type { TrackDefinition } from '../src/core/types';
import type { LineJob, LineReply } from './line-compiler';

const port = parentPort;
if (!port) throw new Error('The line compiler requires a worker thread');

/**
 * Each circuit's track module is loaded on its first line (B33.4, 2026-12-06 replay): importing the whole circuit
 * registry built every circuit's terrain at start-up, about 5 s of worker CPU (Tahoe and Yosemite alone) — over 30 s
 * of wall time under the 0.15-CPU quota.
 */
const loaders: Record<string, () => Promise<TrackDefinition>> = {
  'coastal-launch': () => import('../src/core/track').then(m => m.coastalTrack),
  'orbital-launchyard': () => import('../src/core/tracks/orbital').then(m => m.orbitalTrack),
  'golden-gate': () => import('../src/core/tracks/golden-gate').then(m => m.goldenGateTrack),
  'santa-monica': () => import('../src/core/tracks/santa-monica').then(m => m.santaMonicaTrack),
  'canyon-south-rim': () => import('../src/core/tracks/canyon-south-rim').then(m => m.canyonSouthRimTrack),
  'la-nights': () => import('../src/core/tracks/la-nights').then(m => m.laNightsTrack),
  'snowy-tahoe': () => import('../src/core/tracks/snowy-tahoe').then(m => m.snowyTahoeTrack),
  'capitan-yosemite': () => import('../src/core/tracks/yosemite').then(m => m.yosemiteTrack),
  'san-diego-fleet': () => import('../src/core/tracks/san-diego-fleet').then(m => m.sanDiegoFleetTrack),
  lax: () => import('../src/core/tracks/lax').then(m => m.laxTrack),
};
const tracks = new Map<string, Promise<TrackDefinition | undefined>>();
const trackFor = (circuit: string) => {
  let track = tracks.get(circuit);
  if (!track) { track = loaders[circuit]?.().catch(() => undefined) ?? Promise.resolve(undefined); tracks.set(circuit, track); }
  return track;
};

port.on('message', async ({ id, circuit, samples }: LineJob) => {
  const track = await trackFor(circuit);
  const compiled = track && track.id === circuit ? compileRoute(samples, track) : undefined;
  const result = !compiled ? { ok: false, reason: 'line-unreadable' } as const
    : compiled.ok ? { ok: true, route: compiled.route } as const
      : { ok: false, reason: 'line-invalid', detail: compiled.message } as const;
  port.postMessage({ id, result } satisfies LineReply);
});
