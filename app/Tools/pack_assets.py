#!/usr/bin/env python3
"""Copies rendered sprite sheets from CharacterStudio/Build into Resources, with one clips.json per character or layer.

    python3 Tools/pack_assets.py
"""
import json, shutil, sys
from pathlib import Path

root = Path(__file__).resolve().parent.parent
build, res = root / "Tools/CharacterStudio/Build", root / "Resources"

def pack(src: Path, dst: Path):
    clips = {}
    for j in sorted(src.glob("*.json")):
        info = json.loads(j.read_text())
        clips[info["name"]] = info
    if not clips:
        return
    shutil.rmtree(dst, ignore_errors=True)
    dst.mkdir(parents=True)
    for w in src.glob("*.webp"):
        if w.name.split(".")[0] in clips:
            shutil.copy(w, dst / w.name)
    (dst / "clips.json").write_text(json.dumps(clips, indent=1, sort_keys=True))
    print(f"{dst.relative_to(root)}: {len(clips)} clips")

if not build.is_dir():
    sys.exit("Nothing rendered yet. See Tools/CharacterStudio/render.py.")
for d in sorted(p for p in build.iterdir() if p.is_dir()):
    if d.name == "wardrobe":
        for layer in sorted(p for p in d.iterdir() if p.is_dir()):
            pack(layer, res / "Wardrobe" / layer.name)
    else:
        pack(d, res / "Characters" / d.name)
