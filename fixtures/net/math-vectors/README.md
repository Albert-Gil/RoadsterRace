# Q146 cross-runtime vectors (U2.R.3)

`q146-v1.bin.gz` contains three ordered sections for targeted edges, native historical corpus calls and a seeded sweep.
The recorder runs the stored race inputs under native V8 Math, checks the recorded tick hashes and snapshots, and
samples the first 16 and every 8,191st call per function per race. It reads stored races only. It evaluates expected
results with the Q146 JavaScript twin. Both test suites check each row against those stored bits.

After gzip decompression, the payload starts with ASCII `Q146VEC1`. Each section begins with a little-endian uint32
row count. A row is a uint8 operation ID (`sin`, `cos`, `atan2`, `exp`, `hypot`, `round`, `min`, `max`, in that order
starting at zero), a little-endian uint16 argument count, then that many binary64 arguments and one binary64 result,
all little-endian. IEEE encodings preserve ±0, ±Infinity and NaN sign/payload. Only NaN results compare by class.

Run both checks from the repository root.

```sh
pnpm exec vitest run tests/unit/determinism-math-vectors.test.ts
dotnet test dotnet/RoadsterRace.slnx -c Release --filter FullyQualifiedName~SharedMathVectorTests
```

Use Node 24 to reproduce the fixture when updating the vector set deliberately.

```sh
node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/determinism/record-math-vectors.ts
```
