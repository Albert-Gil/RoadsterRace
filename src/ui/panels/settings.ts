// Pure panel markup. Callers pass already-resolved display data; nothing here touches the DOM or game state.
import { escapeHtml } from '../../presentation/race-settings';
import { graphicsChoices, lowerLevel as graphicsLevelBelow, type GraphicsChoice, type RendererChoice } from '../../presentation/graphics';
import { graphicsTiers, type GraphicsLevel } from '../../presentation/themes';
import { menuHomeButton, chevronIcon, closeIcon, deviceIcon, soundIcon, switchMark } from './common';
import { MAX_RACING_SAMPLES, SLOW_FRAME_MS, type RaceFrameSample, type TierChange } from '../../presentation/race-sampler';

export interface RenderStats { scale: number; frameP50Ms: number | null; frameP95Ms: number | null; stepDowns: number }
/** The last race's rendering on this device (B28b), kept across leaving a room or changing circuit. */
/** The U0.10 benchmark fields: absent from races saved before them, and not shown here. */
type BenchmarkFields = 'frameP99Ms' | 'racingMs' | 'over20Frames' | 'over34Frames';
export interface RaceGraphics extends Omit<RaceFrameSample, BenchmarkFields>, Partial<Pick<RaceFrameSample, BenchmarkFields>> { online: boolean; circuitName: string; cars: number; choice: GraphicsChoice; renderer: RendererChoice; /** When it was recorded (ISO time). */ at?: string }
export interface GraphicsView { choice: GraphicsChoice; level: GraphicsLevel; renderer: RendererChoice; activeRenderer: RendererChoice; stats?: RenderStats; races?: { online?: RaceGraphics; local?: RaceGraphics } }
export interface SettingsView { soundOn: boolean; graphics: GraphicsView; buildId: string; /** CAM-03.7: the race camera (Follow by default). */ raceCamera?: 'follow' | 'course';
  /** U0.10 benchmark (iOS app only, temporary until U1.7): races recorded, whole racing minutes, ten-minute reading taken. */
  benchmark?: { races: number; racingMinutes: number; tenMinute: boolean } }

const graphicsName = (choice: GraphicsChoice) => choice === 'auto' ? 'Auto' : graphicsTiers[choice].label;
const rendererNote = (renderer: RendererChoice, active: RendererChoice) => renderer === 'webgpu' && active !== 'webgpu' ? 'WebGPU unavailable here · using WebGL 2' : renderer === 'webgpu' ? 'Experimental. Changing the renderer reloads the game.' : 'Changing the renderer reloads the game.';

/** The Sound toggle shared by Settings and the Pause menu. Only the Settings copy carries the #sound-button id. */
export const soundToggle = (soundOn: boolean, id = false) => `<button class="setting-row sound-toggle"${id ? ' id="sound-button"' : ''} data-action="sound" aria-pressed="${soundOn}">${soundIcon}<span class="setting-name">Sound</span>${switchMark}</button>`;

/** Settings sheet: sound, the four-player touch test, graphics quality and renderer. Opened from Home and race setup. */
/** One line for checking image quality on a device: render scale, recent frame times, Auto step-downs. */
export function renderStatsNote(stats?: RenderStats) {
  if (!stats) return '';
  const frames = stats.frameP50Ms !== null && stats.frameP95Ms !== null ? ` · frames ${Math.round(stats.frameP50Ms)}/${Math.round(stats.frameP95Ms)} ms (typical/slow)` : '';
  return `<p class="setting-note render-stats">Rendering at ${stats.scale.toFixed(2)}× screen pixels${frames}${stats.stepDowns ? ` · lowered ${stats.stepDowns}× this session` : ''}.</p>`;
}
const tierName = (level: GraphicsLevel) => graphicsTiers[level].label;
// Phase names are escaped as well as validated (review finding 5): a stored reading never adds markup to Settings.
const changesText = (changes: readonly TierChange[]) => [...new Set(changes.map(c => c.phase))].map(p => `while ${escapeHtml(p)}`).join(', ');
/** Layout phase names as the scene records them (`welcome`, `drawing`, `racing`, `tour-intro`…). */
const PHASE_NAME = /^[a-z][a-z-]{0,23}$/;
const isTier = (v: unknown): v is GraphicsLevel => typeof v === 'string' && Object.prototype.hasOwnProperty.call(graphicsTiers, v);
const isCount = (v: unknown): v is number => typeof v === 'number' && Number.isFinite(v) && v >= 0;
const isMs = (v: unknown) => v === null || isCount(v);
const isChanges = (v: unknown): v is TierChange[] => Array.isArray(v) && v.every(c => !!c && typeof c === 'object' && isTier((c as TierChange).from) && isTier((c as TierChange).to) && typeof (c as TierChange).phase === 'string' && PHASE_NAME.test((c as TierChange).phase));
/**
 * A saved race reading, checked field by field before use (review finding 4): anything incomplete, from an older build
 * or edited by hand returns undefined, so Settings and startup never read a missing field.
 */
export function readRaceGraphics(value: unknown, online: boolean): RaceGraphics | undefined {
  if (!value || typeof value !== 'object') return undefined;
  const r = value as Record<string, unknown>;
  const counts = ['frames', 'totalFrames', 'slowFrames', 'countdownFrames', 'otherFrames', 'hiddenIntervals', 'loadingIntervals', 'coveredFrames', 'coveredMs', 'cars', 'scale', 'renderWidth', 'renderHeight', 'cssWidth', 'cssHeight', 'devicePixelRatio'];
  const flags = ['truncated', 'lateStart', 'lateVisible', 'resized', 'stepDownPending'];
  if (r.online !== online || !counts.every(k => isCount(r[k])) || !flags.every(k => typeof r[k] === 'boolean') || !isMs(r.frameP50Ms) || !isMs(r.frameP95Ms)) return undefined;
  if ((r.frameP50Ms === null) !== (r.frameP95Ms === null) || (r.frames as number) > (r.totalFrames as number) || (r.slowFrames as number) > (r.totalFrames as number)) return undefined;
  if (!isTier(r.levelAtStart) || !isTier(r.level) || !(r.sessionStartLevel === null || isTier(r.sessionStartLevel)) || !isChanges(r.changesBefore) || !isChanges(r.changesDuring)) return undefined;
  if (typeof r.circuitName !== 'string' || !(r.choice === 'auto' || isTier(r.choice)) || !(r.renderer === 'webgl2' || r.renderer === 'webgpu')) return undefined;
  if (r.at !== undefined && (typeof r.at !== 'string' || Number.isNaN(Date.parse(r.at)))) return undefined;
  return r as unknown as RaceGraphics;
}
const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
/** "29 Nov 14:05" in the device's local time. */
export function captureTime(iso: string) {
  const d = new Date(iso);
  return `${d.getDate()} ${MONTHS[d.getMonth()]} ${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`;
}
const seconds = (ms: number) => ms >= 10000 ? `${Math.round(ms / 1000)} s` : `${(ms / 1000).toFixed(1)} s`;
/**
 * One note per kind of race for comparing online and local play on a device (B28b): when it was recorded, what was
 * drawn and at what size, foreground race frame times (every frame, however slow), what was left out of them, and
 * Auto's tier history.
 */
export function raceGraphicsNote(value?: RaceGraphics) {
  const race = value && readRaceGraphics(value, value.online);
  if (!race) return '';
  const when = race.at ? ` (recorded ${captureTime(race.at)})` : '';
  const what = `${escapeHtml(race.circuitName)}, ${race.cars} car${race.cars === 1 ? '' : 's'} · ${race.renderer === 'webgpu' ? 'WebGPU' : 'WebGL 2'} · ${race.renderWidth}×${race.renderHeight} px for ${race.cssWidth}×${race.cssHeight} CSS px at ${race.devicePixelRatio.toFixed(2).replace(/\.?0+$/, '')}× density (scale ${race.scale.toFixed(2)})`;
  const share = race.slowFrames ? `, ${Math.round(race.slowFrames / race.totalFrames * 100)}% of all ${race.totalFrames} over ${SLOW_FRAME_MS} ms` : '';
  const frames = race.frameP50Ms === null || race.frameP95Ms === null ? 'No race frames were drawn in the foreground.'
    : race.truncated ? `Race frames ${Math.round(race.frameP50Ms)}/${Math.round(race.frameP95Ms)} ms (typical/slow, first ${MAX_RACING_SAMPLES} foreground frames of ${race.totalFrames})${share}.`
    : `Race frames ${Math.round(race.frameP50Ms)}/${Math.round(race.frameP95Ms)} ms (typical/slow, every foreground frame) over ${race.frames}${race.slowFrames ? `, ${Math.round(race.slowFrames / race.totalFrames * 100)}% over ${SLOW_FRAME_MS} ms` : ''}.`;
  const left = [race.hiddenIntervals && `${race.hiddenIntervals} across the app being in the background`, race.loadingIntervals && `${race.loadingIntervals} while loading`,
    race.coveredFrames && `about ${seconds(race.coveredMs)} behind a full-screen panel`, race.otherFrames && `${race.otherFrames} paused, coaching or after the finish`].filter(Boolean);
  const flags = [race.lateStart && 'joined after the start', race.lateVisible && !race.lateStart && 'first frame shown after the start', race.resized && 'the window size changed during the race'].filter(Boolean);
  const notCounted = left.length || flags.length ? ` Not counted: ${[...left, ...flags].join('; ')}.` : '';
  let tier: string;
  if (race.choice === 'auto') {
    const start = race.sessionStartLevel ?? race.levelAtStart;
    tier = `Auto ${tierName(start)} when the game opened`;
    tier += race.levelAtStart !== start ? `, ${tierName(race.levelAtStart)} at the start (lowered ${changesText(race.changesBefore) || 'earlier'})` : ', unchanged at the start';
    tier += race.changesDuring.length ? `, ${tierName(race.level)} at the finish (lowered ${changesText(race.changesDuring)})` : '';
    tier += race.stepDownPending ? `; a step down to ${tierName(graphicsLevelBelow(race.level))} was requested and not yet applied at the finish` : '';
  } else tier = `${tierName(race.level)} (fixed)`;
  return `<p class="setting-note race-graphics" data-race="${race.online ? 'online' : 'local'}"><strong>Last ${race.online ? 'online' : 'local'} race</strong>${when} · ${what}. ${frames}${notCounted} Quality: ${tier}.</p>`;
}
/** U0.10: the temporary benchmark row, shown only in the iOS app (docs/benchmarks/2026-12-13-u0-10-procedure.md). */
export function benchmarkGroup(bench?: SettingsView['benchmark']) {
  if (!bench) return '';
  const status = `${bench.races} race${bench.races === 1 ? '' : 's'}, ${bench.racingMinutes} min racing${bench.tenMinute ? ', 10-minute reading taken' : ''}.`;
  return `<section class="setting-group" aria-labelledby="settings-benchmark"><h3 id="settings-benchmark" class="setting-label">Benchmark (U0.10)</h3><button class="setting-row" data-action="bench-export"><span class="setting-name">Export JSON</span></button><button class="setting-row" data-action="bench-clear"><span class="setting-name">Clear</span></button><p class="setting-note" id="bench-note">${status}</p></section>`;
}
export function settingsPanel({ soundOn, graphics: { choice, level, renderer, activeRenderer, stats, races }, buildId, raceCamera = 'follow', benchmark }: SettingsView) {
  return `<div class="settings-body">
    <div class="settings-head"><h2 id="settings-title">Settings</h2><div class="settings-nav"><button class="icon-button" data-action="close-settings" aria-label="Close settings">${closeIcon}</button>${menuHomeButton('settings-home')}</div></div>
    <div class="settings-grid">
      <div class="settings-column">
        <section class="setting-group" aria-labelledby="settings-audio"><h3 id="settings-audio" class="setting-label">Audio</h3>${soundToggle(soundOn, true)}<p class="setting-note">Engine, effects and menu music.</p></section>
        <section class="setting-group" aria-labelledby="settings-camera"><h3 id="settings-camera" class="setting-label">Race camera</h3>
          <div class="segmented race-camera-options" role="group" aria-label="Race camera">${([['follow', 'Follow'], ['course', 'Whole course']] as const).map(([option, name]) => `<button data-action="race-camera" data-camera="${option}" aria-pressed="${raceCamera === option}">${name}</button>`).join('')}</div>
          <p class="setting-note">${raceCamera === 'follow' ? 'Follows your car while racing; with several players on one device it keeps every car in view. Pinch, scroll or press + and − to zoom.' : 'The whole course stays in view, as when drawing.'}</p>
          <button class="setting-row" data-action="race-zoom-reset"><span class="setting-name">Reset race zoom</span></button></section>
        <section class="setting-group" aria-labelledby="settings-device"><h3 id="settings-device" class="setting-label">Device</h3><button class="setting-row" data-action="diagnostics">${deviceIcon}<span class="setting-name">Touch test</span>${chevronIcon}</button><p class="setting-note">Check that four players can press at once.</p><button class="setting-row" data-action="duel-tips"><span class="setting-name">Online race tips</span>${chevronIcon}</button><p class="setting-note" id="duel-tips-note">Show the Private Race tips again on your next room.</p></section>
      </div>
      <div class="settings-column">
        <section class="setting-group" aria-labelledby="settings-graphics"><h3 id="settings-graphics" class="setting-label">Graphics</h3>
          <div class="segmented graphics-options" role="group" aria-label="Graphics quality">${graphicsChoices.map(option => `<button data-action="graphics" data-graphics="${option}" aria-pressed="${choice === option}">${graphicsName(option)}</button>`).join('')}</div>
          <p class="setting-note">${choice === 'auto' ? `Auto · ${graphicsTiers[level].label} on this device. Steps down if the frame rate drops.` : 'Fixed for this device.'}</p>${renderStatsNote(stats)}${raceGraphicsNote(races?.online)}${raceGraphicsNote(races?.local)}</section>
        <section class="setting-group" aria-labelledby="settings-renderer"><h3 id="settings-renderer" class="setting-label">Renderer</h3>
          <div class="segmented renderer-options" role="group" aria-label="Renderer">${(['webgl2', 'webgpu'] as const).map(option => `<button data-action="renderer" data-renderer="${option}" aria-pressed="${renderer === option}">${option === 'webgl2' ? 'WebGL 2' : 'WebGPU (beta)'}</button>`).join('')}</div>
          <p class="setting-note">${rendererNote(renderer, activeRenderer)}</p></section>${benchmarkGroup(benchmark)}
      </div>
    </div>
    <p class="build-id">TEST BUILD ${escapeHtml(buildId)}</p>
  </div>`;
}
