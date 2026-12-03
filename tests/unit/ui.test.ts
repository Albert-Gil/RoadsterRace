import { describe, expect, test } from 'vitest';
import { CORNERS, keyCommand } from '../../src/input/router';
import { modeLabel, phaseLayout } from '../../src/app/phases';
import { welcomePanel } from '../../src/ui/panels/welcome';
import { planningPanel } from '../../src/ui/panels/planning';
import { raceResultsPanel, timeTrialResultsPanel } from '../../src/ui/panels/results';
import { tourIntroPanel } from '../../src/ui/panels/tournament';
import { readyPanel } from '../../src/ui/panels/race';
import { formatTime } from '../../src/ui/format';
import { appShellMarkup } from '../../src/app/shell';
import { arrivesHome, nextHero } from '../../src/app/hero';
import { handoffPanel } from '../../src/ui/panels/planning';
import { captureTime, raceGraphicsNote, readRaceGraphics, renderStatsNote, settingsPanel } from '../../src/ui/panels/settings';
import { pausedPanel } from '../../src/ui/panels/race';
import { raceSetupMarkup } from '../../src/presentation/race-setup';
import { defaultPreferences } from '../../src/presentation/race-settings';
import { UI_SCALE, uiScale } from '../../src/app/ui-scale';
import type { RaceState } from '../../src/core/types';

describe('input routing', () => {
  test('solo uses Space/H; multiplayer uses per-player thrust and hop keys', () => {
    expect(CORNERS).toEqual(['bottom left','bottom right','top right','top left']);
    expect(keyCommand('Space', 1)).toEqual({ player: 0, ability: 'thrust' });
    expect(keyCommand('KeyH', 1)).toEqual({ player: 0, ability: 'hop' });
    expect(keyCommand('KeyA', 1).player).toBe(-1);
    expect(['KeyA', 'KeyL', 'KeyQ', 'KeyP'].map(k => keyCommand(k, 4))).toEqual([0, 1, 2, 3].map(player => ({ player, ability: 'thrust' })));
    expect(['KeyZ', 'KeyK', 'KeyW', 'KeyO'].map(k => keyCommand(k, 4))).toEqual([0, 1, 2, 3].map(player => ({ player, ability: 'hop' })));
    expect(keyCommand('Space', 3).player).toBe(-1);
  });
  test('a focused pad takes Space/Enter, and a disabled focused pad consumes nothing', () => {
    expect(keyCommand('Enter', 2, { disabled: false, racer: 1, ability: 'hop' })).toEqual({ player: 1, ability: 'hop' });
    expect(keyCommand('Space', 1, { disabled: true, racer: 0, ability: 'thrust' }).player).toBe(-1);
    expect(keyCommand('KeyA', 2, { disabled: false, racer: 1, ability: 'hop' })).toEqual({ player: 0, ability: 'thrust' });
  });
});

describe('phase layout', () => {
  test('controls, HUD and panel visibility follow the phase', () => {
    const ready = phaseLayout('ready'), racing = phaseLayout('racing'), countdown = phaseLayout('countdown');
    expect(ready.padVisible('thrust')).toBe(true); expect(ready.padVisible('hop')).toBe(false); expect(ready.hudVisible).toBe(false);
    expect(countdown.padsDisabled).toBe(true); expect(countdown.panelVisible).toBe(false); expect(countdown.labelsVisible).toBe(true);
    expect(racing.pauseVisible).toBe(true); expect(racing.labelsVisible).toBe(true); expect(racing.driveAudio).toBe(true);
    expect(phaseLayout('tour-exit').sceneLayout).toBe('results'); expect(phaseLayout('paused').silence).toBe(true);
    expect(phaseLayout('welcome').startGateVisible).toBe(true); expect(phaseLayout('setup').startGateVisible).toBe(false);
  });
  test('mode labels', () => {
    expect([modeLabel('time-trial', 1), modeLabel('solo-race', 4), modeLabel('multiplayer', 3)]).toEqual(['TIME TRIAL', 'SOLO RACE', '3 PLAYER LOCAL RACE']);
  });
});

describe('panel markup', () => {
  test('welcome offers resume only for a saved tour, and explains an incompatible save', () => {
    expect(welcomePanel({ tagline: 'Your line. Your race.', savedTour: null, incompatibleTour: false })).not.toContain('resume-tour');
    const saved = welcomePanel({ tagline: 'Your line. Your race.', savedTour: { completed: 2, total: 4, leader: { name: 'Maya', points: 16 } }, incompatibleTour: false });
    expect(saved).toContain('2/4 RACES · MAYA LEADS ON 16 PTS'); expect(saved).toContain('aria-label="Resume tournament"'); expect(saved).toContain('Your line.<br><em>Your race.</em>');
    expect(welcomePanel({ tagline: 'Find your flow.', savedTour: null, incompatibleTour: true })).toContain('cannot resume');
    // Four mode bars keep their plain names; the short notes are descriptions, not part of the name.
    expect(['Solo Race', 'Multiplayer', 'Time Trial', 'Tutorial'].every(name => saved.includes(`aria-label="${name}"`))).toBe(true);
  });
  test('planning keeps shortcut requirements hidden and escapes validation messages', () => {
    const html = planningPanel({ preview: true, playerCount: 1, turn: 0, playerName: () => 'P', humans: () => 1, inTour: false, message: '<b>x</b>' });
    expect(html).not.toContain('Hop required'); expect(html).toContain('&lt;b&gt;x&lt;/b&gt;'); expect(html).toContain('aria-label="Race this line"');
    expect(planningPanel({ preview: false, playerCount: 2, turn: 1, playerName: () => 'Bea', humans: () => 2, inTour: true })).toContain('data-action="home"');
  });
  test('private drawing keeps sector guidance beside the clock and labels the line submission', () => {
    const view = { playerCount: 2, turn: 0, playerName: () => 'P', humans: () => 2, inTour: false, privateDuel: true };
    const drawing = planningPanel({ ...view, preview: false, sector: { index: 1, total: 2, continuing: true, canUndo: true } });
    expect(drawing).toContain('class="private-planning-guide"');
    expect(drawing).toContain('Touch the glowing end to continue.');
    const preview = planningPanel({ ...view, preview: true });
    expect(preview).toContain('data-action="confirm" aria-label="Send line"');
    expect(preview).toContain('<span>Send line</span>');
  });
  test('race results mark shared places and time trial reports the fastest lap', () => {
    const standings = [{ player: 1, rank: 1, progress: 0, finished: true, finishTime: 40.001 }, { player: 0, rank: 1, progress: 0, finished: true, finishTime: 40.004 }, { player: 2, rank: 3, progress: 0, finished: true, finishTime: 41 }];
    const html = raceResultsPanel({ standings, lapTimes: [[20, 20.004], [20, 20.001], [20.5, 20.5]], playerName: i => `D${i}`, cpuTag: () => '', trackName: 'Launchsite', lapCount: 2 });
    expect(html).toContain('LAUNCHSITE · 2 LAPS');
    expect(html).toContain('A shared victory.'); expect((html.match(/<td>1=<\/td>/g) ?? []).length).toBe(2); expect(html).toContain(formatTime(41));
    expect(['retry', 'redraw-all', 'home'].map(action => html.includes(`data-action="${action}"`))).toEqual([true, true, true]);
    expect(html).not.toContain('data-action="configure-race"');
    const state = { lapTimes: [21.5, 20.25], finishTime: 41.75, thrustCount: 1 } as RaceState;
    const tt = timeTrialResultsPanel({ state, lapCount: 2, driver: 'Ann', trackName: 'Newport Island', personalBest: 20.25, newRecord: true });
    expect(['retry', 'redraw', 'home'].map(action => tt.includes(`data-action="${action}"`))).toEqual([true, true, true]);
    expect(tt).toContain('Personal best lap.'); expect(tt).toContain(`<div class="finish-time">${formatTime(20.25)}</div>`); expect(tt).toContain('1 thrust burst');
    expect(timeTrialResultsPanel({ state, lapCount: 2, driver: 'Ann', trackName: 'Newport Island', personalBest: 19 })).toContain('Time trial complete.');
    expect(timeTrialResultsPanel({ state, lapCount: 2, driver: 'Ann', trackName: 'Newport Island', personalBest: 20.25 })).toContain('Time trial complete.');
    expect(html).toContain('Shared 1st'); expect(html).toContain('+1.00 s'); expect(html).toContain('<summary>Lap splits</summary>');
  });
  test('tournament intro lists rounds with progress, ready check counts drivers', () => {
    const intro = tourIntroPanel({ roundIndex: 1, roundNames: ['A', 'B', 'C'], trackName: 'B', tagline: 'Go.', playerCount: 2, lapCount: 1, saveFailed: true });
    expect(intro).toContain('ROUND 2 / 3'); expect(intro).toContain('class="done"><b>01</b><span>A</span>'); expect(intro).toContain('class="current" aria-current="step"><b>02</b><span>B</span>'); expect(intro).toContain('could not be saved');
    const ready = readyPanel({ playerCount: 3, lapCount: 2, readyPlayers: [true, false, true], ghostSeconds: 3, playerName: i => `P${i}` });
    expect(ready).toContain('2 / 3 ready'); expect((ready.match(/data-ready="true"/g) ?? []).length).toBe(2);
  });
});

describe('navigation and sizing', () => {
  test('Home is in the planning rail (Exit stands in for it in tours and the tutorial) and on the ready screen', () => {
    const view = { playerCount: 1, turn: 0, playerName: () => 'P', humans: () => 1, inTour: false };
    expect(planningPanel({ ...view, preview: false })).toContain('data-action="home"');
    expect(planningPanel({ ...view, preview: true })).toContain('data-action="home"');
    expect((planningPanel({ ...view, inTour: true, preview: false }).match(/data-action="home"/g) ?? []).length).toBe(1);
    expect(readyPanel({ playerCount: 2, lapCount: 1, readyPlayers: [false, false], ghostSeconds: 3, playerName: i => `P${i}` })).toContain('data-action="home"');
    expect(appShellMarkup()).toContain('class="quiet-button home-link" data-action="home"');
    // Setup and handoff rely on the header's Home: they carry no second one.
    expect(handoffPanel({ confirmedCount: 1, playerCount: 2, turn: 1, playerName: () => 'Bea' })).not.toContain('data-action="home"');
    expect(raceSetupMarkup(defaultPreferences(), 1, undefined, { mode: 'solo-race', difficulty: 'normal', seed: 1 })).not.toContain('data-action="home"');
    expect((pausedPanel({ soundOn: true, status: '' }).match(/data-action="home"/g) ?? []).length).toBe(1);
  });
  test('Settings holds sound, touch test, graphics and renderer; setup no longer does', () => {
    const html = settingsPanel({ soundOn: false, graphics: { choice: 'auto', level: 'medium', renderer: 'webgpu', activeRenderer: 'webgl2' }, buildId: 'abc<1>' });
    expect(html).toContain('id="sound-button" data-action="sound" aria-pressed="false"'); expect(html).toContain('data-action="diagnostics"');
    expect(html).toContain('aria-label="Graphics quality"'); expect(html).toContain('aria-label="Renderer"');
    expect(html).toContain('WebGPU unavailable here · using WebGL 2'); expect(html).toContain('TEST BUILD abc&lt;1&gt;');
    expect(html).not.toContain('render-stats');
    // Image-quality readout (plan B28): render scale, typical/slow frame times and Auto step-downs.
    expect(renderStatsNote({ scale: 1.5, frameP50Ms: 16.4, frameP95Ms: 24.6, stepDowns: 2 })).toContain('Rendering at 1.50× screen pixels · frames 16/25 ms (typical/slow) · lowered 2× this session');
    expect(renderStatsNote({ scale: 1, frameP50Ms: null, frameP95Ms: null, stepDowns: 0 })).toContain('Rendering at 1.00× screen pixels.');
    // Race-scoped snapshot (plan B28b): the last online and local race, kept after leaving the room.
    const at = new Date(2026, 10, 29, 14, 5).toISOString();
    const race = { frames: 2400, totalFrames: 2400, truncated: false, frameP50Ms: 16.6, frameP95Ms: 48.4, slowFrames: 120, countdownFrames: 180, otherFrames: 0, hiddenIntervals: 1, loadingIntervals: 2,
      coveredFrames: 30, coveredMs: 7000, lateStart: false, lateVisible: true, resized: false, sessionStartLevel: 'medium' as const, levelAtStart: 'low' as const, level: 'low' as const,
      changesBefore: [{ from: 'medium' as const, to: 'low' as const, phase: 'drawing' }], changesDuring: [], stepDownPending: false, scale: 1, renderWidth: 390, renderHeight: 180,
      cssWidth: 390, cssHeight: 180, devicePixelRatio: 3, circuitName: 'Golden <Gate>', cars: 2, choice: 'auto' as const, renderer: 'webgl2' as const, at };
    const online = raceGraphicsNote({ ...race, online: true });
    expect(online).toContain('Last online race</strong> (recorded 29 Nov 14:05) · Golden &lt;Gate&gt;, 2 cars · WebGL 2 · 390×180 px for 390×180 CSS px at 3× density (scale 1.00).');
    expect(online).toContain('Race frames 17/48 ms (typical/slow, every foreground frame) over 2400, 5% over 250 ms.');
    expect(online).toContain('Not counted: 1 across the app being in the background; 2 while loading; about 7.0 s behind a full-screen panel; first frame shown after the start.');
    expect(online).toContain('Quality: Auto Medium when the game opened, Low at the start (lowered while drawing).');
    // Low is the floor: nothing pending there.
    expect(online).not.toContain('step down to');
    // A pending Medium → Low request at the finish is not an applied change; an applied change says "lowered".
    const pending = raceGraphicsNote({ ...race, online: false, levelAtStart: 'medium', level: 'medium', changesBefore: [], stepDownPending: true, hiddenIntervals: 0, loadingIntervals: 0, coveredFrames: 0, coveredMs: 0, lateVisible: false, slowFrames: 0 });
    expect(pending).toContain('Quality: Auto Medium when the game opened, unchanged at the start; a step down to Low was requested and not yet applied at the finish.');
    expect(pending).not.toContain('Not counted');
    const during = raceGraphicsNote({ ...race, online: false, sessionStartLevel: 'high', levelAtStart: 'high', level: 'medium', changesBefore: [], changesDuring: [{ from: 'high', to: 'medium', phase: 'paused' }] });
    expect(during).toContain('Auto High when the game opened, unchanged at the start, Medium at the finish (lowered while paused).');
    // Incomplete samples say so.
    const odd = raceGraphicsNote({ ...race, online: true, frames: 0, totalFrames: 0, frameP50Ms: null, frameP95Ms: null, slowFrames: 0, lateStart: true, resized: true, choice: 'medium', level: 'medium', coveredFrames: 0 });
    expect(odd).toContain('No race frames were drawn in the foreground.');
    expect(odd).toContain('joined after the start; the window size changed during the race.');
    expect(odd).toContain('Quality: Medium (fixed).');
    // Truncated: percentiles name their population; the slow share uses all frames.
    expect(raceGraphicsNote({ ...race, online: true, truncated: true, frames: 36000, totalFrames: 38000, slowFrames: 2000, frameP50Ms: 8, frameP95Ms: 8 }))
      .toContain('Race frames 8/8 ms (typical/slow, first 36000 foreground frames of 38000), 5% of all 38000 over 250 ms.');
    // Saved readings are checked field by field: incomplete, older or edited ones are not shown and never throw.
    expect(readRaceGraphics({ ...race, online: true }, true)).toBeTruthy();
    expect(readRaceGraphics({ ...race, online: true }, false)).toBeUndefined();
    expect(readRaceGraphics({ online: true, changesBefore: [], changesDuring: [], level: 'low' }, true)).toBeUndefined();
    expect(readRaceGraphics({ ...race, online: true, devicePixelRatio: '3' }, true)).toBeUndefined();
    expect(readRaceGraphics({ ...race, online: true, changesBefore: [{ from: 'ultra-max', to: 'low', phase: 'x' }] }, true)).toBeUndefined();
    expect(readRaceGraphics({ ...race, online: true, at: 'yesterday' }, true)).toBeUndefined();
    expect(readRaceGraphics({ ...race, online: true, frames: 10, totalFrames: 5 }, true)).toBeUndefined();
    expect(readRaceGraphics(null, true)).toBeUndefined();
    // A stored phase name with markup is rejected (and phase names are escaped regardless).
    const marked = { ...race, online: true, changesBefore: [{ from: 'medium' as const, to: 'low' as const, phase: '<img src=x onerror=alert(1)>' }] };
    expect(readRaceGraphics(marked, true)).toBeUndefined();
    expect(raceGraphicsNote(marked)).toBe('');
    expect(readRaceGraphics({ ...race, online: true, changesDuring: [{ from: 'medium', to: 'low', phase: 'Drawing & co' }] }, true)).toBeUndefined();
    expect(raceGraphicsNote({ ...race, online: true, changesBefore: [{ from: 'medium', to: 'low', phase: 'tour-intro' }] })).toContain('(lowered while tour-intro)');
    expect(raceGraphicsNote({ online: true, changesBefore: [], changesDuring: [], level: 'low' } as never)).toBe('');
    expect(captureTime(at)).toBe('29 Nov 14:05');
    const both = settingsPanel({ soundOn: true, graphics: { choice: 'auto', level: 'low', renderer: 'webgl2', activeRenderer: 'webgl2', races: { online: { ...race, online: true }, local: { ...race, online: false } } }, buildId: 'x' });
    expect(both.indexOf('data-race="online"')).toBeLessThan(both.indexOf('data-race="local"'));
    expect(appShellMarkup()).toContain('<dialog id="settings"'); expect(appShellMarkup()).not.toContain('Touch test');
    const setup = raceSetupMarkup(defaultPreferences(), 2, { enabled: false, custom: false, schedule: [] });
    expect(setup).not.toContain('data-action="graphics"'); expect(setup).not.toContain('data-action="renderer"'); expect(setup).toContain('01 /</span> RACE FORMAT');
  });
  test('Home key art changes on every arrival at Home and never repeats the previous picture', () => {
    const sequence = [0.99, 0, 0.5, 0.2, 0.7, 0.1];
    let previous: number | null = null;
    for (const r of sequence) { const next = nextHero(5, previous, () => r); expect(next).toBeGreaterThanOrEqual(0); expect(next).toBeLessThan(5); if (previous !== null) expect(next).not.toBe(previous); previous = next; }
    expect(nextHero(1, 0)).toBe(0);
    expect(arrivesHome(null, 'welcome')).toBe(true); expect(arrivesHome('results', 'welcome')).toBe(true); expect(arrivesHome('setup', 'welcome')).toBe(true);
    // Settings' touch test and the discard confirmation are part of Home: returning keeps the picture.
    expect(arrivesHome('diagnostics', 'welcome')).toBe(false); expect(arrivesHome('tour-resume', 'welcome')).toBe(false); expect(arrivesHome('welcome', 'setup')).toBe(false);
  });
  test('the preview note about crash stretches is informational, never an alert', () => {
    const html = planningPanel({ preview: true, playerCount: 1, turn: 0, playerName: () => 'P', humans: () => 1, inTour: false, note: 'Your line hits a wall in one place.' });
    expect(html).toContain('role="status"'); expect(html).not.toContain('role="alert"'); expect(html).toContain('aria-label="Race this line"');
  });
  test('controls keep phone sizes on phones and mouse layouts, and grow on large touch screens', () => {
    expect(uiScale(430, 932, true)).toBe(1); expect(uiScale(932, 430, true)).toBe(1); expect(uiScale(390, 844, true)).toBe(1);
    expect(uiScale(1440, 900, false)).toBe(1);
    expect(uiScale(600, 960, true)).toBeCloseTo(600 / 430, 6); expect(uiScale(744, 1133, true)).toBe(UI_SCALE.max); expect(uiScale(820, 1180, true)).toBe(UI_SCALE.max); expect(uiScale(1366, 1024, true)).toBe(UI_SCALE.max);
  });
});
