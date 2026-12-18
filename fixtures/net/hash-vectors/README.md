# NET-02.2a.1 · State hash v1 vectors

`statehash-v1.json` contains five synthetic snapshots with hashes from the
[TypeScript reference](../../../tools/duel-audit/net-corpus.ts). They exercise IEEE 754 special values,
optional point keys, UTF-8 strings and UTF-16 key ordering, seat order, and null versus empty ghost pairs.
The .NET tests also hash all 82 stored [corpus-2](../corpus-u2/index.json) snapshots against their recorded ticks.

From the repository root with Node 24, write to a fresh file and compare it with the checked-in JSON.

```powershell
node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/duel-audit/record-state-hash-vectors.mjs <new-file>
```
