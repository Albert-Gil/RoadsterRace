import { createLocalAudioTrack, Room, RoomEvent, Track, TrackEvent, type LocalAudioTrack, type RemoteAudioTrack, type RemoteParticipant } from 'livekit-client';
import type { RadioMedia, RadioMediaEvents } from './radio';

/**
 * Radio now runs during races (owner 2026-12-09, lower quality allowed): mono speech at up to 24 kbps, nothing sent
 * while silent (DTX), and no redundant copies (RED), so voice stays small beside the race frames.
 */
export const RADIO_PUBLISH = { audioPreset: { maxBitrate: 24_000 }, dtx: true, red: false, forceStereo: false } as const; // LiveKit's speech preset

export function createRadioMedia(events: RadioMediaEvents): RadioMedia {
  const room = new Room({ webAudioMix: true });
  const playback = new Map<RemoteAudioTrack, { seat: string; element: HTMLMediaElement }>();
  const volumes = new Map<string, number>();
  let closed = false, deafened = false, reconnecting = false, capture = 0;
  let mic: LocalAudioTrack | undefined, cancelPermission: (() => void) | undefined;

  function updateVolume(track: RemoteAudioTrack, seat: string) {
    track.setVolume(deafened || reconnecting ? 0 : volumes.get(seat) ?? 1);
  }
  function refreshVolume() {
    for (const [track, { seat }] of playback) updateVolume(track, seat);
  }
  function detach(track: RemoteAudioTrack) {
    const audio = playback.get(track);
    if (!audio) return;
    audio.element.pause();
    track.detach(audio.element);
    audio.element.remove();
    playback.delete(track);
  }
  function updatePeers() {
    if (closed) return;
    const peers: string[] = [], unmuted: string[] = [];
    for (const participant of room.remoteParticipants.values()) {
      if (!participant.metadata) continue;
      peers.push(participant.metadata);
      const mic = participant.getTrackPublication(Track.Source.Microphone);
      if (mic && !mic.isMuted) unmuted.push(participant.metadata);
    }
    events.peers(peers, unmuted);
  }
  function unpublish(track: LocalAudioTrack) {
    void room.localParticipant.unpublishTrack(track).catch(() => {});
  }
  function stopMic() {
    capture++;
    cancelPermission?.();
    const track = mic;
    mic = undefined;
    if (track) { track.stop(); unpublish(track); }
  }
  function permitted(track: LocalAudioTrack) {
    if (room.localParticipant.permissions?.canPublish) return Promise.resolve(true);
    // The game ack and the provider permission event arrive on separate connections.
    return new Promise<boolean>(resolve => {
      const done = (allowed: boolean) => {
        clearTimeout(timer);
        room.off(RoomEvent.ParticipantPermissionsChanged, onPermission);
        cancelPermission = undefined;
        resolve(allowed);
      };
      const onPermission = () => {
        if (mic === track && room.localParticipant.permissions?.canPublish) done(true);
      };
      const timer = setTimeout(() => done(false), 4_000);
      cancelPermission = () => done(false);
      room.on(RoomEvent.ParticipantPermissionsChanged, onPermission);
    });
  }

  room.on(RoomEvent.TrackSubscribed, (track, publication, participant: RemoteParticipant) => {
    if (closed || track.kind !== Track.Kind.Audio || publication.source !== Track.Source.Microphone || !participant.metadata) return;
    const audio = track as RemoteAudioTrack;
    if (playback.has(audio)) return;
    const element = audio.attach();
    element.hidden = true;
    playback.set(audio, { seat: participant.metadata, element });
    updateVolume(audio, participant.metadata);
    document.body.append(element);
  });
  room.on(RoomEvent.TrackUnsubscribed, track => detach(track as RemoteAudioTrack));
  room.on(RoomEvent.ParticipantConnected, updatePeers);
  room.on(RoomEvent.ParticipantDisconnected, updatePeers);
  room.on(RoomEvent.TrackPublished, updatePeers);
  room.on(RoomEvent.TrackUnpublished, updatePeers);
  room.on(RoomEvent.TrackMuted, updatePeers);
  room.on(RoomEvent.TrackUnmuted, updatePeers);
  room.on(RoomEvent.ActiveSpeakersChanged, speakers => {
    if (!closed && !reconnecting) events.speakers(speakers.flatMap(p => p.metadata ? [p.metadata] : []));
  });
  room.on(RoomEvent.AudioPlaybackStatusChanged, () => { if (!closed) events.playback(!room.canPlaybackAudio); });
  room.on(RoomEvent.Reconnecting, () => {
    if (closed) return;
    reconnecting = true; refreshVolume(); events.reconnecting(true);
  });
  room.on(RoomEvent.Reconnected, () => {
    if (closed) return;
    reconnecting = false; refreshVolume(); updatePeers(); events.reconnecting(false);
  });
  room.on(RoomEvent.Disconnected, () => { if (!closed) events.disconnected(); });

  return {
    async connect(grant) {
      await room.connect(grant.url, grant.token);
      if (closed) { await room.disconnect(); return; }
      updatePeers();
      events.playback(!room.canPlaybackAudio);
    },
    async captureMic() {
      const attempt = ++capture;
      const track = await createLocalAudioTrack({ echoCancellation: true, noiseSuppression: true, autoGainControl: true, channelCount: 1 });
      if (closed || attempt !== capture) { track.stop(); return false; }
      mic = track;
      track.on(TrackEvent.Ended, () => { if (mic === track) events.micEnded(); });
      return true;
    },
    async publishMic() {
      const track = mic;
      if (!track || !await permitted(track) || closed || mic !== track) return false;
      await room.localParticipant.publishTrack(track, { source: Track.Source.Microphone, ...RADIO_PUBLISH });
      if (closed || mic !== track) { unpublish(track); return false; }
      return true;
    },
    stopMic,
    deafen(enabled) { deafened = enabled; refreshVolume(); },
    volume(seat, value) {
      volumes.set(seat, value);
      for (const [track, audio] of playback) if (audio.seat === seat) updateVolume(track, seat);
    },
    async unlockAudio() { await room.startAudio(); if (!closed) events.playback(!room.canPlaybackAudio); },
    close() {
      if (closed) return;
      closed = true;
      stopMic();
      for (const track of playback.keys()) detach(track);
      void room.disconnect().catch(() => {});
    },
  };
}
