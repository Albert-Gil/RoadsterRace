# NET-01 · Unity networking contracts and evidence (web project, no Unity)

Status: **done, archived 2026-12-12** (approved by the owner 2026-12-12; every task done after NET-01.2.5, owner Q36 A: no further Codex check). Parent: [U4 networking breakdown](../pending/native-unity-migration.md#u4-networking-breakdown-net-owner-2026-12-09).
Owner answers: Q-NET-1–5 (2026-12-10, [decision log](../pending/native-unity-migration.md#decision-log)); Q-NET-6–10 (2026-12-12, below).
Progress: **NET-01.1 done 2026-12-12** — [ADR-0011](../../adr/0011-unity-netcode-inputs-plus-checkpoints-bake-off-net-vs-photon.md) accepted. **NET-01.2 implemented 2026-12-12** — [`NET_PROTOCOL_V1.md`](../../NET_PROTOCOL_V1.md) and fixtures pass in Vitest. **Reviewed 2026-12-12** ([review](../../reviews/2026-12-12-codex-net-01-2.md), `009d1b6`): changes requested, four P1 and three P2 findings. Round 2: NET-01.2.1 responded and fixed, NET-01.2.2 (Codex, `523837f`) requested changes again (R2.1–R2.5), and NET-01.2.3 corrected them under the owner's disposition. **NET-01.2 settled 2026-12-12 by the owner (Q25 B)**; NET-01.2.4 done 2026-12-12 ([check](../../reviews/2026-12-12-codex-net-01-2-4.md), `6f2de49`): R2.1–R2.5 pass; one new P1 (checkpoint replay hangs after an early client finish) and one P2 (ability missing from the checkpoint consistency check). **NET-01.2.5 done 2026-12-12** (`9d67324`): both fixed and accepted in the review's response (owner Q26, no Codex recheck); every task is done and the PM archives this plan. **NET-01.3 done 2026-12-12** — 46 races, 3.48 MB, replayed bit-exactly by `tests/unit/net-corpus.test.ts`; hash and snapshot spec in [section 8](../../NET_PROTOCOL_V1.md#8-state-hash-and-snapshot-statehash-1).

## Goal

Produce the three Unity-independent inputs that the C# port (NET-02) and the bake-off (NET-03) need: an approved
decision record, a versioned wire contract with fixtures, and a recorded race corpus that the TypeScript simulation
replays bit-exactly. Nothing here changes the live Colyseus protocol, the room server on Render, `src/core`, rules,
compiler or track versions.

## Tasks

| ID | Role | Deliverable | Files the role may touch | Exit gate | Blocked by |
| --- | --- | --- | --- | --- | --- |
| NET-01.1 | PM | ADR-0011: inputs-plus-checkpoints target design; candidates A (.NET room server on the shared library), B (Photon Quantum) and C (keep Colyseus, port only client prediction; measured only if A and B both fail); the bake-off metrics and pass thresholds below; the Q-NET-4 floats/fixed-point rule; no cross-play (Q-NET-2). | `docs/adr/0011-*.md`, `docs/adr/README.md`, this plan | Owner approves the ADR | none |
| NET-01.2 | Netcode | `docs/NET_PROTOCOL_V1.md` and JSON fixtures: join, line upload, press `{seat, tick, ability, sequence}`, relay, checksum, checkpoint/resync, finish and version gate. Specify input delay, the late-press window, duplicate and out-of-order sequences. Its own version namespace, so a web client can never join a Unity room. | `docs/NET_PROTOCOL_V1.md`, `fixtures/net/protocol/**`, `tests/unit/net-protocol.test.ts` (Q-NET-6) | Fixtures parse and round-trip in Vitest; `pnpm typecheck`, `pnpm test`, `pnpm build`; Codex review in `docs/reviews/` | NET-01.1 |
| NET-01.2.1 | Netcode | Round 2: evaluate findings 1–7 of the [NET-01.2 review](../../reviews/2026-12-12-codex-net-01-2.md) one by one as Accepted, Adapted or Declined, with reasons and the addressing commits, in its [response section](../../reviews/2026-12-12-codex-net-01-2.md#response-by-the-author-of-the-reviewed-work); fix the accepted ones (P1: clock and press retiming, speculative checksums, rejected-press cancellation, reconnect bootstrap; P2: online drift policy, tick-boundary convention, checkpoint fixture). A fix that would change an owner decision (Q-NET-4 float rule, Q-NET-7 thresholds) or needs files outside this row goes back to the owner as a question before any code. | `docs/NET_PROTOCOL_V1.md`, `fixtures/net/**`, `tools/duel-audit/`, `tests/unit/net-*.test.ts` (Q-NET-6), and the response section of the review | Responses recorded for all seven findings; `pnpm typecheck`, `pnpm test`, `pnpm build` pass, including `tests/unit/net-protocol.test.ts` and `tests/unit/net-corpus.test.ts`; corpus re-recorded if its contract changes (≤ 5 MB, Q-NET-8) | NET-01.2 review `009d1b6` |
| NET-01.2.2 | Reviewer | Codex round-2 re-review of the NET-01.2.1 responses and fixes. | `docs/reviews/` | Verdict recorded in `docs/reviews/`; NET-01.2 is settled only when this review accepts it | NET-01.2.1 |
| NET-01.2.3 | Netcode | Owner-authorized correction after the two-round limit (owner disposition 2026-12-12): answer round-2 findings R2.1–R2.5 of the [NET-01.2 review](../../reviews/2026-12-12-codex-net-01-2.md#round-2) as Accepted, Adapted or Declined in its round-2 response section and correct the contract, reference, fixtures and regression tests (settled checkpoint reconciliation, connection fencing and reconnect lifecycle, server boundary and application order, clock pacing and startup, checkpoint verification). Q-NET-4, Q-NET-7, ADR-0011, `stateHash` 1 and the corpus are preserved. | `docs/NET_PROTOCOL_V1.md`, `fixtures/net/**`, `tools/duel-audit/`, `tests/unit/net-*.test.ts` (Q-NET-6), the round-2 response section of the review, this row | Responses recorded for R2.1–R2.5 with commits; Codex's probes and new adversarial traces pass with negative controls; `pnpm typecheck`, net tests, `pnpm test`, `pnpm build`, `pnpm test:legacy`; returned to the owner for final disposition (no automatic third review) | NET-01.2.2 review `523837f` |
| NET-01.2.4 | Reviewer | Non-blocking check (owner Q25 B, 2026-12-12) of NET-01.2.3 (`4be6a4b`, `a809361`, `b577e81`, `c78f1d1`, `527ae67`) against R2.1–R2.5: rerun the round-2 probes and the new traces with their negative controls, and confirm Q-NET-4, Q-NET-7, the 1 cm full-resync rule, `stateHash` 1 and the corpus are unchanged. Review only; no contract or code edits. | `docs/reviews/` (a new file linking the round-1/round-2 review) | Verdict recorded in `docs/reviews/`. NET-01.2 stays settled whatever the verdict; a new P1 returns to the owner as a question, with no automatic fix round | NET-01.2.3; done 2026-12-12 (`6f2de49`, changes requested: P1 and P2) |
| NET-01.2.5 | Netcode | Owner Q26 (2026-12-12): answer P1 and P2 of the [NET-01.2.4 check](../../reviews/2026-12-12-codex-net-01-2-4.md#findings) as Accepted, Adapted or Declined in its response section. P1: the checkpoint replay stops when the scratch tick cannot advance (all local racers finished before the boundary) and classifies the missing settled state through the existing recovery path, for scheduled checkpoints and resync replies; regression through the race finish ([OI-9](../../OPEN_ISSUES.md)). P2: the checkpoint consistency check compares the full relayed command, ability included, with a live checkpoint fixture whose ability differs. Q-NET-4, Q-NET-7, ADR-0011, the 1 cm rule, `stateHash` 1, message fields and the corpus are preserved. | `docs/NET_PROTOCOL_V1.md`, `fixtures/net/**`, `tools/duel-audit/`, `tests/unit/net-*.test.ts` (Q-NET-6), the response section of the NET-01.2.4 review, this row | Codex's finish-boundary probe completes and its negative control reproduces the hang; the ability-mismatch fixture is rejected; `pnpm typecheck`, net tests, `pnpm test`, `pnpm build`, `pnpm test:legacy` 30/30; corpus replays bit-exactly. No Codex recheck (Q26); then the PM archives this plan | NET-01.2.4; done 2026-12-12 (`9d67324`: traces 24–26, OI-9 closed) |
| NET-01.3 | Netcode | Recorder `tools/duel-audit/record-net-corpus.mjs` driving the current TypeScript room simulation with scripted lines and presses. Saves lines, presses, a per-tick state hash (float64 bits) and a full state snapshot every 300 ticks for first-divergence reports. The hash is computed in the tool; `src/core` is not changed. Coverage: all ten registered circuits at 1, 2, 4 and 6 seats, plus 3 and 5 seats on two circuits; at least one race with contacts, a recovery, a Hop and a hazard crash. | `tools/duel-audit/record-net-corpus.mjs`, `fixtures/net/corpus/**`, `tests/unit/net-corpus.test.ts` (Q-NET-6) | Corpus replays bit-exactly in Vitest; `pnpm test:legacy` matches HEAD; corpus ≤ 5 MB in git (Q-NET-8); typecheck/test/build | none (queued after NET-01.2) |

## Bake-off pass thresholds (Q-NET-7, approved 2026-12-12; recorded in ADR-0011)

Measured at 150 ± 40 ms round trip with 1 % loss (NET-03.4 also reports 50 and 250 ms):

| Metric | Pass |
| --- | --- |
| Visible correction | p95 ≤ 0.04 m |
| Rival position error against server truth | p95 ≤ 0.25 m |
| Own-car press-to-response | ≤ 1 rendered frame |
| Data per seat | ≤ 2 KB/s |
| Server CPU | At least two four-seat rooms on the chosen plan |
| Drift | 0 full resyncs per 100 races |
| Feel | Owner passes it on two iPhones |

## Owner decisions (2026-12-12)

- **Q-NET-6 A:** Netcode has a standing exception for `fixtures/net/**`, `tools/duel-audit/` and `tests/unit/net-*.test.ts`
  for NET-01.2 and NET-01.3 (instead of splitting each into Netcode and Developer turns).
- **Q-NET-7:** the thresholds above, as drafted by the PM.
- **Q-NET-8 A:** the committed corpus stays at most 5 MB in total, compressed if needed.
- **Q-NET-9 yes:** if A and B both pass the bake-off, A is chosen unless the owner prefers B on feel.
- **Q-NET-10 yes:** ADR-0011 supersedes no existing ADR; the NET-03.4 record adds an ADR that supersedes 0001 and 0002 for the Unity stack only.
- **Q25 B (later 2026-12-12):** NET-01.2 is settled as corrected by NET-01.2.3, after the two-round review limit. Codex
  checks NET-01.2.3 once (NET-01.2.4) without blocking U0.1 or NET-02; this plan moves to `archive/` after that check.
- **Q26 (later 2026-12-12):** the NET-01.2.4 findings get one targeted Netcode fix (NET-01.2.5) after U0.1, with no
  Codex recheck; this plan moves to `archive/` after NET-01.2.5 instead.
- **Q20:** preferred agents: Claude Code for PM and Netcode items; Codex reviews NET-01.2 (see the
  [Next queue](../PROGRESS.md#next-queue)).

## Out of scope

Unity, C#, the .NET server, Photon, and any change to the live room protocol or Render configuration (NET-02 onward,
after U1).
