# Komyut brand

**Idea.** The word is the vehicle: the letters of KOMYUT are bent into the body of a jeepney, with a roof, a hood, painted stripes and wheels, and someone looking out of the O. Jepoy is the character. He wears headphones and holds a phone for commuters, and a cap, moustache and towel for drivers. Without a costume he is the app icon.

| Colour | Hex | Use |
|---|---|---|
| Signboard yellow | `#FFC61A` | brand field: intro, login, profile, app icon, route signs, selection |
| Ultramarine | `#1733C9` | actions, Jepoy, jeepneys |
| Ink | `#0E1533` | text, outlines, toasts |
| Red | `#E8442E` | small accents, counts |

Traffic colours on the map mean traffic and nothing else.

**Type.** Titan One for headings and as the base of the wordmark, Barlow for the interface, Barlow Condensed for route signs (all SIL Open Font License, in `SakaynectApp/Resources/Fonts`).

**Files.** Don't edit the generated images by hand.
- `tools/build_brand.py` draws the logos, Jepoy's layers, scenes and icons as SVG (needs `fonttools`).
- `tools/render_vehicles.mjs` renders the 3D vehicles in `vehicles.html` for the map (48 directions each) and as portraits. It needs a folder with `three` installed: `node brand/tools/render_vehicles.mjs <folder>`.
- The wheel positions in the animated logo (`SakaynectApp/Controls/LogoStage.cs`) match `WHEELS` in `build_brand.py`.
