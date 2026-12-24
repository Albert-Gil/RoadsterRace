# Research for UX-14.5: menus and screens of today's best games

Done 2026-12-24 for the [redesign of the whole app](../../game-mode-consolidation.md#ux-145-redesign-of-the-whole-app-q249). Links were read that day.

## Main finding

**The approved style looks like Asphalt.** Dark navy, a red slanted header, a white winner row and condensed italics are what [Asphalt 9 shows after a race](https://interfaceingame.com/screenshots/asphalt-9-legends-race-end-leaderboard/); Need for Speed Heat and Disney Speedstorm are close. With the logo covered, the screens could belong to another racing game. What no other racing game has is the line you draw.

## Principles, and what the redesign does with them

| Principle | Evidence | In the redesign |
| --- | --- | --- |
| Show the game's own world behind a few large words, with one highlighted choice | Main menus seen on interfaceingame.com: Hades, Overwatch 2, Spider-Man 2, Need for Speed Heat, Hi-Fi Rush, Apex Legends. Territory Studio calls its Need for Speed work ["an image led front end"](https://territorystudio.com/project/need-for-speed/) | The menu is the starting grid of the chosen circuit; Draw flies the camera up to the drawing view |
| Express what only your game has | [Lead UI designer of Metaphor: ReFantazio](https://www.gamesradar.com/games/jrpg/the-lead-ui-designer-on-metaphor-refantazio-had-never-designed-for-a-game-before-he-just-rolled-up-and-made-some-of-the-best-ui-ive-ever-seen-in-a-jrpg); [Beastieball](https://gamedeveloper.com/art/deep-dive-developing-a-clear-and-consistent-visual-language-in-the-ui-of-beastieball): one shape, one motif, one palette | The pace-coloured line is the only ornament: active tab, the three ways to race, tour and medal progress |
| Style must not cost legibility | Atlus: such menus are ["really annoying" to design, and Persona 5's first version was "impossible to read"](https://www.pcgamer.com/games/rpg/persona-series-director-says-atluss-flashy-menus-are-actually-really-annoying-to-design) | Plain solid panels; every text measured against the picture behind it |
| Play first | [Nintendo on Mario Kart World](https://www.nintendo.com/en-gb/News/2025/May/Ask-the-Developer-Vol-18-Mario-Kart-World-Chapter-4-2832777.html): choose the players and "get started right away"; Apple: [Designing for games](https://developer.apple.com/design/human-interface-guidelines/designing-for-games.md), [play is the most dominant element](https://developer.apple.com/videos/play/wwdc2017/811/) | One tap from opening the app to drawing |
| Group, and use one pattern everywhere | [Gameloft on Asphalt 8](https://www.gameloft.com/blog/players/modernizing-asphalt-8-airborne-uiux): it became overcomplicated; one play hub and one interaction pattern. Brawl Stars [moved buttons off its home screen](https://supercell.com/en/games/brawlstars/blog/release-notes/release-notes-august-2026). Warnings: [150+ slots in Mario Kart World's character screen](https://www.videogameschronicle.com/review/mario-kart-world-review/), [Gran Turismo 7's menus](https://digitaltrends.com/gaming/gran-turismo-7-review) | Three places (Race, Cups, Garage); white = chosen, red = go, everywhere |
| Few typefaces, large text | Marathon: ["fontslop"](https://www.gamesradar.com/games/fps/the-first-ever-fontslop-game-marathon-players-are-already-sick-of-looking-at-the-upcoming-bungie-shooters-eye-sore-ui), [confusing interface](https://www.pcgamer.com/games/fps/an-absolute-eyesore-marathons-biggest-issue-seems-to-be-its-poor-ui-design-thats-confusing-players-i-have-no-idea-where-im-at-what-im-looking-at); Apple [Typography](https://developer.apple.com/design/human-interface-guidelines/typography.md); [PocketGamer.biz](https://www.pocketgamer.biz/the-magic-that-makes-mobile-ui-look-good-and-feel-great/) on phone sizes; [scroll instead of shrinking](https://developer.apple.com/videos/play/wwdc2024/10085/) | One family, Archivo; nothing below 14 points; lists scroll |
| Controls where the thumbs are, menus at the top | Apple [Game controls](https://developer.apple.com/design/human-interface-guidelines/game-controls.md) and [WWDC26 session 358](https://developer.apple.com/videos/play/wwdc2026/358/) | Places on top; go, modes and options at the bottom |
| Quick, quiet, optional movement | [NN/g](https://nngroup.com/articles/animation-duration): 100–500 ms; [Zenless Zone Zero](https://www.hoyolab.com/article/27972591): strong visuals with minimal transitions; [Apple Design Awards 2026](https://www.apple.com/newsroom/2026/06/apple-reveals-winners-of-the-2026-apple-design-awards/): Pine Hearts praised for legible text and adjustable motion | Press 0.12 s, sheet 0.26 s, flight 0.7 s; Reduce Motion turns them off |
| Contrast | [Xbox guideline 102](https://learn.microsoft.com/en-us/gaming/accessibility/xbox-accessibility-guidelines/102): 4.5 to 1, large text 3 to 1 | Checked by `check.mjs` |

**Weak or missing evidence.** Forza Horizon 6: only a [player post](https://steamcommunity.com/app/2483190/discussions/0/839502506844426796/) about too many sub-menus and some [menu mods](https://www.nexusmods.com/forzahorizon6/mods/1202). Not seen: the menus of Gran Turismo 7, Persona, Forza Horizon 6, Mini Motorways and art of rally (only App Store pictures of the last two). Two sites refused automatic reading and were left alone.

## Building it in Unity 6000.3

- No blur of what is behind a panel, no skew, and gradients and shadows are still in development in UI Toolkit: [filters](https://docs.unity.com/en-us/engine/6000.3/manual/uitoolkits/uielements/uie-uss/uss-filter/built-in-filters), [transitions](https://docs.unity.com/en-us/engine/6000.3/manual/uitoolkits/uielements/uie-uss/properties/uie-transitions), [status November 2025](https://discussions.unity.com/t/ui-toolkit-development-status-and-next-milestones-november-2025/1698009), [comparison with uGUI](https://docs.unity.com/en-us/engine/6000.3/manual/uitoolkits/ui-system-compare.md), [what is new](https://docs.unity.com/en-us/engine/6000.3/manual/whats-new/unity63.md) (SVG import is built in).
- So the redesign uses solid panels, rounded corners, gradient pictures, moves and fades. Both frameworks can do these, so it does not depend on ADR-0013. The world behind the menu is the normal scene camera under the panel, not 3D inside the interface.

## Working with Claude Opus 5.6

- [Prompting guide](https://platform.claude.com/docs/en/build-with-claude/prompt-engineering/prompting-claude-opus-5-6), [effort](https://platform.claude.com/docs/en/build-with-claude/effort), [cookbook on visual design](https://platform.claude.com/cookbook/coding-prompting-for-frontend-aesthetics), [design through skills](https://claude.com/blog/improving-frontend-design-through-skills): it keeps visuals simple unless asked for more; name goals for type, colour, motion and background and the defaults to avoid; give the intent; use xhigh for long work; let it look at its own screenshots.

| Step | Skills | Note |
| --- | --- | --- |
| Design (this turn) | `game-ui-design:game-ui-design`, `game-ui-design:game-hud`; `craft-game-floors` (art direction, game shell); the visual guide inside `create-ui` | The Subframe connector of `game-ui-design` does not connect; mockups here replace it |
| Build (U3.2.5, U3.2.6, U3.3.4) | `unity:using-unity`, then its `ui-uitk` or `ui-ugui` (after session A decides ADR-0013), `unity-cli`, `unity-pipeline` | `create-ui` is written for Unity 6000.7 and later; check its advice against the 6000.3 manual, first of all Panel Renderer |
| Text | `optimize-text-mesh-pro` only with uGUI; `localize-unity-project` when languages are added | |
| Optional | Anthropic's `frontend-design` plugin | Not installed and not needed; only the owner turns plugins on |

## Files

`index.html` is the working mockup, `app.js` and `app.css` the screens, `page.js` and `page.css` the page around them. `capture.mjs` with `shots.json` takes the pictures from the real web game (not from other games), `pack.py` packs them, `approved.mjs` pictures the approved screens. `node check.mjs` checks layout and contrast, `node walk.mjs` taps through the mockup. Fonts: Archivo, [SIL Open Font License](fonts/OFL.txt), three fixed weights made with fontTools, digits of equal width by default.
