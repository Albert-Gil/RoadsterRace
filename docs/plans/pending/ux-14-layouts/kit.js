// Mockup kit for UX-14: devices, icons and small helpers. Plain scripts, no build step; pictures come from public/assets.
const DEVICES = { // points, from Tests/EditMode/CourseCameraTests.cs: size, then insets: portrait top and bottom, landscape sides and bottom
  promax: { name: 'iPhone 16 Pro Max', w: 440, h: 956, top: 62, bottom: 34, side: 62, low: 21 },
  notch: { name: 'iPhone 14', w: 390, h: 844, top: 47, bottom: 34, side: 47, low: 21 },
  se: { name: 'iPhone SE', w: 375, h: 667, top: 0, bottom: 0, side: 0, low: 0 },
};
const I = (body, cls = '') => `<svg class="icon ${cls}" viewBox="0 0 24 24" aria-hidden="true">${body}</svg>`;
const icons = {
  home: I('<path d="m3 11 9-8 9 8M5 9v12h5v-7h4v7h5V9"/>'),
  gear: I('<circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 1 1-4 0v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06A1.65 1.65 0 0 0 4.68 15a1.65 1.65 0 0 0-1.51-1H3a2 2 0 1 1 0-4h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 1 1 2.83-2.83l.06.06A1.65 1.65 0 0 0 9 4.68a1.65 1.65 0 0 0 1-1.51V3a2 2 0 1 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 1 1 2.83 2.83l-.06.06A1.65 1.65 0 0 0 19.4 9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 1 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z"/>'),
  go: I('<path d="m9 5 7 7-7 7"/>'), back: I('<path d="m15 5-7 7 7 7"/>'), close: I('<path d="M6 6l12 12M18 6 6 18"/>'),
  restart: I('<path d="M4 10a8 8 0 1 1 1.4 7M4 4v6h6"/>'), draw: I('<path d="M4 20h4L19 9l-4-4L4 16z"/>'),
  undo: I('<path d="M9 14 4 9l5-5"/><path d="M4 9h10.5a5.5 5.5 0 0 1 0 11H11"/>'), play: I('<path d="M7 5v14l11-7z"/>'),
  medal: I('<circle cx="12" cy="15" r="5.5"/><path d="m8.5 10.500L5 3h5l2 4 2-4h5l-3.500 7.500"/>'), flag: I('<path d="M5 21V4c5-3 9 3 14 0v10c-5 3-9-3-14 0"/>'),
  warn: I('<path d="M12 4 2.500 20h19zM12 10v5m0 2.500v.1"/>'), sound: I('<path d="M4 9h4l5-4v14l-5-4H4z"/><path d="M16 8c2 2 2 6 0 8m3-11c4 4 4 10 0 14"/>'),
  helmet: I('<path d="M3.500 14a8.500 8.500 0 0 1 17 0v4.500H11L3.500 16z"/><path d="M20.500 12.500H13a2 2 0 0 0 0 4h7.500"/>'), people: I('<circle cx="9" cy="8" r="3.500"/><path d="M2.500 20c0-4 2.500-6 6.500-6s6.500 2 6.500 6"/><circle cx="17" cy="9" r="2.500"/><path d="M17 14c3 0 4.500 1.800 4.500 5"/>'), watch: I('<circle cx="12" cy="14" r="7.500"/><path d="M12 14v-4M9.500 3h5M12 3v3.500M18 7l1.500 1.500"/>'), setup: I('<path d="M4 6h16M4 12h16M4 18h16M8 3v6m8 0v6m-6 0v6"/>'), up: I('<path d="M12 16V3m-5 5 5-5 5 5M6 20h12"/>'), pause: I('<path d="M8 5v14M16 5v14"/>'), bulb: I('<path d="M9 18h6m-5 3h4M12 3a6 6 0 0 0-3.500 10.900c.6.4 1 1.100 1 1.900V16h5v-.2c0-.8.4-1.500 1-1.900A6 6 0 0 0 12 3Z"/>'),
};
const asset = path => window.ASSETS + path;
const LOGO = 'app-icon/logo.svg';
/** Home button: exactly once per screen. */
const homeButton = () => `<button class="round" data-go="home" aria-label="Home">${icons.home}</button>`;
const gearButton = () => `<button class="round" data-go="app-settings" aria-label="Settings">${icons.gear}</button>`;
const main = (label, note, go, cls = 'go', aria = label) => `<button class="plate main dsp ${cls}" aria-label="${aria}"${go ? ` data-go="${go}"` : ''}>${label}${note ? `<span class="cap">${note}</span>` : ''}${icons.go}</button>`;
const picture = name => (window.PICTURES || 'pictures/') + name + '.webp';
const SCREENS = {}; // id -> { group, title, note, draw(context) }
/** Draws one screen at one size. Layout depends only on the device, the orientation and the text size, never on the browser window. */
function drawPhone(id, { device = 'promax', land = false, ts = 1, hardware = true, size } = {}) {
  const d = size ?? DEVICES[device], w = land && !size ? d.h : d.w, h = land && !size ? d.w : d.h;
  const inset = land ? { t: 12, b: Math.max(8, d.low), s: Math.max(16, d.side) } : { t: Math.max(12, d.top), b: Math.max(16, d.bottom), s: 16 };
  const short = land ? h < 400 : h < 700;
  const html = SCREENS[id].draw({ land, w, h, short, big: ts > 1.2, inset });
  const hw = !hardware || !d.top ? '' : `<div class="hw" aria-hidden="true">${d.top > 50 ? `<i style="${land ? 'left:14px;top:50%;translate:0 -50%;width:37px;height:125px' : 'top:14px;left:50%;translate:-50% 0;width:125px;height:37px'}"></i>` : `<i style="${land ? 'left:-14px;top:50%;translate:0 -50%;width:45px;height:160px' : 'top:-14px;left:50%;translate:-50% 0;width:160px;height:45px'};border-radius:20px"></i>`}<b style="bottom:8px;left:50%;translate:-50% 0;height:5px;width:${land ? 230 : 140}px"></b></div>`;
  return `<div class="phone ${land ? 'land' : 'port'}${short ? ' short' : ''}${ts > 1.2 ? ' big' : ''}" data-screen="${id}" style="--w:${w}px;--h:${h}px;--st:${inset.t}px;--sb:${inset.b}px;--sl:${inset.s}px;--sr:${inset.s}px;--ts:${ts};--td:${Math.min(ts, 1.35)}">${html}${hw}</div>`;
}
