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

One passing connected run. Latency is from sending the command to SDK events on the runner. Unused and departed-grant revocation, physical Safari/iPhone, and provider-outage behavior remain open. Keep public Radio off. [Staging workflow run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46821412731), [raw connected sample](results/2026-12-01-b-voice-delete-room-connected.jsonl)

## B25.2 simulated provider outage

The isolated test used two Chromium players, a synthetic microphone, the real game server and a provider fixture that returned HTTP 503 for room cleanup. The test observed both failed cleanup calls. The active capture track ended on Start drawing, both players reached Results with Radio unavailable, and Radio restored the host's mic choice after the provider fixture recovered. This covers the application's outage path under an injected failure. Live-provider and physical-device evidence remain open.

Run with `ROADSTER_RADIO_OUTAGE_TEST=1` and `pnpm exec playwright test --config playwright.duels.config.ts tests/duels/radio-outage.spec.ts --reporter=line`. The hosted CI runner passed typecheck, 19 focused unit tests and one browser case. [CI run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46828852865)
