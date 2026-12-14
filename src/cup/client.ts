import { pressTracker } from '../input/press-guard';
import { duelEndpoint } from '../duels/seat';
import { cleanDriverName } from '../presentation/race-settings';
import type { DrawSample } from '../core/types';
import { normalizeCupCode } from './codes';
import { homeButtonContent } from '../ui/panels/common';
import { CUP_DEADLINE_DAYS, CUP_DEFAULT_DRAW_SECONDS, CUP_DRAW_SECONDS, CUP_ERROR_TEXT, CUP_MAX_LAPS, CUP_PROTOCOL, type CupErrorReason, type CupPress, type CupView } from './protocol';
import { chevron, circuitPickerMarkup, driverCardMarkup, fromMarkup, lapButtonsMarkup, lapsText, pressOne, segmentedMarkup, setupLabel, wireDriverCard } from '../presentation/setup-parts';

/** A new cup's distance unless the creator picks another (Race Setup and Private Race default too). */
export const DEFAULT_CUP_LAPS = 2;
const CUP_CIRCUITS = 3;

/**
 * Speed Cup screens (plan step 6.3). Create and share a cup, join from its link, race one counted run per
 * circuit, see the standings, and watch another driver's run after your own on that circuit (re-simulated
 * locally). The room server's /cup API keeps the cup; this device keeps its driver token per cup.
 */
export interface CupHooks {
  driver: { name: string; paint: string };
  finishes: readonly { id: string; name: string; color: string }[];
  circuits: readonly { id: string; name: string; art?: string }[];
  saveDriver(driver: { name: string; paint: string }): void;
  /** Starts the counted draw-and-race. `resume` is a saved drawing that does not count yet. */
  race(circuit: string, laps: number, run: CountedRun, resume?: DrawSample[]): void;
  /** Replays another driver's counted run locally. */
  watch(circuit: string, laps: number, line: DrawSample[], presses: readonly CupPress[], name: string): void;
  home(): void;
}
export interface CountedRun {
  /** Drawing limit for this cup, in seconds. The clock starts when this visit's drawing phase starts. */
  drawSeconds: number;
  /** Locks the line (the attempt). Resolves with the samples the server holds, or rejects with a message. */
  lock(samples: readonly DrawSample[]): Promise<DrawSample[]>;
  finish(presses: readonly CupPress[]): Promise<void>;
  /** Best-effort. A draft is not a counted run; a locked run refuses it. */
  saveDraft(samples: readonly DrawSample[]): Promise<void>;
  clearDraft(): Promise<void>;
}
const CUP_TITLE = 'Speed Cup';
/** Invite text: the cup name and its code, so the code survives apps that drop the link. */
const shareText = (cup: { name: string; id: string }) => `Join my Speed Cup "${cup.name}" in Roadster Race. Cup code ${cup.id}`;

const TOKENS_KEY = 'roadster-cup-tokens-v1';
type Tokens = Record<string, { player: string; token: string }>;
function loadTokens(): Tokens { try { const v = JSON.parse(localStorage.getItem(TOKENS_KEY) ?? '{}'); return v && typeof v === 'object' ? v : {}; } catch { return {}; } }
function saveTokens(tokens: Tokens) { try { localStorage.setItem(TOKENS_KEY, JSON.stringify(tokens)); } catch { /* This visit only. */ } }

class CupFailure extends Error { constructor(readonly reason: CupErrorReason | 'network') { super(reason); } }
const describe = (e: unknown) => e instanceof CupFailure ? e.reason === 'network' ? 'The cup server could not be reached. Check your connection and try again.' : CUP_ERROR_TEXT[e.reason] : 'Something went wrong. Try again.';

function el<K extends keyof HTMLElementTagNameMap>(tag: K, text = '', className = '') {
  const node = document.createElement(tag); if (text) node.textContent = text; if (className) node.className = className; return node;
}
function button(label: string, action: () => void, primary = false) {
  const b = el('button', label, primary ? 'primary-button' : 'secondary-button'); b.type = 'button'; b.onclick = action; return b;
}
const formatTime = (s: number | null | undefined) => s == null ? 'DNF' : `${s.toFixed(2)} s`;
function untilText(deadline: number, now = Date.now()) {
  const left = deadline - now;
  if (left <= 0) return 'Final results';
  const h = Math.floor(left / 3600_000), d = Math.floor(h / 24);
  return d >= 1 ? `Closes in ${d} day${d === 1 ? '' : 's'}${h % 24 ? ` ${h % 24} h` : ''}` : h >= 1 ? `Closes in ${h} h` : `Closes in ${Math.max(1, Math.ceil(left / 60_000))} min`;
}

export class CupClient {
  private dialog = el('dialog', '', 'duel-dialog paddock cup-dialog');
  private panel = el('section', '', 'paddock-panel');
  private title = el('h2');
  private line = el('p', '', 'paddock-line');
  private body = el('div', '', 'paddock-body');
  private actions = el('div', '', 'paddock-actions');
  private status = el('p', '', 'paddock-status');
  private art = el('img');
  private screenKey = '';
  private cup?: CupView;
  private tokens = loadTokens();
  private closed = false;
  private base = duelEndpoint ? new URL(duelEndpoint) : undefined;

  constructor(private hooks: CupHooks) {
    if (this.base) this.base.protocol = this.base.protocol === 'wss:' ? 'https:' : this.base.protocol === 'ws:' ? 'http:' : this.base.protocol;
    const art = el('div', '', 'paddock-art'); art.setAttribute('aria-hidden', 'true'); this.art.alt = '';
    this.art.addEventListener('load', () => art.classList.add('loaded')); art.append(this.art);
    this.status.setAttribute('role', 'status');
    const home = button('Home', () => this.leave());
    home.className = 'quiet-button home-link paddock-home';
    home.setAttribute('aria-label', 'Home');
    home.innerHTML = homeButtonContent;
    const head = el('header', '', 'paddock-head'); head.append(home, el('span', CUP_TITLE, 'paddock-kicker'), this.title, this.line);
    this.panel.append(head, this.body, this.actions, this.status);
    this.dialog.append(art, this.panel);
    this.dialog.addEventListener('cancel', e => e.preventDefault());
    document.body.append(this.dialog);
    if (import.meta.env.DEV) (window as unknown as { __roadsterCup?: CupClient }).__roadsterCup = this;
  }
  get open() { return this.dialog.open; }

  private show(key: string, title: string, line = '', circuit?: string, framed = false) {
    if (key !== this.screenKey || !this.dialog.open) { pressTracker.nextScreen(); this.screenKey = key; this.status.textContent = ''; }
    this.dialog.dataset.screen = key;
    this.title.textContent = title; this.line.textContent = line;
    // Create, join and the cup's home use the Race Setup frame; short messages keep the plain layout.
    this.panel.toggleAttribute('data-setup', framed); this.body.classList.toggle('setup-scroll', framed); this.actions.classList.toggle('setup-footer', framed);
    const art = circuit ? this.hooks.circuits.find(c => c.id === circuit)?.art : this.hooks.circuits[0]?.art;
    if (art && this.art.getAttribute('src') !== art) { this.art.parentElement!.classList.remove('loaded'); this.art.src = art; }
    this.body.replaceChildren(); this.actions.replaceChildren();
    this.body.scrollTop = 0;
    if (!this.dialog.open) this.dialog.showModal();
  }
  private hide() { if (this.dialog.open) this.dialog.close(); this.screenKey = ''; }

  private async api<T>(method: 'GET' | 'POST', path: string, body?: unknown): Promise<T> {
    if (!this.base) throw new CupFailure('storage-unavailable');
    let response: Response;
    try { response = await fetch(new URL(path, this.base), { method, cache: 'no-store', headers: body ? { 'Content-Type': 'application/json' } : undefined, body: body ? JSON.stringify(body) : undefined }); }
    catch { throw new CupFailure('network'); }
    const data = await response.json().catch(() => ({})) as { error?: CupErrorReason };
    if (!response.ok) throw new CupFailure(data.error && data.error in CUP_ERROR_TEXT ? data.error : 'storage-unavailable');
    return data as T;
  }
  private setAddress(id: string | null) {
    const url = new URL(location.href);
    if (id) url.searchParams.set('cup', id); else url.searchParams.delete('cup');
    history.replaceState(null, '', url);
  }

  /** Opens the cup in the address (or `id`), or the create screen. */
  async openCup(id?: string) {
    this.closed = false;
    const requested = id ?? new URL(location.href).searchParams.get('cup') ?? '';
    const code = requested ? normalizeCupCode(requested) ?? '' : '';
    if (requested && !code) {
      this.show('error', CUP_TITLE, 'Enter a cup code like TIGER7.');
      this.actions.append(button('Enter a different code', () => void this.openCup(''), true));
      return;
    }
    if (!code) {
      // The room server says whether it keeps cups (it needs its storage configured).
      this.show('loading', CUP_TITLE, 'Checking the cup server…');
      let available = false;
      try { const health = await (await fetch(new URL('/health', this.base ?? location.href), { cache: 'no-store' })).json() as { cup?: number | null }; available = health.cup === CUP_PROTOCOL; } catch { /* Unreachable: say so below. */ }
      if (this.closed) return;
      if (!available) { this.show('unavailable', CUP_TITLE, 'Speed Cup is not available right now. Private Races still work.'); this.actions.append(button('Try again', () => void this.openCup(), true)); return; }
      return this.createScreen();
    }
    id = code;
    this.show('loading', CUP_TITLE, 'Loading the cup…');
    try {
      const cup = await this.findCup(id);
      if (!this.closed) this.showCup(cup);
    } catch (e) {
      if (this.closed) return;
      this.show('error', CUP_TITLE, describe(e));
      this.actions.append(button('Try again', () => void this.openCup(id), true), button('Enter a different code', () => void this.openCup('')));
    }
  }

  private findCup(id: string) {
    const token = this.tokens[id]?.token;
    return this.api<CupView>('GET', `/cup/${encodeURIComponent(id)}${token ? `?token=${encodeURIComponent(token)}` : ''}`);
  }

  private showCup(cup: CupView) {
    this.cup = cup;
    this.setAddress(cup.id);
    if (this.cup.protocol !== CUP_PROTOCOL) { this.show('error', this.cup.name, 'This cup needs a newer version of the game. Reload to update.'); this.actions.append(button('Reload game', () => location.reload(), true)); return; }
    if (this.tokens[this.cup.id]) this.cupScreen(); else this.joinScreen();
  }

  /** The driver card (name and paint swatches), as on Race Setup. */
  private driverFields() {
    const card = fromMarkup(driverCardMarkup(this.hooks.driver, this.hooks.finishes));
    const wired = wireDriverCard(card, this.hooks.finishes);
    const read = () => { const driver = { name: cleanDriverName(wired.name.value, 0), paint: wired.paint() }; this.hooks.driver = driver; this.hooks.saveDriver(driver); return driver; };
    return { card, read };
  }
  /** "01 / TITLE" section with its content. */
  private section(number: number, title: string, hint: string, ...content: Node[]) {
    const s = el('section', '', 'setup-section'); s.append(fromMarkup(setupLabel(number, title, hint)), ...content); return s;
  }
  /** The frame's footer has a summary on the left and cup actions on the right. */
  private footer(name: string, detail: string, ...buttons: HTMLButtonElement[]) {
    const summary = el('div', '', 'setup-summary'); summary.append(el('strong', name.toUpperCase()), el('span', detail));
    const wrap = el('div', '', 'panel-actions');
    wrap.append(...buttons);
    this.actions.replaceChildren(summary, wrap);
    return summary;
  }
  private columns(main: Node[], side: Node[]) {
    const columns = el('div', '', 'setup-columns'), a = el('div', '', 'setup-main'), b = el('div', '', 'setup-side');
    a.append(...main); b.append(...side); columns.append(a, b); return columns;
  }

  private createScreen() {
    this.show('create', CUP_TITLE, 'Three circuits, one counted run each, before the deadline. Share the link with your group.', undefined, true);
    const driver = this.driverFields();
    const all = this.hooks.circuits.map(c => c.id);
    const picked = all.slice(0, CUP_CIRCUITS);
    let laps = DEFAULT_CUP_LAPS, days: number = CUP_DEADLINE_DAYS.includes(3) ? 3 : CUP_DEADLINE_DAYS[0], drawSeconds: number = CUP_DEFAULT_DRAW_SECONDS;
    const cupName = el('input', '', 'driver-name-input'); cupName.setAttribute('aria-label', 'Cup name'); cupName.maxLength = 24; cupName.placeholder = 'Cup name'; cupName.value = `${this.hooks.driver.name}'s cup`.slice(0, 24);
    const picker = fromMarkup(circuitPickerMarkup(all, picked, 'Cup circuits'));
    const lapsGroup = fromMarkup(lapButtonsMarkup(laps, CUP_MAX_LAPS, 'Laps'));
    const daysGroup = fromMarkup(segmentedMarkup(CUP_DEADLINE_DAYS.map(d => ({ value: String(d), label: `${d} day${d === 1 ? '' : 's'}` })), String(days), 'Deadline'));
    const drawGroup = fromMarkup(segmentedMarkup(CUP_DRAW_SECONDS.map(s => ({ value: String(s), label: `${s} s` })), String(drawSeconds), 'Drawing time'));
    let summary: HTMLElement | undefined;
    const refresh = () => {
      // Pressed cards show their race order (1–3).
      picker.querySelectorAll<HTMLElement>('[data-pick]').forEach(card => {
        const at = picked.indexOf(card.dataset.pick!); card.setAttribute('aria-pressed', String(at >= 0));
        let badge = card.querySelector<HTMLElement>('.circuit-order');
        if (at < 0) { badge?.remove(); return; }
        if (!badge) { badge = el('span', '', 'circuit-order'); badge.setAttribute('aria-hidden', 'true'); card.querySelector('.circuit-visual')!.append(badge); }
        badge.textContent = String(at + 1);
      });
      if (summary) {
        summary.firstElementChild!.textContent = (cupName.value.trim() || CUP_TITLE).toUpperCase();
        summary.lastElementChild!.textContent = `${picked.length} of ${CUP_CIRCUITS} circuits · ${lapsText(laps)} · ${days} day${days === 1 ? '' : 's'} · ${drawSeconds} s draw`;
      }
    };
    picker.addEventListener('click', e => {
      const card = (e.target as Element).closest<HTMLElement>('[data-pick]'); if (!card) return;
      const id = card.dataset.pick!, at = picked.indexOf(id);
      // Tap to add (in race order) or remove; a fourth tap replaces the last circuit.
      if (at >= 0) picked.splice(at, 1); else if (picked.length < CUP_CIRCUITS) picked.push(id); else picked[CUP_CIRCUITS - 1] = id;
      this.status.textContent = ''; refresh();
    });
    lapsGroup.addEventListener('click', e => { const b = (e.target as Element).closest<HTMLElement>('[data-laps]'); if (!b) return; laps = Number(b.dataset.laps); pressOne(lapsGroup, 'data-laps', String(laps)); refresh(); });
    daysGroup.addEventListener('click', e => { const b = (e.target as Element).closest<HTMLElement>('[data-choice]'); if (!b || b.closest('[aria-label="Drawing time"]')) return; days = Number(b.dataset.choice); pressOne(daysGroup, 'data-choice', String(days)); refresh(); });
    drawGroup.addEventListener('click', e => { const b = (e.target as Element).closest<HTMLElement>('[data-choice]'); if (!b) return; drawSeconds = Number(b.dataset.choice); pressOne(drawGroup, 'data-choice', String(drawSeconds)); refresh(); });
    cupName.addEventListener('input', refresh);
    this.body.hidden = false;
    this.body.append(this.joinForm(), this.columns(
      [this.section(1, 'CIRCUITS', 'Pick three, in race order', picker)],
      [this.section(2, 'CUP NAME', 'Shown to everyone who joins', cupName), this.section(3, 'RACE DISTANCE', 'Laps on every circuit', lapsGroup),
        this.section(4, 'DEADLINE', 'Counted runs close after', daysGroup), this.section(5, 'DRAWING TIME', 'Seconds to draw each circuit', drawGroup),
        this.section(6, 'DRIVER & PAINT', 'Your name in the standings', driver.card)],
    ));
    const create = button('Create cup', async () => {
      if (new Set(picked).size !== CUP_CIRCUITS) { this.status.textContent = 'Choose three different circuits.'; return; }
      create.disabled = true; this.status.textContent = 'Creating the cup…';
      try {
        const made = await this.api<{ cup: CupView; player: string; token: string }>('POST', '/cup', { name: cupName.value, circuits: [...picked], laps, deadlineDays: days, drawSeconds, driver: driver.read() });
        this.tokens[made.cup.id] = { player: made.player, token: made.token }; saveTokens(this.tokens);
        if (!this.closed && create.isConnected) this.showCup(made.cup);
      } catch (e) { if (!this.closed && create.isConnected) { create.disabled = false; this.status.textContent = describe(e); } }
    }, true);
    create.insertAdjacentHTML('beforeend', ' ' + chevron);
    summary = this.footer('', '', create);
    refresh();
  }

  private joinForm() {
    const form = el('form', '', 'cup-join paddock-join');
    const row = el('div', '', 'room-code-row');
    const code = el('input', '', 'driver-name-input room-code-input');
    code.setAttribute('aria-label', 'Cup code');
    code.setAttribute('aria-describedby', 'cup-join-error');
    code.setAttribute('enterkeyhint', 'go');
    code.placeholder = 'TIGER7';
    code.autocapitalize = 'characters';
    code.autocomplete = 'off';
    code.spellcheck = false;
    code.maxLength = 12;
    const join = el('button', 'Join', 'secondary-button');
    join.type = 'submit';
    code.addEventListener('keydown', event => {
      if (event.key !== 'Enter') return;
      event.preventDefault();
      if (!event.repeat && !join.disabled) form.requestSubmit(join);
    });
    const problem = el('p', '', 'cup-join-error');
    problem.id = 'cup-join-error';
    problem.setAttribute('role', 'alert');
    code.addEventListener('input', () => {
      code.removeAttribute('aria-invalid');
      problem.textContent = '';
    });
    form.addEventListener('submit', async event => {
      event.preventDefault();
      if (join.disabled) return;
      const id = normalizeCupCode(code.value);
      if (!id) {
        code.setAttribute('aria-invalid', 'true');
        problem.textContent = 'Enter a cup code like TIGER7.';
        code.focus();
        return;
      }
      join.disabled = true;
      code.readOnly = true;
      try {
        const cup = await this.findCup(id);
        if (form.isConnected && !this.closed) this.showCup(cup);
      } catch (e) {
        if (form.isConnected && !this.closed) problem.textContent = describe(e);
      } finally {
        join.disabled = false;
        code.readOnly = false;
      }
    });
    row.append(code, join);
    form.append(row, problem);
    return form;
  }

  private joinScreen() {
    const cup = this.cup!;
    this.show('join', cup.name, `${cup.circuits.map(id => this.circuitName(id)).join(' · ')} · ${lapsText(cup.laps)} · ${untilText(cup.deadline)}`, cup.circuits[0], true);
    const driver = this.driverFields();
    const preview = fromMarkup(circuitPickerMarkup(cup.circuits, cup.circuits, 'Cup circuits'));
    preview.querySelectorAll('button').forEach(b => { b.disabled = true; });
    this.body.hidden = false;
    this.body.append(this.columns(
      [this.section(1, 'CIRCUITS', 'One counted run on each', preview), this.section(2, 'STANDINGS', `${cup.players.length} driver${cup.players.length === 1 ? '' : 's'}`, this.standingsTable(cup))],
      cup.closed ? [] : [this.section(3, 'DRIVER & PAINT', 'Your name in the standings', driver.card)],
    ));
    const detail = `${lapsText(cup.laps)} · ${untilText(cup.deadline)}`;
    if (cup.closed) { this.footer(cup.name, detail); return; }
    const join = button('Join cup', async () => {
      join.disabled = true;
      try {
        const joined = await this.api<{ cup: CupView; player: string; token: string }>('POST', `/cup/${cup.id}/join`, { driver: driver.read() });
        this.tokens[cup.id] = { player: joined.player, token: joined.token }; saveTokens(this.tokens);
        if (!this.closed && join.isConnected) this.showCup(joined.cup);
      } catch (e) { if (!this.closed && join.isConnected) { join.disabled = false; this.status.textContent = describe(e); } }
    }, true);
    join.insertAdjacentHTML('beforeend', ' ' + chevron);
    this.footer(cup.name, detail, join);
  }

  private circuitName(id: string) { return this.hooks.circuits.find(c => c.id === id)?.name ?? id; }
  private playerName(id: string) { return this.cup?.players.find(p => p.id === id)?.name ?? 'Driver'; }

  private standingsTable(cup: CupView) {
    const table = el('table', '', 'cup-standings'); table.setAttribute('aria-label', 'Standings');
    const head = el('tr'); head.append(el('th', '#'), el('th', 'Driver'), ...cup.circuits.map(id => el('th', this.circuitName(id))), el('th', 'Points'));
    const thead = el('thead'); thead.append(head);
    const tbody = el('tbody');
    let place = 0, last = '';
    cup.standings.forEach((row, i) => {
      const key = `${row.points}|${row.finished}|${row.totalTime.toFixed(3)}`; if (key !== last) { place = i + 1; last = key; }
      const tr = el('tr'); if (row.player === this.tokens[cup.id]?.player) tr.className = 'cup-you';
      tr.append(el('td', String(place)), el('td', this.playerName(row.player)), ...cup.circuits.map(id => {
        const c = row.perCircuit[id]; return el('td', c ? `${formatTime(c.time)}${c.points ? ` · ${c.points}` : ''}` : '–');
      }), el('td', String(row.points)));
      tbody.append(tr);
    });
    table.append(thead, tbody);
    // RESP-06: narrow screens scroll the table sideways inside its card instead of breaking names and times.
    const scroll = el('div', '', 'cup-standings-scroll'); scroll.append(table);
    return scroll;
  }

  /**
   * B32.5: the cup code, large and first on the cup's home, with Copy code and Share beside it, so a driver can read it
   * out or send it without scrolling (the same treatment as the Private Race room code, B32.3).
   */
  private codeBanner(cup: CupView) {
    const banner = el('div', '', 'cup-code');
    const label = el('span', 'Cup code', 'cup-code-label'), code = el('strong', cup.id, 'cup-code-value');
    code.setAttribute('aria-label', `Cup code ${cup.id.split('').join(' ')}`);
    const actions = el('div', '', 'cup-code-actions');
    actions.append(button('Copy code', async () => {
      try { await navigator.clipboard.writeText(cup.id); this.status.textContent = `Cup code ${cup.id} copied.`; }
      catch { this.status.textContent = `Cup code: ${cup.id}`; }
    }));
    const share = navigator as Navigator & { share?: (data: ShareData) => Promise<void> };
    if (!cup.closed && typeof share.share === 'function') actions.append(button('Share', async () => {
      try { await share.share!({ title: 'Roadster Race Speed Cup', text: shareText(cup), url: location.href }); } catch { /* A dismissed share sheet needs no message. */ }
    }, true));
    banner.append(label, code, actions);
    return banner;
  }

  /** The cup's home: your three circuits (race, your time, watch others) and the standings. */
  private cupScreen() {
    const cup = this.cup!, me = this.tokens[cup.id]?.player, now = Date.now();
    const detail = `${lapsText(cup.laps)} · ${untilText(cup.deadline, now)} · ${cup.players.length} driver${cup.players.length === 1 ? '' : 's'}`;
    this.show('cup', cup.name, detail, cup.circuits[0], true);
    const list = el('ul', '', 'cup-circuits');
    cup.circuits.forEach((id, index) => {
      const mine = cup.runs.find(r => r.player === me && r.circuit === id);
      const li = el('li', '', 'cup-circuit'); li.dataset.circuit = id;
      const art = this.hooks.circuits.find(c => c.id === id)?.art;
      if (art) { const img = el('img', '', 'cup-circuit-art'); img.src = art; img.alt = ''; li.append(img); }
      const order = el('span', String(index + 1), 'circuit-order'); order.setAttribute('aria-hidden', 'true'); li.append(order);
      li.append(el('strong', this.circuitName(id)));
      const draft = !mine && cup.myDrafts?.some(d => d.circuit === id);
      li.append(el('p', mine ? mine.status === 'running' ? 'Your line is locked. Record the run to see your time.' : `Your counted time: ${formatTime(mine.time)}` : draft ? 'Drawing saved. It does not count yet.' : cup.closed ? 'Not raced' : 'Not raced yet: one counted run', 'cup-circuit-status'));
      li.dataset.state = mine ? mine.status : draft ? 'draft' : 'open';
      const row = el('div', '', 'cup-circuit-actions');
      if (mine?.status === 'running') row.append(button('Record this run', () => void this.record(id), true));
      else if (draft && !cup.closed) row.append(button('Resume drawing', () => void this.resume(id), true), button('Draw again', () => void this.redraw(id)));
      else if (!mine && !cup.closed) {
        // RESP-06: the card already names the circuit; the button stays short enough for one line on a small phone.
        const race = button('Race (counts)', () => this.confirmRace(id), true); race.setAttribute('aria-label', `Race ${this.circuitName(id)} (counts)`); row.append(race);
      }
      if (mine?.status === 'done') for (const r of cup.runs.filter(r => r.circuit === id && r.player !== me && r.status === 'done'))
        row.append(button(`Watch ${this.playerName(r.player)}`, () => void this.watch(id, r.player)));
      li.append(row); list.append(li);
    });
    this.body.hidden = false;
    this.body.append(this.codeBanner(cup), this.columns(
      [this.section(1, 'YOUR CIRCUITS', 'One counted run each', list)],
      [this.section(2, 'STANDINGS', cup.closed ? 'Final results' : 'Points per circuit', this.standingsTable(cup))],
    ));
    const link = location.href, share = navigator as Navigator & { share?: (data: ShareData) => Promise<void> };
    const buttons: HTMLButtonElement[] = [button('Refresh', () => void this.openCup(cup.id))];
    if (!cup.closed) buttons.push(button('Copy link', async () => { try { await navigator.clipboard.writeText(link); this.status.textContent = 'Cup link copied.'; } catch { this.status.textContent = link; } }));
    if (typeof share.share === 'function' && !cup.closed) buttons.push(button('Share cup', async () => { try { await share.share!({ title: 'Roadster Race Speed Cup', text: shareText(cup), url: link }); } catch { /* Dismissed. */ } }, true));
    this.footer(cup.name, detail, ...buttons);
  }

  private confirmRace(circuit: string) {
    const seconds = this.cup?.drawSeconds ?? CUP_DEFAULT_DRAW_SECONDS;
    this.show('confirm', `${this.circuitName(circuit)}: counted run`, `This run counts. You have ${seconds} seconds to draw. When the countdown starts, the line is locked and there is no retry. Leaving during the race still counts. Leaving while you are still drawing does not.`, circuit);
    this.actions.append(button('Draw my line', () => this.race(circuit), true), button('Back', () => this.cupScreen()));
  }

  private counted(circuit: string): CountedRun {
    const cup = this.cup!, auth = this.tokens[cup.id];
    const lineOf = (samples: readonly DrawSample[]) => { const start = samples[0]?.time ?? 0; return samples.map(p => [p.x, p.z, Math.max(0, p.time - start)] as [number, number, number]); };
    return {
      drawSeconds: cup.drawSeconds ?? CUP_DEFAULT_DRAW_SECONDS,
      lock: async samples => {
        const line = lineOf(samples);
        try { await this.api('POST', `/cup/${cup.id}/start`, { token: auth.token, circuit, line }); }
        catch (e) { throw new Error(describe(e)); }
        return line.map(([x, z, time]) => ({ x, z, time }));
      },
      saveDraft: async samples => { if (samples.length < 2) return; try { await this.api('POST', `/cup/${cup.id}/draft`, { token: auth.token, circuit, line: lineOf(samples) }); } catch { /* Best effort. A locked run refuses this. */ } },
      clearDraft: async () => { await this.api('POST', `/cup/${cup.id}/draft/clear`, { token: auth.token, circuit }); },
      finish: async presses => {
        this.show('checking', this.circuitName(circuit), 'Checking your run…', circuit);
        try {
          const result = await this.api<{ time: number | null; cup: CupView }>('POST', `/cup/${cup.id}/finish`, { token: auth.token, circuit, presses });
          this.cup = result.cup; this.cupScreen();
          this.status.textContent = `Counted time on ${this.circuitName(circuit)}: ${formatTime(result.time)}.`;
        } catch (e) {
          this.show('checking', this.circuitName(circuit), describe(e), circuit);
          this.actions.append(button('Try again', () => void this.openCup(cup.id), true));
        }
      },
    };
  }

  private race(circuit: string, resume?: DrawSample[]) {
    this.hide();
    this.hooks.race(circuit, this.cup!.laps, this.counted(circuit), resume);
  }

  private async record(circuit: string) {
    const cup = this.cup!, auth = this.tokens[cup.id];
    this.status.textContent = 'Recording your run…';
    try {
      const result = await this.api<{ time: number | null; cup: CupView }>('POST', `/cup/${cup.id}/finish`, { token: auth.token, circuit, presses: [] });
      this.cup = result.cup; this.cupScreen();
      this.status.textContent = `Counted time on ${this.circuitName(circuit)}: ${formatTime(result.time)}.`;
    } catch (e) { this.status.textContent = describe(e); }
  }

  private async resume(circuit: string) {
    const cup = this.cup!, auth = this.tokens[cup.id];
    try {
      const draft = await this.api<{ line: [number, number, number][] }>('GET', `/cup/${cup.id}/draft?circuit=${encodeURIComponent(circuit)}&token=${encodeURIComponent(auth.token)}`);
      this.race(circuit, draft.line.map(([x, z, time]) => ({ x, z, time })));
    } catch (e) { this.status.textContent = describe(e); }
  }

  private async redraw(circuit: string) {
    try { await this.counted(circuit).clearDraft(); }
    catch (e) { this.status.textContent = describe(e); return; }
    if (this.cup) this.cup = { ...this.cup, myDrafts: (this.cup.myDrafts ?? []).filter(d => d.circuit !== circuit) };
    this.confirmRace(circuit);
  }

  private async watch(circuit: string, player: string) {
    const cup = this.cup!, auth = this.tokens[cup.id];
    try {
      const run = await this.api<{ line: [number, number, number][]; presses: CupPress[]; laps: number; time: number | null }>('GET', `/cup/${cup.id}/watch?circuit=${encodeURIComponent(circuit)}&player=${encodeURIComponent(player)}&token=${encodeURIComponent(auth.token)}`);
      this.hide();
      this.hooks.watch(circuit, run.laps, run.line.map(([x, z, time]) => ({ x, z, time })), run.presses, this.playerName(player));
    } catch (e) { this.status.textContent = describe(e); }
  }

  /** Back from a race or a replay: the cup's home with fresh standings. */
  reopen(message?: string) {
    const done = this.cup ? this.openCup(this.cup.id) : this.openCup();
    if (message) void done.then(() => { if (this.screenKey === 'cup') this.status.textContent = message; });
  }
  leave() {
    this.closed = true; this.hide(); this.setAddress(null); this.hooks.home();
  }
}
