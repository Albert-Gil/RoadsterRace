# U1.6 · Float determinism: iPhone IL2CPP, Linux .NET and V8

**Status: Linux, Windows and V8 measured 2026-12-15. The iPhone run is pending, so the U1.6 question is still open.**
[Plan row](../plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility) · [ADR-0011](../adr/0011-unity-netcode-inputs-plus-checkpoints-bake-off-net-vs-photon.md) ·
[owner step](../../unity/README.md#u16-owner-check-iphone-16-pro-max)

The target netcode runs one C# simulation on every phone and on the server. This probe asks whether the operations it
would use return the same 64-bit results everywhere. It informs Q-NET-4 (floats or fixed-point), which NET-02.3 decides.

## Findings so far

1. **Arithmetic matches everywhere measured.** `+ - * / %`, `sqrt`, floor, ceil, round, min, max, multiply-then-add,
   interpolation and `sqrt(x² + z²)` are bit-identical on .NET (Linux x64, Linux ARM64, Windows x64) and in V8.
   No runtime fused a multiply with the following add.
2. **Library functions do not.** `sin`, `cos`, `atan2` and `exp` come from each platform's C library and differ by at
   most 1 ulp (the last bit) in the samples. .NET on Linux and on Windows already disagree.
3. **The same server build can disagree with itself on another CPU.** With glibc's FMA versions switched off on the
   same machine, all four functions changed for some inputs. A server moved to a CPU without FMA could give other bits.
4. **A shared sine matches everywhere measured.** A sine written in C# from arithmetic only (`sinShared`) gave identical
   bits on every platform above. If the iPhone agrees, shared C# versions of these four functions are a candidate fix
   that keeps floats.
5. **The C# port cannot reproduce the recorded V8 hashes with .NET's own functions.** ADR-0011 §6 asks for the corpus
   hashes tick by tick, but V8 differs from .NET in `sin`, `cos`, `atan2`, `exp` and `Math.hypot` (up to 2 ulp). V8 also
   differs from itself between x64 and ARM64. NET-02 needs a decision here before the port starts.
6. **The drift is tiny in this synthetic case.** The largest position difference in one simulated minute was 1.8e-13 m,
   against the 0.01 m rule, and no discrete event changed. The path has no contacts, barriers or recoveries, and its
   steering pulls errors back, so it cannot show that a race stays that close. NET-02.3 measures that.

Exact hashes and the 1 cm rule are different tests: finding 2 breaks the first and says little against the second.

## Results

Reference: Linux x64. `=` means bit-identical over all 262,144 inputs. Otherwise: blocks of 4,096 outputs that differ (of
64), outputs that differ among the 2,048 sampled, and the largest sampled difference.

| Operation | Linux x64, FMA off | Linux ARM64 | Windows x64 | V8 Linux x64 | V8 Linux ARM64 | iPhone IL2CPP |
| --- | --- | --- | --- | --- | --- | --- |
| `add` `sub` `mul` `div` `rem` `sqrt` | = | = | = | = | = | pending |
| `floor` `ceil` `round` `min` `max` | = | = | = | = | = | pending |
| `madd` `maddCast` `maddCall` `lerp` `dot` | = | = | = | = | = | pending |
| `angleDelta` `hypotSqrt` | = | = | = | = | = | pending |
| `hypot` (V8 runs `Math.hypot`) | = | = | = | 64, 727, 2 ulp | 64, 727, 2 ulp | pending |
| `sin` | 53, 0 | = | 64, 27, 1 ulp | 64, 39, 1 ulp | 64, 36, 1 ulp | pending |
| `cos` | 44, 0 | = | 64, 36, 1 ulp | 64, 48, 1 ulp | 64, 47, 1 ulp | pending |
| `atan2` | 26, 0 | = | 64, 4, 1 ulp | 64, 324, 1 ulp | 64, 324, 1 ulp | pending |
| `exp` | 59, 1, 1 ulp | = | 64, 11, 1 ulp | 64, 109, 1 ulp | 64, 109, 1 ulp | pending |
| `sinShared` `sinSharedStrict` | = | = | = | = | = | pending |
| Multiply-add fused? | no | no | no | no | no | pending |
| Largest drift in one minute (m) | 1.79e-13 | 0 | 1.64e-13 | 1.17e-13 | 1.35e-13 | pending |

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
- **Read from the export, not proof.** IL2CPP's generated C++ puts each multiply and each add in its own inline function,
  and the Xcode project file sets no fast-math or contraction flag. The device run settles whether clang fuses them.

## Runs

Commit `689fa31`. [Linux run 49630977000](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49630977000): .NET 10.0.16 (SDK 10.0.405),
Ubuntu 24.04.5, glibc 2.39, AMD EPYC 7763 (x64) and Neoverse-N2 (ARM64), Node 24.22.3 and 24.24.0 (V8 13.6.233.17). Each
Linux .NET run was repeated in a new process and had to match exactly. Windows 11 x64
(owner's PC): .NET 10.0.16, Node 24.20.0.

| File | SHA-256 |
| --- | --- |
| [`linux-x64.json`](results/u1-6/linux-x64.json) | `3a585988fdb6158fe56be7e7f00eebc2998b11814dc01e0d23b9298a0fee131a` |
| [`v8-linux-x64.json`](results/u1-6/v8-linux-x64.json) | `11715528c1a1e4d951d90d07f65823d223ab6364a14f3a814c5557d1f9f119d2` |
| `linux-x64-nofma.json` (not committed) | `8402805047e6716f8de66ed464c37faa1da96af8b3e81ee65f9148c11cddb012` |
| `linux-arm64.json` (not committed) | `d85102aece9cc9274acc3f3d74e6fbbd28e4f0d4ec3785cba9dbc11f34401957` |
| `v8-linux-arm64.json` (not committed) | `acc8d32514687c16a863d11cc51e4477102dc50db02a963bad582376058af9ec` |

```sh
gh workflow run unity-math-probe.yml --ref main          # all Linux columns
dotnet run -c Release --project unity/Tools/MathProbe -- out.json my-label
node tools/duel-audit/math-probe.mjs run v8.json
node tools/duel-audit/math-probe.mjs compare docs/benchmarks/results/u1-6/linux-x64.json out.json v8.json
```

## Not covered

The iPhone (pending), iPad (U1.7.2), Android, the Render host's actual CPU and C library, 32-bit floats, and the race
simulation itself.
