// Generates docs/CURRENT_RULES.md from the source of truth. Run `pnpm docs:rules` after a
// tuning or version change; `tests/unit/current-rules.test.ts` fails when the file is stale.
import { RULES } from '../src/core/simulation';
import { flightGravity, FLIGHT_RULES } from '../src/core/support';
import { CONTACT_RULES } from '../src/core/vehicle-contact';
import { COMPILER_VERSION, PACE_RANGE, PACE_FILTER } from '../src/core/route';
import { DRAWING_RULES } from '../src/core/route-cleanup';
import { GATE_RULES } from '../src/core/start-finish';
import { SHORTCUT_RULES } from '../src/core/hop-shortcuts';
import { AI_TUNING, AI_DRIVING, COMPUTER_VERSION, TRACK_AI_TUNING } from '../src/core/computer';
import { CHAMPIONSHIP_POINTS } from '../src/core/tournament';
import { DEFAULT_LAPS, MAX_LAPS, MIN_LAPS } from '../src/core/race-options';
import { circuits } from '../src/content/circuits';
import { VEHICLE_DIMENSIONS } from '../src/core/vehicle-size';

type Unit = [unit: string, meaning: string];
/** Every exported tuning value needs a unit and meaning here; the test rejects undocumented keys. */
const documentation: Record<string, Record<string, Unit>> = {
  VEHICLE_DIMENSIONS: {
    scale: ['factor', 'Uniform enlargement relative to the original vehicle'],
    width: ['m', 'Authoritative horizontal vehicle width on every circuit'],
    length: ['m', 'Authoritative capsule length on every circuit'],
    height: ['m', 'Vertical vehicle envelope for airborne contacts and barriers'],
  },
  RULES: {
    version: ['—', 'Vehicle rules version; stored with records and championships'],
    dt: ['s', 'Fixed simulation step (two equal substeps per step)'],
    laps: ['laps', 'Default race distance'],
    acceleration: ['m/s²', 'Maximum pace-following acceleration'],
    braking: ['m/s²', 'Maximum pace-following braking'],
    accelerationJerk: ['m/s³', 'Maximum rate of change of acceleration'],
    paceResponse: ['1/s', 'Proportional gain from speed error to requested acceleration'],
    paceDeadband: ['m/s', 'Speed error ignored by the pace controller'],
    maxSpeed: ['m/s', 'Horizontal speed cap'],
    thrustAcceleration: ['m/s²', 'Thrust acceleration while a burst is active'],
    thrustDuration: ['s', 'Thrust burst length'],
    thrustRecharge: ['s', 'Thrust recharge, measured from activation'],
    hopRecharge: ['s', 'Hop recharge, measured from activation'],
    hopLaunchSpeed: ['m/s', 'Upward velocity of a manual hop'],
    flightLaunchCorrection: ['rad', 'Largest momentum rotation at launch'],
    flightTurnRate: ['rad/s', 'Largest momentum rotation rate in flight'],
    dirtGrip: ['m/s²', 'Packed-dirt lateral grip'],
    snowGrip: ['m/s²', 'Packed-snow lateral grip, below asphalt and packed dirt'],
    snowLooseGrip: ['m/s²', 'Deep-powder lateral grip outside the packed lane'],
    snowDrag: ['1/s', 'Exponential speed decay at full deep-powder contact'],
    asphaltGrip: ['m/s²', 'Lateral acceleration limit on asphalt'],
    sandGrip: ['m/s²', 'Lateral acceleration limit on sand'],
    asphaltResponse: ['1/s', 'Velocity alignment gain per radian of slip on asphalt'],
    sandResponse: ['1/s', 'Velocity alignment gain per radian of slip on sand'],
    sandDrag: ['1/s', 'Exponential speed decay at full sand contact'],
    steeringResponse: ['1/s', 'Yaw-rate gain per radian of heading error'],
    steeringRate: ['rad/s', 'Largest commanded yaw rate'],
    steeringSmoothing: ['1/s', 'First-order yaw-rate smoothing'],
    lookAhead: ['m', 'Constant steering look-ahead along the drawn line'],
    lookAheadSeconds: ['s', 'Speed-proportional steering look-ahead'],
    surfaceTransition: ['m', 'Distance over which asphalt blends to sand'],
    driftStartAngle: ['rad', 'Slip angle that starts a drift'],
    driftEndAngle: ['rad', 'Slip angle below which a drift ends'],
    driftScrub: ['1/s', 'Peak tire scrub rate, scaled by squared saturation'],
    driftGripLoss: ['fraction', 'Largest loss of lateral grip from excess steering demand'],
    driftSaturationRange: ['peak-demand multiples', 'Excess tire demand over which lateral grip falls smoothly'],
    recoveryHold: ['s', 'Time a reset car waits before driving on'],
    hazardApproach: ['m', 'A crash this far before a drawn hazard resets the car past it'],
    hazardPenaltySpeed: ['m/s', 'Extra reset wait is the skipped circuit distance divided by this'],
    repeatRecoveryWindow: ['m', 'A second reset within this route distance also moves the car forward'],
  },
  FLIGHT_RULES: {
    gravity: ['m/s²', 'Gravity for automatic ramps and unsupported falls'],
    hopGravity: ['m/s²', 'Gravity during manual hops'],
    rampLaunchBoost: ['m/s', 'Upward velocity added at a ramp lip, before the slope term'],
    carHeight: ['m', 'Vertical vehicle envelope for walls and car contacts'],
    waterHeight: ['m', 'Water surface elevation'],
  },
  CONTACT_RULES: {
    restitution: ['—', 'Car-to-car coefficient of restitution'],
    friction: ['—', 'Car-to-car tangential friction coefficient'],
    passes: ['—', 'Contact resolution passes per substep'],
    ghostStartSeconds: ['s', 'Opening period without car-to-car contact (multi-car races)'],
    version: ['—', 'Contact rules revision; 2 keeps pairs overlapping at the end of the ghost start ghosted until they separate; 3 shortens the ghost start from 5 s to 3 s'],
  },
  PACE_RANGE: { min: ['m/s', 'Slowest drawn target speed'], max: ['m/s', 'Fastest drawn target speed'] },
  PACE_FILTER: { gestureRadius: ['m', 'Exact half-window for measuring drawing speed'], compiledRadius: ['m', 'Half-window of the compiled pace filter'], sampleSpacing: ['m', 'Maximum spacing of retained timed samples before pace/geometry smoothing'], pauseRadius: ['m', 'Motion inside this radius is a resting finger, independent of event rate'] },
  DRAWING_RULES: {
    minimumLapProgress: ['fraction', 'Minimum forward course progress, and share of covered stretches, for a completed lap'],
    minimumPhysicalLap: ['fraction of centerline length', 'Minimum actual drawing travel before finish can be counted'],
    backwardTolerance: ['m', 'Backward course movement tolerated before cleanup'],
    backwardShare: ['fraction of centerline length', 'Total backward course movement that marks a wrong-way lap'],
    coverageBins: ['—', 'Evenly spaced circuit stations checked for lap coverage'],
    coverageRoadWidths: ['road widths', 'A station counts as covered when the line passes within this distance beyond the asphalt'],
    longestStepRoadWidths: ['road widths', 'Longer jumps between touch samples mean the stroke lost contact'],
    longestPause: ['s', 'Longest pause counted in a drawing; longer hesitations are shortened to this'],
    localLoopRoadWidths: ['road widths', 'Course window searched for loops and spurs'],
  },
  GATE_RULES: {
    leadIn: ['m', 'Drawing may start this far before the start/finish line'],
    longitudinalTolerance: ['m', 'Along-track tolerance at the line'],
    lateralTolerance: ['m', 'Start tolerance beyond each end of the gate'],
    startBeyond: ['m', 'Drawing may also start this far past the line'],
    finishLateral: ['m', 'A finish crossing counts this far beyond each end of the gate'],
    closeDistance: ['m', 'Lifting with up to this much road left before the line (measured along the course) still closes the lap onto it; that closing step is never treated as lost contact'],
    blendDistance: ['m', 'Length blended at each end of the lap'],
  },
  SHORTCUT_RULES: {
    clearance: ['m', 'Required vehicle clearance inside a hop corridor'],
    sampleSpacing: ['m', 'Validation sample spacing along a hop corridor'],
    backwardTolerance: ['m', 'Backward movement tolerated inside a hop corridor'],
    commitAlignment: ['—', 'Minimum cosine between the line and the hop lane where the line meets the named obstacle (0.5 = within 60°)'],
  },
  AI_TUNING: { easy: ['—', 'Fraction of the safe pace profile'], normal: ['—', 'Fraction of the safe pace profile'], hard: ['—', 'Fraction of the safe pace profile'] },
  'TRACK_AI_TUNING (san-diego-fleet)': { easy: ['—', 'San Diego Fleet only: replaces AI_TUNING.easy'], normal: ['—', 'San Diego Fleet only: replaces AI_TUNING.normal'] },
  AI_DRIVING: {
    decisionTicks: ['ticks', 'Fixed-clock interval between each computer driver decision'],
    cornerGripShare: ['fraction', 'Nominal grip used for the safe planned corner pace'],
    brakingShare: ['fraction', 'Ordinary braking reserved by corner and burst predictions'],
    responseSeconds: ['s', 'Extra braking distance for pace-controller response after a burst'],
    followingSeconds: ['s', 'Following headway and speed-response horizon'],
    trafficRange: ['m', 'Furthest same-level car considered ahead'],
    minimumGap: ['m', 'Minimum bumper-to-bumper following gap'],
    lineOffset: ['m', 'Validated left/right opponent line offset before curvature smoothing'],
    lineVariation: ['m', 'Maximum seeded lateral variation around an opponent lane'],
    gripSampleSpacing: ['m', 'Maximum spacing of cached planned-surface grip samples'],
    thrustGripShare: ['fraction', 'Share of planned surface grip a computer trusts in corners ahead of a Thrust burst (San Diego Fleet: 0.92, airborne crossings)'],
  },
};

const format = (value: number) => Number.isInteger(value) ? String(value) : String(Number(value.toPrecision(6)));
function table(name: string, values: Record<string, number>) {
  const docs = documentation[name], rows = ['| Key | Value | Unit | Meaning |', '|---|---:|---|---|'];
  for (const [key, value] of Object.entries(values)) {
    const entry = docs[key];
    if (!entry) throw new Error(`Document the unit and meaning of ${name}.${key} in tools/current-rules.ts.`);
    const degrees = entry[0].startsWith('rad') ? ` (${format(value * 180 / Math.PI)}°${entry[0] === 'rad/s' ? '/s' : ''})` : '';
    rows.push(`| \`${key}\` | ${format(value)}${degrees} | ${entry[0]} | ${entry[1]} |`);
  }
  for (const key of Object.keys(docs)) if (!(key in values)) throw new Error(`${name}.${key} is documented but no longer exists.`);
  return `## ${name}\n\n${rows.join('\n')}\n`;
}

export function currentRulesMarkdown() {
  const fleet = circuits.find(c => c.id === 'san-diego-fleet')!.track;
  const fleetHeights = [...new Set(fleet.decks!.map(d => d.elevation))].sort((a, b) => b - a).join('/');
  const fleetCrossings = ['| Crossing | Activation | Ramp (m) | Rise (m) | Water gap (m) | Launch boost | Speed factor | CPU approach (m/s) |','|---|---|---:|---:|---:|---:|---:|---:|',...fleet.jumps!.map(j=>`| ${j.id} | ${j.activation??'automatic'} | ${j.rampLength.toFixed(2)} | ${j.lipHeight.toFixed(2)} | ${j.gap.toFixed(2)} | ${j.activation==='hop'?'—':j.launchBoost} | ${j.activation==='hop'?'—':j.launchSlope} | ${j.planningSpeed??'—'} |`)].join('\n');
  const peak = RULES.hopLaunchSpeed ** 2 / (2 * flightGravity('hop')), airtime = 2 * RULES.hopLaunchSpeed / flightGravity('hop');
  const crest = circuits.find(c => c.id === 'canyon-south-rim')!.track.jumps!.find(j => j.kind === 'crest')!;
  const courses = ['| Circuit | ID | Track version | Road width (m) | Centerline (m) | Barriers | Branches |', '|---|---|---:|---:|---:|---:|---|',
    ...circuits.map(({ track }) => `| ${track.name} | \`${track.id}\` | ${track.version} | ${format(track.roadWidth)} | ${track.length.toFixed(1)} | ${track.barriers.length} | ${[
      ...(track.jumps ?? []).map(j => `${j.activation==='hop'?'water Hop':j.kind === 'crest' ? 'crest' : 'ramp'} \`${j.id}\``), ...(track.hopShortcuts ?? []).map(h => `hop lane \`${h.id}\``), ...(track.bridges ?? []).map(b => `bridge \`${b.id}\``),
    ].join(', ') || '—'} |`)];
  const terrains=['| Circuit | Road elevation (m) | Ground grid cell (m) |', '|---|---:|---:|',...circuits.filter(c=>c.track.terrain).map(({track})=>`| ${track.name} | ${format(Math.min(...track.terrain!.roadHeights.map(p=>p[1])))}–${format(Math.max(...track.terrain!.roadHeights.map(p=>p[1])))} | ${format(track.terrain!.cell)} |`)];
  const ski=['| Circuit | Main-road takeoff | Station (m) | Width (m) | Upward velocity (m/s) | Minimum forward speed (m/s) | CPU reference pace (m/s) |','|---|---|---:|---:|---|---:|---:|',...circuits.flatMap(({track})=>(track.terrainTakeoffs??[]).map(j=>`| ${track.name} | \`${j.id}\` | ${format(j.progress)} | ${format(j.width)} | ${format(j.launchBoost)} + forward speed × ${format(j.launchSlope)} | ${format(j.minimumSpeed)} | ${format(j.planningSpeed)} |`))];
  return `# Current rules and course values

Generated from the source by \`pnpm docs:rules\` (see \`tools/current-rules.ts\`). Do not edit by hand; \`pnpm test\` fails when this file is out of date. Dated milestone documents record history; this file and the code are authoritative.

Conventions: SI units; horizontal plane (x, z) with y up; heading 0 points along +z; angles in radians (degrees in parentheses).

## Versions

| Item | Version |
|---|---:|
| Vehicle rules (\`RULES.version\`) | ${RULES.version} |
| Computer planning/controller (\`COMPUTER_VERSION\`) | ${COMPUTER_VERSION} |
| Route compiler (\`COMPILER_VERSION\`) | ${COMPILER_VERSION} |
${circuits.map(({ track }) => `| ${track.name} track (\`${track.id}\`) | ${track.version} |`).join('\n')}

Records, ghosts, session bests and championships are scoped by the relevant versions. Computer-version changes invalidate Solo championships only; human Time Trial records and local Multiplayer saves retain their unchanged rules/track compatibility. Change a version whenever a value below changes race results.

## Courses

${courses.join('\n')}

Vehicle envelope: ${format(circuits[0].track.carWidth)} m × ${format(circuits[0].track.carLength)} m. Race distance: ${MIN_LAPS}–${MAX_LAPS} laps (default ${DEFAULT_LAPS}). Championship points by place: ${CHAMPIONSHIP_POINTS.join(' / ')}.

Continuous terrain is authoritative for drawing, cars, runoff and rendering. Slopes change elevation/pitch, not horizontal acceleration. Weather is presentation only.

${terrains.join('\n')}

Main-road ski crests keep continuous terrain support and use automatic-flight gravity. They are not branches, ramps or water exemptions; takeoff is forward-only and does not stack with manual Hop.

${ski.join('\n')}

## Recovery and ability readiness

Every completed car recovery restores both Hop and Thrust. An active burst ends and queued commands are cleared. Both ready times are set to the end of the recovery hold, including any drawn-hazard penalty; occupied respawns remain unavailable until their safe position is clear. Race time, recovery penalties, route/checkpoint rules and cumulative ability counts are preserved. Ordinary ability cooldowns apply again after the next activation. This shared rule applies to humans and computer drivers in every mode.

## Fleet deck crossings and local Collection

San Diego Fleet owns named stationary ${fleetHeights} m decks. Every vessel and ramp deck has uniform dry-asphalt grip over its entire physical footprint; leaving the historical centreline applies no sand penalty. Substantial equipment and rails remain collidable. Physical support comes only from those footprints and the explicit sloping ramp decks; interpolated drawing guides across a gap provide no support. All four main transfers are automatic jumps across open water, with six visible 3 m raised steel ramps including auxiliary exits; there are no connecting gangways. Launch tuning is authored per crossing in the table below. Support-vessel alternatives require manual Hop at the unmarked entry and an automatic exit in order. Their working decks match their parent carriers at 24/22 m, have road grip throughout and no painted alternate lane; compact protected wheelhouses sit at the edge with the full central driving corridor clear. Incomplete or unsupported drawings remain penalized hazards. Intended receiving-deck ownership and full vehicle clearance are required at landing. CPU drivers use the normal route. The staggered formation's crossing dimensions are:

${fleetCrossings}

Human-only Finish (selected distance), Clean (one lap without barrier/car contact or recovery) and Rival (shared first in Solo Normal/Hard) are independent historical achievements. Drifting, off-road driving and abilities do not spoil Clean. Tutorial, CPU, ghosts and practice cannot award progress. Cup completion and cosmetic rewards are installation-local, idempotent and independent of race preferences/versions; there is no synchronization or gameplay advantage.

${table('RULES', RULES)}
Derived: level-ground manual hop peak ${peak.toFixed(3)} m and airtime ${airtime.toFixed(3)} s. Santa Monica ramp launch upward velocity is \`rampLaunchBoost + max(0, forward speed) × lipHeight / rampLength\`. Grand Canyon uses its authored natural crest: \`${format(crest.launchBoost!)} + max(0, forward speed) × ${format(crest.launchSlope!)}\` from ${format(crest.takeoffElevation!)} m to the ${format(crest.landingElevation!)} m receiving surface, across a ${format(crest.gap)} m unsupported opening. Grounded elevation changes do not add slope acceleration.

${table('FLIGHT_RULES', FLIGHT_RULES)}
${table('VEHICLE_DIMENSIONS', VEHICLE_DIMENSIONS)}
${table('CONTACT_RULES', CONTACT_RULES)}
${table('PACE_RANGE', PACE_RANGE)}
${table('PACE_FILTER', PACE_FILTER)}
${table('DRAWING_RULES', DRAWING_RULES)}
${table('GATE_RULES', GATE_RULES)}
${table('SHORTCUT_RULES', SHORTCUT_RULES)}
${table('AI_TUNING', AI_TUNING)}
${table('TRACK_AI_TUNING (san-diego-fleet)', TRACK_AI_TUNING['san-diego-fleet'] as Record<string, number>)}
${table('AI_DRIVING', AI_DRIVING)}`;
}
