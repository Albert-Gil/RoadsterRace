# Owner steps: online fixes, capacity, load time, paddock, more circuits, Weekend Cup

Status (2026-11-28): stages 1–2 and the own-car hotfix are on GitHub main; stages 3 (paddock) and 4 (six circuits) are delivered as bundles; stage 5 (Weekend Cup) follows once verified.

## Push order
1. `stage3-paddock.bundle` → main 8bad216 (from fcd4ef0).
2. `stage4-circuits.bundle` → main 4f20d43 (from 8bad216).
3. `stage5-weekend-cup.bundle` (from 4f20d43), after the Neon steps below or before them: without `DATABASE_URL` the game says the Weekend Cup is unavailable and nothing else changes.

Each: `git fetch .\artifacts\claude-updates\<bundle> main`, `git merge --ff-only FETCH_HEAD`, `git push origin main` from the RoadsterRace folder.

## After each push
- The release run: `private-duels` (now up to ~45 min), `browser` (4 groups), `deploy`, `public-smoke` (its summary prints the room server's `/stats`).
- If `private-duels` fails on the latency test, paste its log: each press prints the own-car display state.

## Neon (Weekend Cup storage, free)
1. Create a Neon project (Free plan) in the region nearest Render Oregon (e.g. AWS us-west-2).
2. Copy the connection string (it ends with `sslmode=require`).
3. Render → roadster-race-duels → Environment → add `DATABASE_URL` = that string → save and deploy.
4. Check `https://<room server>/health` shows `"cup":1`.

## Enabling circuits (`DUEL_EXTRA_VENUES`)
- Ids: `san-diego-fleet,orbital-launchyard,canyon-south-rim,la-nights,snowy-tahoe,capitan-yosemite,lax` (comma-separated, any subset).
- Read `/stats` after some rooms: `stepsLastHour.<circuit>.p95Ms` well under the 16.7 ms budget and `behindMs` near 0 mean it fits.
- Suggested order: Launchsite, LA Nights, Grand Canyon, then Fleet; Snowy Tahoe, Capitan Yosemite and LAX only if `/stats` shows room (weights 8.9–11.2 Newport rooms; the default budget is 9.2, so a heavy room runs alone).
- Tuning without code: `DUEL_CAPACITY` (budget in Newport rooms), `DUEL_WEIGHTS` (`lax=12,capitan-yosemite=10`), `DUEL_MAX_ROOMS`.

## Hardware checks (not possible in the cloud sandbox)
- iPhone: a Private Duel (paddock, invite, drawing, race, results, Race again / New lines) and a Fleet duel; a Weekend Cup counted run and a replay.
- PC: frame-time benchmark (`tools/benchmark-presentation.mjs`, as in the earlier plan).
- First load on a real phone (Home should appear well before the 3D scene).
