// UX-14.8 the stages of a race (owner, Q252). One full screen after Start says what happens next; in Multiplayer the two screens that already
// exist, passing the phone and taking a corner, carry the same stages in small. Only shapes, circuit outlines and car pictures: no new art per circuit.
const flat = path => path.match(/-?[\d.]+ -?[\d.]+/g).map(p => p.split(' ').map(Number));
/** A lap being drawn: the road, the line so far in its pace colours (green fast, red slow, from the bends of the outline) and the finger. */
const lapArt = id => { const p = flat(CIRCUITS[id].path), end = Math.round(p.length * .74), turn = i => { const [a, b, c] = [p[Math.max(0, i - 2)], p[i], p[Math.min(p.length - 1, i + 2)]], d = Math.abs(Math.atan2(c[1] - b[1], c[0] - b[0]) - Math.atan2(b[1] - a[1], b[0] - a[0])); return Math.min(d, 2 * Math.PI - d); };
  const pace = i => { const t = (turn(i) + turn(Math.max(0, i - 1)) + turn(Math.min(p.length - 1, i + 1))) / 3; return t > .62 ? '#ff5a4a' : t > .34 ? '#ffc247' : '#5be36f'; };
  const xs = p.map(q => q[0]), ys = p.map(q => q[1]), x = Math.min(...xs) - 14, y = Math.min(...ys) - 14, wide = Math.min(1, Math.max(...xs.map(v => v - x), 0) / 70); // the outline fills its place; a narrow circuit (LAX) gets thinner strokes, so its lanes stay apart
  return `<svg class="lap" style="--k:${wide.toFixed(2)}" viewBox="${x} ${y} ${Math.max(...xs) + 14 - x} ${Math.max(...ys) + 14 - y}" aria-hidden="true"><path class="edge" d="${CIRCUITS[id].path}"/><path class="road" d="${CIRCUITS[id].path}"/>${p.slice(0, end).map((a, i) => `<path class="ink" style="stroke:${pace(i)};animation-delay:${(.3 + i / end * 1.5).toFixed(2)}s" d="M${a}L${p[i + 1]}"/>`).join('')}<g class="finger" transform="translate(${p[end]})"><circle r="${(13 * wide).toFixed(1)}"/><circle r="${(6 * wide).toFixed(1)}"/></g></svg>`; };
const gridArt = (paints, ghost) => `<span class="grid n${paints.length}${ghost ? ' ghost' : ''}" aria-hidden="true"><i class="floor"></i>${paints.slice().reverse().map(p => carPicture(p)).join('')}</span>`;
/** The phone from above with a pad for every driver: 1 bottom left, then counterclockwise. */
const cornerArt = (crew, circuit) => `<span class="corners" aria-hidden="true">${outline(circuit)}${crew.map(([, paint], i) => `<b class="dsp num c${i}" style="--paint:${PAINT[paint][0]};--on:${PAINT[paint][1]}">${i + 1}</b>`).join('')}</span>`;
const lapsText = n => `${n} lap${n > 1 ? 's' : ''}`;
const ROUNDS = (rounds, at) => `<ol class="strip-rounds num" aria-label="Race ${at + 1} of ${rounds.length}">${rounds.map((r, i) => `<li class="${i < at ? 'done' : i === at ? 'next-up' : ''}" aria-label="Race ${i + 1}, ${CIRCUITS[r].name}${i < at ? ', complete' : i === at ? ', now' : ''}">${i + 1}</li>`).join('')}</ol>`;

/** The screen after Start. Solo Race and Time Trial go on by themselves after 3 seconds; with friends or in a tournament it waits for a tap. */
function stages({ mode = 'solo', players = 1, circuit = 'coastal-launch', laps = 2, crew = CREW, tour = '', at = 0, rounds = tour ? roundsOf(tour) : [] } = {}) {
  return () => {
    const drivers = crew.slice(0, players), id = tour ? rounds[at] : circuit, own = crew[0][1];
    const list = players > 1
      ? [['Draw your lines', `One at a time, ${crew[0][0]} first.`, lapArt(id)], ['Take your corner', 'One corner for each driver.', cornerArt(drivers, id)], ['Race', `${lapsText(laps)}, all together.`, gridArt(drivers.map(d => d[1]))]]
      : [['Draw your line', 'One lap. Your finger sets the pace.', lapArt(id)], mode === 'trial' ? ['Race the clock', `${lapsText(laps)}. The fastest one counts.`, gridArt([own, own], true)] : ['Race', `${lapsText(laps)} against three CPU drivers.`, gridArt([own, ...['cobalt', 'solar', 'verdant'].filter(p => p !== own)])]];
    const over = tour ? `${tour} · race ${at + 1} of ${rounds.length}` : `${CIRCUITS[id].name} · ${lapsText(laps)}`, title = tour ? CIRCUITS[id].name : { solo: 'Solo race', multi: 'Multiplayer', trial: 'Time trial' }[mode];
    const from = mode === 'trial' ? 'setup-trial' : players > 2 ? 'setup-four' : players > 1 ? 'setup-multi' : 'setup-solo';
    return `<div class="safe stages"><header class="head panel-head"><div class="band">${tour ? '' : `<button class="round" data-go="${from}" data-back aria-label="Back to race setup">${icons.back}</button>`}<h1 class="setup-title"><span class="cap">${over}</span><span class="dsp">${title}</span></h1></div>${tour ? homeButton().replace('"Home"', '"Save and exit"') : homeButton()}</header>${tour ? ROUNDS(rounds, at) : ''}
      <ol class="steps n${list.length}">${list.map(([name, line, art], i) => `<li class="step ${i ? '' : 'now'}${i === list.length - 1 ? ' last' : ''}" style="--i:${i};--paint:${PAINT[own][0]}" aria-label="Stage ${i + 1} of ${list.length}: ${name}. ${line}">${art}<span class="say"><b class="tag dsp num">Stage ${i + 1}</b><span class="dsp name">${name}</span><span class="line">${line}</span></span></li>`).join('')}</ol>${main('Draw now', '', 'race-draw', `go${players > 1 || tour ? '' : ' timed'}`)}</div>`;
  };
}

/** The same stages in small: a tick for what is done, red for what is now. Not a control. */
const stageBar = now => `<ol class="stage-bar">${['Draw', 'Corners', 'Race'].map((s, i) => `<li class="${i < now ? 'past' : i === now ? 'now' : ''}" aria-label="Stage ${i + 1} of 3: ${s}${i < now ? ', done' : i === now ? ', now' : ''}"><span>${i < now ? plusMinus.check : ''}${s}</span></li>`).join('')}</ol>`;
/** Between two drivers. Never shows a line: the previous one is hidden from here on. */
const pass = ({ crew = CREW, players = 4, to = 1, circuit = 'golden-gate', laps = 2 } = {}) => () => `<div class="safe passing"><header class="head panel-head"><div class="band"><h1 class="setup-title"><span class="cap">${CIRCUITS[circuit].name} · ${lapsText(laps)}</span><span class="dsp">Multiplayer</span></h1></div>${homeButton()}</header>
  <div class="podium" style="--paint:${PAINT[crew[to][1]][0]}" aria-hidden="true"><span class="dsp num">${to + 1}</span><i class="floor"></i><div class="cars">${carPicture(crew[to][1])}</div></div>
  <div class="pass-side">${stageBar(0)}<h2 class="dsp">Pass to ${crew[to][0]}.</h2><p>The previous line is hidden. Draw yours, then take the ${SEATS[to].toLowerCase()} corner.</p>
  <ol class="turns" aria-label="${to} of ${players} lines locked in">${crew.slice(0, players).map(([name, paint], i) => `<li class="${i < to ? 'past' : i === to ? 'now' : ''}" aria-label="Player ${i + 1}, ${name}: ${i < to ? 'line locked in' : i === to ? 'draws now' : 'waits'}">${chip(i + 1, paint)}${i < to ? plusMinus.check : i === to ? '<span class="cap">Now</span>' : ''}</li>`).join('')}</ol>${main('Draw now', '', 'race-draw')}</div></div>`;
/** Before the start: every driver taps the pad in their corner. The race starts when all are ready. */
const ready = ({ crew = CREW, players = 4, set = [0, 2] } = {}) => c => scene('newport-racing-high', 'newport-start')(c) + `<div class="dim light"></div><div class="safe take">${crew.slice(0, players).map(([name, paint], i) => { const on = set.includes(i); return `<div class="pads ${['bl', 'br', 'tr', 'tl'][i]}"><button class="pad thrust ${on ? 'ready' : 'waits'}" style="--paint:${PAINT[paint][0]};--on:${PAINT[paint][1]}" aria-pressed="${on}" aria-label="Player ${i + 1}, ${name}: ${on ? 'ready' : 'tap when ready'}"><span class="cap num">P${i + 1}</span><span class="dsp">${on ? 'Ready' : 'Tap'}</span>${on ? plusMinus.check : ''}</button></div>`; }).join('')}
  <section class="corner-card" aria-label="Take your corner">${stageBar(1)}<div class="top"><h2 class="dsp">Take your corner.</h2>${homeButton()}</div><p>Tap your numbered pad. Cars pass through each other for the first 3 s.</p>
  <ul class="turns names">${crew.slice(0, players).map(([name, paint], i) => `<li class="${set.includes(i) ? 'past' : ''}">${chip(i + 1, paint)}<b class="cut ok-cut">${name}</b>${set.includes(i) ? plusMinus.check : ''}</li>`).join('')}</ul><div class="row lean"><button class="plate" data-go="race-draw">New lines</button><button class="plate" data-go="setup-four">Setup</button></div></section></div>`;
Object.entries({
  'stages-solo': ['Solo Race', 'Comes after Start and goes on by itself after 3 seconds; a tap on Draw now goes at once.', stages()],
  'stages-four': ['Four players', 'Waits for a tap, because the phone has to reach the first driver.', stages({ mode: 'multi', players: 4, circuit: 'golden-gate', crew: LONG })],
  'stages-two': ['Two players', 'Both sit at the bottom corners.', stages({ mode: 'multi', players: 2, circuit: 'snowy-tahoe' })],
  'stages-trial': ['Time Trial', 'As in Solo Race: goes on after 3 seconds.', stages({ mode: 'trial', circuit: 'capitan-yosemite', laps: 3 })],
  'stages-tour': ['Tournament, first race', 'Takes the place of today’s race intro, so no extra screen. Waits for a tap. The house saves and exits.', stages({ tour: 'Full Tour' })],
  'stages-tour-next': ['Tournament, a later race', 'Before every race: which one it is, and the stages.', stages({ tour: 'Full Tour', at: 3 })],
  'stages-tour-four': ['Cup with four players', 'The same, with the corners.', stages({ mode: 'multi', players: 4, tour: 'Pacific Cup' })],
  'stages-tour-long': ['Custom tour, the longest', 'Twelve races, four players and the longest name first.', stages({ mode: 'multi', players: 4, tour: 'Custom Tour', rounds: [...TOUR, 'lax', 'la-nights'], at: 10, laps: 6, crew: [LONG[1], LONG[0], LONG[2], CREW[3]] })],
  'stages-pass': ['Pass to the next driver', 'Exists today between two drivers. New: the stages, and who has drawn already.', pass({ crew: LONG })],
  'stages-ready': ['Take your corner', 'Exists today before the race. New: the stages. Every driver taps the pad in their corner.', ready({ crew: LONG })],
  'stages-ready-two': ['Take your corner, two players', 'Two pads at the bottom.', ready({ players: 2, set: [1] })],
}).forEach(([id, [title, note, draw]]) => { SCREENS[id] = { group: 'Race start', title, note, draw }; });
