// Plays the app's own sprite sheets on canvases. Nothing is loaded before it comes near the screen.
import clips from './clips.js';

const base = new URL('./sprites/', import.meta.url);
const cache = new Map();
export const calm = matchMedia('(prefers-reduced-motion: reduce)');

export function clipInfo(char, clip) { return clips[char][clip]; }
export function sheet(char, clip) {
  const key = `${char}/${clip}`;
  if (!cache.has(key)) {
    const img = new Image();
    img.src = new URL(`${key}.webp`, base);
    cache.set(key, img.decode().then(() => img, (e) => { cache.delete(key); throw e; }));
  }
  return cache.get(key);
}

/** Draws one frame with the character's feet at (x, y) of the canvas, in sheet pixels. */
export function drawFrame(ctx, img, info, frame, x, y, mirrored) {
  const [w, h, columns, , , , ax, ay] = info;
  ctx.save();
  ctx.translate(x, y);
  if (mirrored) ctx.scale(-1, 1);
  ctx.drawImage(img, (frame % columns) * w, Math.floor(frame / columns) * h, w, h, -ax, ay - h, w, h);
  ctx.restore();
}

// ---- <canvas data-char="kai" data-clip="dance"> ----

const live = new Set();
let ticking = false;

export class Sprite {
  constructor(canvas) {
    this.canvas = canvas; this.ctx = canvas.getContext('2d');
    this.char = canvas.dataset.char; this.visible = false; this.start = 0; this.last = -1;
    this.play(canvas.dataset.clip);
  }
  play(clip) {
    this.clip = clip; this.img = null; this.last = -1;
    if (!this.visible) return;
    sheet(this.char, clip).then((img) => {
      if (this.clip !== clip) return;
      this.img = img; this.start = performance.now(); this.canvas.parentElement.classList.add('ready'); this.draw(this.start); tick();
    }).catch(() => {});
  }
  show(on) { this.visible = on; if (on) { live.add(this); if (!this.img) this.play(this.clip); else tick(); } else live.delete(this); }
  draw(now) {
    if (!this.img) return;
    const info = clipInfo(this.char, this.clip), [, , , frames, fps] = info;
    const f = calm.matches ? Math.floor(frames / 3) : Math.floor(((now - this.start) / 1000) * fps) % frames;
    if (f === this.last) return;
    this.last = f;
    const { width: W, height: H } = this.canvas;
    this.ctx.clearRect(0, 0, W, H);
    // Lying clips are anchored at the hip, so they are centred by their width.
    const x = this.clip === 'sleep' ? W / 2 - info[0] / 2 + info[6] : W / 2;
    drawFrame(this.ctx, this.img, info, f, x, H - 22, false);
  }
}
function tick() {
  if (ticking || calm.matches || document.documentElement.dataset.motion === 'off') return;
  ticking = true;
  const step = (now) => {
    if (!live.size || document.documentElement.dataset.motion === 'off') { ticking = false; return; }
    live.forEach((s) => s.draw(now)); requestAnimationFrame(step);
  };
  requestAnimationFrame(step);
}
addEventListener('motionchange', tick);

export const sprites = new Map();
export function mountSprites(root = document) {
  const seen = new IntersectionObserver((es) => es.forEach((e) => sprites.get(e.target)?.show(e.isIntersecting)), { rootMargin: '120px' });
  root.querySelectorAll('canvas[data-char]').forEach((c) => { sprites.set(c, new Sprite(c)); seen.observe(c); });
}
