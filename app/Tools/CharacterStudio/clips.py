"""Animation clips for the human rig. Every clip returns a pose per frame."""
import math
import numpy as np
from geo import T, Rx, Ry, Rz, S
from human import REST

TAU = 2 * math.pi
sin, cos = lambda x: math.sin(TAU * x), lambda x: math.cos(TAU * x)


def ease(t): t = min(max(t, 0), 1); return t * t * (3 - 2 * t)


def P(base=REST, **k): return {**base, **k}


def mix(a, b, t):
    """Blends two poses. Discrete values switch half way."""
    out = {}
    for k in a:
        x, y = a[k], b[k]
        if isinstance(x, (int, float)) and isinstance(y, (int, float)): out[k] = x + (y - x) * t
        elif k in ("handL", "handR", "footL", "footR"):
            out[k] = (x[0], tuple(np.array(x[1]) * (1 - t) + np.array(y[1]) * t)) if x[0] == y[0] else (x if t < .5 else y)
        elif isinstance(x, tuple) and all(isinstance(q, (int, float)) for q in x): out[k] = tuple(np.array(x) * (1 - t) + np.array(y) * t)
        else: out[k] = x if t < .5 else y
    return out


def keys(ks, n, loop=False):
    """ks: [(time 0..1, pose)] -> n frames, eased between keys."""
    out = []
    for i in range(n):
        t = i / n if loop else i / (n - 1)
        for (t0, a), (t1, b) in zip(ks, ks[1:]):
            if t0 <= t <= t1 + 1e-9: out.append(mix(a, b, ease((t - t0) / (t1 - t0 + 1e-9)))); break
    return out


def blink(i, at):
    d = i - at; return {0: .5, 1: 1, 2: .4}.get(d, 0)


CHEST = "chest"
# ---- key poses ----
SIT = P(pz=.17, py=.05, plean=-6, lean=4, hpitch=2, footL=("root", (-.15, -.46, .08)), footR=("root", (.15, -.46, .08)), footPitchL=-38, footPitchR=-38,
        kneeL=(-.5, -.3, 1), kneeR=(.5, -.3, 1), handL=("root", (-.27, -.13, .10)), handR=("root", (.27, -.13, .10)), elbowL=(-1, .6, 0), elbowR=(1, .6, 0), footYawL=16, footYawR=16)
PERCH = P(SIT, footL=("root", (-.12, -.27, -.17)), footR=("root", (.12, -.27, -.17)), footPitchL=5, footPitchR=5, kneeL=(-.1, -1, .8), kneeR=(.1, -1, .8), pz=.13)
LIE = P(yaw=0, pz=.19, x=-.32, proll=80, py=0, side=-14, hroll=-6, hpitch=6, ground=.8, eyes="sleep", mouth="neutral",
        handL=("head", (-.02, -.42, -.36)), handR=("head", (.12, -.44, -.40)), elbowL=(0, -1, -.4), elbowR=(0, -1, .3),
        footL=("pelvis", (-.10, -.12, -.45)), footR=("pelvis", (.06, -.20, -.40)), kneeL=(0, -1, 0), kneeR=(0, -1, 0), kneeFrame="pelvis", footPitchL=30, footPitchR=30)
PRONE = P(yaw=68, pz=.17, plean=84, lean=-8, hpitch=-34, py=.42, ground=.8, footL=("pelvis", (-.12, .10, -.50)), footR=("pelvis", (.12, .16, -.48)), kneeFrame="pelvis", footPitchL=70, footPitchR=60,
          handL=("root", (-.30, -.42, .06)), handR=("root", (.30, -.45, .06)), eyes="happy", mouth="wail", sway=(0, .15))
KNEEL = P(yaw=60, pz=.30, plean=28, lean=16, hpitch=6, py=.12, footL=("root", (-.12, .42, .09)), footR=("root", (.12, .40, .09)), footPitchL=50, footPitchR=50, kneeL=(0, -1, -.6), kneeR=(0, -1, -.6),
          handL=("root", (-.20, -.34, .07)), handR=("root", (.20, -.36, .07)), eyes="half", mouth="frown")


def gait(n, stride, lift, bob, lean, arm, yaw=66, run=False):
    out = []
    for i in range(n):
        t = i / n; k = {}
        for s, o in (("L", 0), ("R", .5)):
            q = (t + o) % 1; st = .5 if not run else .36
            if q < st: u = q / st; y = -stride + 2 * stride * u; z = 0; pitch = -14 * (1 - u) ** 3 + 26 * max(u - .72, 0) / .28
            else:
                u = (q - st) / (1 - st); y = stride - 2 * stride * ease(u); z = lift * math.sin(math.pi * u) * (1 + (.5 if run else 0) * (1 - u)); pitch = 26 * (1 - u) ** 1.2 * (1.8 if run else 1) - 14 * u ** 2
            sg = -1 if s == "L" else 1
            k["foot" + s] = ("root", (sg * .085, y + (.03 if run else 0), .075 + z + .06 * max(pitch, 0) / 60)); k["footPitch" + s] = pitch; k["footYaw" + s] = 4
            a = cos(t + o)     # same side arm swings back as the foot goes forward
            el = .10 if run else 0
            k["hand" + s] = (CHEST, (sg * (.27 - el * .5), -.03 + arm * a, .03 + el * 1.3 + (.07 if run else .05) * abs(a) + (.10 * max(-a, 0) if run else 0)))
            k["elbow" + s] = (sg * .35, 1, -.2)
        b = -cos(2 * t + (.12 if run else 0.0))
        out.append(P(yaw=yaw, pz=.575 + bob * b, plean=lean * .5, lean=lean * .5, ptwist=7 * cos(t), twist=-15 * cos(t), hyaw=8 * cos(t) - 27, hpitch=-lean * .7 + 1.5 * sin(2 * t), hroll=1.5 * sin(t),
                     sway=(.03 * sin(t), (.10 if not run else .28) + .05 * cos(2 * t)), mouth="open" if run else "smile", blink=0, **k))
    return out


def clip_idle():
    n = 30; out = []
    for i in range(n):
        t = i / n; b = sin(t); w = sin(t - .1)
        out.append(P(breath=1 + .014 * b, pz=.595 + .004 * b, side=1.0 * w, proll=.8 * w, hroll=-1.8 * w, hpitch=1.2 * sin(t - .2), hyaw=2 * sin(t), sway=(.02 * sin(t - .2), 0), blink=max(blink(i, 11), blink(i, 25)),
                     handL=(CHEST, (-.285, -.03 - .008 * b, .02 + .008 * b)), handR=(CHEST, (.285, -.03 - .008 * b, .02 + .008 * b))))
    return out


LOOK_YAW, LOOK_PITCH = (-60, -45, -30, -15, 0, 15, 30, 45, 60), (18, 0, -22)


def clip_look():
    """9 head turns by 3 heights. The app picks the frame that faces the cursor."""
    out = []
    for hp in LOOK_PITCH:
        for y in LOOK_YAW:
            out.append(P(yaw=y * .22, twist=y * .16, hyaw=y * .62, hpitch=hp * .8, hroll=-y * .05, gaze=(y / 60 * .9, -hp / 20 * .8), brow=.3 if hp < 0 else 0))
    return out


def clip_turn(): return [mix(P(), P(clip_walk()[0], hyaw=0, twist=0, ptwist=0), ease((i + 1) / 6)) | dict(hyaw=12 * math.sin(math.pi * (i + 1) / 6) - 27 * ease((i + 1) / 6), blink=.9 if i in (1, 2) else 0, sway=(-.10 * math.sin(math.pi * (i + 1) / 6), 0)) for i in range(5)]
def clip_walk(): return gait(16, .175, .085, .014, 5, .155)
def clip_run(): return gait(12, .25, .15, .035, 17, .20, run=True)


CROUCH = P(pz=.36, py=.06, plean=22, lean=10, hpitch=-16, handL=(CHEST, (-.33, -.05, .02)), handR=(CHEST, (.33, -.05, .02)), kneeL=(-.25, -1, .1), kneeR=(.25, -1, .1))


def clip_sit_down(): return keys([(0, P()), (.45, CROUCH), (.8, P(SIT, pz=.15, hpitch=9, eyes="happy")), (1, SIT)], 9)


def seated(base, n, dangle):
    out = []
    for i in range(n):
        t = i / n; b = sin(t); k = dict(breath=1 + .013 * b, hroll=4 * sin(t), hpitch=base["hpitch"] + 1.5 * sin(t - .2), side=1.4 * sin(t), sway=(.03 * sin(t - .15), 0), blink=blink(i, 9))
        if dangle:
            for s, sg, o in (("L", -1, 0), ("R", 1, .5)):
                a = sin(t + o); k["foot" + s] = ("root", (sg * .12, -.27 - .075 * a, -.17 + .02 * abs(a))); k["footPitch" + s] = -14 * a
        else:
            k["footYawL"] = 16 + 9 * sin(t); k["footYawR"] = 16 + 9 * sin(t)
        out.append(P(base, **k))
    return out


def clip_sit(): return seated(SIT, 20, False)
def clip_perch(): return seated(PERCH, 20, True)


def clip_lie_down():
    side = P(SIT, x=-.10, pz=.18, proll=28, side=10, hroll=8, eyes="half", handL=("head", (-.05, -.45, -.36)), handR=("head", (.12, -.45, -.38)))
    a = P(side, footL=("root", (-.25, -.38, .10)), footR=("root", (.0, -.40, .16)))
    return keys([(0, SIT), (.45, a), (1, LIE)], 9)


def clip_sleep():
    n = 16; return [P(LIE, breath=1 + .03 * sin(i / n), hroll=-6 + 1.6 * sin(i / n - .1), mouth="neutral" if i < 8 else "o") for i in range(n)]


def clip_dance():
    n = 32; out = []
    for i in range(n):
        t = i / n; beat = 4 * t; b = abs(sin(beat / 2)); s = sin(2 * t); hop = .05 * b
        up = t >= .5
        if not up:   # side to side with rolling fists
            r = 4 * t; k = dict(handL=(CHEST, (-.17 + .10 * s, -.27 + .05 * cos(r), .24 + .07 * sin(r))), handR=(CHEST, (.17 + .10 * s, -.27 - .05 * cos(r), .24 - .07 * sin(r))), elbowL=(-1, .2, -.4), elbowR=(1, .2, -.4))
        else:        # arms in the air
            k = dict(handL=(CHEST, (-.50 + .06 * s, -.20, .55 + .10 * sin(beat / 2))), handR=(CHEST, (.50 + .06 * s, -.20, .55 - .10 * sin(beat / 2))), elbowL=(-1, .3, -.2), elbowR=(1, .3, -.2))
        lf, rf = max(sin(2 * t), 0), max(-sin(2 * t), 0)
        out.append(P(x=.05 * s, pz=.535 + hop * .9, proll=9 * s, side=-13 * s, hroll=9 * s, yaw=12 * s, ptwist=10 * sin(2 * t), hpitch=-4 + 6 * b, eyes="happy" if (i // 8) % 2 == 0 else "open", mouth="open", sway=(-.13 * cos(2 * t), 0),
                     footL=("root", (-.14, -.02, .075 + .08 * lf)), footR=("root", (.14, -.02, .075 + .08 * rf)), footPitchL=16 * lf, footPitchR=16 * rf, **k))
    # soften the switch between the two halves
    for j, w in ((15, .33), (16, .67)): out[j] = P(out[j], handL=mix(out[14], out[17], w)["handL"], handR=mix(out[14], out[17], w)["handR"])
    for j, a, b_, w in ((31, 30, 1, .33), (0, 30, 1, .67)): out[j] = P(out[j], handL=mix(out[a], out[b_], w)["handL"], handR=mix(out[a], out[b_], w)["handR"])
    return out


def clip_work():
    n = 16; out = []; lap = {"laptop": ("root", T(0, -.36, .20))}
    base = P(SIT, footL=("root", (-.24, -.34, .08)), footR=("root", (.24, -.34, .08)), kneeL=(-1, -.3, .6), kneeR=(1, -.3, .6), lean=8, hpitch=10, gaze=(0, -1), footYawL=30, footYawR=30, footPitchL=-20, footPitchR=-20, mouth="neutral")
    for i in range(n):
        t = i / n; out.append(P(base, props=lap, handL=("root", (-.10, -.36, .255 + .022 * sin(4 * t))), handR=("root", (.10, -.36, .255 + .022 * sin(4 * t + .5))), hroll=2 * sin(t), hyaw=5 * sin(t), breath=1 + .01 * sin(t), blink=blink(i, 6)))
    return out


def clip_eat():
    n = 20; out = []
    for i in range(n):
        t = i / n; near = ease(min(1, max(0, 1.6 * math.sin(math.pi * t)))) ; chew = sin(5 * t) if t > .5 or t < .12 else 0
        hy = -.31 - .06 * near; hz = .25 + .185 * near
        k = dict(handL=(CHEST, (-.13, hy + .05, hz)), handR=(CHEST, (.13, hy + .05, hz)), elbowL=(-1, .4, -.6), elbowR=(1, .4, -.6))
        out.append(P(SIT, props={"onigiri": (CHEST, T(0, hy - .03, hz + .03))}, hpitch=2 + 8 * near + 1.5 * chew, eyes="happy" if t > .42 else "open", mouth="open" if .28 < t < .45 else ("o" if chew > 0 else "smile"), gaze=(0, -.8), breath=1, **k))
    return out


def clip_jump():
    up = P(pz=.62, hpitch=-8, handL=(CHEST, (-.50, -.16, .56)), handR=(CHEST, (.50, -.16, .56)), elbowL=(-1, .3, 0), elbowR=(1, .3, 0), footL=("root", (-.14, .04, .15)), footR=("root", (.14, .10, .19)), footPitchL=28, footPitchR=40, eyes="happy", mouth="big", sway=(0, .06))
    pre = P(CROUCH, pz=.40, eyes="open", mouth="cat")
    return keys([(0, P()), (.2, pre), (.38, up), (.66, P(up, footPitchL=14, footPitchR=18, handL=(CHEST, (-.44, -.03, .46)), handR=(CHEST, (.44, -.03, .46)))), (.82, P(pre, pz=.44, mouth="open")), (1, P())], 13)


def clip_wave():
    n = 20; out = []
    for i in range(n):
        t = i / n; a = ease(min(t / .18, (1 - t) / .18, 1)); w = sin(3.5 * t)
        hr = np.array((.285, -.03, .02)) * (1 - a) + np.array((.50 + .055 * w, -.22, .54 - .02 * abs(w))) * a
        out.append(P(handR=(CHEST, tuple(hr)), elbowR=(1, .3 - .1 * a, -.5 * a), hroll=6 * a + 1.5 * w * a, side=3 * a, mouth="open" if a > .5 else "smile", eyes="happy" if a > .6 and (i // 6) % 2 else "open", pz=.595 + .006 * w * a, sway=(.03 * w * a, 0)))
    return out


def clip_interact():
    """Poked: a small hop, hands to the cheeks, giggle."""
    n = 14; out = []
    for i in range(n):
        t = i / (n - 1); a = ease(min(t / .2, (1 - t) / .25, 1)); g = sin(5 * t) * a
        hl, hr = ((np.array((s * .285, -.03, .02)) * (1 - a) + np.array((s * .22, -.36, .53)) * a) for s in (-1, 1))
        out.append(P(handL=(CHEST, tuple(hl)), handR=(CHEST, tuple(hr)), elbowL=(-1, .2, -1), elbowR=(1, .2, -1), eyes="happy" if a > .3 else "wide", mouth="open" if a > .3 else "o", pz=.585 + .015 * g, hroll=5 * g, side=3 * g, hpitch=4 * a, sway=(.05 * g, 0)))
    return out


def clip_dragged():
    """Held up by the collar: limbs dangle and paddle."""
    n = 14; out = []
    for i in range(n):
        t = i / n; a = sin(t); b = cos(t)
        out.append(P(pz=.66, proll=5 * a, side=3 * a, hroll=-6 * a, hpitch=8, eyes="wide", mouth="o" if i < 7 else "wail", sway=(-.06 * b, 0), brow=.8,
                     handL=(CHEST, (-.40, -.10 + .05 * b, .33 + .07 * a)), handR=(CHEST, (.40, -.10 - .05 * b, .33 - .07 * a)), elbowL=(-1, .3, -.4), elbowR=(1, .3, -.4),
                     footL=("root", (-.13 + .04 * a, -.09 * b, .13 + .03 * a)), footR=("root", (.13 + .04 * a, .09 * b, .13 - .03 * a)), footPitchL=24 + 14 * b, footPitchR=24 - 14 * b))
    return out


def clip_fall():
    n = 8; out = []
    for i in range(n):
        t = i / n; a = sin(t); b = cos(t)
        out.append(P(yaw=40, pz=.66, plean=30, lean=12, hpitch=-18, eyes="wide", mouth="wail", brow=1, sway=(0, .0), handL=(CHEST, (-.40, -.10 + .10 * b, .50 + .10 * a)), handR=(CHEST, (.40, -.10 - .10 * b, .50 - .10 * a)), elbowL=(-1, .3, 0), elbowR=(1, .3, 0),
                     footL=("root", (-.14, .18 + .10 * a, .20)), footR=("root", (.14, .18 - .10 * a, .20)), footPitchL=40, footPitchR=40))
    return out


def clip_land():
    """Face first landing, a pause, push up, kneel, stand and dust off."""
    squash = P(PRONE, pz=.14, hpitch=-16)
    up = P(yaw=35, pz=.45, plean=20, lean=14, hpitch=4, handL=(CHEST, (-.16, -.24, .0)), handR=(CHEST, (.16, -.24, .0)), eyes="half", mouth="frown")
    dust = P(yaw=12, lean=12, hpitch=8, handL=(CHEST, (-.15, -.27, .02)), handR=(CHEST, (.15, -.27, .10)), eyes="angry", mouth="frown")
    return keys([(0, squash), (.08, PRONE), (.32, P(PRONE, hpitch=-40, eyes="half")), (.52, KNEEL), (.70, up), (.80, dust), (.90, P(dust, handL=(CHEST, (-.15, -.27, .10)), handR=(CHEST, (.15, -.27, .02)))), (1, P(eyes="angry", mouth="frown"))], 24)


def clip_annoyed():
    """Hands on hips, foot tapping, head shake."""
    n = 18; out = []
    for i in range(n):
        t = i / n; tap = abs(sin(1.5 * t)); out.append(P(eyes="angry" , blink=blink(i, 12), mouth="frown" if i % 9 < 6 else "wail", handL=(CHEST, (-.255, -.10, .02)), handR=(CHEST, (.255, -.10, .02)), elbowL=(-1, .25, .1), elbowR=(1, .25, .1),
                                                        hyaw=9 * sin(2 * t), hpitch=6, lean=5, hroll=2 * sin(t), footPitchR=-16 * tap, footR=("root", (.13, -.05, .075 + .015 * tap)), brow=-.4, sway=(.04 * sin(2 * t), 0)))
    return out


def clip_game():
    n = 16; out = []
    for i in range(n):
        t = i / n; j = sin(2 * t); out.append(P(SIT, props={"gamepad": ("root", T(.02 * j, -.33, .33) @ Rx(-28) @ Ry(7 * j))}, handL=("root", (-.13 + .02 * j, -.32, .32 - .012 * j)), handR=("root", (.13 + .02 * j, -.32, .32 + .012 * j)),
                                                 lean=8, hpitch=8, gaze=(.2 * j, -1), hroll=-4 * j, side=3 * j, mouth="open" if 9 < i < 14 else "cat", blink=blink(i, 5)))
    return out


def clip_read():
    n = 20; out = []
    for i in range(n):
        t = i / n; out.append(P(SIT, props={"book": ("root", T(0, -.34, .36) @ Rx(-24))}, handL=("root", (-.15, -.33, .30)), handR=("root", (.15, -.33, .30)), lean=4, hpitch=8 + 1.5 * sin(t), gaze=(.5 * cos(t), -.9), hyaw=4 * cos(t), hroll=2 * sin(t), breath=1 + .012 * sin(t), mouth="neutral", blink=blink(i, 14)))
    return out


def clip_sing():
    n = 24; out = []
    for i in range(n):
        t = i / n; s = sin(2 * t); out.append(P(props={"mic": (CHEST, T(.05, -.37, .34) @ Rx(-32) @ Ry(-12))}, handR=(CHEST, (.08, -.31, .30)), elbowR=(1, .2, -.7), handL=(CHEST, (-.40, -.16, .34 + .12 * sin(t))), elbowL=(-1, .3, -.3),
                                                 side=6 * s, proll=4 * s, hroll=7 * s, pz=.585 + .012 * cos(4 * t), x=.03 * s, hpitch=-7, eyes="happy" if i > 9 else "open", mouth=("big", "o", "open")[(i // 3) % 3], sway=(-.08 * cos(2 * t), 0)))
    return out


# name -> (builder, frames per second, loops)
CLIPS = {
    "idle": (clip_idle, 12, True), "look": (clip_look, 0, False), "turn": (clip_turn, 20, False), "walk": (clip_walk, 20, True), "run": (clip_run, 22, True),
    "sit_down": (clip_sit_down, 16, False), "sit": (clip_sit, 10, True), "perch": (clip_perch, 12, True), "lie_down": (clip_lie_down, 14, False), "sleep": (clip_sleep, 6, True),
    "dance": (clip_dance, 16, True), "work": (clip_work, 12, True), "eat": (clip_eat, 10, True), "jump": (clip_jump, 18, False), "wave": (clip_wave, 15, False),
    "interact": (clip_interact, 14, False), "dragged": (clip_dragged, 14, True), "fall": (clip_fall, 14, True), "land": (clip_land, 13, False), "annoyed": (clip_annoyed, 12, True),
    "game": (clip_game, 12, True), "read": (clip_read, 8, True), "sing": (clip_sing, 14, True),
}
