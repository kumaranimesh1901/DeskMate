// The desktop at the top of the home page. Characters walk, sit, dance and nap by themselves,
// can be dragged and dropped, and answer when clicked.
import { sheet, clipInfo, drawFrame, calm } from './sprites.js';
import { cast } from './cast.js';

const SIZE = 340, FOOT = 50;              // canvas size and room under the feet, in sheet pixels
const pick = (a) => a[Math.floor(Math.random() * a.length)];
const between = (a, b) => a + Math.random() * (b - a);

class Buddy {
  constructor(stage, id, x) {
    this.stage = stage; this.id = id; this.who = cast[id]; this.x = x; this.h = 0; this.v = 0; this.vx = 0; this.dir = 1;
    this.mode = 'air'; this.steps = []; this.age = 0;
    this.el = document.createElement('div'); this.el.className = 'buddy';
    this.canvas = Object.assign(document.createElement('canvas'), { width: SIZE, height: SIZE });
    this.shadow = document.createElement('i');
    this.hit = Object.assign(document.createElement('button'), { type: 'button', className: 'hit' });
    this.hit.setAttribute('aria-label', `Say hello to ${this.who.name}`);
    this.bubble = document.createElement('p'); this.bubble.className = 'bubble'; this.bubble.setAttribute('aria-live', 'polite');
    this.el.append(this.shadow, this.canvas, this.hit, this.bubble);
    this.ctx = this.canvas.getContext('2d');
    stage.el.append(this.el);
    this.queue([{ clip: 'idle', loop: 1.2 }]);
    this.drag();
  }
  remove() { this.gone = true; this.el.remove(); }

  // A step is one clip: { clip, loop: seconds } or { clip, back: true }. Its sheet loads before it starts.
  queue(steps) { this.steps = steps; this.age = 0; this.ready = null; this.load(); steps.slice(1).forEach((s) => sheet(this.id, s.clip).catch(() => {})); }
  load() {
    const s = this.steps[0];
    if (!s) return;
    sheet(this.id, s.clip).then((img) => { if (this.steps[0] === s) { this.ready = img; this.age = 0; if (!this.stage.running) this.render(); } }, () => { if (this.steps[0] === s) this.next(); });
  }
  next() {
    this.steps.shift(); this.ready = null;
    if (!this.steps.length) this.steps = [{ clip: 'idle', loop: between(1.2, 3), rest: true }];
    this.load();
  }

  do(action) {
    if (this.mode !== 'floor') return;
    const s = {
      walk: () => this.walk(), sit: () => [{ clip: 'sit_down' }, { clip: 'sit', loop: between(5, 8) }, { clip: 'sit_down', back: true }],
      dance: () => [{ clip: 'dance', loop: between(5, 7) }], wave: () => [{ clip: 'wave' }], jump: () => [{ clip: 'jump' }],
      sleep: () => [{ clip: 'sit_down' }, { clip: 'lie_down' }, { clip: 'sleep', loop: between(6, 9) }, { clip: 'lie_down', back: true }, { clip: 'sit_down', back: true }],
      favourite: () => (['game', 'read'].includes(this.who.favourite)
        ? [{ clip: 'sit_down' }, { clip: this.who.favourite, loop: 6 }, { clip: 'sit_down', back: true }] : [{ clip: this.who.favourite, loop: 5 }]),
    }[action]();
    if (action === 'dance' && Math.random() < 0.6) this.say(pick(this.who.lines.dance));
    if (action === 'sleep') this.say(pick(this.who.lines.sleepy));
    this.queue(s);
  }
  walk() {
    const W = this.stage.width, m = 60;
    // Of a few places, take the one with the most room around it.
    const others = this.stage.buddies.filter((b) => b !== this).map((b) => b.steps[0]?.to ?? b.x);
    const room = (x) => Math.min(260, ...others.map((o) => Math.abs(o - x)), Math.abs(this.x - x) * 0.8);
    const to = Array.from({ length: 6 }, () => between(m, W - m)).reduce((a, b) => (room(b) > room(a) ? b : a));
    this.dir = to > this.x ? 1 : -1;
    return [{ clip: 'walk', to, loop: 60 }];
  }
  auto() { this.do(this.stage.next(this)); }

  say(text) {
    clearTimeout(this.hush);
    this.bubble.textContent = text; this.bubble.classList.add('on');
    this.hush = setTimeout(() => this.bubble.classList.remove('on'), 2600);
  }

  update(dt) {
    const s = this.steps[0];
    if (this.mode === 'air') {
      this.v -= 2400 * dt; this.h += this.v * dt; this.x += this.vx * dt; this.keepInside();
      if (this.h <= 0) {
        const hard = this.v < -900;
        this.h = 0; this.mode = 'floor'; this.vx = 0;
        this.queue(hard ? [{ clip: 'land' }] : [{ clip: 'idle', loop: 1 }]);
        if (hard && this.dropped) this.say(pick(this.who.lines.dropped));
        this.dropped = false;
      }
    }
    if (!this.ready || !s) return;
    this.age += dt;
    const [, , , frames, fps] = clipInfo(this.id, s.clip);
    if (s.to !== undefined) {
      this.x += this.dir * this.who.walk * this.stage.scale * 2 * dt;
      if ((s.to - this.x) * this.dir <= 0) return this.next();
    }
    if (this.mode === 'floor' && this.age > (s.loop ?? frames / fps)) { const rest = s.rest; this.next(); if (rest) this.auto(); }
  }
  keepInside() { this.x = Math.min(Math.max(this.x, 40), this.stage.width - 40); }

  frame() {
    const s = this.steps[0], [, , , frames, fps] = clipInfo(this.id, s.clip), i = Math.floor(this.age * fps);
    if (s.back) return Math.max(frames - 1 - i, 0);
    return s.loop || this.mode !== 'floor' ? i % frames : Math.min(i, frames - 1);
  }
  render() {
    const s = this.steps[0], k = this.stage.scale;
    if (this.ready) {
      let img = this.ready, info = clipInfo(this.id, s.clip), f = this.frame(), mirror = this.dir < 0;
      const look = s.clip === 'idle' && this.mode === 'floor' && this.lookImg && this.stage.cursorNear(this);
      if (look) { img = this.lookImg; info = clipInfo(this.id, 'look'); f = look.y * 9 + look.x; mirror = false; }
      this.ctx.clearRect(0, 0, SIZE, SIZE);
      let y = SIZE - FOOT;
      if (s.clip === 'jump') { const t = (this.age / (info[3] / info[4]) - 0.3) / 0.46; if (t > 0 && t < 1) y -= 72 * 4 * t * (1 - t); }
      drawFrame(this.ctx, img, info, f, SIZE / 2, Math.max(y, 0), mirror);
    }
    this.el.style.transform = `translate3d(${this.x}px, ${-this.h}px, 0)`;
    this.shadow.style.transform = `translateY(${this.h}px) scale(${Math.max(1 - this.h / 500, 0.35)})`;
    this.canvas.style.width = this.canvas.style.height = `${SIZE * k}px`;
    this.canvas.style.marginLeft = `${(-SIZE * k) / 2}px`; this.canvas.style.bottom = `${-FOOT * k}px`;
  }

  drag() {
    let grab = null;
    this.hit.addEventListener('pointerdown', (e) => {
      if (e.button) return;
      this.hit.setPointerCapture(e.pointerId);
      grab = { x: e.clientX, y: e.clientY, x0: this.x, h0: this.h, moved: false, lx: e.clientX, ly: e.clientY, t: e.timeStamp, vx: 0, vy: 0 };
    });
    this.hit.addEventListener('pointermove', (e) => {
      if (!grab) return;
      const dx = e.clientX - grab.x, dy = e.clientY - grab.y;
      if (!grab.moved && Math.hypot(dx, dy) < 6) return;
      if (!grab.moved) { grab.moved = true; this.mode = 'held'; this.el.classList.add('held'); this.queue([{ clip: 'dragged', loop: 1e9 }]); this.say(pick(this.who.lines.dragged)); }
      const dt = Math.max((e.timeStamp - grab.t) / 1000, 0.008);
      grab.vx = grab.vx * 0.6 + ((e.clientX - grab.lx) / dt) * 0.4; grab.vy = grab.vy * 0.6 - ((e.clientY - grab.ly) / dt) * 0.4;
      grab.lx = e.clientX; grab.ly = e.clientY; grab.t = e.timeStamp;
      this.x = grab.x0 + dx; this.h = Math.min(Math.max(grab.h0 - dy, 0), this.stage.height - 60); this.keepInside();
      if (!this.stage.running) this.render();
    });
    const drop = (e) => {
      if (!grab) return;
      const g = grab; grab = null;
      if (!g.moved) return;
      this.justDragged = e.timeStamp;
      this.el.classList.remove('held');
      this.mode = 'air'; this.dropped = this.h > 120; this.v = Math.min(Math.max(g.vy, -900), 900); this.vx = Math.min(Math.max(g.vx, -900), 900);
      this.queue([{ clip: 'fall', loop: 1e9 }]);
      if (!this.stage.running) { this.h = 0; this.v = 0; this.mode = 'floor'; this.queue([{ clip: 'idle', loop: 1 }]); this.render(); }
    };
    this.hit.addEventListener('pointerup', drop); this.hit.addEventListener('pointercancel', drop);
    this.hit.addEventListener('click', (e) => {
      if (e.timeStamp - (this.justDragged ?? -1e9) < 60 || this.mode !== 'floor') return;
      this.say(pick(this.who.lines.poked)); this.queue([{ clip: 'interact' }]);
    });
  }
}

export class Stage {
  constructor(el) {
    this.el = el; this.buddies = []; this.cursor = null; this.visible = true; this.turn = 0;
    this.measure();
    new ResizeObserver(() => { this.measure(); this.buddies.forEach((b) => { b.keepInside(); b.render(); }); }).observe(el);
    new IntersectionObserver(([e]) => { this.visible = e.isIntersecting; this.wake(); }).observe(el);
    addEventListener('pointermove', (e) => { if (e.pointerType === 'mouse') this.cursor = [e.clientX, e.clientY]; }, { passive: true });
    addEventListener('motionchange', () => this.wake()); calm.addEventListener('change', () => this.wake());
  }
  measure() { const r = this.el.getBoundingClientRect(); this.width = r.width; this.height = r.height; this.scale = r.width < 700 ? 0.56 : 0.78; this.el.dataset.small = r.width < 700; }
  get max() { return this.width < 700 ? 2 : 6; }
  has(id) { return this.buddies.some((b) => b.id === id); }

  add(id, x = between(0.2, 0.8) * this.width, fromAbove = true) {
    if (this.has(id)) return;
    if (this.buddies.length >= this.max) this.remove(this.buddies[0].id);
    const b = new Buddy(this, id, x);
    b.h = fromAbove && !calm.matches ? Math.min(this.height * 0.6, 420) : 0;
    if (!b.h) b.mode = 'floor'; else b.queue([{ clip: 'fall', loop: 1e9 }]);
    this.buddies.push(b); b.render(); this.changed?.();
    sheet(id, 'look').then((i) => { b.lookImg = i; }).catch(() => {});
    this.wake();
    return b;
  }
  remove(id) { const b = this.buddies.find((q) => q.id === id); if (!b) return; b.remove(); this.buddies = this.buddies.filter((q) => q !== b); this.changed?.(); }
  all(action) { this.buddies.forEach((b, i) => setTimeout(() => { if (!b.gone) { if (b.mode === 'floor') b.do(action); if (!this.running) b.render(); } }, i * 140)); }

  /** Walks, sits and dances come round for everyone; favourites and naps in between. */
  next(b) {
    b.plan ??= pick([['walk', 'sit', 'dance'], ['dance', 'walk', 'sit'], ['walk', 'dance', 'sit']]).concat('walk', 'favourite', 'wave', 'walk', 'sleep');
    const a = b.plan.shift(); b.plan.push(a); return a;
  }
  cursorNear(b) {
    if (!this.cursor || !this.running) return null;
    const r = b.el.getBoundingClientRect(), dx = this.cursor[0] - r.left, dy = r.top - 110 - this.cursor[1];
    if (Math.hypot(dx, dy) > 340) return null;
    const q = (v, n) => Math.min(Math.max(Math.round(((v + 1) / 2) * n), 0), n);
    return { x: q(dx / 200, 8), y: q(dy / 140, 2) };
  }

  wake() {
    const on = this.visible && !document.hidden && !calm.matches && document.documentElement.dataset.motion !== 'off';
    if (!on) { this.running = false; return; }
    if (this.running) return;
    this.running = true;
    let last = performance.now();
    const step = (now) => {
      if (!this.running) return;
      const dt = Math.min((now - last) / 1000, 0.05); last = now;
      this.buddies.forEach((b) => { b.update(dt); b.render(); });
      requestAnimationFrame(step);
    };
    requestAnimationFrame(step);
  }
}
