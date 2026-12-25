# Komyut brand

**Idea.** The logo is a jeepney with the name painted on its side. No faces, no mascot. Commuters see it in navy, drivers in black. Small and square places (app icon, search bar, toasts) use the same jeepney cut down to the k. Everything sits on white. No outlines, gradients or shadows on the logo.

**Message.** Traffic comes first: see which roads are clear, slow or jammed before you leave. Live vehicles, arrival times and friends are extras.

**Motion.** Everything rolls. In the intro one wheel hops into place, the second rolls out of it, the body lands on them and the name is painted on letter by letter. After that the jeepney drives in and out of screens, always to the left, and its wheels turn exactly as far as it travels.

| Colour | Hex | Use |
|---|---|---|
| Navy | `#0B2265` | logo, actions, route signs, selection |
| Black | `#0A0A0A` | text, wheels, the driver's jeepney, toasts |
| White | `#FFFFFF` | every background |
| Navy tints | `#E8EBF3`, `#C3CAD9` | quiet panels, things that are off |

Traffic colours (green, yellow, orange, red) mean traffic and nothing else. Red is also used for errors and for actions that can't be undone; green for "live".

**Type.** Gabarito ExtraBold for headings, Barlow for the interface, Barlow Condensed for route signs (all SIL Open Font License, in `SakaynectApp/Resources/Fonts`). The name in the logo is drawn, not typed.

**Files.** Don't edit the generated images by hand.
- `tools/build_brand.py` draws the logos, the jeepney's parts, scenes and icons as SVG (needs `shapely`).
- `tools/render_vehicles.mjs` renders the 3D vehicles in `vehicles.html` for the map (48 directions each) and as portraits. It needs a folder with `three` installed: `node brand/tools/render_vehicles.mjs <folder>`.
- The letter centres in `SakaynectApp/Controls/Jeep.cs` are printed by `build_brand.py`.
