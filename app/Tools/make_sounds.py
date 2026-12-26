#!/usr/bin/env python3
"""Synthesises the five short sound effects. Needs numpy.  python3 Tools/make_sounds.py"""
import wave
from pathlib import Path
import numpy as np

R = 44100
out = Path(__file__).resolve().parent.parent / "Resources/Sounds"
out.mkdir(parents=True, exist_ok=True)

def tone(f0, f1, sec, decay, amp=1.0):
    t = np.arange(int(R * sec)) / R
    f = f1 + (f0 - f1) * np.exp(-t * 18)
    return amp * np.sin(2 * np.pi * np.cumsum(f) / R) * np.exp(-t * decay) * np.minimum(t / 0.004, 1)

def noise(sec, decay, amp, smooth):
    t = np.arange(int(R * sec)) / R
    n = np.convolve(np.random.default_rng(1).normal(size=len(t)), np.ones(smooth) / smooth, "same")
    return amp * n / np.abs(n).max() * np.exp(-t * decay)

def mix(*parts):
    y = np.zeros(max(int(o * R) + len(p) for o, p in parts))
    for o, p in parts:
        y[int(o * R):int(o * R) + len(p)] += p
    y[-400:] *= np.linspace(1, 0, 400)
    return y / np.abs(y).max() * 0.8

sounds = {
    "hop": mix((0, tone(300, 620, .16, 22))),
    "land": mix((0, tone(230, 120, .14, 32)), (0, noise(.08, 60, .25, 20))),
    "thud": mix((0, tone(170, 58, .32, 14)), (0, noise(.14, 34, .5, 60))),
    "pop": mix((0, tone(950, 520, .09, 45))),
    "chime": mix((0, tone(880, 880, .5, 9, .7)), (.09, tone(1318.5, 1318.5, .6, 8, .6))),
}
for name, y in sounds.items():
    with wave.open(str(out / f"{name}.wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(R)
        w.writeframes((y * 32767).astype("<i2").tobytes())
