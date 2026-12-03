# Speed Cup

Player-facing name (CUP-03). This file keeps its path. A group races three circuits before a deadline, one counted run per circuit, on their own devices and at their own time. Multiplayer → **Speed Cup ↗** creates a cup or opens one from its link (`?cup=TIGER7`).

Join codes are one everyday word plus a digit (CUP-04), the same shape as private-race codes. Older 6–10 character cup ids still open. Enter a code in the first row of the Speed Cup menu, or open the invite link. The Home button in the header returns to the game menu.

Drawing time is a cup setting: 15, 30 or 60 seconds, **30 by default** (CUP-02). The clock starts when that visit's drawing phase starts and stays visible during sector view and a pending line lock. At zero, a usable partial is completed with the reference line and submitted. If the lock fails after expiry, the cup keeps the original drawing as a draft when it can save it. A drawing that is too short stays a draft.

A drawing left before the line locks is a draft (CUP-01). Choose Resume drawing to pick up at the glowing endpoint of a whole-lap or sector draft, or choose Draw again for a fresh line. Drafts leave the counted attempt available. A line the server has locked stays the one counted run. **Record this run** settles it. Reconnecting cannot add a second result.

## Rules
- The creator picks a name, three different circuits (tap circuit cards in race order; a fourth tap replaces the third), 1–3 laps (2 by default) and a deadline of 1, 3 or 7 days. The create, join and cup screens use the Race Setup frame (`src/presentation/setup-parts.ts`). Up to 16 drivers join from the link with their own name and paint.
- **One counted run per circuit, no practice.** Draw your line; when the countdown starts the line is locked with the server: that is the attempt. A locked run has no restart and no new line, and leaving it still counts it.
- The game sends the Hop and Thrust ticks at the finish. The room server compiles the locked line itself and re-simulates the run with those presses; the time it computes is the run's time (a time a device claims is ignored). The simulation is deterministic, so an honest run gets exactly the time its driver saw. If the presses never arrive (app closed, phone locked, connection lost), the server races the locked line with the presses it received once the run's time is up.
- **Points per circuit by place:** 10, 6, 4, 3, 2, 1, then 0. Equal times share the place. A run that does not finish gets no place and no points.
- **Standings:** total points, then circuits finished, then the lower total time.
- After your own counted run on a circuit you can watch any other driver's run there: the game replays their line and presses locally. Lines are never in the cup view, and a run cannot be watched before your own.
- At the deadline the results become final. Cups are deleted 30 days after their deadline.
- A cup pins the rules, compiler and circuit versions it was created with. After a game or server update that changes them, the cup stays viewable but takes no new runs.

## Server
The cup API runs on the Private Duels room server (`server/cup/`, HTTP under `/cup`, open CORS, a per-device token per cup stored only as a SHA-256 hash, per-address rate limits). Re-simulations run one at a time in small slices so live duel rooms keep their 60 Hz steps. `/health` reports `cup: 1` when cups are available, `null` otherwise (the game then says Speed Cup is not available).

Storage:
- **Production:** Postgres via `DATABASE_URL` (Neon Free: create a project, copy its connection string with `sslmode=require`, and set it as `DATABASE_URL` on the Render service). Tables are created on start. Neon scales to zero when idle; the first request after a pause waits for it to wake.
- **Tests and local play:** `CUP_MEMORY=1` keeps cups in memory (lost on restart). The duel test server sets it.

## Tests
- `tests/unit/cup.test.ts`: scoring, the service rules (one counted run, the server's time equals a local race of the same line and presses, watching after your own run, overdue runs, deadline, versions, retention) and the HTTP API.
- `tests/unit/cup-store.test.ts`: one storage contract for memory and Postgres (`CUP_TEST_DATABASE_URL=postgres://… npx vitest run tests/unit/cup-store.test.ts` against a disposable database).
- `tests/duels/cup.spec.ts` covers counted races, replay and standings, plus code entry, lobby layout and Home on phone-size portrait and landscape viewports.
