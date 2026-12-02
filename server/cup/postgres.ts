import postgres from 'postgres';
import type { CupPress } from '../../src/cup/protocol';
import type { CupStore, StoredCup, StoredDraft, StoredPlayer, StoredRun } from './store';

/**
 * Weekend Cup storage on Postgres (Neon Free via `DATABASE_URL`, TLS required by the URL). Tables are created
 * on start if missing. Neon scales to zero when idle; the first query after a pause waits for it to wake.
 */
export class PostgresCupStore implements CupStore {
  readonly kind = 'postgres' as const;
  private sql: postgres.Sql;
  constructor(url: string) {
    this.sql = postgres(url, { max: 3, idle_timeout: 60, connect_timeout: 30, prepare: false, onnotice: () => {} });
  }
  async init() {
    await this.sql`create table if not exists cups (
      id text primary key, name text not null, circuits jsonb not null, laps int not null,
      deadline bigint not null, created bigint not null, versions jsonb not null)`;
    await this.sql`alter table cups add column if not exists draw_seconds int not null default 30`;
    await this.sql`create table if not exists cup_players (
      cup text not null references cups(id) on delete cascade, id text not null, name text not null, paint text not null,
      token_hash text not null, joined bigint not null, primary key (cup, id))`;
    await this.sql`create table if not exists cup_runs (
      cup text not null references cups(id) on delete cascade, player text not null, circuit text not null,
      line jsonb not null, started bigint not null, deadline bigint not null, status text not null,
      presses jsonb, time double precision, finished bigint, primary key (cup, player, circuit))`;
    await this.sql`create index if not exists cup_runs_running on cup_runs (deadline) where status = 'running'`;
    await this.sql`create table if not exists cup_drafts (
      cup text not null references cups(id) on delete cascade, player text not null, circuit text not null,
      line jsonb not null, updated bigint not null, primary key (cup, player, circuit))`;
  }
  async createCup(c: StoredCup) {
    await this.sql`insert into cups (id, name, circuits, laps, deadline, created, versions, draw_seconds)
      values (${c.id}, ${c.name}, ${this.sql.json(c.circuits)}, ${c.laps}, ${c.deadline}, ${c.created}, ${this.sql.json(c.versions)}, ${c.drawSeconds ?? 30})`;
  }
  async getCup(id: string) {
    const [row] = await this.sql`select * from cups where id = ${id}`;
    return row ? { id: row.id, name: row.name, circuits: row.circuits, laps: row.laps, deadline: Number(row.deadline), created: Number(row.created), drawSeconds: Number(row.draw_seconds ?? 30), versions: row.versions } as StoredCup : undefined;
  }
  async players(cup: string) {
    const rows = await this.sql`select * from cup_players where cup = ${cup} order by joined, id`;
    return rows.map(r => ({ cup: r.cup, id: r.id, name: r.name, paint: r.paint, tokenHash: r.token_hash, joined: Number(r.joined) }) as StoredPlayer);
  }
  async addPlayer(p: StoredPlayer) {
    await this.sql`insert into cup_players (cup, id, name, paint, token_hash, joined) values (${p.cup}, ${p.id}, ${p.name}, ${p.paint}, ${p.tokenHash}, ${p.joined})`;
  }
  private run(r: postgres.Row): StoredRun {
    return { cup: r.cup, player: r.player, circuit: r.circuit, line: r.line, started: Number(r.started), deadline: Number(r.deadline), status: r.status, presses: r.presses, time: r.time, finished: r.finished === null ? null : Number(r.finished) };
  }
  async runs(cup: string) { return (await this.sql`select * from cup_runs where cup = ${cup}`).map(r => this.run(r)); }
  async startRun(r: StoredRun) {
    const rows = await this.sql`insert into cup_runs (cup, player, circuit, line, started, deadline, status)
      values (${r.cup}, ${r.player}, ${r.circuit}, ${this.sql.json(r.line)}, ${r.started}, ${r.deadline}, 'running')
      on conflict do nothing returning player`;
    return rows.length === 1;
  }
  async finishRun(cup: string, player: string, circuit: string, result: { presses: CupPress[]; time: number | null; finished: number }) {
    const rows = await this.sql`update cup_runs set status = 'done', presses = ${this.sql.json(result.presses as unknown as postgres.JSONValue)}, time = ${result.time}, finished = ${result.finished}
      where cup = ${cup} and player = ${player} and circuit = ${circuit} and status = 'running' returning player`;
    return rows.length === 1;
  }
  async overdueRuns(now: number) { return (await this.sql`select * from cup_runs where status = 'running' and deadline <= ${now} limit 20`).map(r => this.run(r)); }
  private draftRow(r: postgres.Row): StoredDraft {
    return { cup: r.cup, player: r.player, circuit: r.circuit, line: r.line, updated: Number(r.updated) };
  }
  async saveDraft(d: StoredDraft) {
    const line = this.sql.json(d.line as unknown as postgres.JSONValue);
    await this.sql`insert into cup_drafts (cup, player, circuit, line, updated)
      values (${d.cup}, ${d.player}, ${d.circuit}, ${line}, ${d.updated})
      on conflict (cup, player, circuit) do update set line = excluded.line, updated = excluded.updated`;
  }
  async clearDraft(cup: string, player: string, circuit: string) {
    await this.sql`delete from cup_drafts where cup = ${cup} and player = ${player} and circuit = ${circuit}`;
  }
  async getDraft(cup: string, player: string, circuit: string) {
    const [row] = await this.sql`select * from cup_drafts where cup = ${cup} and player = ${player} and circuit = ${circuit}`;
    return row ? this.draftRow(row) : undefined;
  }
  async drafts(cup: string, player?: string) {
    const rows = player === undefined
      ? await this.sql`select * from cup_drafts where cup = ${cup}`
      : await this.sql`select * from cup_drafts where cup = ${cup} and player = ${player}`;
    return rows.map(r => this.draftRow(r));
  }
  async purge(before: number) { return (await this.sql`delete from cups where deadline < ${before} returning id`).length; }
  async close() { await this.sql.end({ timeout: 5 }); }
}
