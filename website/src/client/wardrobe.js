// The app's character builder in the browser: tints and stacks the same wardrobe layers as SpriteCompositor.swift.
import clips from './wardrobe-clips.js';

const base = new URL('./wardrobe/', import.meta.url), files = new Map();
const pixels = (path) => {
  if (!files.has(path)) {
    const img = new Image(); img.src = new URL(path, base);
    files.set(path, img.decode().then(() => {
      const c = Object.assign(document.createElement('canvas'), { width: img.width, height: img.height });
      const x = c.getContext('2d', { willReadFrequently: true }); x.drawImage(img, 0, 0);
      return x.getImageData(0, 0, img.width, img.height);
    }, (e) => { files.delete(path); throw e; }));
  }
  return files.get(path);
};
const rgb = (hex) => [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16) / 255 / 0.8);
const linear = Float32Array.from({ length: 256 }, (_, i) => (i / 255) ** 2.2);
const backHair = new Set(['bob', 'long', 'ponytail']);

function layers(a) {
  const hair = `hair-${a.hairStyle}`, out = [];
  if (backHair.has(a.hairStyle)) out.push([hair, '.back', false, [a.hair]]);
  out.push(['base', '', true, [a.skin, a.shoes, a.hair]], [`outfit-${a.outfit}`, '', true, [a.top, a.bottom, a.accent]]);
  if (a.beard) out.push(['beard', '', false, [a.hair]]);
  if (a.hairStyle !== 'bald') out.push([hair, '', false, [a.hair]]);
  if (a.glasses) out.push(['glasses', '', false, []]);
  return out;
}

/** Returns { canvas, info } with info in the same order as clips.js. */
export async function compose(a, clip) {
  const parts = await Promise.all(layers(a).map(async ([folder, suffix, masked, tints]) => ({
    info: clips[folder][clip], tints: tints.map(rgb),
    color: await pixels(`${folder}/${clip}${suffix}.webp`), mask: masked ? await pixels(`${folder}/${clip}.mask.webp`) : null,
  })));
  const R = Math.round, max = (f) => Math.max(...parts.map((p) => f(p.info)));
  const left = max((i) => R(i[6])), right = max((i) => i[0] - R(i[6])), below = max((i) => R(i[7])), above = max((i) => i[1] - R(i[7]));
  const [, , columns, frames, fps] = parts[0].info, w = left + right, h = above + below;
  const canvas = Object.assign(document.createElement('canvas'), { width: w * columns, height: h * Math.ceil(frames / columns) });
  const ctx = canvas.getContext('2d'), out = ctx.createImageData(canvas.width, canvas.height), d = out.data;
  for (const { info: i, color, mask, tints: t } of parts) {
    const s = color.data, m = mask?.data, dx = left - R(i[6]), dy = above - (i[1] - R(i[7]));
    for (let f = 0; f < frames; f++) {
      const cx = f % columns, cy = Math.floor(f / columns);
      for (let y = 0; y < i[1]; y++) {
        let p = ((cy * i[1] + y) * color.width + cx * i[0]) * 4, q = ((cy * h + dy + y) * canvas.width + cx * w + dx) * 4;
        for (let x = 0; x < i[0]; x++, p += 4, q += 4) {
          const al = s[p + 3];
          if (!al) continue;
          let r = s[p], g = s[p + 1], b = s[p + 2];
          if (m) {
            let w0 = linear[m[p]], w1 = linear[m[p + 1]], w2 = linear[m[p + 2]];
            const sum = w0 + w1 + w2;
            if (sum > 0.6) { w0 /= sum; w1 /= sum; w2 /= sum; }
            const rest = Math.max(1 - (w0 + w1 + w2), 0);
            r *= rest + w0 * t[0][0] + w1 * t[1][0] + w2 * t[2][0];
            g *= rest + w0 * t[0][1] + w1 * t[1][1] + w2 * t[2][1];
            b *= rest + w0 * t[0][2] + w1 * t[1][2] + w2 * t[2][2];
          } else if (t.length) { r *= t[0][0]; g *= t[0][1]; b *= t[0][2]; }
          const sa = al / 255, k = (d[q + 3] / 255) * (1 - sa), oa = sa + k;
          d[q] = (r * sa + d[q] * k) / oa; d[q + 1] = (g * sa + d[q + 1] * k) / oa; d[q + 2] = (b * sa + d[q + 2] * k) / oa; d[q + 3] = oa * 255;
        }
      }
    }
  }
  ctx.putImageData(out, 0, 0);
  return { canvas, info: [w, h, columns, frames, fps, 1, left, below] };
}
