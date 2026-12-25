# Komyut brand

**Idea.** Jepoy is a jeepney with a face: the windshield is his eyes, the grille his grin, the signboard his cap. He is the O in the wordmark, the app icon, the intro and the one who speaks up when something happens.

| Colour | Hex | Use |
|---|---|---|
| Signboard yellow | `#FFC61A` | brand field: intro, login, profile, app icon, route signs, selection |
| Ultramarine | `#1733C9` | actions, Jepoy, jeepneys |
| Ink | `#0E1533` | text, outlines, toasts |
| Red | `#E8442E` | small accents, counts |

Traffic colours on the map mean traffic and nothing else.

**Type.** Titan One for the wordmark and headings, Barlow for the interface, Barlow Condensed for route signs (all SIL Open Font License, in `SakaynectApp/Resources/Fonts`).

**Files.** Don't edit the generated images by hand.
- `tools/build_brand.py` draws the logos, Jepoy's layers, scenes and icons as SVG (needs `fonttools`).
- `tools/render_vehicles.mjs` renders the 3D vehicles in `vehicles.html` for the map (48 directions each) and as portraits. It needs a folder with `three` installed: `node brand/tools/render_vehicles.mjs <folder>`.
- The letter positions in the animated logo (`SakaynectApp/Controls/LogoStage.cs`) match `wordmark()` in `build_brand.py`.
