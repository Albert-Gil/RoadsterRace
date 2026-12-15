import { afterAll, beforeAll, describe, expect, it } from 'vitest';
import { Server, matchMaker } from '@colyseus/core';
import { WebSocketTransport } from '@colyseus/ws-transport';
import { Client, type Room } from '@colyseus/sdk';
import { createServer } from 'node:http';
import type { AddressInfo } from 'node:net';
import { DuelRoom, drain, duelTracks } from '../../server/duel-room';
import { stats } from '../../server/stats';
import { joinLimiter } from '../../server/join-limiter';
import { createPracticeSamples, compileRoute, COMPILER_VERSION } from '../../src/core/route';
import { LocalRace } from '../../src/core/local-race';
import { RULES } from '../../src/core/simulation';
import { findCircuit } from '../../src/content/circuits';
import { DUEL_PROTOCOL, offeredVenues, unpackFrame, type WireFrame, type RaceFrame, type RoomView } from '../../src/duels/protocol';
// Room transitions here run without the B34.5 minimum waiting screens (covered in room-machine.test.ts).
process.env.DUEL_TEST_SERVER ??= '1'; process.env.DUEL_WAIT_MIN_MS ??= '0';

const delay=(ms:number)=>new Promise(resolve=>setTimeout(resolve,ms));
async function until(predicate:()=>unknown){
  const deadline=Date.now()+6500;
  while(!predicate() && Date.now()<deadline)await delay(8);
  expect(predicate()).toBeTruthy();
}
class Driver {
  view?:RoomView;
  frame?:RaceFrame;
  error?:{category:string;reason:string;detail?:string};
  line:unknown;
  cooldowns?:{round:number;hopReadyAt:number;thrustReadyAt:number};
  frames:RaceFrame[]=[];
  results:{round:number;sequence:number;ability:string;outcome:string}[]=[];
  constructor(readonly room:Room) {
    room.onMessage('room',(v:RoomView)=>{this.view=v;if(v.phase==='staging'&&!v.drivers.find(d=>d.id===room.sessionId)?.loaded)room.send('loaded',{round:v.round});});
    room.onMessage('frame',(f:WireFrame)=>{this.frame=unpackFrame(f);this.frames.push(this.frame);});
    room.onMessage('ownLine',data=>this.line=data);
    room.onMessage('error',e=>this.error=e);
    room.onMessage('cooldowns',c=>this.cooldowns=c);
    room.onMessage('ability-result',r=>this.results.push(r));
    room.send('sync');
  }
}
describe('private duel transport and authority',()=>{
  const http=createServer();
  let server:Server,client:Client;
  beforeAll(async()=>{
    server=new Server({transport:new WebSocketTransport({server:http,maxPayload:768*1024}),greet:false,gracefullyShutdown:false});
    server.define('private_duel',DuelRoom);
    await server.listen(0,'127.0.0.1');
    client=new Client('http://127.0.0.1:'+(http.address() as AddressInfo).port);
  });
  afterAll(async()=>{await server.gracefullyShutdown(false);});
  it('offers San Diego Fleet only when the server flag lists it',async()=>{
    const fleet=findCircuit('san-diego-fleet').track;
    const opts={circuit:fleet.id,laps:1,protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions:{[fleet.id]:fleet.version},name:'A',paint:'glacier'};
    const before=process.env.DUEL_EXTRA_VENUES;
    try{
      delete process.env.DUEL_EXTRA_VENUES;
      expect([...duelTracks().keys()]).toEqual(['coastal-launch','golden-gate','santa-monica']);
      await expect(client.create('private_duel',opts)).rejects.toThrow('settings-invalid');
      process.env.DUEL_EXTRA_VENUES=' san-diego-fleet ,not-a-venue';
      expect(duelTracks().get(fleet.id)?.version).toBe(fleet.version);
      const room=await client.create('private_duel',opts);
      const host=new Driver(room);
      await until(()=>host.view?.circuit===fleet.id&&host.view.trackVersion===fleet.version);
      await room.leave();
    }finally{ if(before===undefined)delete process.env.DUEL_EXTRA_VENUES; else process.env.DUEL_EXTRA_VENUES=before; }
    expect(offeredVenues({venues:['golden-gate','san-diego-fleet','bogus']})).toEqual(['golden-gate','san-diego-fleet']);
    expect(offeredVenues({})).toEqual(['coastal-launch','golden-gate','santa-monica']);
    expect(offeredVenues({venues:[]})).toEqual(['coastal-launch','golden-gate','santa-monica']);
  });
  it('races San Diego Fleet online with the same routes, presses, flights, recoveries and finish times as a local race',async()=>{
    const track=findCircuit('san-diego-fleet').track, before=process.env.DUEL_EXTRA_VENUES;
    process.env.DUEL_EXTRA_VENUES='san-diego-fleet';
    const options={name:'A',paint:'glacier',protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions:{[track.id]:track.version},circuit:track.id,laps:1};
    const drivers:Driver[]=[];
    try{
      drivers.push(new Driver(await client.create('private_duel',options)));
      const code=drivers[0].room.roomId;
      for(let i=1;i<4;i++)drivers.push(new Driver(await client.joinById(code,{...options,name:'D'+(i+1)})));
      await until(()=>drivers[0].view?.drivers.length===4);
      drivers[0].room.send('start');
      await until(()=>drivers.every(d=>d.view?.phase==='drawing'));
      // Main route at 8 s (clears every ramp), main route at 9 s (misses landings and
      // recovers), and both support-ship shortcuts, whose Hop is pressed over the wire.
      const lines=[createPracticeSamples(track,8),createPracticeSamples(track,9),createPracticeSamples(track,8,'support-a-lane'),createPracticeSamples(track,8,'support-b-lane')].map(line=>line.map(p=>[p.x,p.z,p.time]));
      const presses=new Map([[700,3],[1100,2]]);
      drivers.forEach((d,i)=>d.room.send('line',{round:1,samples:lines[i]}));
      await until(()=>drivers.every(d=>d.view?.phase==='countdown'&&d.frame?.countdown));
      const room=matchMaker.getLocalRoomById(code) as DuelRoom;
      room.setTimestep();
      const routes=lines.map(line=>{const r=compileRoute(line.map(([x,z,time])=>({x,z,time})),track);if(!r.ok)throw new Error(r.message);return r.route;});
      // The server compiled each private line to exactly the deck crossings the client compiles.
      routes.forEach((route,i)=>expect(JSON.parse(JSON.stringify(room['seats'][i].route))).toEqual(JSON.parse(JSON.stringify(route))));
      expect(routes[2].crossings?.map(c=>c.id)).toContain('support-a-hop');
      expect(routes[3].crossings?.map(c=>c.id)).toContain('support-b-hop');
      const tickMs=1000/60, race=()=>room['race']!;
      for(let i=0;i<4000 && drivers[0].view?.phase!=='results';i++){
        const next=[...presses.keys()].find(t=>t>=(race()?.tick??0)&&t<(race()?.tick??0)+60);
        if(race() && next!==undefined){
          while(race().tick<next)room['advance'](tickMs);
          expect(race().tick).toBe(next);
          const seat=presses.get(next)!;
          drivers[seat].room.send('ability',{round:1,sequence:next,tick:next,ability:'hop'});
          await until(()=>room['seats'][seat].lastSequence===next);
          presses.delete(next);
        }
        room['advance'](12*tickMs);await delay(0);
      }
      expect(presses.size).toBe(0);
      await until(()=>drivers.every(d=>d.view?.phase==='results'));
      const local=new LocalRace(routes,track,1), states=new Map<number,{elevation:number;recoveryCount:number;movement:string}[]>();
      const kinds=new Set<string>();
      while(!local.finished&&local.tick<20000){
        if(local.tick===700)local.pressHop(3);
        if(local.tick===1100)local.pressHop(2);
        local.step();for(const e of local.drainEvents())kinds.add(e.type);
        states.set(local.tick,local.racers.map(({state:s})=>({elevation:s.elevation,recoveryCount:s.recoveryCount,movement:s.movement})));
      }
      expect(local.finished).toBe(true);
      expect([...kinds]).toEqual(expect.arrayContaining(['takeoff','landing','recovery','finish']));
      // Every snapshot the host saw matches the local race at that tick through flight and recovery.
      const seen=drivers[0].frames.filter(f=>f.round===1&&states.has(f.tick));
      expect(seen.length).toBeGreaterThan(100);
      expect(seen.some(f=>f.cars.some(c=>c.movement==='airborne'))).toBe(true);
      expect(seen.some(f=>f.cars.some(c=>c.recoveryCount>0))).toBe(true);
      for(const f of seen)f.cars.forEach((c,i)=>{
        const s=states.get(f.tick)![i];
        expect(Math.abs(c.elevation-s.elevation)).toBeLessThanOrEqual(.006);
        expect(c.recoveryCount).toBe(s.recoveryCount);expect(c.movement).toBe(s.movement);
      });
      const online=drivers[0].frame!.order;
      expect(online.map(s=>s.player)).toEqual(local.standings().map(s=>s.player));
      online.forEach(s=>expect(s.finishTime).toBeCloseTo(local.racers[s.player].state.finishTime!,3));
      for(const d of drivers)expect(d.frame!.order).toEqual(online);
    }finally{
      await Promise.allSettled(drivers.map(d=>d.room.leave()));
      if(before===undefined)delete process.env.DUEL_EXTRA_VENUES; else process.env.DUEL_EXTRA_VENUES=before;
    }
  },90000);
  it('keeps each driver\'s full drawing time after the host submits, and replies privately to ability commands',async()=>{
    const track=findCircuit('coastal-launch').track;
    const options={name:'A',paint:'glacier',protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions:{[track.id]:track.version},circuit:track.id,laps:1};
    const host=new Driver(await client.create('private_duel',options));
    const guest=new Driver(await client.joinById(host.room.roomId,{...options,name:'B'}));
    try{
      await until(()=>host.view?.drivers.length===2);
      host.room.send('start');await until(()=>guest.view?.phase==='drawing');
      const samples=createPracticeSamples(track,7).map(p=>[p.x,p.z,p.time]);
      const before = guest.view!.deadline!.remainingMs, started = performance.now();
      expect(before).toBeGreaterThan(34_000);
      host.room.send('line',{round:1,samples});
      const pair = [host, guest];
      // Owner 2026-12-09: the host's line no longer cuts the guest's time to five seconds.
      await until(()=>pair.every(d=>d.view?.drivers.some(driver=>driver.ready)));
      expect(pair.some(d=>d.view?.finalDrawing)).toBe(false);
      const after = guest.view!.deadline!.remainingMs;
      expect(after).toBeLessThanOrEqual(before);
      expect(after).toBeGreaterThanOrEqual(before - (performance.now() - started) - 100);
      guest.room.send('line',{round:1,samples});
      await until(()=>host.view?.phase==='countdown'&&host.frame?.countdown);
      // A press during the countdown cannot apply.
      host.room.send('ability',{round:1,sequence:1,tick:0,ability:'thrust'});
      await until(()=>host.results.length===1);expect(host.results[0]).toMatchObject({sequence:1,outcome:'unavailable'});
      const room=matchMaker.getLocalRoomById(host.room.roomId) as DuelRoom;room.setTimestep();
      const tickMs=1000/60,advance=async(ticks:number)=>{for(let i=0;i<ticks;i++)room['advance'](tickMs);await delay(0);};
      while(room['view'].phase!=='racing')await advance(12);
      await advance(120);
      const tick=()=>room['race']!.tick,send=(sequence:number,ability:string,at=tick())=>host.room.send('ability',{round:1,sequence,tick:at,ability});
      const result=async(sequence:number)=>{await until(()=>host.results.some(r=>r.sequence===sequence));return host.results.find(r=>r.sequence===sequence)!.outcome;};
      send(2,'thrust');await delay(40);await advance(1);
      expect(await result(2)).toBe('fired');
      send(2,'thrust');expect(await result(2)).toBe('fired'); // the original reply; the resend is a duplicate
      await until(()=>host.results.filter(r=>r.sequence===2).length===2);expect(host.results.filter(r=>r.sequence===2)[1].outcome).toBe('duplicate');
      send(3,'thrust');await delay(40);await advance(1);
      expect(await result(3)).toBe('recharging');
      // Hop and Thrust pressed together get one reply each.
      send(4,'hop');send(5,'thrust');await delay(40);await advance(1);
      expect(await result(4)).toBe('fired');expect(await result(5)).toBe('recharging');
      send(6,'hop',tick()-61);expect(await result(6)).toBe('too-late');
      host.room.send('ability',{round:0,sequence:7,tick:tick(),ability:'hop'});await delay(60);
      expect(host.results.some(r=>r.sequence===7)).toBe(false);
      // Other seats never hear another seat's outcomes.
      expect(guest.results).toEqual([]);
    }finally{await Promise.allSettled([host,guest].map(d=>d.room.leave()));}
  },60000);
  it('refuses an invite link made for an earlier room that used the same code',async()=>{
    const track=findCircuit('coastal-launch').track;
    const opts={circuit:track.id,laps:1,protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions:{[track.id]:track.version},name:'A',paint:'glacier'};
    const host=new Driver(await client.create('private_duel',opts));
    try{
      await until(()=>host.view?.created);
      const created=host.view!.created;
      expect(host.room.roomId).toMatch(/^[A-Z]{3,7}[2-9]$/);
      await expect(client.joinById(host.room.roomId,{...opts,since:created-600})).rejects.toThrow('invite-expired');
      const guest=new Driver(await client.joinById(host.room.roomId,{...opts,since:created}));
      const typed=new Driver(await client.joinById(host.room.roomId,opts));
      await until(()=>host.view?.drivers.length===3);
      await Promise.allSettled([guest,typed].map(d=>d.room.leave()));
    }finally{await host.room.leave();}
  });
  it('lets only the host change circuit and laps or kick a guest, and revokes a kicked guest’s key',async()=>{
    const newport=findCircuit('coastal-launch').track,gate=findCircuit('golden-gate').track,versions={[newport.id]:newport.version,[gate.id]:gate.version};
    const opts={circuit:newport.id,laps:1,protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions,name:'A',paint:'glacier'};
    const host=new Driver(await client.create('private_duel',opts)),guest=new Driver(await client.joinById(host.room.roomId,{...opts,name:'B'}));
    try{
      await until(()=>host.view?.drivers.length===2);
      guest.room.send('settings',{circuit:gate.id,laps:3});await delay(60);expect(host.view!.circuit).toBe(newport.id);
      host.room.send('settings',{circuit:gate.id,laps:3});await until(()=>guest.view?.circuit===gate.id&&guest.view.laps===3);
      host.room.send('start');await until(()=>guest.view?.phase==='drawing');
      const room=matchMaker.getLocalRoomById(host.room.roomId) as DuelRoom;
      const id=guest.room.sessionId,key=room['keys'].get(id);
      expect(key).toBeTruthy();
      guest.room.send('remove',{id:host.room.sessionId});await delay(60);expect(host.view!.drivers).toHaveLength(2);
      const closed: number[] = [], dropped: number[] = [];
      guest.room.onLeave(code=>closed.push(code)); guest.room.onDrop(code=>dropped.push(code));
      host.room.send('remove',{id});await until(()=>host.view?.drivers.length===1&&closed.length);
      expect(host.view!.phase).toBe('lobby');
      expect(guest.error?.reason).toBe('removed');
      expect(closed).toEqual([4002]);expect(dropped).toEqual([]);
      await expect(client.joinById(host.room.roomId,{...opts,seatId:id,seatKey:key})).rejects.toThrow('seat-freed');
      // Review 2026-12-06 finding 3: the removed seat leaves no bookkeeping behind.
      await until(()=>!(room as any).machine.removed.has(id)&&!room['keys'].has(id));

      const replacement=new Driver(await client.joinById(host.room.roomId,{...opts,name:'C'}));
      replacement.room.reconnection.enabled=false;
      const replacementId=replacement.room.sessionId;
      const token=replacement.room.reconnectionToken.split(':')[1];
      replacement.room.connection.close(4001);
      await until(()=>host.view?.drivers.some(s=>s.id===replacementId&&s.reconnecting));
      expect(room.checkReconnectionToken(token)).toBe(replacementId);
      host.room.send('remove',{id:replacementId});
      await until(()=>host.view?.drivers.length===1&&!room.checkReconnectionToken(token));
    }finally{await Promise.allSettled([host.room.leave(),guest.room.leave()]);}
  });
  it('takes everyone back to the lobby from Results when the host changes circuit, and reopens the room to joins',async()=>{
    const newport=findCircuit('coastal-launch').track,gate=findCircuit('golden-gate').track,versions={[newport.id]:newport.version,[gate.id]:gate.version};
    const opts={circuit:newport.id,laps:1,protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions,name:'A',paint:'glacier'};
    const host=new Driver(await client.create('private_duel',opts)),guest=new Driver(await client.joinById(host.room.roomId,{...opts,name:'B'}));
    const drivers=[host,guest];
    try{
      await until(()=>host.view?.drivers.length===2);
      host.room.send('start');await until(()=>guest.view?.phase==='drawing');
      const samples=createPracticeSamples(newport,8).map(p=>[p.x,p.z,p.time]);
      for(const d of drivers)d.room.send('line',{round:1,samples});
      await until(()=>host.view?.phase==='countdown'&&host.frame?.countdown);
      const room=matchMaker.getLocalRoomById(host.room.roomId) as DuelRoom;room.setTimestep();
      for(let i=0;i<4000&&room['view'].phase!=='results';i++)room['advance'](12*1000/60);
      await until(()=>drivers.every(d=>d.view?.phase==='results'));
      // The room is locked to joins after a race starts.
      await expect(client.joinById(host.room.roomId,{...opts,name:'C'})).rejects.toThrow();
      guest.room.send('rematch',{round:1,vote:'same'});await until(()=>host.view?.drivers[1].vote==='same');
      // Only the host can change circuit, and only for the round on screen; a refused request keeps the vote.
      guest.room.send('lobby',{round:1});host.room.send('lobby',{round:0});await delay(80);
      expect(host.view!.phase).toBe('results');expect(host.view!.drivers.map(d=>d.vote)).toEqual([null,'same']);
      const code=host.room.roomId,seatIds=host.view!.drivers.map(d=>d.id),created=host.view!.created;
      host.room.send('lobby',{round:1});
      await until(()=>drivers.every(d=>d.view?.phase==='lobby'));
      // Same room (code and invite stamp) and the same seats, in the same order.
      expect(room.roomId).toBe(code);expect(host.view!.created).toBe(created);
      expect(drivers.every(d=>d.room.roomId===code)).toBe(true);
      expect(host.view!.drivers.map(d=>d.id)).toEqual(seatIds);
      expect(host.view!.drivers.map(d=>[d.name,d.ready,d.vote,d.withdrawn])).toEqual([['A',false,null,false],['B',false,null,false]]);
      expect(room['race']).toBeUndefined();
      expect(room['seats'].every((s:{samples?:unknown})=>!s.samples)).toBe(true);
      // A friend can join now, the host picks a new circuit and the next round starts with fresh lines.
      drivers.push(new Driver(await client.joinById(host.room.roomId,{...opts,name:'C'})));
      await until(()=>host.view?.drivers.length===3);
      host.room.send('settings',{circuit:gate.id,laps:2});await until(()=>drivers.every(d=>d.view?.circuit===gate.id&&d.view.laps===2));
      host.room.send('start');await until(()=>drivers.every(d=>d.view?.phase==='drawing'&&d.view.round===2));
      expect(host.view!.drivers.every(d=>!d.ready)).toBe(true);
    }finally{await Promise.allSettled(drivers.map(d=>d.room.leave()));}
  },60000);
  it('Change circuit and the rematch vote: the first message wins, late messages are harmless, and both rematch kinds still work',async()=>{
    const newport=findCircuit('coastal-launch').track,versions={[newport.id]:newport.version};
    const opts={circuit:newport.id,laps:1,protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions,name:'A',paint:'glacier'};
    const host=new Driver(await client.create('private_duel',opts)),guest=new Driver(await client.joinById(host.room.roomId,{...opts,name:'B'}));
    const drivers=[host,guest],room=matchMaker.getLocalRoomById(host.room.roomId) as DuelRoom;
    const samples=createPracticeSamples(newport,8).map(p=>[p.x,p.z,p.time]);
    const toResults=async(round:number)=>{
      await until(()=>room['view'].round===round&&['countdown','racing'].includes(room['view'].phase));
      for(let i=0;i<4000&&room['view'].phase!=='results';i++)room['advance'](12*1000/60);
      await until(()=>drivers.every(d=>d.view?.phase==='results'&&d.view.round===round));
    };
    // Lines are rate-limited to one per 800 ms of wall time, and these races run faster than real time.
    const draw=async(round:number)=>{await until(()=>drivers.every(d=>d.view?.phase==='drawing'&&d.view.round===round));await delay(850);for(const d of drivers)d.room.send('line',{round,samples});};
    try{
      await until(()=>host.view?.drivers.length===2);room.setTimestep();
      host.room.send('start');await draw(1);await toResults(1);
      // The last vote commits before the host's Change circuit: the same-line rematch starts and the stale request is dropped.
      guest.room.send('rematch',{round:1,vote:'same'});await until(()=>host.view?.drivers[1].vote==='same');
      host.room.send('rematch',{round:1,vote:'same'});host.room.send('lobby',{round:1});
      await until(()=>host.view?.round===2);await delay(80);
      expect(room['view'].phase).not.toBe('lobby');expect(room['seats'].every((s:{ready:boolean})=>s.ready)).toBe(true);
      await toResults(2);
      // Change circuit commits first. Messages still in flight from the old Results (sent here only once both
      // devices show the lobby, so they certainly arrive after the transition) change nothing.
      host.room.send('lobby',{round:2});
      await until(()=>drivers.every(d=>d.view?.phase==='lobby'));
      guest.room.send('rematch',{round:2,vote:'redraw'});guest.room.send('line',{round:2,samples});
      guest.room.send('ability',{round:2,sequence:50,tick:0,ability:'hop'});
      // The same-round press gets the usual private reply, `unavailable`, and no room error.
      await until(()=>guest.results.some(r=>r.round===2&&r.sequence===50));
      expect(guest.results.find(r=>r.round===2&&r.sequence===50)!.outcome).toBe('unavailable');
      await delay(80);
      expect(host.view!.phase).toBe('lobby');expect(host.view!.drivers.every(d=>!d.ready&&d.vote===null)).toBe(true);
      expect(room['seats'].every((s:{samples?:unknown})=>!s.samples)).toBe(true);
      expect(guest.error).toBeUndefined();
      // The next round's presses are not mistaken for duplicates of the late one.
      host.room.send('start');await draw(3);
      await until(()=>room['view'].round===3&&room['view'].phase==='countdown');
      expect(room['race']!.gridRotation).toBe(2); // the grid rotates each round (B07)
      for(let i=0;i<400&&room['view'].phase!=='racing';i++)room['advance'](1000/60);
      for(let i=0;i<120;i++)room['advance'](1000/60);
      const tick=room['race']!.tick;
      guest.room.send('ability',{round:3,sequence:1,tick,ability:'thrust'});
      // A fired press is confirmed at the next fixed step.
      await delay(40);room['advance'](1000/60);
      await until(()=>guest.results.some(r=>r.round===3&&r.sequence===1));
      expect(guest.results.find(r=>r.round===3&&r.sequence===1)!.outcome).toBe('fired');
      await toResults(3);
      // A fresh-lines rematch after a change still sends everyone back to drawing with no old lines.
      for(const d of drivers)d.room.send('rematch',{round:3,vote:'redraw'});
      await until(()=>drivers.every(d=>d.view?.phase==='drawing'&&d.view.round===4));
      expect(room['seats'].every((s:{samples?:unknown;ready:boolean})=>!s.samples&&!s.ready)).toBe(true);
    }finally{await Promise.allSettled(drivers.map(d=>d.room.leave()));}
  },90000);
  it('a circuit change refused on Results keeps the rematch votes, and a refused change in the reopened lobby keeps the room',async()=>{
    const newport=findCircuit('coastal-launch').track,gate=findCircuit('golden-gate').track,versions={[newport.id]:newport.version,[gate.id]:gate.version};
    const opts={circuit:newport.id,laps:1,protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions,name:'A',paint:'glacier'};
    const before=process.env.DUEL_CAPACITY,open:Driver[]=[];
    await until(()=>stats.openRooms===0);
    try{
      // Two Newport rooms fill a budget of 2, so Golden Gate (1.7) cannot fit beside the other room.
      process.env.DUEL_CAPACITY='2';
      const host=new Driver(await client.create('private_duel',opts));open.push(host);
      const guest=new Driver(await client.joinById(host.room.roomId,{...opts,name:'B'}));open.push(guest);
      open.push(new Driver(await client.create('private_duel',opts)));
      const drivers=[host,guest],room=matchMaker.getLocalRoomById(host.room.roomId) as DuelRoom;
      await until(()=>host.view?.drivers.length===2);room.setTimestep();
      host.room.send('start');await until(()=>guest.view?.phase==='drawing');
      const samples=createPracticeSamples(newport,8).map(p=>[p.x,p.z,p.time]);
      for(const d of drivers)d.room.send('line',{round:1,samples});
      await until(()=>host.view?.phase==='countdown'&&host.frame?.countdown);
      for(let i=0;i<4000&&room['view'].phase!=='results';i++)room['advance'](12*1000/60);
      await until(()=>drivers.every(d=>d.view?.phase==='results'));
      guest.room.send('rematch',{round:1,vote:'redraw'});await until(()=>host.view?.drivers[1].vote==='redraw');
      // Results accepts no settings at all (circuit changes need the lobby); the busy circuit is not even tried.
      host.room.send('settings',{circuit:gate.id,laps:3});await delay(100);
      expect(host.view!).toMatchObject({phase:'results',round:1,circuit:newport.id,laps:1});
      expect(host.view!.drivers.map(d=>d.vote)).toEqual([null,'redraw']);
      expect(stats.snapshot().rooms).toEqual({[newport.id]:2});
      // The kept New lines vote still decides the rematch: everyone draws fresh.
      host.room.send('rematch',{round:1,vote:'same'});
      await until(()=>drivers.every(d=>d.view?.phase==='drawing'&&d.view.round===2));
      expect(room['seats'].every((s:{samples?:unknown;ready:boolean})=>!s.samples&&!s.ready)).toBe(true);
      await delay(850);for(const d of drivers)d.room.send('line',{round:2,samples});
      await until(()=>room['view'].phase==='countdown');
      for(let i=0;i<4000&&room['view'].phase!=='results';i++)room['advance'](12*1000/60);
      await until(()=>drivers.every(d=>d.view?.phase==='results'&&d.view.round===2));
      // In the reopened lobby the busy circuit is refused with a lobby error; room, seats and circuit stay.
      const code=host.room.roomId,seatIds=host.view!.drivers.map(d=>d.id);
      host.room.send('lobby',{round:2});await until(()=>drivers.every(d=>d.view?.phase==='lobby'));
      host.room.send('settings',{circuit:gate.id,laps:3});
      await until(()=>host.error);
      expect(host.error).toMatchObject({category:'lobby',reason:'circuit-busy'});
      await delay(60);
      expect(host.view!).toMatchObject({phase:'lobby',circuit:newport.id,laps:1});
      expect(room.roomId).toBe(code);expect(host.view!.drivers.map(d=>d.id)).toEqual(seatIds);
      expect(stats.snapshot().rooms).toEqual({[newport.id]:2});
    }finally{
      if(before===undefined)delete process.env.DUEL_CAPACITY; else process.env.DUEL_CAPACITY=before;
      await Promise.allSettled(open.map(d=>d.room.leave()));
    }
  },60000);
  it('a driver who dropped on Results keeps their seat in the reopened lobby, blocks Start until reclaimed, and others can still join',async()=>{
    const newport=findCircuit('coastal-launch').track,versions={[newport.id]:newport.version};
    const opts={circuit:newport.id,laps:1,protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions,name:'A',paint:'glacier'};
    const host=new Driver(await client.create('private_duel',opts));let guest=new Driver(await client.joinById(host.room.roomId,{...opts,name:'B'}));
    const drivers=[host,guest],room=matchMaker.getLocalRoomById(host.room.roomId) as DuelRoom;
    try{
      await until(()=>host.view?.drivers.length===2);room.setTimestep();
      host.room.send('start');await until(()=>guest.view?.phase==='drawing');
      const samples=createPracticeSamples(newport,8).map(p=>[p.x,p.z,p.time]);
      for(const d of drivers)d.room.send('line',{round:1,samples});
      await until(()=>host.view?.phase==='countdown'&&host.frame?.countdown);
      for(let i=0;i<4000&&room['view'].phase!=='results';i++)room['advance'](12*1000/60);
      await until(()=>drivers.every(d=>d.view?.phase==='results'));
      const token=guest.room.reconnectionToken,id=guest.room.sessionId,code=host.room.roomId;
      guest.room.reconnection.enabled=false;guest.room.connection.close(4001);
      await until(()=>host.view!.drivers.some(s=>s.id===id&&!s.connected));
      host.room.send('lobby',{round:1});await until(()=>host.view?.phase==='lobby');
      // The reserved seat stays (same id, shown reconnecting) and Start waits for it.
      expect(host.view!.drivers.map(d=>[d.id,d.connected])).toEqual([[host.room.sessionId,true],[id,false]]);
      host.room.send('start');await delay(100);expect(host.view!.phase).toBe('lobby');
      // A new friend can join beside the reserved seat.
      const third=new Driver(await client.joinById(code,{...opts,name:'C'}));drivers.push(third);
      await until(()=>host.view?.drivers.length===3);
      // The dropped driver reclaims the original seat in the lobby; Start works again.
      guest=new Driver(await client.reconnect(token));drivers[1]=guest;
      await until(()=>host.view!.drivers.every(d=>d.connected));
      expect(guest.room.sessionId).toBe(id);expect(guest.room.roomId).toBe(code);
      expect(host.view!.drivers.map(d=>d.id)).toEqual([host.room.sessionId,id,third.room.sessionId]);
      host.room.send('start');await until(()=>drivers.every(d=>d.view?.phase==='drawing'&&d.view.round===2));
    }finally{await Promise.allSettled(drivers.map(d=>d.room.leave()));}
  },60000);
  it('a reservation that expires in the reopened lobby leaves an Away seat the host frees; the room keeps its code and others can start (B08, B18a)',async()=>{
    const newport=findCircuit('coastal-launch').track,versions={[newport.id]:newport.version};
    const opts={circuit:newport.id,laps:1,protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions,name:'A',paint:'glacier'};
    const host=new Driver(await client.create('private_duel',opts)),guest=new Driver(await client.joinById(host.room.roomId,{...opts,name:'B'}));
    const drivers=[host,guest],room=matchMaker.getLocalRoomById(host.room.roomId) as DuelRoom;
    try{
      await until(()=>host.view?.drivers.length===2);room.setTimestep();room.reconnectSeconds=1.5;
      host.room.send('start');await until(()=>guest.view?.phase==='drawing');
      const samples=createPracticeSamples(newport,8).map(p=>[p.x,p.z,p.time]);
      for(const d of drivers)d.room.send('line',{round:1,samples});
      await until(()=>host.view?.phase==='countdown'&&host.frame?.countdown);
      for(let i=0;i<4000&&room['view'].phase!=='results';i++)room['advance'](12*1000/60);
      await until(()=>drivers.every(d=>d.view?.phase==='results'));
      const id=guest.room.sessionId,code=host.room.roomId;
      guest.room.reconnection.enabled=false;guest.room.connection.close(4001);
      await until(()=>host.view!.drivers.some(s=>s.id===id&&!s.connected));
      host.room.send('lobby',{round:1});await until(()=>host.view?.phase==='lobby');
      expect(host.view!.drivers.map(d=>[d.id,d.connected])).toEqual([[host.room.sessionId,true],[id,false]]);
      // The window runs out in the lobby: the seat stays Away (B18a) until the host frees it; the room keeps its code.
      await until(()=>host.view!.drivers.some(s=>s.id===id&&s.away));
      host.room.send('remove',{id});await until(()=>host.view!.drivers.length===1);
      expect(host.view!.phase).toBe('lobby');expect(host.view!.host).toBe(host.room.sessionId);
      const third=new Driver(await client.joinById(code,{...opts,name:'C'}));drivers.push(third);
      await until(()=>host.view?.drivers.length===2);
      host.room.send('start');await until(()=>[host,third].every(d=>d.view?.phase==='drawing'&&d.view.round===2));

      // In the same room, a kick from Results must also release an Away seat for the next lobby.
      for(const d of [host,third])d.room.send('line',{round:2,samples});
      await until(()=>host.view?.phase==='countdown'&&host.frame?.round===2&&host.frame.countdown);
      for(let i=0;i<4000&&room['view'].phase!=='results';i++)room['advance'](12*1000/60);
      await until(()=>host.view?.phase==='results');
      const awayId=third.room.sessionId,key=room['keys'].get(awayId);
      expect(key).toBeTruthy();
      room.reconnectSeconds=0.25;
      third.room.reconnection.enabled=false;third.room.connection.close(4001);
      await until(()=>host.view?.drivers.find(s=>s.id===awayId)?.away);
      host.room.send('remove',{id:awayId});
      await until(()=>host.view?.drivers.find(s=>s.id===awayId)?.away===undefined);
      expect(host.view!.drivers.map(s=>s.id)).toEqual([host.room.sessionId,awayId]);
      host.room.send('lobby',{round:2});await until(()=>host.view?.phase==='lobby');
      expect(host.view!.drivers.map(s=>s.id)).toEqual([host.room.sessionId]);
      await expect(client.joinById(code,{...opts,seatId:awayId,seatKey:key})).rejects.toThrow('seat-freed');
      const replacement=new Driver(await client.joinById(code,{...opts,name:'D'}));drivers.push(replacement);
      await until(()=>host.view?.drivers.some(s=>s.id===replacement.room.sessionId));
    }finally{await Promise.allSettled(drivers.map(d=>d.room.leave()));}
  },60000);
  it('B18a: an Away seat comes back mid-race with its seat key (same seat id); a wrong or reused key is refused',async()=>{
    const newport=findCircuit('coastal-launch').track,versions={[newport.id]:newport.version};
    const opts={circuit:newport.id,laps:1,protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions,name:'A',paint:'glacier'};
    const host=new Driver(await client.create('private_duel',opts)),guest=new Driver(await client.joinById(host.room.roomId,{...opts,name:'B'}));
    const drivers=[host,guest],room=matchMaker.getLocalRoomById(host.room.roomId) as DuelRoom;
    try{
      await until(()=>host.view?.drivers.length===2);room.reconnectSeconds=0.5;
      host.room.send('start');await until(()=>guest.view?.phase==='drawing');
      const samples=createPracticeSamples(newport,8).map(p=>[p.x,p.z,p.time]);
      for(const d of drivers)d.room.send('line',{round:1,samples});
      await until(()=>host.frame?.countdown!==undefined);
      const id=guest.room.sessionId,key=(room as any).keys.get(id) as string;
      // Review 2–3: the right key while the seat is attached is busy (key kept); a wrong key is freed and charged to the limiter.
      const failures=()=>[...((joinLimiter as any).failures as Map<string,number[]>).values()].reduce((n,l)=>n+l.length,0),before=failures();
      await expect(client.joinById(host.room.roomId,{...opts,seatId:id,seatKey:key})).rejects.toThrow('seat-busy');
      expect(failures()).toBe(before);
      guest.room.reconnection.enabled=false;guest.room.connection.close(4001);
      await until(()=>host.view!.drivers.some(s=>s.id===id&&s.away));
      await expect(client.joinById(host.room.roomId,{...opts,seatId:id,seatKey:key+'x'})).rejects.toThrow('seat-freed');
      expect(failures()).toBe(before+1);
      const back=new Driver(await client.joinById(host.room.roomId,{...opts,name:'Other',seatId:id,seatKey:key}));drivers.push(back);
      await until(()=>host.view!.drivers.some(s=>s.id===id&&s.connected&&!s.away));
      expect(host.view!.drivers.map(d=>[d.id,d.name])).toEqual([[host.room.sessionId,'A'],[id,'B']]);
      expect((room as any).keys.get(id)).not.toBe(key); // a fresh key per attach
      await expect(client.joinById(host.room.roomId,{...opts,seatId:id,seatKey:key})).rejects.toThrow();
    }finally{await Promise.allSettled(drivers.map(d=>d.room.leave()));}
  },60000);
  it('B18a follow-up 1: a room whose devices all dropped stays for its Away seats, rejoins by key, then closes after retention',async()=>{
    const newport=findCircuit('coastal-launch').track,versions={[newport.id]:newport.version};
    const opts={circuit:newport.id,laps:1,protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions,name:'A',paint:'glacier'};
    const host=new Driver(await client.create('private_duel',opts)),guest=new Driver(await client.joinById(host.room.roomId,{...opts,name:'B'}));
    const code=host.room.roomId,room=matchMaker.getLocalRoomById(code) as DuelRoom,drivers=[host,guest];
    try{
      await until(()=>host.view?.drivers.length===2);room.reconnectSeconds=0.3;room.retainMs=2500;
      const id=guest.room.sessionId,key=(room as any).keys.get(id) as string;
      for(const d of drivers){d.room.reconnection.enabled=false;d.room.connection.close(4001);}
      await until(()=>(room as any).machine.seats.length===2&&(room as any).machine.seats.every((s:{away?:boolean})=>s.away));
      await new Promise(r=>setTimeout(r,600));
      expect(matchMaker.getLocalRoomById(code)).toBeDefined(); // past every reservation: kept for its Away seats
      const back=new Driver(await client.joinById(code,{...opts,seatId:id,seatKey:key}));drivers.push(back);
      await until(()=>back.view?.drivers.some(s=>s.id===id&&s.connected));
      back.room.reconnection.enabled=false;back.room.connection.close(4001);
      await until(()=>!matchMaker.getLocalRoomById(code)); // retention runs out: the room closes
    }finally{await Promise.allSettled(drivers.map(d=>d.room.leave()));}
  },60000);
  it('B26.1: a long-idle lobby keeps the Away window after the last device drops, then closes after retention',async()=>{
    const newport=findCircuit('coastal-launch').track,versions={[newport.id]:newport.version};
    const opts={circuit:newport.id,laps:1,protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions,name:'A',paint:'glacier'};
    const host=new Driver(await client.create('private_duel',opts)),guest=new Driver(await client.joinById(host.room.roomId,{...opts,name:'B'}));
    const code=host.room.roomId,room=matchMaker.getLocalRoomById(code) as DuelRoom,drivers=[host,guest];
    try{
      await until(()=>host.view?.drivers.length===2);room.setTimestep();room.reconnectSeconds=0.25;room.retainMs=1200;
      (room as any).idleSince=Date.now()-15*60_000-5_000;
      const id=guest.room.sessionId,key=(room as any).keys.get(id) as string;
      for(const d of drivers){d.room.reconnection.enabled=false;d.room.connection.close(4001);}
      await until(()=>(room as any).machine.reserved.size>0||(room as any).machine.seats.some((s:{away?:boolean})=>s.away));
      room['advance'](1000/60);expect(matchMaker.getLocalRoomById(code)).toBeDefined();
      await until(()=>(room as any).machine.seats.every((s:{away?:boolean})=>s.away));
      room['advance'](1000/60);expect(matchMaker.getLocalRoomById(code)).toBeDefined();
      const back=new Driver(await client.joinById(code,{...opts,seatId:id,seatKey:key}));drivers.push(back);
      await until(()=>back.view?.drivers.some(s=>s.id===id&&s.connected&&!s.away));
      expect((room as any).keys.get(id)).not.toBe(key);
      back.room.reconnection.enabled=false;back.room.connection.close(4001);
      await until(()=>(room as any).machine.seats.every((s:{away?:boolean})=>s.away));
      await delay(1400);room['advance'](1000/60);
      await until(()=>!matchMaker.getLocalRoomById(code));
    }finally{await Promise.allSettled(drivers.map(d=>d.room.leave()));}
  },60000);
  it('a full room with a seat held for reconnection still declines a fifth driver, and the held seat comes back (B06)',async()=>{
    const track=findCircuit('coastal-launch').track, opts={circuit:track.id,laps:1,protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions:{[track.id]:track.version}};
    const host=new Driver(await client.create('private_duel',opts)), drivers=[host];
    try{
      for(let i=0;i<3;i++)drivers.push(new Driver(await client.joinById(host.room.roomId,opts)));
      const dropped=drivers[3], token=dropped.room.reconnectionToken, id=dropped.room.sessionId;
      dropped.room.reconnection.enabled=false;dropped.room.connection.close(4001);
      await until(()=>host.view!.drivers.some(s=>s.id===id&&!s.connected));
      await expect(client.joinById(host.room.roomId,opts)).rejects.toThrow();
      expect(host.view!.drivers).toHaveLength(4);
      drivers[3]=new Driver(await client.reconnect(token));
      await until(()=>host.view!.drivers.every(s=>s.connected));
      expect(drivers[3].room.sessionId).toBe(id);
    }finally{await Promise.allSettled(drivers.map(d=>d.room.leave()));}
  });
  it('sync replies room, own line, frame, cooldowns in order; the 15-minute cap withdraws unfinished cars and sends the final frame before Results (B08 review)',async()=>{
    const newport=findCircuit('coastal-launch').track,versions={[newport.id]:newport.version};
    const opts={circuit:newport.id,laps:1,protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions,name:'A',paint:'glacier'};
    const host=new Driver(await client.create('private_duel',opts)),guest=new Driver(await client.joinById(host.room.roomId,{...opts,name:'B'}));
    const drivers=[host,guest],room=matchMaker.getLocalRoomById(host.room.roomId) as DuelRoom,log:string[]=[];
    for(const type of ['room','ownLine','frame','cooldowns'])host.room.onMessage(type,(m:{phase?:string})=>log.push(type==='room'?'room:'+m.phase:type));
    try{
      await until(()=>host.view?.drivers.length===2);room.setTimestep();
      host.room.send('start');await until(()=>guest.view?.phase==='drawing');
      const samples=createPracticeSamples(newport,8).map(p=>[p.x,p.z,p.time]);
      for(const d of drivers)d.room.send('line',{round:1,samples});
      await until(()=>host.view?.phase==='countdown'&&host.frame?.countdown);
      for(let i=0;i<400&&room['view'].phase!=='racing';i++)room['advance'](1000/60);
      await delay(200);log.length=0;host.room.send('sync');await until(()=>log.includes('cooldowns'));
      expect(log).toEqual(['room:racing','ownLine','frame','cooldowns']);
      // A catch-up still emits every due snapshot in order through the real WebSocket transport.
      const tick=room['race']!.tick, before=host.frames.length;
      room['accumulator']=0;room['advance'](199);
      const due=Array.from({length:11},(_,i)=>tick+i+1).filter(t=>t%3===0);
      await until(()=>host.frames.length>=before+due.length);
      expect(host.frames.slice(before).map(f=>f.tick)).toEqual(due);
      // Jump the race clock past 15 minutes: both cars are unfinished, so both are withdrawn and the race ends.
      room['race']!.tick=15*60*60+1;log.length=0;room['advance'](199);
      await until(()=>host.view?.phase==='results');
      expect(room['seats'].every((s:{withdrawn:boolean})=>s.withdrawn)).toBe(true);
      const results=log.indexOf('room:results');expect(results).toBeGreaterThan(0);expect(log[results-1]).toBe('frame');
    }finally{await Promise.allSettled(drivers.map(d=>d.room.leave()));}
  },60000);
  it('DUEL_MAX_SEATS gates six-seat rooms; the host raises capacity in the lobby and a full room reopens (B10)',async()=>{
    const track=findCircuit('coastal-launch').track, opts={circuit:track.id,laps:1,protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions:{[track.id]:track.version}};
    const before=process.env.DUEL_MAX_SEATS, drivers:Driver[]=[];
    try{
      delete process.env.DUEL_MAX_SEATS;
      await expect(client.create('private_duel',{...opts,capacity:6})).rejects.toThrow('settings-invalid');
      process.env.DUEL_MAX_SEATS='6';
      const host=new Driver(await client.create('private_duel',opts));drivers.push(host);
      for(let i=0;i<3;i++)drivers.push(new Driver(await client.joinById(host.room.roomId,opts)));
      await until(()=>host.view?.drivers.length===4);expect(host.view!.capacity).toBe(4);
      await expect(client.joinById(host.room.roomId,opts)).rejects.toThrow();
      host.room.send('settings',{circuit:track.id,laps:1,capacity:3});await until(()=>host.error?.reason==='settings-invalid');
      host.room.send('settings',{circuit:track.id,laps:1,capacity:6});await until(()=>host.view?.capacity===6);
      for(let i=0;i<2;i++)drivers.push(new Driver(await client.joinById(host.room.roomId,opts)));
      await until(()=>host.view?.drivers.length===6);
      await expect(client.joinById(host.room.roomId,opts)).rejects.toThrow();
    }finally{if(before===undefined)delete process.env.DUEL_MAX_SEATS;else process.env.DUEL_MAX_SEATS=before;await Promise.allSettled(drivers.map(d=>d.room.leave()));}
  });
  it('B11: the seat budget refuses six on LA Nights; shrinking to the seated count with a held seat locks the room, and the held seat returns',async()=>{
    const track=findCircuit('coastal-launch').track, la=findCircuit('la-nights').track, opts={circuit:track.id,laps:1,protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions:{[track.id]:track.version,[la.id]:la.version}};
    const before=[process.env.DUEL_MAX_SEATS,process.env.DUEL_EXTRA_VENUES], drivers:Driver[]=[];
    try{
      process.env.DUEL_MAX_SEATS='6';process.env.DUEL_EXTRA_VENUES='la-nights';
      await expect(client.create('private_duel',{...opts,circuit:la.id,capacity:6})).rejects.toThrow('settings-invalid');
      const host=new Driver(await client.create('private_duel',{...opts,capacity:6}));drivers.push(host);
      for(let i=0;i<3;i++)drivers.push(new Driver(await client.joinById(host.room.roomId,opts)));
      await until(()=>host.view?.drivers.length===4);
      const held=drivers[3],token=held.room.reconnectionToken,id=held.room.sessionId;
      held.room.reconnection.enabled=false;held.room.connection.close(4001);
      await until(()=>host.view!.drivers.some(d=>d.id===id&&!d.connected));
      host.room.send('settings',{circuit:track.id,laps:1,capacity:4});await until(()=>host.view?.capacity===4);
      await expect(client.joinById(host.room.roomId,opts)).rejects.toThrow();
      drivers[3]=new Driver(await client.reconnect(token));
      await until(()=>host.view!.drivers.every(d=>d.connected));expect(drivers[3].room.sessionId).toBe(id);
    }finally{
      [['DUEL_MAX_SEATS',before[0]],['DUEL_EXTRA_VENUES',before[1]]].forEach(([k,v])=>{if(v===undefined)delete process.env[k!];else process.env[k!]=v;});
      await Promise.allSettled(drivers.map(d=>d.room.leave()));
    }
  });
  it('B15: at the drawing deadline a cut-off stroke is completed, a seat with no drawing sits out, and the race starts',async()=>{
    const newport=findCircuit('coastal-launch').track,versions={[newport.id]:newport.version};
    const opts={circuit:newport.id,laps:1,protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions,name:'A',paint:'glacier'};
    const host=new Driver(await client.create('private_duel',opts)),drivers=[host];
    try{
      for(const name of ['B','C'])drivers.push(new Driver(await client.joinById(host.room.roomId,{...opts,name})));
      const room=matchMaker.getLocalRoomById(host.room.roomId) as DuelRoom,[,cut,silent]=drivers;
      await until(()=>host.view?.drivers.length===3);
      (room as unknown as {machine:{drawingSeconds:number}}).machine.drawingSeconds=2;
      host.room.send('start');await until(()=>host.view?.phase==='drawing');
      expect(host.view!.deadline?.phase).toBe('drawing');
      const line=createPracticeSamples(newport,8).map(p=>[p.x,p.z,p.time]);
      host.room.send('line',{round:1,samples:line});
      cut.room.send('line',{round:1,partial:true,samples:line.slice(0,Math.ceil(line.length*0.4))});
      await until(()=>host.view?.phase==='countdown'||host.view?.phase==='racing');
      const seats=host.view!.drivers;
      expect(seats.map(d=>[d.sittingOut,d.withdrawn])).toEqual([[false,false],[false,false],[true,true]]);
      expect(seats.find(d=>d.id===silent.room.sessionId)?.sittingOut).toBe(true);
      expect(room['seats'][1].samples!.length).toBeGreaterThan(Math.ceil(line.length*0.4)); // completed with the reference line
      expect(host.frame!.cars[2].finished).toBe(true); // the sitting-out car is withdrawn, so seat and car indices stay aligned
    }finally{await Promise.allSettled(drivers.map(d=>d.room.leave()));}
  },60000);
  it('B18 drain: new rooms are refused, a lobby ends at once, a racing room finishes its race first',async()=>{
    const newport=findCircuit('coastal-launch').track,versions={[newport.id]:newport.version};
    const opts={circuit:newport.id,laps:1,protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions,name:'A',paint:'glacier'};
    const idle=new Driver(await client.create('private_duel',opts)),host=new Driver(await client.create('private_duel',opts)),drivers=[idle,host];
    try{
      drivers.push(new Driver(await client.joinById(host.room.roomId,{...opts,name:'B'})));
      const racing=matchMaker.getLocalRoomById(host.room.roomId) as DuelRoom;
      await until(()=>host.view?.drivers.length===2);racing.setTimestep();
      host.room.send('start');await until(()=>host.view?.phase==='drawing');
      const samples=createPracticeSamples(newport,8).map(p=>[p.x,p.z,p.time]);
      for(const d of drivers.slice(1))d.room.send('line',{round:1,samples});
      await until(()=>host.view?.phase==='countdown'); // authoritative phase, not a staging frame (review finding 3)
      let idleCode=0,racingCode=0;idle.room.onLeave(c=>{idleCode=c;});host.room.onLeave(c=>{racingCode=c;});
      (matchMaker.getLocalRoomById(idle.room.roomId) as DuelRoom).onBeforeShutdown();racing.onBeforeShutdown();
      await until(()=>idleCode===4003);expect(idle.error?.reason).toBe('server-updating');
      await expect(client.create('private_duel',opts)).rejects.toThrow('server-updating');
      expect(racingCode).toBe(0); // still racing
      for(let i=0;i<4000&&!racingCode;i++){racing['advance'](12*1000/60);if(i%50===0)await delay(1);}
      await until(()=>racingCode===4003);expect(host.view?.phase).toBe('results');
      // At the cap a race still running is closed anyway (cap shortened for the test).
      drain.on=false;const late=new Driver(await client.create('private_duel',opts)),lateGuest=new Driver(await client.joinById(late.room.roomId,{...opts,name:'B'}));drivers.push(late,lateGuest);
      const lateRoom=matchMaker.getLocalRoomById(late.room.roomId) as DuelRoom;await until(()=>late.view?.drivers.length===2);lateRoom.setTimestep();lateRoom.drainRaceMs=200;
      late.room.send('start');await until(()=>late.view?.phase==='drawing');for(const d of [late,lateGuest])d.room.send('line',{round:1,samples});
      await until(()=>late.view?.phase==='countdown');let lateCode=0;late.room.onLeave(c=>{lateCode=c;});lateRoom.onBeforeShutdown();
      await until(()=>lateCode===4003);expect(late.view?.phase).not.toBe('results');
    }finally{drain.on=false;await Promise.allSettled(drivers.map(d=>d.room.leave()));}
  },60000);
  it('rejects mismatched versions, declines a fifth seat and hands room controls to the next driver',async()=>{
    const track=findCircuit('coastal-launch').track, opts={circuit:track.id,laps:1,protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions:{[track.id]:track.version}};
    await expect(client.create('private_duel',{...opts,protocol:0})).rejects.toThrow('version-mismatch');
    // GAME-06.1: a build with the five-second ghost start (protocol 12) may not share a room with this one.
    await expect(client.create('private_duel',{...opts,protocol:12})).rejects.toThrow('version-mismatch');
    const host=new Driver(await client.create('private_duel',opts));
    const drivers=[host];
    try{
      for(let i=0;i<3;i++)drivers.push(new Driver(await client.joinById(host.room.roomId,opts)));
      await expect(client.joinById(host.room.roomId,opts)).rejects.toThrow();
      await expect(client.create('private_duel',{...opts,laps:9})).rejects.toThrow('settings-invalid');
      await host.room.leave();drivers.shift();
      await until(()=>drivers[0].view?.host===drivers[0].room.sessionId);
      drivers[0].room.send('start');
      await until(()=>drivers.every(d=>d.view?.phase==='drawing'));
      drivers[0].room.send('line',{round:1,samples:[[0,0,0],[0,1,1],[0,2,2],[0,3,-1]]});
      await until(()=>drivers[0].error);
      expect(drivers[0].error).toMatchObject({category:'drawing',reason:'line-unreadable'});
      expect(drivers.slice(1).every(d=>!d.error)).toBe(true);
      expect(drivers.every(d=>!d.view?.drivers.some(s=>s.ready))).toBe(true);
    }finally{await Promise.allSettled(drivers.map(d=>d.room.leave()));}
  });
  it('admits rooms by circuit weight and reserves load for the heaviest Grand Prix round',async()=>{
    const newport=findCircuit('coastal-launch').track, gate=findCircuit('golden-gate').track;
    const opts=(track:typeof newport)=>({circuit:track.id,laps:1,protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions:{[newport.id]:newport.version,[gate.id]:gate.version},name:'A',paint:'glacier'});
    const before=process.env.DUEL_CAPACITY, open:Driver[]=[];
    await until(()=>stats.openRooms===0);
    try{
      process.env.DUEL_CAPACITY='2';
      const host=new Driver(await client.create('private_duel',opts(newport)));open.push(host);
      const schedule={circuit:newport.id,laps:1,grandPrix:[newport.id,gate.id]};
      host.room.send('settings',schedule);
      await until(()=>host.view?.grandPrix?.schedule.length===2);
      expect(stats.snapshot().rooms).toEqual({[newport.id]:1});
      await expect(client.create('private_duel',opts(newport))).rejects.toThrow('server-full');
      host.room.send('settings',{...schedule,grandPrix:null});
      await until(()=>!host.view?.grandPrix);
      open.push(new Driver(await client.create('private_duel',opts(newport))));
      expect(stats.snapshot().rooms).toEqual({[newport.id]:2});
      await until(()=>open.every(d=>d.view?.circuit===newport.id));
      host.room.send('settings',schedule);
      await until(()=>host.error?.reason==='circuit-busy');
      expect(host.view?.grandPrix).toBeUndefined();
      host.error=undefined;
      open[0].room.send('settings',{circuit:gate.id,laps:2});
      await until(()=>open[0].error);
      expect(open[0].error).toMatchObject({category:'lobby',reason:'circuit-busy'});
      await delay(60); expect(open[0].view!.circuit).toBe(newport.id);
      await open.pop()!.room.leave(); await until(()=>stats.openRooms===1);
      open[0].room.send('settings',{circuit:gate.id,laps:2});
      await until(()=>open[0].view?.circuit===gate.id);
      expect(stats.snapshot().rooms).toEqual({[gate.id]:1});
    }finally{
      if(before===undefined)delete process.env.DUEL_CAPACITY; else process.env.DUEL_CAPACITY=before;
      await Promise.allSettled(open.map(d=>d.room.leave()));
    }
  });
  it.each([
    ['coastal-launch',2,1],['coastal-launch',4,1],['golden-gate',4,6],['santa-monica',4,1],['golden-gate',3,1],
  ] as const)('%s with %i browsers and %i laps',async(circuit,count,laps)=>{
    const track=findCircuit(circuit).track;
    const options={name:'Test driver',paint:'glacier',protocol:DUEL_PROTOCOL,physics:RULES.version,compiler:COMPILER_VERSION,versions:{[circuit]:track.version},circuit,laps};
    const drivers=[new Driver(await client.create('private_duel',options))];
    const host=drivers[0], code=host.room.roomId;
    try{
      for(let i=1;i<count;i++)drivers.push(new Driver(await client.joinById(code,{...options,name:'Driver '+(i+1)})));
      await until(()=>host.view?.drivers.length===count);
      host.room.send('start');
      await until(()=>drivers.every(d=>d.view?.phase==='drawing'));
      const samples=createPracticeSamples(track,6,circuit==='santa-monica').map(p=>[p.x,p.z,p.time]);
      for(const d of drivers)d.room.send('line',{round:1,samples});
      await until(()=>drivers.every(d=>d.view?.phase==='countdown'&&d.frame?.countdown));
      const room=matchMaker.getLocalRoomById(code) as DuelRoom;
      // Advance the same room and fixed simulation ticks; omit wall-clock waits in long races.
      const before=host.frame!.countdown;
      await delay(650);
      expect(before-host.frame!.countdown).toBeGreaterThan(19);
      room.setTimestep();
      const advance=async(ticks:number)=>{
        for(let done=0;done<ticks;done+=12){room['advance'](Math.min(ticks-done,12)*1000/60);await delay(0);}
      };
      await advance(193);
      await until(()=>drivers.every(d=>d.frame && d.frame.tick>=9));
      const command={round:1,sequence:1,tick:host.frame!.tick,ability:'hop'};
      host.room.send('ability',command);host.room.send('ability',command);
      await delay(30);await advance(6);
      await until(()=>host.frame?.cars[0].hopCount===1);
      // Only the pressing seat learns its new Hop readiness.
      await until(()=>(host.cooldowns?.hopReadyAt??0)>0);
      expect(drivers[1].cooldowns?.hopReadyAt??0).toBe(0);
      expect(host.frame!.cars.slice(1).every(s=>s.hopCount===0)).toBe(true);
      const dropped=drivers.at(-1)!;const token=dropped.room.reconnectionToken,id=dropped.room.sessionId;
      dropped.room.reconnection.enabled=false;
      dropped.room.connection.close(4001);
      await until(()=>host.view!.drivers.some(s=>s.id===id&&!s.connected));
      await advance(24);
      const restored=new Driver(await client.reconnect(token));
      drivers[drivers.length-1]=restored;
      await until(()=>restored.line && restored.frame);
      expect(restored.room.sessionId).toBe(id);
      expect(restored.frame!.tick).toBeGreaterThan(command.tick);
      for(let i=0;i<300 && host.view?.phase!=='results';i++)await advance(60);
      await until(()=>drivers.every(d=>d.view?.phase==='results'));
      expect(host.frame!.order.every(s=>s.finished && s.finishTime!>0)).toBe(true);
      for(const d of drivers)expect(d.frame!.order).toEqual(host.frame!.order);
      const vote=circuit==='santa-monica'?'redraw':'same';
      if(count>=3){
        // The vote stays open until every driver has chosen, and choices can change until then.
        drivers[0].room.send('rematch',{round:1,vote:'redraw'});
        for(const d of drivers.slice(1,-1))d.room.send('rematch',{round:1,vote:'same'});
        drivers[0].room.send('rematch',{round:1,vote:'same'});
        await until(()=>host.view?.drivers.filter(s=>s.vote).length===count-1 && host.view.drivers[0].vote==='same');
        expect(host.view?.round).toBe(1);
        // One redraw vote from the last driver decides for everyone.
        if(vote==='redraw'){drivers.at(-1)!.room.send('rematch',{round:1,vote:'redraw'});await until(()=>drivers.every(d=>d.view?.round===2));}
      }
      for(const d of drivers)d.room.send('rematch',{round:1,vote});
      await until(()=>drivers.every(d=>d.view?.round===2));
      if(vote==='redraw')expect(host.view?.drivers.every(s=>!s.ready)).toBe(true);
      else {await until(()=>host.frame?.round===2);expect(host.frame!.cars[0].hopCount).toBe(0);}
    }finally{await Promise.allSettled(drivers.map(d=>d.room.leave()));}
  },90000);
});
