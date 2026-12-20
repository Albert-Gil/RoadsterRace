# NET-02.2a.6 ground dynamics review, round 2

ChatGPT/Codex · Reviewer · 2026-12-20 · [897bfea..01ce13e](https://github.com/Albert-Gil/RoadsterRace/compare/897bfea...01ce13e) · fix [c6d3e1b](https://github.com/Albert-Gil/RoadsterRace/commit/c6d3e1b3ef6586185f9f5213ae3ca4121e1abc89)

## Findings

**No new findings. Both [round 1 findings](2026-12-20-codex-net-02-2a-6.md#response-by-the-author-of-the-reviewed-work) are resolved.**
The response changed the generator, its vectors, the .NET tests and documentation. Core, Geometry and the historical fixtures are unchanged.

- **F1 closed.** The [generator](../../dotnet/RoadsterRace.Core.Tests/vehicle-ground.mjs#L162-L168) keeps every eligible
  substep of each supplemental race with contact. The [replay](../../dotnet/RoadsterRace.Core.Tests/VehicleGroundTests.cs#L210-L221)
  checks the 16 IDs and individual counts, total substeps and collision count. I compared the two decompressed
  datasets by race ID, tick and substep. All 35,041 previous digests and event lists matched, and the ten corpus
  records were identical. The six barrier races gained 27,988 substeps. Each race's substeps were strictly ordered.
- **F2 closed.** The [transition test](../../dotnet/RoadsterRace.Core.Tests/VehicleGroundTests.cs#L251-L292)
  exercised both sides of Newport Island at 0.6 m beyond the vehicle-clear edge. Both blends were 0.5 to rounding.
  The test compares the measured blend with the ratio computed from the rules and checks grip, response, drag and surface.

## Independent checks

On Windows x64, the [Q146 generator check](../plans/pending/unity-u2-delivery.md#net-022a6-verification-2026-12-18)
with Node 24.20.0 and no `--write` reproduced the committed JSON. The ten corpus races contributed 33,335 substeps
and nine collisions, the six supplemental races 29,694 and four. All 63,029 C# substeps matched, including 208
with barrier contact. The [locked Release build](../../dotnet/README.md#run-it) had zero warnings or errors and
49/49 tests passed. [Linux CI](https://github.com/Albert-Gil/RoadsterRace/actions/runs/50556964503) succeeded on the fix.

I ran `dotnet vstest` on separate temporary copies of the Release output. For the width checks I changed only
the compiled 1.2 divisor to 1.3 in one assembly at a time (the unique `ldc.r8 1.2` followed by `div` in each).

| Negative control | Observed failure |
| --- | --- |
| Empty only `lax-barrier.steps`, retaining all headers | Replay counted 0 instead of 8,297 for LAX, with 54,732 substeps and 12 collisions overall. |
| Change the inlined rules width in the test assembly | Only the transition test failed among the four vehicle tests. Measured 0.5, expected 0.461538. |
| Change the Geometry width in Core | Measured 0.461538, expected 0.5. Replay diverged at `canyon-south-rim-1p-1l` tick 1280, substep 1. The one-bit control also failed. |

This confirms D1 and D3 for restored ground substeps. D2 excludes active Thrust. Full C# tick hashes remain at
NET-02.2a integration. The separate .7 tick requirement still depends on later work and needs PM clarification
with the owner before changing it. No native V8 comparison, Editor, IL2CPP, device or multiplayer claim.

## Response

No further author response required for NET-02.2a.6.
