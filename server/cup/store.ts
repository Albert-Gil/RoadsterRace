import type { CupPress } from '../../src/cup/protocol';

/**
 * Weekend Cup storage. Postgres (Neon Free, `DATABASE_URL`) in production; this in-memory store for tests and
 * local play. A device holds a random token per cup; only its SHA-256 hash is stored.
 */
export interface StoredCup {
  id: string; name: string; circuits: string[]; laps: number; deadline: number; created: number;
  versions: { physics: number; compiler: number; tracks: Record<string, number> };
}
export interface StoredPlayer { cup: string; id: string; name: string; paint: string; tokenHash: string; joined: number }
export interface StoredRun {
  cup: string; player: string; circuit: string;
  /** The locked line, [x, z, timeMs] samples as drawn. */
  line: [number, number, number][];
  started: number;
  /** When the server stops waiting for presses and races the line with what it received. */
  deadline: number;
  status: 'running' | 'done';
  presses: CupPress[] | null;
  time: number | null;
  finished: number | null;
}

export interface CupStore {
  readonly kind: 'memory' | 'postgres';
  init(): Promise<void>;
  createCup(cup: StoredCup): Promise<void>;
  getCup(id: string): Promise<StoredCup | undefined>;
  players(cup: string): Promise<StoredPlayer[]>;
  addPlayer(player: StoredPlayer): Promise<void>;
  runs(cup: string): Promise<StoredRun[]>;
  /** Adds a running run; false when that player already has a run on that circuit. */
  startRun(run: StoredRun): Promise<boolean>;
  /** Records a run's result once (a run already done is left as it is); true when this call recorded it. */
  finishRun(cup: string, player: string, circuit: string, result: { presses: CupPress[]; time: number | null; finished: number }): Promise<boolean>;
  /** Running runs past their deadline, any cup. */
  overdueRuns(now: number): Promise<StoredRun[]>;
  /** Deletes cups (and their players and runs) whose deadline is older than `before`. */
  purge(before: number): Promise<number>;
  close(): Promise<void>;
}

const key = (run: { cup: string; player: string; circuit: string }) => `${run.cup}|${run.player}|${run.circuit}`;

export class MemoryCupStore implements CupStore {
  readonly kind = 'memory' as const;
  private cups = new Map<string, StoredCup>();
  private people = new Map<string, StoredPlayer[]>();
  private results = new Map<string, StoredRun>();
  async init() {}
  async createCup(cup: StoredCup) { this.cups.set(cup.id, structuredClone(cup)); this.people.set(cup.id, []); }
  async getCup(id: string) { const cup = this.cups.get(id); return cup && structuredClone(cup); }
  async players(cup: string) { return structuredClone(this.people.get(cup) ?? []); }
  async addPlayer(player: StoredPlayer) { this.people.get(player.cup)?.push(structuredClone(player)); }
  async runs(cup: string) { return [...this.results.values()].filter(r => r.cup === cup).map(r => structuredClone(r)); }
  async startRun(run: StoredRun) {
    if (this.results.has(key(run))) return false;
    this.results.set(key(run), structuredClone(run)); return true;
  }
  async finishRun(cup: string, player: string, circuit: string, result: { presses: CupPress[]; time: number | null; finished: number }) {
    const run = this.results.get(key({ cup, player, circuit }));
    if (!run || run.status === 'done') return false;
    Object.assign(run, { status: 'done', presses: structuredClone(result.presses), time: result.time, finished: result.finished });
    return true;
  }
  async overdueRuns(now: number) { return [...this.results.values()].filter(r => r.status === 'running' && r.deadline <= now).map(r => structuredClone(r)); }
  async purge(before: number) {
    let n = 0;
    for (const [id, cup] of this.cups) if (cup.deadline < before) {
      this.cups.delete(id); this.people.delete(id); n++;
      for (const [k, r] of this.results) if (r.cup === id) this.results.delete(k);
    }
    return n;
  }
  async close() {}
}
