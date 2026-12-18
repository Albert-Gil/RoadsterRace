import { writeFileSync } from 'node:fs';
import { encodeSnapshot, hashSnapshot, STATE_HASH_VERSION } from './net-corpus.ts';

const car = {
  v: 1,
  state: {
    tick: 23, time: 23 / 60, distance: -0, speed: 5e-324, lap: 2, lapTimes: [26.125, 29.5], lapStartedAt: 55.625,
    thrustUntil: 56.75, thrustReadyAt: 59.125, hopReadyAt: 62.25, hopCount: 3, flightOrigin: 'crest',
    flightStartedAt: 52.125, position: { z: 91.25, y: -0, x: -18.5, sectionId: '橋🌁', courseProgress: 117.375 },
    elevation: 22.75, verticalVelocity: -9.625, movement: 'airborne', activeJump: 'é'.repeat(129),
    velocity: { x: 2.75, y: -0.5, z: 1.125 }, heading: 1.75, steeringRate: -1.375, acceleration: 3.125,
    desiredSpeed: 26.75, slipAngle: 0.125, lineError: -3.25, drifting: true, driftCount: 4, sandAmount: 0.375,
    surface: 'packed-dirt', supportSectionId: 'saddle', supportSurfaceId: '', intendedLandingSurfaceId: 'débarcadère',
    checkpoint: 7, thrustCount: 8, finished: false, finishTime: null, collisionCount: 9, recoveryCount: 10,
    recoveringUntil: Infinity, recoveryWaiting: true,
  },
  queuedThrust: true, queuedHop: false, lastSafeDistance: 86.875, stuckTicks: 11,
  lastCollisionTick: -Infinity, collisionNearbyUntil: NaN, progressAnchor: 81.125, invalidFlight: true,
  lastRecoveryDistance: 17.625, gridPending: false,
  lapIncidents: { barrierContacts: 12, carContacts: 13, recoveries: 14 },
};

const other = {
  ...car,
  state: {
    ...car.state, distance: 0, lapTimes: [], flightOrigin: null, position: { x: 0, z: -0 },
    movement: 'grounded', activeJump: null, velocity: { x: -0, y: undefined, z: 0 },
    supportSectionId: undefined, supportSurfaceId: undefined, intendedLandingSurfaceId: undefined,
    finished: true, finishTime: 56.125,
  },
  queuedThrust: false, queuedHop: true, lastRecoveryDistance: null, gridPending: true,
};

const keys = ['0:2', '0:10', 'é', '\uE000', '🌁'].sort();
const contacts = {
  count: 15,
  lastImpact: keys.map((key, index) => [key, index + 0.25]),
  lastScrape: keys.slice(1).map((key, index) => [key, index + 0.75]),
  ghostPairs: keys,
};
const full = { tick: 27, contacts, cars: [other, car] };
const vectors = [
  ['typed-fields-and-ordered-contacts', full],
  ['seat-order', { ...full, cars: [car, other] }],
  ['positive-zero', { ...full, cars: [other, { ...car, state: { ...car.state, distance: 0 } }] }],
  ['null-ghost-pairs', { ...full, contacts: { ...contacts, ghostPairs: null } }],
  ['empty-ghost-pairs', { ...full, contacts: { ...contacts, ghostPairs: [] } }],
];

const rows = vectors.map(([id, snapshot]) => JSON.stringify({ id, hash: hashSnapshot(snapshot), snapshot: encodeSnapshot(snapshot) }));
const output = ['{', `  "stateHashVersion": ${STATE_HASH_VERSION},`, '  "vectors": [',
  rows.map(row => `    ${row}`).join(',\n'), '  ]', '}', ''].join('\n');
const target = process.argv[2];
if (!target || process.argv.length !== 3) throw new Error('Provide exactly one new output file path');
writeFileSync(target, output, { flag: 'wx' });
