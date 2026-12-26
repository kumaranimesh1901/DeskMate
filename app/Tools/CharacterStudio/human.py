"""The DeskMate human: one chibi rig, dressed by a style dictionary."""
import math
import numpy as np
import bpy
from geo import *

HR = np.array([.415, .375, .375])     # head radii
NECK, SHO = .47, (.205, 0, .385)      # chest frame: neck height, shoulder
HIP = (.10, 0, 0)
UA, LA, UL, LL = .20, .20, .275, .275


def headpt(u, v, off=0.0):
    """Point on the head surface. u: angle from the front, v: elevation (radians)."""
    d = np.array([math.sin(u) * math.cos(v), -math.cos(u) * math.cos(v), math.sin(v)])
    p = d * (HR + off)
    if d[2] < 0:
        p[0] *= 1 - .16 * d[2] ** 2; p[2] *= .94
        p[1] *= 1 - .10 * d[2] ** 2
    return p


class Decal:
    """A flat shape drawn on the face, following the head's curvature."""
    def __init__(self, name, mat, n, rings=5):
        self.n, self.rings = n, rings
        f = [(0, 1 + (j + 1) % n, 1 + j) for j in range(n)]
        f = [t[::-1] for t in f]
        f += [q[::-1] for q in grid_faces(rings, n, base=1)]
        self.ob = mesh(name, np.zeros((1 + rings * n, 3)), f, mat)

    def draw(self, cu, cv, poly, off):
        poly = np.asarray(poly, float); c = poly.mean(0)
        pts = [c] + [c + (p - c) * (r + 1) / self.rings for r in range(self.rings) for p in poly]
        set_verts(self.ob, [headpt(cu + x, cv + y, off) for x, y in pts])


class Stroke:
    def __init__(self, name, mat, n=14):
        self.n = n
        self.ob = mesh(name, np.zeros((n * 2, 3)), [(i, i + 1, n + i + 1, n + i) for i in range(n - 1)], mat)

    def draw(self, cu, cv, pts, width, off):
        p = bend_path([(x, y, 0) for x, y in pts], self.n, 2)[:, :2]
        t = np.gradient(p, axis=0); t /= np.linalg.norm(t, axis=1, keepdims=True) + 1e-9
        nrm = np.stack([-t[:, 1], t[:, 0]], 1)
        w = width * np.sqrt(np.clip(np.sin(np.linspace(.12, np.pi - .12, self.n)), 0, 1))[:, None]
        set_verts(self.ob, [headpt(cu + x, cv + y, off) for x, y in np.concatenate([p + nrm * w, p - nrm * w])])


def oval(rx, ry, n=28, p=2.0, clip=None):
    a = np.linspace(0, 2 * np.pi, n, endpoint=False)
    v = np.stack([rx * np.sign(np.cos(a)) * np.abs(np.cos(a)) ** (2 / p),
                  ry * np.sign(np.sin(a)) * np.abs(np.sin(a)) ** (2 / p)], 1)
    if clip is not None: v[:, 1] = np.minimum(v[:, 1], clip)
    return v


def arc(w, h, n=7):
    x = np.linspace(-1, 1, n); return [(w * a, h * (1 - a * a)) for a in x]


# ---------- hair ----------
def lock(u0, v0, u1, v1, w, off0=.045, off1=.075, tip=0.0, flat=.42, root=.55, drop=0.0, out=0.0, sweep=0.0):
    """A tapered lock lying on the head from (u0,v0) to (u1,v1); drop lets it hang below."""
    n = 16; pts = []
    for i in range(n):
        t = i / (n - 1)
        u = u0 + (u1 - u0) * (t ** 1.25) + sweep * math.sin(math.pi * t); v = v0 + (v1 - v0) * t
        pts.append(headpt(u, v, off0 + (off1 - off0) * math.sin(math.pi * min(t * .8 + .1, 1))))
    if drop:
        e = pts[-1]; dirv = np.array([e[0], e[1], 0]); dirv /= np.linalg.norm(dirv) + 1e-9
        for k in range(1, 9):
            t = k / 8; pts.append(e + dirv * out * math.sin(t * 2.2) - np.array([0, 0, drop * t]))
    pts = np.array(pts); m = len(pts)
    r = w * interp_r([(0, .03), (.10, root), (.35, 1), (.7, .85), (.92, .42), (1, max(tip, .03))], m)
    c = pts[0] / np.linalg.norm(pts[0])
    return tube_verts(pts, r, 14, flat, ref=c), grid_faces(m, 14)


def cap(back=-.75, front=.42, side=1.0, off=.05):
    """Scalp shell, open where the face shows."""
    rows, cols = 40, 72; V = []; keep = {}
    for i in range(rows):
        v = math.pi / 2 - math.pi * i / (rows - 1) * .82
        for j in range(cols):
            u = 2 * math.pi * j / cols - math.pi
            V.append(headpt(u, v, (off + .02) * min(1, .55 + .8 * max(v + .6, 0))))
            lim = front if abs(u) < side else front + (back - front) * min((abs(u) - side) / .55, 1)
            keep[(i, j)] = v > lim
    F = [(i * cols + j, i * cols + (j + 1) % cols, (i + 1) * cols + (j + 1) % cols, (i + 1) * cols + j)
         for i in range(rows - 1) for j in range(cols)
         if keep[(i, j)] and keep[(i + 1, j)] and keep[(i, (j + 1) % cols)] and keep[(i + 1, (j + 1) % cols)]]
    return np.array(V), F


def ball(c, r, rz=None):
    return ellipsoid(r, r, rz or r, 12, 16, c=c)


def fringe(ends, v0=1.15, w=.12, spread=.45, **k):
    return [lock(u * spread, v0, u, v, w, **k) for u, v in ends]


def hair_parts(style):
    P = []
    if style == "bald": return P
    if style == "buzz":
        return [cap(-.55, .55, 1.0, .018)]
    if style in ("messy", "short", "swept"):
        P.append(cap(-.62, .36 if style == "swept" else .45, 1.0, .055)); P.append(ball((0, .0, .27), .30, .19))
        for k in range(9):      # back, layered down to the nape
            u = math.pi + (k - 4) * .38
            P.append(lock(u, .75, u, -.72, .14, off0=.05, off1=.085))
        for s in (-1, 1):       # sideburns
            P += [lock(s * 1.15, .8, s * 1.12, -.34, .10), lock(s * 1.45, .8, s * 1.5, -.42, .12)]
    if style == "messy":
        P += fringe([(-.95, -.02), (-.62, .10), (-.30, .02), (.02, .13), (.33, .0), (.66, .12), (.97, -.04)], w=.125, off1=.10)
        for u, v, L in [(-.6, 1.0, .5), (.5, 1.05, .45), (1.5, .85, .5), (-1.5, .8, .5), (2.4, .8, .55), (-2.4, .85, .5), (3.1, .7, .6), (0, 1.3, .35)]:
            a = headpt(u, v + .25, .02); n = a / np.linalg.norm(a); d = headpt(u, v - .35, .02) - a
            q = bend_path([a, a + n * .06 + d * .45, a + n * .13 + d * .95, a + n * .21 + d * 1.25], 14)
            P.append((tube_verts(q, .125 * interp_r([(0, .75), (.35, 1), (.75, .55), (1, .04)], 14), 14, .6, ref=n), grid_faces(14, 14)))
    if style == "short":
        P += fringe([(-.9, .22), (-.55, .28), (-.2, .24), (.15, .30), (.5, .25), (.88, .20)], w=.13, off1=.085, spread=.7)
    if style == "swept":        # side part, long fringe swept across
        for u, v in [(-1.22, -.12), (-.98, -.10), (-.72, .02), (-.42, .10), (-.10, .20), (.22, .30)]:
            P.append(lock(.52, 1.02, u, v, .14, off0=.055, off1=.115, sweep=-.05))
        for u, v in [(.72, .22), (.98, .0), (1.22, -.1)]:
            P.append(lock(.56, 1.02, u, v, .11, off0=.055, off1=.10))
        for k in range(6):
            u = math.pi + (k - 2.5) * .5
            P.append(lock(u, .7, u, -.8, .13, drop=.06, out=.02))
    if style == "curly":
        P.append(cap(-.45, .40, 1.05, .05)); rng = np.random.RandomState(4)
        for v, n in [(1.45, 3), (1.12, 9), (.78, 14), (.46, 18), (.12, 15), (-.22, 13)]:
            for j in range(n):
                u = 2 * math.pi * (j + rng.rand() * .4) / n - math.pi
                if v < .40 and abs(u) < 1.08: continue
                P.append(ball(headpt(u, v, .075 + .03 * rng.rand()), .098 + .03 * rng.rand()))
    if style in ("bob", "wavy", "long", "ponytail", "twintails", "bun"):
        tied = style in ("ponytail", "twintails", "bun")
        P.append(cap(-.62 if tied else -.9, .34, .98, .06)); P.append(ball((0, .0, .27), .30, .19))
        P += fringe([(-.86, -.0), (-.57, .08), (-.28, .13), (.0, .10), (.29, .14), (.58, .07), (.86, -.01)], w=.12, off1=.095)
        L = dict(bob=.10, wavy=.24, long=.50).get(style, 0)
        for s in (-1, 1):      # face framing locks
            if tied: P += [lock(s * .95, 1.0, s * 1.28, -.20, .13, off1=.085), lock(s * 1.3, .95, s * 1.5, -.30, .13, off1=.085)]
            P.append(lock(s * .5, 1.1, s * 1.08, -.25, .10, off1=.10, drop=.10 + L * .75, out=.02))
        if not tied:
            for ring, (dv, w) in enumerate([(.0, .15), (.2, .13)]):
                for k in range(11 if ring == 0 else 8):
                    n = 11 if ring == 0 else 8
                    u = math.pi + (k - (n - 1) / 2) * (3.7 / (n - 1))
                    out = {"wavy": .10, "bob": -.05, "long": .035}[style]
                    P.append(lock(u, 1.0 - dv, u, -.30, w, off0=.06, off1=.10 + .02 * ring, drop=L + .12 - dv * .12,
                                  out=out, tip=.25 if style == "bob" else .05, flat=.5))
        else:
            for k in range(9):
                u = math.pi + (k - 4) * .40
                P.append(lock(u, -.62, u * .98 + .06, .9, .14, off0=.03, off1=.075, root=.7, tip=.5))
        if style == "ponytail":
            b = headpt(math.pi, .55, .10)
            P.append(ball(b, .10))
            for dx in (-.07, 0, .07):
                p = bend_path([b, b + (dx, .22, .06), b + (dx * 1.7, .30, -.28), b + (dx * .8, .20, -.68)], 18)
                P.append((tube_verts(p, .13 * interp_r([(0, .5), (.35, 1), (.75, .75), (1, .06)], 18), 14, .8, (0, 1, 0)), grid_faces(18, 14)))
        if style == "bun":
            P.append(ball(headpt(math.pi, .95, .13), .17))
        if style == "twintails":
            for s in (-1, 1):
                b = headpt(s * 1.75, .42, .07)
                for d in (-.06, .06):
                    p = bend_path([b, b + (s * .17, d, .07), b + (s * .27, d * 1.6, -.25), b + (s * .20, d, -.62)], 18)
                    P.append((tube_verts(p, .12 * interp_r([(0, .5), (.35, 1), (.75, .75), (1, .05)], 18), 14, .85, (0, 1, 0)), grid_faces(18, 14)))
    return P


class Human:
    def __init__(self, style):
        self.st = st = style; self.m = m = Materials(); self.obs = {}; self.layer = {}
        c = st["colors"]; g = m.get
        skin = g("skin", c["skin"], "skin", .6, sss=.22)
        self.hair_mat = g("hair", c["hair"], "hair", .42, spec=.5)
        top, bot, shoe = g("top", c["top"], "top", .8, spec=.2), g("bottom", c["bottom"], "bottom", .8, spec=.2), g("shoes", c["shoes"], "shoes", .5)
        acc = g("accent", c.get("accent", "#ffffff"), "accent", .6)
        white = g("white", "#f7f5f2", rough=.5)
        cols = 40
        # head
        rows = 30
        V = [headpt(2 * math.pi * j / cols, math.pi / 2 - math.pi * i / (rows - 1)) for i in range(rows) for j in range(cols)]
        self.add("head", mesh("head", V, grid_faces(rows, cols), skin), "base")
        for s, n in ((-1, "earL"), (1, "earR")):
            v, f = ellipsoid(.045, .06, .085, 12, 16); self.add(n, mesh(n, ap(T(*(headpt(s * 1.52, -.12, .012))) @ Rz(s * 20), v), f, skin), "base")
        v, f = lathe([(.075, 0), (.075, .16)], 20, 1); self.add("neck", mesh("neck", v, f, skin), "base")
        for s in "LR":
            v, f = ellipsoid(.066, .058, .074, 14, 18)
            tv, tf = ellipsoid(.022, .026, .045, 8, 10, c=((.05 if s == "L" else -.05), -.03, .01))
            V, F = join([(v, f), (tv, tf)]); self.add("hand" + s, mesh("hand" + s, V, F, skin), "base")
        # shoes: rounded upper plus sole
        def shoe_shape(p, d): return np.array([p[0], p[1] - .045 - .03 * max(-d[1], 0), max(p[2], -.055)])
        for s in "LR":
            v, f = ellipsoid(.088, .125, .085, 18, 24, shoe_shape); self.add("shoe" + s, mesh("shoe" + s, v, f, shoe), "base")
            v, f = ellipsoid(.095, .135, .035, 10, 24, lambda p, d: np.array([p[0], p[1] - .05 - .03 * max(-d[1], 0), np.clip(p[2], -.02, .02) - .055]))
            self.add("sole" + s, mesh("sole" + s, v, f, white), "base")
        self.face(c)
        self.clothes(top, bot, acc, white, skin)
        self.hair = []; self.build_hair(st["hair"])
        self.extras(st.get("extras", []), acc)
        self.props = {}; self.build_props()

    def add(self, name, ob, layer): self.obs[name] = ob; self.layer[name] = layer; return ob

    # ----- face -----
    def face(self, c):
        g = self.m.get
        dark, iris, glow = g("lash", c.get("lash", "#2b1d1c"), rough=.7), g("iris", c.get("eye", "#4a2f2a"), "eye", rough=.3), g("irisLight", c.get("eyeLight", "#a8704f"), "eyelight", rough=.3)
        hi, white = g("highlight", "#ffffff", emit=1.0), g("sclera", "#fbf7f4", rough=.5)
        mouth, tongue = g("mouth", "#7a2f34", rough=.6), g("tongue", "#e58083", rough=.6)
        blush, brow = g("blush", c.get("blush", "#f2a59a"), "blush", rough=.8), g("brow", c.get("brow", c["hair"]), "hair", rough=.7)
        D, S_ = {}, {}
        for s in "LR":
            for n, mt in (("white", white), ("iris", iris), ("glow", glow), ("pupil", dark), ("hi", hi), ("hi2", hi)):
                D[n + s] = Decal(n + s, mt, 28)
            D["blush" + s] = Decal("blush" + s, blush, 24)
            S_["lash" + s] = Stroke("lash" + s, dark); S_["brow" + s] = Stroke("brow" + s, brow)
        D["mouthOpen"], D["tongue"] = Decal("mouthOpen", mouth, 28), Decal("tongue", tongue, 28)
        S_["mouthLine"] = Stroke("mouthLine", mouth)
        self.D, self.S = D, S_
        for k, d in {**D, **S_}.items(): self.add(k, d.ob, "base")

    def pose_face(self, p):
        e, blink, gx, gy = p["eyes"], p["blink"], p["gaze"][0] * .05, p["gaze"][1] * .045
        fem = self.st.get("fem", 0)
        for s, sg in (("L", -1), ("R", 1)):
            cu, cv = sg * .385, -.17
            open_ = e in ("open", "angry", "wide", "half"); h = .235 * (1.1 if e == "wide" else 1) ; w = .160
            lid = {"half": .45, "angry": .70}.get(e, 1.0) * (1 - blink)
            closed = not open_ or lid < .15
            for n in ("white", "iris", "glow", "pupil", "hi", "hi2"): self.D[n + s].ob.hide_render = closed
            if not closed:
                top = -h + 2 * h * lid
                cl = lambda poly, dy=0: np.stack([poly[:, 0], np.minimum(poly[:, 1] + dy, top)], 1)
                q = lambda poly, dx, dy: np.stack([np.clip(poly[:, 0] + dx, -w, w), np.minimum(poly[:, 1] + dy, top)], 1)
                self.D["white" + s].draw(cu, cv, cl(oval(w, h, p=2.5)), .003)
                self.D["iris" + s].draw(cu, cv, q(oval(.126, .208, p=2.2), gx, gy - .008), .005)
                self.D["glow" + s].draw(cu, cv, q(oval(.096, .098), gx, gy - .098), .007)
                self.D["pupil" + s].draw(cu, cv, q(oval(.060, .100), gx, gy + .0), .009)
                self.D["hi" + s].draw(cu, cv, q(oval(.042, .054, p=2), gx - .046, gy + .092), .011)
                self.D["hi2" + s].draw(cu, cv, q(oval(.022, .026), gx + .048, gy - .092), .011)
                l = top + .012; tilt = {"angry": .05}.get(e, -.004 + .008 * fem) * sg
                ext = 1.14 + .10 * fem
                self.S["lash" + s].draw(cu, cv, [(x * w * ext, l - .075 * abs(x) ** 2.4 * lid + tilt * x + (.02 * fem if x * sg > .8 else 0)) for x in np.linspace(-1, 1, 9)], .021, .012)
            else:
                hgt = .075 if e == "happy" else -.055
                self.S["lash" + s].draw(cu, cv - .05, [(x, y - hgt * .4) for x, y in arc(w * 1.02, hgt)], .019, .012)
            by = .335 + p["brow"] * .05; ti = {"angry": .10}.get(e, -.012) + p.get("browTilt", 0)
            self.S["brow" + s].draw(cu * 1.02, cv + by, [(x * .105, -.03 * x * x + ti * x * sg) for x in np.linspace(-1, 1, 7)], .016, .012)
            self.D["blush" + s].draw(sg * .70, -.46, oval(.115, .062), .002)
            self.D["blush" + s].ob.hide_render = not p.get("blush", 1)
        mo = p["mouth"]; cu, cv = 0, -.55
        op = mo in ("open", "o", "big", "wail")
        self.D["mouthOpen"].ob.hide_render = not op; self.D["tongue"].ob.hide_render = mo not in ("open", "big"); self.S["mouthLine"].ob.hide_render = op
        if mo in ("open", "big"):
            k = 1.0 if mo == "open" else 1.35
            self.D["mouthOpen"].draw(cu, cv, oval(.085 * k, .085 * k, clip=.028), .004); self.D["tongue"].draw(cu, cv - .045 * k, oval(.05 * k, .03 * k), .006)
        elif mo == "o": self.D["mouthOpen"].draw(cu, cv, oval(.036, .046), .004)
        elif mo == "wail": self.D["mouthOpen"].draw(cu, cv, np.stack([oval(.09, .07)[:, 0], -np.minimum(oval(.09, .07)[:, 1], .025)], 1), .004)
        else:
            a = {"smile": -.042, "neutral": -.008, "frown": .034, "cat": -.028}[mo]
            self.S["mouthLine"].draw(cu, cv, arc(.080 if mo != "neutral" else .04, a), .011, .004)

    # ----- clothes -----
    def clothes(self, top, bot, acc, white, skin):
        o = self.st["outfit"]; self.o = o; prop = o.get("top", "hoodie")
        w = o.get("loose", 1.0)
        hem = {"hoodie": [(.10, -.09), (.215, -.095), (.245, -.03), (.25, .08), (.235, .20), (.21, .31), (.155, .40), (.09, .455)],
               "sweater": [(.10, -.07), (.205, -.075), (.25, -.02), (.262, .08), (.24, .20), (.205, .31), (.15, .40), (.095, .45)],
               "tee": [(.10, -.10), (.215, -.10), (.215, .0), (.212, .12), (.21, .24), (.195, .33), (.14, .405), (.088, .44)],
               "jacket": [(.10, -.12), (.225, -.12), (.235, .0), (.232, .12), (.225, .24), (.205, .33), (.15, .405), (.095, .46)]}[prop]
        v, f = lathe(smooth_profile([(r * (w if 0 < i < 6 else 1), z) for i, (r, z) in enumerate(hem)]), 44, .80)
        self.add("torso", mesh("torso", v, f, top), "outfit")
        ribs = acc if o.get("ribAccent") else top
        if prop in ("hoodie", "sweater"):
            v, f = lathe(smooth_profile([(.19, -.115), (.222, -.115), (.226, -.09), (.222, -.06), (.19, -.06)], 10), 44, .80)
            self.add("hem", mesh("hem", v, f, ribs), "outfit")
        if prop == "hoodie":
            a = np.linspace(0, 2 * np.pi, 40); hood = np.stack([.17 * np.sin(a), .035 - .155 * np.cos(a), .425 + .035 * -np.cos(a)], 1)
            r = .062 + .035 * (1 - np.cos(a)) / 2
            self.add("hood", mesh("hood", tube_verts(hood, r, 14, .9, (0, 0, 1)), grid_faces(40, 14), top), "outfit")
            for sg in (-1, 1):
                pth = bend_path([(sg * .055, -.165, .40), (sg * .065, -.205, .32), (sg * .062, -.218, .20)], 10)
                self.add(f"cord{sg}", mesh("cord", tube_verts(pth, [.010] * 9 + [.013], 8), grid_faces(10, 8), white if not o.get("cordAccent") else acc), "outfit")
            pk = [headbox(x, z) for z in np.linspace(-.02, .11, 8) for x in np.linspace(-1, 1, 14)]
            self.add("pocket", mesh("pocket", pk, grid_faces(8, 14, wrap=False), top), "outfit")
        elif prop in ("sweater", "tee"):
            a = np.linspace(0, 2 * np.pi, 32); col = np.stack([.098 * np.cos(a), .083 * np.sin(a), np.full(32, .438)], 1)
            self.add("collar", mesh("collar", tube_verts(col, [.022] * 32, 10, 1, (0, 0, 1)), grid_faces(32, 10), ribs), "outfit")
        elif prop == "jacket":
            # inner shirt strip, lapels and zip line
            for sg in (-1, 1):
                pth = bend_path([(sg * .10, .05, .47), (sg * .115, -.10, .44), (sg * .055, -.185, .30), (sg * .035, -.20, .12), (sg * .04, -.195, -.10)], 18)
                self.add(f"lapel{sg}", mesh("lapel", tube_verts(pth, .034 * interp_r([(0, 1), (.4, 1.15), (.7, .6), (1, .5)], 18), 10, .5, (0, -1, .3)), grid_faces(18, 10), top), "outfit")
            v = [((x * .075), -.192 - .012 * (1 - x * x) + .10 * max(z - .27, 0) * 4 * .25 - 0 * z, z) for z in np.linspace(-.10, .40, 12) for x in np.linspace(-1, 1, 6)]
            v = [(a, b + max(c - .28, 0) * .75, c) for a, b, c in v]
            self.add("shirt", mesh("shirt", v, grid_faces(12, 6, wrap=False), acc), "outfit")
        # stripe or chest mark
        if o.get("mark"):
            v = []
            star = [(math.sin(k * math.pi / 5) * (.055 if k % 2 == 0 else .025), math.cos(k * math.pi / 5) * (.055 if k % 2 == 0 else .025)) for k in range(10)]
            pts = [(0, 0)] + star if o["mark"] == "star" else [(0, 0)] + heart()
            n = len(pts) - 1
            v = [(x, -.8 * math.sqrt(max((.250 * w) ** 2 - x * x, 0)) - .004 + .05 * max(z, 0), .19 + z) for x, z in pts]
            self.add("mark", mesh("mark", v, [(0, 1 + (j + 1) % n, 1 + j) for j in range(n)], acc, False), "outfit")
        self.sleeve = {"hoodie": (.082, .092), "sweater": (.088, .108), "tee": (.09, .075), "jacket": (.078, .078)}[prop]
        self.short = prop == "tee"
        for s in "LR":
            n = 18
            self.add("arm" + s, mesh("arm" + s, np.zeros((n * 18, 3)), grid_faces(n, 18), top), "outfit")
            self.add("fore" + s, mesh("fore" + s, np.zeros((n * 14, 3)), grid_faces(n, 14), skin), "base")
            v, f = lathe(smooth_profile([(.045, -.03), (.066, -.028), (.069, 0), (.066, .028), (.045, .03)], 10), 22, 1)
            self.add("cuff" + s, mesh("cuff" + s, v, f, ribs), "outfit")
            self.add("leg" + s, mesh("leg" + s, np.zeros((22 * 20, 3)), grid_faces(22, 20), bot if o["bottom"] != "skirt" else (white if o.get("tights") else skin)), "outfit")
            self.add("shin" + s, mesh("shin" + s, np.zeros((12 * 14, 3)), grid_faces(12, 14), skin), "base")
            v, f = lathe(smooth_profile([(.05, 0), (.075, .0), (.078, .05), (.07, .10), (.05, .11)], 10), 20, 1)
            self.add("sock" + s, mesh("sock" + s, v, f, white), "base")
            if o["bottom"] == "cargo":
                v, f = rounded_box(.022, .058, .062); self.add("pock" + s, mesh("pock" + s, v, f, bot), "outfit")
        v, f = ellipsoid(.195 * (.97 if o["bottom"] != "skirt" else .85), .155, .13, 18, 28); self.add("pelvis", mesh("pelvis", v, f, bot), "outfit")
        if o["bottom"] == "skirt":
            self.skR, self.skC = 14, 60; self.add("skirt", mesh("skirt", np.zeros((14 * 60, 3)), grid_faces(14, 60), bot), "outfit")
            self.obs["skirt"].modifiers.new("t", "SOLIDIFY").thickness = .012

    # ----- hair / extras -----
    def build_hair(self, style):
        for n in list(self.hair): self.obs.pop(n); self.layer.pop(n)
        P = hair_parts(style); self.hair = []
        if P:
            V, F = join(P); self.hair_rest = V; self.add("hair", mesh("hair", V, F, self.hair_mat), "hair"); self.hair = ["hair"]

    def extras(self, ex, acc):
        g = self.m.get; self.ex = ex
        if "glasses" in ex:
            fr = g("frame", self.st["colors"].get("frame", "#26262c"), "frame", rough=.3); parts = []
            for sg in (-1, 1):
                a = np.linspace(0, 2 * np.pi, 33)
                pth = np.array([headpt(sg * .375 + .20 * math.cos(t), -.14 + .215 * math.sin(t), .045) for t in a])
                parts.append((tube_verts(pth, [.011] * 33, 8, 1, (0, -1, 0)), grid_faces(33, 8)))
                pth = np.array([headpt(sg * (.57 + .95 * t), -.10, .045 - .01 * t) for t in np.linspace(0, 1, 10)])
                parts.append((tube_verts(pth, [.010] * 10, 8), grid_faces(10, 8)))
            pth = np.array([headpt(u, -.10, .05) for u in np.linspace(-.18, .18, 8)]); parts.append((tube_verts(pth, [.010] * 8, 8), grid_faces(8, 8)))
            V, F = join(parts); self.add("glasses", mesh("glasses", V, F, fr), "glasses")
        if "beard" in ex:
            V, idx = [], {}
            R, C = 22, 60
            for i in range(R):
                for j in range(C):
                    u = -1.45 + 2.9 * j / (C - 1); t = i / (R - 1)
                    up = -.62 + .55 * (abs(u) / 1.45) ** 2.2; v = up + (-1.35 - up) * t
                    V.append(headpt(u, v, .004 + .028 * math.sin(math.pi * min(t * 1.3 + .05, 1)) * (1 - .5 * (abs(u) / 1.45) ** 3)))
            must = [headpt(u, -.385 + .02 * math.cos(u * 9) - .22 * u * u, .012) for u in np.linspace(-.24, .24, 14)]
            mv = tube_verts(np.array(must), .030 * np.sin(np.linspace(.25, np.pi - .25, 14)), 10, .7, (0, -1, 0))
            V, F = join([(np.array(V), grid_faces(R, C, wrap=False)), (mv, grid_faces(14, 10))])
            self.add("beard", mesh("beard", V, F, self.hair_mat), "beard")
        if "ribbon" in ex:
            v1, f1 = ellipsoid(.085, .035, .06, 12, 16, c=(-.075, 0, .01)); v2, f2 = ellipsoid(.085, .035, .06, 12, 16, c=(.075, 0, .01)); v3, f3 = ellipsoid(.03, .04, .035, 10, 12)
            V, F = join([(v1, f1), (v2, f2), (v3, f3)]); self.add("ribbon", mesh("ribbon", ap(T(*headpt(.78, .80, .14)) @ Ry(38), V), F, acc), "deco")
        if "starclip" in ex:
            star = [(math.sin(k * math.pi / 5) * (.07 if k % 2 == 0 else .034), 0, math.cos(k * math.pi / 5) * (.07 if k % 2 == 0 else .034)) for k in range(10)]
            V = [(x, y0, z) for y0 in (-.02, .02) for x, _, z in star] + [(0, -.035, 0)]
            F = [(20, j, (j + 1) % 10) for j in range(10)] + [(j, (j + 1) % 10, 10 + (j + 1) % 10, 10 + j) for j in range(10)]
            self.add("starclip", mesh("starclip", ap(T(*headpt(-.72, .42, .15)) @ Rz(-38) @ Rx(-20), V), F, g("gold", "#ffd45e", rough=.35), False), "deco")
            v, f = [], []
            parts = [(ap(T(*headpt(s * 1.75, .42, .075)) @ Ry(s * 60), lathe([(.075, -.03), (.085, 0), (.075, .03)], 20, 1)[0]), lathe([(.075, -.03), (.085, 0), (.075, .03)], 20, 1)[1]) for s in (-1, 1)]
            V, F = join(parts); self.add("ties", mesh("ties", V, F, acc), "deco")
        if "headphones" in ex:
            blk = g("phones", "#2f3138", rough=.4); a = np.linspace(-1.75, 1.75, 30)
            pth = np.array([(.53 * math.sin(t), .03, .04 + .50 * math.cos(t)) for t in a]); parts = [(tube_verts(pth, [.028] * 30, 10, 1.3, (0, 1, 0)), grid_faces(30, 10))]
            for s in (-1, 1): parts.append(ellipsoid(.07, .125, .135, 14, 18, c=(s * .535, .0, -.06)))
            V, F = join(parts); self.add("phones", mesh("phones", V, F, blk), "deco")
            parts = [ellipsoid(.02, .07, .08, 12, 16, c=(s * .590, .0, -.06)) for s in (-1, 1)]
            V, F = join(parts); self.add("phones2", mesh("phones2", V, F, acc), "deco")
        self.headset = [n for n in ("glasses", "beard", "ribbon", "starclip", "ties", "phones", "phones2") if n in self.obs]

    def build_props(self):
        g = self.m.get
        def box(name, sx, sy, sz, mat, c=(0, 0, 0)):
            v, f = rounded_box(sx, sy, sz, rows=18, cols=28); return mesh(name, v + np.array(c), f, mat)
        P = self.props
        al, scr, dk = g("alu", "#c9ced8", rough=.3), g("screen", "#8fd0ff", emit=.9), g("dark", "#2c2e36", rough=.5)
        # laptop: screen back faces the viewer
        P["laptop"] = [box("lapBase", .24, .16, .014, al), None]
        v, f = rounded_box(.24, .012, .155, rows=18, cols=28); lid = mesh("lapLid", ap(T(0, -.16, .0) @ Rx(18) @ T(0, 0, .155), v), f, al)
        v, f = ellipsoid(.026, .006, .026, 10, 14); logo = mesh("lapLogo", ap(T(0, -.16, 0) @ Rx(18) @ T(0, -.014, .165), v), f, scr)
        P["laptop"] = [P["laptop"][0], lid, logo]
        cov, page = g("cover", "#3d5a80", rough=.6), g("page", "#f6efdf", rough=.8)
        P["book"] = []
        for s in (-1, 1):
            v, f = rounded_box(.095, .013, .13, rows=14, cols=20); P["book"].append(mesh("cov", ap(Rz(s * -22) @ T(s * .095, 0, 0), v), f, cov))
            v, f = rounded_box(.085, .014, .118, rows=14, cols=20); P["book"].append(mesh("pg", ap(Rz(s * -22) @ T(s * .090, .016, 0), v), f, page))
        v, f = rounded_box(.15, .03, .075, rows=14, cols=24); P["gamepad"] = [mesh("gp", v, f, dk)]
        v, f = rounded_box(.095, .012, .06, rows=12, cols=20); P["gamepad"].append(mesh("gps", v + np.array((0, .024, 0)), f, scr))
        for s, h in ((-1, "#ff5d6c"), (1, "#4cc3ff")):
            v, f = rounded_box(.034, .033, .076, rows=12, cols=16); P["gamepad"].append(mesh("gpj", v + np.array((s * .13, 0, 0)), f, g("joy" + h, h, rough=.45)))
        v, f = lathe([(.018, -.11), (.024, .04)], 14, 1); P["mic"] = [mesh("micH", v, f, dk)]
        v, f = ellipsoid(.045, .045, .05, 14, 18, c=(0, 0, .075)); P["mic"].append(mesh("micB", v, f, al))
        def tri(p, d): 
            k = 1 - .55 * max((p[2] + .105) / .21, 0); return np.array([p[0] * k, p[1], p[2]])
        v, f = rounded_box(.125, .055, .105); v = np.array([tri(p, None) for p in v]); P["onigiri"] = [mesh("oni", v, f, g("rice", "#fbf8f0", rough=.8))]
        v, f = rounded_box(.055, .060, .045, rows=12, cols=16); P["onigiri"].append(mesh("nori", v + np.array((0, 0, -.065)), f, g("nori", "#24382f", rough=.7)))
        for n, obs in P.items():
            for i, ob in enumerate(obs): self.add(f"prop_{n}_{i}", ob, "base")

    # ----- pose -----
    def pose(self, p):
        self._pose(p)
        if p["ground"]:
            low = min(ap(self.H, self.hair_rest)[:, 2].min() if self.hair else 9, ap(self.H, headpt(0, 0))[2] - .37)
            if low < 0: self._pose({**p, "z": p["z"] - low * p["ground"]})

    def _pose(self, p):
        O = self.obs
        R = T(p["x"], p["y"], p["z"]) @ Rz(p["yaw"]) @ Rx(p["pitch"]) @ Ry(p["roll"])
        P = R @ T(p["px"], p["py"], p["pz"]) @ Rz(p["ptwist"]) @ Rx(p["plean"]) @ Ry(p["proll"])
        C = P @ T(0, 0, .02) @ Rz(p["twist"]) @ Rx(p["lean"]) @ Ry(p["side"]) @ S(1, 1, p["breath"])
        H = C @ T(0, 0, NECK) @ Rz(p["hyaw"]) @ Rx(p["hpitch"]) @ Ry(p["hroll"]) @ T(0, -.01, .33)
        self.H, self.C, self.P, self.R = H, C, P, R
        self.pose_face(p)
        for n in ("head", "earL", "earR", *self.D, *self.S, *self.headset): place(O[n], H)
        place(O["neck"], C @ T(0, 0, .40))
        for n in ("torso", "hem", "hood", "cord-1", "cord1", "pocket", "collar", "lapel-1", "lapel1", "shirt", "mark"):
            if n in O: place(O[n], C)
        place(O["pelvis"], P)
        if self.hair:
            V = self.hair_rest.copy(); d = np.clip(-.05 - V[:, 2], 0, 1) ** 1.35
            V[:, 0] += p["sway"][0] * d; V[:, 1] += p["sway"][1] * d
            # keep long hair outside the shoulders and back
            set_verts(O["hair"], V); place(O["hair"], H)
        frames = {"root": R, "pelvis": P, "chest": C, "head": H, "world": np.eye(4)}
        thighs = []
        for s, sg in (("L", -1), ("R", 1)):
            # arm
            fr, tgt = p["hand" + s]; sh = ap(C, (sg * SHO[0], SHO[1], SHO[2])); t = ap(frames[fr], tgt)
            pole = ap(C, np.array(p["elbow" + s])) - ap(C, (0, 0, 0)); el, ha = ik(sh, t, UA, LA, pole)
            inner = ap(C, (sg * .12, 0, .36)); w0, w1 = self.sleeve
            if self.short:
                path = bend_path([inner, sh, sh + (el - sh) * .95], 18, 2); r = interp_r([(0, w0), (.5, w0), (1, w1 * 1.12)], 18)
            else:
                path = bend_path([inner, sh, el, ha], 18, 2)
                r = interp_r([(0, w0 * .95), (.35, w0), (.62, (w0 + w1) / 2), (.85, w1), (.97, w1 * .72), (1, .05)], 18); r *= 1 + .025 * np.sin(np.linspace(0, 17, 18))
            set_verts(O["arm" + s], tube_verts(path, r, 18, 1, (0, 1, 0)))
            set_verts(O["fore" + s], tube_verts(bend_path([sh + (el - sh) * .5, el, ha], 18, 2), interp_r([(0, .052), (1, .045)], 18), 14))
            d = ha - el; d /= np.linalg.norm(d); up = -d; ref = C[:3, 0]
            x = ref - up * ref.dot(up); x /= np.linalg.norm(x) + 1e-9; y = np.cross(up, x); M = np.eye(4); M[:3, 0], M[:3, 1], M[:3, 2], M[:3, 3] = x, y, up, ha
            place(O["hand" + s], M @ T(0, 0, -.045)); place(O["cuff" + s], M @ T(0, 0, .018)); O["cuff" + s].hide_render = self.short
            self.__dict__["M" + s] = M @ T(0, 0, -.05)
            # leg
            hip = ap(P, (sg * HIP[0], 0, 0)); fr, tgt = p["foot" + s]; an = ap(frames[fr], tgt); pole = (frames[p["kneeFrame"]][:3, :3] @ np.array(p["knee" + s]))
            kn, an = ik(hip, an, UL, LL, pole); thighs.append((hip, kn, an))
            fp = p["footPitch" + s]; F = frames[fr].copy(); F[:3, 3] = an
            Fo = F @ Rz(p["footYaw" + s] * sg) @ Rx(fp)
            place(O["shoe" + s], Fo); place(O["sole" + s], Fo); place(O["sock" + s], Fo @ T(0, 0, .02))
            b = self.o["bottom"]; full = b in ("cargo", "jeans")
            O["sock" + s].hide_render = full; O["shin" + s].hide_render = full
            if full:
                k = 1.0 if b == "cargo" else .84
                path = bend_path([hip + (0, 0, .03), kn, an + (an - kn) * -.02 + np.array([0, 0, -.005])], 22, 2)
                r = k * interp_r([(0, .112), (.3, .120), (.55, .112), (.8, .118), (.93, .112), (1, .085)], 22) * (1 + .03 * np.sin(np.linspace(0, 26, 22)) * np.linspace(0, 1, 22))
            else:
                e = .52 if b == "shorts" else .3
                path = bend_path([hip + (0, 0, .03), kn, an], 40, 2)[:int(40 * e)]; path = bend_path(path, 22, 0)
                r = interp_r([(0, .112), (.6, .122), (.93, .128), (.96, .112), (1, .05)] if b == "shorts" else [(0, .078), (1, .072)], 22)
            set_verts(O["leg" + s], tube_verts(path, r, 20, 1, (0, 1, 0)))
            set_verts(O["shin" + s], tube_verts(bend_path([hip, kn, an], 12, 1), interp_r([(0, .074), (.5, .066), (1, .056)], 12), 14))
            if b == "cargo":
                q = hip + (kn - hip) * .92; z = (hip - kn) / np.linalg.norm(hip - kn); x = P[:3, 0] * sg; x = x - z * x.dot(z); x /= np.linalg.norm(x); y = np.cross(z, x); N = np.eye(4); N[:3, 0], N[:3, 1], N[:3, 2], N[:3, 3] = x, y, z, q + x * .112
                place(O["pock" + s], N)
        if "skirt" in O:
            V = np.zeros((self.skR, self.skC, 3)); top = .175
            for i in range(self.skR):
                t = i / (self.skR - 1); rad = top + .115 * t ** .8
                for j in range(self.skC):
                    a = 2 * math.pi * j / self.skC; rr = rad * (1 + .055 * t * math.cos(a * 15))
                    V[i, j] = (rr * math.cos(a), rr * .85 * math.sin(a), .06 - .27 * t)
            V = ap(P, V.reshape(-1, 3))
            for _ in range(3):
                for hip, kn, an in thighs:      # cloth rests on the thighs
                    ax = kn - hip; L2 = ax.dot(ax); q = np.clip(((V - hip) @ ax) / L2, 0, 1.1)[:, None]; c = hip + ax * q; d = V - c; n = np.linalg.norm(d, axis=1, keepdims=True)
                    V = np.where(n < .098, c + d / (n + 1e-6) * .098, V)
            V = V.reshape(self.skR, self.skC, 3)
            for _ in range(2):
                V[1:-1] = (V[1:-1] * 2 + V[:-2] + V[2:]) / 4
            place(O["skirt"], np.eye(4)); set_verts(O["skirt"], V.reshape(-1, 3))
        for n, obs in self.props.items():
            on = n in p["props"]
            if on:
                fr, M = p["props"][n]; M = {"handL": self.ML, "handR": self.MR, **frames}[fr] @ M
            for ob in obs:
                ob.hide_render = not on
                if on: place(ob, M)


def headbox(x, z):
    """Kangaroo pocket patch following the front of the torso."""
    r = .262; X = x * (.135 - .035 * max((z - .03) / .08, 0)); return (X, -.8 * math.sqrt(r * r - X * X) - .006 + .0 * z, z)


def heart():
    out = []
    for k in range(24):
        t = 2 * math.pi * k / 24; out.append((16 * math.sin(t) ** 3 * .0032, (13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)) * .0032))
    return out


REST = dict(x=0, y=0, z=0, yaw=0, pitch=0, roll=0, px=0, py=0, pz=.60, ptwist=0, plean=0, proll=0,
            twist=0, lean=0, side=0, breath=1.0, ground=0, hyaw=0, hpitch=0, hroll=0, sway=(0, 0),
            handL=("chest", (-.285, -.03, .02)), handR=("chest", (.285, -.03, .02)), elbowL=(-.5, 1, 0), elbowR=(.5, 1, 0),
            footL=("root", (-.115, 0, .075)), footR=("root", (.115, 0, .075)), kneeL=(-.15, -1, 0), kneeR=(.15, -1, 0), kneeFrame="root",
            footPitchL=0, footPitchR=0, footYawL=12, footYawR=12,
            eyes="open", blink=0, gaze=(0, 0), brow=0, mouth="smile", blush=1, props={})
