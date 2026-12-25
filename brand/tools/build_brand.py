"""Generates every Komyut brand and app SVG from one set of shapes, so proportions stay consistent.
Run: python brand/tools/build_brand.py   (needs: pip install fonttools)"""
from pathlib import Path
from fontTools.ttLib import TTFont
from fontTools.pens.svgPathPen import SVGPathPen
from fontTools.pens.transformPen import TransformPen

ROOT = Path(__file__).resolve().parents[2]
APP = ROOT / "SakaynectApp/Resources"
BLUE, INK, YELLOW, WHITE, PLUM, TEAL, GLASS = "#1733C9", "#0E1533", "#FFC61A", "#FFFFFF", "#A3216B", "#0B6E78", "#BFD0FF"
FONT = TTFont(APP / "Fonts/BarlowCondensed-ExtraBold.ttf")


def text(s, x, y, size, fill, spacing=0.0):
    """Text as outlines, so it renders the same everywhere. Returns (svg, width)."""
    k = size / FONT["head"].unitsPerEm
    glyphs, cmap, out, cx = FONT.getGlyphSet(), FONT.getBestCmap(), [], x
    for ch in s:
        name = cmap[ord(ch)]
        pen = SVGPathPen(glyphs, ntos=lambda v: f"{v:.2f}".rstrip("0").rstrip("."))
        glyphs[name].draw(TransformPen(pen, (k, 0, 0, -k, cx, y)))
        out.append(pen.getCommands())
        cx += glyphs[name].width * k + spacing
    return f'<path fill="{fill}" d="{"".join(out)}"/>', cx - x - spacing


def rect(x, y, w, h, r, fill):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{r}" fill="{fill}"/>'


def circ(x, y, r, fill):
    return f'<circle cx="{x}" cy="{y}" r="{r}" fill="{fill}"/>'


def path(d, fill):
    return f'<path fill="{fill}" d="{d}"/>'


def svg(w, h, *parts):
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}">{"".join(parts)}</svg>\n'


def jeep_front(body=WHITE, cut=BLUE, sign=YELLOW, sign_text=INK):
    """The mark: a jeepney seen head-on, signboard over a split windshield. 100 x 100 box."""
    return "".join([
        path("M22 14 Q50 5 78 14 L83 24 H17 Z", body),                       # roof
        rect(13, 22, 74, 17, 4, sign),                                          # karatula
        text("KOMYUT", 23.6, 35.6, 17, sign_text, 0.7)[0],
        path("M18 42 H82 L86 62 H14 Z", body),                                 # windshield frame
        path("M23 46 H48 V59 H20.5 Z", cut), path("M52 46 H77 L79.5 59 H52 Z", cut),
        path("M9 62 H91 Q94 62 94 65 V84 Q94 87 91 87 H9 Q6 87 6 84 V65 Q6 62 9 62 Z", body),   # hood
        circ(21, 74, 7.6, cut), circ(79, 74, 7.6, cut), circ(21, 74, 4.4, sign), circ(79, 74, 4.4, sign),
        *[rect(35.5 + i * 6.2, 67, 3.6, 15, 1.4, cut) for i in range(5)],     # grille
        rect(12, 89, 16, 7, 2.5, body), rect(72, 89, 16, 7, 2.5, body),        # tyres
    ])


def g(inner, x=0, y=0, k=1.0):
    return f'<g transform="translate({x} {y}) scale({k})">{inner}</g>'


def jeep_front_small(body=WHITE, cut=BLUE, sign=YELLOW):
    """Same mark without lettering, for sizes where the sign text would be mush."""
    return jeep_front(body, cut, sign, "none")


def wordmark(x, y, size, fill, dot):
    """KOMYUT with the O drawn as a route stop."""
    k, wk = text("K", x, y, size, fill)
    cap = size * 0.7
    r = cap / 2
    ox = x + wk + size * 0.025 + r
    ring = f'<circle cx="{ox:.2f}" cy="{y - r:.2f}" r="{r * 0.73:.2f}" fill="none" stroke="{fill}" stroke-width="{r * 0.54:.2f}"/>'
    rest, wr = text("MYUT", ox + r + size * 0.045, y, size, fill, size * 0.012)
    return k + ring + circ(round(ox, 2), round(y - r, 2), round(r * 0.25, 2), dot) + rest, ox + r + size * 0.045 + wr - x


# ---- side-view vehicles, 160 x 96, ground at y=90 ----
def wheel(x, r=11):
    return circ(x, 90 - r, r, INK) + circ(x, 90 - r, r * 0.45, "#C9D2E6")


def jeepney():
    return "".join([
        path("M10 22 Q12 16 20 16 H108 Q116 16 120 22 L124 28 H8 Z", BLUE), rect(28, 10, 66, 5, 2, "#8FA2F5"),   # roof, rack
        path("M10 28 H122 L132 50 H150 Q156 50 156 57 V78 H10 Q6 78 6 74 V34 Z", BLUE),
        path("M16 33 H100 V50 H16 Z", GLASS), *[rect(x, 33, 3.4, 17, 0, BLUE) for x in (35, 55, 75)],
        path("M106 33 H118 L126 50 H106 Z", GLASS),
        rect(108, 19, 20, 8, 2, YELLOW), path("M6 57 H156 V63 H6 Z", YELLOW), path("M6 65 H156 V68 H6 Z", WHITE),
        rect(150, 54, 7, 8, 2.5, YELLOW), rect(152, 70, 8, 7, 2, "#C9D2E6"), rect(2, 70, 8, 7, 2, "#C9D2E6"),
        wheel(36), wheel(130)])


def bus():
    return "".join([
        path("M14 12 H142 Q152 12 154 22 L157 52 V76 Q157 80 153 80 H9 Q5 80 5 76 V21 Q5 12 14 12 Z", TEAL),
        path("M11 24 H112 V48 H11 Z", GLASS), *[rect(x, 24, 3.4, 24, 0, TEAL) for x in (34, 59, 84)],
        path("M136 24 H147 L151 48 H136 Z", GLASS), rect(117, 24, 14, 50, 2, GLASS), rect(123.2, 24, 1.8, 50, 0, TEAL),
        rect(132, 14, 18, 7, 2, YELLOW), path("M5 56 H114 V62 H5 Z", YELLOW), rect(151, 62, 6, 7, 2, YELLOW),
        wheel(34), wheel(134)])


def tricycle():
    return "".join([
        path("M18 26 Q20 16 32 16 H94 Q104 16 108 26 L111 32 H15 Z", PLUM),
        path("M20 32 H104 V72 Q104 76 100 76 H24 Q18 76 18 70 Z", PLUM), path("M27 38 H60 V54 H26 Z", GLASS), path("M66 38 H97 V54 H66 Z", GLASS),
        path("M18 59 H104 V65 H18 Z", YELLOW), rect(76, 19, 24, 9, 2, YELLOW),
        path("M96 60 L122 56 L130 40 H124 V35 H138 L148 72 H142 L134 54 L126 68 H96 Z", INK),       # motorcycle frame
        path("M100 50 H120 Q122 50 121 54 L119 58 H100 Z", INK), circ(136, 47, 4.4, YELLOW),
        wheel(44, 10), wheel(104, 12), wheel(146, 12)])


VEHICLES = {"jeepney": jeepney(), "bus": bus(), "tricycle": tricycle()}
ROUTE = "M-10 150 C 60 150 70 60 150 74 S 240 160 330 96"


def scene(main):
    """Empty/error-state picture: one subject on a route line."""
    return svg(320, 180, f'<path d="{ROUTE}" fill="none" stroke="#DCE3F5" stroke-width="20" stroke-linecap="round"/>',
               f'<path d="{ROUTE}" fill="none" stroke="{WHITE}" stroke-width="2.5" stroke-dasharray="10 10"/>', main)


def stop(x, y, fill=BLUE):
    return path(f"M{x} {y} C{x-6} {y-16} {x-20} {y-22} {x-20} {y-38} A20 20 0 1 1 {x+20} {y-38} C{x+20} {y-22} {x+6} {y-16} {x} {y} Z", fill) + circ(x, y - 38, 8, YELLOW)


def person(x, y, fill, k=1.0):
    return g(circ(0, -46, 11, fill) + path("M-18 0 V-14 Q-18 -31 0 -31 Q18 -31 18 -14 V0 Z", fill), x, y, k)


def icon(d, extra=""):
    """24px line icons, one 2px stroke weight."""
    return lambda color: svg(24, 24, f'<g fill="none" stroke="{color}" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="{d}"/>{extra}</g>')


ICONS = {
    "map": icon("M9 4 3 6.5v13L9 17l6 3 6-2.5v-13L15 7 9 4zM9 4v13M15 7v13"),
    "friends": icon("M15.5 20v-1.5a4 4 0 0 0-4-4h-4a4 4 0 0 0-4 4V20M16 4.3a3.5 3.5 0 0 1 0 6.4M21 20v-1.5a4 4 0 0 0-3-3.8", '<circle cx="9.5" cy="7.5" r="3.5"/>'),
    "profile": icon("M4.5 20.5a7.5 7.5 0 0 1 15 0", '<circle cx="12" cy="8" r="4"/>'),
    "locate": icon("M12 2v3M12 19v3M2 12h3M19 12h3", '<circle cx="12" cy="12" r="7"/><circle cx="12" cy="12" r="2"/>'),
    "traffic": icon("M12 6.5v.01M12 12v.01M12 17.5v.01M7 7H4a3 3 0 0 0 3 3M7 14H4a3 3 0 0 0 3 3M17 7h3a3 3 0 0 1-3 3M17 14h3a3 3 0 0 1-3 3", '<rect x="7" y="2.5" width="10" height="19" rx="3"/>'),
    "search": icon("M20.5 20.5 16 16", '<circle cx="10.5" cy="10.5" r="7"/>'),
    "close": icon("M6 6l12 12M18 6 6 18"),
    "back": icon("M15 5l-7 7 7 7"),
    "eye": icon("M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z", '<circle cx="12" cy="12" r="3"/>'),
    "eyeoff": icon("M4 4l16 16M10 5.2A10 10 0 0 1 12 5c6.400 0 10 7 10 7a17 17 0 0 1-3 3.900M6.300 6.800A16 16 0 0 0 2 12s3.600 7 10 7a10 10 0 0 0 4.500-1M9.900 9.900a3 3 0 0 0 4.200 4.200"),
    "add": icon("M12 5v14M5 12h14"),
    "plus": icon("M12 5v14M5 12h14"),
    "minus": icon("M5 12h14"),
}


def save(p, s):
    p.parent.mkdir(parents=True, exist_ok=True)
    p.write_text(s, encoding="utf-8", newline="\n")


def main():
    logo, img = ROOT / "brand/logo", APP / "Images"
    # primary: mark in its tile + wordmark; reversed for dark; mono; wordmark only
    tile = lambda: rect(0, 0, 120, 120, 28, BLUE) + g(jeep_front(), 14, 13, 0.92)
    wm, w = wordmark(144, 92, 92, INK, YELLOW)
    save(logo / "komyut-primary.svg", svg(round(144 + w), 120, tile(), wm))
    wr, _ = wordmark(144, 92, 92, WHITE, YELLOW)
    save(logo / "komyut-reversed.svg", svg(round(144 + w), 120, rect(0, 0, 120, 120, 28, WHITE) + g(jeep_front(BLUE, WHITE), 14, 13, 0.92), wr))
    wo, ww = wordmark(2, 72, 100, BLUE, YELLOW)
    save(logo / "komyut-wordmark.svg", svg(round(ww + 4), 76, wo))
    mono, _ = wordmark(2, 72, 100, INK, INK)
    save(logo / "komyut-wordmark-mono.svg", svg(round(ww + 4), 76, mono))
    save(logo / "komyut-mark.svg", svg(120, 120, tile()))
    # app
    save(img / "komyut_wordmark.svg", svg(round(ww + 4), 76, wo))
    white, _ = wordmark(2, 72, 100, WHITE, YELLOW)
    save(img / "komyut_wordmark_white.svg", svg(round(ww + 4), 76, white))
    save(img / "komyut_mark.svg", svg(120, 120, tile()))
    save(img / "komyut_jeep_front.svg", svg(100, 100, jeep_front()))
    save(APP / "AppIcon/appicon.svg", svg(456, 456, rect(0, 0, 456, 456, 0, BLUE)))
    save(APP / "AppIcon/appiconfg.svg", svg(456, 456, g(jeep_front(), 78, 78, 3.0)))
    save(APP / "Splash/splash.svg", svg(200, 200, g(jeep_front(), 30, 30, 1.4)))
    for n, art in VEHICLES.items():
        save(img / f"vehicle_{n}.svg", svg(160, 96, art))
        save(ROOT / f"brand/illustrations/{n}.svg", svg(160, 96, art))
    on_blue = lambda art, body: art.replace(body, WHITE).replace(GLASS, "#5D74E6").replace(INK, "#0A1A6B")
    save(img / "login_jeepney.svg", svg(160, 96, on_blue(jeepney(), BLUE)))
    save(img / "login_tricycle.svg", svg(160, 96, on_blue(tricycle(), PLUM)))
    save(img / "komyut_commuter.svg", svg(96, 96, circ(48, 48, 44, YELLOW), circ(48, 48, 34, INK), person(48, 70, WHITE, 0.78)))
    save(img / "scene_no_vehicles.svg", scene(stop(70, 128) + g(jeepney(), 152, 24, 0.8)))
    save(img / "scene_no_friends.svg", scene(person(116, 132, PLUM, 1.15) + person(204, 132, BLUE, 1.15) + stop(160, 92, INK)))
    save(img / "scene_offline.svg", scene(g(tricycle(), 40, 40, 0.8) + stop(238, 118, "#8A94AD")))
    save(img / "scene_no_commuters.svg", scene(g(jeepney(), 24, 40, 0.8) + person(226, 116, "#8A94AD", 1.0)))
    for n, make in ICONS.items():
        save(img / f"ic_{n}.svg", make(INK))
    for n in ("map", "friends", "profile", "traffic"):
        save(img / f"ic_{n}_on.svg", ICONS[n](BLUE))
    save(img / "ic_add_white.svg", ICONS["add"](WHITE))


main()
