"""Generates every flat Komyut asset: logo, Jepoy the mascot, scenes, icons and the app icon.
The 3D vehicles come from render_vehicles.mjs.
Run: python brand/tools/build_brand.py   (needs: pip install fonttools)"""
from pathlib import Path
from fontTools.ttLib import TTFont
from fontTools.pens.svgPathPen import SVGPathPen
from fontTools.pens.transformPen import TransformPen

ROOT = Path(__file__).resolve().parents[2]
APP = ROOT / "SakaynectApp/Resources"
BLUE, INK, YELLOW, WHITE, CREAM = "#1733C9", "#0E1533", "#FFC61A", "#FFFFFF", "#FFF6E3"
SKY, PLUM, RED, LID, GREY = "#DCE4FF", "#C01F6E", "#E8442E", "#4C68F2", "#8A94AD"
TITAN, SIGN = TTFont(APP / "Fonts/TitanOne-Regular.ttf"), TTFont(APP / "Fonts/BarlowCondensed-ExtraBold.ttf")


def outline(s, x, y, size, font=TITAN):
    """Text as one path, so it renders the same everywhere. Returns (d, width)."""
    k, glyphs, cmap, out, cx = size / font["head"].unitsPerEm, font.getGlyphSet(), font.getBestCmap(), [], x
    for ch in s:
        pen = SVGPathPen(glyphs, ntos=lambda v: f"{v:.2f}".rstrip("0").rstrip("."))
        glyphs[cmap[ord(ch)]].draw(TransformPen(pen, (k, 0, 0, -k, cx, y)))
        out.append(pen.getCommands())
        cx += glyphs[cmap[ord(ch)]].width * k
    return "".join(out), cx - x


def p(d, fill="none", w=0, stroke=INK, extra=""):
    line = f' stroke="{stroke}" stroke-width="{w}" stroke-linejoin="round" stroke-linecap="round"' if w else ""
    return f'<path d="{d}" fill="{fill}"{line}{extra}/>'


def rect(x, y, w, h, r, fill, line=0, stroke=INK):
    s = f' stroke="{stroke}" stroke-width="{line}"' if line else ""
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{r}" fill="{fill}"{s}/>'


def dot(x, y, r, fill, line=0, ry=None):
    s = f' stroke="{INK}" stroke-width="{line}"' if line else ""
    return f'<ellipse cx="{x}" cy="{y}" rx="{r}" ry="{ry or r}" fill="{fill}"{s}/>'


def g(inner, x=0, y=0, k=1.0, turn=0, cx=0, cy=0):
    r = f" rotate({turn} {cx} {cy})" if turn else ""
    return f'<g transform="translate({x} {y}) scale({k}){r}">{inner}</g>'


def svg(w, h, *parts):
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}">{"".join(parts)}</svg>\n'


# ------------------------------------------------------------------ Jepoy, on a 280 x 240 canvas
def glove(x, y, turn=0, k=1.0):
    fingers = p("M-13 6 C-17 -3 -13 -10 -8 -11 L-8 -22 C-8 -29 1 -29 1 -22 L1 -25 C1 -32 10 -32 10 -25 L10 -20 C11 -26 19 -25 18 -18 L16 2 C15 13 8 17 1 17 C-7 17 -11 13 -13 6 Z M-13 6 C-18 1 -25 -2 -26 4 C-26 9 -18 14 -10 14", WHITE, 5)
    return g(fingers + p("M1 -20 V-8 M10 -19 V-8", w=3.5), x, y, k, turn)


def arm(d, hand):
    return p(d, w=15) + p(d, w=6, stroke=BLUE) + hand


def jepoy_body(paint=BLUE, sign="LIPA", band=RED):
    d, w = outline(sign, 0, 0, 33, SIGN)
    d, _ = outline(sign, 140 - w / 2, 51.5, 33, SIGN)
    return "".join([
        rect(62, 194, 42, 36, 13, INK), rect(176, 194, 42, 36, 13, INK), rect(70, 212, 26, 6, 3, GREY), rect(184, 212, 26, 6, 3, GREY),       # wheels
        p("M62 96 H40", w=6), p("M218 96 H240", w=6), rect(26, 78, 21, 34, 9, CREAM, 6), rect(233, 78, 21, 34, 9, CREAM, 6),                   # mirrors, his ears
        p("M66 122 H214 Q224 124 226 140 L230 180 Q231 196 216 196 H64 Q49 196 50 180 L54 140 Q56 124 66 122 Z", paint, 6),                      # face
        p("M57 172 L52 186 Q51 193 64 193 H216 Q229 193 228 186 L223 172 Q214 186 140 187 Q66 186 57 172 Z", INK, extra=' opacity=".18"'),
        rect(46, 186, 188, 17, 8.5, CREAM, 6),                                                                                                  # bumper
        dot(78, 156, 17, YELLOW, 6), dot(202, 156, 17, YELLOW, 6), dot(73, 150, 5, WHITE), dot(197, 150, 5, WHITE),                               # headlights, his cheeks
        p("M106 143 H174 Q184 143 182 153 Q176 180 140 180 Q104 180 98 153 Q96 143 106 143 Z", CREAM, 5.5),                                      # grille, his grin
        p("M116 144 V174 M132 144 V179 M148 144 V179 M164 144 V174", w=4.5),
        p("M70 66 H210 Q216 67 218 74 L226 122 Q226 130 218 130 H62 Q54 130 54 122 L62 74 Q64 67 70 66 Z", paint, 6),                            # windshield frame
        p("M79 74 H134 V122 H72 Q66 122 67 115 L72 81 Q73 74 79 74 Z", WHITE, 5), p("M146 74 H201 Q207 74 208 81 L213 115 Q214 122 208 122 H146 Z", WHITE, 5),
        p("M52 68 Q140 40 228 68 Q234 71 230 77 Q227 81 220 79 Q140 62 60 79 Q53 81 50 77 Q46 71 52 68 Z", CREAM, 6),                             # roof
        p("M66 70 Q140 52 214 70", w=5, stroke=band),
        rect(80, 20, 120, 38, 7, YELLOW, 6), p(d, INK),                                                                                          # signboard, his cap
    ])


def eyes(dx=0, dy=0, lids=True):
    out = "".join(dot(x + dx, 101 + dy, 14.5, INK, ry=16.5) + dot(x + dx + 5, 94 + dy, 5.2, WHITE) + dot(x + dx - 5, 108 + dy, 2.6, WHITE) for x in (108, 172))
    return out + (half_lids() if lids else "")


def half_lids():
    """The slightly unbothered look of someone who drives in Lipa traffic all day."""
    return p("M79 74 H134 V86 Q104 80 70 90 L72 81 Q73 74 79 74 Z", LID, 5) + p("M146 74 H201 Q207 74 208 81 L210 90 Q176 80 146 86 Z", LID, 5)


def shut(happy=False):
    lids = p("M79 74 H134 V122 H72 Q66 122 67 115 L72 81 Q73 74 79 74 Z", LID, 5) + p("M146 74 H201 Q207 74 208 81 L213 115 Q214 122 208 122 H146 Z", LID, 5)
    bend = "M82 107 Q103 88 123 107 M157 107 Q177 88 198 107" if happy else "M82 100 Q103 114 123 100 M157 100 Q177 114 198 100"
    return lids + p(bend, w=6)


ARM_DOWN_L = arm("M52 164 C34 168 26 180 30 194", glove(29, 200, 190, .82))
ARM_DOWN_R = arm("M228 164 C246 168 254 180 250 194", g(glove(0, 0, 190, .82), 251, 200, 1).replace("scale(1)", "scale(-1 1)"))
ARM_WAVE = arm("M228 160 C250 158 260 140 256 122", glove(256, 108, 8, .95))
HANDS_OVER = arm("M54 168 C30 160 40 124 78 112", g(glove(0, 0, 62, 1.25), 100, 104)) + arm("M226 168 C250 160 240 124 202 112", '<g transform="translate(180 104) scale(-1 1)">' + glove(0, 0, 62, 1.25) + "</g>")


def jepoy(look=(0, 0), closed=None, arms=ARM_DOWN_L + ARM_DOWN_R, **kw):
    return jepoy_body(**kw) + (shut(closed == "happy") if closed else eyes(*look)) + arms


# ------------------------------------------------------------------ logo
LETTERS = [("K", -6, 5), ("M", 4, 1), ("Y", -3, -2), ("U", 4, 0), ("T", -4, 4)]     # turn and drop, so the word has some bounce


def letter(ch, size, fill):
    """One outlined letter with its drop edge, baseline-left at 0,0."""
    d, w = outline(ch, 0, 0, size)
    k = size / 100
    return p(d, INK, 15 * k, extra=f' transform="translate(0 {7 * k:.2f})"') + p(d, INK, 13 * k) + p(d, fill, .5 * k, stroke=fill), w


def wordmark(size, fill):
    """KOMYUT with Jepoy standing in for the O. Returns (svg, width, height)."""
    k, x, out = size / 100, 10 * size / 100, []
    top = 44 * k
    for i, (ch, turn, drop) in enumerate(LETTERS):
        art, w = letter(ch, size, fill)
        out.append(g(art, round(x, 2), round(top + (72 + drop) * k, 2), 1, turn, round(w / 2, 2), round(-35 * k, 2)))
        x += w + 3 * k
        if i == 0:
            jx, x = x - 13 * k, x + 98 * k
    out.append(g(jepoy_body() + eyes(), round(jx, 2), round(8 * k, 2), .46 * k))
    return "".join(out), x + 8 * k, 148 * k


# ------------------------------------------------------------------ scenes: one little story each, 320 x 200
def scene(*parts):
    blob = p("M46 120 C24 70 78 26 140 34 C186 12 268 26 286 82 C304 132 262 168 206 168 H98 C72 168 56 150 46 120 Z", SKY)
    return svg(320, 200, blob, p("M22 176 H298", w=5), p("M52 188 H90 M236 188 H272", w=4, stroke=GREY), *parts)


def zed(x, y, s):
    return p(f"M{x} {y} H{x + s} L{x} {y + s} H{x + s}", w=5)


def signpost(x):
    return p(f"M{x} 176 V84", w=7) + rect(x - 24, 48, 48, 40, 8, YELLOW, 5) + p(f"M{x - 12} 62 H{x + 12} V74 H{x - 12} Z M{x - 6} 78 V80 M{x + 6} 78 V80", INK, 4)


def bubble(x, y, inner):
    return p(f"M{x} {y} h52 q12 0 12 12 v24 q0 12 -12 12 h-34 l-14 13 v-13 h-4 q-12 0 -12 -12 v-24 q0 -12 12 -12 Z", WHITE, 5) + inner


def pin(x, y, k=1.0, fill=RED):
    return g(p("M0 0 C-6 -16 -21 -22 -21 -39 A21 21 0 1 1 21 -39 C21 -22 6 -16 0 0 Z", fill, 5) + dot(0, -39, 8, WHITE, 4.5), x, y, k)


def cloud(x, y, k=1.0):
    return g(p("M0 20 Q-2 6 12 6 Q18 -8 34 0 Q50 -4 52 12 Q64 14 62 24 Q60 30 52 30 H10 Q0 30 0 20 Z", WHITE, 4.5), x, y, k)


SCENES = {
    "no_vehicles": lambda: scene(cloud(34, 40), signpost(262), g(jepoy((7, 2)), 62, 32, .6)),
    "no_friends": lambda: scene(g(jepoy((6, 0), arms=ARM_DOWN_L + ARM_WAVE), 20, 48, .54), g('<g transform="translate(280 0) scale(-1 1)">' + jepoy_body(PLUM, "", CREAM) + eyes(6, 0) + ARM_DOWN_L + ARM_WAVE + "</g>", 152, 48, .54)),
    "offline": lambda: scene(cloud(232, 40), zed(214, 44, 13), zed(234, 24, 18), g(jepoy(closed="tired"), 76, 34, .6)),
    "no_commuters": lambda: scene(signpost(54), g(jepoy((-6, 2), arms=ARM_DOWN_L + ARM_WAVE), 100, 34, .6)),
    "checking": lambda: scene(g(jepoy((8, 6)), 32, 34, .6), g(rect(0, 0, 70, 92, 9, WHITE, 5) + rect(20, -9, 30, 17, 6, YELLOW, 5) + p("M14 30 l6 6 l11 -12 M14 56 l6 6 l11 -12", w=5, stroke=BLUE) + p("M42 32 H57 M42 58 H57 M16 78 H57", w=5, stroke=GREY), 208, 62, 1, 6)),
    "location": lambda: scene(p("M196 172 q22 -14 54 0", w=0, fill=SKY), pin(238, 168, 1.7), g(jepoy((7, -3), arms=ARM_DOWN_L + ARM_WAVE), 36, 38, .58)),
    "goodbye": lambda: scene(g(jepoy(closed="happy", arms=ARM_DOWN_L + ARM_WAVE), 76, 34, .6)),
    "success": lambda: scene(p("M60 60 l7 14 M250 52 l-9 12 M40 104 l14 4 M286 100 l-14 6", w=6, stroke=YELLOW), p("M84 34 l3 13 M226 26 l-5 13", w=6, stroke=RED), g(jepoy(closed="happy", arms=ARM_WAVE + '<g transform="translate(280 0) scale(-1 1)">' + ARM_WAVE + "</g>"), 76, 34, .6)),
}


# ------------------------------------------------------------------ icons: chunky line, solid with a yellow spark when active
def line(d, extra=""):
    return lambda c: svg(24, 24, f'<g fill="none" stroke="{c}" stroke-width="2.3" stroke-linecap="round" stroke-linejoin="round"><path d="{d}"/>{extra}</g>')


ICONS = {
    "map": line("M9 4 3 6.5v13L9 17l6 3 6-2.5v-13L15 7 9 4zM9 4v13M15 7v13"),
    "friends": line("M15.5 20v-1.5a4 4 0 0 0-4-4h-4a4 4 0 0 0-4 4V20M16 4.3a3.500 3.500 0 0 1 0 6.400M21 20v-1.500a4 4 0 0 0-3-3.800", '<circle cx="9.500" cy="7.500" r="3.500"/>'),
    "profile": line("M4.500 20.500a7.500 7.500 0 0 1 15 0", '<circle cx="12" cy="8" r="4"/>'),
    "locate": line("M12 2v3M12 19v3M2 12h3M19 12h3", '<circle cx="12" cy="12" r="7"/><circle cx="12" cy="12" r="2"/>'),
    "traffic": line("M12 6.500v.01M12 12v.01M12 17.500v.01M7 7H4a3 3 0 0 0 3 3M7 14H4a3 3 0 0 0 3 3M17 7h3a3 3 0 0 1-3 3M17 14h3a3 3 0 0 1-3 3", '<rect x="7" y="2.500" width="10" height="19" rx="3"/>'),
    "search": line("M20.500 20.500 16 16", '<circle cx="10.500" cy="10.500" r="7"/>'),
    "close": line("M6 6l12 12M18 6 6 18"), "back": line("M15 5l-7 7 7 7"), "next": line("M9 5l7 7-7 7"),
    "eye": line("M2 12s3.600-7 10-7 10 7 10 7-3.600 7-10 7S2 12 2 12z", '<circle cx="12" cy="12" r="3"/>'),
    "eyeoff": line("M4 4l16 16M10 5.200A10 10 0 0 1 12 5c6.400 0 10 7 10 7a17 17 0 0 1-3 3.900M6.300 6.800A16 16 0 0 0 2 12s3.600 7 10 7a10 10 0 0 0 4.500-1M9.900 9.900a3 3 0 0 0 4.200 4.200"),
    "plus": line("M12 5v14M5 12h14"), "minus": line("M5 12h14"), "check": line("M5 12.500l4.500 4.500L19 7.500"),
    "mail": line("M3.500 7.500 12 13l8.500-5.500", '<rect x="3" y="5" width="18" height="14" rx="3"/>'),
    "lock": line("M8 10V7.500a4 4 0 0 1 8 0V10M12 14.500v2", '<rect x="4.500" y="10" width="15" height="10.500" rx="3"/>'),
    "plate": line("M7 12.500h10", '<rect x="2.500" y="7" width="19" height="11" rx="2.500"/>'),
    "badge": line("M8.500 12l2.500 2.500 4.500-5M12 2.800l7.500 3v5.700c0 4.700-3.200 8-7.500 9.700-4.300-1.700-7.500-5-7.500-9.700V5.800z"),
}


def solid(body, spark):
    return svg(24, 24, body, spark)


ACTIVE = {
    "map": solid(p("M9 4 3 6.500v13L9 17l6 3 6-2.500v-13L15 7 9 4z", BLUE, 2.3, BLUE) + p("M9 5v11.500M15 7.500V19", w=1.6, stroke=WHITE), dot(18, 5, 4, YELLOW)),
    "friends": solid(p("M3.500 20v-1.500a4 4 0 0 1 4-4h4a4 4 0 0 1 4 4V20z", BLUE, 2.3, BLUE) + dot(9.5, 7.5, 4.6, BLUE) + p("M21 20v-1.500a4 4 0 0 0-3-3.800", w=2.3, stroke=BLUE), dot(18, 7, 3.6, YELLOW)),
    "profile": solid(p("M4.500 20.500a7.500 7.500 0 0 1 15 0z", BLUE, 2.3, BLUE) + dot(12, 8, 5, BLUE), dot(18.5, 5, 3.4, YELLOW)),
    "traffic": solid(rect(5.9, 1.4, 12.2, 21.2, 4, BLUE), dot(12, 6.5, 2.1, "#FF7A66") + dot(12, 12, 2.1, YELLOW) + dot(12, 17.5, 2.1, "#5BE08F")),
}


def save(path, s):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(s, encoding="utf-8", newline="\n")


def main():
    logo, img = ROOT / "brand/logo", APP / "Images"
    for name, fill, back in (("primary", BLUE, None), ("on-yellow", WHITE, YELLOW), ("on-blue", CREAM, BLUE)):
        art, w, h = wordmark(100, fill)
        save(logo / f"komyut-{name}.svg", svg(round(w), round(h), rect(0, 0, round(w), round(h), 0, back) if back else "", art))
    art, w, h = wordmark(100, WHITE)
    save(img / "logo_word.svg", svg(round(w), round(h), art))
    face = g(jepoy_body() + eyes(), -4.5, 3.5, .46)
    save(img / "komyut_mark.svg", svg(120, 120, rect(0, 0, 120, 120, 30, YELLOW), face))
    save(logo / "komyut-mark.svg", svg(120, 120, rect(0, 0, 120, 120, 30, YELLOW), face))
    save(APP / "AppIcon/appicon.svg", svg(456, 456, rect(0, 0, 456, 456, 0, YELLOW)))
    save(APP / "AppIcon/appiconfg.svg", svg(456, 456, g(jepoy_body() + eyes(), 77, 98, 1.08)))
    save(APP / "Splash/splash.svg", svg(280, 240, jepoy_body(), eyes()))
    # Jepoy in layers that share one canvas, for the animated control
    for name, art in {"body": jepoy_body(), "eyes": eyes(lids=False), "lids": half_lids(), "blink": shut(), "happy": shut(True), "arms": ARM_DOWN_L + ARM_DOWN_R,
                      "arm_l": ARM_DOWN_L, "wave": ARM_WAVE, "hide": shut() + HANDS_OVER}.items():
        save(img / f"jepoy_{name}.svg", svg(280, 240, art))
    for ch, _, _ in LETTERS:
        art, w = letter(ch, 100, WHITE)
        save(img / f"logo_{ch.lower()}.svg", svg(round(w + 20), 110, g(art, 10, 84)))
    save(img / "komyut_commuter.svg", svg(96, 96, dot(48, 48, 42, YELLOW, 6), p("M22 78 Q24 54 48 54 Q72 54 74 78 Q62 90 48 90 Q34 90 22 78 Z", BLUE, 6), dot(48, 36, 15, "#F2B98A", 6), p("M33 32 Q36 17 50 18 Q63 19 63 32 Q50 27 33 32 Z", INK, 3)))
    for n, make in SCENES.items():
        save(img / f"scene_{n}.svg", make())
    for n, make in ICONS.items():
        save(img / f"ic_{n}.svg", make(INK))
    for n, s in ACTIVE.items():
        save(img / f"ic_{n}_on.svg", s)


main()
