import type { DuelClient } from './duels/client';
import type { CupClient, CountedRun } from './cup/client';
import { CUP_ERROR_TEXT } from './cup/protocol';
import type { CupPress } from './cup/protocol';
import { cupDrawingAtExpiry } from './cup/drawing-limit';
import { latestHeldSeat, reclaimBeforeGraphics, wakeDuelServer } from './duels/seat';
import { checkRoomCode } from './duels/codes';
import { FramePlayback } from './duels/playback';
import { RemoteCarDisplay, sampleCarPose } from './duels/car-pose';
import { OwnCarDisplay } from './duels/own-car';
import { OwnPredictor, predictedCarView, rivalBody, type OwnCheckpointMessage, type RivalBody } from './duels/own-predictor';
import { RACE_CAMERA, defaultSpanFor } from './presentation/race-camera';
import { CoachCards } from './duels/coach';
import type { Room } from '@colyseus/sdk';
import { duelVenues, type CarView, type RaceFrame, type RoomView } from './duels/protocol';
import { rampAt, supported, groundHeight, FLIGHT_RULES } from './core/support';
import { rampWarnings } from './core/ramp-warnings';
import { resolveBallot, type BallotChoice } from './core/rematch-vote';
import { ballotMarkup } from './ui/panels/ballot';
import{snowSurfaceHeight}from'./presentation/surface-height';
import { CPU_DRIVERS, humanCount, racerCount, controllerFor, type SessionOptions } from './core/session';
import { computerRoute, stepComputers } from './core/computer';
import { LapRecorder, lapRecordKey, replayPose, type LapRecord } from './core/lap-replay';
import { loadLap, saveLap } from './presentation/lap-storage';
import './style.css';
import { roadGrade, supportBelow } from './core/elevation';
import { angleDelta, clamp, distance, lerp } from './core/geometry';
import { LocalRace, startingGrid } from './core/local-race';
import { compileRoute, createPracticeSamples, sampleRoute, COMPILER_VERSION } from './core/route';
import { StrokeCompiler } from './app/stroke-compiler';
import { DrawingSession } from './drawing/session';
import { installPressGuard, pressTracker } from './input/press-guard';
installPressGuard();
import { createSeries, finalizeSeriesRound, seriesStandings } from './core/series';
import { incompatibleTournament, loadTournament, storeTournament, discardTournament, type SavedTournament } from './presentation/tournament-storage';
import {tourSchedule,type TourSetup} from './presentation/tournament-ui';
import{ProgressionStore}from'./presentation/progression-storage';
import{CUPS,badgeChoices,evidenceSource,paintUnlocked,type ProgressEvidence}from'./core/progression';
import{collectionPanel,badgeMarkup}from'./ui/panels/collection';
import { clearedShortcut } from './core/hop-shortcuts';
import { ChallengeLapTracker, findChallenge, frontierChallengeComplete, type ChallengeId } from './core/challenges';
import { ChallengeStore } from './presentation/challenge-storage';
import { challengesPanel, challengeResults } from './ui/panels/challenges';
import { FixedStepClock, RULES } from './core/simulation';
import { testClockActive, testSimRate } from './app/test-clock';
import { CONTACT_RULES } from './core/vehicle-contact';
import { assetUrl } from './presentation/urls';
import { circuits, findCircuit, phoneDrawingSectors } from './content/circuits';
import { upcomingCourse } from './core/drawing-sectors';
import { phoneSizedTouchScreen } from './app/drawing-mode';
import { drawingStartBounds } from './core/start-finish';
import type { Ability, CompiledRoute, DrawSample, DrawingTrim } from './core/types';
import { PointerOwnership } from './input/ownership';
import { InputRouter } from './input/router';
import { appShellMarkup } from './app/shell';
import { menuHomeButton } from './ui/panels/common';
import { modeLabel, phaseLayout, type Phase } from './app/phases';
import { arrivesHome, nextHero } from './app/hero';
import { installDevApi } from './app/dev-api';
import { uiScale } from './app/ui-scale';
import { installZoomGuard } from './app/zoom-guard';
import { installScreenWakeLock, wakeLockLines } from './app/screen-wake-lock';
import { newerBuildDeployed, staleBuildRecovery } from './app/stale-build';
import { formatTime } from './ui/format';
import { renderHud } from './ui/hud';
import { abilityControlsMarkup } from './ui/controls';
import { gridLabelPositions, RACE_CHIP_SECONDS, type GridLabelAnchor } from './ui/grid-labels';
import { welcomePanel } from './ui/panels/welcome';
import { tourDiscardPanel, tourExitPanel, tourIntroPanel, tourReplacePanel, tournamentResultsMarkup } from './ui/panels/tournament';
import { readRaceGraphics, settingsPanel, type RaceGraphics } from './ui/panels/settings';
import { createBenchmark } from './app/benchmark-runtime';
import { handoffPanel, planningPanel } from './ui/panels/planning';
import { errorPanel, pausedPanel, readyPanel } from './ui/panels/race';
import { raceResultsPanel, timeTrialResultsPanel } from './ui/panels/results';
import { TUTORIAL_COPY, tutorialCoach, tutorialCompletePanel, tutorialIntroPanel, type CoachStep } from './ui/panels/tutorial';
import { TUTORIAL_CIRCUIT, TUTORIAL_LAPS, answerPrompt, duePrompt, freshTutorial, type TutorialProgress } from './app/tutorial';
import { GameAudio } from './presentation/audio';
import type { GameScene } from './presentation/scene';
import { applyPlayerColors, applyTheme, themes, hopEffects, heroImages, heroArtRevision, circuitArtRevision, interfaceMotion, sectorDrawingAppearance, paintFinishes, rewardPaintFinishes } from './presentation/themes';
import { cleanDriverName, escapeHtml, finishFor, loadPreferences, savePreferences } from './presentation/race-settings';
import { raceSetupMarkup } from './presentation/race-setup';
import { pickRandomCircuit } from './presentation/setup-parts';
import { isGraphicsChoice, isRendererChoice, loadGraphicsPreference, saveGraphicsPreference, type RendererChoice } from './presentation/graphics';
/**
 * The 3D scene (Babylon.js and every venue's scenery) loads on demand, so the Home screen appears before it.
 * A press on Home while it loads is held and carried out once the scene is ready.
 */
const sceneModules = Promise.all([import('./presentation/scene'), import('./presentation/engine')]);
let Scene: typeof GameScene;

const app = document.querySelector<HTMLDivElement>('#app')!;
let theme = new URLSearchParams(location.search).get('theme') === 'graphite' ? themes.graphite : themes.coastal;
applyTheme(theme);
document.documentElement.style.setProperty('--motion-ms', `${interfaceMotion.durationMs}ms`);
document.documentElement.style.setProperty('--row-stagger-ms', `${interfaceMotion.rowStaggerMs}ms`);
app.innerHTML = appShellMarkup();
// Thumbnail failures leave the complete circuit map usable; no inline handlers.
app.addEventListener('error', event => { const image=event.target;if(image instanceof HTMLImageElement&&image.classList.contains('circuit-art'))image.hidden=true; },true);

const playground = app.querySelector<HTMLElement>('.playground')!;
playground.dataset.scene = 'loading';
const coarsePointer = matchMedia('(pointer: coarse)');
/** Larger touch screens get proportionally larger controls; the course rectangle follows via CSS. */
function applyUiScale() { const scale = uiScale(innerWidth, innerHeight, coarsePointer.matches); playground.style.setProperty('--ui-scale', String(scale)); }
applyUiScale(); installZoomGuard(); const wakeLock = installScreenWakeLock();
// A tab left open across a deployment reloads (at a safe moment) when a renamed lazy chunk is missing.
const staleBuild = staleBuildRecovery({ phase: () => phase, reload: () => location.reload(), storage: (() => { try { return sessionStorage; } catch { return undefined; } })() });
let checkingBuild = false;
window.addEventListener('vite:preloadError', () => { if (checkingBuild) return; checkingBuild = true; void newerBuildDeployed().then(stale => { if (stale) staleBuild.failed(); }, () => {}).finally(() => { checkingBuild = false; }); });
const canvas = document.querySelector<HTMLCanvasElement>('#race-canvas')!;
const panel = document.querySelector<HTMLElement>('#panel')!, hud = document.querySelector<HTMLElement>('.race-hud')!;
const countdownElement = document.querySelector<HTMLElement>('.countdown')!, controls = document.querySelector<HTMLElement>('#race-controls')!;
const pauseButton = document.querySelector<HTMLButtonElement>('.pause-button')!, notice = document.querySelector<HTMLElement>('.race-notice')!;
const diagnosticSection = document.querySelector<HTMLElement>('#diagnostics')!, raceProgress = document.querySelector<HTMLElement>('.race-progress')!;
const labels = [...document.querySelectorAll<HTMLElement>('.vehicle-label')];
/** Private Races: subtle corner brackets that follow your own car for the whole race. */
const ownBracket = Object.assign(document.createElement('div'), { className: 'own-car-bracket', hidden: true });
labels[0]?.parentElement?.append(ownBracket);
const coach = document.querySelector<HTMLElement>('.tutorial-coach')!;
const settingsDialog = document.querySelector<HTMLDialogElement>('#settings')!;
const heroPicture = document.querySelector<HTMLElement>('.home-hero')!, heroImage = heroPicture.querySelector('img')!, heroSource = heroPicture.querySelector('source')!;
const audio = new GameAudio();
// Browser autoplay unlock must happen synchronously in a real user gesture.
for (const event of ['pointerdown', 'keydown'] as const) {
  document.addEventListener(event, () => { if (!audio.muted) { audio.setMenuMusic(phaseLayout(phase).menuMusic); audio.unlock(); } }, { capture: true });
}
let ownership = new PointerOwnership();
let phase: Phase = 'welcome', returnPhase: Phase = 'welcome', route: CompiledRoute | null = null, race: LocalRace | null = null;
let playerCount = 1, setupCount = 2, turn = 0, confirmedRoutes: CompiledRoute[] = [], readyPlayers: boolean[] = [];
const collection=new ProgressionStore();
const challenges = new ChallengeStore();
let challengesReturn: Phase = 'welcome', activeChallenge: ChallengeId | null = null, challengeTracker: ChallengeLapTracker | null = null, challengeAttemptComplete = false;
let challengeReturn: { circuitId: string; laps: number; options: SessionOptions; setupCount: number; tour: TourSetup } | null = null;
const preferences = loadPreferences();
for(const d of preferences.drivers){if(!paintUnlocked(d.paint,collection.state))d.paint='glacier';if(d.badge&&!badgeChoices(collection.state).some(b=>b.id===d.badge))delete d.badge;}
let collectionReturn:Phase='welcome',resultAwards:string[]=[];
const practiceTurns=new Set<number>();
function recordProgress(e:ProgressEvidence){resultAwards.push(...collection.record(e));resultAwards=[...new Set(resultAwards)];}
function recordRaceProgress(session:LocalRace){
 for(let i=0;i<session.racers.length;i++)recordProgress({trackId:activeTrack.id,human:controllerFor(sessionOptions.mode,i)==='human',source:evidenceSource({mode:sessionOptions.mode,practice:practiceTurns.size>0,watching:!!cupReplay}),mode:sessionOptions.mode,difficulty:sessionOptions.difficulty,finished:true,rank:session.standings().find(r=>r.player===i)?.rank,cupId:activeTour?.cupId,cupComplete:!!activeTour&&activeTour.state.results.length===activeTour.state.rounds.length});
}
const graphicsPreference = loadGraphicsPreference();
let graphicsChoice = graphicsPreference.choice;
// U0.10 web performance baseline: collects only inside the iOS app (native PerfProbe plugin); null elsewhere.
const benchmark = createBenchmark(__BUILD_ID__, () => world?.raceSampleRacingMs());
/** The backend actually running (WebGPU falls back to WebGL 2 when unavailable). */
let activeRenderer: RendererChoice = 'webgl2';
const sessionOptions:SessionOptions={mode:'solo-race',difficulty:'normal',seed:1};
let duel:DuelClient | undefined, openingDuel=false;
/** Weekend Cup: the open cup screens, a counted run in progress (its presses by tick), or another driver's run replayed. */
let cup:CupClient | undefined, openingCup=false;
let cupRun:{run:CountedRun;presses:CupPress[];locked:boolean;finished:boolean;locking:boolean}|undefined;
let cupReplay:{presses:readonly CupPress[];next:number;name:string}|undefined;
/** Latest authoritative duel frame (HUD, standings) and the buffered frame the cars are drawn from. */
let remote:RaceFrame | undefined, shown:RaceFrame | undefined;
/** Diagnostics: where the 100 ms buffer alone would draw your own car this frame. */
let ownBuffered:{x:number;z:number}|undefined;
/** Where your own car is drawn online (src/duels/own-car.ts); rebuilt for each new line. */
let ownDisplay:OwnCarDisplay|undefined;
/** SYNC-01 owner prediction: on by default (owner decision 2026-12-08); `?ownPredict=0` turns it off for this browser, `?ownPredict=1` back on. */
const predictOwn=(()=>{try{const flag=new URLSearchParams(location.search).get('ownPredict');if(flag==='0')localStorage.setItem('roadster.ownPredict','0');else if(flag==='1')localStorage.removeItem('roadster.ownPredict');return localStorage.getItem('roadster.ownPredict')!=='0';}catch{return true;}})();
/**
 * SYNC-01.7: predicted contact with the nearest drawn rival. Off by default again (owner 2026-12-09: cars swapped
 * places suddenly); `?ownContact=1` turns it on for this browser, `?ownContact=0` off. A new key, so earlier opt-outs
 * and the short-lived default do not carry over.
 */
const ownContact=predictOwn&&(()=>{try{const flag=new URLSearchParams(location.search).get('ownContact');if(flag==='1')localStorage.setItem('roadster.ownContactTrial','1');else if(flag==='0')localStorage.removeItem('roadster.ownContactTrial');return localStorage.getItem('roadster.ownContactTrial')==='1';}catch{return false;}})();
/** Each rival's drawn position last frame (SYNC-01.7 velocity). */
const rivalPrevious:({x:number;z:number}|undefined)[]=[];
let ownPredictor:OwnPredictor|undefined,ownCheckpoint:OwnCheckpointMessage|undefined,ownPredicting=false;
/** CAM-03.6 / CAM-03.7: the race camera choice (Follow by default, owner Q-CAM-4) and the follow zoom, per device. */
/** The race zoom is kept as a factor of each circuit's default span (owner 2026-12-09); the older absolute `roadster.raceZoom` is ignored. */
const RACE_CAMERA_KEY='roadster.raceCamera',RACE_ZOOM_KEY='roadster.raceZoomFactor';
// Automated browsers (navigator.webdriver) default to the whole course so specs written for the fixed camera keep
// their framing; a stored choice wins (tests/browser/race-camera.spec.ts stores Follow).
let raceCameraChoice:'follow'|'course'=(()=>{try{const saved=localStorage.getItem(RACE_CAMERA_KEY);return saved==='course'||saved==='follow'?saved:navigator.webdriver?'course':'follow';}catch{return 'follow';}})();
let raceZoom=(()=>{try{const v=Number(localStorage.getItem(RACE_ZOOM_KEY));return Number.isFinite(v)&&v>0?v:1;}catch{return 1;}})();
const raceSpan=()=>Math.max(RACE_CAMERA.minSpanM,raceZoom*defaultSpanFor(activeTrack.length));
const followed={car:-1,x:0,z:0,vx:0,vz:0,at:0};
function saveRaceCamera(){try{localStorage.setItem(RACE_CAMERA_KEY,raceCameraChoice);localStorage.setItem(RACE_ZOOM_KEY,String(Math.round(raceZoom*1000)/1000));}catch{/* The choice lasts for this visit. */}}
/** Pinch, scroll and +/- zoom only while one player races with the Follow camera (owner Q-CAM-3, Q-CAM-6). */
const raceZoomable=()=>phase==='racing'&&humans()===1&&raceCameraChoice==='follow';
function setRaceSpan(span:number){const {min,max}=world.raceSpanLimits();raceZoom=Math.max(min,Math.min(max,span))/defaultSpanFor(activeTrack.length);}
/**
 * CAM-02 / CAM-03: aims the race camera from the drawn cars once per rendered frame. One player on the device: follow
 * that player's car (online, the predicted car; a Speed Cup replay, the watched car). Several players: frame every
 * car still racing. The finish, the Whole course choice and every other phase return to the fixed course view.
 */
function updateRaceCamera(ownFinished:boolean,finished:(i:number)=>boolean){
  const now=performance.now(),dt=followed.at?Math.min(250,now-followed.at):16;followed.at=now;
  if(raceCameraChoice==='course'||phase!=='racing'){world.setRaceCamera(null,dt);return;}
  if(humans()===1){
    const i=duel?Math.max(0,duel.seatIndex):0,car=world.vehicles[i]?.root.position;
    if(!car||ownFinished){world.setRaceCamera(null,dt);followed.car=-1;return;}
    const jump=Math.hypot(car.x-followed.x,car.z-followed.z);
    if(followed.car!==i||jump>25||dt<=0){followed.vx=followed.vz=0;}
    else{const k=1-Math.exp(-dt/150);followed.vx+=((car.x-followed.x)/(dt/1000)-followed.vx)*k;followed.vz+=((car.z-followed.z)/(dt/1000)-followed.vz)*k;}
    followed.car=i;followed.x=car.x;followed.z=car.z;
    world.setRaceCamera({mode:'follow',car:{x:car.x,y:car.y,z:car.z},velocity:{x:followed.vx,z:followed.vz},span:raceSpan()},dt);
    return;
  }
  const points=world.vehicles.slice(0,playerCount).filter((_,i)=>!finished(i)).map(v=>({x:v.root.position.x,y:v.root.position.y,z:v.root.position.z}));
  world.setRaceCamera(points.length?{mode:'shared',points}:null,dt);
}
const duelQuery = new URLSearchParams(location.search);
// SYNC-02.1: the adaptive 80 ms rival buffer is the default since 2026-12-08 (owner: proceed); `?duelRivalBuffer=100` keeps the control.
const shortRivalBuffer = duelQuery.get('duelRivalBuffer') !== '100';
const playback = shortRivalBuffer ? FramePlayback.withShortRivalBuffer() : new FramePlayback();
const motionTrace = duelQuery.has('motionTrace') ? createMotionTrace() : undefined;

function createMotionTrace() {
  const samples: { now: number; dt: number | null; round: number }[] = [], events: object[] = [];
  const abilitySamples = new Set<(typeof samples)[number]>();
  let captureUntil = -Infinity, captureNext = false;
  // Follow the authoritative interval even when a slow client draws no frame during it.
  const active = new Map<string, { round: number; seat: number; ability: 'hop' | 'thrust'; serverTime: number }>();
  const capture = (sample: (typeof samples)[number]) => {
    abilitySamples.add(sample);
    if (abilitySamples.size > 4800) abilitySamples.delete(abilitySamples.values().next().value!);
  };
  const mark = (stage: string, at: number, data: object) => {
    events.push({ stage, at, ...data });
    if (events.length > 512) events.shift();
  };
  let lastMotion: { x:number; z:number; y:number; speed:number|null; hop:number|null; thrust:number|null; visible:boolean; lifted:boolean; accelerated:boolean; recovery:number }[] = [];
  let ownerHop: { round: number; count: number; lifted: boolean } | undefined;
  let cursor = 0, previous: RaceFrame | undefined, lastAt = 0;
  const save = document.createElement('button');
  save.textContent = 'Save motion trace';
  save.style.cssText = 'position:fixed;right:1em;top:env(safe-area-inset-top,0);z-index:9999';
  document.body.append(save);
  // Safari makes everything outside an open modal inert, including the trace button.
  new MutationObserver(() => {
    const parent = document.querySelector('dialog[open]') ?? document.body;
    if (save.parentElement !== parent) parent.append(save);
  }).observe(document.body, { subtree: true, attributes: true, attributeFilter: ['open'] });
  save.onclick = () => {
    const link = document.createElement('a');
    const ordered = samples.slice(cursor).concat(samples.slice(0, cursor));
    link.href = URL.createObjectURL(new Blob([JSON.stringify({
      version: 2, rivalBuffer: shortRivalBuffer ? 80 : 100, samples: ordered,
      abilitySamples: Array.from(abilitySamples).sort((a, b) => a.now - b.now), events,
    })], { type: 'application/json' }));
    link.download = 'roadster-motion.json';
    link.click();
    setTimeout(() => URL.revokeObjectURL(link.href), 60_000);
  };
  const sample = (now: number, frame: RaceFrame, own: number, ownTick: number, rivalTick: number) => {
    const prior = previous;
    const dt = prior?.round === frame.round ? now - lastAt : 0;
    const steps: (number|null)[] = [];
    const rivals = playback.rivalTiming();
    const roomTick = playback.latest?.tick;
    const motion = frame.cars.map((car, seat) => {
      const root = world.vehicles[seat].root;
      const { x, y, z } = root.position;
      const priorSeat = lastMotion[seat];
      const before = dt > 0 && priorSeat?.visible && priorSeat.recovery === car.recoveryCount ? priorSeat : undefined;
      const visible = root.isEnabled();
      const step = before && visible ? Math.hypot(x-before.x, z-before.z) : null;
      const speed = step === null ? null : step * 1000 / dt;
      steps.push(step);
      const hop = car.movement === 'airborne' && car.flightOrigin === 'hop' ? car.flightStartedAt : null;
      const thrust = !car.finished && car.time < car.thrustUntil ? car.thrustUntil : null;
      const sourceTick = seat === own ? Math.ceil(ownTick) : rivalTick;
      const data = { round: frame.round, seat, sampleTick: seat === own ? ownTick : rivals.tick, sourceTick, roomTick };
      // Reconciliation can move flightStartedAt for the same Hop or briefly show a grounded pose.
      const tracedHop = seat === own && ownerHop?.round === frame.round && ownerHop.count === car.hopCount ? ownerHop : undefined;
      const sameHop = seat === own ? !!tracedHop : before?.hop === hop;
      let lifted = hop !== null && (seat === own ? tracedHop?.lifted === true : sameHop && before?.lifted === true);
      if (visible && hop !== null && !sameHop)
        mark('shown', now, { ...data, ability: 'hop', flightStartedAt: hop });
      if (visible && thrust !== null && before?.thrust !== thrust)
        mark('shown', now, { ...data, ability: 'thrust', thrustUntil: thrust });
      let accelerated = thrust !== null && before?.thrust === thrust && before.accelerated;
      if (visible && before && hop !== null && !lifted && y > before.y + 0.001) {
        lifted = true;
        mark('rise', now, { ...data, ability: 'hop', flightStartedAt: hop, dy: y-before.y });
      }
      if (visible && seat === own && hop !== null) ownerHop = { round: frame.round, count: car.hopCount, lifted };
      if (visible && speed !== null && before?.speed != null && thrust !== null && !accelerated && speed > before.speed + 0.05) {
        accelerated = true;
        mark('speed-increase', now, { ...data, ability: 'thrust', thrustUntil: thrust, deltaSpeed: speed-before.speed });
      }
      return { x, y, z, speed, hop, thrust, visible, lifted, accelerated, sourceTick, recovery:car.recoveryCount };
    });
    lastMotion = motion;
    const entry = { now, dt: dt || null, round: frame.round, tick: roomTick,
      own, steps, motion, ...playback.timing(now), rivals };
    if (now <= captureUntil || active.size || captureNext) capture(entry);
    captureNext = false;
    samples[cursor] = entry;
    cursor = (cursor + 1) % 600;
    previous = frame;
    lastAt = now;
  };
  return { sample, mark,
    reset() {
      previous = undefined;
      lastMotion = [];
      ownerHop = undefined;
      cursor = lastAt = samples.length = events.length = 0;
      captureUntil = -Infinity;
      captureNext = false;
      active.clear();
      abilitySamples.clear();
    },
    received(frame: RaceFrame, at: number) {
      let ability = false;
      for (const event of frame.events) if (event.type === 'hop' || event.type === 'thrust') {
        const info = { round: frame.round, seat: event.player, ability: event.type, serverTime: event.time };
        active.set(`${info.seat}:${info.ability}`, info);
        mark('snapshot', at, { ...info, tick: frame.tick });
        ability = true;
      }
      for (const [key, info] of active) {
        const car = frame.cars[info.seat];
        const running = car && !car.finished && (info.ability === 'hop'
          ? car.movement === 'airborne' && car.flightOrigin === 'hop'
          : car.time < car.thrustUntil);
        if (running) continue;
        mark('snapshot-end', at, { ...info, tick: frame.tick });
        active.delete(key);
        captureNext = true;
      }
      if (!ability) return;
      if (samples.length) capture(samples[(cursor + samples.length - 1) % samples.length]);
      for (let i = 0; i < samples.length; i++) {
        const prior = samples[(cursor + i) % samples.length];
        if (prior.now >= at - 350) capture(prior);
      }
      captureUntil = at + 500;
    },
  };
}
const rivalDisplays: RemoteCarDisplay[] = [];
const humans=()=>duel ? 1 : humanCount(sessionOptions.mode,playerCount);
let recorder:LapRecorder|null=null, personalLap:LapRecord|null=null, activeGhost:LapRecord|null=null;
let sessionLapRecord = false;
let lapLoad=0;
/** Guided tutorial progress, and the circuit/laps to restore when it ends. Null outside the tutorial. */
let tutorial: TutorialProgress | null = null, tutorialReturn: { circuitId: string; laps: number } | null = null;
function refreshLap(){const id=++lapLoad,key=lapRecordKey(activeTrack);personalLap=null;activeGhost=null;world?.setGhost(null);void loadLap(key).then(record=>{if(id===lapLoad){personalLap=record;if(phase==='setup')refreshSetup();}});}
const tourSetup: TourSetup = { enabled: false, custom: false, schedule: circuits.map(c => c.id) };
let savedTour = loadTournament(), activeTour: SavedTournament | null = null, roundIndex = 0;
let exitReturn: Phase = 'welcome', tourSaveFailed = false;
const circuitQuery = new URLSearchParams(location.search);
let activeCircuit = findCircuit(circuitQuery.has('circuit') ? circuitQuery.get('circuit') : preferences.circuitId);
let activeTrack = activeCircuit.track;
audio.setVenue(activeCircuit.scenery);
preferences.circuitId = activeCircuit.id;
const startPose = () => ({ ...activeTrack.start, heading: Math.atan2(activeTrack.centerline[1].x - activeTrack.start.x, activeTrack.centerline[1].z - activeTrack.start.z) });
let lapCount = preferences.laps;
const bestTimes = new Map<string, number>();
const bestKey = () => `${activeTrack.id}:${activeTrack.version}:${lapCount}:${RULES.version}:${COMPILER_VERSION}`;
let drawingTrim: DrawingTrim | undefined;
/** Drawing behaviour handed to each session (src/drawing/session.ts); copied once so a theme change cannot alter it. */
const drawingSettings = { zoomPerSector: { ...sectorDrawingAppearance.zoomPerSector }, retakeMetres: sectorDrawingAppearance.retakeMetres };
/** The current driver's drawing turn (src/drawing/session.ts); the page keeps pointer capture, projection and rendering. */
let drawing = new DrawingSession(activeTrack, 0, 0, drawingSettings);
const strokeCompiler = new StrokeCompiler();
let countdownRemaining = 0, resuming = false, best: number | null = null, previousPoses: { x: number; z: number; heading: number; y: number }[] = [], noticeUntil = 0, lastFrame = performance.now();
let pauseReason='';
/** Preview heads-up about stretches of the line the car cannot drive (it crashes there and is reset). */
let planningNote: string | undefined;
/** Shared-screen vote after a multiplayer race or a finished multiplayer championship, one entry per human seat. */
let ballot: (BallotChoice | null)[] = [];
let countdownBeat = 3, rechargeAnnounced: boolean[] = [];
let world: GameScene;
let previewGrid: { routes: CompiledRoute[]; track: typeof activeTrack; rotation: number; poses: ReturnType<typeof startingGrid> } | null = null;
const simRate = testSimRate(location.search, import.meta.env.DEV), testClock = testClockActive(location.search, import.meta.env.DEV);
// The release smoke check (tools/public-smoke.mjs) waits for the page to report the build it published.
document.documentElement.dataset.build = __BUILD_ID__;
const clock = new FixedStepClock(simRate, testClock);
// Thrust/hop pads and keys. Drawing input stays on the canvas handlers below.
const input = new InputRouter(controls, {
  humans, padsActive: () => ['ready', 'racing', 'coaching'].includes(phase) || !!duel && phase === 'countdown', keysActive: () => !duel?.overlayOpen && ['ready', 'racing', 'countdown', 'coaching'].includes(phase),
  activate, pause: () => pauseRace(),
  extraKey: e => {
    if (import.meta.env.DEV && e.code === 'KeyT' && !e.repeat) {
      theme = theme.id === 'coastal' ? themes.graphite : themes.coastal; applyTheme(theme); brand(); world.setTheme(theme); applyDriverPresentation();
      if (['ready', 'countdown', 'racing', 'paused', 'results'].includes(phase)) showRaceLines();
      else world.drawLine(route ?? (phase === 'drawing' && drawing.samples.length ? drawing.samples : null), route ? drawingTrim : undefined);
      renderPanel(); updateHud();
    }
  },
});
const driverName=(i:number):string=>duel?.view?.drivers[i]?.name ?? localDriverName(i);
const localDriverName=(i:number)=>activeTour?.drivers[i]?activeTour.drivers[i].name:sessionOptions.mode==='solo-race'&&i>0?CPU_DRIVERS[i-1].name:cleanDriverName(preferences.drivers[i].name,i);
const driverPaint=(i:number):string=>duel?.view?.drivers[i]?.paint ?? localDriverPaint(i);
const localDriverPaint=(i:number)=>activeTour?.drivers[i]?activeTour.drivers[i].paint:sessionOptions.mode==='solo-race'&&i>0?CPU_DRIVERS[i-1].paint:preferences.drivers[i]?.paint ?? '';
const cpuTag=(i:number)=>sessionOptions.mode==='solo-race'&&i>0?' <small class="cpu-tag">CPU</small>':phase==='results'?badgeMarkup(activeTour?.drivers[i]?.badge??preferences.drivers[i]?.badge):'';
const playerName = (i: number) => escapeHtml(driverName(i));
function applyDriverPresentation() {
  // Online rooms can seat more drivers than the four local profiles (review 2026-11-30 B06, finding 1).
  const colors = Array.from({ length: Math.max(preferences.drivers.length, duel?.view?.drivers.length ?? 0) }, (_,i) => finishFor(driverPaint(i)).color);
  applyPlayerColors(colors); world?.setDriverPaints(colors);
  labels.forEach((label,i)=>{label.removeAttribute('title');label.textContent=String(i+1);});
}
function saveSettings() { preferences.laps = challengeReturn?.laps ?? lapCount; savePreferences(preferences); }
/** The automatic tier stepped down after slow frames: keep the Settings sheet truthful. */
function onGraphicsChange() { refreshSettings(); }
function refreshSetup(focus?: string) {
  const scroll = panel.querySelector('.setup-scroll')?.scrollTop ?? 0;
  renderPanel(); const content = panel.querySelector('.setup-scroll'); if (content) content.scrollTop = scroll;
  if (focus) panel.querySelector<HTMLElement>(focus)?.focus({ preventScroll: true });
}
function updateCanvasLabel() { canvas.setAttribute('aria-label', `${activeTrack.name} racing circuit. Draw your line with a finger or mouse.`); }
/** Home key art: a new picture each time the player arrives on Home (never the previous one), fixed while they stay. */
let heroIndex: number | null = null;
function showHero() {
  heroIndex = nextHero(heroImages.length, heroIndex);
  const hero = heroImages[heroIndex];
  heroPicture.classList.remove('loaded'); heroPicture.style.setProperty('--hero-wide', hero.wide); heroPicture.style.setProperty('--hero-tall', hero.tall);
  heroSource.srcset = assetUrl(`assets/hero/${hero.id}-tall.webp?v=${heroArtRevision}`); heroImage.src = assetUrl(`assets/hero/${hero.id}-wide.webp?v=${heroArtRevision}`);
}
heroImage.addEventListener('load', () => heroPicture.classList.add('loaded'));
heroImage.addEventListener('error', () => heroPicture.classList.remove('loaded'));
/** Settings sheet (a modal dialog): sound, touch test, graphics and renderer. Rendered at start so it is always current. */
/**
 * The last online and local race's rendering (B28b): kept outside the scene, so leaving a room keeps it, and saved on
 * this device, so a reading survives reopening the app (comparisons use a fresh Auto session per race).
 */
const RACE_GRAPHICS_KEY = 'roadster-race-graphics-v3';
// Each saved reading is validated on its own; an invalid one leaves its slot empty (never an error screen).
const raceGraphics: { online?: RaceGraphics; local?: RaceGraphics } = (() => {
  try { const saved = JSON.parse(localStorage.getItem(RACE_GRAPHICS_KEY) ?? '{}') as Record<string, unknown> | null; return { online: readRaceGraphics(saved?.online, true), local: readRaceGraphics(saved?.local, false) }; }
  catch { return {}; }
})();
function saveRaceGraphics() { try { localStorage.setItem(RACE_GRAPHICS_KEY, JSON.stringify(raceGraphics)); } catch { /* Readings stay in memory only. */ } }
const settingsView = () => ({ raceCamera: raceCameraChoice, soundOn: !audio.muted, graphics: { choice: graphicsChoice, level: world?.graphicsLevel ?? 'low', renderer: graphicsPreference.renderer, activeRenderer, stats: world?.renderStats(), races: raceGraphics }, buildId: __BUILD_ID__, benchmark: benchmark?.summary() });
function refreshSettings(focus?: string) {
  const active = document.activeElement instanceof HTMLElement && settingsDialog.contains(document.activeElement) ? document.activeElement : null;
  settingsDialog.innerHTML = settingsPanel(settingsView());
  const keep = focus ?? (active ? ['action', 'graphics', 'renderer'].filter(key => active.dataset[key]).map(key => `[data-${key}="${active.dataset[key]}"]`).join('') : '');
  if (keep && settingsDialog.open) settingsDialog.querySelector<HTMLElement>(keep)?.focus();
}
function openSettings() { refreshSettings(); if (!settingsDialog.open) settingsDialog.showModal(); }
function closeSettings() { if (settingsDialog.open) settingsDialog.close(); }
// A tap on the dimmed backdrop (the dialog element itself, outside its content) closes the sheet.
settingsDialog.addEventListener('click', e => { if (e.target === settingsDialog) closeSettings(); });
function toggleSound() {
  audio.toggle();
  document.querySelectorAll<HTMLButtonElement>('.sound-toggle').forEach(button => button.setAttribute('aria-pressed', String(!audio.muted)));
  if (!audio.muted) audio.cue('ready'); else if (!audio.getStatus().available) showNotice('Sound is unavailable in this browser. You can still race.');
}
function savedTourSummary() {
  if (!savedTour) return null;
  const { state, drivers } = savedTour;
  const completed = state.results.length, leaders = seriesStandings(state).filter(row => row.rank === 1);
  return { completed, total: state.rounds.length, leader: completed && leaders.length === 1 ? { name: drivers[state.seats.indexOf(leaders[0].seat)].name, points: leaders[0].points } : undefined };
}
/** Pause sheet status: the lap (the leader's in Multiplayer) and the race clock. */
function pauseStatus() {
  if (!race) return '';
  const s = race.racers[sessionOptions.mode === 'multiplayer' ? race.standings()[0].player : 0].state;
  return `LAP ${Math.min(s.lap, lapCount)} / ${lapCount} · ${formatTime(race.time)}`;
}
function selectCircuit(id: string) {
  const next = findCircuit(id); if (next.id === activeCircuit.id) return;
  loadCircuit(next.id, !activeChallenge); setPhase('setup'); panel.querySelector<HTMLElement>(`[data-circuit="${next.id}"]`)?.focus({ preventScroll: true });
}
/** Swaps the active course and scene. `persist` stores it as the preferred circuit (the tutorial borrows Newport without doing so). */
function loadCircuit(id: string, persist = true) {
  const next = findCircuit(id), loadStarted = performance.now();
  cancelStroke(); clearRaceInput();
  route = null; race = null; confirmedRoutes = []; readyPlayers = []; previousPoses = []; drawing = new DrawingSession(activeTrack, 0, 0, drawingSettings); turn = 0; playerCount = 1;
  const engine = world.engine; world.dispose(false);
  activeCircuit = next; activeTrack = next.track;
  audio.setVenue(next.scenery);
  world = new Scene(canvas, activeTrack, theme, activeCircuit.scenery, engine, graphicsChoice); world.onGraphicsChange = onGraphicsChange;
  const loaded = world.scene; benchmark?.circuitLoad(next.id, graphicsChoice, loadStarted, done => loaded.executeWhenReady(done));
  applyDriverPresentation(); renderControls(); notice.textContent = ''; lastFrame = performance.now();
  best = bestTimes.get(bestKey()) ?? null;
  if (persist) {
    preferences.circuitId = next.id; saveSettings();
    const url = new URL(location.href); url.searchParams.set('circuit', next.id); history.replaceState(null, '', url);
  }
  refreshLap();
}
function startTutorial() {
  cancelStroke(); clearRaceInput();
  if (sessionOptions.mode !== 'tutorial') tutorialReturn = { circuitId: activeCircuit.id, laps: lapCount };
  sessionOptions.mode = 'tutorial'; tutorial = freshTutorial(); setupCount = 1;
  if (activeCircuit.id !== TUTORIAL_CIRCUIT) loadCircuit(TUTORIAL_CIRCUIT, false);
  lapCount = TUTORIAL_LAPS; playerCount = 1; turn = 0; route = null; race = null; confirmedRoutes = []; readyPlayers = [];
  renderControls(); world.setPlayers(1); applyDriverPresentation(); world.setPlanningPlayer(null); world.drawLine(null); world.showError(); world.vehicle.update(startPose()); notice.textContent = '';
  setPhase('tutorial-intro');
}
/** Leaves the tutorial, restoring the circuit and lap count chosen before it. */
function exitTutorial() {
  if (sessionOptions.mode !== 'tutorial') return;
  sessionOptions.mode = 'solo-race'; tutorial = null;
  const back = tutorialReturn; tutorialReturn = null;
  if (back) { lapCount = back.laps; if (back.circuitId !== activeCircuit.id) loadCircuit(back.circuitId, false); }
  renderCoach();
}
function coachStep(): CoachStep | null {
  if (sessionOptions.mode !== 'tutorial') return null;
  if (phase === 'drawing') return 'draw';
  if (phase === 'preview') return 'preview';
  if (phase === 'countdown' && !resuming && race?.racers[0].state.time === 0) return 'countdown';
  if (phase === 'coaching') return tutorial?.awaiting ?? null;
  return null;
}
/** Tutorial coach card and the highlighted pad. Hidden in every other mode. */
function renderCoach() {
  const step = coachStep();
  coach.innerHTML = tutorialCoach(step); coach.hidden = !step; coach.dataset.step = step ?? '';
  controls.querySelectorAll<HTMLElement>('.ability-control').forEach(pad => { pad.dataset.coach = String(phase === 'coaching' && pad.dataset.ability === tutorial?.awaiting); });
}
function persistTour() {
  if (!activeTour) return;
  savedTour = structuredClone(activeTour); tourSaveFailed = !storeTournament(savedTour);
}
/** Challenges borrow settings, never overwrite the player's ordinary circuit, laps or format. */
function borrowChallenge(id: ChallengeId) {
  challengeReturn = { circuitId: activeCircuit.id, laps: lapCount, options: { ...sessionOptions }, setupCount, tour: structuredClone(tourSetup) };
  activeChallenge = id; challengeAttemptComplete = false; challengeTracker = null;
  const definition = findChallenge(id)!;
  sessionOptions.mode = definition.mode; sessionOptions.difficulty = 'hard'; sessionOptions.seed = 73149;
  lapCount = 1; setupCount = 1;
  tourSetup.enabled = id === 'frontier-champion'; tourSetup.custom = false; tourSetup.preset = id === 'frontier-champion' ? 'frontier' : undefined;
}
function leaveChallenge() {
  const back = challengeReturn;
  activeChallenge = null; challengeReturn = null; challengeTracker = null; challengeAttemptComplete = false;
  if (!back) return;
  Object.assign(sessionOptions, back.options); Object.assign(tourSetup, back.tour); lapCount = back.laps; setupCount = back.setupCount;
  tourSetup.preset = back.tour.preset;
  if (back.circuitId !== activeCircuit.id) loadCircuit(back.circuitId, false);
}
function launchChallenge(id: ChallengeId) {
  if (activeTour && activeTour.state.results.length < activeTour.state.rounds.length) persistTour();
  activeTour = null; exitTutorial(); leaveChallenge(); borrowChallenge(id);
  if (id === 'frontier-champion') { if (savedTour) setPhase('tour-replace'); else startTournament(); }
  else { loadCircuit(findChallenge(id)!.circuitId, false); newSession(1); }
}
function recordCupChallenge() {
  if (activeChallenge !== 'frontier-champion' || !activeTour) return;
  challengeAttemptComplete = activeTour.challengeEligible === true && frontierChallengeComplete(activeTour.state, activeTour.options ?? {}, activeTour.cupId);
  challenges.record({ id: activeChallenge, human: true, source: activeTour.challengeEligible === true ? 'live' : 'practice', completed: challengeAttemptComplete });
}
function startTournament() {
  const ids = tourSchedule(tourSetup);
  const seats = Array.from({ length: racerCount(sessionOptions.mode, setupCount) }, (_, i) => `p${i}`);
  const rounds = ids.map(id => {
    const circuit = findCircuit(id);
    return { circuitId: circuit.id, trackVersion: circuit.track.version };
  });
  activeTour = { state: createSeries(rounds, seats, lapCount, 'local'), drivers: seats.map((_, i) => ({ name: driverName(i), paint: driverPaint(i), ...(preferences.drivers[i]?.badge ? { badge: preferences.drivers[i].badge } : {}), controller: controllerFor(sessionOptions.mode, i) })), options: { ...sessionOptions }, ...(tourSetup.preset ? { cupId: tourSetup.preset, cupVersion: 1 } : {}) };
  if (activeChallenge === 'frontier-champion') { activeTour.challengeId = activeChallenge; activeTour.challengeEligible = true; }
  persistTour(); beginTourRound();
}
function restoreTourDrivers() {
  if (!activeTour) return;
  Object.assign(sessionOptions,activeTour.options??{mode:'multiplayer',difficulty:'normal',seed:1});
  activeTour.drivers.forEach((d,i)=>{if(sessionOptions.mode==='multiplayer'||i===0)preferences.drivers[i]={...d};});lapCount=activeTour.state.laps;setupCount=humanCount(sessionOptions.mode,activeTour.state.seats.length);saveSettings();
}
function beginTourRound() {
  if (!activeTour) return;
  roundIndex = activeTour.state.results.length; restoreTourDrivers();
  selectCircuit(activeTour.state.rounds[roundIndex].circuitId);
  clearRaceInput(); playerCount = activeTour.state.seats.length; confirmedRoutes = []; race = null; route = null; readyPlayers = []; turn = 0;
  world.setPlayers(playerCount); applyDriverPresentation(); renderControls(); world.drawLine(null); world.showVehicles(-1, playerCount); setPhase('tour-intro');
}
function resumeTournament() {
  if (!savedTour) return;
  exitTutorial(); leaveChallenge();
  if (savedTour.challengeId) borrowChallenge(savedTour.challengeId);
  activeTour = structuredClone(savedTour); restoreTourDrivers();
  recordCupChallenge();
  if (activeTour.state.results.length === activeTour.state.rounds.length) { roundIndex = activeTour.state.results.length - 1; selectCircuit(activeTour.state.rounds[roundIndex].circuitId); playerCount = activeTour.state.seats.length; renderControls(); world.showVehicles(-1, playerCount); applyDriverPresentation(); setPhase('results'); }
  else beginTourRound();
}
function brand() { document.querySelector<HTMLImageElement>('.brand-mark')!.src = assetUrl(theme.branding.logo); document.querySelector('.brand-name')!.textContent = theme.branding.title; }
brand();
document.querySelector<HTMLImageElement>('.brand-mark')!.addEventListener('error', e => { (e.currentTarget as HTMLImageElement).hidden = true; });

function renderControls() {
  controls.innerHTML = abilityControlsMarkup({ humans: humans(), playerCount, lapCount, playerName: duel ? ()=>playerName(Math.max(0,duel!.seatIndex)) : playerName });
  if(duel && playerCount>1){const i=Math.max(0,duel.seatIndex);controls.querySelector<HTMLElement>('.ability-cluster')?.style.setProperty('--identity', 'var(--player-'+(i+1)+')');const chip=controls.querySelector('.pod-identity');if(chip?.firstChild)chip.firstChild.textContent='P'+(i+1)+' ';}
}
function clearRaceInput() { race?.clearCommands(); input.clear(); clock.reset(); }
/** Human seats that vote on Results: every human driver of the session or championship. */
function ballotSeats(): { player: number; name: string }[] {
  if (activeTour) return activeTour.drivers.flatMap((d, player) => d.controller === 'computer' ? [] : [{ player, name: d.name }]);
  return Array.from({ length: humans() }, (_, player) => ({ player, name: driverName(player) }));
}
function ballotActive() {
  if (phase !== 'results' || duel || sessionOptions.mode === 'tutorial' || activeChallenge || ballotSeats().length < 2) return false;
  return activeTour ? activeTour.state.results.length === activeTour.state.rounds.length : sessionOptions.mode === 'multiplayer';
}
function ballotView() {
  const tour = !!activeTour;
  return ballotMarkup({ seats: ballotSeats().map(s => ({ ...s, name: escapeHtml(s.name) })), votes: ballot, heading: tour ? 'Play the championship again?' : 'Next race?',
    options: tour ? [{ vote: 'same', label: 'Replay championship' }, { vote: 'home', label: 'Home' }] : [{ vote: 'same', label: 'Race again' }, { vote: 'redraw', label: 'New lines' }, { vote: 'home', label: 'Home' }] });
}
/** Same schedule, drivers, paints and laps; zero points and fresh drawings every round. */
function replayTournament() {
  if (!activeTour) return;
  const { rounds, seats, laps, identity } = activeTour.state;
  activeTour = { ...activeTour, state: createSeries(rounds, seats, laps, 'local', identity), ...(activeTour.challengeId ? { challengeEligible: true } : {}) }; challengeAttemptComplete = false; persistTour(); beginTourRound();
}
function castVote(seat: number, vote: string | undefined) {
  const seats = ballotSeats(), allowed = activeTour ? ['same', 'home'] : ['same', 'redraw', 'home'];
  if (!Number.isInteger(seat) || seat < 0 || seat >= seats.length || !vote || !allowed.includes(vote)) return;
  ballot = seats.map((_, i) => i === seat ? vote as BallotChoice : ballot[i] ?? null);
  const outcome = resolveBallot(ballot);
  if (outcome === 'pending') { renderPanel(); panel.querySelector<HTMLElement>(`[data-action="vote"][data-seat="${seat}"][data-vote="${vote}"]`)?.focus(); return; }
  ballot = [];
  if (outcome === 'home') goHome();
  else if (activeTour) replayTournament();
  else if (outcome === 'same') { if (!audio.muted) audio.unlock(); enterReady(); }
  else newSession(playerCount);
}
/** Your own shortcut Hop lips, shown as a cue while racing: solo play and your own line online only (never other players' hidden lines). */
function hopCuePoint(next: Phase) {
  if (next !== 'racing' || !route || (humans() > 1 && !duel)) return null;
  const id = route.crossings?.find(c => c.activation === 'hop' && activeTrack.hopShortcuts?.some(h => h.crossings?.includes(c.id)))?.id;
  const jump = id ? activeTrack.jumps?.find(j => j.id === id) : undefined;
  return jump ? { x: jump.from.x, z: jump.from.z } : null;
}
function setPhase(next: Phase) {
  // A press that began on the previous screen cannot activate anything on this one (src/input/press-context.ts).
  if (next !== phase) pressTracker.nextScreen();
  benchmark?.phase(next === 'racing'); if (next === 'welcome') benchmark?.homeShown();
  world?.showHopCue(hopCuePoint(next));
  if (next === 'results' && phase !== 'results') ballot = [];
  // Race-scoped rendering sample (B28b): begun by each fresh race (startRace, a new online round), kept across Pause
  // and Resume, ended here at Results.
  const inRace = (p: Phase) => p === 'countdown' || p === 'racing' || p === 'paused' || p === 'coaching';
  if (next === 'results' && inRace(phase)) { const sample = world?.endRaceSample(); if (sample) { raceGraphics[duel ? 'online' : 'local'] = { ...sample, online: !!duel, circuitName: activeTrack.name, cars: playerCount, choice: graphicsChoice, renderer: activeRenderer, at: new Date().toISOString() }; saveRaceGraphics();
    benchmark?.raceEnded({ circuitId: activeCircuit.id, circuitName: activeTrack.name, mode: duel ? 'online' : sessionOptions.mode, laps: lapCount, cars: playerCount, camera: raceCameraChoice, orientation: innerWidth >= innerHeight ? 'landscape' : 'portrait', choice: graphicsChoice, renderer: activeRenderer }, sample); } }
  if (next === 'drawing') strokeCompiler.prepare(activeTrack);
  else if (phase === 'drawing') strokeCompiler.close();
  // Coaching is a frozen race: it keeps the racing layout and is marked separately for the coach styles.
  if (arrivesHome(heroIndex === null ? null : phase, next)) showHero();
  if (next !== 'drawing') world?.showContinueHandle(null);
  world?.setSamplePhase(next);
  phase = next; playground.dataset.phase = phase === 'coaching' ? 'racing' : phase; playground.dataset.coaching = String(phase === 'coaching'); playground.dataset.players = String(humans()); playground.dataset.mode=sessionOptions.mode; playground.dataset.tournament = String(!!activeTour);
  staleBuild.phaseChanged();
  const layout = phaseLayout(phase);
  if (!layout.ghostAllowed) world?.setGhost(null);
  if (!layout.driveAudio) audio.mix({ active: false, speed: 0, slip: 0, sand: 0 });
  if (layout.silence) audio.silence();
  audio.setMenuMusic(layout.menuMusic);
  hud.hidden = !layout.hudVisible;
  controls.querySelectorAll<HTMLButtonElement>('.ability-control').forEach(pad => { pad.hidden = !layout.padVisible(pad.dataset.ability as Ability); pad.disabled = layout.padsDisabled; });
  pauseButton.hidden = !layout.pauseVisible; countdownElement.hidden = !layout.countdownVisible; diagnosticSection.hidden = !layout.diagnosticsVisible;
  raceProgress.hidden = !layout.progressVisible; panel.hidden = !layout.panelVisible;
  labels.forEach(label => { label.hidden = playerCount === 1 || Number(label.dataset.car) >= playerCount || !layout.labelsVisible; });
  world?.showStart(layout.startGateVisible); world?.setLayout(layout.sceneLayout);
  updateCanvasLabel(); renderPanel(); updateHud(); renderCoach();
}
/** Writes the phase panel. Phases without a panel of their own keep the previous content (hidden). */
function renderPanel(message?: string) {
  const displayedCount = phase === 'setup' ? setupCount : playerCount;
  document.querySelector('#mode-label')!.textContent = duel ? 'PRIVATE DUEL' : modeLabel(sessionOptions.mode, displayedCount);
  const html = panelMarkup(message);
  const home = ['collection', 'challenges', 'tutorial-intro', 'tour-intro', 'ready', 'paused'].includes(phase)
    || (phase === 'results' && !ballotActive()) ? menuHomeButton('panel-home') : '';
  if (html !== null) panel.innerHTML = home+html+(phase==='results'&&sessionOptions.mode!=='tutorial'?((activeChallenge ? challengeResults(activeChallenge, challengeAttemptComplete, challengeTracker?.vessels ?? 0, practiceTurns.size > 0 || activeTour?.challengeEligible === false, !!activeTour && activeTour.state.results.length === activeTour.state.rounds.length) : '')+'<div class="collection-results">'+(resultAwards.length?'<p role="status">'+resultAwards.map(escapeHtml).join(' · ')+'</p>':'')+'<button class="text-button" data-action="collection">Collection ↗</button><button class="text-button" data-action="challenges">Challenges ↗</button></div>'):'');
  if ((phase === 'drawing' || phase === 'preview') && duel)
    duel.mountDrawingClock(panel.querySelector('.private-planning-guide'));
}
function panelMarkup(message?: string): string | null {
  switch (phase) {
    case 'collection':return collectionPanel(collection.state,collection.persistent);
    case 'challenges': return challengesPanel(challenges.state, challenges.persistent);
    case 'tutorial-intro': return tutorialIntroPanel();
    case 'welcome': return welcomePanel({ tagline: theme.branding.tagline, savedTour: savedTourSummary(), incompatibleTour: incompatibleTournament(), rejoinCode: latestHeldSeat()?.code });
    case 'setup': return raceSetupMarkup(preferences, setupCount, tourSetup, sessionOptions, preferences.ghost !== false,collection.state);
    case 'tour-intro': return activeTour ? tourIntroPanel({ roundIndex, roundNames: activeTour.state.rounds.map(r => findCircuit(r.circuitId).track.name), trackName: activeTrack.name, tagline: activeCircuit.tagline, playerCount, lapCount, saveFailed: tourSaveFailed }) : null;
    case 'tour-exit': return tourExitPanel();
    case 'tour-replace': return tourReplacePanel();
    case 'tour-resume': return tourDiscardPanel();
    case 'handoff': return handoffPanel({ confirmedCount: confirmedRoutes.length, playerCount, turn, playerName });
    case 'drawing': case 'preview': return planningPanel({ preview: phase === 'preview', playerCount, turn, playerName, humans, inTour: !!activeTour, privateDuel: !!duel, tutorial: sessionOptions.mode === 'tutorial', message, note: phase === 'preview' ? planningNote : undefined, sector: drawing.sectorView(phase === 'drawing') });
    case 'ready': return readyPanel({ playerCount, lapCount, readyPlayers, ghostSeconds: CONTACT_RULES.ghostStartSeconds, playerName });
    case 'paused': return pausedPanel({ soundOn: !audio.muted, status: pauseStatus(), counted: !!cupRun?.locked || !!cupReplay });
    case 'results':
      if (activeTour) return tournamentResultsMarkup(activeTour, roundIndex, ballotActive() ? ballotView() : undefined) + (tourSaveFailed ? '<p class="save-status">Progress could not be saved. Keep this page open.</p>' : '');
      if (!race) return null;
      if (cupRun || cupReplay) return cupResultsPanel();
      if (sessionOptions.mode === 'tutorial') return tutorialCompletePanel(race.racers[0].state.finishTime ?? undefined);
      return playerCount === 1
        ? timeTrialResultsPanel({ state: race.racers[0].state, lapCount, driver: playerName(0), trackName: activeTrack.name, personalBest: personalLap?.duration, newRecord: sessionLapRecord })
        : raceResultsPanel({ standings: race.standings(), lapTimes: race.racers.map(r => r.state.lapTimes), playerName, cpuTag, trackName: activeTrack.name, lapCount, ballot: ballotActive() ? ballotView() : undefined });
    case 'error': return errorPanel(message);
    default: return null;
  }
}

function newSession(count: number) {
  clearRaceInput();practiceTurns.clear();resultAwards=[]; playerCount = racerCount(sessionOptions.mode,count); turn = 0; confirmedRoutes = []; readyPlayers = []; race = null;
  best = bestTimes.get(bestKey()) ?? null;
  renderControls(); world.setPlayers(playerCount); applyDriverPresentation(); beginDrawing();
}
function beginDrawing() {
  practiceTurns.delete(turn);
  clearRaceInput(); race = null; route = null; drawingTrim = undefined; strokeCompiler.cancel();
  const authored = phoneDrawingSectors[activeTrack.id];
  const mode = preferences.drawingMode ?? 'auto';
  const count = mode === 'sectors' ? authored ?? 2 : mode === 'auto' && phoneSizedTouchScreen() ? authored ?? 1 : 1;
  drawing = new DrawingSession(activeTrack, count > 1 && sessionOptions.mode !== 'tutorial' ? count : 1, turn, drawingSettings);
  world.showContinueHandle(null); world.setDrawingFocus(null, false);
  world.setPlanningPlayer(playerCount > 1 ? turn : null); world.showVehicles(-1, playerCount);
  world.vehicles.forEach(vehicle => vehicle.clearEffects());
  planningNote = undefined; world.drawLine(null); world.showError(); world.vehicles[turn].update(startPose()); notice.textContent = ''; setPhase('drawing');
}
function usePractice(jumpBranch: boolean | string = false, seconds = 7) {
  if (phase !== 'drawing') return;
  practiceTurns.add(turn);
  if (activeTour?.challengeId) { activeTour.challengeEligible = false; persistTour(); }
  const result = compileRoute(createPracticeSamples(activeTrack, seconds, jumpBranch), activeTrack);
  if (result.ok) showPreview(result.route, result.drawing);
}
/** The accepted line, with any crash stretches marked. Nothing here blocks racing it. */
function showPreview(compiled: CompiledRoute, trim?: DrawingTrim) {
  world.showContinueHandle(null);
  route = compiled; drawingTrim = trim; world.drawLine(route, drawingTrim);
  const hazards = compiled.hazards ?? [], ramps = rampWarnings(compiled, activeTrack);
  const notes: string[] = [];
  if (hazards.length) {
    const first = hazards[0], section = compiled.points.filter(p => p.distance >= first.from && p.distance <= Math.min(first.to, compiled.length));
    world.showError(sampleRoute(compiled, first.from), section.length > 1 ? section : undefined);
    notes.push(`Your line hits a wall or leaves the road in ${hazards.length === 1 ? 'one place' : `${hazards.length} places`}. The car will crash there and restart just past it.`);
  } else world.showError();
  world.showRampWarnings(ramps.map(w => w.point));
  const rampOnly = ramps.filter(w => w.kind === 'ramp'), hops = ramps.filter(w => w.kind === 'hop');
  if (rampOnly.length) notes.push(`${rampOnly.length === 1 ? 'One ramp' : `${rampOnly.length} ramps`} may need more speed: draw faster before the ringed ${rampOnly.length === 1 ? 'ramp' : 'ramps'} or the car can fall short into the water.`);
  if (hops.length) notes.push('The support-ship shortcut needs a faster line: draw faster up to the ringed Hop, then press Hop just before the edge.');
  planningNote = notes.length ? notes.join(' ') : undefined;
  setPhase('preview');
}
function confirmRoute() {
  if (!route) return;
  if(duel){duel.lock(drawing.samples);return;}
  if(cupRun&&!cupRun.locked){lockCupRun();return;}
  world.showError();
  confirmedRoutes[turn] = route;
  if (humans()===1) { if(sessionOptions.mode==='solo-race'){try{confirmedRoutes=[route,...[0,1,2].map(i=>computerRoute(activeTrack,sessionOptions.difficulty,i,sessionOptions.seed+roundIndex))];}catch(error){renderPanel(error instanceof Error?error.message:'Computer plans could not start.');return;}} startRace(); return; }
  route = null; drawing = new DrawingSession(activeTrack, 0, turn, drawingSettings); world.drawLine(null); notice.textContent = '';
  if (turn + 1 < humans()) { turn++; world.showVehicles(-1, playerCount); setPhase('handoff'); }
  else enterReady();
}
function showRaceLines() {
  if (duel || sessionOptions.mode === 'multiplayer') world.drawLine(null);
  else if (confirmedRoutes.length === playerCount) world.drawRaceLines(confirmedRoutes.slice(0, 1));
}
function enterReady() {
  clearRaceInput(); race = null; readyPlayers = Array(humans()).fill(false); previousPoses = [];
  world.showVehicles(null, playerCount); showRaceLines(); setPhase('ready'); updateVehicles(1);
}
function startRace(resume = false) {
  if (confirmedRoutes.length !== playerCount) return;
  if (!resume && sessionOptions.mode === 'tutorial') tutorial = freshTutorial();
  if (!resume) {
    challengeAttemptComplete = false;
    challengeTracker = activeChallenge && activeChallenge !== 'frontier-champion' ? new ChallengeLapTracker(activeChallenge, { trackId: activeTrack.id, mode: sessionOptions.mode, laps: lapCount, human: true, source: practiceTurns.size ? 'practice' : 'live' }, confirmedRoutes[0]) : null;
  }
  if (!resume) { resultAwards=[];sessionLapRecord=false; recorder=sessionOptions.mode==='time-trial'&&!cupRun&&!cupReplay?new LapRecorder(lapRecordKey(activeTrack)):null;activeGhost=cupRun||cupReplay?null:personalLap;world.setGhost(null); race = new LocalRace(confirmedRoutes, activeTrack, lapCount, activeTour ? roundIndex % playerCount : 0); recorder?.sample(race.racers[0].state); previousPoses = []; rechargeAnnounced = Array(playerCount).fill(true); world.vehicles.forEach(vehicle => vehicle.clearEffects()); }
  // A fresh race (including Restart from Pause) starts a new rendering sample; Resume keeps the current one.
  if (!resume) { world.beginRaceSample(false, 'countdown'); benchmark?.raceStarted(); }
  clearRaceInput(); resuming = resume; countdownRemaining = 3; countdownBeat = 3;
  countdownElement.dataset.lights = '0';
  world.showVehicles(null, playerCount); showRaceLines();
  setPhase('countdown'); updateVehicles(1); audio.cue('countdown');
}
function pauseRace(reason='user') { if(duel){if(reason==='user' && phase==='racing')duel.pause();return;} if (phase !== 'racing' && phase !== 'countdown' && phase !== 'coaching') return;pauseReason=reason; clearRaceInput(); setPhase('paused'); }
function goHome(force = false) {
  if(duel){duel.leave();return;}
  if(cupRun||cupReplay){leaveCupRace(undefined, phase==='paused'||phase==='results');return;}
  if (activeTour && activeTour.state.results.length < activeTour.state.rounds.length && !force) { exitReturn = phase === 'racing' || phase === 'countdown' ? 'paused' : phase; cancelStroke(); clearRaceInput(); persistTour(); setPhase('tour-exit'); return; }
  if (activeTour && activeTour.state.results.length === activeTour.state.rounds.length) { savedTour = null; discardTournament(); }
  activeTour = null; exitTutorial(); leaveChallenge();
  cancelStroke(); clearRaceInput(); playerCount = 1; turn = 0; route = null; race = null; confirmedRoutes = []; readyPlayers = [];
  renderControls(); world.setPlayers(1); applyDriverPresentation(); world.setPlanningPlayer(null); world.drawLine(null); world.showError(); world.vehicle.update(startPose()); notice.textContent = ''; setPhase('welcome');
}
function activate(player: number, ability: Ability = 'thrust') {
  if(player<0||player>=humans())return;
  if(duel){if(phase==='racing'||phase==='countdown')duel.press(ability);return;}
  if (phase === 'ready' && ability === 'thrust') { readyPlayers[player] = true; renderPanel(); updateHud(); if (readyPlayers.every(Boolean)) { if (!audio.muted) audio.unlock(); startRace(); } }
  else if (phase === 'coaching' && race && tutorial && answerPrompt(tutorial, ability, race.racers[player].state.time)) {
    // The frozen race resumes with the requested ability; the other pad is ignored until then.
    // One fixed step runs now so the command fires even if the next frame is interrupted.
    clock.reset(); setPhase('racing');
    if (ability === 'hop') race.pressHop(player); else race.pressThrust(player);
    previousPoses = race.racers.map(racer => ({ ...racer.state.position, heading: racer.state.heading, y: racer.state.elevation })); race.step();
    showNotice(ability === 'thrust' ? TUTORIAL_COPY.afterThrust : TUTORIAL_COPY.afterHop, 3);
  }
  else if (phase === 'racing') {
    if (cupReplay) return;
    if (cupRun && race && !cupRun.presses.some(p => p.tick === race!.tick && p.ability === ability)) cupRun.presses.push({ tick: race.tick, ability });
    if (ability === 'hop') race?.pressHop(player); else race?.pressThrust(player);
  }
}
function showNotice(message: string, seconds = 1.7) { notice.textContent = message; noticeUntil = performance.now() + seconds * 1000; }
function updateHud() {
  const session=duel && remote ? {racers:remote.cars.map(state=>({state})),standings:()=>remote!.order,time:remote.tick*RULES.dt,ghostStartRemaining:Math.max(0,CONTACT_RULES.ghostStartSeconds-remote.tick*RULES.dt)} : race;
  renderHud({ phase, race:session, ownSeat:duel?Math.max(0,duel.seatIndex):undefined, mode: sessionOptions.mode, playerCount, lapCount, trackLength: activeTrack.length,
    tourLabel: activeTour ? `ROUND ${roundIndex + 1}/${activeTour.state.rounds.length} · ${activeTrack.name.toUpperCase()}` : '',
    personalBest: personalLap?.duration, readyPlayers, driverName, hud, controls, raceProgress });
}
/** Corner brackets around your own car in a Private Race, sized from its projected length, kept inside the course area. */
function placeOwnBracket(own: RaceFrame['cars'][number] | undefined) {
  const seat = duel?.seatIndex ?? -1, visible = !!own && seat >= 0 && ['countdown', 'racing'].includes(phase) && !own.finished && own.time >= own.recoveringUntil && !own.recoveryWaiting;
  ownBracket.hidden = !visible;
  if (!visible) return;
  const pose = world.vehicles[seat]?.root.position, heading = own!.heading, half = activeTrack.carLength / 2;
  const centre = pose ? { x: pose.x, y: pose.y, z: pose.z } : { x: own!.position.x, y: own!.elevation, z: own!.position.z };
  const nose = world.project({ x: centre.x + Math.sin(heading) * half, y: centre.y, z: centre.z + Math.cos(heading) * half });
  const tail = world.project({ x: centre.x - Math.sin(heading) * half, y: centre.y, z: centre.z - Math.cos(heading) * half });
  const middle = world.project(centre), size = clamp(Math.hypot(nose.x - tail.x, nose.y - tail.y) * 1.5, 30, 90);
  const safe = document.querySelector('#course-space')!.getBoundingClientRect();
  ownBracket.style.setProperty('--size', `${size}px`);
  ownBracket.style.left = `${clamp(middle.x, safe.left + size / 2, safe.right - size / 2)}px`; ownBracket.style.top = `${clamp(middle.y, safe.top + size / 2, safe.bottom - size / 2)}px`;
}
function updateVehicles(alpha: number) {
  const rotation = activeTour ? roundIndex % playerCount : 0;
  if (!remote && playerCount > 1 && !race && (!previewGrid || previewGrid.routes !== confirmedRoutes || previewGrid.poses.length !== confirmedRoutes.length || previewGrid.track !== activeTrack || previewGrid.rotation !== rotation)) {
    previewGrid = { routes: confirmedRoutes, track: activeTrack, rotation, poses: startingGrid(activeTrack, confirmedRoutes, rotation) };
  }
  const grid = !remote && playerCount > 1 && !race ? previewGrid!.poses : null;
  const chipAnchors: { car: number; anchor: GridLabelAnchor }[] = [];
  const drawn=shown??remote, carCount=drawn?.cars.length??confirmedRoutes.length;
  for(let i=0;i<carCount;i++) {
    const line=confirmedRoutes[i];
    const s = drawn?.cars[i] ?? race?.racers[i].state, previous = drawn ? undefined : previousPoses[i];
    const pose = s ? {
      x: previous && !s.finished ? lerp(previous.x, s.position.x, alpha) : s.position.x,
      z: previous && !s.finished ? lerp(previous.z, s.position.z, alpha) : s.position.z,
      y: previous && !s.finished ? lerp(previous.y, s.elevation, alpha) : s.elevation,
      airborne: s.movement === 'airborne',
      alignToSurface:!!(activeTrack.terrain||activeTrack.sections),
      tyreSurfaceAt:activeTrack.terrain?(x:number,z:number)=>supported({x,z},activeTrack)?world.groundSurface?.height(x,z)??snowSurfaceHeight({x,z},activeTrack):undefined:undefined,
      renderedSurface:activeTrack.terrain?world.groundSurface:undefined,
      hopAge: s.flightOrigin === 'hop' ? s.time - s.flightStartedAt : undefined,
      supportY: supported(s.position, activeTrack) ? groundHeight(s.position, activeTrack) : undefined,
      surfaceAt: (x: number, z: number) => supported({...s.position,x,z}, activeTrack) ? groundHeight({...s.position,x,z}, activeTrack) : undefined,
      shadowY: activeTrack.sections||activeTrack.terrain ? supportBelow(s.position,s.elevation,activeTrack)??-2.6 : supported(s.position, activeTrack) ? groundHeight(s.position,activeTrack) : FLIGHT_RULES.waterHeight,
      pitch: s.movement === 'airborne' ? clamp(Math.atan2(s.verticalVelocity, Math.max(12, s.speed)), -(s.flightOrigin === 'hop' ? hopEffects.maxBodyPitch : 0.25), s.flightOrigin === 'hop' ? hopEffects.maxBodyPitch : 0.25) : (() => { if(activeTrack.terrain){const dx=Math.sin(s.heading),dz=Math.cos(s.heading);return Math.atan((groundHeight({x:s.position.x+dx,z:s.position.z+dz},activeTrack)-groundHeight({x:s.position.x-dx,z:s.position.z-dz},activeTrack))/2);}if(activeTrack.sections)return Math.atan(roadGrade(activeTrack,s.position.courseProgress??0));const j = rampAt(s.position, activeTrack); return j ? Math.atan(j.lipHeight / j.rampLength) * (Math.sin(s.heading) * j.forward.x + Math.cos(s.heading) * j.forward.z) : 0; })(),
      heading: previous && !s.finished ? previous.heading + angleDelta(previous.heading, s.heading) * alpha : s.heading,
    } : grid ? grid[i] : sampleRoute(line, 0);
    const absent = !!s && (playerCount > 1 && s.finished || s.time < s.recoveringUntil || s.recoveryWaiting);
    world.vehicles[i].setEnabled(!absent); if (playerCount > 1) labels[i].hidden = absent || !(['ready', 'countdown'].includes(phase) || phase === 'racing' && (humans() > 1 || !!duel) && (s?.time ?? 0) < RACE_CHIP_SECONDS);
    world.vehicles[i].update(pose, s?.finished ? 0 : s?.speed, !!s && !s.finished && s.time < s.thrustUntil, s?.time, s&&activeTrack.surface?Math.max(.12,s.sandAmount):s?.sandAmount, s?.drifting, s?.steeringRate, s?.acceleration);
    if (playerCount > 1 && !labels[i].hidden) {
      const back = activeTrack.carLength / 2, tail = { x: pose.x - Math.sin(pose.heading) * back, z: pose.z - Math.cos(pose.heading) * back, y: 'y' in pose ? pose.y : undefined };
      chipAnchors.push({ car: i, anchor: { car: world.project(pose), tail: world.project(tail) } });
    }
  }
  placeOwnBracket(drawn && duel ? drawn.cars[duel.seatIndex] : undefined);
  if (chipAnchors.length) {
    const safe = document.querySelector('#course-space')!.getBoundingClientRect();
    gridLabelPositions(chipAnchors.map(c => c.anchor)).forEach((p, k) => {
      const label = labels[chipAnchors[k].car];
      label.style.left = `${clamp(p.x, safe.left + 8, safe.right - 8)}px`; label.style.top = `${clamp(p.y, safe.top + 8, safe.bottom - 8)}px`;
    });
  }
}

/** A Home press made while the scene was still loading (carried out when it is ready). */
let heldAction: HTMLElement | undefined;
app.addEventListener('click', e => {
  const target = (e.target as HTMLElement).closest<HTMLElement>('[data-action]') ?? undefined;
  if (!world && phase !== 'error') {
    if (!target) return;
    heldAction?.removeAttribute('aria-busy'); heldAction = target; target.setAttribute('aria-busy', 'true'); playground.dataset.waiting = 'true';
    return;
  }
  runAction(target);
});
function releaseHeldAction() {
  const target = heldAction; heldAction = undefined; delete playground.dataset.waiting;
  if (!target) return;
  target.removeAttribute('aria-busy');
  // The panel may have been rewritten since: act on the same control (same data attributes) if it is still shown.
  const same = target.isConnected ? target : [...app.querySelectorAll<HTMLElement>('[data-action]')].find(el => el.textContent === target.textContent && Object.keys(target.dataset).every(k => el.dataset[k] === target.dataset[k]));
  if (same && !same.closest('[hidden]')) runAction(same);
}
function runAction(target: HTMLElement | undefined) {
  const action = target?.dataset.action;
  if(action==='private-duel'){void openDuel();return;}
  if(action==='rejoin-duel'&&phase==='welcome'){void openDuel({code:target?.dataset.room,rejoinOnly:true});return;}
  if(action==='weekend-cup'){void openCup();return;}
  if(action==='cup-back'){leaveCupRace();return;}
  if (action === 'tutorial') startTutorial();
  if (action === 'tutorial-draw' && phase === 'tutorial-intro') newSession(1);
  if (action === 'tutorial-example') usePractice(false);
  if (action === 'play') exitTutorial();
  if (action === 'play' || action === 'time-trial') { sessionOptions.mode=action==='play'?'solo-race':'time-trial';sessionOptions.seed=Math.floor(Math.random()*0x7fffffff);setupCount = 1;refreshLap(); applyDriverPresentation(); setPhase('setup'); }
  if (action === 'friends') { wakeDuelServer(); sessionOptions.mode='multiplayer';setupCount = 2; applyDriverPresentation(); setPhase('setup'); }
  if (action === 'circuit' && phase === 'setup') selectCircuit(target!.dataset.circuit!);
  if (action === 'random-circuit' && phase === 'setup' && !tourSetup.enabled && sessionOptions.mode !== 'time-trial') {
    const circuit = pickRandomCircuit(circuits, activeCircuit.id, c => c.id);
    if (circuit) {
      selectCircuit(circuit.id);
      panel.querySelector<HTMLButtonElement>('[data-action="random-circuit"]')?.focus({ preventScroll: true });
    }
  }
  if(action==='difficulty'&&phase==='setup'){sessionOptions.difficulty=target!.dataset.difficulty as SessionOptions['difficulty'];refreshSetup();}
  if (action === 'drawing-mode' && phase === 'setup') {
    const mode = target?.dataset.mode;
    if (mode === 'auto' || mode === 'sectors' || mode === 'whole') {
      preferences.drawingMode = mode;
      saveSettings();
      refreshSetup(`[data-mode="${mode}"]`);
    }
  }
  if(action==='ghost-toggle'&&phase==='setup'){preferences.ghost=preferences.ghost===false;saveSettings();refreshSetup();}
  if (action === 'settings' && ['welcome', 'setup'].includes(phase)) openSettings();
  if (action === 'close-settings') closeSettings();
  if (action === 'sound') toggleSound();
  if ((action === 'bench-export' || action === 'bench-clear') && settingsDialog.open && benchmark) {
    const note = document.querySelector('#bench-note');
    if (action === 'bench-clear') { benchmark.clear(); if (note) note.textContent = 'Cleared. Force-quit and reopen the app to start the next run.'; }
    else void benchmark.exportShare().catch(() => { if (note) note.textContent = 'Export failed. Try again.'; });
  }
  if (action === 'duel-tips') { CoachCards.reset(); const note = document.querySelector('#duel-tips-note'); if (note) note.textContent = 'Tips will show on your next Private Race.'; }
  if (action === 'race-camera' && settingsDialog.open && (target!.dataset.camera === 'follow' || target!.dataset.camera === 'course')) { raceCameraChoice = target!.dataset.camera; saveRaceCamera(); refreshSettings(`[data-camera="${raceCameraChoice}"]`); return; }
  if (action === 'race-zoom-reset' && settingsDialog.open) { raceZoom = 1; saveRaceCamera(); refreshSettings('[data-action="race-zoom-reset"]'); showNotice('Race zoom reset.'); return; }
  if (action === 'graphics' && settingsDialog.open && isGraphicsChoice(target!.dataset.graphics)) { graphicsChoice = target!.dataset.graphics; graphicsPreference.choice = graphicsChoice; saveGraphicsPreference(graphicsPreference); world.setGraphics(graphicsChoice); refreshSettings(`[data-graphics="${graphicsChoice}"]`); }
  // A different backend needs a new engine: save and reload. Settings opens only on Home and race setup, so no race is lost.
  if (action === 'renderer' && settingsDialog.open && isRendererChoice(target!.dataset.renderer) && target!.dataset.renderer !== graphicsPreference.renderer) { graphicsPreference.renderer = target!.dataset.renderer; saveGraphicsPreference(graphicsPreference); const url = new URL(location.href); url.searchParams.delete('renderer'); location.replace(url); }
  if(action==='collection'&&['welcome','setup','results'].includes(phase)){collectionReturn=phase;clearRaceInput();setPhase('collection');}
  if(action==='collection-back'&&phase==='collection')setPhase(collectionReturn);
  if (action === 'challenges' && ['welcome', 'collection', 'results'].includes(phase)) { challengesReturn = phase; clearRaceInput(); setPhase('challenges'); }
  if (action === 'challenges-back' && phase === 'challenges') setPhase(challengesReturn);
  if (action === 'challenge-start' && phase === 'challenges') { const challenge = findChallenge(target!.dataset.challenge); if (challenge) launchChallenge(challenge.id); }
  if(action==='tour-cup'||action==='collection-cup'){
   const cup=CUPS.find(c=>c.id===target!.dataset.cup);if(cup&&cup.rounds.every(id=>circuits.some(v=>v.id===id))){if(activeChallenge){activeTour=null;leaveChallenge();}tourSetup.enabled=true;tourSetup.custom=false;tourSetup.preset=cup.id;if(phase==='collection'){activeTour=null;if(sessionOptions.mode!=='multiplayer'){sessionOptions.mode='solo-race';setupCount=1;}setPhase('setup');}else refreshSetup();}
  }
  if (action === 'format-single') { tourSetup.enabled = false; refreshSetup(); }
  if (action === 'format-tournament') { tourSetup.enabled = true; refreshSetup(); }
  if (action === 'tour-full' || action === 'tour-custom') { tourSetup.preset=undefined;tourSetup.custom = action === 'tour-custom'; refreshSetup(); }
  if (action === 'round-up' || action === 'round-down') {
    const index = Number(target!.dataset.round), to = index + (action === 'round-up' ? -1 : 1);
    if (to >= 0 && to < tourSetup.schedule.length) { [tourSetup.schedule[index], tourSetup.schedule[to]] = [tourSetup.schedule[to], tourSetup.schedule[index]]; refreshSetup(`[data-round="${to}"][data-action="${action}"]`); }
  }
  if (action === 'tour-draw' && activeTour) newSession(activeTour.state.seats.length);
  if (action === 'tour-next' && activeTour && activeTour.state.results.length > roundIndex) beginTourRound();
  if (action === 'tour-resume') resumeTournament();
  if (action === 'tour-again' && activeTour) replayTournament();
  if (action === 'vote' && ballotActive()) castVote(Number(target!.dataset.seat), target!.dataset.vote);
  if (action === 'tour-discard') setPhase('tour-resume');
  if (action === 'tour-discard-cancel') setPhase('welcome');
  if (action === 'tour-discard-confirm') { savedTour = null; discardTournament(); setPhase('welcome'); }
  if (action === 'tour-save-exit') { persistTour(); goHome(true); }
  if (action === 'tour-continue') setPhase(exitReturn);
  if (action === 'tour-replace-confirm') { discardTournament(); savedTour = null; startTournament(); }
  if (action === 'tour-back-setup') { if (activeChallenge) { leaveChallenge(); setPhase('challenges'); } else setPhase('setup'); }
  if (action === 'player-count'  && phase === 'setup') { setupCount = Number(target!.dataset.count); refreshSetup(`[data-count="${setupCount}"]`); }
  if (action === 'lap-count' && phase === 'setup') { lapCount = Number(target!.dataset.laps); saveSettings(); refreshSetup(`[data-laps="${lapCount}"]`); }
  if (action === 'driver-paint' && phase === 'setup') {
    const index = Number(target!.dataset.driver);if(!paintUnlocked(target!.dataset.paint!,collection.state))return; preferences.drivers[index].paint = finishFor(target!.dataset.paint!).id;
    saveSettings(); applyDriverPresentation(); refreshSetup(`[data-driver="${index}"][data-paint="${preferences.drivers[index].paint}"]`);
  }
  if (action === 'start-session') { preferences.drivers.forEach((driver, i) => driver.name = cleanDriverName(driver.name, i)); saveSettings(); if (sessionOptions.mode!=='time-trial' && tourSetup.enabled) { if (savedTour) setPhase('tour-replace'); else startTournament(); } else newSession(setupCount); }
  if (action === 'take-turn' && phase === 'handoff') beginDrawing();
  if (action === 'home') { closeSettings(); goHome(); }
  if (action === 'configure-race') { const count = challengeReturn?.setupCount ?? humans(); goHome(); setupCount = count; setPhase('setup'); }
  // A locked counted run (or a replay) cannot be redrawn or restarted.
  if ((cupRun?.locked || cupReplay) && ['redraw', 'redraw-all', 'retry'].includes(action ?? '')) return;
  if (action === 'redraw') { if (phase === 'results') newSession(playerCount); else beginDrawing(); }
  if (action === 'draw-whole' && drawing.overview && phase === 'drawing') {
    drawing.chooseWhole();
    renderPanel();
  }
  if (action === 'start-sector' && drawing.overview && phase === 'drawing') restartSector(0);
  if ((action === 'retry-sector' || action === 'previous-sector') && (phase === 'drawing' || phase === 'preview')) {
    restartSector(action === 'previous-sector' ? drawing.sectorIndex - 1 : drawing.sectorIndex);
  }
  if (action === 'undo-sector' && phase === 'drawing') undoSector();
  if (action === 'redraw-all') newSession(playerCount);
  if (action === 'confirm' && phase === 'preview') { if (!audio.muted) audio.unlock(); confirmRoute(); }
  if (action === 'retry') { if (!audio.muted) audio.unlock(); if (humans() > 1) enterReady(); else startRace(); }
  if (action === 'pause') pauseRace(); if (action === 'resume') { if (!audio.muted) audio.unlock(); startRace(true); } if (action === 'reload') location.reload();
  if (action === 'diagnostics') { closeSettings(); if (phase === 'racing' || phase === 'countdown') pauseRace(); cancelStroke(); clearRaceInput(); returnPhase = phase; ownership.clear(); setPhase('diagnostics'); updateDiagnostics(); }
  if (action === 'exit-diagnostics') { ownership.clear(); setPhase(returnPhase); }
  if (action === 'reset-diagnostics') { ownership.clear(); ownership = new PointerOwnership(); updateDiagnostics(); }
  if (action === 'copy-wake-lock') void copyWakeLockLog();
  if (action && !['pause', 'resume', 'confirm', 'sound'].includes(action)) {
    const back = ['home', 'redraw', 'redraw-all', 'configure-race', 'exit-diagnostics', 'tour-save-exit', 'tour-back-setup'].includes(action);
    audio.cue(back ? 'ui-back' : ['start-session', 'retry', 'tour-draw', 'tour-next', 'tour-resume', 'take-turn', 'tutorial-draw'].includes(action) ? 'ui-confirm' : 'ui-select');
  }
}

panel.addEventListener('input', event => {
  const input = event.target as HTMLInputElement;
  if (phase !== 'setup' || !input.matches('[data-driver-name]')) return;
  preferences.drivers[Number(input.dataset.driverName)].name = input.value;
  saveSettings();
});
panel.addEventListener('change', event => {
  const input = event.target as HTMLInputElement;
  if(phase==='setup'&&input.matches('[data-driver-badge]')){const i=Number(input.dataset.driverBadge);if(badgeChoices(collection.state).some(b=>b.id===input.value)){preferences.drivers[i].badge=input.value;saveSettings();refreshSetup();}}
  if (phase === 'setup' && input.matches('[data-schedule-count]')) { const n = Math.max(2, Math.min(12, Number(input.value))); tourSetup.schedule = Array.from({ length: n }, (_, i) => tourSetup.schedule[i] ?? circuits[i % circuits.length].id); refreshSetup('[data-schedule-count]'); return; }
  if (phase === 'setup' && input.matches('[data-schedule-index]')) { tourSetup.schedule[Number(input.dataset.scheduleIndex)] = findCircuit(input.value).id; return; }
  if (phase !== 'setup' || !input.matches('[data-driver-name]')) return;
  const index = Number(input.dataset.driverName);
  input.value = preferences.drivers[index].name = cleanDriverName(input.value, index); saveSettings();
});
/** Projects one pointer event into the drawing session (its own timestamp, coalesced events included). */
function appendSample(event: PointerEvent) {
  const point = world.groundPoint(event.clientX, event.clientY, drawing.last); if (point) drawing.add(point, event.timeStamp);
}
/**
 * CAM-03.4 / CAM-03.5: pinch on the race canvas (two fingers), the mouse wheel and +/- zoom the Follow camera. Touches
 * that start on Hop or Thrust belong to those controls (they never reach the canvas); a shared device has no pinch.
 */
const pinchPointers=new Map<number,{x:number;y:number}>();let pinchStart:{gap:number;span:number}|undefined;
const pinchGap=()=>{const [a,b]=[...pinchPointers.values()];return a&&b?Math.hypot(a.x-b.x,a.y-b.y):0;};
canvas.addEventListener('pointerdown',e=>{
  if(e.pointerType!=='touch'||!raceZoomable())return;
  pinchPointers.set(e.pointerId,{x:e.clientX,y:e.clientY});
  if(pinchPointers.size===2){pinchStart={gap:pinchGap(),span:raceSpan()};e.preventDefault();}
});
canvas.addEventListener('pointermove',e=>{
  if(!pinchPointers.has(e.pointerId))return;
  pinchPointers.set(e.pointerId,{x:e.clientX,y:e.clientY});
  if(pinchStart&&pinchPointers.size===2&&raceZoomable()){const gap=pinchGap();if(gap>0&&pinchStart.gap>0)setRaceSpan(pinchStart.span*pinchStart.gap/gap);e.preventDefault();}
});
for(const type of ['pointerup','pointercancel'] as const)canvas.addEventListener(type,e=>{
  if(!pinchPointers.delete(e.pointerId))return;
  if(pinchStart&&pinchPointers.size<2){pinchStart=undefined;saveRaceCamera();}
});
canvas.addEventListener('wheel',e=>{if(!raceZoomable())return;e.preventDefault();setRaceSpan(raceSpan()*Math.exp(Math.max(-200,Math.min(200,e.deltaY))*0.002));saveRaceCamera();},{passive:false});
window.addEventListener('keydown',e=>{
  if(!raceZoomable()||e.altKey||e.ctrlKey||e.metaKey||e.target instanceof HTMLInputElement||e.target instanceof HTMLTextAreaElement)return;
  const zoomIn=e.code==='Equal'||e.code==='NumpadAdd',zoomOut=e.code==='Minus'||e.code==='NumpadSubtract';
  if(!zoomIn&&!zoomOut)return;
  e.preventDefault();setRaceSpan(raceSpan()*(zoomIn?1/1.25:1.25));saveRaceCamera();
});
canvas.addEventListener('pointerdown', e => {
  if (phase !== 'drawing' || drawing.overview || drawing.drawing || cupRun?.locking || (e.pointerType === 'mouse' && e.button !== 0)) return;
  if (world.cameraMoving && !drawing.samples.length) { e.preventDefault(); return; }
  if (drawing.canContinue) {
    e.preventDefault();
    if (!continueStroke(e)) return;
    world.holdDrawingView();
    strokeCompiler.cancel();
    world.showError(); world.showContinueHandle(null);
    canvas.setPointerCapture(e.pointerId);
    return;
  }
  const point = world.groundPoint(e.clientX, e.clientY);
  if (!point || !drawing.begin(e.pointerId, point, e.timeStamp)) { world.showError(activeTrack.start); renderPanel('Start inside the outlined box by the finish line.'); return; }
  e.preventDefault(); strokeCompiler.cancel(); world.showError(); canvas.setPointerCapture(e.pointerId);
});
/**
 * A new touch continues an interrupted line or a sector at its glowing end, or a little behind it to retake the
 * last metres. The session picks up from the nearest sample on screen (src/drawing/session.ts).
 */
function continueStroke(e: PointerEvent) {
  let best = -1, bestPx = Infinity;
  for (const i of drawing.continueCandidates()) {
    const p = world.project(drawing.samples[i]), px = Math.hypot(p.x - e.clientX, p.y - e.clientY);
    if (px < bestPx - 0.5) { bestPx = px; best = i; }
  }
  if (best < 0 || bestPx > sectorDrawingAppearance.continueRadiusPx) { renderPanel('Touch the glowing end of your line to continue.'); return false; }
  const point = world.groundPoint(e.clientX, e.clientY, drawing.samples[best]);
  drawing.continueFrom(best, e.pointerId, e.timeStamp, point);
  return true;
}
canvas.addEventListener('pointermove', e => {
  if (phase !== 'drawing' || drawing.pointer !== e.pointerId) return;
  e.preventDefault(); const events = e.getCoalescedEvents?.() ?? []; for (const p of events) appendSample(p); appendSample(e);
});
canvas.addEventListener('pointerup', e => {
  if (drawing.pointer !== e.pointerId || phase !== 'drawing') return;
  const end = drawing.end(e.pointerId, world.groundPoint(e.clientX, e.clientY, drawing.last), e.timeStamp); if (canvas.hasPointerCapture(e.pointerId)) canvas.releasePointerCapture(e.pointerId);
  if (!end) return;
  if (end.kind === 'sector') { showDrawingContinuation(true, undefined, end.progress); return; }
  strokeCompiler.compile(end.request.samples, activeTrack, result => {
    const outcome = drawing.accept(end.request, result, end.progress);
    if (outcome.kind === 'stale') return;
    if (outcome.kind === 'preview') { showPreview(outcome.route, outcome.trim); return; }
    if (outcome.kind === 'sector') { showDrawingContinuation(true, undefined, outcome.progress); return; }
    world.showError(outcome.point, outcome.section);
    if (drawing.canContinue) showDrawingContinuation(false, outcome.message, outcome.progress); else renderPanel(outcome.message);
  });
});

function restartSector(index: number) {
  if (!drawing.restartSector(index)) return;
  strokeCompiler.cancel();
  route = null; drawingTrim = undefined; planningNote = undefined;
  if (phase === 'preview') setPhase('drawing');
  world.showError();
  if (drawing.samples.length) showDrawingContinuation(true, undefined, drawing.sectors[index].from);
  else {
    world.showContinueHandle(null);
    world.setDrawingFocus({ course: upcomingCourse(activeTrack, -12, Math.min(drawing.sectors[0].to + 22, sectorDrawingAppearance.courseAhead)), anchors: drawingStartBounds(activeTrack).corners, zoom: drawing.zoom }, true);
    renderPanel();
  }
}

/** Lights the continue handle and, in sector mode, fits the next part of the course. */
function showDrawingContinuation(move = true, message?: string, progress?: number) {
  const end = drawing.last; if (!end) return;
  if (drawing.sectorMode) {
    const covered = progress ?? drawing.measure();
    const index = drawing.sectorFor(covered);
    if (move) {
      const ahead = Math.min(sectorDrawingAppearance.courseAhead, Math.max(24, drawing.sectors[index].to - covered + 20));
      world.setDrawingFocus({ course: upcomingCourse(activeTrack, covered - 6, ahead), anchors: [end], zoom: drawing.zoom }, true);
    }
  }
  world.showContinueHandle(end);
  drawing.dirty = true; renderPanel(message);
}
function undoSector() {
  if (!drawing.sectorMode || drawing.drawing) return;
  strokeCompiler.cancel();
  const undone = drawing.undo();
  if (undone === 'restart') { restartSector(0); return; }
  if (undone === 'continue') { world.showError(); showDrawingContinuation(); }
}
function cancelStroke() {
  const result = drawing.cancel();
  if (result === 'restored') { if (phase === 'drawing') showDrawingContinuation(false); return; }
  if (result === 'cleared') { world.drawLine(null); if (phase === 'drawing') renderPanel('That drawing was interrupted. Start a fresh lap at the start line.'); }
}
// Only the drawing pointer's own cancel or capture loss ends its stroke; a second touch cannot (B18a follow-up 6).
const ownPointer = (e: PointerEvent) => { if (drawing.pointer === e.pointerId) cancelStroke(); };
canvas.addEventListener('pointercancel', ownPointer); canvas.addEventListener('lostpointercapture', ownPointer);
function interrupt() {
  if(cupRun&&!cupRun.locked&&!cupRun.locking&&(phase==='drawing'||phase==='preview')&&drawing.samples.length>=2)void cupRun.run.saveDraft(drawing.samples);
  const awaitingPreview = strokeCompiler.cancel();
  audio.silence(); pauseRace('app-interruption'); clearRaceInput(); ownership.clear(); pressTracker.clear(); updateDiagnostics(); cancelStroke();
  if (awaitingPreview && phase === 'drawing' && drawing.canContinue) showDrawingContinuation(false);
  if (phase === 'ready') { readyPlayers.fill(false); renderPanel(); updateHud(); }
}
window.addEventListener('blur', interrupt); document.addEventListener('visibilitychange', () => { if (document.hidden) interrupt(); });
let previousLandscape = innerWidth >= innerHeight;
window.addEventListener('resize', () => { const landscape=innerWidth>=innerHeight;if(landscape!==previousLandscape)interrupt();previousLandscape=landscape;applyUiScale();world?.resize(); });
coarsePointer.addEventListener?.('change', () => { applyUiScale(); world?.resize(); });
/** Screen-awake status on the Touch test screen (IOS-03.2); the copied log holds every recorded event. */
const wakeLockReport = document.querySelector<HTMLElement>('#wake-lock-report')!;
function updateWakeLockReport() { wakeLockReport.textContent = wakeLockLines(wakeLock.report(), __BUILD_ID__, 2).join('\n'); }
async function copyWakeLockLog() {
  const button = document.querySelector<HTMLElement>('[data-action="copy-wake-lock"]')!;
  try { await navigator.clipboard.writeText(wakeLockLines(wakeLock.report(), __BUILD_ID__).join('\n')); button.textContent = 'Copied'; } catch { button.textContent = 'Failed'; }
  setTimeout(() => { button.textContent = 'Copy log'; }, 2000);
}
wakeLock.onChange = updateWakeLockReport; updateWakeLockReport();
function updateDiagnostics() {
  updateWakeLockReport();
  document.querySelectorAll<HTMLButtonElement>('.diagnostic-pad').forEach((pad, i) => {
    pad.dataset.active = String(ownership.active(i) > 0); pad.querySelector('.pad-status')!.textContent = ownership.active(i) ? `${ownership.active(i)} TOUCH${ownership.active(i) > 1 ? 'ES' : ''} HELD` : 'READY';
    pad.querySelector('.pad-count')!.textContent = String(ownership.activations[i]); pad.querySelector('.pad-cancel')!.textContent = String(ownership.cancellations[i]);
  });
}
document.querySelectorAll<HTMLButtonElement>('.diagnostic-pad').forEach(pad => {
  pad.addEventListener('pointerdown', e => { e.preventDefault(); if (phase === 'diagnostics' && ownership.down(e.pointerId, Number(pad.dataset.player))) { pad.setPointerCapture(e.pointerId); updateDiagnostics(); } });
  for (const name of ['pointerup', 'pointercancel', 'lostpointercapture']) pad.addEventListener(name, e => { ownership.up((e as PointerEvent).pointerId, name !== 'pointerup'); updateDiagnostics(); });
});

/** Weekend Cup (src/cup/client.ts): the cup screens over Home; counted runs and replays use the local race. */
async function openCup(id?:string){
  if(cup){void cup.openCup(id);return;}
  if(openingCup||duel)return;
  openingCup=true;
  try{
    const { CupClient }=await import('./cup/client');
    cup=new CupClient({
      driver:{...preferences.drivers[0],name:cleanDriverName(preferences.drivers[0].name,0)},
      finishes:[...paintFinishes,...rewardPaintFinishes].filter(p=>paintUnlocked(p.id,collection.state)),
      circuits:circuits.map(c=>({id:c.id,name:c.track.name,art:c.artwork?assetUrl(c.artwork)+'?v='+circuitArtRevision:undefined})),
      saveDriver(driver){Object.assign(preferences.drivers[0],driver);saveSettings();},
      race(circuit,laps,run,resume){
        cupReplay=undefined;cupRun={run,presses:[],locked:false,finished:false,locking:false};
        prepareCupSession(circuit,laps);newSession(1);
        if(resume?.length)restoreCupDrawing(resume);
        startCupDrawClock(run.drawSeconds);
      },
      watch(circuit,laps,line,presses,name){
        const result=compileRoute(line,findCircuit(circuit).track);
        if(!result.ok){showNotice('That run could not be replayed.',4);cup?.reopen();return;}
        cupRun=undefined;cupReplay={presses,next:0,name};
        prepareCupSession(circuit,laps);
        clearRaceInput();playerCount=1;turn=0;confirmedRoutes=[result.route];readyPlayers=[];
        renderControls();world.setPlayers(1);applyDriverPresentation();startRace();showNotice(`Watching ${name}`,3);
      },
      home(){cup=undefined;cupRun=undefined;cupReplay=undefined;goHome(true);},
    });
    void cup.openCup(id);
  }catch{showNotice('Could not load Speed Cup. Please refresh.',5);}
  finally{openingCup=false;}
}
function prepareCupSession(circuit:string,laps:number){
  activeTour=null;exitTutorial();leaveChallenge();
  sessionOptions.mode='time-trial';
  if(activeCircuit.id!==circuit)loadCircuit(circuit,false);
  lapCount=laps;
}
/** The counted attempt: the line is locked with the server as the countdown starts (src/cup/client.ts). */
function lockCupRun(expiredLine?: readonly DrawSample[]){
  const counted=cupRun;
  if(!counted||counted.locking||!route)return;
  if(!expiredLine&&performance.now()>=cupDrawEnds){expireCupDrawing();return;}
  counted.locking=true;renderPanel('Locking your counted run…');
  counted.run.lock(expiredLine??drawing.samples).then(samples=>{
    counted.locking=false;
    if(cupRun!==counted)return;
    counted.locked=true;stopCupDrawClock();
    // Race exactly the line the server holds.
    const result=compileRoute(samples,activeTrack);
    if(!result.ok){leaveCupRace(result.message);return;}
    route=result.route;confirmRoute();
  },error=>{
    counted.locking=false;
    if(cupRun!==counted)return;
    if(error instanceof Error&&error.message===CUP_ERROR_TEXT['run-exists']){leaveCupRace();return;}
    const message=error instanceof Error?error.message:'The run could not be locked.';
    if(performance.now()>=cupDrawEnds){leaveCupRace(`Time is up. ${message}`);return;}
    renderPanel(message);
  });
}
function restoreCupDrawing(samples:DrawSample[]){
  drawing.restore(samples);world.drawLine(drawing.samples);
  const result=compileRoute(drawing.samples,activeTrack);
  if(result.ok){showPreview(result.route,result.drawing);return;}
  showDrawingContinuation(true,'Your saved drawing is back. Touch the glowing end to continue.');
}
let cupDrawEnds=0,cupDrawTimer:number|undefined,cupWarned=0;
function stopCupDrawClock(){clearInterval(cupDrawTimer);cupDrawTimer=undefined;document.querySelector('.cup-draw-timer')?.remove();}
function startCupDrawClock(seconds:number){
  stopCupDrawClock();cupDrawEnds=performance.now()+seconds*1000;cupWarned=0;
  const box=document.createElement('div');box.className='duel-deadline cup-draw-timer';box.setAttribute('role','timer');document.body.append(box);
  const tick=()=>{
    if(!cupRun||cupRun.locked){stopCupDrawClock();return;}
    const left=Math.max(0,cupDrawEnds-performance.now()),secondsLeft=Math.ceil(left/1000);
    box.hidden=phase!=='drawing'&&phase!=='preview';box.textContent=`${secondsLeft} s`;box.dataset.urgent=String(left<10_000);
    if(!box.hidden&&secondsLeft>=1&&secondsLeft<=5&&secondsLeft!==cupWarned){cupWarned=secondsLeft;audio.cue(secondsLeft<=3?'clock-final':'clock-tick');}
    if(left<=0&&!cupRun.locking&&!box.hidden)expireCupDrawing();
  };
  tick();cupDrawTimer=window.setInterval(tick,250);
}
function expireCupDrawing(){
  const counted=cupRun;if(!counted||counted.locked||counted.locking)return;
  const samples=drawing.samples.slice();
  const decision=cupDrawingAtExpiry(samples,activeTrack);
  if(decision.kind==='race'){
    const compiled=compileRoute(decision.samples,activeTrack);
    if(compiled.ok){
      const pointer=drawing.pointer;
      strokeCompiler.cancel();
      drawing.restore(samples);
      if(pointer!==null&&canvas.hasPointerCapture(pointer))canvas.releasePointerCapture(pointer);
      world.showContinueHandle(null);
      route=compiled.route;world.drawLine(route,compiled.drawing);
      lockCupRun(decision.samples);return;
    }
  }
  leaveCupRace('Time is up. That drawing does not count yet. Resume it or draw again.');
}
/** Leaves a counted run or a replay for the cup screens. A locked run that is left still counts. */
function leaveCupRace(message?:string, toHome=false){
  const counted=cupRun,samples=drawing.samples.slice();
  const save=counted&&!counted.locked&&!counted.locking&&samples.length>=2?counted.run.saveDraft(samples):Promise.resolve();
  stopCupDrawClock();
  cupRun=undefined;cupReplay=undefined;
  if(toHome&&cup){
    cup.leave();
    void save.catch(()=>showNotice('The drawing draft could not be saved.',4));
    return;
  }
  cancelStroke();clearRaceInput();playerCount=1;turn=0;route=null;race=null;confirmedRoutes=[];readyPlayers=[];
  renderControls();world.setPlayers(1);applyDriverPresentation();world.setPlanningPlayer(null);world.drawLine(null);world.showError();world.vehicle.update(startPose());notice.textContent='';setPhase('welcome');
  void save.then(()=>cup?.reopen(message));
}
function cupResultsPanel(){
  const time=race?.racers[0].state.finishTime;
  const title=cupReplay?`${escapeHtml(cupReplay.name)}'s run`:'Counted run finished';
  const text=cupReplay?`Replay finished${time!=null?` · ${time.toFixed(2)} s`:''}.`:`Your time here: ${time!=null?time.toFixed(2)+' s':'DNF'}. The cup records the time the server computes from your line and presses.`;
  return `<span class="eyebrow">SPEED CUP</span><h2>${title}</h2><p>${text}</p><div class="panel-actions"><button class="primary-button" data-action="cup-back">Back to the cup</button></div>`;
}
/** Test seam (development and duel-test builds): ?duelSceneDelay=ms treats each round's scene as still loading for that long. */
const duelSceneDelayMs=import.meta.env.DEV?Number(circuitQuery.get('duelSceneDelay'))||0:0;
let delayedRound=-1,delayedSince=0;
async function openDuel({code='',reclaimed,returnCircuit=activeCircuit.id,rejoinOnly=false}:{code?:string;reclaimed?:Room;returnCircuit?:string;rejoinOnly?:boolean}={}){
  if(duel||openingDuel)return;
  openingDuel=true;
  const previous={circuit:returnCircuit,laps:lapCount,mode:sessionOptions.mode};
  try {
    const { DuelClient }=await import('./duels/client');
    sessionOptions.mode='multiplayer';
    duel=new DuelClient({
      predictOwn,
      ownCheckpoint(message){ownCheckpoint=message;ownPredictor?.accept(message);},
      ownPress(ability,sequence,round){const latest=playback.latest;if(ownPredictor&&latest&&!latest.countdown&&round===ownPredictor.round){const at=performance.now();ownPredictor.press(ability,sequence,ownPredictor.target(latest.tick+playback.predictionLead(latest,at,duel?.oneWayMs??0)/(1000/60),at));}},
      ownResult(r){if(ownPredictor&&r.round===ownPredictor.round)ownPredictor.confirm(r.sequence,r.outcome==='fired'||r.outcome==='recharging',r.tick);},
      clockWarning(final){audio.cue(final?'clock-final':'clock-tick');},
      driver:{...preferences.drivers[0],name:cleanDriverName(preferences.drivers[0].name,0)},
      finishes:[...paintFinishes,...rewardPaintFinishes].filter(p=>paintUnlocked(p.id,collection.state)),
      saveDriver(driver){Object.assign(preferences.drivers[0],driver);saveSettings();},
      versions:Object.fromEntries(circuits.map(c=>[c.id,c.track.version])),
      prepare(view){loadDuelVenue(view);},
      draw(view){resetDuelRace();loadDuelVenue(view);turn=Math.max(0,duel!.seatIndex);beginDrawing();},
      // Back in the lobby after a race: the render loop stops sampling the old frames (the paddock covers the scene).
      lobby(){resetDuelRace();world.vehicles.forEach(v=>v.clearEffects());},
      ownLine(samples){if(duel?.view && activeCircuit.id!==duel.view.circuit)loadDuelVenue(duel.view);const result=compileRoute(samples,activeTrack);if(result.ok){route=result.route;if(remote)world.drawLine(null);else world.drawLine(route,result.drawing);}},
      frame:receiveDuelFrame,
      radioMusic(connected){audio.setRadioMusic(connected);},
      radioSpeaking(others){audio.setVoiceDuck(others);},
      circuitArt(id){const c=circuits.find(v=>v.id===id);return c?.artwork?assetUrl(c.artwork)+'?v='+circuitArtRevision:undefined;},
      currentStroke(){return drawing.samples;},
      sceneReady(){
        const view=duel?.view,built=!!world&&!!view&&activeCircuit.id===(view.preparation?.circuit??view.circuit);
        if(!duelSceneDelayMs||!view||(view.phase!=='countdown'&&view.phase!=='racing'))return built;
        if(delayedRound!==view.round){delayedRound=view.round;delayedSince=performance.now();window.setTimeout(()=>duel?.sceneChanged(),duelSceneDelayMs+50);}
        return built&&performance.now()-delayedSince>=duelSceneDelayMs;
      },
      abilityTiming: motionTrace?.mark,
      ownShown(){const v=world.vehicles[duel?.seatIndex??0]?.root.position;return v?{x:v.x,z:v.z,buffered:ownBuffered,display:ownDisplay&&{...ownDisplay.state,...(predictOwn?{predicting:ownPredicting,predictionDisabled:!!ownPredictor?.disabled,predictedContacts:ownPredictor?.contacts??0}:{})}}:undefined;},
      home(){duel=undefined;resetDuelRace();lapCount=previous.laps;sessionOptions.mode=previous.mode;if(activeCircuit.id!==previous.circuit)loadCircuit(previous.circuit,false);goHome();},
    });
    duel.open(code,{reclaimed,rejoinOnly});
  } catch {showNotice('Could not load Private Races. Please refresh.',5);}
  finally{openingDuel=false;}
}
/** Drops the previous online race's frames and own-car display (new drawing round, back to the lobby, or leaving). */
/** SYNC-01.7: the nearest racing rival within 12 m of your predicted car, as drawn now. */
function nearestRival(at:{x:number;z:number},others:({state:CarView;pose:{x:number;z:number;y:number;heading:number}}|undefined)[],own:number){
  let best:RivalBody|undefined,bestDistance=12;
  others.forEach((o,i)=>{if(!o||i===own||o.state.finished||o.state.recoveryWaiting||o.state.time<o.state.recoveringUntil)return;
    const d=Math.hypot(o.pose.x-at.x,o.pose.z-at.z);if(d<bestDistance){bestDistance=d;best=rivalBody(o.state,o.pose,rivalPrevious[i]);}});
  return best;
}
function resetDuelRace(){remote=undefined;shown=undefined;playback.reset();rivalDisplays.length=0;rivalPrevious.length=0;ownDisplay=undefined;ownBuffered=undefined;ownPredictor=undefined;ownCheckpoint=undefined;}
function loadDuelVenue(view:RoomView){
  if(activeCircuit.id!==view.circuit)loadCircuit(view.circuit,false);
  playerCount=view.drivers.length;lapCount=view.laps;world.setPlayers(playerCount);
  applyDriverPresentation();renderControls();duel?.sceneChanged();
}
function receiveDuelFrame(frame:RaceFrame,view:RoomView){
  const first=!remote || remote.round!==frame.round;
  if(first){
    loadDuelVenue(view);world.setDrawingFocus(null,false);world.showContinueHandle(null);world.showError();world.setPlanningPlayer(null);
    world.showVehicles(null,playerCount);world.drawLine(null);world.vehicles.forEach(v=>v.clearEffects());
  }
  // A new round starts a new rendering sample; a round first seen after its countdown was joined late.
  if(first){playback.reset();rivalDisplays.length=0;ownDisplay=undefined;ownPredictor=undefined;world.beginRaceSample(!frame.countdown,frame.countdown?'countdown':'racing');benchmark?.raceStarted();}
  const receivedAt = performance.now();
  playback.push(frame,receivedAt);
  if(first) motionTrace?.reset();
  motionTrace?.received(frame,receivedAt);
  remote=frame;
  const next=frame.countdown?'countdown':view.phase==='results'?'results':'racing';
  if(phase!==next){setPhase(next);if(next==='racing')audio.cue('start');}
  if(frame.countdown){const beat=Math.ceil(frame.countdown/60);countdownElement.dataset.lights=String(4-beat);document.querySelector('#countdown-value')!.textContent=String(beat);if(first||beat!==countdownBeat)audio.cue('countdown');countdownBeat=beat;}
  // SYNC-01.6: your own Hop/Thrust already sounded when the prediction applied the press; play the room's copy only otherwise.
  if(!document.hidden){for(const e of frame.events){if(!((e.type==='hop'||e.type==='thrust')&&duel&&e.player===duel.seatIndex&&ownPredictor?.heardFromRoom(e.type)))audio.cue(e.type,e.intensity);if(e.type==='landing'||e.type==='collision'||e.type==='car-impact')world.vehicles[e.player].impact(e.time,e.type==='landing');if(e.point&&(e.type==='landing'||e.type==='splash'))world.feedback(e.point,e.type==='splash');}
    const s=frame.cars[duel!.seatIndex];if(s)audio.mix({active:next==='racing'&&!s.finished,speed:s.speed,slip:s.drifting?Math.abs(s.slipAngle):0,sand:s.sandAmount});}
  updateHud();
}

async function start() {
let reclaimed:Room|undefined;
try {
  const invitation=new URL(location.href).searchParams.get('duel')?.toUpperCase();
  const inviteCheck=invitation ? checkRoomCode(invitation) : undefined, validInvite=inviteCheck?.ok ? inviteCheck.code : undefined;
  const returnCircuit=activeCircuit.id;
  // Without an invite, Home appears now, over its hero picture; the scene joins it when loaded. The development
  // server (which the browser specs drive through window.__roadster) keeps Home until the scene is ready unless
  // ?earlyHome is given; built sites (Pages, the Private Races suite) always show it early.
  if(!inviteCheck&&(!import.meta.env.DEV||circuitQuery.has('earlyHome')))setPhase('welcome');
  if(validInvite)reclaimed=await reclaimBeforeGraphics(validInvite);
  // Use the room's invite hint to build its course once on a cold start.
  // Room messages still decide which venue to race and which rules to use.
  const venueHint=circuitQuery.get('duelCircuit');
  if(validInvite && venueHint && Object.prototype.hasOwnProperty.call(duelVenues,venueHint)) {
    activeCircuit=findCircuit(venueHint);activeTrack=activeCircuit.track;audio.setVenue(activeCircuit.scenery);
  }
  const [{ GameScene: loadedScene }, { createEngine }] = await sceneModules; Scene = loadedScene;
  const bootLoad = performance.now(), created = await createEngine(canvas, graphicsPreference.renderer); activeRenderer = created.renderer;
  world = new Scene(canvas, activeTrack, theme, activeCircuit.scenery, created.engine, graphicsChoice); world.onGraphicsChange = onGraphicsChange;
  { const loaded = world.scene; benchmark?.circuitLoad(activeCircuit.id, graphicsChoice, bootLoad, done => loaded.executeWhenReady(done)); }
  applyDriverPresentation(); renderControls(); refreshLap(); refreshSettings(); setPhase(phase); playground.dataset.scene = 'ready';
  releaseHeldAction();
  // An old or broken invite still opens the duel dialog, which explains what to do.
  if(validInvite || inviteCheck)void openDuel({code:validInvite ?? invitation!,reclaimed,returnCircuit});
  else if(new URL(location.href).searchParams.get('cup'))void openCup();
  canvas.addEventListener('webglcontextlost', e => { e.preventDefault(); pauseRace(); showNotice('The graphics were interrupted. Reload if the circuit does not recover.', 10); });
  world.engine.runRenderLoop(() => {
    const now = performance.now(), elapsed = (now - lastFrame) / 1000; lastFrame = now;
    // Capture every timestamp, but rebuild the live line at most once per rendered frame.
    if (phase === 'drawing' && drawing.dirty) { drawing.dirty = false; world.drawLine(drawing.samples); }
    if(duel && remote){
      const sample = playback.sample(now);
      const latest = playback.latest;
      const own = duel.seatIndex;
      const oneWayMs = duel.oneWayMs;
      const rivalSample = sample && playback.sampleRivals(sample);
      let ownTick = route && latest?.cars[own] ? latest.tick : sample?.to.tick;
      if (sample && rivalSample && latest) {
        const ownCar = latest.cars[own];
        const buffered = sample.to.cars[own] && sampleCarPose(sample, own);
        ownBuffered = buffered && { x: buffered.x, z: buffered.z };
        // Rivals first, so your predicted car can meet the nearest one where it is drawn (SYNC-01.7).
        const others = sample.to.cars.map((car, i) => {
          if (i === own && ownCar && route) return undefined;
          const display = rivalDisplays[i] ??= new RemoteCarDisplay();
          const timeline = i === own ? sample : rivalSample;
          return { state: timeline.to.cars[i] ?? car, pose: display.update(now, timeline, i) };
        });
        shown = {
          ...sample.to,
          cars: sample.to.cars.map((car, i) => {
            if (i === own && ownCar && route) {
              if (ownDisplay?.route !== route) ownDisplay = new OwnCarDisplay(route, activeTrack);
              const flight = playback.sampleFlight(own);
              const flightPose = flight && sampleCarPose(flight, own);
              const height = activeTrack.decks ? (p: { x: number; z: number }) => supported(p, activeTrack) ? groundHeight(p, activeTrack) : undefined : undefined;
              const lead = playback.aheadOf(latest, now, oneWayMs);
              const fallback = ownDisplay.update(now, ownCar, lead, buffered, height, flightPose);
              // SYNC-01 trial: your car from this device's own simulation while the room's car is racing normally;
              // the room's countdown, recovery and finish keep the existing display.
              if (predictOwn && (!ownPredictor || ownPredictor.route !== route || ownPredictor.round !== latest.round)) {
                ownPredictor = new OwnPredictor(route, activeTrack, lapCount, latest.round);
                if (ownCheckpoint) ownPredictor.accept(ownCheckpoint);
              }
              const roomBusy = latest.countdown > 0 || ownCar.finished || ownCar.recoveryWaiting || ownCar.time < ownCar.recoveringUntil;
              let predicted: ReturnType<OwnPredictor['pose']>;
              if (ownPredictor && !roomBusy) {
                const target = ownPredictor.target(latest.tick + playback.predictionLead(latest, now, oneWayMs) / (1000 / 60), now);
                if (ownContact) ownPredictor.contactRival(nearestRival(ownPredictor.state.position, others, own), target);
                predicted = ownPredictor.pose(target, now);
                if (predicted) ownTick = target;
              }
              ownPredicting = !!predicted;
              if (ownPredictor) for (const cue of ownPredictor.takeCues()) audio.cue(cue);
              const pose = predicted ?? fallback, p = predicted && ownPredictor!.state;
              const state = p ? predictedCarView(ownCar, p) : ownCar;
              return { ...state, position: { ...ownCar.position, x: pose.x, z: pose.z }, elevation: pose.y, heading: pose.heading };
            }
            const { state, pose } = others[i]!;
            return { ...state, position: { ...state.position, x: pose.x, z: pose.z }, elevation: pose.y, heading: pose.heading };
          }),
        };
      }
      if (shown) shown.cars.forEach((car, i) => { rivalPrevious[i] = i === own ? undefined : { x: car.position.x, z: car.position.z }; });
      updateVehicles(1);
      updateRaceCamera(!!latest?.cars[own]?.finished,i=>!!latest?.cars[i]?.finished);
      // A full-screen paddock hides the scene: skip drawing it until the paddock starts to fade out (the race
      // sample still counts the hidden time, B28b).
      if(!duel.covering){
        world.render(now/1000,false);
        if(shown && ownTick !== undefined && rivalSample && latest && !latest.countdown)
          motionTrace?.sample(performance.now(),shown,own,ownTick,rivalSample.to.tick);
      }else world.renderSkipped(now/1000);return;
    }
    if (phase === 'racing' && elapsed > 0.5 && !testClock) pauseRace('render-delay');
    // A resumed tutorial race returns to its unanswered prompt before any further step.
    if (phase === 'racing' && tutorial?.awaiting) setPhase('coaching');
    if (phase === 'countdown') {
      countdownRemaining -= Math.min(elapsed, 0.1) * simRate; document.querySelector('#countdown-value')!.textContent = String(Math.max(1, Math.ceil(countdownRemaining)));
      countdownElement.dataset.lights = String(Math.max(1, 4 - Math.ceil(countdownRemaining)));
      const beat = Math.ceil(countdownRemaining); if (beat > 0 && beat !== countdownBeat) { countdownBeat = beat; audio.cue('countdown'); }
      document.querySelector('#countdown-label')!.textContent = resuming ? 'BACK TO YOUR LINE.' : playerCount > 1 ? 'YOUR LINES. ONE MOMENT.' : 'YOUR LINE. YOUR MOMENT.';
      if (countdownRemaining <= 0) { clock.reset(); setPhase('racing'); audio.cue('start'); }
    }
    if (phase === 'racing' && race) {
      const session = race;
      const alpha = clock.advance(elapsed, () => { previousPoses = session.racers.map(racer => ({ ...racer.state.position, heading: racer.state.heading, y: racer.state.elevation }));
        if(sessionOptions.mode==='solo-race')stepComputers(session,sessionOptions.difficulty);
        // A replayed counted run presses Hop and Thrust at the ticks its driver did.
        if(cupReplay)while(cupReplay.next<cupReplay.presses.length&&cupReplay.presses[cupReplay.next].tick<=session.tick){const p=cupReplay.presses[cupReplay.next++];if(p.tick===session.tick){if(p.ability==='hop')session.pressHop(0);else session.pressThrust(0);}}
        session.step();
        const record=recorder?.sample(session.racers[0].state);
        if(record){if(!personalLap||record.duration<personalLap.duration){personalLap=record;sessionLapRecord=true;void saveLap(record);}activeGhost=personalLap;}
 });
      for (const event of session.drainEvents()) {
        if (event.player === 0 && challengeTracker?.observe(event) && activeChallenge) {
          challengeAttemptComplete = true;
          challenges.record({ id: activeChallenge, human: true, source: practiceTurns.size ? 'practice' : 'live', completed: true });
        }
        if(event.lapSummary)recordProgress({trackId:activeTrack.id,human:controllerFor(sessionOptions.mode,event.player)==='human',source:evidenceSource({mode:sessionOptions.mode,practice:practiceTurns.size>0,watching:!!cupReplay}),mode:sessionOptions.mode,lap:event.lapSummary});
        audio.cue(event.type, event.intensity); if (event.type === 'thrust') rechargeAnnounced[event.player] = false; const prefix = playerCount > 1 ? `${driverName(event.player)} · ` : '';
        if ((event.type === 'landing' || event.type === 'splash') && event.point) world.feedback(event.point, event.type === 'splash');
        if (event.type === 'landing') world.vehicles[event.player].impact(event.time, true);
        // Reward only after the fact: hidden trails stay unmarked until a driver has cleared one.
        if (event.type === 'landing' && event.flightOrigin === 'hop' && event.point && controllerFor(sessionOptions.mode, event.player) === 'human') { const cleared = clearedShortcut(event.point, session.racers[event.player].route, activeTrack); if (cleared) showNotice(`${prefix}Shortcut cleared · ${Math.round(cleared.saved)} m saved`, 2.2); }
        if (event.type === 'car-impact') { world.vehicles[event.player].impact(event.time); world.vehicles[event.otherPlayer!].impact(event.time); }
        if (event.type === 'collision') { world.vehicles[event.player].impact(event.time); showNotice(`${prefix}Barrier contact`); }
        if (event.type === 'recovery') { previousPoses[event.player] = { ...session.racers[event.player].state.position, heading: session.racers[event.player].state.heading, y: session.racers[event.player].state.elevation }; showNotice(event.penalty ? `${prefix}Crashed · +${event.penalty.toFixed(1)} s` : `${prefix}Recovering`); }
        if (event.type === 'lap') showNotice(`${prefix}${session.racers[event.player].state.lap === lapCount ? 'Final lap' : `Lap ${session.racers[event.player].state.lap} / ${lapCount}`}`);
        if (event.type === 'finish' && playerCount > 1) showNotice(`${driverName(event.player)} finished · ${formatTime(event.time)}`);
      }
      updateVehicles(alpha); updateHud();
      updateRaceCamera(session.racers[0].state.finished,i=>session.racers[i]?.state.finished??true);
      const human=session.racers[0].state;world.setGhost(sessionOptions.mode==='time-trial'&&preferences.ghost!==false&&activeGhost?replayPose(activeGhost,Math.max(0,human.time-human.lapStartedAt)):null);
      const moving = session.racers.map(racer => racer.state).filter(s => !s.finished);
      audio.mix({ active: true, speed: Math.max(0, ...moving.map(s => s.speed)), dirt:!!activeTrack.surface, snow:activeTrack.surface==='packed-snow', slip: Math.max(0, ...moving.map(s => s.drifting ? clamp(Math.abs(s.slipAngle) * 2, 0.1, 1) : 0)), sand: Math.max(0, ...moving.map(s => s.sandAmount)) });
      session.racers.forEach((racer, i) => { if (!rechargeAnnounced[i] && !racer.state.finished && racer.state.time >= racer.state.thrustReadyAt) { rechargeAnnounced[i] = true; audio.cue('ready'); } });
      if (session.finished) {
        if (activeTour && activeTour.state.results.length === roundIndex) {
          const state = activeTour.state;
          const finishes = session.standings().map(r => ({ seat: state.seats[r.player], rank: r.finished ? r.rank : null, finishTime: r.finished ? r.finishTime : null }));
          activeTour.state = finalizeSeriesRound(state, roundIndex, { circuitId: activeTrack.id, trackVersion: activeTrack.version }, finishes);
          persistTour();
        }
        if (cupRun && !cupRun.finished) { cupRun.finished = true; void cupRun.run.finish(cupRun.presses); }
        if (!cupReplay) { recordRaceProgress(session); recordCupChallenge(); }
        if (playerCount === 1 && sessionOptions.mode !== 'tutorial' && !cupRun && !cupReplay) { best = Math.min(best ?? Infinity, session.racers[0].state.finishTime!); bestTimes.set(bestKey(), best); }
        notice.textContent = ''; clearRaceInput(); setPhase('results');
      }
      else if (tutorial && phase === 'racing') {
        const due = duePrompt(tutorial, session.racers[0].state, confirmedRoutes[0]);
        if (due) { tutorial.awaiting = due; clearRaceInput(); audio.cue('ready'); setPhase('coaching'); }
      }
    } else if (phase === 'ready' || phase === 'countdown' || phase === 'paused' || phase === 'coaching') updateVehicles(1);
    if (now > noticeUntil && notice.textContent) notice.textContent = '';
    if (!duel?.covering) world.render(now / 1000, phase === 'welcome' || phase === 'tour-resume'); else world.renderSkipped(now / 1000);
  });
  if (import.meta.env.DEV) installDevApi(() => ({ phase, pauseReason, sessionOptions, humans, playerCount, personalLap, preferences, activeTour, roundIndex, race, activeCircuit, theme, lapCount, turn, confirmedRoutes, readyPlayers, world, route, drawingTrim, best, stroke: drawing.samples, activeTrack, raceTouches: input.touches, ownership, audio, usePractice, driverName, driverPaint, tutorial, activeChallenge, duelRace: !!remote, raceGraphics }));
} catch (error) { if(reclaimed)void reclaimed.leave().catch(()=>{}); console.error(error); canvas.hidden = true; setPhase('error'); renderPanel(error instanceof Error ? error.message : undefined); }
}
void start();
