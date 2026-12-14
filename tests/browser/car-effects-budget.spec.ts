import { expect, test } from '@playwright/test';
import { mkdirSync, writeFileSync } from 'node:fs';
import { REAL_SPEED, waitForPhase } from './ui';
import {circuits} from '../../src/content/circuits';

for (const circuit of circuits.map(c=>c.id)) for (const mode of ['Time Trial', 'Solo Race']) test(`${circuit} ${mode} stays within budget with ground effects, thrust and impact dust`, async ({page}) => {
  const errors:string[]=[];page.on('pageerror',e=>errors.push(e.message));
  await page.setViewportSize({width:844,height:390});
  await page.goto(`/${REAL_SPEED}&circuit=${circuit}&graphics=medium`);
  await page.getByRole('button',{name:mode,exact:true}).click();
  await page.getByRole('button',{name:'Draw racing line',exact:true}).click();
  await page.waitForFunction(()=>(window as any).__roadster.getGraphics().renderReady);
  await page.evaluate(()=>(window as any).__roadster.usePracticeLine());
  await page.getByRole('button',{name:'Race this line',exact:true}).click();await waitForPhase(page,'racing');
  await page.waitForFunction(()=>(window as any).__roadster.getState().race.time>1.2);
  let frame=await page.evaluate((ghost)=>{
    const g=(window as any).__roadster,w=g.getWorld();
    // Rendering-only stress poses. The simulation, command stream and times are untouched.
    for(const car of w.vehicles){
      const update=car.update.bind(car);car.clearEffects();
      car.update=(pose:any,...args:any[])=>{car.impact(args[2]);update({...pose,y:0,airborne:false,hopAge:undefined},20,true,args[2],.15,true,0,-2);};
    }
    if(ghost){const set=w.setGhost.bind(w);w.setGhost=()=>{const s=g.getState().race;set({t:s.time,x:s.position.x+6,z:s.position.z,y:0,heading:s.heading,thrust:false});};}
    return w.scene.getFrameId() as number;
  },mode==='Time Trial');
  // Sample rendered frames after applying the stress poses, even when software WebGL is slow.
  const samples:any[]=[];
  for(let i=0;i<10;i++){
    await page.waitForFunction(previous=>(window as any).__roadster.getWorld().scene.getFrameId()>previous,frame);
    const sample=await page.evaluate(()=>{
      const g=(window as any).__roadster,w=g.getWorld();return {...g.getGraphics(),frame:w.scene.getFrameId(),dust:w.scene.meshes.filter((m:any)=>m.name==='sand-puff-cloud'&&m.isVisible&&m.isEnabled()).length};
    });
    frame=sample.frame;
    samples.push(sample);
  }
  expect(samples.every(s=>s.dust===(mode==='Time Trial'?1:4))).toBe(true);
  expect(Math.max(...samples.map(s=>s.drawCalls))).toBeLessThanOrEqual(mode==='Time Trial'?90:150);
  if(mode==='Time Trial')expect(samples.every(s=>s.ghostVisible)).toBe(true);
  expect(errors).toEqual([]);
  mkdirSync('artifacts/effects-budget',{recursive:true});writeFileSync(`artifacts/effects-budget/${circuit}-${mode.replace(' ','-')}.json`,JSON.stringify({samples,errors},null,2));
});
