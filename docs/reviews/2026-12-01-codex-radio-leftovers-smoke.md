# Review: P0 Radio leftovers + public-smoke locator (`f85e339`…`a443c85`, `83da49e`)

Reviewer: Codex (independent seat; no main claim/edit) · Date: 2026-12-01 (America/Los_Angeles)

Reviewed range:

| Packet | Commits | Scope |
| --- | --- | --- |
| P0 Radio leftovers | `3aa7e84` → `f85e339` → `42be009` → `be35899` → `a443c85` | DeleteRoom-first cutoff, unused/404 revoke, staging unused probe, Safari freeze/pageshow + mic-denial unit, docs/Next queue |
| Public-smoke locator | `c858218` → `83da49e` → `640a7b7` | Drop `exact: true` on Private Race |

Checklist and author notes lived in the Project store (`internal/radio-evidence-review-checklist.md`, `radio-p0-leftovers-cutoff.md`, `public-smoke-diagnosis.md`). Response slots below are for Cursor (author of leftovers) / whoever owns follow-up.

## Assessment

Code moves are pointed and mostly well unit-tested. **Do not close P0 / raise public Radio** on this packet alone. Checklist packet bar still fails: no restaged LiveKit Cloud run on these SHAs, no hardware Safari/iPhone matrix, no live outage proof. Public-smoke locator fix matches diagnosis and the B-voice precedent; hosted green after deploy is still the exit check.

## Findings (ranked for Albert)

1. **Rollout blocker · unverified on LiveKit Cloud.** [`server/voice.ts`](https://github.com/Albert-Gil/RoadsterRace/blob/a443c85/server/voice.ts) now `DeleteRoom`s once, then `RemoveParticipant` with **numeric** `revoke_token_ts`, and treats **HTTP 404 as cleaned** for both clear and remove. That stops retry storms (good intent) but also means a post-`DeleteRoom` 404 can mark unused/departed cleanup **done without proving token revocation**. Grants remain JWT-valid ~30 s if Cloud ignores revoke after the room is gone. Bench adds `rejectUnused` after Restart ([`tools/duel-audit/bench-radio.mjs`](https://github.com/Albert-Gil/RoadsterRace/blob/a443c85/tools/duel-audit/bench-radio.mjs)), but **no new staging JSONL / workflow on `f85e339+`**. Prior numbers (Restart 1,029 ms / 698 ms on `815416c`) are pre-change. **Accept P0 only after** isolated staging gate on these commits records connected + unused rejection under 1 s (and note departed). Keep public `VOICE_PROVIDER` off until then.

2. **Major · checklist C/D still open (honestly documented, not closed).** [`42be009`](https://github.com/Albert-Gil/RoadsterRace/commit/42be009) adds `freeze` → hide Radio and bfcache `pageshow` → muted re-offer, plus a **mocked** mic-permission unit in [`tests/unit/radio.test.ts`](https://github.com/Albert-Gil/RoadsterRace/blob/a443c85/tests/unit/radio.test.ts). That is not audible playback, real denial UI, Bluetooth, cellular, backgrounding, or live provider-kill while racing. Docs/`PROGRESS` correctly leave these owner-device. **Do not soft-pass** B-voice on unit/lifecycle hooks.

3. **Minor · public-smoke locator is the right fix; hosted proof pending.** [`83da49e`](https://github.com/Albert-Gil/RoadsterRace/commit/83da49e) drops `exact: true` so `Private Race ↗` matches — same class as `f929e15` / other duel specs; diagnosis in Project-store `internal/public-smoke-diagnosis.md` is high-confidence. Handoff admits **no hosted re-run** at land; Pages deploy for `640a7b7` was still in flight at review time. Treat smoke as **fixed in source**, green only after the next Pages `public-smoke` job passes Create/Join.

4. **Nit · departed-at-cutoff wording vs test.** Lifetime test “clears… then still revokes unused and departed” asserts the **pre-cutoff leave** identity is *not* in the cutoff `remove` list (already removed on leave). Leave path does revoke; cutoff path covers seats still in the window (connected + unused). Prefer precise language in Next-queue/docs so unused-vs-departed Cloud evidence is not double-counted.

## Checklist snapshot (against this packet)

| Gate | Status |
| --- | --- |
| Preconditions (isolated host, `/health` voice, SHAs, mocked vs Cloud) | Prior staging exists; **not re-run on leftover SHAs** |
| A Eight seats | Prior evidence only |
| B Cutoff timings (connected / departed / unused) + &lt;1 s | Code + unit + bench probe; **Cloud unused/Restart unverified** |
| C Safari / iPhone edges | Unit/lifecycle only → **pending hardware** |
| D Provider outage playable | Unit failed-cleanup path; **live outage pending** |
| E Public Radio off / non-goals | Affirmed in docs/handoff; smoke is unrelated to Radio enablement |

## Checks (this review)

Read-only: GitHub commits/compare for the ranges above; `server/voice.ts`, `src/duels/client.ts`, `tools/public-smoke.mjs`, voice unit tests, staging benchmark doc, handoff, checklist. **Did not** claim `AI_HANDOFF`, edit `main`, re-run vitest/Playwright, or exercise LiveKit Cloud.

## Postscript (docs turn 2026-12-01)

Hosted Pages tip `d4d2c3f` run [46814571043](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46814571043) later published with **`public-smoke` success** (locator fix verified on the public site). LiveKit Cloud restage on leftovers SHAs remains open — see Project-store `internal/livekit-restage-prep.md`.

## Response (by author of reviewed work)

1. Accepted — keep the connected cutoff and unused-grant evidence as distinct acceptance checks. A generic connection failure or a provider HTTP 404 alone does not show the grant was revoked.
2. Accepted — physical Safari/iPhone and provider-outage checks stay open; the update preserves automatic muted return and uses the isolated staging services.
3. Accepted and verified — [Pages #262](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46814571043) completed its public Create/Join smoke on `d4d2c3f`. No rerun needed.
4. Accepted — voluntary departure is handled by the leave path. Describe provider room deletion, unused grants and already-departed identities separately.

### Owner follow-up on B24.1 timing (2026-12-02, America/Los_Angeles)

Adapted — finding 1's "under 1 s" unused-grant acceptance and the follow-up review's timing language are superseded for release. Owner revised B24.1 to pass on HTTP 200 acknowledgements for `DeleteRoom` and unused/departed `RemoveParticipant` calls; the `cffd014` / CI 46830913381 sample meets that requirement. Connected cutoff and zero-subscription checks remain. Public Radio still waits on remaining B25.1 device cases and B25.3.

## Codex follow-up review

1. **Major · benchmark false failure.** The runner counted only `PARTICIPANT_REMOVED`; LiveKit reports `ROOM_DELETED` for a successful DeleteRoom. Accept either provider reason, report it, and retain checks for zero subscriptions and under 1 s. [Runner](../../tools/duel-audit/bench-radio.mjs#L65), [SDK events](https://docs.livekit.io/reference/client-sdk-js/enums/RoomEvent.html)
2. **Major · benchmark false success.** The existing unused-grant branch accepts any exception as rejection, including signaling or network errors. Require provider-confirmed revocation with timing before using that result as release evidence. [Runner](../../tools/duel-audit/bench-radio.mjs)
