import type { RadioGrant, RadioState } from './protocol';

export interface RadioMediaEvents {
  peers(seats: readonly string[], unmuted: readonly string[]): void;
  speakers(seats: readonly string[]): void;
  playback(blocked: boolean): void;
  reconnecting(active: boolean): void;
  disconnected(): void;
  micEnded(): void;
}
export interface RadioMedia {
  connect(grant: RadioGrant): Promise<void>;
  captureMic(): Promise<boolean>;
  publishMic(): Promise<boolean>;
  stopMic(): void;
  deafen(enabled: boolean): void;
  volume(seat: string, value: number): void;
  unlockAudio(): Promise<void>;
  close(): void;
}
type LoadMedia = () => Promise<{ createRadioMedia(events: RadioMediaEvents): RadioMedia }>;
type Send = (type: 'voice-join' | 'voice-leave' | 'voice-mic' | 'voice-mute', payload: object) => void;
export interface RadioView {
  state: 'idle' | 'joining' | 'joined' | 'reconnecting';
  mic: 'off' | 'starting' | 'on';
  deafened: boolean;
  audioBlocked: boolean;
  peers: readonly string[];
  unmuted: readonly string[];
  speakers: readonly string[];
  notice: string;
}
interface Session {
  generation: string;
  request: number;
  grantConsumed: boolean;
  mediaReady: ReturnType<LoadMedia>;
  media?: RadioMedia;
  timer?: ReturnType<typeof setTimeout>;
  retry?: ReturnType<typeof setTimeout>;
  retries: number;
  micTimer?: ReturnType<typeof setTimeout>;
  micAttempt: number;
  awaitingMic: boolean;
}

/** Joins each allowed phase with a fresh listen-only grant, then restores the driver's mic choice. */
export class RoadsterRadio {
  private generation?: string;
  private request = 0;
  private micAttempt = 0;
  private micPreferred = false;
  private session?: Session;
  private view: RadioView = this.idle();
  private volumes = new Map<string, number>();

  constructor(private readonly send: Send, private readonly changed: (view?: RadioView) => void,
    private readonly loadMedia: LoadMedia = () => import('./radio-media'),
    private readonly micPreferenceChanged: (enabled: boolean) => void = () => {}) {}

  /** Load the verified seat's preference before offering Radio. */
  restoreMicPreference(enabled: boolean) { this.micPreferred = enabled; }

  get status() { return this.generation ? this.view : undefined; }

  offer(generation?: string) {
    if (generation === this.generation) return;
    this.generation = generation;
    this.stop(false);
    this.join();
  }

  join() {
    const generation = this.generation;
    if (!generation || this.session) return;
    // Fetch the SDK while the game server is issuing the listen-only grant.
    const mediaReady = this.loadMedia();
    void mediaReady.catch(() => {});
    const session: Session = { generation, request: ++this.request, grantConsumed: false, mediaReady, retries: 0, micAttempt: 0, awaitingMic: false };
    this.session = session;
    this.update({ state: 'joining', notice: '' });
    session.timer = setTimeout(() => { if (this.session === session) this.stop(true, 'Could not join Radio. Try again.'); }, 20_000);
    this.send('voice-join', { generation, request: session.request });
  }

  async grant(grant: RadioGrant) {
    const session = this.session;
    if (!session || session.grantConsumed || session.generation !== grant.generation || session.request !== grant.request || this.view.state !== 'joining') return;
    // Mark this grant consumed before waiting for the SDK chunk.
    session.grantConsumed = true;
    clearTimeout(session.retry);
    const current = () => this.session === session;
    try {
      const { createRadioMedia } = await session.mediaReady;
      if (!current()) return;
      const media = session.media = createRadioMedia({
        peers: (peers, unmuted) => { if (current()) this.update({ peers, unmuted }); },
        speakers: speakers => { if (current()) this.update({ speakers }); },
        playback: audioBlocked => { if (current()) this.update({ audioBlocked }); },
        disconnected: () => { if (current()) this.stop(true, 'Radio disconnected.'); },
        micEnded: () => { if (current()) this.mute(session, true, 'Microphone disconnected.'); },
        reconnecting: reconnecting => {
          if (!current()) return;
          if (reconnecting) { this.mute(session, true); this.update({ state: 'reconnecting', speakers: [] }); }
          else this.joined(session);
        },
      });
      for (const [seat, volume] of this.volumes) media.volume(seat, volume);
      await media.connect(grant);
      if (!current()) return;
      clearTimeout(session.timer);
      this.joined(session);
    } catch { if (current()) this.stop(true, 'Could not join Radio. Try again.'); }
  }

  state(message: RadioState) {
    const session = this.session;
    if (!session || session.generation !== message.generation) return;
    if (message.kind === 'closed') { this.stop(false); return; }
    if (message.kind === 'unavailable') {
      if (message.request !== undefined && session.request !== message.request) return;
      if (this.view.state === 'joining' && message.request !== undefined && !session.grantConsumed && session.retries < 2) {
        // An immediate return from the background can beat removal of the previous connection.
        session.retry ??= setTimeout(() => {
          session.retry = undefined;
          session.retries++;
          this.send('voice-join', { generation: session.generation, request: session.request });
        }, 750);
      } else if (this.view.state === 'joining') this.stop(false, 'Radio unavailable.');
      else this.mute(session, false, 'Radio unavailable.');
      return;
    }
    if (message.enabled === false) { this.preferMic(false); this.mute(session, false); return; }
    if (this.view.state === 'joined' && session.awaitingMic && message.attempt === session.micAttempt) {
      session.awaitingMic = false;
      void this.publishMic(session, session.micAttempt);
    }
  }

  toggleMic() {
    const session = this.session;
    if (!session?.media || this.view.state !== 'joined') return;
    if (this.view.mic !== 'off') {
      this.preferMic(false);
      this.mute(session, true);
      return;
    }
    if (this.view.audioBlocked) this.unmutePlayback();
    this.startMic(session);
  }

  private joined(session: Session) {
    this.update({ state: 'joined' });
    if (this.micPreferred && this.view.mic === 'off') void this.restoreMic(session);
  }

  private async restoreMic(session: Session) {
    const attempt = ++this.micAttempt;
    let permission: PermissionStatus | undefined;
    try {
      permission = await globalThis.navigator?.permissions?.query({ name: 'microphone' as PermissionName });
    } catch {
      // Some browsers cannot query microphone permissions. Leave capture to the Mic button.
      return;
    }
    if (permission?.state !== 'granted' || this.session !== session || this.micAttempt !== attempt ||
        !this.micPreferred || this.view.state !== 'joined' || this.view.mic !== 'off') return;
    this.startMic(session);
  }

  private startMic(session: Session) {
    const attempt = session.micAttempt = ++this.micAttempt;
    this.update({ mic: 'starting', notice: '' });
    void this.captureMic(session, attempt);
  }

  private preferMic(enabled: boolean) {
    if (enabled === this.micPreferred) return;
    this.micPreferred = enabled;
    this.micPreferenceChanged(enabled);
  }

  toggleDeafen() {
    const media = this.session?.media;
    if (!media) return;
    const deafened = !this.view.deafened;
    media.deafen(deafened);
    this.update({ deafened });
  }

  changeVolume(seat: string, volume: number) {
    if (!this.view.peers.includes(seat) || !Number.isFinite(volume)) return;
    const value = Math.min(1, Math.max(0, volume));
    this.volumes.set(seat, value);
    this.session?.media?.volume(seat, value);
  }
  volume(seat: string) { return this.volumes.get(seat) ?? 1; }

  unmutePlayback() {
    const session = this.session;
    if (session?.media) void session.media.unlockAudio().catch(() => { if (this.session === session) this.update({ audioBlocked: true }); });
  }

  hostMute(target: string) { if (this.generation) this.send('voice-mute', { generation: this.generation, target }); }
  leave() { this.stop(true); }

  private idle(): RadioView { return { state: 'idle', mic: 'off', deafened: false, audioBlocked: false, peers: [], unmuted: [], speakers: [], notice: '' }; }

  private stop(notify: boolean, notice = '') {
    const session = this.session;
    this.session = undefined;
    clearTimeout(session?.timer); clearTimeout(session?.retry); clearTimeout(session?.micTimer);
    session?.media?.close();
    if (session && notify) this.send('voice-leave', { generation: session.generation });
    this.view = { ...this.idle(), notice };
    this.changed(this.status);
  }

  private update(changes: Partial<RadioView>) { this.view = { ...this.view, ...changes }; this.changed(this.status); }

  private mute(session: Session, notify: boolean, notice = '') {
    session.micAttempt = 0;
    session.awaitingMic = false;
    clearTimeout(session.micTimer);
    session.media?.stopMic();
    if (notify && this.view.mic !== 'off') this.send('voice-mic', { generation: session.generation, enabled: false });
    this.update({ mic: 'off', notice });
  }

  private async captureMic(session: Session, attempt: number) {
    try {
      const captured = await session.media!.captureMic();
      if (this.session !== session || session.micAttempt !== attempt) return;
      if (!captured) { this.preferMic(false); this.mute(session, false, 'Microphone unavailable.'); return; }
      session.awaitingMic = true;
      session.micTimer = setTimeout(() => { if (this.session === session && session.micAttempt === attempt) this.mute(session, true, 'Could not enable microphone.'); }, 8_000);
      this.send('voice-mic', { generation: session.generation, enabled: true, attempt });
    } catch {
      if (this.session !== session || session.micAttempt !== attempt) return;
      this.preferMic(false);
      this.mute(session, false, 'Microphone unavailable. Check your permissions.');
    }
  }

  private async publishMic(session: Session, attempt: number) {
    try {
      const published = await session.media!.publishMic();
      if (this.session !== session || session.micAttempt !== attempt) return;
      if (!published) { this.mute(session, true, 'Could not enable microphone.'); return; }
      clearTimeout(session.micTimer);
      this.preferMic(true);
      this.update({ mic: 'on' });
    } catch { if (this.session === session && session.micAttempt === attempt) this.mute(session, true, 'Could not enable microphone.'); }
  }
}
