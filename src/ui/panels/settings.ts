// Pure panel markup. Callers pass already-resolved display data; nothing here touches the DOM or game state.
import { escapeHtml } from '../../presentation/race-settings';
import { graphicsChoices, lowerLevel as graphicsLevelBelow, type GraphicsChoice, type RendererChoice } from '../../presentation/graphics';
import { graphicsTiers, type GraphicsLevel } from '../../presentation/themes';
import { chevronIcon, closeIcon, deviceIcon, soundIcon, switchMark } from './common';
import { MAX_RACING_SAMPLES, SLOW_FRAME_MS, type RaceFrameSample, type TierChange } from '../../presentation/race-sampler';

export interface RenderStats { scale: number; frameP50Ms: number | null; frameP95Ms: number | null; stepDowns: number }
/** The last race's rendering on this device (B28b), kept across leaving a room or changing circuit. */
export interface RaceGraphics extends RaceFrameSample { online: boolean; circuitName: string; cars: number; choice: GraphicsChoice; renderer: RendererChoice; /** When it was recorded (ISO time). */ at?: string }
export interface GraphicsView { choice: GraphicsChoice; level: GraphicsLevel; renderer: RendererChoice; activeRenderer: RendererChoice; stats?: RenderStats; races?: { online?: RaceGraphics; local?: RaceGraphics } }
export interface SettingsView { soundOn: boolean; graphics: GraphicsView; buildId: string }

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
const changesText = (changes: readonly TierChange[]) => [...new Set(changes.map(c => c.phase))].map(p => `while ${p}`).join(', ');
/**
 * One note per kind of race for comparing online and local play on a device (B28b): what was drawn and at what size,
 * foreground race frame times (every frame, however slow), what was left out of them, and Auto's tier history.
 */
export function raceGraphicsNote(race?: RaceGraphics) {
  // Saved readings from an older build (another shape) are not shown.
  if (!race || !Array.isArray(race.changesDuring) || !Array.isArray(race.changesBefore) || !(race.level in graphicsTiers)) return '';
  const what = `${escapeHtml(race.circuitName)}, ${race.cars} car${race.cars === 1 ? '' : 's'} · ${race.renderer === 'webgpu' ? 'WebGPU' : 'WebGL 2'} · ${race.renderWidth}×${race.renderHeight} px for ${race.cssWidth}×${race.cssHeight} CSS px at ${race.devicePixelRatio.toFixed(2).replace(/\.?0+$/, '')}× density (scale ${race.scale.toFixed(2)})`;
  const frames = race.frameP50Ms === null || race.frameP95Ms === null ? 'No race frames were drawn in the foreground.'
    : `Race frames ${Math.round(race.frameP50Ms)}/${Math.round(race.frameP95Ms)} ms (typical/slow, every foreground frame) over ${race.frames}${race.truncated ? ` (first ${MAX_RACING_SAMPLES} kept)` : ''}${race.slowFrames ? `, ${Math.round(race.slowFrames / race.frames * 100)}% over ${SLOW_FRAME_MS} ms` : ''}.`;
  const left = [race.hiddenIntervals && `${race.hiddenIntervals} across the app being in the background`, race.loadingIntervals && `${race.loadingIntervals} while loading`,
    race.coveredFrames && `${race.coveredFrames} covered by a panel`, race.otherFrames && `${race.otherFrames} paused or after the finish`].filter(Boolean);
  const flags = [race.lateStart && 'joined after the start', race.resized && 'the window size changed during the race'].filter(Boolean);
  const notCounted = left.length || flags.length ? ` Not counted: ${[...left, ...flags].join('; ')}.` : '';
  let tier: string;
  if (race.choice === 'auto') {
    const start = race.sessionStartLevel ?? race.levelAtStart;
    tier = `Auto ${tierName(start)} when the game opened`;
    tier += race.levelAtStart !== start ? `, ${tierName(race.levelAtStart)} at the start (lowered ${changesText(race.changesBefore) || 'earlier'})` : ', unchanged at the start';
    tier += race.changesDuring.length ? `, ${tierName(race.level)} at the finish (lowered ${changesText(race.changesDuring)})` : '';
    tier += race.stepDownPending ? `; lowers to ${tierName(graphicsLevelBelow(race.level))} after this race` : '';
  } else tier = `${tierName(race.level)} (fixed)`;
  return `<p class="setting-note race-graphics" data-race="${race.online ? 'online' : 'local'}"><strong>Last ${race.online ? 'online' : 'local'} race</strong> · ${what}. ${frames}${notCounted} Quality: ${tier}.</p>`;
}
export function settingsPanel({ soundOn, graphics: { choice, level, renderer, activeRenderer, stats, races }, buildId }: SettingsView) {
  return `<div class="settings-body">
    <div class="settings-head"><h2 id="settings-title">Settings</h2><button class="icon-button" data-action="close-settings" aria-label="Close settings">${closeIcon}</button></div>
    <div class="settings-grid">
      <div class="settings-column">
        <section class="setting-group" aria-labelledby="settings-audio"><h3 id="settings-audio" class="setting-label">Audio</h3>${soundToggle(soundOn, true)}<p class="setting-note">Engine, effects and menu music.</p></section>
        <section class="setting-group" aria-labelledby="settings-device"><h3 id="settings-device" class="setting-label">Device</h3><button class="setting-row" data-action="diagnostics">${deviceIcon}<span class="setting-name">Touch test</span>${chevronIcon}</button><p class="setting-note">Check that four players can press at once.</p><button class="setting-row" data-action="duel-tips"><span class="setting-name">Online race tips</span>${chevronIcon}</button><p class="setting-note" id="duel-tips-note">Show the Private Duel tips again on your next room.</p></section>
      </div>
      <div class="settings-column">
        <section class="setting-group" aria-labelledby="settings-graphics"><h3 id="settings-graphics" class="setting-label">Graphics</h3>
          <div class="segmented graphics-options" role="group" aria-label="Graphics quality">${graphicsChoices.map(option => `<button data-action="graphics" data-graphics="${option}" aria-pressed="${choice === option}">${graphicsName(option)}</button>`).join('')}</div>
          <p class="setting-note">${choice === 'auto' ? `Auto · ${graphicsTiers[level].label} on this device. Steps down if the frame rate drops.` : 'Fixed for this device.'}</p>${renderStatsNote(stats)}${raceGraphicsNote(races?.online)}${raceGraphicsNote(races?.local)}</section>
        <section class="setting-group" aria-labelledby="settings-renderer"><h3 id="settings-renderer" class="setting-label">Renderer</h3>
          <div class="segmented renderer-options" role="group" aria-label="Renderer">${(['webgl2', 'webgpu'] as const).map(option => `<button data-action="renderer" data-renderer="${option}" aria-pressed="${renderer === option}">${option === 'webgl2' ? 'WebGL 2' : 'WebGPU (beta)'}</button>`).join('')}</div>
          <p class="setting-note">${rendererNote(renderer, activeRenderer)}</p></section>
      </div>
    </div>
    <p class="build-id">TEST BUILD ${escapeHtml(buildId)}</p>
  </div>`;
}
