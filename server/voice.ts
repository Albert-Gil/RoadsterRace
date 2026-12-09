import { createHmac, randomBytes } from 'node:crypto';
import { radioAvailableIn, type DuelPhase, type RadioGrant, type RadioState } from '../src/duels/protocol';

const GRANT_SECONDS = 30;
const API_TIMEOUT_MS = 2_500;
const microphone = (enabled: boolean) => ({ canPublish: enabled, canSubscribe: true, canPublishData: false });

export interface VoiceProvider {
  grant(room: string, identity: string, seat: string): { url: string; token: string };
  /** False means the participant has not connected (or disconnected before the call). */
  mic(room: string, identity: string, enabled: boolean): Promise<boolean>;
  /**
   * Disconnect every connected participant in the provider room.
   * Token revocation for connected, departed and unused grants still goes through `remove`.
   */
  clear(room: string): Promise<void>;
  /** Remove a participant when present and revoke that identity's outstanding tokens. */
  remove(room: string, identity: string): Promise<void>;
}

/** Only the explicit flag and a complete Cloud project configuration enable voice. */
export function liveKitVoice(env: NodeJS.ProcessEnv = process.env, request = fetch, now = Date.now): VoiceProvider | undefined {
  if (env.VOICE_PROVIDER !== 'livekit') return;
  const key = env.LIVEKIT_API_KEY?.trim(), secret = env.LIVEKIT_API_SECRET?.trim();
  if (!key || !secret || !env.LIVEKIT_URL) return;
  let url: URL;
  try { url = new URL(env.LIVEKIT_URL); } catch { return; }
  if (!['wss:', 'https:'].includes(url.protocol) || !url.hostname.endsWith('.livekit.cloud') || url.username || url.password || url.port || url.pathname !== '/' || url.search || url.hash) return;
  const api = `https://${url.hostname}/twirp/livekit.RoomService/`;
  const endpoint = `wss://${url.hostname}`;
  const encode = (data: object) => Buffer.from(JSON.stringify(data)).toString('base64url');
  const header = encode({ alg: 'HS256', typ: 'JWT' });
  const seconds = () => Math.floor(now() / 1000);
  function sign(video: object, subject?: string, seat?: string) {
    const nbf = seconds();
    const body = encode({ iss: key, sub: subject, nbf, exp: nbf + GRANT_SECONDS, video, ...(seat ? { metadata: seat } : {}) });
    const content = `${header}.${body}`;
    return `${content}.${createHmac('sha256', secret!).update(content).digest('base64url')}`;
  }
  async function admin(method: string, room: string, data: object, video: object = { room, roomAdmin: true }) {
    const reply = await request(api + method, {
      method: 'POST', redirect: 'error', signal: AbortSignal.timeout(API_TIMEOUT_MS),
      headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${sign(video)}` },
      body: JSON.stringify({ room, ...data }),
    });
    await reply.arrayBuffer();
    return reply;
  }
  return {
    grant: (room, identity, seat) => ({ url: endpoint, token: sign({ room, roomJoin: true, ...microphone(false), canUpdateOwnMetadata: false }, identity, seat) }),
    async mic(room, identity, enabled) {
      const reply = await admin('UpdateParticipant', room, { identity, permission: {
        ...microphone(enabled), canPublishSources: enabled ? ['MICROPHONE'] : [], canUpdateMetadata: false,
      } });
      if (reply.status === 404) return false;
      if (!reply.ok) throw new Error('Voice permissions unavailable');
      return true;
    },
    async clear(room) {
      // One DeleteRoom drops every connected participant before per-identity token revocation.
      const reply = await admin('DeleteRoom', room, {}, { roomCreate: true });
      if (reply.status === 404) return;
      if (!reply.ok) throw new Error('Voice room cleanup unavailable');
    },
    async remove(room, identity) {
      // LiveKit Cloud: revoke_token_ts (int seconds) suppresses "participant does not exist" for
      // departed/unused identities while still cutting off tokens issued before the cutoff.
      const reply = await admin('RemoveParticipant', room, { identity, revoke_token_ts: seconds() + 2 });
      if (reply.status === 404) return;
      if (!reply.ok) throw new Error('Voice revocation unavailable');
    },
  };
}

interface Member {
  identity: string;
  desired: boolean;
  applied: boolean;
  micAttempt?: number;
  updating?: boolean;
  retiring?: boolean;
  removal?: Promise<boolean>;
  grant?: { value: RadioGrant; at: number };
}
interface Window { id: string; room: string; members: Map<string, Member> }
const delay = (ms: number) => new Promise<void>(resolve => { setTimeout(resolve, ms).unref(); });

/** A closed generation can never accept another request, even while its provider cleanup retries. */
export class RoomVoice {
  private allowed = false;
  private disposed = false;
  private window?: Window;
  private cleaning = false;

  constructor(private readonly code: string, private readonly provider: VoiceProvider,
    private readonly send: (seat: string, state: RadioState) => void, private readonly changed: () => void,
    private readonly wait = delay, private readonly now = Date.now) {}

  get offer() { return this.window ? { generation: this.window.id } : undefined; }

  phase(phase: DuelPhase | 'closed') {
    if (this.disposed) return;
    if (phase === 'closed') this.disposed = true;
    // One window for the whole open room (owner 2026-12-09): phase changes inside it keep every grant and mic.
    const allowed = radioAvailableIn(phase);
    if (allowed === this.allowed) return;
    this.allowed = allowed;
    this.close();
    this.open();
  }

  join(seat: string, generation: unknown): RadioGrant | undefined {
    const window = this.accept(generation);
    if (!window) return;
    const member = window.members.get(seat) ?? { identity: randomBytes(12).toString('hex'), desired: false, applied: false };
    if (member.retiring) return;
    window.members.set(seat, member);
    if (!member.grant || this.now() - member.grant.at >= (GRANT_SECONDS - 2) * 1000) {
      member.grant = { value: { ...this.provider.grant(window.room, member.identity, seat), identity: member.identity, generation: window.id }, at: this.now() };
    }
    return member.grant.value;
  }

  mic(seat: string, generation: unknown, enabled: boolean, attempt?: number) {
    const window = this.accept(generation), member = window?.members.get(seat);
    if (!window || !member || member.retiring) return;
    member.micAttempt = attempt;
    this.requestMic(window, seat, member, enabled, false);
  }

  mute(generation: unknown, target: string) {
    const window = this.accept(generation);
    if (!window) return;
    for (const [seat, member] of window.members) {
      if (!member.retiring && (target === 'all' || target === seat)) this.requestMic(window, seat, member, false);
    }
  }

  leave(seat: string, generation: unknown = this.window?.id, notify = true) {
    const window = this.accept(generation), member = window?.members.get(seat);
    if (!window || !member || member.retiring) return;
    member.retiring = true;
    if (notify) this.send(seat, { generation: window.id, kind: 'closed' });
    void this.remove(window, member).then(removed => {
      if (this.window !== window) return;
      if (removed) window.members.delete(seat);
      else this.failed();
    });
  }

  private accept(generation: unknown) { return this.window?.id === generation ? this.window : undefined; }

  private open() {
    if (!this.allowed || this.cleaning || this.window) return;
    const id = randomBytes(12).toString('hex');
    this.window = { id, room: `rr-${this.code}-${id}`, members: new Map() };
  }

  private close(kind: 'closed' | 'unavailable' = 'closed') {
    const window = this.window;
    this.window = undefined;
    if (!window?.members.size) return;
    this.cleaning = true;
    for (const [seat, member] of window.members) {
      if (!member.retiring) this.send(seat, { generation: window.id, kind });
    }
    void this.clean(window).then(() => { this.cleaning = false; this.open(); if (this.window) this.changed(); });
  }

  private failed() { this.close('unavailable'); this.changed(); }

  private remove(window: Window, member: Member) {
    return member.removal ??= this.provider.remove(window.room, member.identity).then(() => true, () => {
      member.removal = undefined;
      return false;
    });
  }

  private async clean(window: Window) {
    let remaining = [...window.members.values()], wait = 500, cleared = false;
    // After the room is gone, retry only until every grant this window issued has expired (review 2026-12-06 finding 4).
    const until = this.now() + GRANT_SECONDS * 1000;
    while (remaining.length && !(this.disposed && this.now() >= until)) {
      // Clear connected participants in one provider call before token revocation. A clear
      // failure must not block remove retries for unused or departed grants.
      if (!cleared) {
        try {
          await this.provider.clear(window.room);
          cleared = true;
        } catch { /* per-identity remove still covers connected seats */ }
      }
      const removed = await Promise.all(remaining.map(member => this.remove(window, member)));
      remaining = remaining.filter((_, i) => !removed[i]);
      if (remaining.length) { await this.wait(wait); wait = Math.min(wait * 2, 30_000); }
    }
  }

  private requestMic(window: Window, seat: string, member: Member, enabled: boolean, notifyMute = true) {
    member.desired = enabled;
    if (!enabled && notifyMute) this.send(seat, { generation: window.id, kind: 'mic', enabled: false });
    if (member.updating) return;
    if (member.desired !== member.applied) void this.updateMic(window, seat, member);
    else if (enabled) this.send(seat, { generation: window.id, kind: 'mic', enabled: true, attempt: member.micAttempt });
  }

  private async updateMic(window: Window, seat: string, member: Member) {
    member.updating = true;
    try {
      while (this.window === window && !member.retiring && member.desired !== member.applied) {
        const enabled = member.desired;
        const updated = await this.provider.mic(window.room, member.identity, enabled);
        if (this.window !== window || member.retiring) return;
        if (!updated) {
          if (member.applied) this.leave(seat, window.id);
          else { member.desired = false; this.send(seat, { generation: window.id, kind: 'unavailable' }); }
          return;
        }
        member.applied = enabled;
        if (enabled && member.desired) this.send(seat, { generation: window.id, kind: 'mic', enabled: true, attempt: member.micAttempt });
      }
    } catch { if (this.window === window && !member.retiring) this.failed(); }
    finally { member.updating = false; }
  }
}
