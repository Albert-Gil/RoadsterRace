# Menu pictures

`build.mjs` makes everything in `../Resources/UI` except `Panel.asset`, `Theme.tss` and `Ui.uss`, and `../AppIcon.png`. It needs this repository's
Node packages and Chrome:

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
node "unity/Assets/RoadsterRace/Art/UI/Source~/build.mjs" <folder with the large pictures>
```

The folder holds pictures that are rendered larger than the mockup's own:

- `car-<paint>.png`, 1440 by 720 with a transparent ground: the car pictures of `docs/plans/pending/ux-14-layouts/studio/` at that size.
- `coastal-launch.png`, 1440 by 810: the web game's Newport Island in race setup's own view, High graphics, without its interface.

Origins and rights are in [`docs/ASSET_RIGHTS.md`](../../../../../../docs/ASSET_RIGHTS.md). Unity ignores this folder because its name ends in `~`.
