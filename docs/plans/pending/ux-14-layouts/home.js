// UX-14.1 Home, approved 2026-12-24: four equal picture tiles, the game's name large, no slogan.
const ART = { // which part of the picture stays when the screen crops it: [upright, sideways], always from the tall picture
  'thruster-hop': ['50% 62%', '50% 70%'], 'drivers-grid': ['50% 47%', '50% 55%'], 'door-to-door': ['50% 45%', '50% 55%'], 'water-jump': ['50% 42%', '50% 45%'], 'canyon-jump': ['50% 42%', '50% 48%'],
};
// Four pictures per background, loaded with it: the same place and light as the painting behind them. The scenery comes from the painting, the cars from the game's own model (studio/).
const MODES = [['Solo Race', 'vs 3 CPU', 'helmet', 'solo', 'setup-solo'], ['Multiplayer', '2–4 players', 'people', 'multi', 'setup-multi'], ['Time Trial', 'Best lap', 'watch', 'trial', 'setup-trial'], ['Tutorial', '1 guided lap', 'draw', 'tutorial', '']];
const face = (look, art, pic, icon) => look === 'icons' ? `<span class="view glyph">${icons[icon]}</span>` : `<span class="view" style="background-image:url('${picture(`tile-${pic}-${art}`)}');background-position:50% ${pic === 'tutorial' ? 82 : 48}%"></span>`;
const tile = (art, look) => ([name, note, icon, pic, go]) => `<button class="tile" data-go="${go}" aria-label="${name}, ${note}">${face(look, art, pic, icon)}${look === 'icons' ? '' : `<span class="mark">${icons[icon]}</span>`}<span class="words"><span class="dsp">${name}</span><span class="cap">${note}</span></span></button>`;
function home({ look = 'photo', art = 'drivers-grid', stage = 'all', saved = false, stale = false, ask = false } = {}) {
  return ({ land }) => {
    const full = stage === 'solo' && !land;
    const modes = stage === 'solo' ? MODES.slice(0, 1) : MODES;
    const card = saved ? `<section class="card" role="group" aria-label="Saved tournament"><div class="top"><span class="dsp">Saved tournament</span><span class="cap num">3 of 10 races</span></div>
      <div class="pips" aria-hidden="true">${Array.from({ length: 10 }, (_, i) => `<i class="${i < 3 ? 'done' : i === 3 ? 'next' : ''}"></i>`).join('')}</div><p class="cap cut">Alber leads on 26 points</p>
      <div class="actions">${main('Resume', '', 'results-round', 'go', 'Resume tournament')}<button class="link" data-go="home-discard" aria-label="Discard tournament">Discard</button></div></section>` : '';
    const notice = stale ? `<p class="notice" role="status">${icons.warn}<span>The game version has changed. Your previous tournament cannot resume; start a new tour.</span></p>` : '';
    const extras = stage === 'all' ? `<div class="row lean extras">${[['Collection', '12 of 30 medals', 'medal', '12 of 30'], ['Challenges', '1 of 3 complete', 'flag', '1 of 3']].map(([n, note, icon, tiny]) => `<button class="plate"${n === 'Collection' ? ' data-go="setup-collection"' : ''} aria-label="${n}, ${note}">${icons[icon]}<span class="words"><span class="dsp">${n}</span><span class="cap num"><span class="long">${note}</span><span class="tiny">${tiny}</span></span></span></button>`).join('')}</div>` : '';
    const list = `<nav class="tiles n${modes.length}${saved ? ' calm' : ''}" aria-label="Game modes">${modes.map(tile(art, look)).join('')}</nav>`;
    return `<div class="art home-art${full ? ' full' : ''}${saved ? ' saved' : ''}" style="background-image:url('${asset(`hero/${art}-tall.webp`)}');background-position:${stage === 'solo' && !land ? '50% 50%' : ART[art][land ? 1 : 0]}"></div><div class="shade home-shade${full ? ' full' : ''}"></div><div class="shade top"></div>
    <div class="safe home-grid"><header class="head"><div class="brand"><img src="${LOGO}" alt=""><h1 class="dsp">Roadster Race</h1></div>${gearButton()}</header><div class="air"></div>${card}${notice}${list}${extras}</div>
    ${ask ? `<div class="dim"></div><section class="ask" role="alertdialog" aria-label="Discard saved tournament"><h2 class="dsp">Start fresh?</h2><p>This removes the saved championship and its points.</p>${main('Keep it', '', 'home-saved')}<button class="plate dsp" data-go="home">Discard tournament</button></section>` : ''}`;
  };
}
const addHome = (id, title, note, options) => { SCREENS[id] = { group: 'Home', title, note, draw: home(options) }; };
[['home', 'Marina', 'drivers-grid'], ['home-dark', 'City at night', 'door-to-door'], ['home-bright', 'Beach pier', 'water-jump'], ['home-canyon', 'Canyon', 'canyon-jump'], ['home-bay', 'Bay road', 'thruster-hop']]
  .forEach(([id, title, art]) => addHome(id, title, 'The background changes on every visit, and the four pictures change with it.', { art }));
addHome('home-first', 'First version: Solo only', 'What the first Unity build shows. Modes that are not built are hidden.', { stage: 'solo', art: 'canyon-jump' });
addHome('home-second', 'Second version: four modes', 'Before Collection and Challenges exist.', { stage: 'modes', art: 'thruster-hop' });
addHome('home-saved', 'Saved tournament', 'Resume is the only red button; the mode icons turn grey.', { saved: true, art: 'canyon-jump' });
addHome('home-stale', 'Tournament from an old version', 'The notice takes the place of the card.', { stale: true, art: 'water-jump' });
addHome('home-discard', 'Discard question', 'The safe answer is the red one.', { saved: true, ask: true, art: 'canyon-jump' });
addHome('home-icons', 'Alternative: big icons', 'Not chosen now; the owner keeps it for later. One large icon instead of a picture.', { look: 'icons' });
