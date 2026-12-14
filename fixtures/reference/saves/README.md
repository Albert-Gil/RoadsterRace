# Web save examples (U0.7)

One example file per web save listed in the [reference manifest](../manifest.json) (`saves`), for the Unity port
([U0/U1 plan](../../../docs/plans/pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline)). Field-by-field schemas,
categories and reader behaviour are in [`docs/unity/SAVE_SCHEMAS.md`](../../../docs/unity/SAVE_SCHEMAS.md). The web saves
are documented only; whether the native app imports any of them is decided at U5 (owner Q34 A).

- `localStorage/<key>.json`, `sessionStorage/<key>.json`: `reader` names the web function that loads the key;
  each entry in `examples` has `raw` (the exact string stored, or `null` for nothing stored) and `expected` (what that
  reader returns; `null` stands for `undefined`). `roadster-duel-held-v1` also gives the `now` (epoch ms) it is read at.
- `indexedDB/roadster-race-laps.laps.json`: database, version, store and key path, and examples of a stored `value`
  under a `key` with whether the reader accepts it. The lap record is a synthetic four-frame shape example (owner Q-B A);
  real records hold one frame every 1/30 s.

Every token, seat key and player id is a fake placeholder. Versions are those of rules v22, compiler v21, contact v2,
computer v4 and the circuit versions in the manifest.

`tests/unit/reference-saves.test.ts` loads every example through the current reader and compares it with `expected`.
Five readers cannot be imported (`roadster.raceCamera`, `roadster.raceZoomFactor`, `roadster.ownPredict`,
`roadster.ownContactTrial` inline in `src/main.ts`; `roadster-cup-tokens-v1` private in `src/cup/client.ts`). For
these the test pins the reader's source text and checks the examples against a transcription of it (owner Q-A A).

The files are maintained by hand. After a save format, save key or version change, edit the matching file and the
doc, then run `node tools/reference-manifest.mjs` and `pnpm test`.
