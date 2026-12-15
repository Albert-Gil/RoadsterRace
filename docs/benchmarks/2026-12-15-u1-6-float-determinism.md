# U1.6 · Float determinism: iPhone IL2CPP, Linux .NET and V8

**Status: complete 2026-12-15. The iPhone, Linux .NET, Windows .NET and V8 were compared bit for bit.**
[Plan row](../plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility) · [ADR-0011](../adr/0011-unity-netcode-inputs-plus-checkpoints-bake-off-net-vs-photon.md) ·
[owner step](../../unity/README.md#u16-owner-check-iphone-16-pro-max)

The target netcode runs one C# simulation on every phone and on the server. This probe asks whether the operations it
would use return the same 64-bit results everywhere. It informs Q-NET-4 (floats or fixed-point), which NET-02.3 decides.

## Findings

**Answer.** The iPhone and Linux .NET do not give the same bits for every operation. They differ in the library functions
`sin`, `cos`, `atan2` and `exp`, and in `Math.Min`/`Math.Max` of zeros with opposite signs. All other arithmetic matches,
and so does a sine built from it. So nothing here requires fixed-point; NET-02.3 still makes that decision.

1. **Arithmetic matches everywhere measured, the iPhone included.** `+ - * / %`, `sqrt`, floor, ceil, round,
   multiply-then-add, interpolation and `sqrt(x² + z²)` are bit-identical on .NET (Linux x64, Linux ARM64, Windows x64),
   V8 and IL2CPP. No runtime fused a multiply with the following add.
2. **Library functions do not.** `sin`, `cos`, `atan2` and `exp` come from each platform's C library and differ by at
   most 1 ulp (the last bit) in the samples. The iPhone, Linux .NET, Windows .NET and V8 each give their own answers.
3. **The same server build can disagree with itself on another CPU.** With glibc's FMA versions switched off on the
   same machine, all four functions changed for some inputs. A server moved to a CPU without FMA could give other bits.
4. **A shared sine matches everywhere measured, the iPhone included.** A sine written in C# from arithmetic only
   (`sinShared`) gave identical bits on every platform. Shared C# versions of these four functions are therefore a
   candidate fix that keeps floats. Only the sine was tried; `atan2` and `exp` still need writing and testing.
5. **The C# port cannot reproduce the recorded V8 hashes with .NET's own functions.** ADR-0011 §6 asks for the corpus
   hashes tick by tick, but V8 differs from .NET in `sin`, `cos`, `atan2`, `exp` and `Math.hypot` (up to 2 ulp). V8 also
   differs from itself between x64 and ARM64. NET-02 needs a decision here before the port starts.
6. **The drift is tiny in this synthetic case.** The largest position difference in one simulated minute was 2.2e-13 m
   (2.1e-13 m between the iPhone and Linux x64), against the 0.01 m rule, and no discrete event changed. The path has no
   contacts, barriers or recoveries, and its steering pulls errors back, so it cannot show that a race stays that close.
   NET-02.3 measures that.
7. **Zero signs differ on the iPhone.** `Math.Min(-0, +0)` is `+0` and `Math.Max(+0, -0)` is `-0` there; .NET and V8 give
   `-0` and `+0`. Every other sampled `min`/`max` output matched, but `stateHash` keeps the sign of zero and
   `atan2` can turn it into a half turn. The C# port should use one shared `Min`, `Max` and `Clamp`.

Exact hashes and the 1 cm rule are different tests: findings 2 and 7 break the first and say little against the second.

## Results

Reference: Linux x64. `=` means bit-identical over all 262,144 inputs. Otherwise: blocks of 4,096 outputs that differ (of
64), outputs that differ among the 2,048 sampled, and the largest sampled difference.

| Operation | Linux x64, FMA off | Linux ARM64 | Windows x64 | V8 Linux x64 | V8 Linux ARM64 | iPhone IL2CPP |
| --- | --- | --- | --- | --- | --- | --- |
| `add` `sub` `mul` `div` `rem` `sqrt` | = | = | = | = | = | = |
| `floor` `ceil` `round` | = | = | = | = | = | = |
| `min` `max` | = | = | = | = | = | 1, 1, sign of zero |
| `madd` `maddCast` `maddCall` `lerp` `dot` | = | = | = | = | = | = |
| `angleDelta` `hypotSqrt` | = | = | = | = | = | = |
| `hypot` (V8 runs `Math.hypot`) | = | = | = | 64, 727, 2 ulp | 64, 727, 2 ulp | = |
| `sin` | 53, 0 | = | 64, 27, 1 ulp | 64, 39, 1 ulp | 64, 36, 1 ulp | 64, 34, 1 ulp |
| `cos` | 44, 0 | = | 64, 36, 1 ulp | 64, 48, 1 ulp | 64, 47, 1 ulp | 64, 37, 1 ulp |
| `atan2` | 26, 0 | = | 64, 4, 1 ulp | 64, 324, 1 ulp | 64, 324, 1 ulp | 64, 9, 1 ulp |
| `exp` | 59, 1, 1 ulp | = | 64, 11, 1 ulp | 64, 109, 1 ulp | 64, 109, 1 ulp | 64, 5, 1 ulp |
| `sinShared` `sinSharedStrict` | = | = | = | = | = | = |
| Multiply-add fused? | no | no | no | no | no | no |
| Largest drift in one minute (m) | 1.79e-13 | 0 | 1.64e-13 | 1.17e-13 | 1.35e-13 | 2.10e-13 |

25 of the 727 `hypot` samples are the infinite, NaN or overflowing edge inputs, where `Math.hypot` is defined differently.
A block count with no sampled difference (`53, 0`) means rare differences that the hashes caught outside the sample.
V8 on Windows x64 matched V8 on Linux x64 in full.

## Method

- **Inputs** are assembled from integers (xorshift32 into sign, exponent and mantissa), never by float arithmetic. Each
  operation's inputs are hashed, and the hashes matched on every platform. One- and two-input operations start with edge
  cases: signed zeros, a subnormal, quarter turns, infinity and NaN. Every NaN is made canonical, as `stateHash` does.
- **Fusion check.** Known-answer inputs return 0 when a product is rounded before the add and 2⁻⁵⁴ when both are fused.
- **Drift.** 16 runs of 3,600 ticks follow eight waypoints with race-like formulas. Not the race simulation.
- **Code.** [`Core/Determinism/`](../../unity/Assets/RoadsterRace/Core/Determinism/MathProbe.cs) runs unchanged in Unity and
  in the [.NET project](../../unity/Tools/MathProbe/MathProbe.csproj); [`math-probe.mjs`](../../tools/duel-audit/math-probe.mjs)
  is the V8 twin and the comparer.
- **Why IL2CPP did not fuse.** Its generated C++ puts each multiply and each add in its own inline function, and the Xcode
  project file sets no fast-math or contraction flag. This holds for Unity 6000.3.30f1 and Xcode 26.6; rerun the probe
  after a toolchain change.

## Runs

Commit `689fa31`. [Linux run 49630977000](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49630977000): .NET 10.0.16 (SDK 10.0.405),
Ubuntu 24.04.5, glibc 2.39, AMD EPYC 7763 (x64) and Neoverse-N2 (ARM64), Node 24.22.3 and 24.24.0 (V8 13.6.233.17). Each
Linux .NET run was repeated in a new process and had to match exactly. Windows 11 x64
(owner's PC): .NET 10.0.16, Node 24.20.0.

iPhone 16 Pro Max (`iPhone17,2`), iOS 27.2.1, Unity 6000.3.30f1 IL2CPP ARM64, run by the owner 2026-12-15 20:10 UTC from the
IPA of [run 49632830633](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49632830633). One run; the file is committed unchanged.

| File | SHA-256 |
| --- | --- |
| [`linux-x64.json`](results/u1-6/linux-x64.json) | `3a585988fdb6158fe56be7e7f00eebc2998b11814dc01e0d23b9298a0fee131a` |
| [`iphone17-2-il2cpp.json`](results/u1-6/iphone17-2-il2cpp.json) | `4da79760d5e6e9b8d63f214d4e34407fa421f28e0ae825beb55790aa241b16aa` |
| [`v8-linux-x64.json`](results/u1-6/v8-linux-x64.json) | `11715528c1a1e4d951d90d07f65823d223ab6364a14f3a814c5557d1f9f119d2` |
| `linux-x64-nofma.json` (not committed) | `8402805047e6716f8de66ed464c37faa1da96af8b3e81ee65f9148c11cddb012` |
| `linux-arm64.json` (not committed) | `d85102aece9cc9274acc3f3d74e6fbbd28e4f0d4ec3785cba9dbc11f34401957` |
| `v8-linux-arm64.json` (not committed) | `acc8d32514687c16a863d11cc51e4477102dc50db02a963bad582376058af9ec` |

```sh
gh workflow run unity-math-probe.yml --ref main          # all Linux columns
dotnet run -c Release --project unity/Tools/MathProbe -- out.json my-label
node tools/duel-audit/math-probe.mjs run v8.json
node tools/duel-audit/math-probe.mjs compare docs/benchmarks/results/u1-6/linux-x64.json docs/benchmarks/results/u1-6/iphone17-2-il2cpp.json out.json v8.json
```

## Not covered

iPad (U1.7.2), Android, the Render host's actual CPU and C library, 32-bit floats, and the race
simulation itself.

## For the owner and PM, before NET-02

**Owner decision 2026-12-15: A.** Floats versus fixed-point (Q-NET-4) is not part of it and stays with NET-02.3.

ADR-0011 §6 expects the C# port to reproduce the V8 corpus hashes tick by tick. That cannot work with the platforms' own
functions (findings 2 and 5). The options were:

- **A (chosen).** Shared C# `sin`, `cos`, `atan2`, `exp`, `Min` and `Max`, used on phones and server, with
  the corpus reference re-recorded from a JavaScript twin of the same functions. Exact hashes then stay a usable test on
  every platform. The live web game keeps its own math, so its results do not change.
- **B.** Keep the platform functions and replace exact hashes with tolerances. Less code, but client and server hashes
  would differ in normal play, and the first real divergence is harder to find.
