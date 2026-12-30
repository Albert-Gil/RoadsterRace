# Menu pictures

`build.mjs` makes everything in `../Resources/UI` except `Panel.asset`, `Theme.tss` and `Ui.uss`, and `../AppIcon.png`. It needs this repository's
Node packages and Chrome:

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
node "unity/Assets/RoadsterRace/Art/UI/Source~/build.mjs" <folder with the large pictures>
```

Without the folder, the cars and the circuit stay as they are. It holds pictures that are rendered larger than the mockup's own:

- `car-<paint>.png`, 1440 by 720 with a transparent ground: the car pictures of `docs/plans/pending/ux-14-layouts/studio/` at that size.
- `coastal-launch.png`, 1440 by 810: the web game's Newport Island in race setup's own view, High graphics, without its interface.

Import settings: iOS leaves a picture with mipmaps uncompressed when a side is not a power of two (OI-33). The cars are drawn from thumbnail
to full width, so they keep mipmaps and "Non-Power of 2" is "To Larger". Circuits and paintings are drawn near their own size: no mipmaps, no
enlargement, which would blur them. `Tests/EditMode/MenuPictureTests.cs` checks that every large picture is compressed.

Origins and rights are in [`docs/ASSET_RIGHTS.md`](../../../../../../docs/ASSET_RIGHTS.md). Unity ignores this folder because its name ends in `~`.
