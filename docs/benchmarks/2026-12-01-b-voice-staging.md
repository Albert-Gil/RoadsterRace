# Roadster Radio eight-participant staging validation

## Result

Eight staged Newport Island seats joined Radio muted in both the lobby and Results. In each completed run, the host's synthetic microphone reached seven listeners, and one driver left and rejoined muted. LiveKit removed all eight participants on Start Drawing and Restart. The repeat also confirmed zero remaining microphone subscriptions via SDK unsubscribe events.

| Run | Max game notice | Max LiveKit removal after Start Drawing | Max LiveKit removal after Restart | Under 1 second on both transitions |
| --- | ---: | ---: | ---: | --- |
| Warm first run | 17 ms | 164 ms | 1,029 ms | No |
| Repeat | 18 ms | 291 ms | 698 ms | Yes |

The first warm run missed the Restart gate by 29 ms in one out of eight removals. The passing repeat does not resolve that variability. The following restage measures the new connected cutoff path.

## Method

Both runs used the isolated Render room service at `815416c` and LiveKit Cloud. The benchmark starts one Chromium page with synthetic microphone input and eight independent LiveKit sessions. The times are end-to-end from issuing the game command to the client receiving the remove event. This includes signaling and client scheduling. The repeat counts SDK TrackUnsubscribed events independently of the removal handler.

The first attempt timed out after 30 s waiting for Render health. The server announced readiness about two seconds later. The benchmark now allows 90 s for health. The warm runs are available in [first workflow](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46805149743/attempts/2) and [repeat workflow](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46805755532). [Raw samples](results/2026-12-01-b-voice-staging.jsonl)

For a repeat, temporarily set `DUEL_MAX_SEATS=8` and `DUEL_ALLOW_EIGHT_SEATS=1` on the isolated Radio room service. Run **Roadster Radio connected cutoff (staging)** manually in GitHub Actions. Restore four seats after the run. LiveKit credentials remain on the staging room server.

## DeleteRoom restage (2026-12-01)

LiveKit Cloud and the isolated Render room service on `48d3fcc`. The connected-only runner checked the staged revision, protocol, and eight-seat offer, then ran a complete one-lap Newport Island race. All eight joined muted in each window, and the synthetic mic reached seven listeners. The benchmark now records both provider-initiated cutoff reasons and verifies no SDK subscriptions remain.

| Transition | Connected | Max game notice | Max provider disconnect | Provider reason | Subscriptions after |
| --- | ---: | ---: | ---: | --- | ---: |
| Start drawing | 8/8 | 29 ms | 155 ms | `ROOM_DELETED` | 0 |
| Restart | 8/8 | 29 ms | 560 ms | `ROOM_DELETED` | 0 |

One passing connected run. Latency is from sending the command to SDK events on the runner. Unused and departed-grant administrative acknowledgements are recorded under [B24.1](#b241-provider-revocation-acknowledgements) (passed under the revised HTTP-200 requirement). The owner confirmed the remaining B25.1 cases and approved public Radio (B25.3) on 2026-12-02 (America/Los_Angeles). [Staging workflow run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46821412731), [raw connected sample](results/2026-12-01-b-voice-delete-room-connected.jsonl)

## B25.2 simulated provider outage

The isolated test used two Chromium players, a synthetic microphone, the real game server and a provider fixture that returned HTTP 503 for room cleanup. The test observed both failed cleanup calls. The active capture track ended on Start drawing, both players reached Results with Radio unavailable, and Radio restored the host's mic choice after the provider fixture recovered. This covers the application's outage path under an injected failure. Live-provider and physical-device evidence remain open.

Run with `ROADSTER_RADIO_OUTAGE_TEST=1` and `pnpm exec playwright test --config playwright.duels.config.ts tests/duels/radio-outage.spec.ts --reporter=line`. The hosted CI runner passed typecheck, 19 focused unit tests and one browser case. [CI run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46828852865)

## B25.2 LiveKit Cloud staging

**Passed.** Two Chromium players were connected to the real isolated LiveKit Cloud project with a synthetic mic. The staged room server injected HTTP 503 responses for its cleanup calls for 75 seconds after Start drawing. Logs show the failures on both `DeleteRoom` and `RemoveParticipant`. Local capture and playback stopped, both players finished the race, and Results stayed silent until recovery. A real `RemoveParticipant` call returned HTTP 200 about 93 seconds after the first injected fault, then the test verified audio restored. The injection was in the application-to-provider cleanup path; LiveKit itself remained available. [CI run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46830178534), [isolated revision](https://github.com/Albert-Gil/RoadsterRace/commit/17714996508be44fa1a028e0a1091772198bb1b4)

## B24.1 Provider revocation acknowledgements

**Passed under the revised release requirement (owner 2026-12-02, America/Los_Angeles).** After one client voluntarily disconnected from LiveKit, its timed revocation request returned HTTP 200 in 1,091 ms. The remaining window had one connected participant and exactly one issued grant that was never used. `DeleteRoom` completed in 363 ms. The two subsequent revocation calls used explicit cutoff timestamps and returned HTTP 200 at 1,390 and 1,434 ms from the start of cleanup. The standalone post-cutoff calls took 1,026 and 1,070 ms. The test collected administrative acknowledgements and did not use the revoked grant. [CI run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46830913381), [isolated revision](https://github.com/Albert-Gil/RoadsterRace/commit/cffd01492850418909f8516627c86b6fb6ce719b)

LiveKit's [RoomService API](https://docs.livekit.io/reference/other/roomservice-api/#removeparticipant) documents the explicit cutoff used in this run. [LiveKit staff](https://community.livekit.io/t/removeparticipant-does-not-seem-to-revoke-the-participants-token-on-livekit-cloud/2556/3) confirmed that it applies to any participant identity on all Cloud plans and that LiveKit offers no cross-region timing guarantee for either revocation or `DeleteRoom`. The HTTP 200s measure API acknowledgement only.

**Revised B24.1 requirement:** cleanup must return HTTP 200 for `DeleteRoom` and for the explicit `RemoveParticipant`/revocation calls covering the unused grant and the departed grant on the isolated LiveKit Cloud project. The previous under-1-second acknowledgement gate is dropped. This `cffd014` sample meets that requirement. Do not chase a new sub-second unused-grant acknowledgement.

## B25.1 Owner iPhone Safari checks

**Passed (owner 2026-12-02, America/Los_Angeles).** Owner confirmed Safari passes for mic permission denied, deafen/volume, backgrounding, mic restoration, Bluetooth, cellular, and voice cutoff when drawing starts, and confirmed the remaining Single Race cutoff, Grand Prix cutoff, and installed-app checks. Device model and OS version were not reported.

## B25.3 Public activation

**Approved (owner 2026-12-02, America/Los_Angeles).** The public room service `roadster-race-duels` was set to the existing `VOICE_PROVIDER=livekit` gate, and `render.yaml` records that same non-secret value. `LIVEKIT_URL`, `LIVEKIT_API_KEY` and `LIVEKIT_API_SECRET` stay in Render and are not in git. After env deploy `dep-dc7svqrlkjfs73bk8dj0` (revision `a43a096`), `https://roadster-race-duels.onrender.com/health` still reported `voice: off`. The adapter enables grants only when the flag and a valid Cloud project configuration are both present. The isolated staging service still reported `voice: livekit`.
