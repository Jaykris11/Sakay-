"""Generates every flat Komyut asset: logo, Jepoy the mascot, scenes, icons and the app icon.
The 3D vehicles come from render_vehicles.mjs.
Run: python brand/tools/build_brand.py   (needs: pip install fonttools)"""
import math
from pathlib import Path
from fontTools.ttLib import TTFont
from fontTools.pens.basePen import decomposeQuadraticSegment
from fontTools.pens.recordingPen import RecordingPen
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


# ------------------------------------------------------------------ Jepoy, on a 300 x 290 canvas
# Two versions of one character: the commuter (blue, headphones, phone) and the driver (red, cap, moustache, towel).
W, H = 300, 290
DEEP, RUBY, CHROME, TONGUE, MOUTH = "#0F2391", "#B02A1B", "#C9D2EA", "#FF7D6B", "#3A0E1C"
PAINT = {"": (BLUE, DEEP, LID), "commuter": (BLUE, DEEP, LID), "driver": (RED, RUBY, "#FF8A6E")}
SHELL = "M66 158 C60 126 70 96 88 82 C116 68 184 68 212 82 C230 96 240 126 234 158 C254 168 260 204 246 222 C230 238 70 238 54 222 C40 204 46 168 66 158 Z"
EYE_L = "M150 124 C150 152 137 168 118 168 C97 168 86 148 87 124 C88 100 101 84 121 84 C140 84 150 100 150 124 Z"
EYE_R = "M150 124 C150 152 163 168 182 168 C203 168 214 148 213 124 C212 100 199 84 179 84 C160 84 150 100 150 124 Z"


def mirrored(inner):
    return f'<g transform="translate({W} 0) scale(-1 1)">{inner}</g>'


def clip(name, d, inner):
    return f'<clipPath id="{name}"><path d="{d}"/></clipPath><g clip-path="url(#{name})">{inner}</g>'


def glove(kind="open"):
    """Right hand, palm at 0,0, fingers up."""
    if kind == "open":
        return (p("M-15 10 C-20 0 -30 -4 -33 -12 C-35 -20 -26 -24 -20 -17 L-13 -10 C-17 -24 -21 -34 -14 -38 C-7 -41 -3 -31 -1 -22 C0 -34 1 -45 9 -45 C17 -45 15 -32 13 -22 C17 -32 22 -40 28 -36 C35 -31 27 -18 23 -9 C21 6 17 17 3 18 C-6 18 -12 16 -15 10 Z", WHITE, 6)
                + p("M-4 6 C0 9 6 9 9 6", w=3.5) + p("M-14 15 C-6 22 9 23 17 15", w=8) + p("M-13 14 C-6 20 8 21 16 14", w=2.5, stroke=WHITE))
    if kind == "thumb":
        return (p("M-14 -2 C-15 -14 -10 -30 -2 -31 C6 -31 5 -20 4 -12 L17 -12 C25 -11 25 -2 20 0 C25 3 23 11 18 11 C20 16 16 21 10 20 L-6 20 C-13 19 -14 10 -14 -2 Z", WHITE, 6)
                + p("M8 0 H19 M7 10 H17", w=3.5))
    return p("M-17 2 C-19 -12 -10 -19 1 -19 C14 -19 20 -11 19 1 C18 14 10 20 0 20 C-10 20 -16 14 -17 2 Z", WHITE, 6) + p("M-7 -17 V-6 M2 -18 V-7 M11 -15 V-6", w=3.5)


def arm(d, hand, x, y, turn=0, k=1.0, paint=INK):
    return p(d, w=13) + g(hand, x, y, k, turn)


def shell(role):
    paint, dark, light = PAINT[role]
    foot = p("M66 236 C66 228 116 228 118 238 L122 262 C122 276 62 276 60 262 Z", INK, 6) + p("M72 262 C80 267 102 267 110 262", w=5, stroke=GREY) + p("M76 246 V252 M91 246 V253 M106 246 V252", w=4, stroke=GREY)
    ear = p("M70 124 C56 128 50 122 47 116", w=8) + p("M29 88 C38 82 50 86 52 98 L54 118 C54 128 38 130 33 121 C28 110 23 95 29 88 Z", CREAM, 6) + p("M37 95 C42 94 44 98 45 103", w=4, stroke=CHROME)
    lamp = dot(72, 190, 21, CREAM, 6) + dot(72, 190, 13, YELLOW, 4) + dot(67, 185, 4.5, WHITE)
    return "".join([
        foot, mirrored(foot), ear, mirrored(ear),
        p(SHELL, paint, 7),
        clip("shell", SHELL, p("M214 60 C238 110 214 150 226 176 C236 206 200 226 40 222 L40 250 H270 V60 Z", dark) + p("M84 98 C76 112 73 128 75 144", w=8, stroke=light)),
        p(SHELL, w=7),
        # awning, striped like the front of every Lipa jeepney
        p("M72 82 C66 60 92 44 150 44 C208 44 234 60 228 82 C226 92 214 92 206 88 C176 76 124 76 94 88 C86 92 74 92 72 82 Z", CREAM, 7),
        clip("awning", "M72 82 C66 60 92 44 150 44 C208 44 234 60 228 82 C226 92 214 92 206 88 C176 76 124 76 94 88 C86 92 74 92 72 82 Z",
             p("M98 40 L88 94 M126 40 L121 94 M174 40 L179 94 M202 40 L212 94", w=13, stroke=YELLOW if role == "driver" else RED)),
        p("M72 82 C66 60 92 44 150 44 C208 44 234 60 228 82 C226 92 214 92 206 88 C176 76 124 76 94 88 C86 92 74 92 72 82 Z", w=7),
        lamp, mirrored(lamp),
        # the grille is his grin
        p("M101 184 C122 194 178 194 199 184 C206 182 209 187 207 194 C201 219 178 230 150 230 C122 230 99 219 93 194 C91 187 94 182 101 184 Z", MOUTH, 6),
        clip("mouth", "M101 184 C122 194 178 194 199 184 C206 182 209 187 207 194 C201 219 178 230 150 230 C122 230 99 219 93 194 C91 187 94 182 101 184 Z",
             dot(154, 232, 32, TONGUE, 0, 15) + p("M88 178 C120 196 180 196 212 178 V198 C180 211 120 211 88 198 Z", WHITE, 4.5) + p("M113 180 V210 M132 184 V212 M150 184 V212 M168 184 V212 M187 180 V210", w=4)),
        p("M101 184 C122 194 178 194 199 184 C206 182 209 187 207 194 C201 219 178 230 150 230 C122 230 99 219 93 194 C91 187 94 182 101 184 Z", w=6),
        p("M56 230 C90 240 210 240 244 230 C254 228 258 242 248 247 C214 258 86 258 52 247 C42 242 46 228 56 230 Z", CHROME, 6) + p("M66 238 C96 245 160 246 190 243", w=4, stroke=WHITE),
        p(EYE_L, WHITE, 6.5), p(EYE_R, WHITE, 6.5),
    ])


def nose(role):
    return dot(150, 170, 13, CREAM if role == "driver" else YELLOW, 6, 10) + dot(146, 166, 3.4, WHITE)


def pupils(dx=0, dy=0):
    one = lambda x: dot(x + dx, 130 + dy, 15.5, INK, ry=20) + dot(x + 5 + dx, 121 + dy, 6.4, WHITE) + dot(x - 5 + dx, 139 + dy, 3.2, WHITE)
    return one(127) + one(173)


def shut(role, happy=False):
    paint, _, light = PAINT[role]
    lids = p(EYE_L, light, 6.5) + p(EYE_R, light, 6.5)
    bend = "M97 136 C104 114 128 114 137 134 M163 134 C172 114 196 114 203 136" if happy else "M95 130 C104 144 128 144 138 132 M162 132 C172 144 196 144 205 130"
    return lids + p(bend, w=7)


def costume(role):
    """What he wears, over the face."""
    if role == "driver":
        cap = (p("M88 66 C84 30 116 12 154 14 C192 16 214 36 212 66 C174 54 126 54 88 66 Z", BLUE, 7)
               + p("M150 15 C146 26 145 40 146 56 M114 25 C106 36 102 48 102 60", w=4, stroke=DEEP) + p("M104 40 C108 32 114 27 121 25", w=6, stroke=LID)
               + p("M86 62 C124 46 180 46 216 64 C246 74 256 86 246 92 C228 92 206 76 160 73 C126 71 104 76 90 76 C80 76 78 66 86 62 Z", DEEP, 7)
               + p("M190 66 C208 69 224 76 236 83", w=4.5, stroke=LID)
               + dot(152, 38, 14, YELLOW, 5) + p(f"M147 32 V45 M157 32 L148 39 L157 45", w=4) + dot(153, 13, 5, BLUE, 5))
        tash = p("M150 178 C140 170 122 172 114 182 C106 190 96 188 92 182 C94 202 122 206 150 189 C178 206 206 202 208 182 C204 188 194 190 186 182 C178 172 160 170 150 178 Z", INK, 3)
        towel = (p("M56 150 C62 142 82 144 86 154 L92 214 C93 222 60 226 58 216 Z", WHITE, 6) + p("M61 198 L90 194 M62 208 L91 204", w=4.5, stroke=RED) + p("M66 154 C66 168 68 180 69 188", w=3.5, stroke=CHROME))
        return towel + tash + cap
    if not role:
        return ""
    phones = (p("M50 110 C46 34 96 16 150 16 C204 16 254 34 250 110", w=17) + p("M50 110 C46 34 96 16 150 16 C204 16 254 34 250 110", w=6, stroke=YELLOW))
    pad = p("M34 94 C30 84 58 78 62 92 L66 124 C66 138 40 140 37 126 Z", YELLOW, 6.5) + p("M46 96 C49 95 52 96 53 100 L55 116", w=4.5, stroke="#FFE58A")
    return phones + pad + mirrored(pad)


def phone():
    return p("M-14 -34 L14 -38 C19 -38 21 -36 21 -32 L25 8 C25 13 23 15 19 15 L-9 18 C-14 18 -16 16 -16 12 L-20 -28 C-20 -32 -18 -34 -14 -34 Z", INK, 5) + p("M-12 -27 L14 -30 L18 6 L-8 9 Z", SKY) + p("M-4 -2 C2 -10 0 -16 8 -20", w=4, stroke=BLUE) + dot(8, -20, 4, RED)


def wheel():
    ring = '<ellipse cx="0" cy="0" rx="36" ry="34" fill="none" stroke="{}" stroke-width="{}"/>'
    return ring.format(INK, 17) + ring.format("#6B3F22", 6) + p("M-32 -2 C-14 -8 14 -8 32 -2 M0 -4 V32", w=12) + p("M-32 -2 C-14 -8 14 -8 32 -2 M0 -4 V32", w=3, stroke=GREY) + dot(0, -4, 9, YELLOW, 5)


HIP_L = arm("M54 196 C28 198 18 214 30 232", glove("fist"), 38, 238, -20, .86)
ARMS = {"commuter": HIP_L + arm("M246 200 C264 208 276 218 272 230", phone() + g(glove("fist"), 2, 18, .82), 266, 212, 8, 1),
        "driver": mirrored(arm("M54 198 C28 200 14 188 24 166", glove("thumb"), 28, 152, 0, .95)) + g(wheel(), 60, 244, .84, -8) + g(glove("fist"), 34, 222, .72, -30) + p("M54 198 C40 200 34 206 33 212", w=13)}
ARM_L = {"commuter": HIP_L, "driver": g(wheel(), 60, 244, .84, -8) + p("M54 198 C40 200 34 206 33 212", w=13) + g(glove("fist"), 34, 222, .72, -30)}
WAVE = arm("M246 196 C276 194 286 172 274 148", glove("open"), 262, 136, 6, .92)
HANDS_OVER = arm("M54 200 C22 188 30 142 84 132", glove("open"), 104, 128, 62, 1.18) + mirrored(arm("M54 200 C22 188 30 142 84 132", glove("open"), 104, 128, 62, 1.18))


def jepoy(role="commuter", look=(0, 0), closed=None, arms=None):
    return shell(role) + (shut(role, closed == "happy") if closed else pupils(*look)) + nose(role) + costume(role) + (ARMS.get(role, "") if arms is None else arms)


# ------------------------------------------------------------------ logo: the word is the jeepney
WORD_W, WORD_H, BASE = 680, 268, 214
WHEELS = (170, 487)


def roofline(x):
    """Top edge of the lettering: a domed roof, a raked windshield, then the hood."""
    roof = 62 - 8 * math.sin(math.pi * min(1, max(0, x / 440)))
    t = min(1, max(0, (x - 436) / 84))
    return roof + (104 + 8 * max(0, (x - 520) / 100) - roof) * (t * t * (3 - 2 * t))


def floorline(x):
    """Bottom edge: flat, with an arch over each wheel."""
    up = max((math.sqrt(max(0, 48 ** 2 - (x - w) ** 2)) for w in WHEELS), default=0)
    return BASE - max(0, up - 8)


def bent(ch, x0, width):
    """A Titan One letter stretched between the roof and the floor of the jeepney."""
    glyphs = TITAN.getGlyphSet()
    pen = RecordingPen()
    glyphs[TITAN.getBestCmap()[ord(ch)]].draw(pen)
    pts, contours, cur = [], [], None
    def lerp(a, b, t): return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)
    for op, args in pen.value:
        if op == "moveTo":
            pts, cur = [args[0]], args[0]
        elif op == "lineTo":
            n = 14
            pts += [lerp(cur, args[0], i / n) for i in range(1, n + 1)]
            cur = args[0]
        elif op == "curveTo":
            a, b, c = args
            for i in range(1, 17):
                t = i / 16; u = 1 - t
                pts.append(tuple(u**3 * cur[k] + 3 * u * u * t * a[k] + 3 * u * t * t * b[k] + t**3 * c[k] for k in (0, 1)))
            cur = c
        elif op == "qCurveTo":
            if args[-1] is None:     # a TrueType contour made only of curves starts halfway between two control points
                cur = lerp(args[-2], args[0], .5)
                pts, args = [cur], (*args[:-1], cur)
            for q, e in decomposeQuadraticSegment(args):
                for i in range(1, 11):
                    t = i / 10; u = 1 - t
                    pts.append(tuple(u * u * cur[k] + 2 * u * t * q[k] + t * t * e[k] for k in (0, 1)))
                cur = e
        elif op == "closePath":
            contours.append(pts)
    if ch == "O":
        contours = [max(contours, key=lambda c: max(q[0] for q in c) - min(q[0] for q in c))]     # its hole becomes a window
    xs = [q[0] for c in contours for q in c]; ys = [q[1] for c in contours for q in c]
    lx, hx, ly, hy = min(xs), max(xs), min(ys), max(ys)
    d = ""
    for c in contours:
        out = []
        for x, y in c:
            X = x0 + (x - lx) / (hx - lx) * width
            t = (y - ly) / (hy - ly)
            out.append(f"{X:.1f} {floorline(X) + (roofline(X) - floorline(X)) * t:.1f}")
        d += "M" + "L".join(out) + "Z"
    return d


#         letter, left edge, width
SPREAD = [("K", 22, 92), ("O", 121, 98), ("M", 228, 112), ("Y", 346, 94), ("U", 448, 78), ("T", 534, 74)]


def tyre():
    return dot(0, 0, 35, INK) + dot(0, 0, 21, CREAM) + dot(0, 0, 21, "none", 4) + p("M0 -15 V15 M-13 -7.500 L13 7.500 M-13 7.500 L13 -7.500", w=5) + dot(0, 0, 6.5, YELLOW, 4)


def word_body(top=WHITE, low="#3F62FF"):
    letters = [bent(*l) for l in SPREAD]
    d = "".join(letters)
    # livery: a stripe that sweeps up toward the hood, painted straight across the letters
    sweep = "M0 172 C160 168 320 178 440 162 C500 154 570 156 640 152"
    edge = p(d, INK, 23, extra=' fill-rule="nonzero"')
    return "".join([
        p("M12 92 H-8 M10 124 H-22 M12 156 H-6", w=9),
        rect(584, 138, 34, 72, 8, INK), p("M596 190 H638 C651 190 651 212 638 212 H592 Z", CHROME, 7),
        edge, g(edge, 0, 7),
        # roof with its rail, windshield post, bumper
        p("M18 47 C130 26 320 26 440 46 C454 50 451 65 439 64 C320 47 130 47 22 65 C8 66 6 51 18 47 Z", RED, 7),
        p("M66 35 V22 M170 27 V14 M282 27 V14 M384 34 V22 M48 23 C160 8 292 8 404 24", w=7),
        clip("letters", d, rect(0, 0, 620, 280, 0, top) + p(sweep + " V280 H0 Z", low) + p(sweep, w=17, stroke=RED) + p(sweep, w=6, stroke=YELLOW)),
        dot(618, 156, 16, YELLOW, 7), dot(613, 151, 4.5, WHITE),
    ])


def word_eyes():
    """Someone is looking out of the O."""
    window = "M170 84 C192 84 202 98 202 118 C202 140 190 150 170 150 C150 150 138 140 138 118 C138 98 148 84 170 84 Z"
    return p(window, INK) + dot(158, 118, 13, WHITE, 0, 19) + dot(183, 118, 13, WHITE, 0, 19) + dot(162, 121, 7, INK, 0, 10.5) + dot(187, 121, 7, INK, 0, 10.5) + dot(164.5, 116, 2.8, WHITE) + dot(189.5, 116, 2.8, WHITE)


def wordmark(top=WHITE, low="#3F62FF"):
    return g(word_body(top, low) + word_eyes() + "".join(g(tyre(), x, BASE) for x in WHEELS), 26, 4)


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


CHEER = WAVE + mirrored(WAVE)
C, D = "commuter", "driver"


def act(role, x, k=.52, **kw):
    """Standing on the road at x."""
    return g(jepoy(role, **kw), x, round(177 - 270 * k, 1), k)


SCENES = {
    "no_vehicles": lambda: scene(cloud(34, 40), signpost(262), act(C, 66, look=(7, 2))),
    "no_friends": lambda: scene(act(C, 14, .5, look=(6, 0), arms=ARM_L[C] + WAVE), g(act(D, 0, .5, look=(6, 0), arms=mirrored(HIP_L) + mirrored(WAVE)), 156, 0)),
    "offline": lambda: scene(cloud(236, 40), zed(222, 46, 13), zed(242, 24, 18), act(C, 74, closed="tired")),
    "no_commuters": lambda: scene(signpost(50), act(D, 98, look=(-6, 2))),
    "checking": lambda: scene(act(D, 34, look=(8, 6), arms=ARM_L[D]), g(rect(0, 0, 70, 92, 9, WHITE, 5) + rect(20, -9, 30, 17, 6, YELLOW, 5) + p("M14 30 l6 6 l11 -12 M14 56 l6 6 l11 -12", w=5, stroke=BLUE) + p("M42 32 H57 M42 58 H57 M16 78 H57", w=5, stroke=GREY), 210, 62, 1, 6)),
    "location": lambda: scene(pin(246, 170, 1.7), act(D, 40, look=(8, 0))),
    "goodbye": lambda: scene(act(C, 80, closed="happy", arms=ARM_L[C] + WAVE)),
    "goodbye_driver": lambda: scene(act(D, 80, closed="happy", arms=ARM_L[D] + WAVE)),
    "success": lambda: scene(BURST, act(C, 82, closed="happy", arms=CHEER)),
    "approved": lambda: scene(BURST, act(D, 82, closed="happy", arms=CHEER)),
}
BURST = p("M60 60 l7 14 M262 52 l-9 12 M40 104 l14 4 M290 100 l-14 6", w=6, stroke=YELLOW) + p("M82 30 l3 13 M240 26 l-5 13", w=6, stroke=RED)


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


def main():
    logo, img = ROOT / "brand/logo", APP / "Images"
    for name, back in (("primary", None), ("on-yellow", YELLOW), ("on-blue", BLUE)):
        save(logo / f"komyut-{name}.svg", svg(WORD_W, WORD_H, rect(0, 0, WORD_W, WORD_H, 0, back) if back else "", wordmark()))
    save(img / "logo_word.svg", svg(WORD_W, WORD_H, wordmark()))
    save(APP / "Splash/splash.svg", svg(W, H, jepoy("")))
    # the same logo in moving parts, for LogoStage.cs
    save(img / "logo_body.svg", svg(WORD_W, WORD_H, g(word_body(), 26, 4)))
    save(img / "logo_eyes.svg", svg(WORD_W, WORD_H, g(word_eyes(), 26, 4)))
    save(img / "logo_wheel.svg", svg(80, 80, g(tyre(), 40, 40)))
    face = g(jepoy(""), 7, 5, .355)
    save(img / "komyut_mark.svg", svg(120, 120, rect(0, 0, 120, 120, 30, YELLOW), face))
    save(logo / "komyut-mark.svg", svg(120, 120, rect(0, 0, 120, 120, 30, YELLOW), face))
    save(APP / "AppIcon/appicon.svg", svg(456, 456, rect(0, 0, 456, 456, 0, YELLOW)))
    save(APP / "AppIcon/appiconfg.svg", svg(456, 456, g(jepoy(""), 78, 60, 1)))
    # Jepoy in layers that share one canvas, for the animated control
    layers = {"eyes": pupils(), "wave": WAVE, "hands": HANDS_OVER}
    for r, n in ((C, C), (D, D), ("", "plain")):
        layers |= {f"{n}_body": shell(r), f"{n}_blink": shut(r), f"{n}_happy": shut(r, True), f"{n}_top": nose(r) + costume(r)}
    for r in (C, D):
        layers |= {f"{r}_arms": ARMS[r], f"{r}_arm_l": ARM_L[r]}
    for name, art in layers.items():
        save(img / f"jepoy_{name}.svg", svg(W, H, art))
    save(img / "komyut_commuter.svg", svg(96, 96, dot(48, 48, 42, YELLOW, 6), p("M22 78 Q24 54 48 54 Q72 54 74 78 Q62 90 48 90 Q34 90 22 78 Z", BLUE, 6), dot(48, 36, 15, "#F2B98A", 6), p("M33 32 Q36 17 50 18 Q63 19 63 32 Q50 27 33 32 Z", INK, 3)))
    for n, make in SCENES.items():
        save(img / f"scene_{n}.svg", make())
    for n, make in ICONS.items():
        save(img / f"ic_{n}.svg", make(INK))
    for n, s in ACTIVE.items():
        save(img / f"ic_{n}_on.svg", s)


if __name__ == "__main__":
    main()
