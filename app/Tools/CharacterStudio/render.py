"""Renders characters to per-clip sprite sheets.

  python3 render.py kai walk idle      one character, optional clip list
  python3 render.py wardrobe:base      one wardrobe layer (see wardrobe.py)

Needs Python 3.13 with `pip install bpy pillow numpy`. Output: Build/<name>/<clip>.webp + clip json."""
import json, os, sys, tempfile
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import studio, cast, clips, wardrobe as W

OUT = os.environ.get("OUT", os.path.join(os.path.dirname(os.path.abspath(__file__)), "Build"))
COLS = 8


def pack(frames, path, lossless=False, box=None, quality=88):
    """Crops all frames to one shared box and tiles them. Returns the clip geometry."""
    n = len(frames); s = studio.SIZE
    if box is None:
        a = np.max([np.asarray(f)[:, :, 3] for f in frames], 0); ys, xs = np.where(a > 4)
        box = (max(xs.min() - 2, 0), max(ys.min() - 2, 0), min(xs.max() + 3, s), min(ys.max() + 3, s)) if len(xs) else (0, 0, 8, 8)
    x0, y0, x1, y1 = map(int, box); w, h = x1 - x0, y1 - y0; cols = min(COLS, n); rows = -(-n // cols)
    sheet = Image.new("RGBA", (w * cols, h * rows))
    for i, f in enumerate(frames): sheet.paste(f.crop(box), ((i % cols) * w, (i // cols) * h))
    os.makedirs(os.path.dirname(path), exist_ok=True)
    sheet.save(path, "WEBP", lossless=lossless, quality=quality, method=4)
    ground = s - round(s * studio.GROUND)
    return dict(width=w, height=h, columns=cols, frames=n, anchorX=s / 2 - x0, anchorY=y1 - ground)


def shoot(mask=False):
    p = os.path.join(tempfile.gettempdir(), f"dm{os.getpid()}.png"); studio.shot(p, mask)
    im = Image.open(p).convert("RGBA"); im.load(); return im


def character(name, only):
    studio.setup(20)
    if name in cast.HUMANS:
        import human; fig, C = human.Human(cast.HUMANS[name]), clips.CLIPS
        extra = {"kai": {"game"}, "ren": {"read"}, "luna": {"sing"}, "mika": {"sing"}}[name]
        C = {k: v for k, v in C.items() if k not in W.SKIP or k in extra}
    else:
        import critters; fig, C = critters.make(name)
    for clip, (build, fps, loop) in C.items():
        meta = f"{OUT}/{name}/{clip}.json"
        if (only and clip not in only) or os.path.exists(meta): continue
        fr = []
        for p in build(): fig.pose(p); fr.append(shoot())
        g = pack(fr, f"{OUT}/{name}/{clip}.webp"); json.dump(dict(name=clip, fps=fps, loop=loop, **g), open(meta, "w")); print(name, clip, flush=True)


def layer(spec, only):
    kind, _, style = spec.partition("-"); studio.setup(12); import human
    st = dict(hair=style if kind == "hair" else "bald", fem=.5, outfit=W.OUTFITS[style if kind == "outfit" else "hoodie"], colors=W.NEUTRAL, extras=[kind] if kind in ("glasses", "beard") else [])
    fig = human.Human(st); C = {k: v for k, v in clips.CLIPS.items() if k not in W.SKIP}
    want = {"base": {"base"}, "outfit": {"outfit"}, "hair": {"hair"}}.get(kind, {kind})
    hold = {"base": set(), "outfit": {"base"}, "hair": {"base", "outfit"}, "glasses": {"base", "outfit"}, "beard": {"base", "outfit"}}[kind]
    if kind == "outfit" and st["outfit"]["bottom"] == "skirt": fig.layer["legL"] = fig.layer["legR"] = "never"
    def dress(want, hold):
        for n, ob in fig.obs.items():
            l = fig.layer[n]
            ob.hide_render = shown[n] or (l not in want and l not in hold)
            ob.is_holdout = l in hold
    for clip, (build, fps, loop) in C.items():
        done = f"{OUT}/wardrobe/{spec}/{clip}.json"
        if (only and clip not in only) or os.path.exists(done): continue
        neutral, mask, back = [], [], []
        for p in build():
            for ob in fig.obs.values(): ob.hide_render = False
            fig.pose(p)
            if kind in ("base",):
                for s in "LR": fig.obs["shin" + s].hide_render = fig.obs["sock" + s].hide_render = False
            shown = {n: ob.hide_render for n, ob in fig.obs.items()}
            dress(want, hold); neutral.append(shoot())
            if kind in W.REGIONS:
                fig.m.mode("mask", W.REGIONS[kind]); mask.append(shoot(True)); fig.m.mode("neutral")
            if kind == "hair" and style in W.LONG: dress(want, set()); back.append(shoot())
        allf = neutral + back; a = np.max([np.asarray(f)[:, :, 3] for f in allf], 0); ys, xs = np.where(a > 4)
        box = (max(int(xs.min()) - 2, 0), max(int(ys.min()) - 2, 0), min(int(xs.max()) + 3, studio.SIZE), min(int(ys.max()) + 3, studio.SIZE)) if len(xs) else (0, 0, 8, 8)
        g = pack(neutral, f"{OUT}/wardrobe/{spec}/{clip}.webp", box=box)
        if mask: pack(mask, f"{OUT}/wardrobe/{spec}/{clip}.mask.webp", True, box)
        if back: pack(back, f"{OUT}/wardrobe/{spec}/{clip}.back.webp", box=box)
        json.dump(dict(name=clip, fps=fps, loop=loop, **g), open(done, "w")); print(spec, clip, flush=True)


if __name__ == "__main__":
    for job in sys.argv[1].split(","):
        (layer(job.split(":")[1], sys.argv[2:]) if job.startswith("wardrobe:") else character(job, sys.argv[2:]))
