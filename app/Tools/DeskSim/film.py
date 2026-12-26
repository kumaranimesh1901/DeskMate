#!/usr/bin/env python3
"""Draws the output of `DeskSim story` with the real sprites on a drawn desktop. This is a simulation, not a screen recording.

    swift run DeskSim story > run.jsonl
    python3 film.py run.jsonl film.mp4        needs Pillow and ffmpeg
"""
import json, math, subprocess, sys
from functools import lru_cache
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

RES = Path(__file__).resolve().parent.parent.parent / "Resources/Characters"
W, H, DOCK = 1280, 800, 64
fonts = ["/System/Library/Fonts/SFNSRounded.ttf", "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"]
font = lambda n: ImageFont.truetype(next(f for f in fonts if Path(f).exists()), n)
F, SMALL = font(13), font(12)

@lru_cache(None)
def clip(who, name):
    info = json.loads((RES / who / "clips.json").read_text())[name]
    return info, Image.open(RES / who / f"{name}.webp").convert("RGBA")

@lru_cache(4000)
def sprite(who, name, i, flip, flush):
    c, sheet = clip(who, name)
    x, y = i % c["columns"] * c["width"], i // c["columns"] * c["height"]
    im = sheet.crop((x, y, x + c["width"], y + c["height"]))
    ax, ay = c["anchorX"], c["height"] - c["anchorY"]
    if flip: im, ax = im.transpose(Image.FLIP_LEFT_RIGHT), c["width"] - ax
    if flush:                                                   # SpriteKit multiplies the blend colour with the texture
        k = flush / 20 * .45
        rgb = Image.merge("RGB", [b.point(lambda v, m=m: int(v * (1 - k + k * m))) for b, m in zip(im.split()[:3], (1, .48, .16))])
        im = Image.merge("RGBA", (*rgb.split(), im.getchannel("A")))
    return im.resize((round(im.width / 2), round(im.height / 2)), Image.LANCZOS), ax / 2, ay / 2

def wallpaper():
    im = Image.new("RGB", (W, H)); d = ImageDraw.Draw(im)
    for y in range(H):
        t = y / H; d.line([(0, y), (W, y)], fill=(int(74 + 90 * t), int(98 + 60 * t), int(150 + 30 * t)))
    for k, c in ((0, (96, 120, 170)), (1, (118, 136, 176)), (2, (146, 150, 180))):
        d.polygon([(0, H)] + [(x, 480 + k * 90 + 46 * math.sin(x / (210 - 30 * k) + k * 2)) for x in range(0, W + 8, 8)] + [(W, H)], fill=c)
    d.rectangle((0, 0, W, 24), fill=(232, 236, 244)); d.text((16, 5), "DeskMate   File   Edit   View", font=SMALL, fill=(40, 44, 56))
    d.text((W - 16, 5), "Simulation", font=SMALL, fill=(40, 44, 56), anchor="ra")
    d.rounded_rectangle((W / 2 - 250, H - 58, W / 2 + 250, H - 6), 16, fill=(214, 220, 232))
    for i, c in enumerate(["5b8def", "f2a65a", "6cc08b", "e2738f", "9a86e8", "58b7c9", "e8c65a", "8a94a6"]):
        x = W / 2 - 232 + i * 59; d.rounded_rectangle((x, H - 51, x + 40, H - 11), 10, fill="#" + c)
    return im

def window(im, r):
    x, y, w, h = r; top = H - y - h; d = ImageDraw.Draw(im)
    d.rounded_rectangle((x - 1, top - 1, x + w + 1, top + h + 4), 12, fill=(70, 80, 110))
    d.rounded_rectangle((x, top, x + w, top + h), 11, fill=(250, 250, 252)); d.rounded_rectangle((x, top, x + w, top + 34), 11, fill=(234, 236, 241)); d.rectangle((x, top + 24, x + w, top + 34), fill=(234, 236, 241))
    for i, c in enumerate(("#ff5f57", "#febc2e", "#28c840")): d.ellipse((x + 15 + i * 20, top + 12, x + 27 + i * 20, top + 24), fill=c)
    for i in range(8): d.rounded_rectangle((x + 24, top + 58 + i * 26, x + 24 + (w - 60) * (.95, .8, .9, .5, .88, .93, .7, .4)[i], top + 68 + i * 26), 5, fill=(222, 226, 234))

base, frames = wallpaper(), [json.loads(l) for l in open(sys.argv[1])]
ff = subprocess.Popen(["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", "30", "-i", "-", "-c:v", "libx264", "-preset", "veryfast", "-crf", "20", "-pix_fmt", "yuv420p", "-movflags", "+faststart", sys.argv[2]], stdin=subprocess.PIPE)
letters, last, since = [], None, 0
for n, f in enumerate(frames):
    im = base.copy()
    if f["window"]: window(im, f["window"])
    x, y = f["x"], H - f["y"]
    d = ImageDraw.Draw(im, "RGBA")
    if f["grounded"] and f["state"] != "perch": d.ellipse((x - 30, y - 5, x + 30, y + 4), fill=(0, 0, 0, 56))
    s, ax, ay = sprite(f["who"], f["clip"], f["frame"], f["mirrored"], round(f["flush"] * 20))
    im.paste(s, (round(x - ax), round(y - f["hop"] - ay)), s)
    if f["asleep"] and n % 48 == 0: letters.append((n, x + (-26 if f["mirrored"] else 26), y - f["height"] * .62, -1 if f["mirrored"] else 1))
    letters = [l for l in letters if n - l[0] < 78]
    for t0, lx, ly, side in letters:
        k = (n - t0) / 78; d.text((lx + side * 16 * k, ly - 34 * k), "z", font=font(int(10 + 7 * k)), fill=(255, 255, 255, int(255 * min(k * 5, 1, (1 - k) * 3))), anchor="mm")
    if f["bubble"]:
        since = n if f["bubble"] != last else since
        seat = .8 if f["state"] in ("sit", "work", "eat", "game", "read", "perch") else .62 if f["state"] == "sleep" else 1
        w, by = d.textlength(f["bubble"], font=F) + 24, y - f["hop"] - f["height"] * seat - 12
        l = min(max(x - w / 2, 4), W - w - 4); k = min((n - since + 1) / 4, 1); a = int(255 * k)
        d.rounded_rectangle((l, by - 30, l + w, by), 15, fill=(255, 246, 230, a), outline=(115, 76, 56, a // 4)); d.polygon([(x - 6, by - 1), (x + 6, by - 1), (x - 1, by + 8)], fill=(255, 246, 230, a))
        d.text((l + w / 2, by - 15), f["bubble"], font=F, fill=(107, 69, 51, a), anchor="mm")
    last = f["bubble"]
    cx, cy = f["cursor"][0], H - f["cursor"][1]
    d.polygon([(cx, cy), (cx, cy + 17), (cx + 4, cy + 13), (cx + 7, cy + 20), (cx + 10, cy + 19), (cx + 7, cy + 12), (cx + 12, cy + 12)], fill=(20, 20, 24, 255), outline=(255, 255, 255, 255))
    ff.stdin.write(im.tobytes())
ff.stdin.close(); sys.exit(ff.wait())
