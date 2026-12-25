"""Generates every flat Komyut asset: logo, Jepoy the mascot, scenes, icons and the app icon.
The 3D vehicles come from render_vehicles.mjs.
Run: python brand/tools/build_brand.py   (needs: pip install shapely)"""
import math
from pathlib import Path
from shapely import affinity
from shapely.geometry import LineString, Point, box
from shapely.ops import unary_union

ROOT = Path(__file__).resolve().parents[2]
APP = ROOT / "SakaynectApp/Resources"
BLUE, INK, YELLOW, WHITE = "#1733C9", "#0E1533", "#FFC61A", "#FFFFFF"
SKY, RED, GREY = "#E3E9FF", "#E8442E", "#B9C2DB"


def p(d, fill="none", w=0, stroke=INK, extra=""):
    line = f' stroke="{stroke}" stroke-width="{w}" stroke-linejoin="round" stroke-linecap="round"' if w else ""
    return f'<path d="{d}" fill="{fill}"{line}{extra}/>'


def rect(x, y, w, h, r, fill):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{r}" fill="{fill}"/>'


def dot(x, y, r, fill):
    return f'<circle cx="{x}" cy="{y}" r="{r}" fill="{fill}"/>'


def g(inner, x=0, y=0, k=1.0, turn=0, cx=0, cy=0):
    r = f" rotate({turn} {cx} {cy})" if turn else ""
    return f'<g transform="translate({x} {y}) scale({k}){r}">{inner}</g>'


def svg(w, h, *parts):
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}">{"".join(parts)}</svg>\n'


# ------------------------------------------------------------------ shapes built from strokes, then every corner softened
def stroke(points, w):
    return LineString(points).buffer(w / 2, cap_style="flat", join_style="round", quad_segs=32)


def arc(cx, cy, r, a, b, n=48):
    return [(cx + r * math.cos(math.radians(a + (b - a) * i / n)), cy + r * math.sin(math.radians(a + (b - a) * i / n))) for i in range(n + 1)]


def soften(shape, r, inner=None):
    inner = r if inner is None else inner
    return shape.buffer(-r, quad_segs=24).buffer(r + inner, quad_segs=24).buffer(-inner, quad_segs=24)


def path(shape):
    d = ""
    for poly in getattr(shape, "geoms", [shape]):
        for ring in [poly.exterior, *poly.interiors]:
            d += "M" + "L".join(f"{x:.2f} {y:.2f}" for x, y in ring.simplify(.006).coords[:-1]) + "Z"
    return d


# ------------------------------------------------------------------ logo: komyut in lowercase. The o is a wheel, and its hub is the blue "you are here" dot
T, X = 28, 100            # stroke and x-height; the baseline is y = 0
band = box(-50, -X, 300, 0)


def letters():
    h = T / 2
    k = unary_union([box(0, -142, T, 0), stroke([(8, -28), (104, -124)], T).intersection(band), stroke([(32, -66), (92, 18)], T + 1).intersection(band)])
    o = Point(56, -X / 2).buffer(56, quad_segs=64).difference(Point(56, -X / 2).buffer(31, quad_segs=64))
    r = 29
    hump = lambda x: stroke([(x, 0), *arc(x + r, -X + h + r, r, 180, 360), (x + 2 * r, 0)], T)
    m = unary_union([box(0, -X, T, 0), box(0, -X, h + r, -X + T), hump(h), hump(h + 2 * r)])
    y = unary_union([stroke([(4, -124), (62, 6)], T + 1).intersection(box(-50, -X, 300, -4)), stroke([(104, -124), (36, 60)], T + 1).intersection(box(-50, -X, 300, 40))])
    r = 31
    u = unary_union([stroke([(h, -X), (h, -h - r), *arc(h + r, -h - r, r, 180, 0), (h + 2 * r, -X)], T), box(2 * r, -X, 2 * r + T, 0), box(h + r, -T, 2 * r + T, 0)])
    r = 24
    t = unary_union([stroke([(h + 14, -134), (h + 14, -h - r), *arc(h + 14 + r, -h - r, r, 180, 90), (h + 14 + r + 17, -h)], T), box(0, -X, 72, -X + 25)])
    return dict(k=k, o=o, m=m, y=y, u=u, t=t)


GAPS = dict(k=0, o=2, m=13, y=7, u=6, t=9)      # optical spacing before each letter
WORD, WORD_W, WORD_H, BASE = {}, 0, 200, 150
_x = 8
for _n, _s in letters().items():
    _s = _s if _n == "o" else soften(_s, 5, 9 if _n in "ut" else 4)
    _x += GAPS[_n] - _s.bounds[0]
    WORD[_n] = affinity.translate(_s, _x, BASE)
    _x += _s.bounds[2]
WORD_W = math.ceil(_x + 8)
HUB = (WORD["o"].centroid.x, WORD["o"].centroid.y)


def wordmark(ink=INK, hub=BLUE):
    return p("".join(path(s) for s in WORD.values()), ink) + dot(round(HUB[0], 2), round(HUB[1], 2), 16, hub)


# ------------------------------------------------------------------ Jepoy, on a 300 x 290 canvas: a jeepney from the front, in flat shapes
# The windshield is his eyes and the grille is his grin. Commuters get headphones; drivers get a red jeepney, a cap and a moustache.
W, H = 300, 290
PAINT = {"": BLUE, "commuter": BLUE, "driver": RED}
_shell = soften(unary_union([box(70, 56, 230, 220), box(50, 168, 250, 248)]), 30, 12)
_grin = soften(unary_union([box(104, 180, 196, 186), Point(150, 186).buffer(46, quad_segs=48).intersection(box(100, 186, 200, 232))]), 7, 0)
_teeth = _grin.difference(unary_union([box(x - 3.5, 170, x + 3.5, 240) for x in (127, 150, 173)]))


def shell(role):
    tyres = rect(72, 226, 40, 44, 13, INK) + rect(188, 226, 40, 44, 13, INK)
    mirrors = "" if role == "commuter" else rect(38, 98, 20, 46, 10, INK) + rect(242, 98, 20, 46, 10, INK) + p("M50 124 H80 M250 124 H220", w=9)
    roof = rect(56, 42, 188, 36, 18, INK)
    eyes = dot(113, 122, 39, WHITE) + dot(187, 122, 39, WHITE)
    return tyres + mirrors + p(path(_shell), PAINT[role]) + roof + eyes + dot(76, 204, 13, YELLOW) + dot(224, 204, 13, YELLOW) + p(path(_teeth), WHITE)


def pupils(dx=0, dy=0):
    return dot(119 + dx, 124 + dy, 18, INK) + dot(181 + dx, 124 + dy, 18, INK)


def shut(role, happy=False):
    """Eyelids in his own paint over the whites."""
    lids = dot(113, 122, 42, PAINT[role]) + dot(187, 122, 42, PAINT[role])
    return lids + p("M93 130 Q113 104 133 130 M167 130 Q187 104 207 130" if happy else "M93 122 Q113 140 133 122 M167 122 Q187 140 207 122", w=11, stroke=WHITE)


def costume(role):
    if role == "commuter":
        return p("M50 122 V100 C50 4 250 4 250 100 V122", w=15, stroke=RED) + rect(32, 98, 36, 62, 17, RED) + rect(232, 98, 36, 62, 17, RED)
    if role == "driver":
        cap = p("M66 62 C66 4 234 4 234 62 Z", INK) + rect(44, 52, 212, 26, 13, INK) + dot(150, 38, 13, YELLOW)
        return cap + p("M150 170 C138 156 112 158 106 172 C102 182 90 182 86 174 C86 200 134 204 150 186 C166 204 214 200 214 174 C210 182 198 182 194 172 C188 158 162 156 150 170 Z", INK)
    return ""


def mirrored(inner):
    return f'<g transform="translate({W} 0) scale(-1 1)">{inner}</g>'


def arm(d, x, y, role="", hand=19):
    return p(d, w=19, stroke=INK) + dot(x, y, hand, INK)


HIP_L = arm("M58 216 C36 218 28 230 34 242", 36, 244)
PHONE = g(rect(-19, -34, 38, 66, 9, INK) + rect(-13, -26, 26, 46, 4, YELLOW) + dot(0, -4, 6, BLUE), 268, 206, 1, 10)
STEER = p("M56 214 m-34 0 a34 34 0 1 0 68 0 a34 34 0 1 0 -68 0 M24 214 H88 M56 214 V246", w=11)
ARMS = {"commuter": HIP_L + arm("M244 216 C258 218 266 226 266 232", 262, 236) + PHONE + dot(256, 226, 10, INK),
        "driver": g(STEER, -4, 18, .94) + dot(24, 214, 17, INK) + arm("M244 216 C268 212 276 194 271 172", 270, 164) + rect(262, 130, 16, 34, 8, INK)}
ARM_L = {"commuter": HIP_L, "driver": g(STEER, -4, 18, .94) + dot(24, 214, 17, INK)}
OPEN = dot(0, 0, 17, INK) + rect(-17, -34, 9.5, 36, 4.7, INK) + rect(-4.7, -40, 9.5, 40, 4.7, INK) + rect(7.5, -34, 9.5, 36, 4.7, INK) + p("M-12 6 L-26 -6", w=10)
WAVE = p("M244 214 C270 208 276 186 268 158", w=19) + g(OPEN, 266, 146, 1, 8)
_over = p("M56 212 C22 200 22 160 74 146", w=19) + g(OPEN, 96, 136, 1.55, 48)
HANDS_OVER = _over + mirrored(_over)


def jepoy(role="commuter", look=(0, 0), closed=None, arms=None):
    return shell(role) + (shut(role, closed == "happy") if closed else pupils(*look)) + costume(role) + (ARMS.get(role, "") if arms is None else arms)


# ------------------------------------------------------------------ scenes: one little story each, 320 x 200
def scene(*parts):
    return svg(320, 200, p("M46 120 C24 70 78 26 140 34 C186 12 268 26 286 82 C304 132 262 176 206 176 H98 C72 176 56 150 46 120 Z", SKY), rect(24, 174, 272, 6, 3, INK), *parts)


def zed(x, y, s):
    return p(f"M{x} {y} H{x + s} L{x} {y + s} H{x + s}", w=5.5, stroke=BLUE)


def signpost(x):
    return rect(x - 4, 80, 8, 96, 4, INK) + rect(x - 25, 46, 50, 42, 12, YELLOW) + rect(x - 13, 56, 26, 18, 5, INK) + dot(x - 7, 77, 4, INK) + dot(x + 7, 77, 4, INK)


def pin(x, y, k=1.0, fill=RED):
    return g(p("M0 0 C-6 -16 -21 -22 -21 -39 A21 21 0 1 1 21 -39 C21 -22 6 -16 0 0 Z", fill) + dot(0, -39, 9, WHITE), x, y, k)


def cloud(x, y, k=1.0):
    return g(p("M0 20 Q-2 6 12 6 Q18 -8 34 0 Q50 -4 52 12 Q64 14 62 24 Q60 30 52 30 H10 Q0 30 0 20 Z", WHITE), x, y, k)


CHEER = WAVE + mirrored(WAVE)
C, D = "commuter", "driver"


def act(role, x, k=.52, **kw):
    """Standing on the road at x."""
    return g(jepoy(role, **kw), x, round(176 - 269 * k, 1), k)


BURST = p("M56 62 l9 13 M264 62 l-9 13 M38 106 l15 4 M282 106 l-15 4", w=7, stroke=YELLOW)
SCENES = {
    "no_vehicles": lambda: scene(cloud(52, 48), signpost(262), act(C, 66, look=(12, 0))),
    "no_friends": lambda: scene(act(C, 14, .5, look=(12, 0), arms=ARM_L[C] + WAVE), act(D, 156, .5, look=(-12, 0), arms=mirrored(HIP_L) + mirrored(WAVE))),
    "offline": lambda: scene(cloud(236, 50), zed(226, 40, 13), zed(246, 18, 18), act(C, 74, closed="tired")),
    "no_commuters": lambda: scene(signpost(50), act(D, 98, look=(-12, 0))),
    "checking": lambda: scene(act(D, 34, look=(12, 4), arms=ARM_L[D]), g(rect(0, 0, 70, 92, 12, WHITE) + rect(20, -8, 30, 16, 8, YELLOW) + p("M14 30 l6 6 l11 -12 M14 56 l6 6 l11 -12", w=6, stroke=BLUE) + p("M42 32 H57 M42 58 H57 M16 78 H57", w=6, stroke=GREY), 210, 58, 1, 6)),
    "location": lambda: scene(pin(246, 172, 1.7), act(D, 40, look=(12, 0))),
    "goodbye": lambda: scene(act(C, 80, closed="happy", arms=ARM_L[C] + WAVE)),
    "goodbye_driver": lambda: scene(act(D, 80, closed="happy", arms=ARM_L[D] + WAVE)),
    "success": lambda: scene(BURST, act(C, 82, closed="happy", arms=CHEER)),
    "approved": lambda: scene(BURST, act(D, 82, closed="happy", arms=CHEER)),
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
    "pin": line("M12 21.500c-1.500-4-6.500-6-6.500-11.500a6.500 6.500 0 0 1 13 0c0 5.500-5 7.500-6.500 11.500z", '<circle cx="12" cy="10" r="2.300"/>'),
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


def lockup(ink=INK, hub=BLUE):
    """Jepoy beside the word, the main logo."""
    return g(jepoy(""), 0, 5, .66) + g(wordmark(ink, hub), 192, 22, .92)


LOCK_W, LOCK_H = round(200 + WORD_W * .92), 200


def main():
    logo, img = ROOT / "brand/logo", APP / "Images"
    for name, back, ink, hub in (("primary", None, INK, BLUE), ("on-yellow", YELLOW, INK, BLUE), ("on-ink", INK, WHITE, YELLOW)):
        art = lockup(ink, hub) if name != "on-ink" else g(wordmark(ink, hub), 100, 0)
        save(logo / f"komyut-{name}.svg", svg(LOCK_W + 80, LOCK_H + 80, rect(0, 0, LOCK_W + 80, LOCK_H + 80, 0, back) if back else "", g(art, 40, 40)))
    save(logo / "komyut-word.svg", svg(WORD_W, WORD_H, wordmark()))
    save(img / "logo_word.svg", svg(WORD_W, WORD_H, wordmark()))
    # the same word letter by letter on one canvas, for LogoStage.cs
    for n, s in WORD.items():
        save(img / f"logo_{n}.svg", svg(WORD_W, WORD_H, p(path(s), INK)))
    save(img / "logo_hub.svg", svg(WORD_W, WORD_H, dot(round(HUB[0], 2), round(HUB[1], 2), 16, BLUE)))
    print("word", WORD_W, WORD_H, "centres", {n: round(s.centroid.x / WORD_W, 4) for n, s in WORD.items()}, "hub", HUB)
    save(APP / "Splash/splash.svg", svg(120, 120, g(p(path(WORD["o"]), INK) + dot(*HUB, 16, BLUE), 60 - HUB[0], 60 - HUB[1])))
    # the face fills the icon and runs off the bottom, so it still reads at 24 pixels
    icon = svg(120, 120, rect(0, 0, 120, 120, 28, YELLOW), f'<clipPath id="tile"><rect width="120" height="120" rx="28"/></clipPath><g clip-path="url(#tile)">{g(jepoy(""), -15, 1, .5)}</g>')
    save(img / "komyut_mark.svg", icon)
    save(logo / "komyut-mark.svg", icon)
    save(APP / "AppIcon/appicon.svg", svg(456, 456, rect(0, 0, 456, 456, 0, YELLOW)))
    save(APP / "AppIcon/appiconfg.svg", svg(456, 456, g(jepoy(""), 48, 76, 1.2)))
    # Jepoy in layers that share one canvas, for the animated control
    layers = {"eyes": pupils(), "wave": WAVE, "hands": HANDS_OVER}
    for r, n in ((C, C), (D, D), ("", "plain")):
        layers |= {f"{n}_body": shell(r), f"{n}_blink": shut(r), f"{n}_happy": shut(r, True), f"{n}_top": costume(r)}
    for r in (C, D):
        layers |= {f"{r}_arms": ARMS[r], f"{r}_arm_l": ARM_L[r]}
    for name, art in layers.items():
        save(img / f"jepoy_{name}.svg", svg(W, H, art))
    save(img / "komyut_commuter.svg", svg(96, 96, dot(48, 48, 46, YELLOW), p("M20 80 Q22 54 48 54 Q74 54 76 80 Q64 94 48 94 Q32 94 20 80 Z", BLUE), dot(48, 36, 17, INK)))
    for n, make in SCENES.items():
        save(img / f"scene_{n}.svg", make())
    for n, make in ICONS.items():
        save(img / f"ic_{n}.svg", make(INK))
    for n, s in ACTIVE.items():
        save(img / f"ic_{n}_on.svg", s)


if __name__ == "__main__":
    main()
