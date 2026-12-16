# U1.5 — iPhone mobile URP rendering evidence (2026-12-16)

**Validated and closed.** Owner-provided six unmodified JSON exports, independently checked against [the measurement procedure](../../unity/README.md#u15-measurement-procedure) and [the approved delivery gate](../plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility). Rendering-only replay, not native gameplay or sustained qualification.

## Build and environment

- Physical iPhone 16 Pro Max (`iPhone17,2`), iOS 27.2.1, Metal, IL2CPP, Unity 6000.3.30f1; native 1320 × 2868 pixels, device maximum 120 Hz, target 60 fps, fixed whole-course view, portrait, four-car replay. All six report app version 0.1.0, build 0 and `unity-0.1.0-777a5a1b`.
- [Hosted run 49775786390](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49775786390): authorize, transfer and build succeeded. Downloaded the [artifact](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49775786390/artifacts/16989021031), verified ZIP SHA-256 `6e1ed7a9b47722d6ed8ab5856dfdad46d395463bbdbb38e3ad34eaeb9f5cd903` against GitHub metadata. `evidence.txt` reports PASS; provenance names commit `5901f2c57f053eab3809c59c68ea15fe53b1c4f0`, 89 EditMode and 14 PlayMode tests. IPA byte count 42,937,078 and SHA-256 `4d4c89e1c6de60409c3c195b8735a6f10641ee431bcc64244dbbbbdb15c873b8` match provenance. Read the packaged `Data/boot.config` GUID `777a5a1b1e2447829b0afb5a2a6f1bad` and Info.plist app version 0.1.0/build 0; `DiagnosticsRecorder.BuildId()` uses the first eight GUID characters, matching every export.
- [Implementation, automated tests and same-camera visual comparison](../../unity/README.md#u15-mobile-rendering) are already committed. No new art direction, no simulation change.

## Selected segments and results

Parse each JSON's `races[]`; match circuit, `rendering-only-replay-4`, portrait, fixed camera, requested choice and start/end level. Exclude incomplete, truncated, resized, hidden/loading or tier-changing segments. Pick the longest eligible segment by `frames.racingMs` (one eligible match per file); shorter startup/venue/tier-transition records remain in raw exports. Segments numbered from 1. Use reported nearest-rank percentiles and effective FPS, memory from selected segment's end probe, MiB = bytes / 2^20. Peak draw calls include HUD and render passes; all totals are below the 150 four-car scene-call target in this bounded replay; this is not a full stress qualification with sand/impact effects or a one-car physical test.

| Export / tier | Segment | Active s | Frames | FPS | p50 ms | p95 ms | p99 ms | max ms | >20 ms | >34 ms | Peak calls | End MiB |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| [Newport Low](results/u1-5/newport-low.json) | 3/3 | 63.588 | 3815 | 60.0 | 16.670 | 17.257 | 17.818 | 21.666 | 1 | 0 | 63 | 273.3 |
| [Newport Medium](results/u1-5/newport-mid.json) | 1/1 | 80.008 | 4777 | 59.7 | 16.669 | 17.062 | 17.707 | 297.103 | 7 | 2 | 64 | 278.1 |
| [Newport High](results/u1-5/newport-high.json) | 2/2 | 64.156 | 3849 | 60.0 | 16.668 | 17.239 | 17.888 | 22.875 | 1 | 0 | 63 | 312.5 |
| [Tahoe Low](results/u1-5/tahoe-low.json) | 4/4 | 64.188 | 3851 | 60.0 | 16.667 | 17.217 | 17.846 | 21.718 | 1 | 0 | 55 | 317.5 |
| [Tahoe Medium](results/u1-5/tahoe-mid.json) | 2/2 | 64.297 | 3849 | 59.9 | 16.669 | 16.823 | 17.306 | 165.593 | 1 | 1 | 57 | 309.3 |
| [Tahoe High](results/u1-5/tahoe-high.json) | 3/3 | 65.506 | 3930 | 60.0 | 16.668 | 17.195 | 17.764 | 22.469 | 3 | 0 | 55 | 345.9 |

All report the requested tier dimensions (Low 440 × 956, Medium 660 × 1434, High 880 × 1912) and scales 0.333/0.5/0.667. Total selected active time 401.743 s and 24,071 frames; 14 >20 ms (0.058%) and 3 >34 ms (0.012%). No measured hidden or loading intervals, resizing, truncation or changes during selected runs. All sampled thermal states nominal, memory-warning count zero and Low Power Mode false; these short runs have no ten-minute reading. The 297.103 ms Newport Medium and 165.593 ms Tahoe Medium maxima are retained; cause unknown. Update intervals are not GPU timing. One short capture per combination and no controlled repeat; end footprint can vary with startup, allocations and garbage collection. Unity's one-process footprint is not a comparable total to the web Capacitor app-process-only reading.

### Raw integrity

SHA-256 of original bytes:

| File | SHA-256 |
| --- | --- |
| newport-high.json | `ee387daf747ef485e29b429949854210b78b25c99119d9aedd65d437678d2d78` |
| newport-low.json | `60d2ed20b8d70a6da2774206e9191242d5a92ae8c6848334f4e0115e16517c3a` |
| newport-mid.json | `35953eda2871e4ba91dd2607b1a1e6399530d60b369bdf129e662970f16e0090` |
| tahoe-high.json | `298d19b37e3daf8175c82cd86eb84b61617a7a90bc93bfd4e0279505eaf5143c` |
| tahoe-low.json | `53ea2e72e5849a8c3b6bcbde596d6e8d42f9beed5ae9c865c743ade889c53541` |
| tahoe-mid.json | `6562f3c3e0bc58d077ba2a9355939f6ce2e37b8344e3739d88e46c65c2b6ec9a` |

For reproduction, parse the six raw exports and apply the selection above; the tables use the exported values without recomputing percentiles from unavailable per-frame samples. The PM calculated original Git blob SHAs locally and checked each against the created GitHub blob (byte-identical).

## Disposition

U1.5 gate satisfied: both venues, three fixed tiers, physical draw calls and frame times, committed same-camera comparison and passing engineering/build evidence. Retain Medium as provisional default (owner direction 2026-12-16); High is a candidate, not an approved change, because this is capped rendering only. U1.7 remains the separate [sustained device benchmark](2026-12-16-u1-7-procedure.md) against [U0.10](2026-12-14-u0-10-baseline.md). U1.7.1, deferred U1.7.2, U1.8 and U1.9 remain open. No full-game speed-up or sustained thermal claim.
