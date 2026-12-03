import type { Page } from '@playwright/test';
import { waitForPhase } from '../browser/ui';

/** Draws the course centreline, or a Hop shortcut when named, as a real stroke (mouse or touch) and locks the line. */
export async function draw(page:Page,touch:boolean,shortcut?:string,{allowCupTimedStart=false}={}){
  await waitForPhase(page,'drawing',35000);
  // Drawing starts while the modal paddock is still fading. A real down must
  // hit the canvas, and the drawing camera must accept the projected point.
  await page.waitForFunction(()=>{
    const game=(window as any).__roadster;
    if (!game?.getGraphics().renderReady || game.getWorld().cameraMoving) return false;
    const start=game.project(game.getTrack().centerline[0]);
    return document.elementFromPoint(start.x,start.y) instanceof HTMLCanvasElement;
  },undefined,{timeout:30_000});
  const points=await page.evaluate((shortcut?:string)=>{
    type P={x:number;z:number};
    const g=(window as any).__roadster,t=g.getTrack();
    let path:P[]=t.centerline;
    if(shortcut){
      // Same splice as createPracticeSamples: centreline, the shortcut branch, then centreline again.
      const s=t.hopShortcuts.find((h:{id:string})=>h.id===shortcut);
      const a=t.distances.findIndex((d:number)=>d>=s.entryProgress),b=t.distances.findIndex((d:number)=>d>=s.exitProgress);
      path=[...t.centerline.slice(0,a),...s.branch,...t.centerline.slice(b)];
    }
    const along=[0];for(let i=1;i<path.length;i++)along.push(along[i-1]+Math.hypot(path[i].x-path[i-1].x,path[i].z-path[i-1].z));
    const total=along.at(-1)!,count=72,out:{x:number;y:number;time:number}[]=[];
    for(let k=0,j=0;k<=count;k++){
      const d=k/count*total;while(j<path.length-2&&along[j+1]<d)j++;
      const f=(d-along[j])/Math.max(1e-9,along[j+1]-along[j]);
      out.push({...g.project({x:path[j].x+(path[j+1].x-path[j].x)*f,z:path[j].z+(path[j+1].z-path[j].z)*f}),time:d/total*6});
    }
    return shortcut?out:t.centerline.flatMap((p:unknown,i:number)=>i%Math.max(1,Math.floor(t.centerline.length/54))===0||i===t.centerline.length-1?[{...g.project(p),time:t.distances[i]/t.length*6}]:[]) as {x:number;y:number;time:number}[];
  },shortcut);
  // Flake diagnostics (B18a review 6): what is under the first point right before the press, and every paddock screen
  // and button press while the stroke runs. A preview timeout reports them instead of a bare timeout.
  const first=await page.evaluate(([x,y])=>{
    const log:string[]=((window as any).__drawLog=[]);const at=()=>`${document.querySelector('.playground')?.getAttribute('data-phase')}/${(document.querySelector('dialog[open]') as HTMLElement|null)?.dataset.screen??'-'}`;
    new MutationObserver(()=>log.push(`${Math.round(performance.now())} screen ${at()}`)).observe(document.body,{subtree:true,attributes:true,attributeFilter:['open','data-screen']});
    const t=()=>Math.round(performance.now());
    for(const type of ['pointercancel','lostpointercapture'])document.addEventListener(type,e=>log.push(`${t()} ${type} ${(e.target as Element).tagName}`),true);
    window.addEventListener('blur',()=>log.push(`${t()} blur`));window.addEventListener('resize',()=>log.push(`${t()} resize ${innerWidth}x${innerHeight}`));
    document.addEventListener('visibilitychange',()=>log.push(`${t()} visibility ${document.visibilityState}`));
    document.addEventListener('click',e=>{const b=(e.target as Element).closest?.('button');if(b)log.push(`${Math.round(performance.now())} click "${b.textContent?.trim()}" ${at()} title="${document.querySelector('dialog[open] h2,dialog[open] h1')?.textContent??''}"`);},true);
    const hit=document.elementFromPoint(x,y);return `${hit?.tagName}.${(hit as HTMLElement|null)?.className??''} ${at()}`;
  },[points[0].x,points[0].y]);
  if(!first.startsWith('CANVAS'))throw new Error(`draw: the first point is covered just before the press: ${first}`);
  await page.evaluate(()=>(window as any).__drawLog.push(`${Math.round(performance.now())} press`));
  const cdp=await page.context().newCDPSession(page),epoch=Date.now()/1000;
  if(touch)await cdp.send('Emulation.setTouchEmulationEnabled',{enabled:true});
  for(const [i,p] of points.entries()){
    if(touch)await cdp.send('Input.dispatchTouchEvent',{type:i?'touchMove':'touchStart',touchPoints:[{x:p.x,y:p.y,id:1}],timestamp:epoch+p.time});
    // A drag reports its pressed button on every move, as Playwright's own mouse does; button 'none' with buttons 1 can lose capture on slow runs.
    else await cdp.send('Input.dispatchMouseEvent',{type:i?'mouseMoved':'mousePressed',button:'left',buttons:1,x:p.x,y:p.y,timestamp:epoch+p.time});
  }
  const last=points.at(-1)!;
  if(touch)await cdp.send('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[],timestamp:epoch+last.time+.01});
  else await cdp.send('Input.dispatchMouseEvent',{type:'mouseReleased',button:'left',x:last.x,y:last.y,timestamp:epoch+last.time+.01});
  await cdp.detach();await page.evaluate(()=>(window as any).__drawLog.push(`${Math.round(performance.now())} released`)).catch(()=>{});
  const playground=page.locator('.playground');
  const preview=page.locator('.playground[data-phase="preview"] [data-action="confirm"]:visible');
  const timedStart=page.locator('.playground:is([data-phase="countdown"], [data-phase="racing"])');
  try{
    if(allowCupTimedStart) await preview.or(timedStart).waitFor({timeout:18000});
    else await waitForPhase(page,'preview',18000);
    if(allowCupTimedStart&&await timedStart.count())return;
    try{await preview.click({timeout:10000});}
    catch(error){
      // A Cup deadline can remove the button between finding it and dispatching the click.
      if(!allowCupTimedStart)throw error;
      await timedStart.waitFor({timeout:5000});
    }
  }catch(error){
    const phase=await playground.getAttribute('data-phase').catch(()=>null);
    throw new Error(`draw: could not confirm line in phase ${phase}; first point ${first}; log ${JSON.stringify(await page.evaluate(()=>[...(window as any).__drawLog,`now ${Math.round(performance.now())}`,`text ${document.body.innerText.replace(/\s+/g,' ').slice(0,240)}`]).catch(()=>'page gone'))}`,{cause:error});
  }
}
