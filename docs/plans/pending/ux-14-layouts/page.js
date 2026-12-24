{
const $ = id => document.getElementById(id), groups = ['Home', 'Setup', 'Race start', 'Results', 'Style', 'App icon'].filter(g => Object.values(SCREENS).some(s => s.group === g));
const view = { id: 'home', device: 'promax', land: false, ts: 1, before: false };
$('device').innerHTML = Object.entries(DEVICES).map(([id, d]) => `<option value="${id}">${d.name}</option>`).join('');
$('groups').innerHTML = groups.map(g => `<button type="button" data-group="${g}">${g}</button>`).join('');
const own = () => { const land = innerWidth > innerHeight; return { land, size: { w: innerWidth, h: innerHeight, top: 0, bottom: 0, side: 0, low: 0 } }; };
function show() {
  const screen = SCREENS[view.id], before = `before-${screen.group.toLowerCase()}`, has = !['Style', 'App icon', 'Race start'].includes(screen.group);
  document.querySelectorAll('#groups button').forEach(b => b.setAttribute('aria-current', b.dataset.group === screen.group));
  $('states').innerHTML = Object.entries(SCREENS).filter(([, s]) => s.group === screen.group && !s.parent).map(([id, s]) => `<button type="button" data-id="${id}" aria-pressed="${id === (screen.parent ?? view.id)}">${s.title}</button>`).join('');
  $('note').textContent = screen.note; $('before').hidden = !has; $('before').setAttribute('aria-pressed', view.before && has);
  $('turn').textContent = view.land ? 'Turn upright' : 'Turn sideways'; $('text').setAttribute('aria-pressed', view.ts > 1);
  const d = DEVICES[view.device], w = view.land ? d.h : d.w, h = view.land ? d.w : d.h, room = $('fit').parentElement.clientWidth, k = Math.min(1, room / w), fit = $('fit');
  fit.innerHTML = view.before && has ? `<img alt="Today’s version" src="${(window.PICTURES || 'pictures/')}${before}-${view.land ? 'l' : 'p'}.webp" style="width:${w}px;height:auto">` : drawPhone(view.id, { ...view });
  fit.style.width = w * k + 'px'; fit.style.height = h * k + 'px'; fit.firstElementChild.style.transform = k < 1 ? `scale(${k})` : '';
  $('scale').textContent = (view.before && has ? 'Today’s web version on an iPhone 16 Pro Max. ' : '') + (k < 1 ? `Shown at ${Math.round(k * 100)} % of full size.` : `Shown at full size, ${w} × ${h} points.`);
  $('board').innerHTML = screen.group === 'Style' ? styleBoard() : screen.group === 'App icon' ? iconBoard() : ''; document.body.classList.toggle('board-first', screen.group === 'App icon');
  if (!$('cover').hidden) { const o = own(); $('big').innerHTML = drawPhone(view.id, { land: o.land, size: o.size, ts: view.ts, hardware: false }); }
}
let timer = 0; // only after a tap on Start: Solo Race and Time Trial go on by themselves
let came = ''; // where the Collection or the stages were opened, for their Back button; empty when chosen from the list
const go = (id, from = '') => { if (!SCREENS[id]) return; clearTimeout(timer); if (id !== view.id) came = from; view.id = id; view.before = false; history.replaceState(null, '', '#' + id); show(); document.querySelector('#states [aria-pressed=true]')?.scrollIntoView({ block: 'nearest', inline: 'center' }); };
document.addEventListener('click', e => {
  const b = e.target.closest('button'); if (!b) return;
  if (b.dataset.group) return go(Object.keys(SCREENS).find(id => SCREENS[id].group === b.dataset.group));
  if (b.dataset.id) return go(b.dataset.id);
  if (b.hasAttribute('data-back') && came) return go(came);
  if (b.dataset.go) { const start = view.id.startsWith('setup') && b.dataset.go.startsWith('stages'); go(b.dataset.go, view.id); if (start) document.querySelectorAll('.steps').forEach(s => s.classList.add('running-in')); const timed = start && document.querySelectorAll('.stages .timed'); if (timed?.length) { timed.forEach(t => t.classList.add('running')); timer = setTimeout(() => go('race-draw'), 3000); } return; }
  if (b.dataset.paint) { // the garage: a locked paint only says what it needs, any other goes on the car
    const garage = b.closest('.garage'), p = b.dataset.paint, say = garage.querySelector('.field small');
    if (b.dataset.need) { say.textContent = `${PAINT_NAMES[p]}: ${b.dataset.need} medals`; return; }
    say.textContent = PAINT_NAMES[p]; garage.querySelector('.podium').style.setProperty('--paint', PAINT[p][0]); garage.querySelector('.car').src = picture('car-' + p);
    for (const o of garage.querySelectorAll('.swatch:not(.locked)')) { const on = o === b; o.classList.toggle('on', on); o.setAttribute('aria-pressed', on); o.innerHTML = on ? plusMinus.check : ''; }
    const tab = garage.querySelector('.tabs .on .chip'); if (tab) { tab.style.setProperty('--paint', PAINT[p][0]); tab.style.setProperty('--on', PAINT[p][1]); } return;
  }
  if (b.closest('.choice') && b.matches('.plate')) { for (const o of b.parentElement.children) { o.classList.toggle('on', o === b); o.setAttribute('aria-pressed', o === b); } return; }
  if (b.matches('.setting[aria-pressed]')) { const on = b.getAttribute('aria-pressed') !== 'true'; b.setAttribute('aria-pressed', on); b.querySelector('.switch').classList.toggle('on', on); return; }
  if (b.id === 'turn') view.land = !view.land; else if (b.id === 'text') view.ts = view.ts > 1 ? 1 : 1.35; else if (b.id === 'before') view.before = !view.before;
  else if (b.id === 'full') $('cover').hidden = false; else if (b.id === 'leave') $('cover').hidden = true; else return;
  show();
});
$('device').onchange = e => { view.device = e.target.value; show(); };
addEventListener('resize', show); addEventListener('hashchange', () => go(location.hash.slice(1)));
if (SCREENS[location.hash.slice(1)]) view.id = location.hash.slice(1);
show();
}
