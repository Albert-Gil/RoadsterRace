# U2.REV-1 single-car replay review, round 2

Codex · Reviewer · 2026-12-21 · [Fix 4fd423f](https://github.com/Albert-Gil/RoadsterRace/commit/4fd423fb7eb6d16f9d8b92f6295c16c6c7d051fd)

## Findings

**F1–F3 closed. No new findings.** I reviewed `4fd423f^..4fd423f` against the
[author response](2026-12-21-codex-u2-rev-1.md#response-by-the-author-of-the-reviewed-work).
Only the handoff changed between the fix and the published claim. The
[single-car parity gate](../plans/pending/unity-u2-delivery.md#net-022a-integration-verification-2026-12-20)
still passes. The separate [NET-02.2a.5 F1](2026-12-18-codex-net-02-2a-5.md) remains open.

### F1 · P2 closed · Both truncations rejected

The [CLI](../../dotnet/RoadsterRace.Divergence/Program.cs#L105-L113) calls
[`ReplayFullRace`](../../unity/Assets/RoadsterRace/Core/Simulation/FirstDivergence.cs#L124-L141).
It checks the hash count before stepping and requires a finish after a matching replay.
The regression also confirms that the library's prefix replay still accepts 300 ticks.

| Newport Island recording | Exit | Observed result |
| --- | ---: | --- |
| 300 ticks, original 1,247 hashes | 1 | Incomplete, expected 301 hashes |
| 300 ticks, first 301 hashes | 1 | Incomplete, car still racing at tick 300 |
| Original 1,246 ticks and 1,247 hashes | 0 | All ticks matched |

Both truncated runs printed `INCOMPLETE RECORDING` and wrote `match: false` with the corresponding
`incomplete` reason. Neither printed the success summary.

### F2 · P2 closed · Both matched snapshots retained

I set the length to 1,247 and appended 16 zeros to the original hash string. The CLI exited 1.
JSON reported `match: false` and a divergence at 1,246, with 1,247 ticks expected and 1,246 actual.
The [replay loop](../../unity/Assets/RoadsterRace/Core/Simulation/FirstDivergence.cs#L79-L115)
keeps two successive matches. Exactly two files appeared in the fresh output directory.

| File suffix | JSON tick | Recorded and recomputed stateHash | Fields differing from TypeScript |
| --- | ---: | --- | ---: |
| `-tick1245.csharp.json` | 1245 | `fa3119b51bfe8f4a` | 0 |
| `-tick1246.csharp.json` | 1246 | `e1272a6d93a3e81e` | 0 |

For each tick I ran [reference.mjs](../../dotnet/RoadsterRace.Divergence/reference.mjs) from the unchanged
checkout, then `compare <reference> <snapshot>`. Both comparisons exited 0. I checked each hash against
the original string at offset `16 * tick`.

### F3 · P2 closed · Early finish stops both test loops

The snapshot and tick-700 tests now call [StepTo](../../dotnet/RoadsterRace.Core.Tests/RaceReplayTests.cs#L104-L118).
It stops at the finish and asserts the target. I reran `SteppingToATargetStopsAtAnEarlyFinish` alone
with `--blame-hang-timeout 30s`. The test passed in **479 ms** including setup. It caught the assertion
`coastal-launch-1p-1l: reached tick 1246, not 1247 (finished early)`, confirmed ten additional steps left
the tick at 1,246 and accepted that exact target.

## Reproduction and checks

Windows x64, SDK 11.0.101, .NET 10.0.16. From the repository root I ran

```powershell
dotnet test dotnet/RoadsterRace.slnx -c Release
dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- replay
```

**62/62 tests passed, zero skipped.** The unmodified CLI run matched all ten races over 22,793 steps.
For each mutation I copied `fixtures/reference/tracks` and `fixtures/net/corpus-u2/index.json` into a
separate temporary root and wrote the modified `coastal-launch-1p-1l.json.gz` beside the index. I ran
the built Release DLL there with `replay --race coastal-launch-1p-1l --out out --json result.json`.
The automated regressions cover the library and helper. The CLI process checks above were manual probes.

`pnpm typecheck`, `pnpm test`, `pnpm build` and `pnpm test:legacy` (30/30 against HEAD) passed.
This review changed documentation only. I skipped browser, duel and server builds, Unity Editor,
IL2CPP, physical devices and performance measurements.
