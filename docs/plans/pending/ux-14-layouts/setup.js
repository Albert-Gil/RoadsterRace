// UX-14.2 race setup: one screen. The chosen circuit fills the top, the other choices are rows, the start button never moves.
// Approved 2026-12-24 with the red header (Q247).
const PAINT_NAMES = { steel: 'Stainless steel gray', crimson: 'Crimson', cobalt: 'Cobalt blue', solar: 'Solar yellow', verdant: 'Verdant green', ultraviolet: 'Ultraviolet', pearl: 'Pearl White', obsidian: 'Obsidian', copper: 'Copper Alloy', titanium: 'Champagne Titanium' };
const CREW = [['Alber', 'crimson'], ['Maya', 'cobalt'], ['Leo', 'solar'], ['Sam', 'verdant']];
const SEATS = ['Bottom left', 'Bottom right', 'Top right', 'Top left'];
const CUPS = { 'Pacific Cup': ['coastal-launch', 'santa-monica', 'golden-gate'], 'Frontier Cup': ['canyon-south-rim', 'capitan-yosemite', 'snowy-tahoe'], 'Fleet Cup': ['orbital-launchyard', 'la-nights', 'san-diego-fleet'] };
const venuePicture = id => asset(`circuits/${id}.webp`);
const carPicture = paint => `<img class="car" src="${picture('car-' + paint)}" alt="">`;
const outline = id => `<svg class="outline" viewBox="-4 -4 188 100" aria-hidden="true"><path class="under" d="${CIRCUITS[id].path}"/><path d="${CIRCUITS[id].path}"/></svg>`;
const facts = id => `${CIRCUITS[id].level} · ${CIRCUITS[id].metres} m`;
const spoken = id => `${CIRCUITS[id].name}, ${CIRCUITS[id].level.replace(' / ', ' ')}, ${CIRCUITS[id].metres} metres`;
const plusMinus = { check: I('<path d="m5 12.5 4.5 4.5L19 7.5"/>'), less: I('<path d="M5 12h14"/>'), more: I('<path d="M5 12h14M12 5v14"/>'), higher: I('<path d="m6 14 6-6 6 6"/>'), lower: I('<path d="m6 10 6 6 6-6"/>'), dice: I('<rect x="4" y="4" width="16" height="16" rx="3"/><path d="M8.500 8.500v.1m7 0v.1m-3.500 3.400v.1m-3.500 3.400v.1m7 0v.1" stroke-width="2.600"/>') };

const roundsOf = tour => tour === 'Full Tour' ? Object.keys(CIRCUITS) : CUPS[tour] ?? ['santa-monica', 'capitan-yosemite', 'snowy-tahoe', 'golden-gate', 'la-nights'];

function setup({ mode = 'solo', players = 1, tour = '', stage = 'all', circuit = 'coastal-launch', laps = 2, level = 1, ghost = true, crew = CREW } = {}) {
  return ({ land, short }) => {
    let n = 0;
    const field = (name, note, control, cls = '') => `<section class="field ${cls}"><h2 class="sec"><b class="dsp num">${String(++n).padStart(2, '0')}</b>${name}${note ? `<small>${note}</small>` : ''}</h2>${control}</section>`;
    const title = `<div class="band"><h1 class="setup-title"><span class="cap">Race setup</span><span class="dsp">${{ solo: 'Solo race', multi: 'Multiplayer', trial: 'Time trial' }[mode]}</span></h1></div>`;
    const tools = `<div class="setup-tools">${gearButton()}${homeButton()}</div>`;
    const format = mode === 'trial' || stage === 'first' ? '' : field('Race format', '', choice('Race format', ['Single race', 'Tournament'], tour ? 1 : 0));
    const rounds = tour ? roundsOf(tour) : [], shown = tour ? rounds[0] : circuit;
    const change = `<span class="plate change">Change</span>`;
    const number = `<span class="sec"><b class="dsp num">${String(++n).padStart(2, '0')}</b>${tour ? 'Races' : 'Circuit'}</span>`;
    const venue = tour
      ? `<button class="venue" data-go="setup-tour" aria-label="Races: ${tour}, ${rounds.length} races, first ${CIRCUITS[shown].name}. Change races">${number}<span class="strip" aria-hidden="true">${rounds.map(id => `<i style="background-image:url('${venuePicture(id)}')"></i>`).join('')}</span><span class="venue-line"><span class="words"><span class="dsp">${tour}</span><span class="cap">${rounds.length} races · first ${CIRCUITS[shown].name}</span></span>${change}</span></button>`
      : `<${stage === 'first' ? 'div' : 'button'} class="venue"${stage === 'first' ? '' : ` data-go="setup-circuit${mode === 'trial' ? '-trial' : ''}" aria-label="Circuit: ${spoken(circuit)}. Change circuit"`}>${number}<span class="venue-line"><span class="words"><span class="dsp">${CIRCUITS[circuit].name}</span><span class="cap">${facts(circuit)}</span></span>${stage === 'first' ? '' : change}</span></${stage === 'first' ? 'div' : 'button'}>`;
    const art = `<div class="hero-art"><i style="background-image:url('${venuePicture(shown)}')"></i></div>`, hero = `<div class="hero">${land ? '' : art}${land ? title : `<header class="head">${title}${tools}</header>`}${format}${venue}</div>`;
    const who = mode === 'solo' ? field('Rivals', 'Apex, Vector and Pulse, all CPU', choice('Rivals', ['Easy', 'Normal', 'Hard'], level, 'Computer rivals'))
      : mode === 'multi' ? field('Players', 'One iPhone, 2–4 drivers', choice('Players', land ? ['2', '3', '4'] : ['2 players', '3 players', '4 players'], players - 2, 'Number of players'))
        : field('Ghost', 'Race your fastest lap', toggle('', `Best-lap ghost ${ghost ? 'on' : 'off'}`, ghost));
    const distance = field('Laps', tour ? 'In every race' : 'You draw one line for all laps', `<div class="row lean choice laps" role="group" aria-label="Laps">${[1, 2, 3, 4, 5, 6].map(i => `<button class="plate dsp num ${i === laps ? 'on' : ''}" aria-pressed="${i === laps}" aria-label="${i} lap${i > 1 ? 's' : ''}">${i}</button>`).join('')}</div>`);
    const view = field('Drawing view', '', choice('Drawing view', ['Auto', 'By sector', 'Whole circuit'], 0));
    const drivers = field(players > 1 ? 'Drivers' : 'Driver', players > 1 ? 'Name and paint' : '', `<div class="crew n${players}">${crew.slice(0, players).map(([name, paint], i) => `<button class="driver ok-cut" style="--paint:${PAINT[paint][0]}" data-go="setup-driver${players > 1 ? 's' : stage === 'first' ? '-first' : ''}" aria-label="${players > 1 ? `Player ${i + 1}: ` : ''}${name}, ${PAINT_NAMES[paint]}. Change driver">${chip(i + 1, paint)}<span class="cut ok-cut name">${name}</span>${players === 1 ? `<span class="cap paint-name">${PAINT_NAMES[paint]}</span>` : ''}${carPicture(paint)}</button>`).join('')}</div>`, 'crew-field');
    const start = main(tour ? 'Start tournament' : 'Start', '', tour ? `stages-tour${players > 1 ? '-four' : ''}` : mode === 'trial' ? 'stages-trial' : players > 1 ? `stages-${players > 2 ? 'four' : 'two'}` : 'stages-solo');
    return `${land ? art : ''}<div class="safe setup">${hero}<div class="rows">${land ? tools : ''}${who}${distance}${view}${drivers}${start}</div></div>`;
  };
}

/* Panels: full screen, same header, Back returns with the choice kept. */
const panelHead = (title, back, extra = '') => `<header class="head panel-head"><div class="band"><button class="round" data-go="${back}" aria-label="Back to race setup">${icons.back}</button><h1 class="dsp page-title">${title}</h1></div>${extra}${homeButton()}</header>`;
const circuitPanel = ({ on = 'coastal-launch', random = true, title = 'Circuit', back = 'setup-solo' } = {}) => () => `<div class="safe">${panelHead(title, back, random ? `<button class="plate random" data-go="setup-solo" aria-label="Random circuit">${plusMinus.dice}<span>Random</span></button>` : '')}
  <div class="scroll cards" role="group" aria-label="Circuit">${Object.keys(CIRCUITS).map(id => `<button class="venue-card ${id === on ? 'on' : ''}" data-go="${back}" aria-pressed="${id === on}" aria-label="${spoken(id)}"><span class="view" style="background-image:url('${venuePicture(id)}')">${outline(id)}</span><span class="words"><span class="dsp">${CIRCUITS[id].name}</span><span class="cap">${facts(id)}</span></span></button>`).join('')}</div></div>`;

const KEYBOARD = { promax: [346, 209], notch: [336, 219], se: [260, 200] }; // points, upright and sideways, with the bar above the keys
const LOCKED = { copper: 15, titanium: 24 }; // medals needed, docs/PROGRESSION.md
const lock = I('<rect x="5" y="11" width="14" height="9" rx="1.5"/><path d="M8 11V8a4 4 0 0 1 8 0v3"/>');
/** The garage (taken over from the combined design, Q251): the car across the full width on its start line, behind the red header. Below it, or
 *  beside it when sideways: the drivers, the name, the paint, the badge, and one row with the Collection and Done. While a name is typed only the drivers and the name stay, above the keyboard. */
function garage({ who = 0, players = 1, first = false, open = false, typing = false, empty = false, crew = CREW } = {}) {
  return ({ land, h, short, inset }) => {
    const [name, paint] = crew[who], back = first ? 'setup-first' : players > 1 ? 'setup-four' : 'setup-solo', keys = typing ? KEYBOARD[h > 900 || (land && h > 420) ? 'promax' : short ? 'se' : 'notch'][land ? 1 : 0] : 0;
    const head = `<header class="head panel-head"><div class="band"><button class="round" data-go="${back}" aria-label="Back to race setup">${icons.back}</button>${players > 1 ? `<h1 class="setup-title"><span class="cap">Player ${who + 1} · ${SEATS[who].toLowerCase()}</span><span class="dsp">Garage</span></h1>` : '<h1 class="dsp page-title">Garage</h1>'}</div>${homeButton()}</header>`;
    const studio = `<div class="podium" style="--paint:${PAINT[paint][0]}" aria-hidden="true"><span class="dsp num">${who + 1}</span><i class="floor"></i><div class="cars">${carPicture(paint)}</div></div>`;
    const tabs = players < 2 ? '' : `<div class="row lean tabs" role="tablist" aria-label="Drivers">${crew.slice(0, players).map(([nm, p], i) => `<button class="plate ${i === who ? 'on' : ''}" role="tab" aria-selected="${i === who}" aria-label="Player ${i + 1}, ${nm}">${chip(i + 1, p)}${land && short ? '' : `<span class="cut ok-cut">${nm}</span>`}</button>`).join('')}</div>`;
    const field = `<label class="entry ${typing ? 'typing' : ''}"><input value="${empty ? '' : name}" placeholder="Player ${who + 1}" maxlength="18" aria-label="Name of player ${who + 1}" readonly>${typing ? `<span class="cap num">${empty ? 0 : name.length} / 18</span>` : icons.draw}</label>`;
    const colours = `<section class="field"><h2 class="sec">Paint<small role="status">${PAINT_NAMES[paint]}</small></h2><div class="paints" role="group" aria-label="Paint" style="--n:${first ? 6 : 5}">${Object.keys(PAINT_NAMES).slice(0, first ? 6 : 10).map(p => { const need = !open && LOCKED[p]; return `<button class="swatch ${p === paint ? 'on' : ''}${need ? ' locked' : ''}" style="--paint:${PAINT[p][0]};--on:${PAINT[p][1]}" data-paint="${p}"${need ? ` data-need="${need}"` : ''} aria-pressed="${p === paint}" aria-label="${PAINT_NAMES[p]}${need ? `, locked, needs ${need} medals` : ''}">${need ? lock : p === paint ? plusMinus.check : ''}</button>`; }).join('')}</div></section>`;
    const badge = open ? `<section class="field"><h2 class="sec">Badge</h2><div class="badges choice" role="group" aria-label="Badge">${[land ? 'No badge' : 'None', 'Explorer', 'Precision', 'Pacific Cup'].map((b, i) => `<button class="plate ${i === 1 ? 'on' : ''}" aria-pressed="${i === 1}"${i ? '' : ' aria-label="No badge"'}>${b}</button>`).join('')}</div></section>` : '';
    const foot = `<div class="row lean pair">${first ? '' : `<button class="plate" data-go="setup-collection" aria-label="Collection, ${open ? 25 : 12} of 30 medals"><span class="words"><span class="dsp">Collection</span><span class="cap">${open ? 25 : 12} of 30</span></span></button>`}${main('Done', '', back)}</div>`;
    return `<div class="safe garage"${typing ? ` style="bottom:${keys}px"` : ''}>${head}${studio}<div class="bench"><div class="scroll stack-fields${land && open ? ` bare${players > 1 ? ' tight' : ''}` : ''}">${tabs}${field}${typing ? '' : colours + badge}</div>${typing ? '' : foot}</div></div>${typing ? `<div class="keyboard" style="height:${keys}px" aria-hidden="true"><span class="cap">The iPhone’s own keyboard</span><span class="cap key">Done</span></div>` : ''}`;
  };
}

/** The Collection behind the garage and behind its plate on Home: all rewards, the locked ones too, then three medals and the best lap for each circuit. Example values. */
const REWARDS = [[3, 'Pearl White', 'pearl'], [5, 'Explorer badge'], [8, 'Obsidian', 'obsidian'], [15, 'Copper Alloy', 'copper'], [15, 'Precision badge'], [24, 'Champagne Titanium', 'titanium'], [30, 'Master badge']]; // docs/PROGRESSION.md
const prize = ([need, name, paint]) => `<div class="prize ${need <= 12 ? 'won-it' : ''}" role="listitem" aria-label="${name}, ${need <= 12 ? 'yours' : `locked, needs ${need} medals`}"><i class="swatch ${need <= 12 ? '' : 'locked'}" style="--paint:${paint ? PAINT[paint][0] : 'var(--gold)'};--on:${paint ? PAINT[paint][1] : 'var(--ink)'}">${need <= 12 ? plusMinus.check : lock}</i><span class="words"><b>${name}</b><span class="cap">${need <= 12 ? 'Yours' : `${need} medals`}</span></span></div>`;
const RECORDS = { 'coastal-launch': ['24.46', 3], 'orbital-launchyard': ['31.08', 2], 'golden-gate': ['35.71', 2], 'santa-monica': ['44.90', 2], 'canyon-south-rim': ['58.33', 1], 'la-nights': ['52.17', 1], 'snowy-tahoe': ['–', 1], 'capitan-yosemite': ['–', 0], 'san-diego-fleet': ['–', 0], lax: ['–', 0] };
const collection = () => `<div class="safe"><header class="head panel-head"><div class="band"><button class="round" data-go="setup-driver" data-back aria-label="Back">${icons.back}</button><h1 class="setup-title"><span class="cap">12 of 30 medals</span><span class="dsp">Collection</span></h1></div>${homeButton()}</header>
  <div class="scroll records"><section class="reward"><b>3 more for Copper Alloy</b><span class="cap">Finish a race, drive a clean lap, beat Normal or Hard</span><i class="bar" aria-hidden="true"><i style="width:80%"></i></i><div class="prizes" role="list" aria-label="Rewards">${REWARDS.map(prize).join('')}</div></section>${Object.entries(RECORDS).map(([id, [time, n]]) => `<div class="record" role="listitem" aria-label="${CIRCUITS[id].name}: ${n} of 3 medals, best lap ${time === '–' ? 'none yet' : time}"><i class="thumb" style="background-image:url('${venuePicture(id)}')"></i><span class="words"><b class="cut ok-cut">${CIRCUITS[id].name}</b><span class="medals">${['Finish', 'Clean', 'Rival'].map((m, i) => `<span class="${i < n ? 'got' : ''}">${m}</span>`).join('')}</span></span><time class="dsp num">${time}</time></div>`).join('')}</div></div>`;

function tourPanel({ on = 'Full Tour', custom = ['santa-monica', 'capitan-yosemite', 'snowy-tahoe', 'golden-gate', 'la-nights'] } = {}) {
  return ({ land, short }) => {
    const list = on === 'Full Tour' ? Object.keys(CIRCUITS) : on === 'Custom Tour' ? custom : CUPS[on], edit = on === 'Custom Tour';
    const kind = name => `<button class="plate ${name === on ? 'on' : ''}" aria-pressed="${name === on}">${name}</button>`;
    const kinds = land ? `<div class="kinds choice" role="group" aria-label="Kind of tournament">${['Full Tour', 'Custom Tour', ...Object.keys(CUPS)].map(kind).join('')}</div>` : `<div class="kinds" role="group" aria-label="Kind of tournament"><div class="row lean choice">${['Full Tour', 'Custom Tour'].map(kind).join('')}</div><div class="row lean choice">${Object.keys(CUPS).map(kind).join('')}</div></div>`;
    const points = `<p class="points"><b class="num">1st 10 · 2nd 6 · 3rd 4 · 4th 0 points.</b> Shared places share points; fresh lines every round.</p>`;
    const count = edit ? `<div class="count"><span>Number of races</span><button class="round" aria-label="One race fewer">${plusMinus.less}</button><b class="dsp num" aria-live="polite">${list.length}</b><button class="round" aria-label="One race more">${plusMinus.more}</button></div>` : '';
    const round = (id, i) => { const body = `<b class="dsp num">${i + 1}</b><i class="thumb" style="background-image:url('${venuePicture(id)}')"></i><span class="words"><span class="name cut">${CIRCUITS[id].name}</span>${edit && land ? '' : `<span class="cap">${facts(id)}</span>`}</span>`;
      return edit ? `<li class="round-row edit"><button class="pick" data-go="setup-circuit-round" aria-label="Round ${i + 1}: ${CIRCUITS[id].name}. Change circuit">${body}${icons.go}</button><button class="round" aria-label="Move round ${i + 1} up"${i ? '' : ' disabled'}>${plusMinus.higher}</button><button class="round" aria-label="Move round ${i + 1} down"${i < list.length - 1 ? '' : ' disabled'}>${plusMinus.lower}</button></li>` : `<li class="round-row">${body}</li>`; };
    const rows = `<ol class="scroll rounds ${!edit && list.length > 5 ? 'many' : ''}">${list.map(round).join('')}</ol>`, done = main('Done', '', 'setup-solo-tour');
    return `<div class="safe tour-panel">${panelHead('Races', 'setup-solo-tour')}${land ? `<div class="two-sides"><div class="scroll left">${kinds}${points}</div><div class="side">${count}${rows}${done}</div></div>` : `${kinds}${points}${count}${rows}${done}`}</div>`;
  };
}

const LONG = [['Alber', 'crimson'], ['Maximiliano Ortega', 'cobalt'], ['Leo', 'solar'], ['Leo', 'solar']];
[['setup-solo', 'Solo Race', 'Everything on one screen. Tap the circuit or the driver to change them.', setup()],
  ['setup-solo-tour', 'Solo tournament', 'The races take the place of the circuit; nothing else moves.', setup({ tour: 'Full Tour' })],
  ['setup-multi', 'Two players', 'Each driver is a car on the start line.', setup({ mode: 'multi', players: 2, circuit: 'snowy-tahoe' })],
  ['setup-four', 'Four players', 'With a long name and two equal drivers: the number always tells them apart.', setup({ mode: 'multi', players: 4, circuit: 'golden-gate', crew: LONG })],
  ['setup-four-tour', 'Four-player cup', 'Pacific Cup: three races.', setup({ mode: 'multi', players: 4, tour: 'Pacific Cup' })],
  ['setup-trial', 'Time Trial', 'No race format: Time Trial is always one car against the clock.', setup({ mode: 'trial', circuit: 'capitan-yosemite', laps: 3 })],
  ['setup-first', 'First version: Solo on Newport Island', 'What the first Unity build shows. The circuit cannot be changed yet.', setup({ stage: 'first' })],
  ['setup-circuit', 'Choose a circuit', 'All ten at once. One tap chooses and returns.', circuitPanel()],
  ['setup-circuit-trial', 'Choose a circuit, Time Trial', 'Without Random, as today.', circuitPanel({ on: 'capitan-yosemite', random: false, back: 'setup-trial' })],
  ['setup-circuit-round', 'Choose a circuit for one race', 'From a custom tour.', circuitPanel({ on: 'snowy-tahoe', random: false, title: 'Round 3', back: 'setup-tour-custom' })],
  ['setup-tour', 'Races: Full Tour', 'Choose the kind; the list shows what you get.', tourPanel()],
  ['setup-tour-custom', 'Races: Custom Tour', 'Tap a race to change its circuit; arrows change the order.', tourPanel({ on: 'Custom Tour' })],
  ['setup-tour-cup', 'Races: Pacific Cup', 'Three races.', tourPanel({ on: 'Pacific Cup' })],
  ['setup-driver', 'Garage', 'Solo Race and Time Trial. Taken from the combined design. A tap on a locked paint says how many medals it needs.', garage()],
  ['setup-drivers', 'Garage, four drivers', 'Tabs for the players; the header says in which corner each one sits.', garage({ players: 4, who: 1, crew: LONG })],
  ['setup-driver-first', 'Garage, first version', 'Before the Collection exists: six paints and Done.', garage({ first: true })],
  ['setup-driver-all', 'Garage with rewards', 'All ten paints unlocked, and the badges you own.', garage({ open: true, crew: [['Alber', 'copper']] })],
  ['setup-drivers-all', 'Garage, four drivers with rewards', 'The fullest garage: tabs, all paints and badges. Each driver chooses a badge.', garage({ players: 4, who: 1, open: true, crew: LONG })],
  ['setup-driver-name', 'Typing a name', 'The drivers and the name move up, so the keyboard never covers them.', garage({ players: 2, who: 1, typing: true })],
  ['setup-driver-empty', 'Empty name', 'An empty name becomes “Player 1”.', garage({ typing: true, empty: true })],
  ['setup-collection', 'Collection', 'Opens from the garage and from Home; Back returns there. Medals and best laps are examples.', collection],
].forEach(([id, title, note, draw]) => add('Setup', id, title, note, draw));
