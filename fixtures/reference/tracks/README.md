# Track contract (U0.5)

Every registered circuit as engine-neutral, versioned JSON for the Unity port
([U0/U1 plan](../../../docs/plans/pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline)).

- `<circuit-id>.json`: one circuit. `track` is the `TrackDefinition` from `src/core/types.ts`, exactly as registered in
  `src/content/circuits.ts`; `derived` holds road edges computed from it for convenience (not authoritative).
- `index.json`: the circuit list with versions, the global gate rules (`GATE_RULES`) and the default number of phone
  drawing sectors.
- `track.schema.json`: hand-written JSON Schema (draft 2020-12) for both file kinds. The index uses `#/$defs/index`.

Conventions:

- Metres and seconds; ground plane x/z, height y up. Numbers are IEEE-754 doubles written in shortest round-trip form;
  `-0` is written as `-0` and must be read back as negative zero.
- Keys whose TypeScript value is `undefined` are omitted. Objects shared between fields in TypeScript (for example
  `start` and the first centerline point) are separate copies here; nothing depends on their identity.
- Heightfields (`track.terrain.heights`, Snowy Tahoe and Capitan Yosemite) are `cols × rows` little-endian float32
  values, row-major, base64-encoded. Cell (col, row) lies at (`minX + col × cell`, `minZ + row × cell`).
- `contract` is the layout version of these files; each track keeps its own `version`.

Regenerate after any track change, then update the manifest:

```
node tools/export-tracks.mjs
node tools/reference-manifest.mjs
```

`tests/unit/reference-tracks.test.ts` fails when the files are stale. It also checks that they load back into tracks
equal to the registered ones, that a race on the loaded track is tick-for-tick identical (`stateHash` 1), and that the
files validate against the schema.
