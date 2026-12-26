"""Bolt the dog and Nyx the robot. They share clip names with the humans so the app treats everyone alike."""
import math
import numpy as np
import bpy
from geo import *
from human import Decal, Stroke, oval, arc, mesh
from clips import sin, cos, ease, blink, LOOK_YAW, LOOK_PITCH


class Figure:
    def __init__(self): self.m = Materials(); self.obs = {}; self.layer = {}
    def add(self, n, ob, layer="base"): self.obs[n] = ob; self.layer[n] = layer; return ob
    def ell(self, n, rx, ry, rz, mat, c=(0, 0, 0), shape=None): v, f = ellipsoid(rx, ry, rz, 22, 30, shape, c); return self.add(n, mesh(n, v, f, mat))
    def tube(self, n, rings, mat, cols=16): return self.add(n, mesh(n, np.zeros((rings * cols, 3)), grid_faces(rings, cols), mat))


def lerp(a, b, t):
    out = {}
    for k in a:
        x, y = a[k], b[k]
        if isinstance(x, (int, float)): out[k] = x + (y - x) * t
        elif isinstance(x, tuple) and isinstance(x[0], (int, float)): out[k] = tuple(np.array(x) * (1 - t) + np.array(y) * t)
        else: out[k] = x if t < .5 else y
    return out


def keyed(ks, n):
    out = []
    for i in range(n):
        t = i / (n - 1)
        for (t0, a), (t1, b) in zip(ks, ks[1:]):
            if t0 <= t <= t1 + 1e-9: out.append(lerp(a, b, ease((t - t0) / (t1 - t0)))); break
    return out


# =============================== BOLT ===============================
DOG = dict(x=0, z=0, yaw=28, pitch=0, roll=0, bz=.44, bpitch=0, broll=0, btwist=0, breath=1, hyaw=-12, hpitch=0, hroll=0, hx=0, hy=0, hz=0,
           fl=(-.13, -.24, 0), fr=(.13, -.24, 0), bl=(-.13, .24, 0), br=(.13, .24, 0), tail=0, tailUp=1.0, ears=0, eyes="open", blink=0, gaze=(0, 0), mouth="smile", ball=None, item=None)
HD = np.array([.33, .30, .29])


def dogpt(u, v, off=0.0):
    d = np.array([math.sin(u) * math.cos(v), -math.cos(u) * math.cos(v), math.sin(v)]); p = d * (HD + off)
    if d[2] < 0: p[0] *= 1 + .06 * abs(d[2])
    return p


class Dog(Figure):
    def __init__(self):
        super().__init__(); g = self.m.get
        br, cr, dk = g("fur", "#b9743c", "hair", .8, spec=.15, sss=.06), g("cream", "#fbe9cf", "skin", .85, spec=.15, sss=.10), g("nose", "#2a1f1e", rough=.3)
        wh, hi, irs, col, tag = g("w", "#fffaf4"), g("hi", "#ffffff", emit=1), g("iris", "#5a3320"), g("collar", "#3f7fe0", rough=.5), g("tag", "#ffd45e", rough=.3)
        tg, dkb = g("tongue", "#f08a92"), g("ear", "#8d5227", rough=.85, spec=.1)
        rows, cols = 30, 44
        V = [dogpt(2 * math.pi * j / cols, math.pi / 2 - math.pi * i / (rows - 1)) for i in range(rows) for j in range(cols)]
        self.add("head", mesh("head", V, grid_faces(rows, cols), br))
        self.ell("muzzle", .155, .13, .115, cr, (0, -.25, -.10)); self.ell("nose", .048, .035, .034, dk, (0, -.378, -.055))
        self.ell("cheekL", .13, .10, .12, cr, (-.13, -.175, -.155)); self.ell("cheekR", .13, .10, .12, cr, (.13, -.175, -.155))
        blaze = Decal("blaze", cr, 24); self.add("blaze", blaze.ob); a = np.linspace(0, 2 * np.pi, 24, endpoint=False)
        blaze.ob  # drawn once, it never deforms
        pts = np.stack([.075 * np.cos(a) * (1 - .55 * (np.sin(a) + 1) / 2), .52 * np.sin(a)], 1); c = pts.mean(0)
        set_verts(blaze.ob, [dogpt(x, .40 + y, .004) for x, y in [c] + [c + (q - c) * (r + 1) / 5 for r in range(5) for q in pts]])
        self.D = {}
        for s in "LR":
            for n, mt in (("iris", irs), ("pupil", dk), ("hi", hi), ("hi2", hi)): d = Decal(n + s, mt, 24); self.D[n + s] = d; self.add(n + s, d.ob)
            st = Stroke("lid" + s, dk); self.D["lid" + s] = st; self.add("lid" + s, st.ob); b = Stroke("brow" + s, cr); self.D["brow" + s] = b; self.add("brow" + s, b.ob)
            self.tube("ear" + s, 14, dkb)
            for l in ("f", "b"): self.tube(l + s, 14, br); self.ell("paw" + l + s, .082, .105, .060, cr, (0, -.025, .055))
        v, f = lathe([(.001, 0), (.038, .0), (.030, -.025), (.001, -.045)], 18, 1.3); self.add("tongueO", mesh("tongueO", ap(T(0, -.315, -.185) @ Rx(-20), v * (1, 1, 1.7)), f, tg))
        pth = bend_path([(-.075, -.365, -.115), (-.04, -.372, -.145), (0, -.380, -.115), (.04, -.372, -.145), (.075, -.365, -.115)], 16, 1); self.add("mouth", mesh("mouth", tube_verts(pth, [.0085] * 16, 8), grid_faces(16, 8), dk))
        self.ell("body", .205, .335, .195, br, shape=lambda p, d: p * (1 + .10 * -d[1], 1, 1 + .10 * -d[1])); self.ell("belly", .165, .27, .15, cr, (0, -.04, -.062)); self.ell("chest", .150, .13, .165, cr, (0, -.235, -.01))
        a = np.linspace(0, 2 * np.pi, 34); ring = np.stack([.175 * np.cos(a), .03 + .02 * np.cos(2 * a), .165 * np.sin(a)], 1)
        self.add("collar", mesh("collar", tube_verts(ring, [.028] * 34, 10, 1, (0, 1, 0)), grid_faces(34, 10), col)); self.ell("tag", .040, .014, .040, tag, (0, -.055, -.185))
        self.tube("tail", 16, br); self.ell("tailtip", .062, .062, .070, cr)
        bl, bs = g("ball", "#ff6a5a", rough=.5), g("stripe", "#fff4e6", rough=.5)
        self.ell("ball", .105, .105, .105, bl); v, f = lathe([(.1065, -.018), (.1085, 0), (.1065, .018)], 36, 1); self.add("ballS", mesh("ballS", v, f, bs))
        v, f = lathe(smooth_profile([(.13, 0), (.175, .0), (.165, .06), (.14, .10), (.115, .095), (.11, .05)]), 34, 1); self.add("bowl", mesh("bowl", v, f, col))
        self.ell("food", .118, .118, .045, dkb, (0, 0, .085))
        P1 = [ellipsoid(.034, .034, .034, 10, 12, c=(sx * .11, 0, sz * .026)) for sx in (-1, 1) for sz in (-1, 1)] + [(ap(Ry(90), lathe([(.024, -.11), (.024, .11)], 12, 1)[0]), lathe([(.024, -.11), (.024, .11)], 12, 1)[1])]
        V, F = join(P1); self.add("bone", mesh("bone", V, F, bs))
        al, scr = g("alu", "#c9ced8", rough=.3), g("scr", "#8fd0ff", emit=.9)
        v, f = rounded_box(.22, .15, .014, rows=18, cols=28); v2, f2 = rounded_box(.22, .012, .145, rows=18, cols=28)
        V, F = join([(v, f), (ap(T(0, -.15, 0) @ Rx(20) @ T(0, 0, .145), v2), f2)]); self.add("laptop", mesh("laptop", V, F, al)); v, f = ellipsoid(.026, .006, .026, 10, 14); self.add("logo", mesh("logo", ap(T(0, -.15, 0) @ Rx(20) @ T(0, -.014, .155), v), f, scr))

    def pose(self, p):
        O = self.obs; R = T(p["x"], 0, p["z"]) @ Rz(p["yaw"]) @ Rx(p["pitch"]) @ Ry(p["roll"])
        B = R @ T(0, 0, p["bz"]) @ Rz(p["btwist"]) @ Rx(p["bpitch"]) @ Ry(p["broll"])
        for n in ("body", "belly", "chest"): place(O[n], B @ S(p["breath"], 1, p["breath"]))
        N = B @ T(0, -.27, .13); place(O["collar"], N @ Rx(24)); place(O["tag"], N @ Rx(24))
        base = B @ T(0, -.30, .22); up = R[:3, :3]      # the head keeps its own balance
        H = np.eye(4); H[:3, 3] = base[:3, 3]; Q = R.copy(); Q[:3, 3] = 0
        H = H @ Q @ T(p["hx"], p["hy"], p["hz"] + .17) @ Rz(p["hyaw"]) @ Rx(p["hpitch"]) @ Ry(p["hroll"] + p["broll"])
        for n in ("head", "muzzle", "nose", "cheekL", "cheekR", "blaze", "tongueO", "mouth"): place(O[n], H)
        O["tongueO"].hide_render = p["mouth"] != "open"; self.face(p, H)
        for s, sg in (("L", -1), ("R", 1)):
            e = p["ears"]; a = ap(H, (sg * .20, .03, .235)); pth = bend_path([a, ap(H, (sg * (.31 + .04 * e), .02, .26 + .05 * e)), ap(H, (sg * (.40 + .10 * e), .0, .10 + .16 * e)), ap(H, (sg * (.385 + .16 * e), -.02, -.10 + .26 * e))], 14)
            set_verts(O["ear" + s], tube_verts(pth, .095 * interp_r([(0, .35), (.25, .9), (.65, 1.05), (.9, .7), (1, .05)], 14), 16, .42, H[:3, 0] * sg))
            for l, y in (("f", -.20), ("b", .20)):
                hip = ap(B, (sg * .125, y, -.05)); foot = ap(R, np.array(p[l + s.lower()])); bend = R[:3, 1] * (.05 if l == "b" else -.02)
                k = (hip + foot) / 2 + bend; set_verts(O[l + s], tube_verts(bend_path([hip, k, foot + (0, 0, .06)], 14, 2), interp_r([(0, .105 if l == "b" else .09), (.5, .080), (1, .066)], 14), 16, 1, (0, 1, 0)))
                F = R.copy(); F[:3, 3] = foot; place(O["paw" + l + s], F)
        tb = ap(B, (0, .30, .08)); w = p["tail"]; u = p["tailUp"]; tip = ap(B, (.20 * w, .46, .08 + .32 * u)); mid = ap(B, (.05 * w, .46, .10 + .10 * u))
        set_verts(O["tail"], tube_verts(bend_path([tb, mid, tip], 16), interp_r([(0, .05), (.5, .062), (1, .058)], 16), 16)); place(O["tailtip"], T(*tip))
        it = p["item"] or {}
        for n, parts in (("ball", ("ball", "ballS")), ("bowl", ("bowl", "food")), ("bone", ("bone",)), ("laptop", ("laptop", "logo"))):
            for q in parts:
                O[q].hide_render = n not in it
                if n in it: fr, M = it[n]; place(O[q], (H if fr == "head" else R) @ M)

    def face(self, p, H):
        e, bl = p["eyes"], p["blink"]; gx, gy = p["gaze"][0] * .05, p["gaze"][1] * .04
        for s, sg in (("L", -1), ("R", 1)):
            cu, cv = sg * .47, .20; h = .215 * (1.15 if e == "wide" else 1); lid = (.5 if e in ("half", "angry") else 1) * (1 - bl); closed = e in ("happy", "sleep") or lid < .2; top = -h + 2 * h * lid
            for n, r, dx, dy in (("iris", (.150, h), 0, 0), ("pupil", (.110, h * .74), gx, gy + .01), ("hi", (.036, .044), gx - .038, gy + .070), ("hi2", (.018, .020), gx + .036, gy - .060)):
                d = self.D[n + s]; d.ob.hide_render = closed; place(d.ob, H)
                if not closed:
                    o = oval(*r) + (dx, dy); o[:, 1] = np.minimum(o[:, 1], top); self.draw(d, cu, cv, o, .004 + .002 * ["iris", "pupil", "hi", "hi2"].index(n))
            L = self.D["lid" + s]; place(L.ob, H); place(self.D["brow" + s].ob, H); L.ob.hide_render = not closed and lid > .9
            y = (arc(.115, .07 if e == "happy" else -.05) if closed else [(x * .12, top + (.05 * sg * -x if e == "angry" else 0) * -1) for x in np.linspace(-1, 1, 7)]); self.stroke(L, cu, cv - (.02 if closed else 0), y, .018, .013)
            self.stroke(self.D["brow" + s], cu * .92, cv + .30 + (.04 if e == "wide" else 0), [(x * .055, (.05 * sg * x if e == "angry" else -.02 * x * x)) for x in np.linspace(-1, 1, 5)], .030, .006)

    @staticmethod
    def draw(d, cu, cv, poly, off):
        c = poly.mean(0); set_verts(d.ob, [dogpt(cu + x, cv + y, off) for x, y in [c] + [c + (q - c) * (r + 1) / d.rings for r in range(d.rings) for q in poly]])

    @staticmethod
    def stroke(s, cu, cv, pts, w, off):
        p = bend_path([(x, y, 0) for x, y in pts], s.n, 2)[:, :2]; t = np.gradient(p, axis=0); t /= np.linalg.norm(t, axis=1, keepdims=True) + 1e-9; n = np.stack([-t[:, 1], t[:, 0]], 1)
        W = w * np.sqrt(np.clip(np.sin(np.linspace(.15, np.pi - .15, s.n)), 0, 1))[:, None]; set_verts(s.ob, [dogpt(cu + x, cv + y, off) for x, y in np.concatenate([p + n * W, p - n * W])])


def D(b=DOG, **k): return {**b, **k}


DSIT = D(bz=.34, bpitch=-34, fl=(-.12, -.25, 0), fr=(.12, -.25, 0), bl=(-.20, .06, 0), br=(.20, .06, 0), tailUp=.1, hz=-.04, mouth="open")
DLIE = D(yaw=62, bz=.19, fl=(-.12, -.44, 0), fr=(.12, -.44, 0), bl=(-.22, .10, 0), br=(.22, .10, 0), hz=-.27, hy=-.12, hyaw=-38, hpitch=4, tailUp=-.1, eyes="sleep", mouth="smile", ears=-.1)


def dog_gait(n, stride, lift, bound):
    out = []
    for i in range(n):
        t = i / n; k = {}
        for nme, sx, y, o in (("fl", -1, -.24, 0), ("br", 1, .24, .06 if not bound else .55), ("fr", 1, -.24, .5 if not bound else .10), ("bl", -1, .24, .56 if not bound else .45)):
            q = (t + o) % 1
            if q < .5: yy = -stride + 4 * stride * q; z = 0
            else: u = (q - .5) * 2; yy = stride - 2 * stride * ease(u); z = lift * math.sin(math.pi * u)
            k[nme] = (sx * .115, y + yy, z)
        out.append(D(yaw=70, hyaw=-14, bz=.44 + (.055 * sin(t) if bound else .012 * sin(2 * t)), bpitch=(9 * cos(t) if bound else 0), btwist=4 * sin(t), hz=.012 * sin(2 * t + .2), hroll=2 * sin(t), hpitch=(-4 * cos(t) if bound else 0), tail=sin(2 * t), ears=(.45 + .35 * sin(t + .2) if bound else .08 * sin(2 * t)), mouth="open", **k))
    return out


def dog_clips():
    r = range
    idle = lambda: [D(breath=1 + .015 * sin(i / 30), tail=.9 * sin(3 * i / 30), hroll=2 * sin(i / 30), hz=.006 * sin(i / 30 - .1), blink=max(blink(i, 8), blink(i, 22))) for i in r(30)]
    look = lambda: [D(yaw=8 + y * .25, hyaw=y * .70 - 6, hpitch=hp * .9, gaze=(y / 60 * .8, -hp / 20 * .7), ears=.12 if hp < 0 else 0) for hp in LOOK_PITCH for y in LOOK_YAW]
    walk = lambda: dog_gait(16, .13, .09, False); run = lambda: dog_gait(12, .22, .15, True)
    turn = lambda: [lerp(D(), {**walk()[0]}, ease((i + 1) / 6)) for i in r(5)]
    sit = lambda: [D(DSIT, breath=1 + .015 * sin(i / 20), tail=1.1 * sin(3 * i / 20), hroll=5 * sin(i / 20), blink=blink(i, 9)) for i in r(20)]
    perch = lambda: [D(DLIE, yaw=34, hyaw=-20, fl=(-.12, -.40, -.12 - .03 * sin(i / 20)), fr=(.12, -.40, -.12 + .03 * sin(i / 20)), hz=-.12, eyes="open", mouth="open", tail=sin(3 * i / 20), tailUp=.7, hroll=4 * sin(i / 20), blink=blink(i, 7)) for i in r(20)]
    sleep = lambda: [D(DLIE, breath=1 + .035 * sin(i / 16), hz=-.27 + .008 * sin(i / 16)) for i in r(16)]
    def dance():      # up on the hind legs
        out = []
        for i in r(32):
            t = i / 32; s = sin(2 * t); b = abs(sin(2 * t)); out.append(D(yaw=14 * s, bz=.46 + .03 * b, bpitch=-68, broll=0, x=.05 * s, bl=(-.14, .02, .06 * max(s, 0)), br=(.14, .02, .06 * max(-s, 0)), fl=(-.20, -.32, .56 + .07 * sin(4 * t)), fr=(.20, -.32, .56 - .07 * sin(4 * t)), hz=.05, hy=.10, hyaw=0, hroll=11 * s, tail=1.3 * sin(4 * t), tailUp=.2, ears=.2 + .3 * b, mouth="open", eyes="happy" if (i // 8) % 2 else "open"))
        return out
    lap = {"laptop": ("root", T(0, -.42, .02))}
    work = lambda: [D(DSIT, yaw=0, hyaw=4 * sin(i / 16), hpitch=14, gaze=(0, -.8), item=lap, mouth="smile", fl=(-.11, -.38, .03 + .035 * max(sin(4 * i / 16), 0)), fr=(.11, -.38, .03 + .035 * max(-sin(4 * i / 16), 0)), tail=sin(2 * i / 16), blink=blink(i, 6)) for i in r(16)]
    bowl = {"bowl": ("root", T(0, -.62, 0))}
    eat = lambda: [D(yaw=52, x=-.14, hyaw=-10, bpitch=10, hz=-.27 + .025 * sin(5 * i / 20) - .02, hy=-.12, hpitch=26 + 4 * sin(5 * i / 20), eyes="happy" if i > 9 else "open", gaze=(0, -1), item=bowl, tail=1.2 * sin(4 * i / 20), mouth="smile") for i in r(20)]
    up = D(bz=.50, bpitch=-14, fl=(-.13, -.36, .20), fr=(.13, -.36, .22), bl=(-.13, .36, .12), br=(.13, .36, .10), ears=.9, eyes="happy", mouth="open"); pre = D(bz=.33, bpitch=6, hz=-.05, ears=-.1)
    jump = lambda: keyed([(0, D()), (.2, pre), (.38, up), (.66, D(up, ears=.5, bpitch=4)), (.82, D(pre, mouth="open")), (1, D())], 13)
    def wave():
        out = []
        for i in r(20):
            t = i / 20; a = ease(min(t / .18, (1 - t) / .18, 1)); out.append(D(DSIT, yaw=16, fr=(.12 + .12 * a, -.25 - .17 * a, (.42 + .07 * sin(3.5 * t)) * a), hroll=8 * a, tail=1.2 * sin(3 * t), eyes="happy" if a > .6 else "open"))
        return out
    interact = lambda: [D(yaw=22, bz=.44 + .05 * abs(sin(2 * i / 14)), hroll=10 * sin(2 * i / 14), tail=1.5 * sin(4 * i / 14), ears=.5 * abs(sin(2 * i / 14)), eyes="happy", mouth="open") for i in r(14)]
    dragged = lambda: [D(yaw=20, bz=.62, bpitch=-52, fl=(-.14, -.26, .36 + .05 * sin(i / 14)), fr=(.14, -.26, .36 - .05 * sin(i / 14)), bl=(-.13, .12 + .05 * cos(i / 14), .08), br=(.13, .12 - .05 * cos(i / 14), .08), hy=.06, hroll=6 * sin(i / 14), tail=.5 * sin(i / 14), tailUp=-.5, eyes="wide", ears=.25) for i in r(14)]
    fall = lambda: [D(yaw=50, bz=.50, bpitch=12, fl=(-.17, -.42, .22 + .08 * sin(i / 8)), fr=(.17, -.42, .22 - .08 * sin(i / 8)), bl=(-.17, .42, .26 - .08 * sin(i / 8)), br=(.17, .42, .26 + .08 * sin(i / 8)), ears=1.3, eyes="wide", mouth="open", tailUp=1.5) for i in r(8)]
    flat = D(DLIE, bz=.15, fl=(-.26, -.40, 0), fr=(.26, -.40, 0), bl=(-.28, .34, 0), br=(.28, .34, 0), eyes="happy", ears=.3, hz=-.25)
    def land():
        o = keyed([(0, flat), (.12, D(flat, bz=.18, ears=0)), (.35, D(flat, eyes="half")), (.60, D(bz=.38, yaw=45, hz=-.05, eyes="half")), (1, D(eyes="angry"))], 24)
        for i in r(15, 22): o[i] = D(o[i], hroll=16 * math.sin(i * 2.1), broll=6 * math.sin(i * 2.1 + .8), ears=.5)
        return o
    annoyed = lambda: [D(eyes="angry", yaw=10, hyaw=-6 + 8 * sin(2 * i / 18), hpitch=4, bz=.43, tailUp=.2, tail=.3 * sin(i / 18), fr=(.13, -.24 - .02, .045 * abs(sin(1.5 * i / 18))), mouth="smile", blink=blink(i, 12)) for i in r(18)]
    def play():       # pushes a ball back and forth
        out = []
        for i in r(24):
            t = i / 24; bx = -.60 - .13 * (sin(t) * .5 + .5); hit = max(0, cos(t)); out.append(D(yaw=58, x=-.18, hyaw=-14, bz=.44 - .07 * hit, bpitch=10 * hit, hz=-.10 * hit, fr=(.10, -.26 - .22 * hit, .13 * hit), tail=1.4 * sin(4 * t), ears=.3 * hit, mouth="open", eyes="happy" if i < 10 else "open", gaze=(0, -.8), item={"ball": ("root", T(0, bx, .105) @ Rx(bx * 540))}))
        return out
    game = lambda: [D(DLIE, yaw=40, hyaw=-24, eyes="happy" if i % 12 < 6 else "open", fl=(-.10, -.40, .03), fr=(.10, -.40, .03), hz=-.17 + .012 * sin(3 * i / 16), hpitch=10, tailUp=.8, tail=1.2 * sin(3 * i / 16), item={"bone": ("head", T(0, -.36, -.20) @ Ry(8 * sin(3 * i / 16)))}) for i in r(16)]
    return {"idle": (idle, 12, True), "look": (look, 0, False), "turn": (turn, 20, False), "walk": (walk, 20, True), "run": (run, 24, True),
            "sit_down": (lambda: keyed([(0, D()), (1, DSIT)], 7), 16, False), "sit": (sit, 10, True), "perch": (perch, 12, True), "lie_down": (lambda: keyed([(0, DSIT), (.6, D(DLIE, eyes="half")), (1, DLIE)], 9), 14, False), "sleep": (sleep, 6, True),
            "dance": (dance, 16, True), "work": (work, 12, True), "eat": (eat, 12, True), "jump": (jump, 18, False), "wave": (wave, 15, False), "interact": (interact, 14, False), "dragged": (dragged, 14, True), "fall": (fall, 14, True), "land": (land, 13, False), "annoyed": (annoyed, 12, True),
            "play": (play, 16, True), "game": (game, 12, True)}


# =============================== NYX ===============================
BOT = dict(x=0, z=0, yaw=0, lean=0, roll=0, fz=.20, hyaw=0, hpitch=0, hroll=0, hz=0, hl=(-.36, -.04, .42), hr=(.36, -.04, .42), handR=0, handL=0, eyes="open", blink=0, gaze=(0, 0), mouth="smile", glow=1.0, ring=0, item=None, flame=1.0)
RB = np.array([.43, .36, .35])


def botpt(x, y, off=0.0):
    """Visor surface: a rounded box shell seen from the front."""
    e = .72; u, v = x, y; d = np.array([math.sin(u) * math.cos(v), -math.cos(u) * math.cos(v), math.sin(v)]); return np.sign(d) * np.abs(d) ** e * (RB + off)


class Bot(Figure):
    def __init__(self):
        super().__init__(); g = self.m.get
        w, bl, dk, vz, led = g("shell", "#f4f7fb", "skin", .28, spec=.6), g("blue", "#3d8bff", "top", .3, spec=.6), g("dark", "#2b3140", rough=.4), g("visor", "#121a2c", rough=.18, spec=.7), g("led", "#6fe3ff", emit=1.0)
        gl, al, scr = g("thruster", "#58c8ff", emit=1.0), g("alu", "#c9ced8", rough=.3), g("logo", "#8fd0ff", emit=.9)
        box = lambda p, d: np.sign(d) * np.abs(d) ** .72 * RB
        v, f = ellipsoid(1, 1, 1, 40, 60, box); self.add("head", mesh("head", v, f, w))
        self.vis = Decal("visor", vz, 48, 9); self.add("visor", self.vis.ob); self.draw(self.vis, 0, -.02, oval(.86, .52, 48, 3.4), .012)
        self.D = {}
        for s in "LR":
            d = Decal("eye" + s, led, 28); self.D["eye" + s] = d; self.add("eye" + s, d.ob); q = Stroke("arc" + s, led); self.D["arc" + s] = q; self.add("arc" + s, q.ob)
            k = Decal("chk" + s, g("cheek", "#ff8fb0", emit=.8), 20); self.D["chk" + s] = k; self.add("chk" + s, k.ob); self.draw(k, (-1 if s == "L" else 1) * .60, -.27, oval(.075, .036), .018)
            sg = -1 if s == "L" else 1; self.ell("pod" + s, .055, .13, .13, bl, (sg * .425, .02, -.02)); self.ell("hand" + s, .078, .078, .085, w); self.ell("palm" + s, .055, .055, .035, bl, (0, 0, .07))
            self.tube("arm" + s, 10, dk, 12)
        m = Stroke("mouth", led); self.D["mouth"] = m; self.add("mouth", m.ob); mo = Decal("mouthO", led, 24); self.D["mouthO"] = mo; self.add("mouthO", mo.ob)
        pth = [(0, 0, .33), (0, 0, .47)]; self.add("ant", mesh("ant", tube_verts(bend_path(pth, 6), [.014] * 6, 10), grid_faces(6, 10), dk)); self.ell("bulb", .045, .045, .045, led, (0, 0, .50))
        v, f = lathe(smooth_profile([(.09, .0), (.16, .03), (.21, .14), (.215, .24), (.17, .34), (.09, .38)]), 44, .86); self.add("body", mesh("body", v, f, w))
        v, f = lathe(smooth_profile([(.195, .10), (.2105, .12), (.2175, .16), (.205, .18)], 10), 44, .86); self.add("belt", mesh("belt", v, f, bl))
        self.ell("core", .050, .022, .050, led, (0, -.176, .255)); v, f = lathe([(.05, -.05), (.10, .02)], 26, 1); self.add("noz", mesh("noz", v, f, dk))
        v, f = ellipsoid(.062, .062, .12, 16, 20, c=(0, 0, -.11)); self.add("flame", mesh("flame", v, f, gl))
        a = np.linspace(0, 2 * np.pi, 48); ring = np.stack([.27 * np.cos(a), .27 * np.sin(a), 0 * a], 1); self.add("ring", mesh("ring", tube_verts(ring, [.012] * 48, 8, 1, (0, 0, 1)), grid_faces(48, 8), gl))
        v, f = rounded_box(.24, .16, .014, rows=18, cols=28); v2, f2 = rounded_box(.24, .012, .155, rows=18, cols=28)
        V, F = join([(v, f), (ap(T(0, -.16, 0) @ Rx(18) @ T(0, 0, .155), v2), f2)]); self.add("laptop", mesh("laptop", V, F, al)); v, f = ellipsoid(.026, .006, .026, 10, 14); self.add("logo", mesh("logo", ap(T(0, -.16, 0) @ Rx(18) @ T(0, -.014, .165), v), f, scr))
        v, f = lathe(smooth_profile([(.055, -.09), (.06, -.085), (.06, .085), (.055, .09)], 12), 26, 1); self.add("bat", mesh("bat", v, f, g("cell", "#5fe08a", rough=.35))); v, f = lathe([(.026, .09), (.026, .118)], 18, 1); self.add("batT", mesh("batT", v, f, al))
        P1 = rounded_box(.15, .03, .075, rows=14, cols=24); self.add("pad", mesh("pad", *P1, dk)); v, f = rounded_box(.095, .012, .06, rows=12, cols=20); self.add("padS", mesh("padS", v + np.array((0, .024, 0)), f, scr))

    @staticmethod
    def draw(d, cu, cv, poly, off):
        c = poly.mean(0); set_verts(d.ob, [botpt(cu + x, cv + y, off) for x, y in [c] + [c + (q - c) * (r + 1) / d.rings for r in range(d.rings) for q in poly]])

    @staticmethod
    def stroke(s, cu, cv, pts, w, off):
        p = bend_path([(x, y, 0) for x, y in pts], s.n, 2)[:, :2]; t = np.gradient(p, axis=0); t /= np.linalg.norm(t, axis=1, keepdims=True) + 1e-9; n = np.stack([-t[:, 1], t[:, 0]], 1)
        W = w * np.sqrt(np.clip(np.sin(np.linspace(.25, np.pi - .25, s.n)), 0, 1))[:, None]; set_verts(s.ob, [botpt(cu + x, cv + y, off) for x, y in np.concatenate([p + n * W, p - n * W])])

    def pose(self, p):
        O = self.obs; R = T(p["x"], 0, p["z"]) @ Rz(p["yaw"]); B = R @ T(0, 0, p["fz"]) @ Rx(p["lean"]) @ Ry(p["roll"])
        for n in ("body", "belt", "core", "noz", "ring"): place(O[n], B)
        place(O["flame"], B @ T(0, 0, -.03) @ S(1, 1, max(p["flame"], .05))); O["flame"].hide_render = p["flame"] < .06; place(O["ring"], B @ T(0, 0, .02 - .05 * p["ring"]) @ S(.55 + .5 * p["ring"])); O["ring"].hide_render = p["ring"] < .02
        H = B @ T(0, 0, .72 + p["hz"]) @ Rz(p["hyaw"]) @ Rx(p["hpitch"]) @ Ry(p["hroll"])
        for n in ("head", "visor", "eyeL", "eyeR", "arcL", "arcR", "chkL", "chkR", "mouth", "mouthO", "podL", "podR", "ant", "bulb"): place(O[n], H)
        e = p["eyes"]; gx, gy = p["gaze"][0] * .14, p["gaze"][1] * .10
        for s, sg in (("L", -1), ("R", 1)):
            d, q = self.D["eye" + s], self.D["arc" + s]; lid = (1 - p["blink"]); shut = e in ("happy", "sleep") or lid < .2; d.ob.hide_render = shut; q.ob.hide_render = not shut; cu = sg * .34 + gx; cv = .05 + gy
            if shut: self.stroke(q, cu, cv - .02, arc(.125, .10 if e == "happy" else -.05), .028, .020)
            else:
                h = {"wide": .20, "half": .08, "angry": .15}.get(e, .165) * lid; o = oval(.105, h, p=2.6)
                if e == "angry": o[:, 1] = np.minimum(o[:, 1], .04 + o[:, 0] * sg * .9)
                self.draw(d, cu, cv, o, .020)
            place(O["hand" + s], np.eye(4)); hf = B @ T(*p["h" + s.lower()]) @ Ry(p["hand" + s]); place(O["hand" + s], hf); place(O["palm" + s], hf)
            a, b = ap(B, (sg * .19, 0, .30)), ap(hf, (0, 0, .07)); set_verts(O["arm" + s], tube_verts(bend_path([a, (a + b) / 2 + B[:3, 0] * sg * .05, b], 10), [.028] * 10, 12))
        m, mo = self.D["mouth"], self.D["mouthO"]; op = p["mouth"] in ("open", "o"); m.ob.hide_render = op; mo.ob.hide_render = not op
        if op: self.draw(mo, gx * .7, -.235 + gy, oval(.07, .055) if p["mouth"] == "open" else oval(.035, .04), .020)
        else: self.stroke(m, gx * .7, -.22 + gy, arc(.075, {"smile": -.05, "neutral": -.002, "frown": .05}[p["mouth"]]), .017, .020)
        it = p["item"] or {}
        for n, parts in (("laptop", ("laptop", "logo")), ("bat", ("bat", "batT")), ("pad", ("pad", "padS"))):
            for x in parts:
                O[x].hide_render = n not in it
                if n in it: place(O[x], B @ it[n])


def B(b=BOT, **k): return {**b, **k}


BSIT = B(fz=.04, flame=0, hl=(-.31, -.10, .12), hr=(.31, -.10, .12), hpitch=2)
BSLEEP = B(fz=.03, flame=0, roll=0, hz=-.10, hpitch=20, hl=(-.24, -.16, .10), hr=(.24, -.16, .10), eyes="sleep", mouth="neutral")


def bot_clips():
    r = range; f = lambda t: .20 + .035 * sin(t)
    idle = lambda: [B(fz=f(i / 30), hl=(-.36, -.04, .42 + .02 * sin(i / 30 - .15)), hr=(.36, -.04, .42 + .02 * sin(i / 30 - .15)), hroll=2.5 * sin(i / 30), flame=1 + .15 * sin(5 * i / 30), blink=max(blink(i, 9), blink(i, 23))) for i in r(30)]
    look = lambda: [B(yaw=y * .30, hyaw=y * .55, hpitch=hp * .9, hroll=-y * .06, gaze=(y / 60, -hp / 20 * .8), eyes="open") for hp in LOOK_PITCH for y in LOOK_YAW]
    def fly(n, lean, amp, hand): return [B(yaw=62, lean=lean, hpitch=-lean * .8, fz=.21 + amp * sin(i / n), roll=2 * sin(i / n), hl=(-.33, hand, .34 + .03 * sin(i / n)), hr=(.33, hand, .34 - .03 * sin(i / n)), flame=1.2 + .25 * sin(3 * i / n), ring=(.3 + (i / n) % 1 * .7) * (1 if lean > 20 else 0), eyes="open", mouth="smile" if lean < 20 else "open") for i in r(n)]
    walk = lambda: fly(16, 12, .025, .10); run = lambda: fly(12, 26, .035, .20)
    turn = lambda: [lerp(B(), walk()[0], ease((i + 1) / 6)) for i in r(5)]
    sit = lambda: [B(BSIT, hroll=5 * sin(i / 20), hyaw=6 * sin(i / 20), hz=.008 * sin(2 * i / 20), blink=blink(i, 9)) for i in r(20)]
    perch = lambda: [B(BSIT, fz=.02, hroll=6 * sin(i / 20), hl=(-.32, -.14, .02 + .04 * sin(i / 20)), hr=(.32, -.14, .02 - .04 * sin(i / 20)), blink=blink(i, 9), mouth="open" if 12 < i < 17 else "smile") for i in r(20)]
    sleep = lambda: [B(BSLEEP, hz=-.10 + .012 * sin(i / 16), hroll=3 * sin(i / 16)) for i in r(16)]
    def dance():
        out = []
        for i in r(32):
            t = i / 32; s = sin(2 * t); b = abs(s); up = t >= .5; k = dict(hl=(-.44, -.06, .55 + .16 * s), hr=(.44, -.06, .55 - .16 * s)) if not up else dict(hl=(-.42 + .1 * s, -.12, .70), hr=(.42 + .1 * s, -.12, .70))
            out.append(B(x=.07 * s, yaw=20 * s if not up else 20 * sin(2 * t), fz=.20 + .07 * b, roll=12 * s, hroll=-8 * s, flame=.8 + .6 * b, ring=b, eyes="happy" if (i // 8) % 2 == 0 else "open", mouth="open", handL=-30 if up else 0, handR=30 if up else 0, **k))
        return out
    lap = {"laptop": T(0, -.36, .08)}
    work = lambda: [B(BSIT, item=lap, hpitch=10, gaze=(.5 * sin(i / 16), -.8), hl=(-.11, -.37, .17 + .03 * sin(4 * i / 16)), hr=(.11, -.37, .17 - .03 * sin(4 * i / 16)), mouth="neutral", hroll=2 * sin(i / 16), blink=blink(i, 6)) for i in r(16)]
    def eat():        # charges up on an energy cell
        out = []
        for i in r(20):
            t = i / 20; a = ease(1.6 * math.sin(math.pi * t)); z = .22 + .16 * a; out.append(B(BSIT, item={"bat": T(0, -.34 - .10 * a, z)}, hl=(-.12, -.33 - .10 * a, z - .03), hr=(.12, -.33 - .10 * a, z - .03), hpitch=6 * a, eyes="happy" if a > .7 else "open", mouth="open" if a > .7 and i % 4 < 2 else "smile"))
        return out
    pre = B(fz=.08, flame=.2, hz=-.03, hl=(-.36, .02, .28), hr=(.36, .02, .28)); up = B(fz=.26, flame=1.9, hl=(-.42, -.06, .66), hr=(.42, -.06, .66), eyes="happy", mouth="open", ring=.8)
    jump = lambda: keyed([(0, B()), (.2, pre), (.38, up), (.66, B(up, flame=.6, ring=.2)), (.82, B(pre, fz=.12)), (1, B())], 13)
    def wave():
        out = []
        for i in r(20):
            t = i / 20; a = ease(min(t / .18, (1 - t) / .18, 1)); w = sin(3.5 * t); out.append(B(fz=f(t), hr=(.36 + (.12 + .06 * w) * a, -.04 - .10 * a, .42 + .26 * a), handR=(150 + 20 * w) * a, hroll=7 * a, eyes="happy" if a > .5 else "open", mouth="open" if a > .5 else "smile"))
        return out
    interact = lambda: [B(fz=.20 + .06 * abs(sin(i / 14)), yaw=360 * ease(i / 13), eyes="happy", mouth="open", ring=abs(sin(i / 14)), flame=1.3, hl=(-.42, -.02, .52), hr=(.42, -.02, .52)) for i in r(14)]
    dragged = lambda: [B(fz=.24, roll=7 * sin(i / 14), hroll=-9 * sin(i / 14), hl=(-.36, -.05, .10 + .05 * cos(i / 14)), hr=(.36, -.05, .10 - .05 * cos(i / 14)), flame=.25 + .2 * abs(sin(2 * i / 14)), eyes="wide", mouth="o") for i in r(14)]
    fall = lambda: [B(yaw=30, fz=.24, lean=22, roll=10 * sin(i / 8), flame=.3 if i % 3 else .06, hl=(-.42, -.04, .66 + .06 * sin(i / 8)), hr=(.42, -.04, .66 - .06 * sin(i / 8)), eyes="wide", mouth="o") for i in r(8)]
    flat = B(yaw=55, fz=.21, lean=80, hpitch=-24, hz=-.03, flame=0, hl=(-.38, -.18, .50), hr=(.38, -.18, .50), eyes="happy", mouth="frown")
    land = lambda: keyed([(0, flat), (.10, B(flat, fz=.23)), (.36, B(flat, eyes="half")), (.62, B(yaw=30, fz=.10, lean=26, flame=.3, eyes="half", mouth="frown")), (.82, B(fz=.24, flame=1.5, eyes="angry", mouth="frown", hroll=8)), (1, B(eyes="angry", mouth="frown"))], 24)
    annoyed = lambda: [B(fz=.19 + .012 * sin(3 * i / 18), eyes="angry", mouth="frown", hyaw=10 * sin(2 * i / 18), hpitch=6, hl=(-.29, -.08, .18), hr=(.29, -.08, .18), flame=1.3 + .4 * sin(6 * i / 18)) for i in r(18)]
    def spin():       # Nyx's signature: looping hover with ring pulses
        return [B(x=.12 * sin(i / 32), fz=.24 + .06 * cos(2 * i / 32), roll=14 * cos(i / 32), hroll=-6 * cos(i / 32), yaw=18 * cos(i / 32), hl=(-.43, -.02, .50 + .08 * sin(2 * i / 32)), hr=(.43, -.02, .50 - .08 * sin(2 * i / 32)), flame=1.3, ring=(2 * i / 32) % 1, eyes="happy" if i % 16 > 9 else "open") for i in r(32)]
    game = lambda: [B(BSIT, item={"pad": T(.02 * sin(2 * i / 16), -.35, .26) @ Rx(-28) @ Ry(7 * sin(2 * i / 16))}, hl=(-.16, -.33, .25), hr=(.16, -.33, .25), gaze=(.4 * sin(2 * i / 16), -.7), hpitch=8, hroll=-5 * sin(2 * i / 16), mouth="open" if 9 < i < 14 else "smile") for i in r(16)]
    return {"idle": (idle, 12, True), "look": (look, 0, False), "turn": (turn, 20, False), "walk": (walk, 16, True), "run": (run, 18, True), "sit_down": (lambda: keyed([(0, B()), (1, BSIT)], 7), 16, False), "sit": (sit, 10, True), "perch": (perch, 12, True),
            "lie_down": (lambda: keyed([(0, BSIT), (1, BSLEEP)], 7), 12, False), "sleep": (sleep, 6, True), "dance": (dance, 16, True), "work": (work, 12, True), "eat": (eat, 10, True), "jump": (jump, 18, False), "wave": (wave, 15, False), "interact": (interact, 16, False),
            "dragged": (dragged, 14, True), "fall": (fall, 14, True), "land": (land, 13, False), "annoyed": (annoyed, 12, True), "float": (spin, 14, True), "game": (game, 12, True)}


def make(who): return (Dog(), dog_clips()) if who == "bolt" else (Bot(), bot_clips())
