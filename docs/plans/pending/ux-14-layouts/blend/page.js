// The working phone: touch, movement and the page around it. The screens themselves are in app.js.
FONTS.then(() => {
const $ = id => document.getElementById(id), calm = matchMedia('(prefers-reduced-motion: reduce)'), wait = ms => new Promise(r => setTimeout(r, calm.matches ? 0 : ms));
const OLD = { home: 'home', 'home-saved': 'home-saved', 'home-first': 'home-first', setup: 'setup-solo', 'setup-friends': 'setup-four', 'setup-trial': 'setup-trial', circuits: 'setup-circuit', cups: 'setup-tour', cup: 'setup-tour', garage: 'setup-driver', 'garage-friends': 'setup-driver', settings: 'app-settings', draw: 'race-draw', preview: 'race-preview', race: 'race', 'race-four': 'race-four', paused: 'race-paused', results: 'results-race', 'results-laps': 'results-race-laps', 'results-trial': 'results-trial' };
const NEW = { home: 'home', 'home-saved': 'home-saved', 'home-first': 'home-first', setup: 'options', 'setup-friends': 'options-friends', 'setup-trial': 'options-trial', circuits: 'circuits', cups: 'cups', cup: 'cups', garage: 'garage', 'garage-friends': 'garage', settings: 'settings', draw: 'draw', preview: 'preview', handoff: 'handoff', race: 'race', 'race-four': 'race-four', paused: 'paused', results: 'results', 'results-laps': 'results-laps', 'results-trial': 'results-trial' };
const ids = Object.keys(PLACES), view = { id: 'home', device: 'promax', land: false, ts: 1, design: 'mix', all: false }; let busy = 0, sayTimer = 0;
$('device').innerHTML = Object.entries(DEVICES).map(([id, d]) => `<option value="${id}">${d.name}</option>`).join('');
const host = () => $('cover').hidden ? $('fit') : $('big'), phone = () => host().querySelector('.phone'), base = id => Object.keys(SCREENS).find(k => SCREENS[k].draw === SCREENS[id].draw);
/** Full screen keeps a strip free for the way back, at the top or on the left, where a phone has its camera: it can never lie on a button.
 * A browser window can be lower than any iPhone; then the phone is laid out at the lowest real height and shrunk to fit. */
const STRIP = 46, how = () => { if ($('cover').hidden) return { device: view.device, land: view.land, ts: view.ts }; const land = innerWidth > innerHeight, w = innerWidth - (land ? STRIP : 0), h = innerHeight - (land ? 0 : STRIP), k = Math.min(1, h / (land ? 375 : 600)); return { land, ts: view.ts, hardware: false, k, size: { w: w / k, h: h / k, top: 0, bottom: 0, side: 0, low: 0 } }; };
const say = text => { $('say').textContent = text; clearTimeout(sayTimer); sayTimer = setTimeout(() => $('say').textContent = '', 5000); };
/** The name of the shown state, for its note and for the other two designs. */
const shown = () => ({ home: S.first ? 'home-first' : S.saved ? 'home-saved' : 'home', setup: S.mode === 'solo' ? 'setup' : `setup-${S.mode}`, garage: S.mode === 'friends' && S.from !== 'home' ? 'garage-friends' : 'garage', race: S.mode === 'friends' ? 'race-four' : 'race', results: S.mode === 'trial' ? 'results-trial' : S.tab === 'Result' ? 'results' : 'results-laps' })[view.id] ?? view.id;
/** On the private page the comparison pictures and the flight lie in a few packs, fetched when first needed. */
const packs = {}, need = name => window.PACKS ? packs[name] ??= new Promise((ok, no) => { const s = document.createElement('script'); s.src = `${name}.js`; s.onload = ok; s.onerror = no; document.head.append(s); }) : Promise.resolve();
const other = which => { const id = (which === 'old' ? OLD : NEW)[shown()]; return id && `${which === 'old' ? 'approved' : 'new'}-${id}-${view.land ? 'l' : 'p'}`; };
function size() {
  const d = DEVICES[view.device], w = view.land ? d.h : d.w, h = view.land ? d.w : d.h, wide = innerWidth > 640, trio = view.all && innerWidth > 900, n = trio && !view.land ? 3 : 1, room = $('stage').clientWidth;
  const k = Math.min(1, (room - 24 * (n - 1)) / n / w, wide ? Math.max(.55, (innerHeight - (innerWidth > 900 ? 150 : 110)) / h) : 1), fit = $('fit'), big = view.land ? [956, 440] : [440, 956];
  fit.style.width = w * k + 'px'; fit.style.height = h * k + 'px'; fit.firstElementChild.style.transform = `scale(${k})`; $('trio').className = trio ? (view.land ? 'down' : 'beside') : '';
  need(`compare-${view.land ? 'l' : 'p'}`).then(() => { for (const which of ['old', 'new']) { const box = $(which), name = other(which), on = trio || view.design === which, f = box.firstElementChild; box.hidden = !on; if (!on) continue; f.style.borderRadius = 52 * k + 'px'; f.style.width = w * k + 'px'; f.style.height = (name ? w * k * big[1] / big[0] : h * k) + 'px'; f.innerHTML = name ? `<img alt="${which === 'old' ? 'The approved' : 'The new'} version of this screen" src="${pic(name)}">` : '<p class="none">This design has no such screen.</p>'; } });
  $('mix').hidden = !trio && view.design !== 'mix'; document.body.classList.toggle('three-up', trio);
}
function words() { const s = SCREENS[shown()], clean = view.id === 'preview' && !S.hazard; $('name').textContent = clean ? 'Your line' : s.title; $('note').textContent = clean ? 'Race this line, or draw it again.' : s.note; for (const [id, on] of [['turn', view.land], ['all3', view.all], ['text', view.ts > 1]]) $(id).setAttribute('aria-pressed', on); for (const b of document.querySelectorAll('[data-design]')) b.setAttribute('aria-pressed', view.design === b.dataset.design); }
/** Draws the screen afresh. quiet: a choice changed on the same screen, so nothing slides in; the picture fades over if it is another one. */
function show(quiet = false) {
  const old = phone(), from = quiet && old?.querySelector('.world > .frame:last-of-type'), scrolls = quiet && old ? [...old.querySelectorAll('.scroll')].map(e => e.scrollTop) : [], keep = quiet && old?.contains(document.activeElement) ? { ...document.activeElement.dataset } : null;
  host().innerHTML = drawPhone(view.id, how()); const now = phone();
  if (quiet) { now.querySelector('.enter')?.classList.remove('enter'); now.querySelectorAll('.scroll').forEach((e, i) => e.scrollTop = scrolls[i] ?? 0); if (keep) [...now.querySelectorAll('button')].find(b => ['set', 'act', 'flip', 'pick', 'paint'].some(k => keep[k] && b.dataset[k] === keep[k]))?.focus({ preventScroll: true }); }
  const top = now.querySelector('.world > .frame'); if (from && top && from.dataset.name !== top.dataset.name) { const under = from.cloneNode(true); under.style.animation = 'none'; under.setAttribute('inert', ''); top.before(under); top.classList.add('in'); setTimeout(() => under.remove(), 340); }
  if ($('cover').hidden) size(); else { now.style.transformOrigin = '0 0'; now.style.transform = `scale(${how().k})`; } words(); clock(); ready();
}
const loaded = new Set(); /** Fetches the flight and the neighbours of the shown picture early. */
function ready() { if (!['home', 'setup'].includes(view.id)) return; const k = how().land ? 'l' : 'p', keep = S, names = [], small = !how().land && phone().matches('.short');
  if (S.circuit === 'coastal-launch') need(`fly-${S.mode}-${k}`).then(() => { if (!window.PACKS) for (let i = 0; i <= 12; i++) new Image().src = pic(`fly-${S.mode}-${k}-${String(i).padStart(2, '0')}`); });
  if (view.id === 'home') for (const mode of ['solo', 'friends', 'trial']) { S = { ...keep, mode }; names.push(worldName(small && mode === 'friends' ? 's' : k)); } else for (const n of [1, ids.length - 1]) { S = { ...keep, circuit: ids[(ids.indexOf(keep.circuit) + n) % ids.length] }; names.push(worldName(small && keep.mode === 'friends' ? 's' : k)); }
  S = keep; for (const n of names) if (!loaded.has(n)) { loaded.add(n); new Image().src = pic(n); } }
const go = async (id, state = {}) => { const mine = ++busy, old = phone(); old?.querySelector('.ui')?.classList.add('leave'); await wait(id === view.id ? 0 : 120); if (mine !== busy) return; Object.assign(S, state); view.id = id; show(); if (id === 'draw') draw(); };
/** Drawing needs the whole phone on the screen, also when the page was scrolled down to its buttons. */
const whole = () => { if (!$('cover').hidden) return; const r = $('fit').getBoundingClientRect(); if (r.top < 0 || r.bottom > innerHeight && r.top > 8) scrollTo({ top: scrollY + r.top - Math.max(0, Math.min(8, (innerHeight - r.height) / 2)), behavior: 'instant' }); };
/** The camera flies from the starting grid up to the drawing view: thirteen pictures from the real scene. */
async function fly() {
  whole();
  const near = ['home', 'setup'].includes(view.id) && S.circuit === 'coastal-launch' && (S.mode !== 'friends' || S.players === 4); // the other views have no flight in this mockup and only fade
  if (S.circuit !== 'coastal-launch' || !['home', 'setup'].includes(view.id)) { S.circuit = 'coastal-launch'; say('This mockup drives only at Newport Island.'); }
  const mine = ++busy, k = how().land ? 'l' : 'p', name = i => pic(`fly-${S.mode}-${k}-${String(i).padStart(2, '0')}`), p = phone(); S.line = null; p.querySelector('.ui').classList.add('leave'); p.querySelectorAll('.shade').forEach(e => e.classList.add('leave'));
  if (!calm.matches && near) { await need(`fly-${S.mode}-${k}`); if (view.id === 'home') { p.querySelector('.world').insertAdjacentHTML('beforeend', frame(box(how()), `fly-${S.mode}-${k}-00`).replace('class="frame"', 'class="frame in"')); p.classList.add('flying'); await wait(420); }
    p.classList.remove('drift'); p.querySelectorAll('.tag').forEach(t => t.remove()); const img = p.querySelector('.world > .frame:last-of-type img'); for (let i = 0; i <= 12; i++) { if (mine !== busy) return; img.src = name(i); await wait(54); } } else await wait(160);
  if (mine === busy) { view.id = 'draw'; show(); draw(); }
}
const segment = (svg, a, b) => { const s = document.createElementNS('http://www.w3.org/2000/svg', 'path'); s.setAttribute('d', `M${a[0]} ${a[1]}L${b[0]} ${b[1]}`); s.setAttribute('stroke', colour(b[2])); s.setAttribute('stroke-width', 10); s.setAttribute('stroke-linecap', 'round'); svg.append(s); };
/** Empty course: draw yourself. If nobody touches it for a moment, the practice lap draws itself. */
async function draw() {
  whole();
  const mine = ++busy, land = how().land, k = land ? 'l' : 'p', svg = phone().querySelector('.line-art'), demo = LINES[k], under = document.createElementNS('http://www.w3.org/2000/svg', 'path'), finger = document.createElementNS('http://www.w3.org/2000/svg', 'circle');
  svg.innerHTML = ''; under.setAttribute('class', 'stroke-under'); finger.setAttribute('class', 'finger'); finger.setAttribute('r', 17); svg.append(under); let pts = [];
  const add = p => { pts.push(p); under.setAttribute('d', pts.map((q, i) => `${i ? 'L' : 'M'}${q[0]} ${q[1]}`).join('')); if (pts.length > 1) segment(svg, pts.at(-2), p); finger.setAttribute('cx', p[0]); finger.setAttribute('cy', p[1]); svg.append(finger); };
  const done = own => { if (mine !== busy && !own) return; S.line = own ? { k, pts } : null; S.hazard = false; view.id = 'preview'; show(); };
  const root = phone(), at = e => { const m = svg.getScreenCTM(), p = new DOMPoint(e.clientX, e.clientY).matrixTransform(m.inverse()); return [Math.round(p.x * 10) / 10, Math.round(p.y * 10) / 10]; }; let drawing = null, last = 0, pace = 22;
  root.style.touchAction = 'none';
  root.onpointerdown = e => { if (e.target.closest('button') || drawing !== null) return; busy++; drawing = e.pointerId; last = e.timeStamp; root.setPointerCapture(drawing); svg.replaceChildren(under); pts = []; add([...at(e), pace]); };
  root.onpointermove = e => { if (e.pointerId !== drawing) return; const p = at(e), q = pts.at(-1), far = Math.hypot(p[0] - q[0], p[1] - q[1]); if (far < 5) return; const v = far / Math.max(8, e.timeStamp - last) * 1000; pace += (Math.min(34, 9 + v / 26) - pace) * .3; last = e.timeStamp; add([...p, pace]); };
  root.onpointerup = root.onpointercancel = e => { if (e.pointerId !== drawing) return; drawing = null; const long = pts.reduce((s, p, i) => i ? s + Math.hypot(p[0] - pts[i - 1][0], p[1] - pts[i - 1][1]) : 0, 0); if (long > 700) done(true); else { say('Draw a whole lap, starting at the chequered line.'); svg.replaceChildren(); } };
  if (calm.matches) return; await wait(1500); for (const p of [...demo, demo[0]]) { if (mine !== busy) return; add(p); await wait(p[2] < 20 ? 34 : 20); } await wait(350); if (mine === busy) done(false);
}
let ticking = 0; function clock() { clearInterval(ticking); const c = phone()?.querySelector('[data-clock]'); if (!c || view.id !== 'race') return; const from = performance.now() - 14320; if (!calm.matches) ticking = setInterval(() => { const t = (performance.now() - from) / 1000; c.textContent = `00:${t.toFixed(2).padStart(5, '0')}`; if (t > 59) clearInterval(ticking); }, 50); }
const step = n => { S.circuit = ids[(ids.indexOf(S.circuit) + n + ids.length) % ids.length]; show(true); }, later = text => () => say(text);
const ACTS = { home: () => go('home', { turn: 1, line: null, saved: view.id === 'discard' ? false : S.saved }), draw: () => { S.turn = 1; fly(); }, 'draw-quick': () => { S.turn = 1; fly(); }, 'draw-tour': () => { Object.assign(S, { turn: 1, circuit: 'santa-monica' }); fly(); }, 'draw-cup': () => { Object.assign(S, { turn: 1, circuit: CUPS[S.cup][0] }); fly(); }, 'draw-next': () => { S.line = null; go('draw', { turn: 2 }); }, again: () => { S.line = null; go('draw'); }, prev: () => step(-1), next: () => step(1), random: () => { let id = S.circuit; while (id === S.circuit) id = ids[Math.floor(Math.random() * ids.length)]; go('setup', { circuit: id }); },
  garage: () => go('garage', view.id === 'collection' ? {} : { from: ['setup', 'cup'].includes(view.id) ? view.id : 'home', who: 0 }), own: later('Your own tour keeps the approved screen for picking and ordering races.'), challenge: later('Challenges come after you choose a design.'), tutorial: later('The tutorial comes after you choose a design.'), touch: later('The touch test comes after you choose a design.') };
const act = a => a.startsWith('mode-') ? go('setup', { mode: a.slice(5) }) : a.startsWith('cup-') ? go('cup', { cup: a.slice(4), mode: S.mode === 'trial' ? 'solo' : S.mode }) : (ACTS[a] ?? (() => go(a)))();
addEventListener('click', e => {
  const b = e.target.closest('button'), d = b?.dataset ?? {};
  if (!b) { if (view.id === 'race' && e.target.closest('#fit .phone, #big .phone')) go('results', { tab: 'Result' }); return; }
  if (d.open) { S = { ...start(), ...SCREENS[d.open].state }; ++busy; view.id = base(d.open); view.design = 'mix'; show(); if (view.id === 'draw') draw(); $('try').scrollIntoView(); return; }
  if (!b.closest('.phone')) { if (d.design) { view.design = d.design; view.all = false; size(); words(); return; } if (b.id === 'turn') view.land = !view.land; else if (b.id === 'all3') view.all = !view.all; else if (b.id === 'text') view.ts = view.ts > 1 ? 1 : 1.35; else if (b.id === 'full') { view.design = 'mix'; $('cover').hidden = false; } else if (b.id === 'leave') { $('cover').hidden = true; $('big').innerHTML = ''; } document.body.classList.toggle('covered', !$('cover').hidden); S.line = null; ++busy; show(); if (view.id === 'draw') draw(); return; }
  if (d.set) { const [key, value] = d.set.split('='); S[key] = /^\d$/.test(value) ? +value : value; show(true); }
  else if (d.paint) { S.crew[S.mode === 'friends' && S.from !== 'home' ? Math.min(S.who, S.players - 1) : 0][1] = d.paint; show(true); }
  else if (d.flip) { S[d.flip] = !S[d.flip]; show(true); }
  else if (d.pick) go('setup', { circuit: d.pick });
  else if (b.matches('.pad')) say('Thrust and Hop only show their look here. Tap the circuit to finish the race.'); else if (d.act) act(d.act); else if (b.matches('[data-lock]')) say(b.getAttribute('aria-label'));
});
addEventListener('change', e => { if (e.target.matches('.entry input')) { const i = S.mode === 'friends' && S.from !== 'home' ? Math.min(S.who, S.players - 1) : 0; S.crew[i][0] = e.target.value.trim() || `Player ${i + 1}`; e.target.value = S.crew[i][0]; } });
let swipe = null; addEventListener('pointerdown', e => { swipe = view.id === 'setup' && e.target.closest('#fit .phone, #big .phone') && !e.target.closest('button') ? [e.clientX, e.clientY] : null; }); addEventListener('pointerup', e => { if (swipe && Math.abs(e.clientX - swipe[0]) > 40 && Math.abs(e.clientY - swipe[1]) < 60) step(e.clientX < swipe[0] ? 1 : -1); swipe = null; });
$('device').onchange = e => { view.device = e.target.value; show(); }; let wideWas = innerWidth; addEventListener('resize', () => { if (innerWidth === wideWas && $('cover').hidden) return; wideWas = innerWidth; if (!$('cover').hidden) show(true); else size(); thumbs(); });
function thumbs() { const keep = S, list = Object.entries(SCREENS), room = $('thumbs').clientWidth, n = Math.max(2, Math.floor((room + 20) / 188)), w = Math.min(200, (room - 20 * (n - 1)) / n), k = w / 440; $('thumbs').style.gridTemplateColumns = `repeat(${n}, minmax(0, 1fr))`; $('thumbs').innerHTML = list.map(([id, s]) => { S = { ...start(), ...s.state }; return `<div class="thumb"><div class="fit" style="width:${w}px;height:${956 * k}px" inert>${drawPhone(id).replace('style="', `style="transform:scale(${k});`)}</div><button type="button" data-open="${id}">${s.title}</button></div>`; }).join(''); S = keep; }
$('taps').innerHTML = [['The same race as last time', 2, 1, 1], ['Any other circuit, chosen from the pictures', 4, 4, 3], ['With friends, same circuit', 2, 2, 2], ['Go on with a saved tour', 1, 1, 2]].map(([what, ...n]) => `<b>${what}</b><div>${['Approved', 'Combined', 'New'].map((name, i) => `<div class="tap ${i === 1 ? 'mix' : ''}"><span>${name}</span>${'<i></i>'.repeat(n[i])}<em>${n[i]}</em></div>`).join('')}</div>`).join('');
const asked = location.hash.slice(1); if (SCREENS[asked]) { S = { ...start(), ...SCREENS[asked].state }; view.id = base(asked); }
show(); thumbs(); if (view.id === 'draw') draw();
});
