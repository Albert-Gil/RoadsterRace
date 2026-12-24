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

function setup({ mode = 'solo', players = 1, tour = '', stage = 'all', circuit = 'coastal-launch', laps = 2, level = 1, ghost = true, crew = CREW } = {}) {
  return ({ land, short }) => {
    let n = 0;
    const field = (name, note, control, cls = '') => `<section class="field ${cls}"><h2 class="sec"><b class="dsp num">${String(++n).padStart(2, '0')}</b>${name}${note ? `<small>${note}</small>` : ''}</h2>${control}</section>`;
    const title = `<div class="band"><h1 class="setup-title"><span class="cap">Race setup</span><span class="dsp">${{ solo: 'Solo race', multi: 'Multiplayer', trial: 'Time trial' }[mode]}</span></h1></div>`;
    const tools = `<div class="setup-tools">${gearButton()}${homeButton()}</div>`;
    const format = mode === 'trial' || stage === 'first' ? '' : field('Race format', '', choice('Race format', ['Single race', 'Tournament'], tour ? 1 : 0));
    const rounds = tour === 'Full Tour' ? Object.keys(CIRCUITS) : CUPS[tour] ?? ['santa-monica', 'capitan-yosemite', 'snowy-tahoe', 'golden-gate', 'la-nights'], shown = tour ? rounds[0] : circuit;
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
    const drivers = field(players > 1 ? 'Drivers' : 'Driver', players > 1 ? 'Name and paint' : '', `<div class="crew n${players}">${crew.slice(0, players).map(([name, paint], i) => `<button class="driver ok-cut" style="--paint:${PAINT[paint][0]}" data-go="setup-driver${players > 1 ? 's' : ''}" aria-label="${players > 1 ? `Player ${i + 1}: ` : ''}${name}, ${PAINT_NAMES[paint]}. Change driver">${chip(i + 1, paint)}<span class="cut ok-cut name">${name}</span>${players === 1 ? `<span class="cap paint-name">${PAINT_NAMES[paint]}</span>` : ''}${carPicture(paint)}</button>`).join('')}</div>`, 'crew-field');
    const start = main(tour ? 'Start tournament' : players > 1 ? 'Plan your lines' : 'Draw racing line', '', 'race-draw');
    return `${land ? art : ''}<div class="safe setup">${hero}<div class="rows">${land ? tools : ''}${who}${distance}${view}${drivers}${start}</div></div>`;
  };
}

/* Panels: full screen, same header, Back returns with the choice kept. */
const panelHead = (title, back, extra = '') => `<header class="head panel-head"><div class="band"><button class="round" data-go="${back}" aria-label="Back to race setup">${icons.back}</button><h1 class="dsp page-title">${title}</h1></div>${extra}${homeButton()}</header>`;
const circuitPanel = ({ on = 'coastal-launch', random = true, title = 'Circuit', back = 'setup-solo' } = {}) => () => `<div class="safe">${panelHead(title, back, random ? `<button class="plate random" data-go="setup-solo" aria-label="Random circuit">${plusMinus.dice}<span>Random</span></button>` : '')}
  <div class="scroll cards" role="group" aria-label="Circuit">${Object.keys(CIRCUITS).map(id => `<button class="venue-card ${id === on ? 'on' : ''}" data-go="${back}" aria-pressed="${id === on}" aria-label="${spoken(id)}"><span class="view" style="background-image:url('${venuePicture(id)}')">${outline(id)}</span><span class="words"><span class="dsp">${CIRCUITS[id].name}</span><span class="cap">${facts(id)}</span></span></button>`).join('')}</div></div>`;

const KEYBOARD = { promax: [346, 209], notch: [336, 219], se: [260, 200] }; // points, upright and sideways, with the bar above the keys
function driverPanel({ who = 0, players = 1, all = false, badges = false, typing = false, empty = false, crew = CREW } = {}) {
  return ({ land, h, short }) => {
    const [name, paint] = crew[who], paints = Object.keys(PAINT_NAMES).slice(0, all ? 10 : 6);
    const tabs = players < 2 ? '' : `<div class="row lean tabs" role="tablist" aria-label="Drivers">${crew.slice(0, players).map(([nm, p], i) => `<button class="plate ${i === who ? 'on' : ''}" role="tab" aria-selected="${i === who}" aria-label="Player ${i + 1}, ${nm}">${chip(i + 1, p)}${land && short ? '' : `<span class="cut ok-cut">${nm}</span>`}</button>`).join('')}</div>`;
    const field = `<section class="field"><h2 class="sec">Name<small class="num">${empty ? 0 : name.length} / 18</small></h2><label class="entry ${typing ? 'typing' : ''}"><input value="${empty ? '' : name}" placeholder="Player ${who + 1}" maxlength="18" aria-label="Name of player ${who + 1}" readonly>${typing ? '' : icons.draw}</label></section>`;
    const garage = `<div class="garage" style="--paint:${PAINT[paint][0]}"><span class="dsp num big-number" aria-hidden="true">${who + 1}</span>${carPicture(paint)}${players > 1 ? `<span class="seat cap"><i class="seat-map s${who}" aria-hidden="true"></i>${SEATS[who]}</span>` : ''}</div>`;
    const colours = `<section class="field"><h2 class="sec">Paint<small>${PAINT_NAMES[paint]}</small></h2><div class="paints" role="group" aria-label="Paint" style="--n:${paints.length > 6 ? 5 : 6}">${paints.map(p => `<button class="swatch ${p === paint ? 'on' : ''}" style="--paint:${PAINT[p][0]};--on:${PAINT[p][1]}" aria-pressed="${p === paint}" aria-label="${PAINT_NAMES[p]}">${p === paint ? plusMinus.check : ''}</button>`).join('')}</div></section>`;
    const badge = badges ? `<section class="field"><h2 class="sec">Badge</h2><div class="badges choice" role="group" aria-label="Badge">${['No badge', 'Explorer', 'Precision', 'Pacific Cup'].map((b, i) => `<button class="plate ${i === 1 ? 'on' : ''}" aria-pressed="${i === 1}">${b}</button>`).join('')}</div></section>` : '';
    const keys = typing ? `<div class="keyboard" style="height:${KEYBOARD[h > 900 || (land && h > 420) ? 'promax' : short ? 'se' : 'notch'][land ? 1 : 0]}px" aria-hidden="true"><span class="cap">The iPhone’s own keyboard</span><span class="cap key">Done</span></div>` : '';
    const back = players > 1 ? 'setup-four' : 'setup-solo', done = main('Done', '', back);
    const head = panelHead(players > 1 ? 'Drivers' : 'Driver', back, land ? tabs : '');
    return `<div class="safe driver-panel">${head}${land ? `<div class="two-sides">${garage}<div class="side"><div class="scroll stack-fields">${field}${colours}${badge}</div>${done}</div></div>` : `${tabs}${field}${garage}${colours}${badge}${done}`}</div>${keys}`;
  };
}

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
  ['setup-driver', 'Driver', 'Solo Race and Time Trial.', driverPanel()],
  ['setup-drivers', 'Drivers', 'Tabs for the players, with the corner where each one sits.', driverPanel({ players: 4, who: 1, crew: LONG })],
  ['setup-driver-all', 'Driver with rewards', 'All ten paints and some badges. Locked ones are not shown, as today.', driverPanel({ all: true, badges: true, crew: [['Alber', 'copper']] })],
  ['setup-driver-name', 'Typing a name', 'The name is at the top, so the keyboard never covers it.', driverPanel({ players: 2, who: 1, typing: true })],
  ['setup-driver-empty', 'Empty name', 'An empty name becomes “Player 1”.', driverPanel({ typing: true, empty: true })],
].forEach(([id, title, note, draw]) => add('Setup', id, title, note, draw));
