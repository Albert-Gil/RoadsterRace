# Roadster Radio eight-participant staging validation

## Result

Eight staged Newport Island seats joined Radio muted in both the lobby and Results. In each completed run, the host's synthetic microphone reached seven listeners, and one driver left and rejoined muted. LiveKit removed all eight participants on Start Drawing and Restart. The repeat also confirmed zero remaining microphone subscriptions via SDK unsubscribe events.

| Run | Max game notice | Max LiveKit removal after Start Drawing | Max LiveKit removal after Restart | Under 1 second on both transitions |
| --- | ---: | ---: | ---: | --- |
| Warm first run | 17 ms | 164 ms | 1,029 ms | No |
| Repeat | 18 ms | 291 ms | 698 ms | Yes |

The first warm run missed the Restart gate by 29 ms in one out of eight removals. The passing repeat does not resolve that variability. Keep the public flag gated while the Restart tail is remeasured after the DeleteRoom-first cutoff and unused-grant probe, and while Safari/iPhone device checks are completed.

## Method

Both runs used the isolated Render room service at `815416c` and LiveKit Cloud. The benchmark starts one Chromium page with synthetic microphone input and eight independent LiveKit sessions. The times are end-to-end from issuing the game command to the client receiving the remove event. This includes signaling and client scheduling. The repeat counts SDK TrackUnsubscribed events independently of the removal handler.

The first attempt timed out after 30 s waiting for Render health. The server announced readiness about two seconds later. The benchmark now allows 90 s for health. The warm runs are available in [first workflow](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46805149743/attempts/2) and [repeat workflow](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46805755532). [Raw samples](results/2026-12-01-b-voice-staging.jsonl)

For a repeat, temporarily set `DUEL_MAX_SEATS=8` and `DUEL_ALLOW_EIGHT_SEATS=1` on the isolated Radio room service. Run **Roadster Radio staging gate** manually in GitHub Actions. Restore four seats after the run. LiveKit credentials remain on the staging room server.
