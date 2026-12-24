// The working phone: touch, movement and the page around it. The screens themselves are in app.js.
{
const $ = id => document.getElementById(id), calm = matchMedia('(prefers-reduced-motion: reduce)'), wait = ms => new Promise(r => setTimeout(r, calm.matches ? 0 : ms));
const APPROVED = { home: 'home', 'home-friends': 'home', 'home-trial': 'home', 'home-saved': 'home-saved', 'home-first': 'home-first', circuits: 'setup-circuit', options: 'setup-solo', 'options-friends': 'setup-four', 'options-trial': 'setup-trial', cups: 'setup-tour', garage: 'setup-driver', settings: 'app-settings', draw: 'race-draw', preview: 'race-preview', race: 'race', 'race-four': 'race-four', paused: 'race-paused', results: 'results-race', 'results-laps': 'results-race-laps', 'results-trial': 'results-trial' };
const ids = Object.keys(PLACES), view = { id: 'home', device: 'promax', land: false, ts: 1, compare: false }; let busy = 0, sayTimer = 0;
$('device').innerHTML = Object.entries(DEVICES).map(([id, d]) => `<option value="${id}">${d.name}</option>`).join('');
const host = () => $('cover').hidden ? $('fit') : $('big'), phone = () => host().querySelector('.phone');
const how = () => $('cover').hidden ? { device: view.device, land: view.land, ts: view.ts } : { land: innerWidth > innerHeight, ts: view.ts, hardware: false, size: { w: innerWidth, h: innerHeight, top: 0, bottom: 0, side: 0, low: 0 } };
const say = text => { $('say').textContent = text; clearTimeout(sayTimer); sayTimer = setTimeout(() => $('say').textContent = '', 5000); };
/** The name of the shown state, for its note and its approved counterpart. */
const shown = () => ({ home: S.first ? 'home-first' : S.saved ? 'home-saved' : S.mode === 'solo' ? 'home' : `home-${S.mode}`, options: S.mode === 'solo' ? 'options' : `options-${S.mode}`, race: S.mode === 'friends' ? 'race-four' : 'race', results: S.mode === 'trial' ? 'results-trial' : S.tab === 'Result' ? 'results' : 'results-laps' })[view.id] ?? view.id;
function size() {
  const d = DEVICES[view.device], w = view.land ? d.h : d.w, h = view.land ? d.w : d.h, wide = innerWidth > 640, two = view.compare && APPROVED[shown()], room = $('stage').clientWidth, side = two && !(view.land);
  const k = Math.min(1, (room - (side ? 24 : 0)) / (side ? 2 : 1) / w, wide ? Math.max(.6, (innerHeight - (innerWidth > 900 ? 110 : 60)) / h) : 1), fit = $('fit');
  fit.style.width = w * k + 'px'; fit.style.height = h * k + 'px'; fit.firstElementChild.style.transform = `scale(${k})`;
  $('pair').style.flexDirection = view.land ? 'column' : 'row'; $('old').hidden = $('cap').hidden = !two;
  if (two) { const K = view.land ? 'l' : 'p', b = view.land ? [956, 440] : [440, 956], o = $('oldfit'); o.innerHTML = `<img alt="The approved version of this screen" src="pictures/approved-${two}-${K}.webp">`; o.style.width = w * k + 'px'; o.style.height = w * k * b[1] / b[0] + 'px'; }
}
function words() {
  const s = SCREENS[shown()], clean = view.id === 'preview' && !S.hazard; $('name').textContent = clean ? 'Your line' : s.title; $('note').textContent = clean ? 'Race this line, or draw it again.' : s.note; for (const [id, on] of [['turn', view.land], ['compare', view.compare], ['text', view.ts > 1]]) $(id).setAttribute('aria-pressed', on);
  $('compare').hidden = !APPROVED[shown()];
}
/** Draws the screen afresh. quiet: a choice changed on the same screen, so nothing slides in; the picture fades over if it is another one. */
function show(quiet = false) {
  const old = phone(), from = quiet && old?.querySelector('.world > .frame:last-of-type'), scrolls = quiet && old ? [...old.querySelectorAll('.scroll')].map(e => e.scrollTop) : [], keep = quiet && old?.contains(document.activeElement) ? document.activeElement.dataset : null;
  host().innerHTML = drawPhone(view.id, how()); const now = phone();
  if (quiet) { now.querySelector('.enter')?.classList.remove('enter'); now.querySelectorAll('.scroll').forEach((e, i) => e.scrollTop = scrolls[i] ?? 0); if (keep) [...now.querySelectorAll('button')].find(b => ['set', 'act', 'flip', 'pick'].some(k => keep[k] && b.dataset[k] === keep[k]))?.focus({ preventScroll: true }); }
  const top = now.querySelector('.world > .frame'); if (from && top && from.dataset.name !== top.dataset.name) { const under = from.cloneNode(true); under.style.animation = 'none'; under.setAttribute('inert', ''); top.before(under); top.classList.add('in'); setTimeout(() => under.remove(), 340); }
  if ($('cover').hidden) size(); words(); clock(); ready();
}
const loaded = new Set(); /** Fetches the flight and the neighbours of the shown picture early. */
function ready() { if (view.id !== 'home') return; const k = how().land ? 'l' : 'p', keep = S, names = [], short = !how().land && phone().matches('.short'); if (S.circuit === 'coastal-launch') for (let i = 0; i <= 12; i++) names.push(`fly-${S.mode}-${k}-${String(i).padStart(2, '0')}`); for (const mode of Object.keys(MODES)) { S = { ...keep, mode }; names.push(worldName(short && mode === 'friends' ? 's' : k)); } for (const n of [1, ids.length - 1]) { S = { ...keep, circuit: ids[(ids.indexOf(keep.circuit) + n) % ids.length] }; names.push(worldName(short && keep.mode === 'friends' ? 's' : k)); } S = keep; for (const n of names) if (!loaded.has(n)) { loaded.add(n); new Image().src = pic(n); } }
const go = async (id, state = {}) => { const mine = ++busy, old = phone(); old?.querySelector('.ui')?.classList.add('leave'); await wait(id === view.id ? 0 : 130); if (mine !== busy) return; Object.assign(S, state); view.id = id; show(); if (id === 'draw') draw(); };
/** Drawing needs the whole phone on the screen, also when the page was scrolled down to its buttons. */
const whole = () => { if (!$('cover').hidden) return; const r = $('fit').getBoundingClientRect(); if (r.top < 0 || r.bottom > innerHeight && r.top > 8) scrollTo({ top: scrollY + r.top - Math.max(0, Math.min(8, (innerHeight - r.height) / 2)), behavior: 'instant' }); };
/** The camera flies from the starting grid up to the drawing view: thirteen pictures from the real scene. */
async function fly() {
  whole();
  const seen = `${S.mode}${S.mode === 'friends' ? S.players : ''}`, near = ['home', 'options'].includes(view.id) && S.circuit === 'coastal-launch' && ['solo', 'trial', 'friends4'].includes(seen); // the other views have no flight in this mockup and only fade
  if (S.circuit !== 'coastal-launch' || view.id === 'cups') { S.circuit = 'coastal-launch'; say('This mockup drives only at Newport Island.'); }
  const mine = ++busy, k = how().land ? 'l' : 'p', top = phone().querySelector('.world > .frame:last-of-type'); S.line = null; phone().querySelector('.ui').classList.add('leave'); phone().querySelector('.shade')?.classList.add('leave');
  if (!calm.matches && near && top) { phone().classList.remove('drift'); phone().querySelectorAll('.tag').forEach(t => t.remove()); const img = top.querySelector('img'); for (let i = 0; i <= 12; i++) { if (mine !== busy) return; img.src = pic(`fly-${S.mode}-${k}-${String(i).padStart(2, '0')}`); await wait(54); } } else await wait(160);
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
const step = n => { S.circuit = ids[(ids.indexOf(S.circuit) + n + ids.length) % ids.length]; show(true); };
const ACTS = { home: () => go('home', { turn: 1, line: null }), draw: () => { S.turn = 1; fly(); }, 'draw-next': () => { S.line = null; go('draw', { turn: 2 }); }, again: () => { S.line = null; go('draw'); }, handoff: () => go('handoff'), race: () => go('race'), paused: () => go('paused'), prev: () => step(-1), next: () => step(1), random: () => { let id = S.circuit; while (id === S.circuit) id = ids[Math.floor(Math.random() * ids.length)]; go('home', { circuit: id }); } };
addEventListener('click', e => {
  const b = e.target.closest('button'), d = b?.dataset ?? {};
  if (!b) { if (view.id === 'race' && e.target.closest('.phone') && !e.target.closest('.thumb')) go('results', { tab: 'Result' }); return; }
  if (d.open) { const s = SCREENS[d.open]; S = { ...start(), ...s.state }; ++busy; view.id = s.draw === home ? 'home' : s.draw === options ? 'options' : s.draw === race ? 'race' : s.draw === results ? 'results' : d.open; show(); if (view.id === 'draw') draw(); $('try').scrollIntoView(); return; }
  if (!b.closest('.phone')) { if (b.id === 'turn') view.land = !view.land; else if (b.id === 'compare') view.compare = !view.compare; else if (b.id === 'text') view.ts = view.ts > 1 ? 1 : 1.35; else if (b.id === 'full') $('cover').hidden = false; else if (b.id === 'leave') { $('cover').hidden = true; $('big').innerHTML = ''; } S.line = null; ++busy; show(); if (view.id === 'draw') draw(); return; }
  if (d.set) { const [key, value] = d.set.split('='); S[key] = /^\d$/.test(value) ? +value : value; show(true); }
  else if (d.flip) { S[d.flip] = !S[d.flip]; show(true); }
  else if (d.pick) go('home', { circuit: d.pick });
  else if (d.act === view.id && ['cups', 'garage', 'settings'].includes(d.act)) { if (!b.matches('.tab')) say('This screen comes after you choose a design.'); }
  else if (d.act) (ACTS[d.act] ?? (() => go(d.act)))(); else if (b.matches('[data-lock]')) say(b.getAttribute('aria-label'));
});
addEventListener('change', e => { if (e.target.matches('.name input')) { S.name = e.target.value.trim() || 'Alber'; e.target.value = S.name; } });
let swipe = null; addEventListener('pointerdown', e => { swipe = view.id === 'home' && !S.first && e.target.closest('.phone') && !e.target.closest('.thumb, button') ? [e.clientX, e.clientY] : null; }); addEventListener('pointerup', e => { if (swipe && Math.abs(e.clientX - swipe[0]) > 40 && Math.abs(e.clientY - swipe[1]) < 60) step(e.clientX < swipe[0] ? 1 : -1); swipe = null; });
$('device').onchange = e => { view.device = e.target.value; show(); }; let wideWas = innerWidth; addEventListener('resize', () => { if (innerWidth === wideWas && $('cover').hidden) return; wideWas = innerWidth; if (!$('cover').hidden) show(true); else size(); thumbs(); });
function thumbs() { const keep = S, list = Object.entries(SCREENS), room = $('thumbs').clientWidth, n = Math.max(2, Math.floor((room + 20) / 188)), w = Math.min(200, (room - 20 * (n - 1)) / n), k = w / 440; $('thumbs').style.gridTemplateColumns = `repeat(${n}, minmax(0, 1fr))`; $('thumbs').innerHTML = list.map(([id, s]) => { S = { ...start(), ...s.state }; return `<div class="thumb"><div class="fit" style="width:${w}px;height:${956 * k}px" inert>${drawPhone(id).replace('style="', `style="transform:scale(${k});`)}</div><button type="button" data-open="${id}">${s.title}</button></div>`; }).join(''); S = keep; }
$('taps').innerHTML = [['The same race as last time', 2, 1], ['Any other circuit, chosen from the pictures', 4, 3], ['With friends, same circuit', 2, 2]].map(([what, a, b]) => `<b>${what}</b><div>${[['Approved', a, ''], ['New', b, 'new']].map(([n, c, cls]) => `<div class="tap ${cls}">${'<i></i>'.repeat(c)}<span>${n}: ${c}</span></div>`).join('')}</div>`).join('');
const asked = location.hash.slice(1); if (SCREENS[asked]) { S = { ...start(), ...SCREENS[asked].state }; view.id = { [asked]: asked, 'home-first': 'home', 'home-saved': 'home', 'home-friends': 'home', 'home-trial': 'home', 'options-friends': 'options', 'options-trial': 'options', 'race-four': 'race', 'results-laps': 'results', 'results-trial': 'results' }[asked]; }
show(); thumbs(); if (view.id === 'draw') draw();
}
