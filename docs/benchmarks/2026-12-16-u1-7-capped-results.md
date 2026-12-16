# U1.7 — sustained capped iPhone rendering evidence (2026-12-16)

**Closed by owner acceptance 2026-12-16.** See the [final maximum-refresh and latency evidence](#owner-closure-and-maximum-refresh-evidence-2026-12-16). Historical capped evidence follows. Four owner exports meet the recorded capped segment criteria and 600 s minimum (each exceeds 720 s). Rest intervals were shorter than prescribed (see below); the PM records the observations without an owner disposition of that deviation. Installed App Size is recorded (138.1 MB, owner report 2026-12-16); separate maximum-refresh and touch-to-ink evidence was subsequently supplied below. See the [procedure](2026-12-16-u1-7-procedure.md) and [U1 plan](../plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility).

## Provenance and selection

All four report iPhone17,2 (iPhone 16 Pro Max), iOS 27.2.1, Unity 6000.3.30f1, Metal, IL2CPP, native 1320 × 2868, 120 Hz device maximum, app 0.1.0/build 0, build ID `unity-0.1.0-777a5a1b`. This matches the IPA GUID/version independently established in the [U1.5 closure](2026-12-16-u1-5-mobile-rendering.md); rechecked [hosted run 49775786390](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49775786390) and its authorize/transfer/build jobs: all success at `5901f2c57f053eab3809c59c68ea15fe53b1c4f0`. Reused the committed artifact inspection rather than redownloading the IPA. Unsigned IPA 42,937,078 bytes (42.94 MB); not the installed App Size.

Select the longest completed `races[]` segment with matching circuit, `rendering-only-replay-4`, portrait, fixed camera, requested choice and start/end level, target 60, no changes before/during that segment, no resize, truncation, hidden or loading intervals. Check frame and total-frame counts agree and end clock minus start clock equals racingMs. Segments numbered from 1. Preserve all setup segments in original JSON; Tahoe Low excludes 2.850 s Newport, 1.547 s Tahoe Medium and 0.418 s Tahoe High; Tahoe Medium excludes 1.482 s Newport. Mode identifies the four-car replay; cars/laps fields are unavailable. No C# simulation or CPU drivers. Medium scale 0.5 (660 × 1434), Low 0.333 (440 × 956).

## Selected frame results

| Capture / fixed tier | Segment | Active s | Frames | FPS (recomputed) | p50 ms | p95 ms | p99 ms | max ms | >20 | >34 | Peak total draws |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| [Newport Medium 1 / Auto-equivalent](results/u1-7/newport-auto-equivalent.json) | 1/1 | 779.288 | 46730 | 59.965 | 16.660 | 17.038 | 17.352 | 296.669 | 6 | 2 | 64 |
| [Newport Medium 2](results/u1-7/newport-mid.json) | 1/1 | 754.769 | 45257 | 59.961 | 16.661 | 16.965 | 17.291 | 287.755 | 9 | 4 | 64 |
| [Tahoe Low / partial Auto equivalent](results/u1-7/tahoe-auto-low-equivalent.json) | 4/4 | 734.566 | 44070 | 59.995 | 16.651 | 17.122 | 17.410 | 23.077 | 2 | 0 | 55 |
| [Tahoe Medium](results/u1-7/tahoe-mid.json) | 2/2 | 833.535 | 49987 | 59.970 | 16.655 | 17.112 | 17.408 | 285.284 | 13 | 3 | 57 |

Total 3102.158 s (51.70 min), 186044 frames, 30 >20 ms (0.0161%) and 9 >34 ms (0.00484%); three slowFrames, one in each Medium capture. Effective FPS is frames × 1000 / racingMs; exports round all four to 60. Nearest-rank percentiles and maxima are the exported values (raw frame intervals unavailable); do not pool percentiles. Retain all spikes; their cause is not established (including recurring ~285–297 ms maxima in Medium). Update intervals are not GPU or display timing. Peak draws include HUD and render passes; below 150, but replay does not stress full gameplay effects.

## Memory, thermal and startup

MiB = bytes / 2^20. Choose first probe at or after selected segment's racingMsBefore + 600000, within the segment (not the session-wide tenMinute value when setup precedes it). Peak is maximum sampled footprint including boundary probes, not an instantaneous high-water mark.

| Capture | Start / 10 min / end / sampled peak (MiB) | Segment start clock (ms) | Probe clock (ms) | Probe lateness (ms) | Cold launch / Newport boot (ms) | Tahoe switch (ms) |
| --- | --- | ---: | ---: | ---: | --- | ---: |
| Newport 1 | 249.19 / 277.41 / 277.41 / 277.41 | 0 | 600005 | 5 | 2725 / 2153 | — |
| Newport 2 | 248.53 / 275.30 / 277.58 / 278.17 | 0 | 600003 | 3 | 2621 / 2175 | — |
| Tahoe Low | 381.53 / 303.81 / 303.99 / 381.53 | 4815 | 615003 | 10188 | 2629 / 2161 | 83 |
| Tahoe Medium | 296.16 / 309.11 / 309.36 / 317.14 | 1482 | 615015 | 13533 | 2609 / 2151 | 87 |

All selected probes and all session thermal changes nominal; zero memory warnings, Low Power Mode false. Tahoe Low begins immediately after the High transition; the elevated boundary footprint is retained and cannot be interpreted as steady Low memory. Both Tahoe steady footprints settle near 304–309 MiB; Newport ends near 277 MiB. No runaway growth observed in these runs, no leak-free or sustained High qualification claimed. Cold launch always boots Newport, not Tahoe; switch latency measures synchronous scene replacement, not a cold launch. Home timing unavailable.

## Comparison with accepted U0.10 web baseline and U1.5

Same phone/OS, but the web runs are full three-lap Solo Race with CPU simulation, and these are rendering-only replays. Web percentile values are medians of per-race percentiles, not pooled or directly equivalent to native segment percentiles. Web footprint is the Capacitor app process only, excluding WebContent/GPU processes; Unity includes the whole Unity process. Web probe clocks and Newport interruptions are documented in the [baseline](2026-12-14-u0-10-baseline.md).

| Configuration | U0.10 FPS / p95 ms | U1.7 FPS / p95 ms | U1.5 short FPS / p95 ms |
| --- | --- | --- | --- |
| Newport Auto / Medium 1 | 58.7 / 17 | 59.965 / 17.038 | 59.7 / 17.062 |
| Newport Medium 2 | 58.3 / 17 | 59.961 / 16.965 | 59.7 / 17.062 |
| Tahoe Auto / Low observation | 55.0 / 20.5 | 59.995 / 17.122 | 60.0 / 17.217 |
| Tahoe Medium | 48.3 / 24.5 | 59.970 / 17.112 | 59.9 / 16.823 |

Tahoe Auto was a mixed Medium/Low web run; neither native fixed tier is a full equivalent. The native replay holds 60 fps at Medium in both venues, consistent with U1.5; this supports retaining **Medium provisionally**, not a like-for-like gameplay speed-up. High stays a candidate pending sustained tests. U0.10 cold launches were 1222/1228 ms Newport and 2064/2216 ms Tahoe; native cold launches are 2609–2725 ms and boot Newport only. Web installed App Size 17.7 MB, unsigned IPA 9,501,095 bytes; native unsigned archive is about 4.52× that size. The owner reported native installed **App Size 138.1 MB** on 2026-12-16 (no screenshot supplied), about 7.80× the web installed App Size (+120.4 MB). Installed and unsigned archive sizes are distinct; no attribution of the increase to individual assets or engine components is established.

## Procedure deviations and remaining gates

All selected segments exceed 12 active minutes. Chronological order: Newport 1 (14:20:47–14:33:46 UTC), Tahoe Medium (14:37:01–14:50:56), Tahoe Low (14:51:45–15:04:04), Newport 2 (15:05:46–15:18:21). Gaps between end and next launch are approximately 3:15, 0:49 and 1:42, less than the prescribed 15-minute rests. All starts and sampled thermal states were nominal; this does not establish protocol compliance or equivalent environmental control. Owner disposition of the deviation or repeat under the prescribed rest remains needed. Battery %, charging, brightness, case, room temperature, Focus and Stats closed throughout cannot be independently established from JSON. No invented measurements or owner acceptance.

U1.7.3 engineering is complete (`8dd6fec`, `25f229e`, [run 49853817810](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49853817810)); superseded run 49848901873 lacked ProMotion support. These four measurements remain evidence from the original capped U1.5 build, with ProMotion off. Owner uses the corrected IPA for Tahoe Medium max-refresh and separate touch-to-ink evidence (external camera or CPU-side submission proxy, not display latency); a short capped Tahoe Medium control is recommended in the procedure. No new physical results, achieved 120 FPS or latency numbers are recorded. Installed App Size recorded by owner report (138.1 MB). U1.7.1 waits for U1.7, U1.7.2 deferred, U1.8 review and U1.9 owner gate remain open. No changes to outstanding technical issues including OI-16.

## Original bytes

Renamed into the planned evidence matrix based on filename and matching segment; first Newport upload is Auto-equivalent, second is fixed Medium repeat (identical configuration). SHA-256 calculated on original uploaded bytes; Git blob IDs verified against the uploaded originals.

| Original upload | Canonical filename | SHA-256 |
| --- | --- | --- |
| newport mid 12 min_1.json | newport-auto-equivalent.json | `ced8f62699c3f313b317c3afe6e827a5d9b06a8af7711def8ed8ac9a12c218c4` |
| newport mid 12 min_2.json | newport-mid.json | `e47b7409ff59f0e78147f0437e86030ede764b4016457f58473eba2f2c1ebe81` |
| tahoe low 12 min.json | tahoe-auto-low-equivalent.json | `15d17d7904d90935e2afdff4afff11ea30d6b2a037adc0849ddf47921bc1f90b` |
| tahoe mid 12 min.json | tahoe-mid.json | `8c7f0081e3c2d685290140c082abc762ede0461944d17a40d690b731c8a57aff` |

Reproduction: parse each raw JSON, apply selection and probe rule above, calculate FPS, MiB and SHA-256; no raw intervals available to recalculate percentiles. PM checked with Python and independently matched Git blob SHAs. No executable changes, no new build or deployment.

## Owner closure and maximum-refresh evidence (2026-12-16)

Owner explicitly accepted and instructed closure of U1.7 after the three additional exports and the PM's recommendation to accept the shorter rests and omit the supplemental three-minute capped control. This is a documented deviation, not protocol compliance. The default capped mode is evidenced by the initial segments of the corrected build; no separate screenshot was supplied. The previous installed App Size of 138.1 MB is retained; no new installed-size observation.

All three exports report iPhone17,2, iOS 27.2.1, Unity 6000.3.30f1, Metal, IL2CPP, 120 device maximum and build `unity-0.1.0-312afb16`, matching the previously verified corrected IPA (run 49853817810, engineering `25f229e`). Reused committed hosted and IPA inspection evidence; no new build.

### Sustained native-max run

[Tahoe Medium native-max raw export](results/u1-7/tahoe-mid-max-refresh.json), segment 3/3: four-car rendering-only replay, portrait, fixed camera, Medium start/end, scale 0.5 (660 × 1434), requested 120 equals device maximum. Exclude 7.914 s Newport and 7.608 s Tahoe capped setup. No hidden/loading intervals, resize, tier changes or truncation in selected segment; frames = totalFrames and end minus start racing clock = 732523 ms.

| Target | Active s | Frames | Effective FPS | p50 / p95 / p99 / max (ms) | >20 / >34 ms | Peak total draws |
| --- | ---: | ---: | ---: | --- | --- | ---: |
| 60 (original capped Tahoe Medium) | 833.535 | 49987 | 59.970 | 16.655 / 17.112 / 17.408 / 285.284 | 13 / 3 | 57 |
| 120 (corrected build) | 732.523 | 86861 | 118.578 | 8.328 / 8.911 / 12.658 / 48.604 | 53 / 1 | 55 |

118.578 Update intervals/s (98.81% of 120 target); 53 >20 ms (0.0610%), one >34 ms (0.00115%). These thresholds were defined for capped 60, not a 120 Hz missed-frame metric. Display refresh and GPU timing are not measured. No full gameplay or energy-use claim.

| Selected segment memory (MiB) | Start | 10-min probe | End | Sampled peak |
| --- | ---: | ---: | ---: | ---: |
| Native-max | 309.35 | 308.30 | 308.38 | 318.13 |

Start clock 15522 ms; ten-minute threshold 615522 ms, first eligible probe at 630009 ms (14487 ms late); do not use session-wide tenMinute. 51 selected probes including duplicate boundary samples; all nominal, no memory warnings, Low Power Mode false. Cold launch Newport 2775 ms, boot 2153 ms; Tahoe switch 91 ms. No evidence of runaway footprint growth; no leak-free claim. The earlier web full-gameplay Tahoe Medium 48.3 FPS is not a like-for-like comparison with native replay.

### Touch-to-ink CPU submission proxy

Independent launches on Newport Medium, default capped and then native-max (max capture has a 2.499 s capped setup, followed by 23.808 s native-max at 119.708 effective FPS). The proxy is per launch, not per refresh segment; mode attribution assumes drawing occurred after the switch per procedure, not independently timestamped per stroke. No samples dropped or missing.

| Mode / raw export | Strokes | Update median / min / max (ms) | Submission median / min / max (ms) |
| --- | ---: | --- | --- |
| [capped-60](results/u1-7/ink-proxy-capped-60.json) | 39 | 16.329 / 12.516 / 24.066 | 17.629 / 14.496 / 27.410 |
| [native-max](results/u1-7/ink-proxy-max-refresh.json) | 59 | 17.399 / 16.995 / 26.129 | 19.104 / 18.395 / 28.015 |

Median submission is 1.475 ms higher (+8.37%) at native-max; no improvement demonstrated. Cause unknown; no display latency, GPU execution, scan-out or panel response measured. Both captures exceed the minimum ten strokes. Tahoe ends 18:57:00.575 UTC; capped ink starts 18:57:46.374 (45.799 s gap); capped ink ends 18:58:12.445 and max ink starts 18:58:42.583 (30.138 s gap). Rest before Tahoe cannot be independently established; all sampled thermal states nominal. Battery %, charging, brightness, ambient conditions and screenshot remain unverified. Owner accepts deviations and waives optional control; no new measurements invented.

### Original exports

| File | SHA-256 | Git blob SHA |
| --- | --- | --- |
| [tahoe-mid-max-refresh.json](results/u1-7/tahoe-mid-max-refresh.json) | `312810e951fd0815016c73e70a1a159e5fb8c6efbdbe3756b6df42320943bdaa` | `a6c5682e728cdb878f176fb10e71315f2f5f5087` |
| [ink-proxy-capped-60.json](results/u1-7/ink-proxy-capped-60.json) | `74d6c5ff33db6b196968ed32877a330233e72a0ae58ce65d89e4e9ed5780879d` | `163826ba3590efd75ef79e527d0da52004611c8c` |
| [ink-proxy-max-refresh.json](results/u1-7/ink-proxy-max-refresh.json) | `25378ea34e88fb291af8d8c3443dc20bcfa5a3cd59f7a69c6b96d48abd2cbdd5` | `774aeb7dec1d34ed5c6b42cd11247d38ad77714b` |

Python parsed the original uploads, computed hashes, selected segment and probes and recalculated FPS; connected GitHub blob IDs matched the original bytes. Preserve all seven raw exports. Medium and 60 FPS remain provisional defaults; native-max is a diagnostic/optional candidate, not an approved production configuration. High remains unqualified for sustained use. U1.7 closed; U1.7.1 cleanup eligible (separate turn), U1.7.2 deferred, U1.8 independent review and U1.9 owner configuration gate remain required. OI-16 and other issues unchanged.
