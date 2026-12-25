# Komyut brand

**Idea.** One word, one dot, one character. The word is lowercase komyut in heavy custom letters; the o is a wheel and its hub is the blue "you are here" dot from the map. Jepoy is a jeepney seen from the front in flat shapes: the windshield is his eyes, the grille is his grin. Commuters see him in blue with headphones; drivers see him in red with a cap and moustache. Undressed, he is the app icon. No outlines, gradients or shadows on any of it.

**Motion.** Everything starts from the dot or the o: it drops, the letters spring out of it, Jepoy pops up on top of the word.

| Colour | Hex | Use |
|---|---|---|
| Signboard yellow | `#FFC61A` | brand field: intro, login, profile, app icon, route signs, selection |
| Ultramarine | `#1733C9` | actions, Jepoy, jeepneys |
| Ink | `#0E1533` | text, outlines, toasts |
| Red | `#E8442E` | small accents, counts |

Traffic colours on the map mean traffic and nothing else.

**Type.** Gabarito ExtraBold for headings, Barlow for the interface, Barlow Condensed for route signs (all SIL Open Font License, in `SakaynectApp/Resources/Fonts`). The wordmark is drawn, not typed.

**Files.** Don't edit the generated images by hand.
- `tools/build_brand.py` draws the logos, Jepoy's layers, scenes and icons as SVG (needs `shapely`).
- `tools/render_vehicles.mjs` renders the 3D vehicles in `vehicles.html` for the map (48 directions each) and as portraits. It needs a folder with `three` installed: `node brand/tools/render_vehicles.mjs <folder>`.
- The letter centres in the intro (`SakaynectApp/Controls/LogoStage.cs`) are printed by `build_brand.py`.
