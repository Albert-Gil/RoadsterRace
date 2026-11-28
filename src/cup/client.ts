import { pressTracker } from '../input/press-guard';
import { duelEndpoint } from '../duels/seat';
import { cleanDriverName } from '../presentation/race-settings';
import type { DrawSample } from '../core/types';
import { CUP_DEADLINE_DAYS, CUP_ERROR_TEXT, CUP_MAX_LAPS, CUP_PROTOCOL, type CupErrorReason, type CupPress, type CupView } from './protocol';

/**
 * Weekend Cup screens (plan step 6.3). Create and share a cup, join from its link, race one counted run per
 * circuit, see the standings, and watch another driver's run after your own on that circuit (re-simulated
 * locally). The room server's /cup API keeps the cup; this device keeps its driver token per cup.
 */
export interface CupHooks {
  driver: { name: string; paint: string };
  finishes: readonly { id: string; name: string; color: string }[];
  circuits: readonly { id: string; name: string; art?: string }[];
  saveDriver(driver: { name: string; paint: string }): void;
  /** Starts the counted draw-and-race. `lock` sends the line as the countdown starts; `finish` sends the presses. */
  race(circuit: string, laps: number, run: CountedRun): void;
  /** Replays another driver's counted run locally. */
  watch(circuit: string, laps: number, line: DrawSample[], presses: readonly CupPress[], name: string): void;
  home(): void;
}
export interface CountedRun {
  /** Locks the line (the attempt). Resolves with the samples the server holds, or rejects with a message. */
  lock(samples: readonly DrawSample[]): Promise<DrawSample[]>;
  finish(presses: readonly CupPress[]): Promise<void>;
}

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
    const head = el('header', '', 'paddock-head'); head.append(el('span', 'Weekend Cup', 'paddock-kicker'), this.title, this.line);
    this.panel.append(head, this.body, this.actions, this.status);
    this.dialog.append(art, this.panel);
    this.dialog.addEventListener('cancel', e => e.preventDefault());
    document.body.append(this.dialog);
    if (import.meta.env.DEV) (window as unknown as { __roadsterCup?: CupClient }).__roadsterCup = this;
  }
  get open() { return this.dialog.open; }

  private show(key: string, title: string, line = '', circuit?: string) {
    if (key !== this.screenKey || !this.dialog.open) { pressTracker.nextScreen(); this.screenKey = key; this.status.textContent = ''; }
    this.title.textContent = title; this.line.textContent = line;
    const art = circuit ? this.hooks.circuits.find(c => c.id === circuit)?.art : this.hooks.circuits[0]?.art;
    if (art && this.art.getAttribute('src') !== art) { this.art.parentElement!.classList.remove('loaded'); this.art.src = art; }
    this.body.replaceChildren(); this.actions.replaceChildren();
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
  async openCup(id = new URL(location.href).searchParams.get('cup')?.toUpperCase() ?? '') {
    this.closed = false;
    if (!id) {
      // The room server says whether it keeps cups (it needs its storage configured).
      this.show('loading', 'Weekend Cup', 'Checking the cup server…');
      this.actions.append(button('Home', () => this.leave()));
      let available = false;
      try { const health = await (await fetch(new URL('/health', this.base ?? location.href), { cache: 'no-store' })).json() as { cup?: number | null }; available = health.cup === CUP_PROTOCOL; } catch { /* Unreachable: say so below. */ }
      if (this.closed) return;
      if (!available) { this.show('unavailable', 'Weekend Cup', 'The Weekend Cup is not available right now. Private Duels still work.'); this.actions.append(button('Try again', () => void this.openCup(), true), button('Home', () => this.leave())); return; }
      return this.createScreen();
    }
    this.show('loading', 'Weekend Cup', 'Loading the cup…');
    this.actions.append(button('Home', () => this.leave()));
    try { this.cup = await this.api<CupView>('GET', `/cup/${encodeURIComponent(id)}`); }
    catch (e) { if (this.closed) return; this.show('error', 'Weekend Cup', describe(e)); this.actions.append(button('Try again', () => void this.openCup(id), true), button('Home', () => this.leave())); return; }
    if (this.closed) return;
    this.setAddress(this.cup.id);
    if (this.cup.protocol !== CUP_PROTOCOL) { this.show('error', this.cup.name, 'This cup needs a newer version of the game. Reload to update.'); this.actions.append(button('Reload game', () => location.reload(), true), button('Home', () => this.leave())); return; }
    if (this.tokens[this.cup.id]) this.cupScreen(); else this.joinScreen();
  }

  private driverFields() {
    const nameLabel = el('label', 'Driver name'), name = el('input'); name.value = this.hooks.driver.name; name.maxLength = 18; nameLabel.append(name);
    const paintLabel = el('label', 'Car color'), paint = el('select'); paint.setAttribute('aria-label', 'Car color');
    for (const f of this.hooks.finishes) paint.add(new Option(f.name, f.id));
    paint.value = this.hooks.driver.paint; paintLabel.append(paint);
    const group = el('div', '', 'paddock-group'); group.append(nameLabel, paintLabel);
    const read = () => { const driver = { name: cleanDriverName(name.value, 0), paint: paint.value }; this.hooks.driver = driver; this.hooks.saveDriver(driver); return driver; };
    return { group, read };
  }

  private createScreen() {
    this.show('create', 'Weekend Cup', 'Three circuits, one counted run each, before the deadline. Share the link with your group.');
    const driver = this.driverFields();
    const cupName = el('input'); cupName.setAttribute('aria-label', 'Cup name'); cupName.maxLength = 24; cupName.placeholder = 'Cup name'; cupName.value = `${this.hooks.driver.name}'s cup`.slice(0, 24);
    const pickers = [0, 1, 2].map(i => { const s = el('select'); s.setAttribute('aria-label', `Circuit ${i + 1}`); for (const c of this.hooks.circuits) s.add(new Option(c.name, c.id)); s.value = this.hooks.circuits[i]?.id ?? ''; return s; });
    const laps = el('select'); laps.setAttribute('aria-label', 'Laps'); for (let i = 1; i <= CUP_MAX_LAPS; i++) laps.add(new Option(`${i} lap${i === 1 ? '' : 's'}`, String(i)));
    const days = el('select'); days.setAttribute('aria-label', 'Deadline'); for (const d of CUP_DEADLINE_DAYS) days.add(new Option(`${d} day${d === 1 ? '' : 's'}`, String(d))); days.value = '3';
    const group = el('div', '', 'paddock-group'); group.append(el('h3', 'New cup'), cupName, ...pickers, laps, days);
    const code = el('input'); code.setAttribute('aria-label', 'Cup code'); code.placeholder = 'Cup code from a link'; code.autocapitalize = 'characters'; code.maxLength = 10;
    const joinGroup = el('div', '', 'paddock-group'); joinGroup.append(el('h3', 'Have a cup code?'), code);
    this.body.append(driver.group, group, joinGroup);
    this.body.hidden = false;
    const create = button('Create cup', async () => {
      const circuits = pickers.map(p => p.value);
      if (new Set(circuits).size !== 3) { this.status.textContent = 'Choose three different circuits.'; return; }
      create.disabled = true; this.status.textContent = 'Creating the cup…';
      try {
        const made = await this.api<{ cup: CupView; player: string; token: string }>('POST', '/cup', { name: cupName.value, circuits, laps: Number(laps.value), deadlineDays: Number(days.value), driver: driver.read() });
        this.tokens[made.cup.id] = { player: made.player, token: made.token }; saveTokens(this.tokens);
        this.cup = made.cup; this.setAddress(made.cup.id); this.cupScreen();
      } catch (e) { create.disabled = false; this.status.textContent = describe(e); }
    }, true);
    this.actions.append(create, button('Open cup', () => { const id = code.value.trim().toUpperCase(); if (id) void this.openCup(id); else this.status.textContent = 'Enter the code from the cup link.'; }), button('Home', () => this.leave()));
  }

  private joinScreen() {
    const cup = this.cup!;
    this.show('join', cup.name, `${cup.circuits.map(id => this.circuitName(id)).join(' · ')} · ${cup.laps} lap${cup.laps === 1 ? '' : 's'} · ${untilText(cup.deadline)}`, cup.circuits[0]);
    const driver = this.driverFields();
    this.body.hidden = false; this.body.append(driver.group, this.standingsTable(cup));
    if (cup.closed) { this.actions.append(button('Home', () => this.leave())); return; }
    const join = button('Join cup', async () => {
      join.disabled = true;
      try {
        const joined = await this.api<{ cup: CupView; player: string; token: string }>('POST', `/cup/${cup.id}/join`, { driver: driver.read() });
        this.tokens[cup.id] = { player: joined.player, token: joined.token }; saveTokens(this.tokens);
        this.cup = joined.cup; this.cupScreen();
      } catch (e) { join.disabled = false; this.status.textContent = describe(e); }
    }, true);
    this.actions.append(join, button('Home', () => this.leave()));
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
    return table;
  }

  /** The cup's home: your three circuits (race, your time, watch others) and the standings. */
  private cupScreen() {
    const cup = this.cup!, me = this.tokens[cup.id]?.player, now = Date.now();
    this.show('cup', cup.name, `${cup.laps} lap${cup.laps === 1 ? '' : 's'} · ${untilText(cup.deadline, now)} · ${cup.players.length} driver${cup.players.length === 1 ? '' : 's'}`, cup.circuits[0]);
    const list = el('ul', '', 'cup-circuits');
    for (const id of cup.circuits) {
      const mine = cup.runs.find(r => r.player === me && r.circuit === id);
      const li = el('li', '', 'cup-circuit'); li.dataset.circuit = id;
      const art = this.hooks.circuits.find(c => c.id === id)?.art;
      if (art) { const img = el('img', '', 'cup-circuit-art'); img.src = art; img.alt = ''; li.append(img); }
      li.append(el('strong', this.circuitName(id)));
      li.append(el('p', mine ? mine.status === 'running' ? 'Counted run in progress' : `Your counted time: ${formatTime(mine.time)}` : cup.closed ? 'Not raced' : 'Not raced yet: one counted run', 'cup-circuit-status'));
      const row = el('div', '', 'cup-circuit-actions');
      if (!mine && !cup.closed) row.append(button(`Race ${this.circuitName(id)} (counts)`, () => this.confirmRace(id), true));
      if (mine?.status === 'done') for (const r of cup.runs.filter(r => r.circuit === id && r.player !== me && r.status === 'done'))
        row.append(button(`Watch ${this.playerName(r.player)}`, () => void this.watch(id, r.player)));
      li.append(row); list.append(li);
    }
    this.body.hidden = false; this.body.append(list, this.standingsTable(cup));
    const link = location.href, share = navigator as Navigator & { share?: (data: ShareData) => Promise<void> };
    if (typeof share.share === 'function' && !cup.closed) this.actions.append(button('Share cup', async () => { try { await share.share!({ title: 'Roadster Race Weekend Cup', text: `Join my Weekend Cup: ${cup.name}`, url: link }); } catch { /* Dismissed. */ } }, true));
    if (!cup.closed) this.actions.append(button('Copy link', async () => { try { await navigator.clipboard.writeText(link); this.status.textContent = 'Cup link copied.'; } catch { this.status.textContent = link; } }));
    this.actions.append(button('Refresh', () => void this.openCup(cup.id)), button('Home', () => this.leave()));
  }

  private confirmRace(circuit: string) {
    this.show('confirm', `${this.circuitName(circuit)}: counted run`, 'This run counts. Draw your line; when the countdown starts, the line is locked and there is no retry. Leaving during the race still counts.', circuit);
    this.actions.append(button('Draw my line', () => this.race(circuit), true), button('Back', () => this.cupScreen()));
  }

  private race(circuit: string) {
    const cup = this.cup!, auth = this.tokens[cup.id];
    let locked: DrawSample[] | undefined;
    this.hide();
    this.hooks.race(circuit, cup.laps, {
      lock: async samples => {
        const start = samples[0]?.time ?? 0;
        const line = samples.map(p => [p.x, p.z, p.time - start] as [number, number, number]);
        try { await this.api('POST', `/cup/${cup.id}/start`, { token: auth.token, circuit, line }); }
        catch (e) { throw new Error(describe(e)); }
        locked = line.map(([x, z, time]) => ({ x, z, time }));
        return locked;
      },
      finish: async presses => {
        this.show('checking', this.circuitName(circuit), 'Checking your run…', circuit);
        try {
          const result = await this.api<{ time: number | null; cup: CupView }>('POST', `/cup/${cup.id}/finish`, { token: auth.token, circuit, presses });
          this.cup = result.cup; this.cupScreen();
          this.status.textContent = `Counted time on ${this.circuitName(circuit)}: ${formatTime(result.time)}.`;
        } catch (e) {
          this.show('checking', this.circuitName(circuit), describe(e), circuit);
          this.actions.append(button('Try again', () => void this.openCup(cup.id), true), button('Home', () => this.leave()));
        }
      },
    });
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
  reopen() { if (this.cup) void this.openCup(this.cup.id); else void this.openCup(); }
  leave() {
    this.closed = true; this.hide(); this.setAddress(null); this.hooks.home();
  }
}
