import { Client, type Room } from '@colyseus/sdk';
import { OWN_CHECKPOINT_VERSION, type OwnCheckpointMessage } from './own-predictor';
import { DUEL_PROTOCOL, DRAWING_PREPARATION, duelVenues, offeredVenues, radioAvailableIn, unpackFrame, type AbilityOutcome, type AbilityResult, type Cooldowns, type WireFrame, type DuelVenue, type RoomView, type RaceFrame, type DrawingPacket, type RadioGrant, type RadioState } from './protocol';
import { RULES } from '../core/simulation';
import { COMPILER_VERSION } from '../core/route';
import type { Ability, DrawSample } from '../core/types';
import { duelEndpoint, forgetHeld, forgetSeat, heldSeat, latestHeldSeat, savedSeat, storeHeld, storeHeldMic, storeSeat, type HeldSeat } from './seat';
import { checkRoomCode, decodeSince, encodeSince } from './codes';
import { describeDuelError, duelError, duelErrorAction, DuelFailure, mapConnectionFailure, type ConnectionAttempt, type DuelError } from './errors';
import { judgeHealth, recheckWhileUpdating, RECHECK_WINDOW_MS, type HealthReply, type HealthVerdict } from './compatibility';
import { newerBuildDeployed } from '../app/stale-build';
import { DEFAULT_DUEL_LAPS, micIcon, Paddock, type EntryForm } from './paddock';
import { duelScreen, loadedToReport } from './screen';
import { CoachCards } from './coach';
import { cleanDriverName } from '../presentation/race-settings';
import { RoadsterRadio } from './radio';

interface Hooks {
  driver: { name: string; paint: string };
  finishes: readonly { id: string; name: string; color: string }[];
  saveDriver(driver: { name: string; paint: string }): void;
  versions: Record<string,number>;
  prepare(view:RoomView):void;
  draw(view:RoomView):void;
  frame(frame:RaceFrame,view:RoomView):void;
  ownLine(samples:DrawSample[]):void;
  /** The room went back to the lobby after a race: stop presenting that race. */
  lobby():void;
  home():void;
  radioMusic?(connected:boolean):void;
  /** Another driver is talking on Radio: the game mix ducks under the voice (owner 2026-12-09: Radio during races). */
  radioSpeaking?(others:boolean):void;
  /** SYNC-01 trial: predict your own car. The room then sends `own` checkpoints, and presses and replies are reported. */
  predictOwn?: boolean;
  ownCheckpoint?(message:OwnCheckpointMessage):void;
  ownPress?(ability:Ability,sequence:number,round:number):void;
  ownResult?(result:AbilityResult):void;
  /** B35.4: the drawing clock's warning ticks while your line is not sent yet. */
  clockWarning?(final:boolean):void;
  /** The circuit's artwork URL for the paddock background. */
  circuitArt?(circuit:string):string|undefined;
  /** The 3D scene can draw the room's circuit (course and grid); until then a racing room shows Loading circuit. */
  sceneReady?():boolean;
  /** The stroke being drawn right now, sent as a partial line when the drawing deadline cuts it off (B15). */
  currentStroke?():DrawSample[];
  /** Where your own car is drawn right now (diagnostics: display error against the server at press time). */
  abilityTiming?(stage:'press'|'sent'|'reply', at:number, data:{round:number;seat:number;ability:Ability;sequence:number;tick:number;outcome?:AbilityOutcome}):void;
  ownShown?():{x:number;z:number;buffered?:{x:number;z:number};display?:Record<string,unknown>}|undefined;
}
/** B19 4.2: the track intro before each drawing (skippable); 4 s since B34.5 (owner: longer waiting screens). */
export const INTRO_MS=4000;
export class DuelClient {
  private room?: Room;
  view?:RoomView;
  latest?:RaceFrame;
  private sequence=0;
  private cooldowns?:Cooldowns;
  /** A press made in the last countdown beat, sent with the first racing frame. */
  private queued?:{ability:Ability;pressedAt:number;tick:number};
  /** Sent commands awaiting the server's private reply, matched by round and sequence. */
  private pending:{round:number;sequence:number;ability:Ability;at:number;shown?:{x:number;z:number;buffered?:{x:number;z:number};display?:Record<string,unknown>}}[]=[];
  /** Your car's recent server positions by tick, to measure how far the drawn car was from the room. */
  private ownTrail:{tick:number;x:number;z:number;speed:number}[]=[];
  private measuring:{entry:DuelClient['commandLog'][number];shown:{x:number;z:number;buffered?:{x:number;z:number};display?:Record<string,unknown>};tick:number}[]=[];
  /** Development and test diagnostics: every command's outcome, or `unconfirmed` after 1.5 s. Never shown to players. */
  readonly commandLog:{round:number;sequence:number;ability:Ability;outcome:AbilityOutcome|'unconfirmed';roundTripMs?:number;displayErrorTicks?:number;bufferedErrorTicks?:number;display?:Record<string,unknown>}[]=[];
  /** Smoothed one-way delay to the room, from command round trips (ms). */
  oneWayMs=0;
  private roundDrawn=0;
  /** Circuits the room server offers; Fleet appears only once /health lists it. */
  private venues=offeredVenues(null);
  /** Seats per circuit from /health (B11/B12). */
  private maxSeats:Record<string,number>={};
  private paddock:Paddock;
  private readonly radio:RoadsterRadio;
  private readonly radioListeners=new AbortController();
  private radioPagePaused=false;
  private coach=new CoachCards();
  private get status(){return this.paddock.status;}
  private closed=false;
  private connecting=false;
  private menu=false;
  private disconnected=false;
  private waiting=false;
  /** Entry-screen controls the updating state disables; the invite field and saved seat are left alone. */
  private entry?:{buttons:HTMLButtonElement[];notice:HTMLElement;fillVenues():void;form:EntryForm};
  private updatingRun=0;
  get overlayOpen(){return this.paddock.open;}
  /** The paddock hides the whole scene: main skips rendering until it fades out. */
  get covering(){return this.paddock.covering;}
  get seatIndex(){return this.view?.drivers.findIndex(s=>s.id===this.ownId)??0;}
  constructor(private hooks:Hooks){
    if(import.meta.env.DEV)(window as unknown as {__roadsterDuel?:DuelClient}).__roadsterDuel=this;
    const color=new Map(hooks.finishes.map(f=>[f.id,f.color]));
    this.radio=new RoadsterRadio((type,data)=>{
      if(!this.closed&&!this.gone&&!this.disconnected)this.room?.send(type,data);
    },view=>{
      this.paddock.setRadio(view);
      this.hooks.radioMusic?.(view?.state==='joined'||view?.state==='reconnecting');
      this.hooks.radioSpeaking?.(!!view?.speakers.some(id=>id!==this.seatId));
      this.renderRadioHud(view);
    },undefined,enabled=>{if(this.room&&this.seatId)storeHeldMic(this.room.roomId,this.seatId,enabled);});
    this.paddock=new Paddock(paint=>color.get(paint)??'#8a96a3',circuit=>hooks.circuitArt?.(circuit),{
      start:()=>this.room?.send('start'),
      restart:()=>this.view&&this.room?.send('rematch',{round:this.view.round,vote:'same'}),
      settings:(circuit,laps,capacity)=>this.room?.send('settings',{circuit,laps,capacity}),
      grandPrix:schedule=>{const v=this.view;if(v)this.room?.send('settings',{circuit:schedule?.[0]??v.circuit,laps:v.laps,capacity:v.capacity,grandPrix:schedule});},
      next:()=>this.room?.send('next',{round:this.view?.round}),
      lobby:()=>this.view&&this.room?.send('lobby',{round:this.view.round}),
      profile:(name,paint)=>{
        if(this.view?.phase==='lobby'&&this.view.driverProfiles&&!this.disconnected&&this.hooks.finishes.some(f=>f.id===paint))
          this.room?.send('driver-profile',{name:cleanDriverName(name,0),paint});
      },
      remove:id=>this.room?.send('remove',{id}),
      resume:()=>this.resume(),
      skipIntro:()=>{this.introUntil=0;this.present();},
      home:()=>this.leave(),
      radio:this.radio,
    });
    const signal=this.radioListeners.signal;
    const hideRadio=()=>{this.radioPagePaused=true;this.radio.leave();this.radio.offer();};
    const showRadio=()=>{this.radioPagePaused=false;this.offerRadio();};
    document.addEventListener('visibilitychange',()=>{if(document.hidden)hideRadio();else showRadio();},{signal});
    window.addEventListener('pagehide',hideRadio,{signal});
    window.addEventListener('pageshow',event=>{if(event.persisted)showRadio();},{signal});
    document.addEventListener('freeze',hideRadio,{signal});
    document.addEventListener('resume',showRadio,{signal});
    if(import.meta.env.DEV)(window as unknown as {__roadsterDuel?:DuelClient}).__roadsterDuel=this;
  }
  private venueList(ids:readonly string[]=this.venues){return ids.map(id=>({id,name:duelVenues[id as DuelVenue]??id}));}
  open(initialCode='', {reclaimed,rejoinOnly=false}:{reclaimed?:Room;rejoinOnly?:boolean}={}) {
    const invite=initialCode?checkRoomCode(initialCode):undefined;
    const form=this.paddock.entry(this.venueList(),!!invite?.ok&&!rejoinOnly);
    const fillVenues=()=>form.setVenues(this.venueList());
    // Ask the server which circuits it offers; this also starts waking a sleeping free instance.
    if(duelEndpoint&&!rejoinOnly)void this.probe(20_000).then(verdict=>{
      if(this.closed)return;
      if(verdict.kind==='ok'){this.venues=verdict.venues;this.maxSeats=verdict.maxSeats??{};fillVenues();}
      else if(verdict.kind==='updating')void this.enterUpdating(verdict);
    });
    form.code.value=invite?.ok?invite.code:'';
    form.create.onclick=()=>{void this.connect('',{circuit:form.circuit() as DuelVenue,laps:form.laps()});};
    form.join.onclick=()=>{const check=checkRoomCode(form.code.value);if(check.ok){void this.connect(check.code);}else this.status.textContent=check.reason==='old-invite'?describeDuelError(duelError('old-invite')):'Enter the room code from your invite, for example TIGER7.';};
    // B18a: one tap back into a room where this device still holds a seat (no code typing).
    const held=latestHeldSeat(),rejoin=held&&form.addAction('Rejoin your race',()=>{void this.connect(held.code,{rejoinOnly:true});});
    if(rejoin){rejoin.dataset.rejoin=held.code;rejoin.setAttribute('aria-label',`Rejoin your race in room ${held.code}`);}
    this.entry={buttons:[form.create,form.join,...(rejoin?[rejoin]:[])],notice:form.notice,fillVenues,form};
    if(invite?.ok&&!reclaimed&&!rejoinOnly&&savedSeat(invite.code)){
      // A saved seat whose quick reclaim failed during startup: offer it explicitly.
      const saved=form.addAction('Rejoin race',()=>void this.connect(invite.code,{rejoinOnly:true}));
      saved.dataset.rejoin=invite.code;
      this.entry.buttons.push(saved);
    }
    if(invite&&!invite.ok)this.status.textContent=invite.reason==='old-invite'?describeDuelError(duelError('old-invite')):'This invite link is not valid. Ask for a new one.';
    if(invite?.ok&&(reclaimed||rejoinOnly))void this.connect(invite.code,{reclaimed,rejoinOnly});
  }
  /** Aborts every /health request and recheck in flight when the player leaves. */
  private probes=new AbortController();
  private async probe(timeout:number):Promise<HealthVerdict>{
    const url=new URL(duelEndpoint!);url.protocol=url.protocol==='wss:'?'https:':url.protocol==='ws:'?'http:':url.protocol;
    const abort=new AbortController();const timer=setTimeout(()=>abort.abort(),timeout);
    const leaving=()=>abort.abort();this.probes.signal.addEventListener('abort',leaving);
    let reply:HealthReply;
    try{const response=await fetch(new URL('/health',url),{signal:abort.signal,cache:'no-store'});reply={kind:'http',status:response.status,body:await response.json().catch(()=>null)};}
    catch{reply=abort.signal.aborted?{kind:'timeout'}:{kind:'error'};}
    finally{clearTimeout(timer);this.probes.signal.removeEventListener('abort',leaving);}
    return judgeHealth(reply,{protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,tracks:this.hooks.versions});
  }
  /**
   * "Online play is updating": Create and Join stay disabled while /health is rechecked for up to 15 s. Then
   * Reload game if a newer website build is deployed (this is the entry screen, never drawing or racing),
   * otherwise Try again. The invite in the address and the saved seat are kept for the next attempt.
   */
  private async enterUpdating(first:HealthVerdict){
    const entry=this.entry;if(!entry||this.closed)return;
    const run=++this.updatingRun;
    entry.buttons.forEach(b=>b.disabled=true);this.status.textContent='';
    const say=(detail:string,action?:{label:string;run:(b:HTMLButtonElement)=>void})=>Paddock.updating(entry.notice,detail,action);
    say('Checking again…');
    const stopped=()=>this.closed||run!==this.updatingRun;
    const delay=(ms:number)=>new Promise<void>(r=>{const t=setTimeout(r,ms);this.probes.signal.addEventListener('abort',()=>{clearTimeout(t);r();},{once:true});});
    const verdict=await recheckWhileUpdating({probe:left=>this.probe(left),delay,now:()=>performance.now(),stopped},first);
    if(this.closed||run!==this.updatingRun)return;
    if(verdict.kind!=='updating'){
      entry.buttons.forEach(b=>b.disabled=false);entry.notice.hidden=true;
      if(verdict.kind==='ok'){this.venues=verdict.venues;this.maxSeats=verdict.maxSeats??{};entry.fillVenues();}
      return;
    }
    const newer=await newerBuildDeployed().catch(()=>false);
    if(this.closed||run!==this.updatingRun)return;
    const action={label:newer?'Reload game':'Try again',run:newer?()=>location.reload():(b:HTMLButtonElement)=>{b.disabled=true;void this.probe(RECHECK_WINDOW_MS).then(v=>this.enterUpdating(v.kind==='asleep'?{kind:'updating',ahead:verdict.ahead}:v));}};
    say(newer?'A newer version of the game is ready.':verdict.ahead==='server'?'Online races need the newest version of the game, which is still being published.':'The race server is being updated. This usually takes a few minutes.',action);
  }
  private async connect(code:string,options:{circuit?:DuelVenue;laps?:number;reclaimed?:Room;rejoinOnly?:boolean}={}) {
    const {circuit='coastal-launch',laps=DEFAULT_DUEL_LAPS,reclaimed,rejoinOnly}=options;
    if(this.connecting||this.closed)return;
    if(!duelEndpoint){this.status.textContent=describeDuelError(duelError('not-configured'));return;}
    this.connecting=true;this.status.textContent='Connecting to the race server…';
    const wake=window.setTimeout(()=>{this.status.textContent='Waking race server… The first room can take a minute.';},2500);
    let attempt:ConnectionAttempt=code?'join':'create';
    try {
      let room = reclaimed;
      if (!room) {
        // Wake a sleeping free instance before the SDK starts its shorter seat-reservation timeout.
        const verdict=await this.probe(100_000);
        if(verdict.kind==='asleep')throw new DuelFailure(duelError('server-asleep'));
        if(verdict.kind==='unreachable')throw new DuelFailure(duelError('server-unreachable'));
        if(verdict.kind==='updating'){this.status.textContent='';void this.enterUpdating(verdict);return;}
        this.venues=verdict.venues;this.maxSeats=verdict.maxSeats??{};
        if(this.closed)return;
        if(rejoinOnly)this.entry?.fillVenues();
        const client=new Client(duelEndpoint);
        // Joining from an invite link names the room it was made for (its creation stamp); a typed code does not.
        const link=new URL(location.href),since=code&&link.searchParams.get('duel')?.toUpperCase()===code?decodeSince(link.searchParams.get('since')):undefined;
        const options={protocol:DUEL_PROTOCOL,drawingPreparation:DRAWING_PREPARATION,physics:RULES.version,compiler:COMPILER_VERSION,versions:this.hooks.versions,...this.hooks.driver,circuit,laps,...(since!==undefined?{since}:{}),...(this.hooks.predictOwn?{ownCheckpoint:OWN_CHECKPOINT_VERSION}:{})};
        const token=code && savedSeat(code), held=code?heldSeat(code):undefined;
        // A held seat belongs to a specific room instance. The code alone may now point to another race.
        const rejoin=async(seat:HeldSeat)=>{
          const {id,key,created}=seat;
          attempt='rejoin';
          try{return await client.joinById(code,{...options,since:created,seatId:id,seatKey:key});}
          catch(error){
            const failure=mapConnectionFailure(error,attempt);
            if(failure.reason==='room-ended'||failure.reason==='seat-freed')this.forgetRejoin(code,undefined,seat);
            throw new DuelFailure(failure);
          }
        };
        if(token){
          attempt='reconnect';
          try{room=await client.reconnect(token);}
          catch(error){
            const failure=mapConnectionFailure(error,attempt);
            if(failure.reason==='seat-expired'&&held){
              forgetSeat(token);
              room=await rejoin(held);
            }else{
              if(failure.reason==='room-ended'||failure.reason==='seat-expired')this.forgetRejoin(code,token,held);
              throw new DuelFailure(failure);
            }
          }
        }else if(held){
          room=await rejoin(held);
        }else if(rejoinOnly){
          this.forgetRejoin(code);
          throw new DuelFailure(duelError('seat-expired'));
        }else{
          room=code?await client.joinById(code,options):await client.create('private_duel',options);
        }
      }
      if(this.closed){await room.leave();return;}
      this.room=room;storeSeat(room.reconnectionToken);
      const address=new URL(location.href);if(address.searchParams.get('duel')!==room.roomId)address.searchParams.delete('since');address.searchParams.set('duel',room.roomId);history.replaceState(null,'',address);
      room.onMessage('room',(view:RoomView)=>this.receive(view));
      room.onMessage('seat',(seat:{id:string;key:string;created:number})=>{
        if(this.closed||this.gone||this.room!==room)return;
        const changed=this.seatId!==seat.id;
        this.seatId=seat.id;storeHeld(room.roomId,seat);
        if(changed){
          this.radio.restoreMicPreference(heldSeat(room.roomId)?.micOn===true);
          this.offerRadio();
          if(this.view)this.present();
        }
      });
      room.onMessage('frame',(wire:WireFrame)=>{
        const frame=unpackFrame(wire);
        if(this.closed||this.gone||!this.view||frame.round!==this.view.round)return;
        const own=frame.cars[this.seatIndex];
        if(own&&this.cooldowns?.round===frame.round){own.hopReadyAt=this.cooldowns.hopReadyAt;own.thrustReadyAt=this.cooldowns.thrustReadyAt;}
        this.latest=frame;
        if(own){this.ownTrail.push({tick:frame.tick,x:own.position.x,z:own.position.z,speed:own.speed});if(this.ownTrail.length>120)this.ownTrail.shift();this.measure();}
        if(this.queued&&!frame.countdown&&this.view.phase==='racing'){const {ability,pressedAt,tick}=this.queued;this.queued=undefined;this.send(ability,pressedAt,tick);}
        this.expirePending();
        this.hooks.frame(frame,this.view);
        if(this.view.phase==='results')this.present();
      });
      // One current-room guard for every callback after a terminal close (B18a follow-up 4).
      const live=()=>!this.closed&&!this.gone&&this.room===room;
      room.onMessage('cooldowns',(c:Cooldowns)=>{if(live())this.cooldowns=c;});
      room.onMessage('ability-result',(r:AbilityResult)=>{if(live())this.settle(r);});
      room.onMessage('own',(m:OwnCheckpointMessage)=>{if(live())this.hooks.ownCheckpoint?.(m);});
      room.onMessage('ownLine',(data:{samples:DrawingPacket;sequence:number})=>{if(!live())return;this.sequence=Math.max(this.sequence,data.sequence);this.hooks.ownLine(data.samples.map(([x,z,time])=>({x,z,time})));});
      room.onMessage('error',(error:DuelError)=>{
        if(!live())return;
        if(error.reason==='removed'){
          this.endRoom(room,4002);
          void room.leave().catch(()=>{});
        }else this.roomError(error);
      });
      room.onMessage('voice-grant',(grant:RadioGrant)=>{if(live()&&!this.disconnected)void this.radio.grant(grant);});
      room.onMessage('voice-state',(state:RadioState)=>{if(live()&&!this.disconnected)this.radio.state(state);});
      room.onDrop(()=>{if(!live())return;this.disconnected=true;this.preparationSent=undefined;this.radio.offer();this.pending=[];this.queued=undefined;this.present();});
      room.onReconnect(()=>{if(!live())return;this.disconnected=false;storeSeat(room.reconnectionToken);room.send('sync');this.present();});
      // A tab can receive a close callback while navigating away. Retain its
      // credential through reload; the explicit Home action releases the seat.
      room.onLeave((code:number)=>this.endRoom(room,code));
      room.send('sync');
    }catch(e){if(!this.closed)this.connectionError(mapConnectionFailure(e,attempt),()=>void this.connect(code,options));}
    finally{clearTimeout(wake);this.connecting=false;delete this.paddock.dialog.dataset.connecting;}
  }
  private endRoom(room:Room,code:number){
    if(this.closed||this.gone||this.room!==room)return;
    this.gone=true;this.pending=[];this.queued=undefined;
    this.radio.offer();this.radioListeners.abort();this.stopRoomTimers();
    const removed=code===4002;
    if(removed||code===4003){
      const token=savedSeat(room.roomId);if(token)forgetSeat(token);
      storeHeld(room.roomId,null);
    }
    if(removed){room.reconnection.enabled=false;this.clearRoomInvite();}
    this.paddock.message(removed?'removed':'closed',removed?'Removed from room':'Room closed',
      removed?describeDuelError(duelError('removed')):code===4003?describeDuelError(duelError('server-updating')):undefined,
      []);
  }
  private forgetRejoin(code:string,token?:string,held?:HeldSeat){
    if(token)forgetSeat(token);
    if(held)forgetHeld(code,held.key);
    const entry=this.entry;
    if(!entry||savedSeat(code)||heldSeat(code))return;
    entry.buttons=entry.buttons.filter(button=>{
      if(button.dataset.rejoin!==code)return true;
      button.remove();return false;
    });
  }
  private receive(view:RoomView) {
    if(this.closed||this.gone)return;
    // The address is the invite: its circuit hint follows the room's current circuit (so a new guest preloads the
    // right scene); the room code and creation stamp never change.
    if (this.room && (!this.view || this.view.circuit !== view.circuit)) {
      const invite = new URL(location.href);
      invite.searchParams.set('duelCircuit', view.circuit);
      if (!this.view) invite.searchParams.set('since', encodeSince(view.created * 1000));
      history.replaceState(null, '', invite);
    }
    const previousPhase=this.view?.phase, previousPreparation=this.view?.preparation;
    if(view.phase==='lobby'){this.roundDrawn=0;this.waiting=false;this.latest=undefined;this.menu=false;this.queued=undefined;this.pending=[];}
    if(view.phase==='lobby'&&previousPhase&&previousPhase!=='lobby')this.hooks.lobby();
    if(this.view?.round!==view.round){this.ownTrail=[];this.measuring=[];this.latest=undefined;this.sequence=0;this.waiting=false;this.menu=false;this.queued=undefined;this.pending=[];this.cooldowns=undefined;}
    this.view=view;
    if(view.phase==='lobby'&&view.driverProfiles){
      const own=view.drivers.find(driver=>driver.id===this.ownId);
      if(own&&(own.name!==this.hooks.driver.name||own.paint!==this.hooks.driver.paint)
        &&this.hooks.finishes.some(f=>f.id===own.paint)){
        this.hooks.driver={name:own.name,paint:own.paint};
        this.hooks.saveDriver(this.hooks.driver);
      }
    }
    this.offerRadio();this.reportLoaded();this.trackDeadline();
    if(view.preparation&&view.preparation.attempt!==previousPreparation?.attempt){
      this.startIntro();
      this.hooks.prepare({...view,circuit:view.preparation.circuit});
    }else if(previousPreparation&&!view.preparation){
      clearTimeout(this.introTimer);this.introUntil=0;
      if(view.phase!=='drawing')this.hooks.prepare(view);
    }
    if(view.phase==='results'&&previousPhase!=='results'){
      if(this.latest)this.hooks.frame({...this.latest,events:[]},view);
      else if(previousPreparation)this.room?.send('sync');
    }
    if(view.phase==='drawing' && this.roundDrawn!==view.round){
      this.roundDrawn=view.round;
      if(!view.preparedDrawing)this.startIntro();
      this.hooks.draw(view);
    }
    this.present();
  }
  private startIntro(){
    this.introUntil=performance.now()+INTRO_MS;
    clearTimeout(this.introTimer);
    this.introTimer=window.setTimeout(()=>{this.introTimer=undefined;this.present();},INTRO_MS);
  }
  private preparationSent?:number;
  private reportPreparation(view:RoomView,sceneReady:boolean){
    const prep=view.preparation,own=view.drivers.find(driver=>driver.id===this.ownId);
    if(!prep||!own?.connected||this.disconnected||!sceneReady||performance.now()<this.introUntil||
      prep.ready.includes(own.id)||this.preparationSent===prep.attempt)return;
    this.preparationSent=prep.attempt;
    this.room?.send('drawing-ready',{round:view.round,attempt:prep.attempt});
  }
  private offerRadio(){
    const view=this.view;
    this.radio.offer(view&&this.seatId&&!this.closed&&!this.gone&&!this.disconnected&&!this.radioPagePaused&&!document.hidden&&radioAvailableIn(view.phase)?view.radio?.generation:undefined);
    this.renderRadioHud();
  }
  /** Radio's mic button while the paddock is away (drawing, staging, countdown, racing): owner 2026-12-09. */
  private radioHudButton?:HTMLButtonElement;
  private renderRadioHud(radio=this.radio.status){
    const phase=this.view?.phase;
    const show=!!radio&&(radio.state==='joined'||radio.state==='reconnecting')&&!this.closed&&!this.gone&&!!phase&&phase!=='lobby'&&phase!=='results';
    if(!show){if(this.radioHudButton)this.radioHudButton.hidden=true;return;}
    let b=this.radioHudButton;
    if(!b){
      b=this.radioHudButton=document.createElement('button');
      b.type='button';b.className='radio-hud';b.append(micIcon());
      b.addEventListener('click',()=>this.radio.toggleMic());
      document.body.append(b);
    }
    const on=radio.mic==='on';
    b.hidden=false;b.dataset.mic=on?'on':'muted';
    b.dataset.speaking=String(radio.speakers.some(id=>id!==this.seatId));
    b.setAttribute('aria-label',on?'Mute Radio mic':'Unmute Radio mic');b.setAttribute('aria-pressed',String(on));
    b.disabled=radio.state!=='joined'||radio.mic==='starting';
  }
  /** Renders the paddock for the room's current state (src/duels/screen.ts decides, src/duels/paddock.ts draws). */
  private present(){
    const view=this.view;if(!view||!this.room||this.gone)return;
    const sceneReady=this.hooks.sceneReady?.()??true;
    this.reportPreparation(view,sceneReady);
    const screen=duelScreen({view,sessionId:this.ownId,connection:this.disconnected?'reconnecting':'connected',sceneReady,sendingLine:this.waiting,menu:this.menu,order:this.latest?.order,intro:performance.now()<this.introUntil});
    this.paddock.raceBehind=view.phase==='countdown'||view.phase==='racing';
    if(this.drawingClock)this.drawingClock.box.hidden=screen.kind!=='race'||view.phase!=='drawing';
    if(screen.kind==='race'){this.paddock.close();return;}
    const tip=screen.kind==='results'&&screen.grandPrix?undefined:this.coach.next(screen.kind,screen.isHost);
    this.paddock.room(screen,{code:this.room.roomId,link:location.href,venues:this.venueList(),maxSeats:this.maxSeats,finishes:view.driverProfiles?this.hooks.finishes:undefined,coach:tip&&{id:tip,dismiss:()=>{this.coach.dismiss(tip);this.present();}}});
    this.deadlineTick();
  }
  /** While a racing room's scene is still loading, the paddock shows Loading circuit; main calls this once it can draw. */
  sceneChanged(){this.reportLoaded();if(this.view&&(this.view.phase==='preparing'||this.view.phase==='staging'||this.view.phase==='countdown'||this.view.phase==='racing'))this.present();}
  /** B16: tells the room once per round that this device can draw the circuit, so the countdown can start. */
  private loadedRound=-1;
  /** B15: the drawing deadline on this device's clock, its on-screen counter, and the round a cut-off stroke was sent for. */
  private introUntil=0;private introTimer?:number;
  /** The room closed this session (update, removal, leave): nothing room-timed may render or upload after it (B19 review 1). */
  private gone=false;
  /** B18a: the seat this device drives (its session id, unless it rejoined an Away seat). */
  private seatId?:string;
  private get ownId(){return this.seatId??this.room?.sessionId;}
  private stopRoomTimers(){this.drawingClock?.box.remove();this.drawingClock=undefined;this.paddock.timeLeft();clearInterval(this.deadlineTicker);this.deadlineTicker=undefined;clearTimeout(this.introTimer);this.introTimer=undefined;}
  private deadlineEnds=0;private partialRound=-1;private deadlineTicker?:number;
  private drawingClock?:{box:HTMLElement;label:HTMLElement;value:HTMLElement};
  private warnedSecond='';
  /** Planning markup is replaced between sectors and preview. Keep the same clock and deadline. */
  mountDrawingClock(guide:HTMLElement|null){
    if(guide&&this.drawingClock)guide.prepend(this.drawingClock.box);
  }
  private trackDeadline(){
    const v=this.view;if(!v?.deadline){this.deadlineTick();return;}
    this.deadlineEnds=performance.now()+v.deadline.remainingMs;
    if(v.phase==='drawing'&&!this.drawingClock){
      const box=document.createElement('div'),label=document.createElement('span'),value=document.createElement('strong');
      box.className='duel-deadline';
      box.hidden=true;
      box.setAttribute('role','timer');
      box.setAttribute('aria-label','Drawing time left');
      box.setAttribute('aria-live','off');
      label.setAttribute('aria-hidden','true');
      box.append(label,value);
      this.drawingClock={box,label,value};
    }
    this.deadlineTick();
    this.deadlineTicker??=window.setInterval(()=>this.deadlineTick(),250);
  }
  private deadlineTick(){
    const v=this.view;
    if(this.gone||!v?.deadline){this.paddock.timeLeft();clearInterval(this.deadlineTicker);this.deadlineTicker=undefined;return;}
    const left=Math.max(0,this.deadlineEnds-performance.now()), seconds=Math.ceil(left/1000);
    if(v.phase==='drawing'&&this.drawingClock){
      const {box,label,value}=this.drawingClock, text=`${seconds} s`;
      const caption=v.finalDrawing?'Final seconds':'Time left';
      if(label.textContent!==caption){
        label.textContent=caption;
        box.setAttribute('aria-label',v.finalDrawing?'Final drawing time left':'Drawing time left');
      }
      if(value.textContent!==text)value.textContent=text;
      box.toggleAttribute('data-urgent',left<10_000);
      // One tick per second from 5 s while your line is not sent yet; the last 3 s sound brighter.
      const mine=v.drivers.find(d=>d.id===this.ownId);
      if(seconds>=1&&seconds<=5&&mine&&!mine.ready&&!this.waiting&&this.warnedSecond!==`${v.round}:${seconds}`){this.warnedSecond=`${v.round}:${seconds}`;this.hooks.clockWarning?.(seconds<=3);}
    }
    this.paddock.timeLeft(seconds);
    if(v.phase!=='drawing')return;
    const own=v.drivers.find(d=>d.id===this.ownId);
    if(left<=0&&own&&!own.ready&&this.partialRound!==v.round){
      this.partialRound=v.round;const stroke=this.hooks.currentStroke?.()??[];
      if(stroke.length>=4)this.room?.send('line',{round:v.round,partial:true,samples:stroke.map(p=>[p.x,p.z,p.time])});
    }
  }
  private reportLoaded(){const round=loadedToReport(this.view,this.loadedRound,this.hooks.sceneReady?.()===true);if(round!==undefined){this.loadedRound=round;this.room?.send('loaded',{round});}}
  lock(samples:DrawSample[]){
    if(!samples.length||!this.room||!this.view)return;
    if(this.view.finalDrawing&&performance.now()>=this.deadlineEnds){this.deadlineTick();return;}
    const start=samples[0].time;this.waiting=true;
    this.room.send('line',{round:this.view.round,samples:samples.map(p=>[p.x,p.z,p.time-start])});this.present();
  }
  /**
   * Room errors by category. Drawing: back to your retained line. Lobby: a status line in the lobby or on
   * Results, keeping selections. Connection errors arrive through connect() instead.
   */
  private roomError(error:DuelError){
    const text=describeDuelError(error);
    if(error.category==='drawing'){
      this.waiting=false;
      if(this.paddock.open)this.present();
      if(!this.paddock.open||this.paddock.shownTitle==='Waiting for lines')this.paddock.message('check-line','Check your line',undefined,[{label:'Return to drawing',action:()=>this.paddock.close(),primary:true}]);
      this.status.textContent=text;
    }else if(error.category==='lobby'){
      this.paddock.clearPhaseRequest();
      if(this.view?.phase==='lobby'){this.paddock.settingsRejected();this.present();}
      if(this.view?.phase==='lobby'||this.view?.phase==='results')this.status.textContent=text;
    }
    else this.connectionError(error);
  }
  /** Connection errors on the entry screen, with the action that fits (Create/Join stay available for a new code). */
  private connectionError(error:DuelError,retry?:()=>void){
    this.status.replaceChildren(describeDuelError(error));
    const action=duelErrorAction(error);
    if(action==='updating'){void this.probe(20_000).then(v=>this.enterUpdating(v.kind==='updating'?v:{kind:'updating',ahead:'server'}));return;}
    if(action==='retry'&&retry)Paddock.statusAction(this.status,'Try again',()=>{this.status.textContent='';retry();});
  }
  press(ability:Ability){
    if(this.gone||this.menu||this.disconnected||!this.latest)return;
    // Within the last countdown beat a press is held and sent at GO; earlier presses are ignored.
    if(this.view?.phase==='countdown'){if(this.latest.countdown>0&&this.latest.countdown<=60)this.queued={ability,pressedAt:performance.now(),tick:this.latest.tick};return;}
    if(this.view?.phase!=='racing')return;
    this.send(ability,performance.now(),this.latest.tick);
  }
  private send(ability:Ability,pressedAt:number,pressTick:number){
    if(!this.room||!this.view||!this.latest)return;
    const command={round:this.view.round,ability,sequence:++this.sequence,tick:this.latest.tick};
    const at=performance.now();
    if(this.hooks.abilityTiming){
      const data={...command,seat:this.seatIndex};
      this.hooks.abilityTiming('press',pressedAt,{...data,tick:pressTick});
      this.hooks.abilityTiming('sent',at,data);
    }
    this.room.send('ability',command);
    this.hooks.ownPress?.(ability,command.sequence,command.round);
    this.pending.push({round:command.round,sequence:command.sequence,ability,at,shown:this.hooks.ownShown?.()});
  }
  private log(entry:DuelClient['commandLog'][number]){this.commandLog.push(entry);if(this.commandLog.length>50)this.commandLog.shift();}
  /** The server's private reply. Button feedback and recharge rings already come from frames and cooldowns. */
  private settle(r:AbilityResult){
    const at=performance.now();
    this.hooks.abilityTiming?.('reply',at,{...r,seat:this.seatIndex});
    this.hooks.ownResult?.(r);
    const i=this.pending.findIndex(p=>p.round===r.round&&p.sequence===r.sequence);
    if(i<0)return;
    const [p]=this.pending.splice(i,1),roundTrip=at-p.at;
    this.oneWayMs=this.oneWayMs?this.oneWayMs*.8+roundTrip/2*.2:roundTrip/2;
    const entry={round:r.round,sequence:r.sequence,ability:r.ability,outcome:r.outcome,roundTripMs:Math.round(roundTrip)} as DuelClient['commandLog'][number];
    this.log(entry);
    // How far (in ticks of travel) the car you saw was from the car the room moved when it applied the press;
    // measured once a frame at or after that tick has arrived.
    if(p.shown){this.measuring.push({entry,shown:p.shown,tick:r.tick});this.measure();}
  }
  private measure(){
    this.measuring=this.measuring.filter(m=>{
      const k=this.ownTrail.findIndex(e=>e.tick>=m.tick),b=this.ownTrail[k],a=this.ownTrail[k-1]??b;
      if(!b)return this.measuring.length<20;
      if(b.speed>1){
        const t=(m.tick-a.tick)/Math.max(1,b.tick-a.tick),x=a.x+(b.x-a.x)*t,z=a.z+(b.z-a.z)*t,ticks=(p:{x:number;z:number})=>Math.round(Math.hypot(p.x-x,p.z-z)/b.speed*60*10)/10;
        m.entry.displayErrorTicks=ticks(m.shown);
        // For comparison: where the 100 ms buffer alone would have drawn your car.
        if(m.shown.buffered)m.entry.bufferedErrorTicks=ticks(m.shown.buffered);
        if(m.shown.display)m.entry.display=m.shown.display;
      }
      return false;
    });
  }
  /** Commands with no reply after 1.5 s stay unconfirmed in diagnostics only. */
  private expirePending(){
    const now=performance.now();
    this.pending=this.pending.filter(p=>{if(now-p.at<=1500)return true;this.log({round:p.round,sequence:p.sequence,ability:p.ability,outcome:'unconfirmed'});return false;});
  }
  pause(){this.menu=true;this.present();}
  private resume(){this.menu=false;this.paddock.close(true);this.present();}
  leave(){
    this.radio.leave();this.radio.offer();this.radioListeners.abort();this.radioHudButton?.remove();this.radioHudButton=undefined;
    this.closed=true;this.probes.abort();this.paddock.remove();storeSeat(null);if(this.room)storeHeld(this.room.roomId,null);
    // The floating deadline counter and the intro timer belong to the room (B19: none survive on the home screen).
    this.stopRoomTimers();
    if(this.room)void this.room.leave().catch(()=>{});
    this.clearRoomInvite();
    this.hooks.home();
  }
  private clearRoomInvite(){
    const url=new URL(location.href);url.searchParams.delete('duel');url.searchParams.delete('duelCircuit');url.searchParams.delete('since');history.replaceState(null,'',url);
  }
}
