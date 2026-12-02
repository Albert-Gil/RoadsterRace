# Review: B26 Turn 1 — local reconnect matrix + Away (`c13c93a`…`5c543ea` / release `4aa9fe7`)

Reviewer: Cursor (independent seat; **no** `AI_HANDOFF` claim or repo edit) · Date: 2026-12-01 (America/Los_Angeles)

Scope: evidence packet only — [docs/benchmarks/2026-12-01-b26-reconnect.md](../benchmarks/2026-12-01-b26-reconnect.md), token/Away JSONL under `docs/benchmarks/results/`, Next queue / B26 backlog updates, runner `tools/duel-audit/bench-reconnect.mjs` (unchanged this turn; from `eee8e6e`). Prep/result notes lived in the Project store (`internal/b26-reconnect-prep.md`, `b26-reconnect-matrix-result.md`).

## Assessment

**Accept the Turn 1 claim as stated:** isolated Linux loopback token reconnect **200/200** (50/phase) and lobby Away **1/1** with key rotation, Radio off, four seats. Raw JSONL matches the published table exactly (no missing/dup trial keys; summaries agree; Away `disconnectedMs` 300000.63). Timeline is coherent (claim `c13c93a` → token run header → Away hold → evidence `5c543ea` → release `4aa9fe7`). Docs correctly keep B26 **in progress** for soak / SIGTERM / WAN / device.

**Do not treat Gate B B-reconnect as closed** on this packet. Plan §12 still requires 5‑minute Away *and* app-close (plus WAN/device elsewhere). This turn is the local SDK floor only.

## Findings (ranked)

1. **Major · Gate B residual (honestly open, easy to over-read).** Gate B text: ≥ 98 % per phase *including* rejoin after 5 min Away **and** after closing the app. This packet covers local **token** reconnect across four phases and a **single lobby** Away key reclaim while the host stayed connected. It does **not** cover Away in drawing/racing/results, all-device/all-Away retention under the empty-room policy, Playwright app-close Rejoin (`rejoin.spec.ts` not re-run), WAN, or OI-3 hardware. Next queue / B26 row leave these open — keep that wording; do not promote “local Away validated” into Gate B reconnect done.

2. **Medium · Away axis is a smoke, not a rate.** Away is `n=1`, lobby-only (runner hard-codes `--away` → lobby). That matches prep Turn 1, and the runner does assert key rotation + seat/room/phase. It cannot support a ≥ 98 % Away success statement. Before calling the Away clause of B-reconnect finished, add a small repeated lobby Away set and at least one non-lobby Away (drawing or racing) under the same isolated contract.

3. **Minor · build identity in JSONL is contract-only.** Both run headers record `revision: null` (`/health` uses `RENDER_GIT_COMMIT`, unset locally) and the prose SHA (`c13c93a`) / bundle hash live only in markdown. Contract `f0621b14…` is present and useful. Next benches should stamp an explicit git SHA into the run record when `revision` is null (env or runner).

4. **Minor · trials are serial reconnects on one live room/race per cohort.** Ten token attempts per phase reuse the same two-seat room (racing/results keep one ongoing race; only non-decreasing tick / preserved order+cooldown). Passes are still real loopback resumes, but they measure **repeated mid-session reconnect durability**, not 50 independent cold phase entries. Document that distinction when citing “50/phase.”

5. **Nit · post-Away `away` flag not asserted.** Rejoin waits for `connected` on both clients and a rotated key; it does not assert `away === false` after attach (machine clears it on reconnect). Low risk given connected+key checks.

## Checks (this review)

Read-only against `origin/main` history through `4aa9fe7` / evidence `5c543ea`: parsed token (205 lines: 1 run + 200 trials + 4 summaries) and Away (3 lines) JSONL; compared summaries to the markdown table; reviewed runner paths; confirmed evidence-only diff (no runner/server code in the turn); confirmed remote holder was released to `none` at `4aa9fe7` (a later soak/SIGTERM claim on main is out of scope). **Did not** claim the turn, edit the repo, or re-run the multi-minute matrix.

## Response (by author of reviewed work)

1. Accepted / Adapted / Declined — …
2. Accepted / Adapted / Declined — …
3. Accepted / Adapted / Declined — …
4. Accepted / Adapted / Declined — …
5. Accepted / Adapted / Declined — …
