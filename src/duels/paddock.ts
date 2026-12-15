import { homeButtonContent } from '../ui/panels/common';
import { assetUrl } from '../presentation/urls';
import { finishFor } from '../presentation/race-settings';
import { pressTracker } from '../input/press-guard';
import { SEAT_STATUS_TEXT, MAX_SEATS, settingsLine, type DuelScreen, type SeatCard } from './screen';
import { COACH_CARDS, type CoachId } from './coach';
import { enterTransition } from '../ui/transition';
import { duelVenues } from './protocol';
import { normalizeDriverName } from '../core/driver-name';
import { CONTACT_RULES } from '../core/vehicle-contact';
import type { RadioView, RoadsterRadio } from './radio';
const duelVenueName = (id: string) => (duelVenues as Record<string, string>)[id] ?? id;
import { chevron, circuitPickerMarkup, driverCardMarkup, fromMarkup, lapButtonsMarkup, lapsText, pickRandomCircuit, pressOne, setupLabel, wireDriverCard } from '../presentation/setup-parts';

/**
 * The Private Races paddock: one full-screen, circuit-led overlay, mounted once (plan step 4.2).
 * It renders a DuelScreen (src/duels/screen.ts) in place: player cards are kept by seat id and only their
 * changed text is touched, an open circuit picker and the focused control survive updates, and a press
 * that began on the previous screen cannot act on a new one (the press guard advances only when the
 * interactive screen changes). The network client never builds DOM; it calls these methods.
 */
export interface PaddockActions {
  start(): void;
  restart(): void;
  settings(circuit: string, laps: number, capacity?: number): void;
  /** B22: sets (a schedule) or clears (null) the Grand Prix format. */
  grandPrix(schedule: string[] | null): void;
  /** B22: the host starts the next Grand Prix race. */
  next(): void;
  /** Host on Results: everyone back to the room to pick another circuit. */
  lobby(): void;
  remove(id: string): void;
  resume(): void;
  /** Skips the track intro (B19 4.2). */
  skipIntro(): void;
  home(): void;
  profile(name: string, paint: string): void;
  radio: RoadsterRadio;
}
export interface RoomExtras {
  /** Six-character room code (lobby). */
  code?: string;
  /** Invite link (lobby). */
  link?: string;
  /** Circuits this server offers (host settings). */
  venues: readonly { id: string; name: string }[];
  /** Seats each circuit may offer (/health.maxSeats; absent = four). */
  maxSeats?: Readonly<Record<string, number>>;
  /** A guided-first-race card to show on this screen, and what dismissing it does. */
  finishes?: readonly { id: string; name: string; color: string }[];
  coach?: { id: CoachId; dismiss(): void };
}
export interface EntryForm {
  /** The chosen circuit and laps (cards and buttons, as on Race Setup). */
  circuit(): string;
  laps(): number;
  /** Replaces the circuit cards with the circuits the server offers, keeping the choice when it is still offered. */
  setVenues(venues: readonly { id: string; name: string }[]): void;
  code: HTMLInputElement;
  create: HTMLButtonElement;
  join: HTMLButtonElement;
  notice: HTMLElement;
  /** Adds a primary action right below the notice (Rejoin race). */
  addAction(label: string, action: () => void): HTMLButtonElement;
}

function el<K extends keyof HTMLElementTagNameMap>(tag: K, text = '', className = '') {
  const node = document.createElement(tag);
  if (text) node.textContent = text;
  if (className) node.className = className;
  return node;
}
function button(label: string, action: () => void, primary = false) {
  const b = el('button', label, primary ? 'primary-button' : 'secondary-button'); b.type = 'button'; b.onclick = action;
  return b;
}
type MicStatus = 'muted' | 'on' | 'off';
const MIC_LABEL: Record<MicStatus, string> = { muted: 'Muted', on: 'Mic on', off: 'Radio off' };
export function micIcon() {
  const icon = el('span', '', 'mic-icon');
  icon.setAttribute('aria-hidden', 'true');
  icon.innerHTML = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><rect x="9" y="3" width="6" height="12" rx="3"/><path d="M5 11v1a7 7 0 0 0 14 0v-1M12 19v3"/><path class="mic-slash" d="m3 3 18 18"/></svg>';
  return icon;
}
const setText = (node: Element, text: string) => { if (node.textContent !== text) node.textContent = text; };
/** Paddock fades (reveal of the scene, results artwork); 450 ms since B34.5 for calmer phase changes. */
export const FADE_MS = 450;
const PHASE_REQUEST_MS = 5000;
/** A new room's distance unless the player picks another (Race Setup's default too). */
export const DEFAULT_DUEL_LAPS = 2;

export class Paddock {
  readonly dialog = el('dialog', '', 'duel-dialog paddock');
  private art = el('img');
  private panel = el('section', '', 'paddock-panel');
  private head = el('header', '', 'paddock-head');
  private title = el('h2');
  private line = el('p', '', 'paddock-line');
  private progress = el('progress', '', 'paddock-progress');
  private progressLabel = el('span', '', 'paddock-progress-label');
  private code = el('strong', '', 'paddock-code');
  private body = el('div', '', 'paddock-body');
  private joinArea = el('div', '', 'paddock-join');
  private homeButton = button('Home', () => this.handlers.home());
  private driverSection = el('section', '', 'setup-section paddock-driver');
  private driverEdit?: { id: string; flush(): void; cancel(): void };
  private seats = el('ul', '', 'paddock-seats');
  private coach = el('aside', '', 'paddock-coach');
  private coachId = '';
  private settingsBox = el('div', '', 'paddock-settings');
  private circuitSection = el('section', '', 'setup-section');
  private gpSection = el('section', '', 'setup-section gp-format');
  private gpDraft?: string[];
  private gpPending?: string;
  private gpKey = '';
  private lastRecapKey?: string;
  private skippedRecapKey?: string;
  private recapSkip?: HTMLButtonElement;
  private startButton?: HTMLButtonElement;
  private startBlocked = false;
  private venueBox = el('div', '', 'paddock-venues');
  private lapsBox = fromMarkup(lapButtonsMarkup(DEFAULT_DUEL_LAPS, 6, 'Race distance'));
  private chosen = { circuit: '', laps: DEFAULT_DUEL_LAPS, capacity: 4 };
  /** Room size buttons (B12), shown only where the server offers more than four seats. */
  private capacityBox = el('div', '', 'segmented lap-options');
  private capacitySection = el('section', '', 'setup-section');
  private capacityKey = '';
  private maxSeats: Readonly<Record<string, number>> = {};
  /** Room size for a circuit: the current one, capped by that circuit's limit, never below two. */
  private sizeFor(circuit: string) { return Math.max(2, Math.min(this.chosen.capacity, this.maxSeats[circuit] ?? 4)); }
  private seated = 0;
  /** The room (lobby) in the Race Setup frame: seats in the main column, settings at the side, summary in the footer. */
  private roomColumns = el('div', '', 'setup-columns');
  private roomMain = el('div', '', 'setup-main');
  private roomSide = el('div', '', 'setup-side');
  private seatsSection = el('section', '', 'setup-section');
  private radioSection = el('section', '', 'setup-section paddock-radio');
  private radioScreen?: DuelScreen;
  private radioView?: RadioView;
  private radioKey = '';
  private guestBox = el('div', '', 'paddock-settings paddock-guest');
  private guestKey = '';
  private roomSummary = el('div', '', 'setup-summary');
  private settingsNumbers: HTMLElement[] = [];
  private actions = el('div', '', 'paddock-actions');
  readonly status = el('p', '', 'paddock-status');
  /** Time left in the drawing or staging deadline, inside the paddock (the floating counter sits under the modal). */
  private time = el('p', '', 'paddock-time');
  private cards = new Map<string, HTMLLIElement>();
  private screenKey = '';
  private removing = false;
  private removalView?: { screen: DuelScreen; extras: RoomExtras };
  private removalTarget?: string;
  private actionKey = '';
  private venueKey = '';
  private announced = '';

  constructor(private readonly paintColor: (paint: string) => string, private readonly artUrl: (circuit: string) => string | undefined, private readonly handlers: PaddockActions) {
    const art = el('div', '', 'paddock-art'); art.setAttribute('aria-hidden', 'true'); this.art.alt = ''; this.art.decoding = 'async';
    this.art.addEventListener('load', () => art.classList.add('loaded')); this.art.addEventListener('error', () => art.classList.remove('loaded'));
    art.append(this.art);
    this.status.setAttribute('role', 'status');
    this.seats.setAttribute('aria-label', 'Drivers');
    // Host settings: circuit cards and lap buttons, as on Race Setup. A tap sends the change; the room's reply redraws.
    this.venueBox.addEventListener('click', e => {
      const card = (e.target as Element).closest<HTMLElement>('[data-pick]'); if (!card || card.dataset.pick === this.chosen.circuit) return;
      this.chosen.circuit = card.dataset.pick!; pressOne(this.venueBox, 'data-pick', this.chosen.circuit); this.showArt(this.chosen.circuit);
      this.handlers.settings(this.chosen.circuit, this.chosen.laps, this.sizeFor(this.chosen.circuit));
    });
    this.lapsBox.addEventListener('click', e => {
      const b = (e.target as Element).closest<HTMLElement>('[data-laps]'); if (!b || Number(b.dataset.laps) === this.chosen.laps) return;
      this.chosen.laps = Number(b.dataset.laps); pressOne(this.lapsBox, 'data-laps', String(this.chosen.laps));
      this.handlers.settings(this.chosen.circuit, this.chosen.laps, this.chosen.capacity);
    });
    this.capacityBox.setAttribute('role', 'group'); this.capacityBox.setAttribute('aria-label', 'Room size');
    this.capacityBox.addEventListener('click', e => {
      const b = (e.target as Element).closest<HTMLElement>('[data-seats]'); if (!b || Number(b.dataset.seats) === this.chosen.capacity) return;
      this.chosen.capacity = Number(b.dataset.seats); pressOne(this.capacityBox, 'data-seats', b.dataset.seats!);
      this.handlers.settings(this.chosen.circuit, this.chosen.laps, this.chosen.capacity);
    });
    this.capacitySection.append(fromMarkup(setupLabel(3, 'ROOM SIZE', 'Seats in this room')), this.capacityBox);
    const lapsSection = el('section', '', 'setup-section');
    const random = button('Random circuit', () => {
      const choices = [...this.venueBox.querySelectorAll<HTMLButtonElement>('[data-pick]:not(:disabled)')];
      pickRandomCircuit(choices, this.chosen.circuit, card => card.dataset.pick!)?.click();
    });
    this.circuitSection.append(fromMarkup(setupLabel(1, 'CIRCUIT', 'Changing it means new lines')), random, this.venueBox);
    lapsSection.append(fromMarkup(setupLabel(2, 'RACE DISTANCE', 'One drawn line, repeated each lap')), this.lapsBox);
    this.settingsBox.append(this.circuitSection, lapsSection, this.capacitySection);
    this.settingsNumbers = [...this.settingsBox.querySelectorAll<HTMLElement>('.setup-number')];
    this.seatsSection.append(fromMarkup(setupLabel(1, 'DRIVERS', 'Two to four devices')));
    this.roomColumns.append(this.roomMain, this.roomSide);
    this.roomSummary.append(el('strong'), el('span'));
    this.title.id = 'private-duel-title';
    this.title.tabIndex = -1;
    this.dialog.setAttribute('aria-labelledby', this.title.id);
    this.homeButton.className = 'quiet-button home-link paddock-home';
    this.homeButton.setAttribute('aria-label', 'Home');
    this.homeButton.innerHTML = homeButtonContent;
    this.head.append(this.homeButton, el('span', 'Private Race', 'paddock-kicker'), this.title, this.line, this.code, this.progressLabel, this.progress, this.time, this.joinArea);
    this.time.hidden = true; this.time.setAttribute('role', 'timer');
    // The host settings are attached only while shown, so the entry form's own Circuit picker is the only one.
    this.coach.setAttribute('role', 'note'); this.coach.hidden = true;
    this.panel.append(this.head, this.coach, this.body, this.seats, this.actions, this.status);
    this.dialog.append(art, this.panel);
    // Escape never drops the player out of a room; the race menu closes with it.
    this.dialog.addEventListener('cancel', e => { e.preventDefault(); if (this.screenKey === 'menu') this.handlers.resume(); });
    this.reveal.setAttribute('aria-hidden', 'true');
    document.body.append(this.reveal, this.dialog);
  }

  private readonly reveal = el('div', '', 'paddock-reveal');
  private phaseRequest?: number;
  get open() { return this.dialog.open; }
  /** The scene can skip drawing behind the full-screen dialog. */
  get covering() { return this.open && this.dialog.dataset.compact !== 'true'; }
  /** Shows the current waiting, loading, or Grand Prix intermission deadline. */
  timeLeft(seconds?: number) {
    const intermission = this.screenKey === 'results';
    const show = seconds !== undefined && (intermission || this.screenKey === 'waiting' || this.screenKey === 'loading' || this.screenKey === 'intro');
    this.time.hidden = !show; if (!show) return;
    setText(this.time, intermission ? `Next race in ${seconds} s` : `${seconds} s left`); this.time.dataset.urgent = String(seconds! <= 10);
  }
  get shownTitle() { return this.title.textContent ?? ''; }
  remove() { this.clearDriverEditor(); this.clearPhaseRequest(); this.reveal.remove(); this.dialog.remove(); }
  /** Release the modal and resume drawing immediately. Only the tint over the scene fades. */
  close(immediate = false) {
    if (!this.dialog.open) return;
    this.clearDriverEditor();
    this.clearPhaseRequest();
    this.screenKey = '';
    this.removing = false; this.removalTarget = undefined; this.removalView = undefined;
    pressTracker.nextScreen();
    delete this.dialog.dataset.state;
    this.dialog.close();
    if (!immediate && !matchMedia('(prefers-reduced-motion: reduce)').matches)
      this.reveal.animate([{ opacity: 1 }, { opacity: 0 }], { duration: FADE_MS, easing: 'ease-out' });
  }

  /** A new interactive screen: presses that began on the previous one cannot act here. */
  private enter(key: string, title: string) {
    const changed = key !== this.screenKey || !this.dialog.open;
    const reduced = changed && matchMedia('(prefers-reduced-motion: reduce)').matches;
    if (changed) {
      pressTracker.nextScreen();
      this.clearPhaseRequest();
      this.reveal.getAnimations().forEach(animation => animation.cancel());
      this.removing = false; this.removalTarget = undefined; this.removalView = undefined;
      this.screenKey = key; this.status.textContent = ''; this.announced = '';
      // The scores and their actions appear immediately. Only the artwork fades in.
      if (key === 'results') {
        this.panel.classList.remove('screen-enter');
        if (!reduced) this.art.parentElement!.animate([{ opacity: 0 }, {}], { duration: FADE_MS, easing: 'ease-out' });
      } else enterTransition(this.panel, reduced);
    }
    setText(this.title, title);
    if (!this.dialog.open) {
      const fade = key !== 'results' && !reduced;
      if (fade) this.dialog.dataset.state = 'opening';
      this.dialog.showModal();
      if (fade) requestAnimationFrame(() => { if (this.dialog.dataset.state === 'opening') delete this.dialog.dataset.state; });
    }
    if (key === 'results') delete this.dialog.dataset.state;
    return changed;
  }
  private showArt(circuit?: string) {
    const url = circuit ? this.artUrl(circuit) : undefined;
    this.dialog.dataset.circuit = circuit ?? '';
    if (!url) { this.art.removeAttribute('src'); this.art.parentElement!.classList.remove('loaded'); return; }
    if (this.art.getAttribute('src') !== url) { this.art.parentElement!.classList.remove('loaded'); this.art.src = url; }
  }
  private layout(kind: string) {
    this.progress.hidden = this.progressLabel.hidden = true;
    this.dialog.dataset.screen = kind; this.panel.removeAttribute('data-wide');
    this.joinArea.hidden = kind !== 'entry';
    // Entry and room use the Race Setup frame (toggled, not flipped, so an update keeps the scroll position).
    const framed = kind === 'entry' || kind === 'room';
    this.panel.toggleAttribute('data-setup', framed); this.panel.toggleAttribute('data-room', kind === 'room');
    this.body.classList.toggle('setup-scroll', framed); this.actions.classList.toggle('setup-footer', framed);
    // The race menu and a dropped connection during a race are small notices over the race (it keeps running).
    this.dialog.dataset.compact = String(kind === 'menu' || kind === 'reconnecting' && this.raceBehind);
    // Room content is moved into the frame columns; outside the room it goes back in place.
    if (kind === 'room') {
      if (this.body.firstElementChild !== this.roomColumns || this.body.childElementCount !== 1) this.body.replaceChildren(this.roomColumns);
      if (this.coach.parentElement !== this.roomMain) this.roomMain.prepend(this.coach);
      if (this.seatsSection.parentElement !== this.roomMain) this.roomMain.append(this.seatsSection);
      if (this.seats.parentElement !== this.seatsSection) this.seatsSection.append(this.seats);
      this.body.hidden = false;
      return;
    }
    if (kind !== 'results') {
      this.radioScreen = undefined;
      this.renderRadio();
    }
    if (this.coach.parentElement !== this.panel) this.head.after(this.coach);
    if (this.seats.parentElement !== this.panel) this.body.after(this.seats);
    this.clearDriverEditor();
    this.guestBox.remove(); this.gpSection.remove(); this.gpDraft = this.gpPending = undefined; this.gpKey = '';
    this.body.replaceChildren(); this.body.hidden = true;
  }

  /**
   * Create/join form in the Race Setup layout: circuit cards, lap buttons, the driver card and the room code, with
   * the summary and the main button in the footer. Returns its controls; the client wires probing and connecting.
   */
  entry(venues: readonly { id: string; name: string }[], invited = false): EntryForm {
    this.enter('entry', 'Private Race'); this.layout('entry');
    this.line.textContent = 'Race friends on your own devices. Only you can see your line.'; this.code.hidden = true;
    this.seats.hidden = true; this.renderCoach(undefined); this.settingsBox.remove(); this.cards.clear(); this.seats.replaceChildren(); this.actionKey = '';
    let circuit = venues[0]?.id ?? '', laps = DEFAULT_DUEL_LAPS, offered = venues;
    let section = 0;
    const picker = el('div'), summary = el('div', '', 'setup-summary'), summaryName = el('strong'), summaryLine = el('span');
    summary.append(summaryName, summaryLine);
    const refresh = () => {
      const name = offered.find(v => v.id === circuit)?.name ?? '';
      setText(summaryName, name.toUpperCase()); setText(summaryLine, `Private room · ${lapsText(laps)}`);
      this.showArt(circuit);
    };
    const drawVenues = () => { picker.replaceChildren(fromMarkup(circuitPickerMarkup(offered.map(v => v.id), [circuit]))); };
    picker.addEventListener('click', e => {
      const card = (e.target as Element).closest<HTMLElement>('[data-pick]'); if (!card) return;
      circuit = card.dataset.pick!; pressOne(picker, 'data-pick', circuit); refresh();
    });
    const lapsGroup = fromMarkup(lapButtonsMarkup(laps, 6, 'Race distance'));
    lapsGroup.addEventListener('click', e => {
      const b = (e.target as Element).closest<HTMLElement>('[data-laps]'); if (!b) return;
      laps = Number(b.dataset.laps); pressOne(lapsGroup, 'data-laps', String(laps)); refresh();
    });
    const notice = el('div', '', 'duel-updating'); notice.setAttribute('role', 'status'); notice.hidden = true;
    const code = el('input', '', 'driver-name-input room-code-input'); code.placeholder = 'Room code, e.g. TIGER7'; code.setAttribute('aria-label', 'Room code'); code.maxLength = 8; code.autocapitalize = 'characters'; code.autocomplete = 'off';
    // With an invite the code is filled in and joining is the main action.
    const create = button('Create room', () => {}, !invited), join = button('Join room', () => {}, invited);
    (invited ? join : create).insertAdjacentHTML('beforeend', ' ' + chevron);
    const sectionOf = (title: string, hint: string, ...content: Node[]) => { const s = el('section', '', 'setup-section'); s.append(fromMarkup(setupLabel(++section, title, hint)), ...content); return s; };
    const random = button('Random circuit', () => {
      const pick = pickRandomCircuit(offered, circuit, venue => venue.id);
      if (!pick) return;
      circuit = pick.id;
      pressOne(picker, 'data-pick', circuit);
      refresh();
    });
    const circuitSection = sectionOf('CIRCUIT', invited ? 'For a new room' : 'Online circuits', random, picker);
    const codeRow = el('div', '', 'room-code-row');
    codeRow.append(code, join);
    code.addEventListener('keydown', e => {
      if (e.key === 'Enter') { e.preventDefault(); join.click(); }
    });
    this.joinArea.replaceChildren(codeRow);
    const main = el('div', '', 'setup-main'), side = el('div', '', 'setup-side'), columns = el('div', '', 'setup-columns');
    main.append(circuitSection);
    side.append(sectionOf('RACE DISTANCE', 'One drawn line, repeated each lap', lapsGroup));
    columns.append(main, side);
    drawVenues(); refresh();
    this.panel.toggleAttribute('data-setup', true);
    this.body.classList.add('setup-scroll'); this.body.hidden = false; this.body.append(notice, columns);
    const buttons = el('div', '', 'panel-actions');
    buttons.append(create);
    this.actions.classList.add('setup-footer'); this.actions.replaceChildren(summary, buttons);
    return {
      circuit: () => circuit, laps: () => laps, code, create, join, notice,
      setVenues: list => { offered = list; if (!list.some(v => v.id === circuit)) circuit = list[0]?.id ?? circuit; drawVenues(); refresh(); },
      addAction: (label, action) => { const b = button(label, action, true); notice.after(b); return b; },
    };
  }

  /** The entry form's "Online play is updating" notice, with its action (Try again or Reload game). */
  static updating(notice: HTMLElement, detail: string, action?: { label: string; run: (b: HTMLButtonElement) => void }) {
    notice.hidden = false;
    const parts: Node[] = [el('strong', 'Online play is updating'), el('p', detail)];
    if (action) { const b = button(action.label, () => action.run(b), true); parts.push(b); }
    notice.replaceChildren(...parts);
  }
  /** A small action after a status message (Try again after a connection error). */
  static statusAction(status: HTMLElement, label: string, action: () => void) { status.append(' ', button(label, action)); }

  /** A short message screen (Room closed, Check your line) with its actions. */
  message(key: string, title: string, text: string | undefined, actions: readonly { label: string; action: () => void; primary?: boolean }[]) {
    this.enter(key, title); this.layout('message');
    this.line.textContent = ''; this.code.hidden = true; this.seats.hidden = true; this.renderCoach(undefined); this.settingsBox.remove();
    if (text) { this.body.hidden = false; this.body.append(el('p', text)); }
    this.actionKey = '';
    this.actions.replaceChildren(...actions.map(a => button(a.label, a.action, a.primary)));
  }

  /** Set by the client: a race is on screen behind the paddock (reconnecting stays compact then). */
  raceBehind = false;
  /** Room, waiting, results, race menu, loading and reconnecting screens. */
  room(screen: DuelScreen, extras: RoomExtras) {
    const focusedRecap = this.recapSkip === document.activeElement ? this.lastRecapKey : undefined;
    const changed = this.enter(screen.kind, screen.title);
    this.layout(screen.kind); this.showArt(screen.nextCircuit ?? screen.circuit);
    this.panel.toggleAttribute('data-grand-prix-results', screen.kind === 'results' && !!screen.grandPrix?.scored);
    setText(this.line, settingsLine(screen));
    this.code.hidden = screen.kind !== 'room' || !extras.code; if (extras.code) setText(this.code, extras.code);
    if (extras.code) this.code.setAttribute('aria-label', `Room code ${extras.code}`);
    const here = screen.cards.filter(card => card.status !== 'reconnecting');
    const progress = screen.kind === 'room' ? { count: screen.cards.length, total: screen.capacity ?? MAX_SEATS, label: 'seats filled' }
      : screen.preparing ? { count: here.filter(c => c.status === 'ready').length, total: screen.cards.filter(c => c.status !== 'away' && c.status !== 'out').length, label: 'drivers ready' }
      : screen.kind === 'waiting' ? { count: screen.cards.filter(c => c.status === 'ready').length, total: screen.cards.length, label: 'lines locked' }
      : screen.kind === 'results' && screen.enoughForRematch ? { count: here.length - screen.waitingFor.length, total: here.length, label: 'rematch votes' }
      : undefined;
    if (progress || screen.kind === 'loading' || screen.kind === 'reconnecting') {
      const label = progress ? `${progress.count} of ${progress.total} ${progress.label}` : screen.title;
      this.progress.hidden = false;
      this.progress.setAttribute('aria-label', label);
      if (progress) {
        this.progress.max = progress.total;
        this.progress.value = progress.count;
        this.progressLabel.hidden = false;
        setText(this.progressLabel, label);
      } else this.progress.removeAttribute('value');
    }
    if (screen.kind === 'menu') { this.body.hidden = false; this.body.append(el('p', 'The race continues. Your car follows its line while this menu is open.')); }
    if (screen.kind === 'reconnecting') { this.body.hidden = false; this.body.append(el('p', this.raceBehind ? 'Your car is following its line. Controls return when you reconnect.' : 'Restoring your connection to the room.')); }
    if (screen.kind === 'intro') {
      const race = screen.grandPrix ? `${screen.grandPrix.scored + 1} of ${screen.grandPrix.schedule.length}` : screen.round ?? 1;
      this.body.hidden = false; this.body.append(el('p', `Race ${race}`, 'intro-round'), el('p', screen.preparing ? 'Draw your line when the room is ready.' : 'Draw your line next. The timer is already running.'));
    }
    if (screen.nextCircuit) {
      this.body.hidden = false;
      const next = el('p', '', 'gp-next'); next.append(el('span', 'Next circuit'), el('strong', duelVenueName(screen.nextCircuit))); this.body.append(next);
    }
    if (screen.kind === 'results') {
      if (screen.grandPrix?.scored) {
        this.body.hidden = false;
        const key = `${extras.code}:${screen.round}:${screen.grandPrix.scored}`;
        if (this.skippedRecapKey !== key) this.body.append(this.grandPrixRecap(key, screen.podium ?? []));
        this.body.append(this.grandPrixStandings(screen));
      } else if (screen.podium?.length) {
        this.body.hidden = false;
        this.body.append(this.podium(screen.podium));
      }
    }
    if (screen.kind === 'loading') { this.body.hidden = false; this.body.append(el('p', screen.preparing ? 'Loading the circuit before drawing.' : 'Your circuit is loading. You join the race where it is.')); }
    if (screen.kind === 'loading' || screen.kind === 'waiting') { this.body.hidden = false; this.body.append(waitingHero(screen)); }
    this.renderCoach(extras.coach);
    this.renderSettings(screen, extras);
    if (screen.kind === 'room') {
      this.startBlocked = !!screen.startBlocked;
      this.renderGrandPrix(screen, extras);
      this.renderDriver(screen.cards.find(card => card.you), extras.finishes);
      setText(this.roomSummary.firstElementChild!, screen.grandPrix ? `GRAND PRIX · ${screen.grandPrix.schedule.length} RACES` : (screen.circuitName ?? '').toUpperCase());
      setText(this.roomSummary.lastElementChild!, `${screen.cards.length} of ${screen.capacity ?? MAX_SEATS} drivers${screen.laps ? ` · ${lapsText(screen.laps)}` : ''}`);
    }
    this.removalView = { screen, extras };
    this.renderRemoval();
    if (screen.kind === 'room' || screen.kind === 'results') { this.radioScreen = screen; this.renderRadio(); }
    this.announce(screen);
    if (screen.preparationFailed) setText(this.status, 'At least two drivers must be ready. Try again.');
    if (changed && ['intro', 'waiting', 'loading', 'results'].includes(screen.kind)) this.title.focus({ preventScroll: true });
    else if (focusedRecap !== undefined && focusedRecap === this.lastRecapKey && this.recapSkip?.isConnected)
      this.recapSkip.focus({ preventScroll: true });
  }

  private grandPrixRecap(key: string, podium: SeatCard[]) {
    const recap = el('section', '', 'gp-recap');
    recap.setAttribute('aria-label', 'Race recap');
    if (this.lastRecapKey !== key) recap.classList.add('screen-enter');
    this.lastRecapKey = key;
    const heading = el('div', '', 'gp-recap-heading');
    const skip = button('Skip recap', () => {
      this.skippedRecapKey = key;
      recap.remove();
      this.title.focus({ preventScroll: true });
    });
    this.recapSkip = skip;
    heading.append(el('h3', 'Race recap'), skip);
    recap.append(heading, podium.length ? this.podium(podium) : el('p', 'No classified finishers.'));
    return recap;
  }

  private grandPrixStandings(screen: DuelScreen) {
    const gp = screen.grandPrix!, section = el('section', '', 'gp-results'), list = el('ol', '', 'gp-standings');
    list.setAttribute('aria-label', 'Grand Prix standings');
    const cards = new Map(screen.cards.map(card => [card.id, card]));
    for (const row of gp.standings) {
      const card = cards.get(row.seat), driver = card ?? gp.drivers?.[row.seat];
      const item = el('li', '', 'gp-standing'), rank = el('span', String(row.rank), 'gp-rank');
      rank.setAttribute('aria-label', `Place ${row.rank}`);
      const name = el('strong', driver?.name ?? 'Driver', 'gp-driver');
      name.style.setProperty('--paint', this.paintColor(driver?.paint ?? ''));
      const movement = el('span', row.movement ? `${row.movement > 0 ? '↑' : '↓'}${Math.abs(row.movement)}` : '', 'gp-movement');
      if (row.movement) movement.setAttribute('aria-label', `${row.movement > 0 ? 'Up' : 'Down'} ${Math.abs(row.movement)} places`);
      const points = el('span', `+${gp.last[row.seat] ?? 0}`, 'gp-points'); points.setAttribute('aria-label', `${gp.last[row.seat] ?? 0} points this race`);
      item.append(rank, name, movement, points, el('strong', `${row.points} pts`, 'gp-total'));
      if (card?.you) item.classList.add('gp-you');
      list.append(item);
    }
    section.append(el('h3', 'Grand Prix standings'), list);
    return section;
  }

  /** B19 4.3: top three on steps (second, first, third from left); shared places share a step height. */
  private podium(cards: SeatCard[]) {
    const box = el('ol', '', 'podium'); box.setAttribute('aria-label', 'Podium');
    for (const card of cards) {
      const step = el('li', '', 'podium-step'); step.dataset.place = String(card.rank);
      const car = el('span', '', 'podium-car'); car.setAttribute('aria-hidden', 'true'); car.style.setProperty('--paint', this.paintColor(card.paint));
      step.append(el('span', String(card.rank), 'podium-place'), car, el('strong', card.name), el('span', `${card.finishTime!.toFixed(2)} s`, 'podium-time'));
      box.append(step);
    }
    return box;
  }
  private renderCoach(coach: RoomExtras['coach']) {
    const id = coach?.id ?? '';
    this.coach.hidden = !coach;
    if (id === this.coachId) return;
    this.coachId = id;
    if (!coach) { this.coach.replaceChildren(); return; }
    const card = COACH_CARDS[coach.id], got = button('Got it', () => { this.coach.hidden = true; this.coachId = ''; coach.dismiss(); });
    got.classList.add('paddock-coach-dismiss');
    this.coach.dataset.coach = coach.id;
    this.coach.setAttribute('aria-label', card.title);
    this.coach.replaceChildren(el('strong', card.title), el('p', card.text), got);
  }
  setRadio(view?: RadioView) { this.radioView = view; this.renderRadio(); }

  private renderRadio() {
    const view = this.radioView, screen = this.radioScreen;
    for (const [id, seat] of this.cards) {
      const badge = seat.querySelector<HTMLElement>('.seat-radio')!;
      badge.hidden = !view || !screen;
      seat.classList.toggle('radio-speaking', !badge.hidden && !!view?.speakers.includes(id));
      if (badge.hidden) continue;
      const status: MicStatus = seat.classList.contains('seat-you') ? view?.mic === 'on' ? 'on' : 'muted'
        : view?.unmuted.includes(id) ? 'on' : view?.peers.includes(id) ? 'muted' : 'off';
      badge.dataset.mic = status;
      setText(badge.lastElementChild!, MIC_LABEL[status]);
    }
    if (!view || !screen) { this.radioSection.remove(); this.radioKey = ''; return; }
    if (screen.kind === 'room') {
      if (this.radioSection.parentElement !== this.roomMain) this.roomMain.prepend(this.radioSection);
    } else if (this.radioSection.parentElement !== this.panel) this.body.after(this.radioSection);
    const radio = this.handlers.radio;
    const connected = view.state === 'joined' || view.state === 'reconnecting';
    const drivers = screen.cards.filter(card => !card.you && (screen.isHost || view.peers.includes(card.id)));
    const key = JSON.stringify([view.state, view.mic, view.deafened, view.audioBlocked, view.notice, view.peers, screen.isHost, drivers.map(c => [c.id, c.name])]);
    if (this.radioKey === key) return;
    this.radioKey = key;
    const status = el('p', view.notice || (view.state === 'joining' ? 'Connecting to voice…' : view.state === 'reconnecting' ? 'Reconnecting to voice…' : ''), 'radio-status');
    status.setAttribute('role', 'status');
    const actions = el('div', '', 'radio-actions');
    const mic = button(view.mic === 'off' ? 'Unmute mic' : 'Mute mic', () => radio.toggleMic());
    mic.classList.add('radio-toggle');
    mic.dataset.mic = view.mic === 'on' ? 'on' : 'muted';
    mic.prepend(micIcon());
    mic.disabled = view.state !== 'joined';
    const own = el('strong', view.mic === 'on' ? 'Your mic is on' : view.mic === 'starting' ? 'Enabling your mic…' : 'Your mic is muted', 'radio-own-state');
    own.dataset.mic = mic.dataset.mic;
    actions.append(mic);
    if (connected) {
      actions.append(button(view.deafened ? 'Undeafen' : 'Deafen', () => radio.toggleDeafen()), button('Leave Radio', () => radio.leave()));
      if (view.audioBlocked) actions.append(button('Enable sound', () => radio.unmutePlayback()));
    } else if (view.state === 'idle') actions.append(button('Reconnect Radio', () => radio.join()));
    if (screen.isHost && drivers.length) actions.append(button('Mute all', () => radio.hostMute('all')));
    const title = el('div', '', 'radio-heading');
    title.append(el('h3', 'Roadster Radio'), own);
    this.radioSection.replaceChildren(title, actions, status);
    for (const driver of drivers) {
      const row = el('div', '', 'radio-driver');
      row.append(el('span', driver.name));
      if (view.peers.includes(driver.id)) {
        const volume = el('input');
        volume.type = 'range'; volume.min = '0'; volume.max = '1'; volume.step = '.05';
        volume.value = String(radio.volume(driver.id)); volume.setAttribute('aria-label', `${driver.name} volume`);
        volume.oninput = () => radio.changeVolume(driver.id, volume.valueAsNumber);
        row.append(volume);
      }
      if (screen.isHost) row.append(button(`Mute ${driver.name}`, () => radio.hostMute(driver.id)));
      this.radioSection.append(row);
    }
  }

  private renderRemoval() {
    if (!this.removalView) return;
    const { screen, extras } = this.removalView;
    const targets = ['room', 'waiting', 'results', 'menu'].includes(screen.kind) ? screen.removable ?? [] : [];
    if (!targets.length) this.removing = false;
    const target = this.removing ? targets.find(driver => driver.id === this.removalTarget) : undefined;
    this.removalTarget = target?.id;
    const update = (id?: string) => {
      this.removalTarget = id;
      this.renderRemoval();
      if (this.removalView) this.announce(this.removalView.screen);
      this.actions.querySelector<HTMLButtonElement>(id ? '[data-removal-no]' : '[data-remove-mode]')?.focus();
    };
    this.renderCards(screen, this.removing && !target ? targets.map(driver => driver.id) : [], update);
    this.renderActions(screen, extras, targets.length > 0, () => {
      this.removing = !this.removing;
      update();
    }, target && {
      name: target.name,
      cancel: () => update(),
      confirm: () => { this.handlers.remove(target.id); update(); },
    });
  }

  private renderCards(screen: DuelScreen, selectable: readonly string[], select: (id: string) => void) {
    const showCards = this.removing || screen.kind !== 'menu' && this.dialog.dataset.compact !== 'true';
    this.seats.hidden = !showCards;
    if (!showCards) return;
    const keep = new Set(screen.cards.map(c => c.id));
    for (const [id, li] of this.cards) if (!keep.has(id)) { li.remove(); this.cards.delete(id); }
    let previous: Element | null = null;
    for (const card of screen.cards) {
      let li = this.cards.get(card.id);
      if (!li) { li = this.createCard(); this.cards.set(card.id, li); }
      this.updateCard(li, card, screen.kind === 'results');
      const picker = li.querySelector<HTMLButtonElement>('.seat-remove');
      if (selectable.includes(card.id)) {
        const action = picker ?? el('button', '', 'seat-remove');
        action.type = 'button';
        action.setAttribute('aria-label', `Remove ${card.name}, driver ${card.number}`);
        action.onclick = () => select(card.id);
        if (!picker) li.append(action);
      } else picker?.remove();
      // Order by seat (or rank on Results) while moving as few nodes as possible.
      const at: Element | null = previous ? previous.nextElementSibling : this.seats.firstElementChild;
      if (at !== li) this.seats.insertBefore(li, at);
      previous = li;
    }
    // Open seats follow the drivers (lobby only).
    let open = [...this.seats.querySelectorAll<HTMLLIElement>('.seat-open')];
    while (open.length > screen.openSeats) open.pop()!.remove();
    while (open.length < screen.openSeats) { const li = el('li', '', 'seat-card seat-open'); li.append(el('span', '', 'seat-number'), el('span', 'Open seat', 'seat-name')); this.seats.append(li); open = [...open, li]; }
    open.forEach((li, i) => setText(li.querySelector('.seat-number')!, String(screen.cards.length + i + 1)));
    for (const li of open) this.seats.append(li);
    this.seats.dataset.count = String(Math.min(screen.capacity ?? MAX_SEATS, screen.cards.length + screen.openSeats));
  }
  private createCard() {
    const li = el('li', '', 'seat-card');
    const car = el('img', '', 'seat-car'); car.alt = ''; car.decoding = 'async';
    const name = el('div', '', 'seat-identity'), badge = el('span', '', 'seat-radio');
    badge.hidden = true;
    badge.append(micIcon(), el('span'));
    name.append(el('span', '', 'seat-name'), badge);
    li.append(el('span', '', 'seat-number'), car, name, el('span', '', 'seat-tags'), el('p', '', 'seat-status'), el('p', '', 'seat-result'));
    return li;
  }
  private updateCard(li: HTMLLIElement, card: SeatCard, results: boolean) {
    setText(li.querySelector('.seat-number')!, String(results && card.rank ? card.rank : card.number));
    setText(li.querySelector('.seat-name')!, card.name);
    setText(li.querySelector('.seat-tags')!, [card.you ? 'You' : '', card.host ? 'Host' : ''].filter(Boolean).join(' · '));
    setText(li.querySelector('.seat-status')!, SEAT_STATUS_TEXT[card.status] + (card.row ? ` · Row ${card.row}` : ''));
    const result = li.querySelector<HTMLElement>('.seat-result')!;
    result.hidden = !results;
    // The card already shows the place and the name; the full sentence stays readable as one line.
    const finished = card.finishTime != null && !!card.rank;
    const hidden = finished ? `${card.rank}. ${card.name} · ` : `${card.name} `, shown = finished ? `${card.finishTime!.toFixed(2)} s` : 'DNF';
    const key = results ? hidden + shown : '';
    if (result.dataset.key !== key) {
      result.dataset.key = key;
      result.replaceChildren(...(results ? [el('span', hidden, 'sr-only'), el('span', shown, 'seat-time')] : []));
    }
    const preview = li.querySelector<HTMLImageElement>('.seat-car')!;
    const paint = finishFor(card.paint);
    if (preview.dataset.paint !== paint.id) {
      preview.dataset.paint = paint.id;
      preview.src = assetUrl(`assets/car-previews/${paint.id}.webp`);
    }
    li.dataset.status = card.status; li.dataset.seat = card.id;
    li.classList.toggle('seat-you', card.you);
  }
  private clearDriverEditor() {
    this.driverEdit?.cancel();
    this.driverEdit = undefined;
    this.driverSection.remove();
  }

  private renderDriver(driver: SeatCard | undefined, finishes: RoomExtras['finishes']) {
    if (!driver || !finishes?.length) { this.clearDriverEditor(); return; }
    if (this.driverEdit?.id === driver.id) return;
    this.clearDriverEditor();
    const form = el('form');
    const card = fromMarkup(driverCardMarkup(driver, finishes));
    let sentName = driver.name, sentPaint = driver.paint;
    let timer: number | undefined;
    let composing = false;
    const cancel = () => window.clearTimeout(timer);
    const send = (name: string, paint: string) => {
      if (name === sentName && paint === sentPaint) return;
      sentName = name;
      sentPaint = paint;
      this.handlers.profile(name, paint);
    };
    const saveName = () => {
      const name = normalizeDriverName(editor.name.value);
      if (name && !composing) send(name, editor.paint());
    };
    const schedule = () => {
      cancel();
      if (!composing) timer = window.setTimeout(saveName, 300);
    };
    const editor = wireDriverCard(card, finishes, field => {
      if (field === 'paint') send(sentName, editor.paint());
      else schedule();
    });
    const flush = () => {
      cancel();
      if (composing) return;
      saveName();
      editor.name.value = sentName;
    };
    editor.name.addEventListener('compositionstart', () => { composing = true; cancel(); });
    editor.name.addEventListener('compositionend', () => { composing = false; schedule(); });
    editor.name.onblur = flush;
    form.onsubmit = event => { event.preventDefault(); flush(); };
    form.append(card);
    this.driverSection.replaceChildren(form);
    this.seatsSection.before(this.driverSection);
    this.driverEdit = { id: driver.id, flush, cancel };
  }
  private renderSettings(screen: DuelScreen, extras: RoomExtras) {
    const framed = screen.kind === 'room';
    // Guests in the room see the host's choice, read-only.
    if (framed && !screen.settings && screen.circuit) {
      const key = `${screen.circuit}|${screen.laps}|${!!screen.grandPrix}`;
      if (key !== this.guestKey) {
        this.guestKey = key;
        const circuit = fromMarkup(circuitPickerMarkup([screen.circuit], [screen.circuit], 'Room circuit')), laps = fromMarkup(lapButtonsMarkup(screen.laps ?? 1, 6, 'Room distance'));
        [...circuit.querySelectorAll('button'), ...laps.querySelectorAll('button')].forEach(b => { (b as HTMLButtonElement).disabled = true; });
        const a = el('section', '', 'setup-section'), b = el('section', '', 'setup-section');
        a.append(fromMarkup(setupLabel(3, 'CIRCUIT', 'Chosen by the host')), circuit); b.append(fromMarkup(setupLabel(screen.grandPrix ? 3 : 4, 'RACE DISTANCE', 'Chosen by the host')), laps);
        this.guestBox.replaceChildren(...(screen.grandPrix ? [b] : [a, b]));
      }
      if (this.guestBox.parentElement !== this.roomSide) this.roomSide.append(this.guestBox);
    } else this.guestBox.remove();
    if (!screen.settings) { this.settingsBox.remove(); return; }
    this.circuitSection.hidden = !!screen.grandPrix || !!this.gpDraft;
    this.settingsNumbers.forEach((n, i) => setText(n, `${String(i + (screen.grandPrix ? 2 : 3)).padStart(2, '0')} /`));
    if (framed) { if (this.settingsBox.parentElement !== this.roomSide) this.roomSide.append(this.settingsBox); }
    else if (this.settingsBox.parentElement !== this.panel) this.actions.before(this.settingsBox);
    const venues = [...extras.venues];
    if (screen.circuit && !venues.some(v => v.id === screen.circuit)) venues.push({ id: screen.circuit, name: screen.circuitName ?? screen.circuit });
    if (screen.circuit) this.chosen.circuit = screen.circuit;
    if (screen.laps) this.chosen.laps = screen.laps;
    if (screen.capacity) this.chosen.capacity = screen.capacity;
    this.maxSeats = extras.maxSeats ?? {};
    // Room size appears only when the server offers more than four seats somewhere (DUEL_MAX_SEATS; B12).
    const maxForSchedule = Math.min(...(screen.grandPrix?.schedule ?? [this.chosen.circuit]).map(id => this.maxSeats[id] ?? 4));
    const most = Math.max(4, this.chosen.capacity, maxForSchedule), offered = Object.values(this.maxSeats).some(n => n > 4) || this.chosen.capacity > 4;
    this.capacitySection.hidden = !offered;
    const capacityKey = `${most}|${screen.cards.length}`;
    if (capacityKey !== this.capacityKey) { this.capacityKey = capacityKey; this.capacityBox.replaceChildren(...Array.from({ length: most - 1 }, (_, i) => i + 2).map(n => fromMarkup(`<button type="button" data-seats="${n}" aria-label="${n} seats" aria-pressed="false"${n < screen.cards.length ? ' disabled' : ''}>${n}</button>`))); }
    // The cards are rebuilt only when the offered circuits change, so a focused card keeps focus across updates.
    this.seated = screen.cards.length;
    // A circuit that cannot seat everyone already here is disabled, with the reason (review 2026-11-30 B11–B13, finding 1).
    const tooSmall = venues.filter(v => (this.maxSeats[v.id] ?? 4) < this.seated).map(v => v.id);
    const key = venues.map(v => v.id).join(',') + '|' + tooSmall.join(',');
    if (key !== this.venueKey) {
      this.venueKey = key; this.venueBox.replaceChildren(fromMarkup(circuitPickerMarkup(venues.map(v => v.id), [this.chosen.circuit])));
      for (const id of tooSmall) { const b = this.venueBox.querySelector<HTMLButtonElement>(`[data-pick="${id}"]`); if (b) { b.disabled = true; b.title = `Seats at most ${this.maxSeats[id] ?? 4} drivers`; } }
    }
    pressOne(this.venueBox, 'data-pick', this.chosen.circuit); pressOne(this.lapsBox, 'data-laps', String(this.chosen.laps)); pressOne(this.capacityBox, 'data-seats', String(this.chosen.capacity));
  }
  private syncStart() {
    if (this.startButton) this.startButton.disabled = this.startBlocked || !!this.gpDraft || !!this.gpPending;
  }
  settingsRejected() { this.gpPending = undefined; }
  private renderGrandPrix(screen: DuelScreen, extras: RoomExtras) {
    const schedule = screen.grandPrix?.schedule;
    const venues = extras.venues.filter(v => (extras.maxSeats?.[v.id] ?? 4) >= (screen.capacity ?? 4));
    const current = JSON.stringify(schedule ?? null);
    if (!screen.isHost || this.gpPending === current) this.gpDraft = this.gpPending = undefined;
    this.syncStart();
    this.circuitSection.hidden = !!schedule || !!this.gpDraft;
    if (this.gpSection.parentElement !== this.roomSide) this.roomSide.prepend(this.gpSection);
    const key = JSON.stringify([screen.isHost, screen.circuit, current, venues.map(v => v.id), !!this.gpDraft, this.gpPending]);
    if (key === this.gpKey) return;
    this.gpKey = key;
    this.gpSection.replaceChildren(fromMarkup(setupLabel(2, 'RACE FORMAT', '')));
    if (screen.isHost) {
      const refresh = () => { this.gpKey = ''; this.renderGrandPrix(screen, extras); };
      const choices = new Set(venues.map(v => v.id));
      const submit = (next: string[] | null) => {
        if (JSON.stringify(next) === current) { this.gpDraft = undefined; refresh(); return; }
        this.gpPending = JSON.stringify(next); this.handlers.grandPrix(next); refresh();
      };
      const single = button('Single race', () => submit(null));
      const gp = button('Grand Prix', () => {
        if (this.gpDraft) return;
        const first = venues.find(v => v.id === screen.circuit) ?? venues[0];
        if (!schedule && !first) return;
        this.gpDraft = schedule ? [...schedule] : [first.id, (venues.find(v => v.id !== first.id) ?? first).id];
        refresh(); this.gpSection.querySelector('select')?.focus();
      });
      single.setAttribute('aria-pressed', String(!schedule && !this.gpDraft));
      gp.setAttribute('aria-pressed', String(!!schedule || !!this.gpDraft));
      single.disabled = !!this.gpPending;
      gp.disabled = !!this.gpPending || (!schedule && !venues.length);
      const controls = el('div', '', 'gp-controls'); controls.append(single, gp); this.gpSection.append(controls);
      const draft = this.gpDraft;
      if (draft) {
        const pending = !!this.gpPending;
        const rounds = el('div', '', 'gp-rounds');
        const save = button(pending ? 'Saving schedule…' : 'Save schedule', () => submit([...draft]), true);
        const updateSave = () => { save.disabled = pending || !draft.every(id => choices.has(id)); };
        draft.forEach((id, i) => {
          const label = el('label', `Race ${i + 1}`), select = el('select');
          for (const venue of venues) { const option = el('option', venue.name); option.value = venue.id; select.append(option); }
          if (!choices.has(id)) { const option = el('option', `${duelVenueName(id)} unavailable`); option.value = id; option.disabled = true; select.prepend(option); }
          select.value = id; select.disabled = pending; select.onchange = () => { draft[i] = select.value; updateSave(); }; label.append(select); rounds.append(label);
        });
        const focusLastRace = () => { const selects = this.gpSection.querySelectorAll('select'); selects[selects.length - 1]?.focus(); };
        const add = button('Add race', () => { draft.push(venues[0].id); refresh(); focusLastRace(); }); add.disabled = pending || draft.length >= 6 || !venues.length;
        const remove = button('Remove last race', () => { draft.pop(); refresh(); focusLastRace(); }); remove.disabled = pending || draft.length <= 2;
        const cancel = button('Cancel', () => { this.gpDraft = undefined; refresh(); this.gpSection.querySelector<HTMLButtonElement>('[aria-pressed="true"]')?.focus(); }); cancel.disabled = pending;
        const edit = el('div', '', 'gp-controls'); updateSave(); edit.append(add, remove, cancel, save);
        this.gpSection.append(rounds, edit);
      }
    }
    if (!this.gpDraft && (schedule || !screen.isHost)) this.gpSection.append(el('p', schedule ? `Grand Prix: ${schedule.map(duelVenueName).join(' → ')}` : 'Single race', 'gp-schedule'));
  }
  private renderActions(screen: DuelScreen, extras: RoomExtras, canRemove: boolean, toggleRemoval: () => void,
    confirmation?: { name: string; confirm: () => void; cancel: () => void }) {
    const share = navigator as Navigator & { share?: (data: ShareData) => Promise<void> };
    const canShare = typeof share.share === 'function';
    const key = [screen.kind, screen.canStart, screen.startBlocked, screen.ownVote, screen.enoughForRematch,
      screen.canChangeCircuit, screen.grandPrix?.schedule.join(','), screen.grandPrix?.scored, screen.canNext,
      extras.code, extras.link, canShare, canRemove, this.removing, this.removalTarget, confirmation?.name].join('|');
    if (key === this.actionKey) return;
    // Rebuilding the buttons would drop focus: restore it to the same action afterwards.
    const focused = (document.activeElement as HTMLElement | null)?.closest?.('.paddock-actions button')?.textContent?.trim();
    this.actionKey = key;
    if (confirmation) {
      const prompt = el('p', `Remove ${confirmation.name} from the room?`, 'paddock-remove-prompt');
      prompt.setAttribute('role', 'status');
      const no = button('No, keep driver', confirmation.cancel);
      no.dataset.removalNo = '';
      const yes = button('Yes, remove', confirmation.confirm, true);
      this.actions.replaceChildren(prompt, no, yes);
      return;
    }
    const list: HTMLButtonElement[] = [];
    if (screen.kind === 'room') {
      if (extras.link && canShare) list.push(button('Share invite', async () => { try { await share.share!({ title: 'Roadster Race duel', text: `Race me in Roadster Race. Room ${extras.code}`, url: extras.link }); } catch { /* A dismissed share sheet needs no message. */ } }, !screen.canStart));
      if (extras.link) list.push(button('Copy link', async () => { try { await navigator.clipboard.writeText(extras.link!); this.status.textContent = 'Invite link copied.'; } catch { this.status.textContent = extras.link!; } }));
      if (screen.canStart) { this.startButton = this.phaseAction('Start drawing', 'Starting drawing…', () => { this.driverEdit?.flush(); this.handlers.start(); }); this.syncStart(); list.push(this.startButton); }
    }
    if (screen.kind === 'results' && screen.grandPrix && screen.grandPrix.scored > 0) {
      if (screen.canNext) list.push(this.phaseAction('Next race', 'Starting the next race…', () => this.handlers.next()));
      if (screen.canChangeCircuit) list.push(button('Back to lobby', () => this.handlers.lobby(), !screen.canNext));
    } else if (screen.kind === 'results') {
      if (screen.canChangeCircuit) list.push(button('Back to lobby', () => this.handlers.lobby(), true));
      const again = button('Restart', () => this.handlers.restart(), !screen.canChangeCircuit);
      again.disabled = !screen.enoughForRematch;
      again.setAttribute('aria-pressed', String(screen.ownVote === 'same'));
      list.push(again);
    }
    if (screen.kind === 'intro') list.push(button('Skip', () => this.handlers.skipIntro(), true));
    if (screen.kind === 'menu') list.push(button('Resume', () => this.handlers.resume(), true));
    if (canRemove) {
      const remove = button('Remove driver', toggleRemoval);
      remove.dataset.removeMode = '';
      remove.setAttribute('aria-pressed', String(this.removing));
      list.push(remove);
    }
    if (screen.kind === 'room') {
      const primary = list.find(b => b.classList.contains('primary-button') && b.textContent === 'Start drawing');
      if (primary) primary.insertAdjacentHTML('beforeend', ' ' + chevron);
      const wrap = el('div', '', 'panel-actions'); wrap.append(...list);
      this.actions.replaceChildren(this.roomSummary, wrap);
    } else { this.actions.replaceChildren(...list); }
    if (screen.kind === 'menu') list[0]?.focus({ preventScroll: true });
    else if (focused) [...this.actions.querySelectorAll('button')].find(b => b.textContent?.trim() === focused)?.focus();
  }
  private phaseAction(label: string, pending: string, send: () => void) {
    const action = button(label, () => {
      if (this.phaseRequest !== undefined) return;
      action.setAttribute('aria-disabled', 'true');
      setText(this.status, pending);
      this.phaseRequest = window.setTimeout(() => {
        this.clearPhaseRequest();
        if (this.status.textContent === pending) setText(this.status, 'No reply from the room. Try again.');
      }, PHASE_REQUEST_MS);
      send();
    }, true);
    action.dataset.phaseAction = '';
    if (this.phaseRequest !== undefined) action.setAttribute('aria-disabled', 'true');
    return action;
  }
  clearPhaseRequest() {
    if (this.phaseRequest === undefined) return;
    clearTimeout(this.phaseRequest);
    this.phaseRequest = undefined;
    this.actions.querySelector('[data-phase-action]')?.removeAttribute('aria-disabled');
  }
  /** One status line per meaningful change (screen readers hear it once). */
  private announce(screen: DuelScreen) {
    let text = '';
    if (this.removing && !this.removalTarget) text = 'Select the driver to remove.';
    else if (screen.kind === 'room' && screen.isHost) text = screen.startBlocked === 'needs-two' ? 'Share the invite: a race needs at least two drivers.' : screen.startBlocked === 'reconnecting' ? 'Waiting for a driver to reconnect.' : screen.startBlocked === 'away' ? 'A driver is away: wait for them to rejoin, or free their seat.' : '';
    else if (screen.kind === 'room') text = 'Waiting for the host to start.';
    else if (screen.kind === 'waiting') { const drawing = screen.cards.filter(c => c.status === 'drawing').map(c => c.name); text = screen.cards.some(c => c.you && c.status === 'sending') ? 'Sending your line to the room…' : drawing.length ? `Waiting for ${drawing.join(', ')}.` : screen.cards.some(c => c.status === 'reconnecting') ? 'Waiting for a driver to reconnect.' : 'Lines locked. Countdown starts automatically.'; }
    else if (screen.kind === 'intro') text = `${screen.circuitName}: your drawing starts in a moment.`;
    else if (screen.kind === 'results' && !screen.grandPrix) text = !screen.enoughForRematch ? 'Restart needs two connected drivers with a saved line. Return to the lobby to draw again.'
      : !screen.isHost && !screen.ownVote ? 'Choose Restart to race again with the same lines, or wait for the host to return to the lobby.'
      : screen.waitingFor.length ? `Waiting for ${screen.waitingFor.join(', ')}.` : '';
    if (text !== this.announced) { this.announced = text; this.status.textContent = text; }
  }
}

/** B34.5: original short tips shown while a room waits (one per round, so the text does not change under the reader). */
export const WAITING_TIPS = [
  'Hop clears gaps and shortcuts. Press it just before the edge.',
  'Thrust is a burst of speed. Save it for a long straight.',
  'A smooth line is faster than a short one with sharp corners.',
  `Cars pass through each other for the first ${CONTACT_RULES.ghostStartSeconds} seconds.`,
] as const;
/** B34.5: the fuller loading and waiting screen: circuit, race number and laps, a moving stripe and a tip. */
function waitingHero(screen: DuelScreen) {
  const hero = el('div', '', 'waiting-hero');
  if (screen.circuitName) hero.append(el('strong', screen.circuitName, 'waiting-circuit'));
  const race = screen.grandPrix ? `Race ${screen.grandPrix.scored + 1} of ${screen.grandPrix.schedule.length}` : undefined;
  const detail = [race, screen.laps ? lapsText(screen.laps) : undefined].filter(Boolean).join(' · ');
  if (detail) hero.append(el('span', detail, 'waiting-detail'));
  const stripe = el('span', '', 'waiting-stripe'); stripe.setAttribute('aria-hidden', 'true'); hero.append(stripe);
  hero.append(el('p', WAITING_TIPS[Math.abs(screen.round ?? 0) % WAITING_TIPS.length], 'waiting-tip'));
  return hero;
}
