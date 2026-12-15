import { randomBytes, timingSafeEqual } from 'node:crypto';
import { CloseCode, Room, ServerError, matchMaker, type AuthContext, type Client } from '@colyseus/core';
import { newRoomCode } from '../src/duels/codes';
import { duelError, type DuelReason } from '../src/duels/errors';
import { LocalRace } from '../src/core/local-race';
import { compileRoute, COMPILER_VERSION, createPracticeSamples } from '../src/core/route';
import { completeWithReference } from '../src/core/partial-line';
import { CHECKPOINT_VERSION, RULES } from '../src/core/simulation';
import { ownCheckpointDue } from '../src/duels/own-predictor';
import { coastalTrack } from '../src/core/track';
import { goldenGateTrack } from '../src/core/tracks/golden-gate';
import { santaMonicaTrack } from '../src/core/tracks/santa-monica';
import { sanDiegoFleetTrack } from '../src/core/tracks/san-diego-fleet';
import { orbitalTrack } from '../src/core/tracks/orbital';
import { canyonSouthRimTrack } from '../src/core/tracks/canyon-south-rim';
import { laNightsTrack } from '../src/core/tracks/la-nights';
import { snowyTahoeTrack } from '../src/core/tracks/snowy-tahoe';
import { yosemiteTrack } from '../src/core/tracks/yosemite';
import { laxTrack } from '../src/core/tracks/lax';
import type { Ability, CompiledRoute, DrawSample, TrackDefinition } from '../src/core/types';
import { MIN_SEATS, ONLINE_MAX_SEATS, serverMaxSeats } from '../src/core/seat-limits';
import { DRAWING_EXTRA_SECONDS, DRAWING_SECONDS, RoomMachine, RECONNECT_SECONDS, type MachineSeat, type RoomCommand, type RoomOutcome } from '../src/online/room-machine';
import { stats } from './stats';
import { validateLine } from './line-compiler';
import { addressFrom, joinLimiter } from './join-limiter';
import { admits, capacitySettings, circuitWeight, maxSeatsFor } from './capacity';
import { liveKitVoice, RoomVoice } from './voice';
import { DUEL_PROTOCOL, DRAWING_PREPARATION, defaultDuelVenues, packFrame, type AbilityCommand, type AbilityOutcome, type AbilityResult, type DuelVenue, type RaceFrame } from '../src/duels/protocol';

const allDuelTracks = [coastalTrack, goldenGateTrack, santaMonicaTrack, sanDiegoFleetTrack, orbitalTrack, canyonSouthRimTrack, laNightsTrack, snowyTahoeTrack, yosemiteTrack, laxTrack];
/** Circuits this server offers: the defaults plus any listed in DUEL_EXTRA_VENUES (read on each call, comma-separated). */
export function duelTracks(): Map<string, TrackDefinition> {
  const extra = (process.env.DUEL_EXTRA_VENUES ?? '').split(',').map(id => id.trim()).filter(Boolean);
  return new Map(allDuelTracks.filter(t => (defaultDuelVenues as readonly string[]).includes(t.id) || extra.includes(t.id)).map(t => [t.id, t]));
}
const tickMs = 1000 / 60;
/** Circuit of each counted room on this process. Limits: server/capacity.ts (Render Free has 0.1 CPU; tune from /stats). */
const openRooms: { circuit: string; seats: number }[] = [];
export { RECONNECT_SECONDS } from '../src/online/room-machine';
/** How stale a press's observed tick may be (1 s): a slow phone's press still counts, applied on arrival. */
const ABILITY_WINDOW_TICKS = 60;
const creations: number[] = [];
/**
 * B18 graceful drain (plan 3.4): on SIGTERM Colyseus locks every room and calls onBeforeShutdown. New rooms are refused
 * with 'server-updating'; a room that is not racing ends at once with that reason; a racing room finishes its race (at
 * most DRAIN_RACE_MS, inside Render's shutdown delay) and then ends. `drain.on` is exported for tests to reset.
 */
export const drain = { on: false };
export const DRAIN_RACE_MS = 25_000;
type Options = { drawingPreparation?: number; capacity?: number; protocol: number; physics: number; compiler: number; circuit: DuelVenue; laps: number; name: string; paint: string; versions: Record<string,number>; since?: number; seatId?: string; seatKey?: string; ownCheckpoint?: number };

/** The reference route per circuit (sit-out seats drive it, withdrawn at the start; B15). */
const references = new Map<string, CompiledRoute>();
function referenceRoute(track: TrackDefinition) {
  let route = references.get(track.id + ':' + track.version);
  if (!route) { const r = compileRoute(createPracticeSamples(track), track); if (!r.ok) throw Error(track.id + ': ' + r.message); route = r.route; references.set(track.id + ':' + track.version, route); }
  return route;
}
function readStroke(input: unknown, track: TrackDefinition) {
  if (!Array.isArray(input) || input.length < 4 || input.length > 16384) return;
  const samples: DrawSample[] = [];
  let length = 0;
  for (const point of input) {
    if (!Array.isArray(point) || point.length !== 3 || !point.every(Number.isFinite)) return;
    const [x,z,time] = point;
    if (Math.abs(x) > 1500 || Math.abs(z) > 1500 || time < 0 || time > 3_600_000) return;
    const prev = samples.at(-1);
    if (prev) {
      if (time < prev.time) return;
      length += Math.hypot(x-prev.x,z-prev.z);
      if (length > track.length * 6) return;
    }
    samples.push({ x, z, time });
  }
  return samples;
}

/**
 * Transport adapter around the room's rules (plan §5, B08): decodes messages into `RoomMachine` commands, passes the
 * clock in, carries out the returned effects, runs the race (LocalRace, abilities, frames, countdown) and Colyseus
 * reconnection. Game rules live in `src/online/room-machine.ts`.
 */
export class DuelRoom extends Room {
  maxClients = ONLINE_MAX_SEATS;
  maxMessagesPerSecond = 30;
  patchRate = null;
  /** Seconds a dropped seat is held (tests shorten it). */
  reconnectSeconds = RECONNECT_SECONDS;
  /**
   * All-Away retention (B18a follow-up 1): Colyseus would dispose a room the moment its last client's reservation
   * ends, losing Away seats their devices can still rejoin by key. The room stays while it holds an Away seat, for at
   * most `retainMs` after the last device left (10 min; test servers may shorten it), then closes.
   */
  retainMs = 10 * 60_000; private emptySince?: number; private everJoined = false; private readonly createdAt = Date.now();
  /** The circuit this room was counted under (its stats entry), or empty when it was refused. */
  private counted?: { circuit: string; seats: number };
  /** Admission reserves for the heaviest scheduled circuit; stats still show the actual circuit. */
  private admission?: { circuit: string; seats: number };
  private machine!: RoomMachine<TrackDefinition>;
  private disposed = false;
  private voice?: RoomVoice;
  private race?: LocalRace;
  /** Accepted ability commands waiting for the step that evaluates them. */
  private awaiting:{seat:MachineSeat;round:number;sequence:number;ability:Ability}[]=[];
  /** Last cooldown message sent to each seat (protocol 2: only changes are sent). */
  private sentCooldowns = new Map<string,string>();
  private countdown = 0;
  private accumulator = 0;
  private idleSince = Date.now();
  private events: RaceFrame['events'] = [];
  private endAfterRace = false;
  /** How long a racing room may run on after shutdown starts (tests shorten it). */
  drainRaceMs = DRAIN_RACE_MS;
  private drainTimer?: ReturnType<typeof setTimeout>;
  private get seats() { return this.machine.seats; }
  private get view() {
    const view=this.machine.view(), radio=this.voice?.offer;
    return radio ? { ...view, radio } : view;
  }
  private get track() { return this.machine.venue; }

  async onCreate(options: Options) {
    this.autoDispose = false;
    const retain=Number(process.env.DUEL_RETAIN_SECONDS); if(process.env.DUEL_TEST_SERVER==='1'&&retain>0)this.retainMs=retain*1000;
    const track = duelTracks().get(options.circuit)!;
    if (drain.on) throw new ServerError(503,'server-updating' satisfies DuelReason);
    const capacity = options.capacity ?? ONLINE_MAX_SEATS;
    if (!track || !Number.isInteger(options.laps) || options.laps < 1 || options.laps > 6 || !Number.isInteger(capacity) || capacity < MIN_SEATS || capacity > maxSeatsFor(track.id, capacitySettings(), serverMaxSeats(process.env.DUEL_MAX_SEATS))) throw new ServerError(400,'settings-invalid' satisfies DuelReason);
    this.maxClients = capacity;
    this.compatible(options, track);
    while (creations.length && creations[0] < Date.now()-60_000) creations.shift();
    if (!admits(openRooms, { circuit: track.id, seats: capacity }, capacitySettings()) || creations.length >= 30) throw new ServerError(429,'server-full' satisfies DuelReason);
    this.count(track.id, capacity); creations.push(Date.now());
    // Six unambiguous characters players can type; retry on the (rare) clash with a live room.
    let code = newRoomCode(n => randomBytes(n));
    while (matchMaker.getLocalRoomById(code)) code = newRoomCode(n => randomBytes(n));
    this.roomId = code;
    await this.setPrivate(true);
    // Browser suites can extend the window to draw on software renderers. Normal rooms use the final window.
    const testDrawing = Number(process.env.DUEL_DRAWING_SECONDS);
    const drawingSeconds = process.env.DUEL_TEST_SERVER === '1' && Number.isInteger(testDrawing) && testDrawing > 0 ? testDrawing : DRAWING_SECONDS;
    this.machine = new RoomMachine<TrackDefinition>({ created:Math.floor(Date.now()/1000), venue:track, laps:options.laps, physics:RULES.version, compiler:COMPILER_VERSION, capacity, finalDrawingWindow:false }, {
      venue: id => duelTracks().get(id as DuelVenue),
      canSwitchTo: (id, seats) => !this.admission || admits(openRooms,{circuit:id,seats},capacitySettings(),this.admission),
      maxSeats: id => maxSeatsFor(String(id),capacitySettings(),serverMaxSeats(process.env.DUEL_MAX_SEATS)),
      complete: (input, venue) => {
        const partial=readStroke(input,venue), done=partial&&completeWithReference(partial,venue), result=done&&compileRoute(done,venue);
        return result&&result.ok?{ok:true,route:result.route,samples:done!}:{ok:false};
      },
      reference: venue => referenceRoute(venue),
    });
    // Owner 2026-12-09: every driver keeps the full drawing time however early the others (host included) submit, plus
    // DRAWING_EXTRA_SECONDS for a late-loading device; B35.3's shared five-second final cutoff is off.
    this.machine.drawingSeconds = drawingSeconds + DRAWING_EXTRA_SECONDS;
    // Unit and browser suites may shorten the B34.5 minimum waiting screens (DUEL_TEST_SERVER only).
    const testWait = Number(process.env.DUEL_WAIT_MIN_MS);
    if (process.env.DUEL_TEST_SERVER === '1' && process.env.DUEL_WAIT_MIN_MS?.trim() && Number.isFinite(testWait) && testWait >= 0) this.machine.stagingMinMs = this.machine.preparationMinMs = testWait;
    this.onMessage('sync', c => this.sync(c));
    const provider=liveKitVoice();
    if(provider){
      const voice=this.voice=new RoomVoice(this.roomId,provider,(seat,state)=>this.clientOf(seat)?.send('voice-state',state),()=>this.broadcast('room',this.view));
      voice.phase(this.machine.phase);
      this.onMessage('voice-join',(c,data?:{generation?:unknown;request?:unknown})=>{
        const seat=this.voiceSeat(c);if(!seat)return;
        const request=Number.isSafeInteger(data?.request) ? data!.request as number : undefined;
        const grant=voice.join(seat,data?.generation);
        if(grant)c.send('voice-grant',{...grant,request});
        else if(request!==undefined&&typeof data?.generation==='string'&&voice.offer?.generation===data.generation)
          c.send('voice-state',{generation:data.generation,kind:'unavailable',request});
      });
      this.onMessage('voice-leave',(c,data?:{generation?:unknown})=>{
        const seat=this.voiceSeat(c);if(seat&&typeof data?.generation==='string')voice.leave(seat,data.generation,false);
      });
      this.onMessage('voice-mic',(c,data?:{generation?:unknown;enabled?:unknown;attempt?:unknown})=>{
        const seat=this.voiceSeat(c);if(seat&&typeof data?.enabled==='boolean')voice.mic(seat,data.generation,data.enabled,
          typeof data.attempt==='number'&&Number.isSafeInteger(data.attempt)?data.attempt:undefined);
      });
      this.onMessage('voice-mute',(c,data?:{generation?:unknown;target?:unknown})=>{
        if(this.voiceSeat(c)===this.machine.host&&typeof data?.target==='string')voice.mute(data.generation,data.target);
      });
    }
    // Test servers only: close the room as a server update would (close 4003), for update-during-transition specs (B19 review 1).
    if(process.env.DUEL_TEST_SERVER==='1')this.onMessage('test-update-close',()=>this.endForUpdate());
    this.onMessage('driver-profile', (c, data?: { name?: unknown; paint?: unknown }) =>
      this.apply({ type: 'driver-profile', by: this.sid(c), name: data?.name, paint: data?.paint }));
    this.onMessage('start', c => this.apply({type:'start',by:this.sid(c)}));
    this.onMessage('drawing-ready',(c,data?:{round?:unknown;attempt?:unknown})=>this.apply({type:'drawing-ready',by:this.sid(c),round:data?.round,attempt:data?.attempt}));
    this.onMessage('line', (c,data:{round?:number;samples?:unknown;partial?:boolean}) => this.apply({type:'line',by:this.sid(c),round:data?.round,samples:data?.samples,partial:data?.partial}));
    this.onMessage('settings',(c,data:{circuit?:string;laps?:number;capacity?:number;grandPrix?:unknown}) => this.apply({type:'settings',by:this.sid(c),circuit:data?.circuit,laps:data?.laps,capacity:data?.capacity,grandPrix:data?.grandPrix}));
    this.onMessage('next',(c,data:{round?:number}) => this.apply({type:'next',by:this.sid(c),round:data?.round}));
    this.onMessage('remove',(c,data:{id?:string}) => {
      const id=data?.id, car=typeof id==='string'?this.race?.racers[this.seats.findIndex(s=>s.id===id)]:undefined;
      this.apply({type:'remove',by:this.sid(c),id,carRunning:!!car&&!car.state.finished});
    });
    this.onMessage('ability',(c,command: AbilityCommand) => {
      const ability=command?.ability==='hop'||command?.ability==='thrust'?command.ability:null;
      if (!command || !ability) return;
      const verdict=this.apply({type:'press',by:this.sid(c),round:command.round,sequence:command.sequence}).press;
      const reply=(outcome:AbilityOutcome)=>c.send('ability-result',{round:command.round,sequence:command.sequence,ability,outcome,tick:this.race?.tick??0} satisfies AbilityResult);
      if (verdict==='ignore') return;
      if (verdict==='duplicate' || verdict==='unavailable') return reply(verdict);
      const i=this.seats.findIndex(s=>s.id===this.sid(c)), seat=this.seats[i];
      if (!this.race) return reply('unavailable');
      if (!Number.isInteger(command.tick) || command.tick>this.race.tick || this.race.tick-command.tick>ABILITY_WINDOW_TICKS) return reply('too-late');
      if (this.awaiting.some(a=>a.seat===seat&&a.ability===ability)) return reply('duplicate');
      if (!(ability==='hop'?this.race.pressHop(i):this.race.pressThrust(i))) return reply('unavailable');
      this.awaiting.push({seat,round:command.round,sequence:command.sequence,ability});
    });
    this.onMessage('loaded',(c,data:{round?:number}) => this.apply({type:'loaded',by:this.sid(c),round:data?.round}));
    this.onMessage('lobby',(c,data:{round?:number}) => this.apply({type:'lobby',by:this.sid(c),round:data?.round}));
    this.onMessage('rematch',(c,data:{round?:number;vote?:string}) => this.apply({type:'rematch',by:this.sid(c),round:data?.round,vote:data?.vote}));
    // Colyseus can also tick its room clock to service reconnect timers. Measure
    // the real interval between simulation callbacks independently.
    let previous=performance.now();
    this.setTimestep(()=>{const now=performance.now();this.advance(now-previous);previous=now;},tickMs);
  }
  /** Runs one command through the rules and carries out its effects in order. */
  private apply(command: RoomCommand) {
    const outcome=this.machine.apply(command,Date.now());
    this.run(outcome);
    return outcome;
  }
  private run(outcome: RoomOutcome<TrackDefinition>) {
    this.voice?.phase(this.machine.visiblePhase);
    for (const effect of outcome.effects) switch (effect.type) {
      case 'publish': this.publish(); break;
      case 'compileLine': {
        const { by, round, venue } = effect;
        const samples = readStroke(effect.samples, venue);
        if (!samples) this.apply({ type: 'line-compiled', by, round, result: { ok: false, reason: 'line-unreadable' } });
        else void validateLine(venue.id, samples).then(result => {
          if (!this.disposed) this.apply({ type: 'line-compiled', by, round, result });
        });
        break;
      }
      case 'fail': { const c=this.clientOf(effect.to); if(c) this.fail(c,effect.reason,effect.detail); break; }
      // B18a: joins are refused by the machine (room started or full), so a held seat can rejoin a started or full room.
      case 'lock': break;
      case 'unlock': void this.unlock(); break;
      case 'startRace': this.startRace(); break;
      // The race clock was frozen during staging; start the countdown without catching up the wait.
      case 'beginCountdown': this.accumulator=0; break;
      case 'resetRace': this.race=undefined; this.awaiting=[]; this.events=[]; break;
      case 'clearAbilities': this.awaiting=[]; break;
      case 'kick': {
        this.keys.delete(effect.id);
        this.reconnections.get(effect.id)?.reject(new Error('removed'));
        const client = this.clientOf(effect.id);
        if (client) this.fail(client, 'removed');
        this.voice?.leave(effect.id);
        client?.leave(4002);
        break;
      }
      case 'circuit': case 'schedule': this.recount(); break;
      // Settings change only in the lobby: held seats count, so a cut to the seated number locks it and a rise reopens it.
      case 'capacity': this.maxClients=effect.capacity; this.recount(); break;
      case 'withdrawCar': { const car=this.race?.racers[this.seats.findIndex(s=>s.id===effect.id)]; if(car){car.clearCommands();car.state.finished=true;} break; }
    }
  }
  private compatible(o: Options, track: TrackDefinition = this.track) {
    if (o.protocol!==DUEL_PROTOCOL || o.physics!==RULES.version || o.compiler!==COMPILER_VERSION || o.versions?.[track.id]!==track.version) throw new ServerError(409,'version-mismatch' satisfies DuelReason);
  }
  onAuth(_c: Client,o: Options,context?: AuthContext) {
    this.compatible(o);
    // An invite link names the room it was made for; a newer room reusing the code is not that room.
    if (o.since!==undefined && o.since!==this.machine.created) throw new ServerError(410,'invite-expired' satisfies DuelReason);
    // B18a: a seat key reattaches its Away seat in any phase (constant-time compare; failures count in the join limiter).
    // Same resolver as the HTTP guard (Colyseus' own ip prefers X-Real-IP, which would split the buckets; review 3).
    const ip=addressFrom(context?.headers?.get?.('x-forwarded-for'),context?.ip);
    if (o.seatKey!==undefined) {
      if (joinLimiter.blocked(ip)) throw new ServerError(429,'too-many-attempts' satisfies DuelReason);
      const held=this.heldBy(o.seatId,o.seatKey);
      // A wrong key counts like a failed join (the HTTP guard sees only matchmaking failures; review 3).
      if (held==='freed') { if (!context?.req) joinLimiter.fail(ip); throw new ServerError(409,'seat-freed' satisfies DuelReason); }
      // The right key while the seat is still attached (another tab, or a drop inside its 30 s window): keep the key.
      if (held==='busy') throw new ServerError(409,'seat-busy' satisfies DuelReason);
    }
    return { ip };
  }
  onJoin(c: Client,o: Options) {
    this.everJoined=true;
    if (o.seatKey!==undefined) {
      if(this.machine.visiblePhase==='preparing'&&o.drawingPreparation!==DRAWING_PREPARATION) throw new ServerError(409,'version-mismatch');
      // Re-checked here: another device may have taken the seat between auth and join.
      const held=this.heldBy(o.seatId,o.seatKey);
      if (held!=='ok') { if (held==='freed') joinLimiter.fail((c.auth as { ip?: string } | undefined)?.ip ?? 'unknown'); throw new ServerError(409,held==='busy'?'seat-busy':'seat-freed'); }
      this.seatOf.set(c.sessionId,o.seatId!); this.apply({type:'reconnect',id:o.seatId!,preparesDrawing:o.drawingPreparation===DRAWING_PREPARATION});
    } else {
      const outcome=this.machine.apply({type:'join',id:c.sessionId,name:o.name,paint:o.paint,versions:o.versions,preparesDrawing:o.drawingPreparation===DRAWING_PREPARATION},Date.now());
      if(outcome.refused) throw new ServerError(409,outcome.refused);
      this.run(outcome);
    }
    // A fresh key each time the seat is (re)attached; it is sent only to this client.
    // SYNC-01: a client that predicts its own car opts in to an owner-only checkpoint with each frame.
    if (o.ownCheckpoint===CHECKPOINT_VERSION) this.checkpointClients.add(c.sessionId); else this.checkpointClients.delete(c.sessionId);
    const id=this.sid(c), key=randomBytes(18).toString('base64url'); this.keys.set(id,key);
    c.send('seat',{id,key,created:this.machine.created});
  }
  /** B18a: the seat a client drives (its session id unless it rejoined an Away seat with that seat's key). */
  private seatOf=new Map<string,string>(); private keys=new Map<string,string>();
  private checkpointClients=new Set<string>();
  private reconnections = new Map<string, ReturnType<Room['allowReconnection']>>();
  private sid(c: Client) { return this.seatOf.get(c.sessionId) ?? c.sessionId; }
  private voiceSeat(c: Client) { const id=this.sid(c); return this.machine.seat(id)?.connected ? id : undefined; }
  private clientOf(seatId: string) { return this.clients.find(c=>this.sid(c)===seatId); }
  /** One authenticated occupant per seat: only an Away seat, with its current key ('busy': right key, seat still attached). */
  private heldBy(seatId: string|undefined, key: unknown): 'ok'|'busy'|'freed' {
    const seat=seatId===undefined?undefined:this.machine.seat(seatId), want=seatId===undefined?undefined:this.keys.get(seatId);
    if (!seat || !want || typeof key!=='string') return 'freed';
    const a=Buffer.from(key), b=Buffer.from(want);
    if (a.length!==b.length || !timingSafeEqual(a,b)) return 'freed';
    return seat.away ? 'ok' : 'busy';
  }
  private publish() {
    this.idleSince=Date.now();
    this.broadcast('room',this.view);
  }
  /** A typed error for one seat (src/duels/errors.ts); the client decides where it is shown. */
  private fail(c: Client, reason: DuelReason, detail?: string) { c.send('error', duelError(reason, detail)); }
  private sync(c: Client) {
    // B18a: the seat id and key first, so the first view already renders this device's own seat (review 4).
    const key=this.keys.get(this.sid(c)); if(key) c.send('seat',{id:this.sid(c),key,created:this.machine.created});
    c.send('room',this.view);
    if(this.machine.visiblePhase==='preparing')return;
    const seat=this.machine.seat(this.sid(c));
    if(seat?.samples) c.send('ownLine',{samples:seat.samples.map(p=>[p.x,p.z,p.time]),sequence:seat.lastSequence});
    if(this.race) { c.send('frame',this.frame()); const st=seat&&this.race.racers[this.seats.indexOf(seat)]?.state; if(st) c.send('cooldowns',{round:this.machine.round,hopReadyAt:st.hopReadyAt,thrustReadyAt:st.thrustReadyAt}); }
  }
  private startRace() {
    // The grid rotates every round (Q1: the back row and tie order change each race); round 1 keeps rotation 0.
    this.race=new LocalRace(this.seats.map(s=>s.route!),this.track,this.machine.laps,this.machine.round-1);
    // Seats sitting out (B15) are withdrawn before the first frame, so no client ever draws their car.
    this.seats.forEach((seat,i)=>{if(seat.sittingOut){const car=this.race!.racers[i];car.clearCommands();car.state.finished=true;}});
    this.sentCooldowns.clear();
    this.countdown=180; this.accumulator=0; this.events=[];
    this.publish(); this.sendFrame(); this.sendCheckpoints();
  }
  /** Builds and broadcasts one frame; build and enqueue (serialise + per-client send) are timed separately (B02b). */
  private sendFrame() {
    const frame = this.frame(), began = performance.now();
    this.broadcast('frame', frame);
    const ended = performance.now();
    stats.recordEnqueue(this.track.id, ended - began);
    if (ended - began >= 50) stats.stallMonitor?.record({
      kind: 'enqueue', circuit: this.track.id, tick: frame.tick, startedAt: began, endedAt: ended,
    });
  }
  private frame() {
    const began=performance.now(), race=this.race!;
    const order=race.standings().sort((a,b)=>Number(this.seats[a.player].withdrawn)-Number(this.seats[b.player].withdrawn));
    let rank=0, last:number|null=null;
    order.forEach((s,i)=>{if(this.seats[s.player].withdrawn) {s.rank=0; s.finished=false; s.finishTime=null;} else if(s.finished){const t=Math.round(s.finishTime!*100); if(t!==last)rank=i+1; s.rank=rank; last=t;} else s.rank=i+1;});
    const frame=packFrame({round:this.machine.round,tick:race.tick,countdown:this.countdown,cars:race.racers.map(r=>r.state),order,events:this.events});
    const ended = performance.now();
    stats.recordFrame(this.track.id, ended - began);
    if (ended - began >= 50) stats.stallMonitor?.record({
      kind: 'frame', circuit: this.track.id, tick: race.tick, startedAt: began, endedAt: ended,
    });
    return frame;
  }
  private advance(dt:number) {
    const phase=this.machine.phase;
    if (phase === 'racing' && this.race && dt >= 125 && stats.stallMonitor) {
      const endedAt = performance.now();
      stats.stallMonitor.record({ kind: 'tick-gap', circuit: this.track.id, tick: this.race.tick,
        startedAt: endedAt - dt, endedAt, discardedMs: Math.max(0, Math.round(dt - 250)) });
    }
    // Deadlines and host migration run on the machine's clock input in every phase (B15–B17).
    this.apply({type:'tick'});
    if(this.retire(Date.now())) return;
    if(phase==='staging'||phase==='drawing'||this.machine.phase==='staging') return;
    const race = this.race;
    if(!race || (phase!=='countdown' && phase!=='racing')) {
      // B26.1: a connected lobby with no Away seat still closes after 15 min idle.
      // An empty room, a live reservation, or an Away seat closes only through retire() (retainMs).
      const held=this.clients.length===0||this.machine.reserved.size>0||this.machine.seats.some(s=>s.away);
      if(!held && Date.now()-this.idleSince>15*60_000) void this.disconnect();
      return;
    }
    if(dt>250) stats.recordBehind(this.track.id,dt-250);
    this.accumulator+=Math.min(250,dt);
    // A catch-up can emit several snapshots and replies in one callback. Flush each socket once,
    // preserving every WebSocket message and its order. Leave normal ticks on the direct path.
    if (this.accumulator >= 4 * tickMs) this.batchMessages(() => this.stepRace(race));
    else this.stepRace(race);
  }
  private stepRace(race: LocalRace) {
    while(this.accumulator>=tickMs) {
      this.accumulator-=tickMs;
      if(this.countdown>0) {
        this.countdown--; if(!this.countdown) this.apply({type:'countdownEnded'});
      } else {
        const monitor = stats.stallMonitor, began = performance.now(), cpu = monitor && process.threadCpuUsage();
        race.step();
        const ended = performance.now();
        stats.recordStep(this.track.id, ended - began);
        if (monitor && cpu && ended - began >= 50) {
          const used = process.threadCpuUsage(cpu);
          monitor.record({ kind: 'step', circuit: this.track.id, tick: race.tick, startedAt: began,
            endedAt: ended, threadCpuMs: (used.user + used.system) / 1000 });
        }
        this.events.push(...race.drainEvents()); this.settleAbilities();
        if(race.time>15*60) this.seats.forEach((s,i)=>{if(!race.racers[i].state.finished)this.apply({type:'withdraw',id:s.id});});
        if(race.finished) {const finishes=race.standings().map(st=>({seat:this.seats[st.player].id,finishTime:st.finished&&!this.seats[st.player].withdrawn?st.finishTime:null}));const outcome=this.machine.apply({type:'raceFinished',finishes},Date.now());this.sendFrame();this.events=[];this.run(outcome);if(this.endAfterRace)this.endForUpdate();return;}
      }
      if((this.countdown||race.tick)%3===0) { this.sendFrame(); this.sendCheckpoints(); this.events=[]; this.sendCooldowns(); }
    }
  }
  /** Replies to commands the last step evaluated (in press order); each seat hears only its own. */
  private settleAbilities(){
    if(!this.awaiting.length||!this.race)return;
    this.awaiting=this.awaiting.filter(a=>{
      if(a.round!==this.machine.round)return false;
      const outcome=this.race!.racers[this.seats.indexOf(a.seat)]?.takeOutcome(a.ability);
      if(!outcome)return true;
      this.clientOf(a.seat.id)?.send('ability-result',{round:a.round,sequence:a.sequence,ability:a.ability,outcome,tick:this.race!.tick} satisfies AbilityResult);
      return false;
    });
  }
  /** SYNC-01: each opted-in seat's own car checkpoint on the frames ownCheckpointDue picks (more after a contact), sent only to that seat. */
  private sendCheckpoints() {
    if(!this.race||!this.checkpointClients.size)return;
    this.seats.forEach((seat,i)=>{
      const client=this.clientOf(seat.id), racer=this.race!.racers[i];
      if(!client||!racer||!this.checkpointClients.has(client.sessionId)) return;
      const checkpoint=racer.checkpoint();
      if(ownCheckpointDue(this.race!.tick,checkpoint)) client.send('own',{round:this.machine.round,tick:this.race!.tick,checkpoint});
    });
  }
  /** Each seat's own Thrust/Hop readiness, sent only to that seat and only when it changes (protocol 2). */
  private sendCooldowns(force=false) {
    if(!this.race)return;
    this.seats.forEach((seat,i)=>{
      const s=this.race!.racers[i]?.state;if(!s)return;
      const message={round:this.machine.round,hopReadyAt:s.hopReadyAt,thrustReadyAt:s.thrustReadyAt},key=message.round+':'+message.hopReadyAt+':'+message.thrustReadyAt;
      if(!force&&this.sentCooldowns.get(seat.id)===key)return;
      const client=this.clientOf(seat.id);
      if(client){client.send('cooldowns',message);this.sentCooldowns.set(seat.id,key);}
    });
  }
  async onDrop(c:Client) {
    const id = this.sid(c);
    this.voice?.leave(id);
    if (!this.apply({type:'drop',id}).reconnect) {
      // Colyseus calls only onDrop for this close, so finish here: a removed seat's bookkeeping (review 2026-12-06 finding 3).
      if (this.machine.removed.has(id)) this.onLeave(c, CloseCode.CONSENTED);
      else { this.seatOf.delete(c.sessionId); queueMicrotask(()=>this.retire(Date.now())); }
      return;
    }
    const reservation = this.allowReconnection(c, this.reconnectSeconds);
    this.reconnections.set(id, reservation);
    try { await reservation; } catch { /* onLeave finalizes the seat */ }
    finally { if (this.reconnections.get(id) === reservation) this.reconnections.delete(id); }
  }
  onReconnect(c:Client) {
    const id=this.sid(c);
    if(!this.keys.has(id)) { this.fail(c, 'removed'); c.leave(4002); return; }
    this.apply({type:'reconnect',id});
  }
  /** An explicit Home (consented) leaves for good; an expired reconnect window leaves the seat Away (B18a). */
  onLeave(c:Client,code?:number) {
    this.checkpointClients.delete(c.sessionId);
    const consented=code===CloseCode.CONSENTED;
    const id=this.sid(c); this.seatOf.delete(c.sessionId);
    this.voice?.leave(id);
    const car=this.race?.racers[this.seats.findIndex(s=>s.id===id)], carRunning=!!car&&!car.state.finished;
    this.apply(consented?{type:'leave',id,carRunning}:{type:'away',id,carRunning});
    if(!this.machine.seat(id)) this.keys.delete(id);
    // The last device out of a room with no Away seat closes it at once, as Colyseus auto-disposal did.
    queueMicrotask(()=>this.retire(Date.now()));
  }
  private count(circuit:string,seats:number) { this.counted={circuit,seats}; this.admission={circuit,seats}; openRooms.push(this.admission); stats.roomOpened(circuit,seats); }
  private uncount() { const at=openRooms.indexOf(this.admission!); if(at>=0) openRooms.splice(at,1); stats.roomClosed(this.counted!.circuit,this.counted!.seats); this.counted=undefined; this.admission=undefined; }
  /** Update actual-circuit stats and reserve load for every round already accepted in the schedule. */
  private recount() {
    const counted=this.counted, admission=this.admission;
    if(!counted||!admission)return;
    const circuit=this.machine.venue.id, seats=this.machine.capacity;
    if(counted.circuit!==circuit||counted.seats!==seats){stats.roomClosed(counted.circuit,counted.seats);stats.roomOpened(circuit,seats);this.counted={circuit,seats};}
    const settings=capacitySettings();
    admission.circuit=(this.machine.schedule??[]).reduce((heaviest,venue)=>circuitWeight(venue.id,settings)>circuitWeight(heaviest,settings)?venue.id:heaviest,circuit);
    admission.seats=seats;
  }
  onBeforeShutdown() {
    drain.on = true;
    const phase=this.machine.phase;
    if(phase==='countdown'||phase==='racing'){this.endAfterRace=true;this.drainTimer=setTimeout(()=>this.endForUpdate(),this.drainRaceMs);}
    else this.endForUpdate();
  }
  /** True once the empty room is closing: nobody connected or reserved, and no Away seat or retention over. */
  private retire(now: number) {
    // Before the creator's socket arrives the room is empty too: give the first join a minute (as the seat reservation does).
    if(!this.everJoined){ if(now-this.createdAt<60_000) return false; void this.disconnect(); return true; }
    if(this.clients.length||this.machine.reserved.size){this.emptySince=undefined;return false;}
    this.emptySince??=now;
    if(this.machine.seats.some(s=>s.away)&&now-this.emptySince<this.retainMs) return false;
    void this.disconnect(); return true;
  }
  /** Tells every seat why the room is closing (no reconnect window), then closes it. */
  private endForUpdate() {
    if(this.drainTimer)clearTimeout(this.drainTimer); this.drainTimer=undefined;
    this.voice?.phase('closed');
    this.broadcast('error',duelError('server-updating')); void this.disconnect(4003);
  }
  onDispose() { this.disposed = true; this.voice?.phase('closed'); if(this.drainTimer)clearTimeout(this.drainTimer); if(this.counted) this.uncount(); }
}
