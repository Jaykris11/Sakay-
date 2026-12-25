"""Generates every flat Komyut asset: the jeepney logo, its moving parts, scenes, icons and the app icon.
The 3D vehicles come from render_vehicles.mjs.
Run: python brand/tools/build_brand.py   (needs: pip install shapely)"""
import math
from pathlib import Path
from shapely import affinity
from shapely.geometry import LineString, Point, Polygon, box
from shapely.ops import unary_union

ROOT = Path(__file__).resolve().parents[2]
APP = ROOT / "SakaynectApp/Resources"
BLUE, INK, WHITE = "#0B2265", "#0A0A0A", "#FFFFFF"      # navy, black, white
SKY, GREY = "#E8EBF3", "#C3CAD9"                       # tints of the navy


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


# ------------------------------------------------------------------ logo: komyut in lowercase. It is painted on the side of the jeepney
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


# ------------------------------------------------------------------ the jeepney, side on with the word on its body, on a 706 x 276 canvas
# Commuters see it in navy, drivers in black. body, trim, wheels, hubs and letters:
JW, JH = 706, 276
PAINT = {"commuter": (BLUE, INK, INK, WHITE, WHITE), "driver": (INK, BLUE, INK, WHITE, WHITE), "ghost": (GREY, GREY, GREY, SKY, SKY), "reversed": (WHITE, WHITE, WHITE, BLUE, BLUE)}
FRONT, REAR, AXLE = 120, 600, 224      # wheel centres
LX, LY, LK = 172, 54, .73              # where the word sits


def quad(a, b, c, n=16):
    return [((1 - t) ** 2 * a[0] + 2 * t * (1 - t) * b[0] + t * t * c[0], (1 - t) ** 2 * a[1] + 2 * t * (1 - t) * b[1] + t * t * c[1]) for t in (i / n for i in range(n + 1))]


def shell(paint, end=696, rear=REAR):
    """Body, roof, route sign and bumper. The wheel arches are real holes, so it works on any background."""
    body = Polygon([(146, 46), *quad((end - 12, 46), (end, 46), (end, 58)), (end, 222), (20, 222), *quad((20, 150), (20, 128), (42, 126)), (120, 118)])
    for x in (FRONT, rear):
        body = body.difference(Point(x, AXLE).buffer(48, quad_segs=48))
    return p(path(body), paint[0]) + rect(106, 16, end - 106, 20, 10, paint[1]) + rect(88, 8, 86, 30, 8, paint[1]) + rect(8, 200, 40, 18, 9, paint[1])


def wheel(x, y, paint):
    nuts = "".join(dot(round(x + 8.6 * math.cos(math.radians(a)), 2), round(y + 8.6 * math.sin(math.radians(a)), 2), 2.5, paint[2]) for a in range(0, 360, 72))
    return dot(x, y, 39, paint[2]) + dot(x, y, 15, paint[3]) + nuts      # the nuts are what you see turning


def letter(n, ink):
    return g(p(path(WORD[n]), ink) + (dot(round(HUB[0], 2), round(HUB[1], 2), 16, ink) if n == "o" else ""), LX, LY, LK)


def jeep(role="commuter"):
    c = PAINT[role]
    return shell(c) + "".join(letter(n, c[4]) for n in WORD) + wheel(FRONT, AXLE, c) + wheel(REAR, AXLE, c)


SW = 366


def short(role="commuter"):
    """The same jeepney cut down to the k, for small and square places."""
    c, k = PAINT[role], WORD["k"]
    a = .78
    x0, y0, x1, y1 = k.bounds
    return shell(c, 356, 270) + g(p(path(k), c[4]), 251 - (x0 + x1) / 2 * a, 109 - (y0 + y1) / 2 * a, a) + wheel(FRONT, AXLE, c) + wheel(270, AXLE, c)


# ------------------------------------------------------------------ scenes: one little story each, 320 x 200
def scene(*parts):
    return svg(320, 200, p("M46 120 C24 70 78 26 140 34 C186 12 268 26 286 82 C304 132 262 176 206 176 H98 C72 176 56 150 46 120 Z", SKY), rect(24, 174, 272, 5, 2.5, INK), *parts)


def signpost(x):
    return rect(x - 4, 80, 8, 96, 4, INK) + rect(x - 25, 42, 50, 46, 12, BLUE) + rect(x - 13, 53, 26, 18, 4, WHITE) + dot(x - 7, 76, 4, WHITE) + dot(x + 7, 76, 4, WHITE)


def pin(x, y, k=1.0, fill=BLUE, inside=None):
    return g(p("M0 0 C-6 -16 -21 -22 -21 -39 A21 21 0 1 1 21 -39 C21 -22 6 -16 0 0 Z", fill) + (inside or dot(0, -39, 9, WHITE)), x, y, k)


PERSON = dot(0, -44, 5.5, WHITE) + p("M-10.5 -28 C-10.5 -41 10.500 -41 10.5 -28 Z", WHITE)


def cloud(x, y, k=1.0):
    return g(p("M0 20 Q-2 6 12 6 Q18 -8 34 0 Q50 -4 52 12 Q64 14 62 24 Q60 30 52 30 H10 Q0 30 0 20 Z", WHITE), x, y, k)


def act(role, x, k=.3):
    """Standing on the road at x."""
    return g(jeep(role), x, round(174.5 - 263 * k, 1), k)


def tick(x, y, k=1.0):
    return g(dot(0, 0, 21, BLUE) + p("M-9 0 l6.500 7 l12 -13.500", w=6, stroke=WHITE), x, y, k)


SPEED = p("M262 112 H292 M270 130 H304 M262 148 H286", w=5, stroke=INK)
SCENES = {
    "no_vehicles": lambda: scene(cloud(196, 48), signpost(70), act("ghost", 104, .25)),
    "no_friends": lambda: scene(p("M104 166 C130 120 190 120 216 166", w=5, stroke=INK, extra=' stroke-dasharray="1 12"'), pin(104, 170, 1.75, BLUE, PERSON), pin(216, 170, 1.75, INK, PERSON)),
    "offline": lambda: scene(act("ghost", 60), p("M138 62 Q160 42 182 62 M147 74 Q160 62 173 74", w=6, stroke=INK) + dot(160, 84, 4.5, INK) + p("M138 88 L184 42", w=6, stroke=INK)),
    "no_commuters": lambda: scene(cloud(150, 44), signpost(52), act("driver", 92, .27)),
    "checking": lambda: scene(act("driver", 28, .24), g(rect(0, 0, 70, 92, 10, WHITE) + rect(20, -8, 30, 16, 6, BLUE) + p("M14 30 l6 6 l11 -12 M14 56 l6 6 l11 -12", w=6, stroke=BLUE) + p("M42 32 H57 M42 58 H57 M16 78 H57", w=6, stroke=GREY), 214, 62)),
    "location": lambda: scene(act("driver", 30, .27), pin(256, 170, 1.9)),
    "goodbye": lambda: scene(act("commuter", 42), SPEED),
    "goodbye_driver": lambda: scene(act("driver", 42), SPEED),
    "success": lambda: scene(cloud(74, 48), act("commuter", 54), pin(236, 84, 1.0)),
    "approved": lambda: scene(act("driver", 54), tick(226, 66, 1.25)),
}


# ------------------------------------------------------------------ icons: chunky line, solid navy when active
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


def solid(body, spark=""):
    return svg(24, 24, body, spark)


ACTIVE = {
    "map": solid(p("M9 4 3 6.500v13L9 17l6 3 6-2.500v-13L15 7 9 4z", BLUE, 2.3, BLUE) + p("M9 5v11.500M15 7.500V19", w=1.6, stroke=WHITE)),
    "friends": solid(p("M3.500 20v-1.500a4 4 0 0 1 4-4h4a4 4 0 0 1 4 4V20z", BLUE, 2.3, BLUE) + dot(9.5, 7.5, 4.6, BLUE) + p("M21 20v-1.500a4 4 0 0 0-3-3.800", w=2.3, stroke=BLUE), dot(18, 7, 3.6, BLUE)),
    "profile": solid(p("M4.500 20.500a7.500 7.500 0 0 1 15 0z", BLUE, 2.3, BLUE) + dot(12, 8, 5, BLUE)),
    "traffic": solid(rect(5.9, 1.4, 12.2, 21.2, 4, BLUE), dot(12, 6.5, 2.1, WHITE) + dot(12, 12, 2.1, WHITE) + dot(12, 17.5, 2.1, WHITE)),
}


def save(path, s):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(s, encoding="utf-8", newline="\n")


def main():
    logo, img = ROOT / "brand/logo", APP / "Images"
    save(logo / "komyut-primary.svg", svg(JW, JH, jeep()))
    save(logo / "komyut-driver.svg", svg(JW, JH, jeep("driver")))
    save(logo / "komyut-on-navy.svg", svg(JW + 80, JH + 80, rect(0, 0, JW + 80, JH + 80, 0, BLUE), g(jeep("reversed"), 40, 40)))
    save(logo / "komyut-word.svg", svg(WORD_W, WORD_H, wordmark()))
    # the jeepney in parts that share one canvas, for Jeep.cs: bodies, letters and one wheel
    for r in ("commuter", "driver"):
        save(img / f"jeep_{r}.svg", svg(JW, JH, shell(PAINT[r])))
    for n in WORD:
        save(img / f"jeep_l_{n}.svg", svg(JW, JH, letter(n, WHITE)))
    save(img / "jeep_wheel.svg", svg(96, 96, wheel(48, 48, PAINT["commuter"])))
    print("letter centres", {n: round((LX + LK * s.centroid.x) / JW, 4) for n, s in WORD.items()})
    save(APP / "Splash/splash.svg", svg(120, 120, wheel(60, 60, PAINT["commuter"])))
    icon = svg(120, 120, rect(0, 0, 120, 120, 28, WHITE), g(short(), 5.1, 20, .3))
    save(img / "komyut_mark.svg", icon)
    save(logo / "komyut-mark.svg", icon)
    save(APP / "AppIcon/appicon.svg", svg(456, 456, rect(0, 0, 456, 456, 0, WHITE)))
    save(APP / "AppIcon/appiconfg.svg", svg(456, 456, g(short(), 228 - SW * .4, 228 - 138 * .8, .8)))
    save(img / "komyut_commuter.svg", svg(96, 96, dot(48, 48, 46, SKY), p("M20 80 Q22 54 48 54 Q74 54 76 80 Q64 94 48 94 Q32 94 20 80 Z", BLUE), dot(48, 36, 15, INK)))
    for n, make in SCENES.items():
        save(img / f"scene_{n}.svg", make())
    for n, make in ICONS.items():
        save(img / f"ic_{n}.svg", make(INK))
    for n, s in ACTIVE.items():
        save(img / f"ic_{n}_on.svg", s)


if __name__ == "__main__":
    main()
