import { detect, macProblem, windowsProblem } from './platform.js';
import { normalize, slots } from './releases.js';
import { mountSprites, sprites, calm } from './sprites.js';

const root = document.documentElement;
const $$ = (q, r = document) => [...r.querySelectorAll(q)];

// Platform. os.js set this before the first paint; here it is only read.
const os = root.dataset.os ?? detect(navigator);

async function checkComputer() {
  const box = document.querySelector(`[data-check="${os}"]`);
  if (!box || !navigator.userAgentData?.getHighEntropyValues) return;
  const v = await navigator.userAgentData.getHighEntropyValues(['architecture', 'platformVersion', 'bitness', 'wow64']).catch(() => null);
  const problem = v && (os === 'mac' ? macProblem(v, box.dataset.archs.split(' '), box.dataset.min) : windowsProblem(v));
  if (problem) { box.textContent = problem; box.hidden = false; }
  // The right installer stands out.
  if (os === 'windows' && v?.architecture === 'arm' && document.querySelector('[data-arch=arm64]')) $$('[data-arch]').forEach((b) => b.classList.toggle('primary', b.dataset.arch === 'arm64'));
}

// People can also choose the system themselves, for example to download on one computer for another.
const choices = $$('[data-choose]');
const show = (system) => { root.dataset.show = system; choices.forEach((b) => b.setAttribute('aria-pressed', b.dataset.choose === system)); };
choices.forEach((b) => b.addEventListener('click', () => show(b.dataset.choose)));
if (choices.length) show(root.dataset.show);

// Releases: the HTML already has the release known at build time. Ask GitHub if there is a newer one.
async function refreshReleases() {
  const spots = $$('[data-release]');
  if (!spots.length) return;
  const { repo, defaults } = await fetch('/releases.json').then((r) => r.json());
  if (!repo) return;
  const key = `releases:${repo}`;
  let list;
  try {
    const saved = JSON.parse(sessionStorage.getItem(key) ?? 'null');
    if (saved && Date.now() - saved.at < 10 * 60e3) list = saved.list;
  } catch { /* storage can be blocked */ }
  if (!list) {
    const res = await fetch(`https://api.github.com/repos/${repo}/releases?per_page=50`, { headers: { Accept: 'application/vnd.github+json' }, referrerPolicy: 'no-referrer', credentials: 'omit' });
    if (!res.ok) return;
    list = normalize(await res.json(), repo);
    try { sessionStorage.setItem(key, JSON.stringify({ at: Date.now(), list })); } catch { /* same */ }
  }
  for (const el of spots) { const html = slots[el.dataset.release](list, repo, defaults); if (el.innerHTML !== html) el.innerHTML = html; }
}

document.addEventListener('click', async (e) => {
  const copy = e.target.closest('[data-copy]');
  if (copy) {
    try { await navigator.clipboard.writeText(document.getElementById(copy.dataset.copy).textContent); copy.textContent = 'Copied'; } catch { copy.textContent = 'Select and copy'; }
    setTimeout(() => { copy.textContent = 'Copy'; }, 2000);
  }
  const play = e.target.closest('[data-play]');
  if (play) {
    const group = play.closest('[data-player]');
    sprites.get(group.querySelector('canvas'))?.play(play.dataset.play);
    $$('[data-play]', group).forEach((b) => b.setAttribute('aria-pressed', b === play));
  }
});

// One switch stops every character on the page.
const setMotion = (on) => {
  if (on) delete root.dataset.motion; else root.dataset.motion = 'off';
  $$('[data-motion-toggle]').forEach((b) => { b.textContent = on ? 'Pause' : 'Play'; b.setAttribute('aria-label', on ? 'Pause all animations' : 'Play animations'); });
  dispatchEvent(new Event('motionchange'));
};
$$('[data-motion-toggle]').forEach((b) => { b.hidden = calm.matches; b.addEventListener('click', () => setMotion(root.dataset.motion === 'off')); });

// The menu closes when the visitor leaves it.
const menu = document.querySelector('.menu');
document.addEventListener('keydown', (e) => { if (e.key === 'Escape' && menu.open) { menu.open = false; menu.querySelector('summary').focus(); } });
document.addEventListener('click', (e) => { if (menu.open && !menu.contains(e.target)) menu.open = false; });

mountSprites();
$$('.lineup [data-hover]').forEach((el) => {
  const s = () => sprites.get(el.querySelector('canvas'));
  const on = () => s()?.play(el.dataset.hover), off = () => s()?.play('idle');
  el.addEventListener('pointerenter', on); el.addEventListener('pointerleave', off); el.addEventListener('focus', on); el.addEventListener('blur', off);
});

const el = document.querySelector('#stage');
if (el) {
  const { Stage } = await import('./stage.js');
  const stage = new Stage(el), dock = $$('[data-summon]');
  stage.changed = () => dock.forEach((b) => b.setAttribute('aria-pressed', stage.has(b.dataset.summon)));
  dock.forEach((b) => b.addEventListener('click', () => { if (stage.has(b.dataset.summon)) stage.remove(b.dataset.summon); else stage.add(b.dataset.summon); }));
  $$('[data-act]').forEach((b) => b.addEventListener('click', () => stage.all(b.dataset.act)));
  el.classList.add('live');
  // One walks, one sits and one dances from the start.
  const cast = stage.width < 700 ? [['mika', 0.3, 'dance'], ['kai', 0.72, 'sit']] : [['kai', 0.16, 'sit'], ['bolt', 0.34, 'walk'], ['luna', 0.83, 'dance']];
  cast.forEach(([id, x, act]) => { const b = stage.add(id, x * stage.width, false); b.do(act); b.plan = ['walk', 'sit', 'dance', 'walk', 'favourite', 'wave', 'sleep']; });
}
const form = document.querySelector('#creator');
if (form) (await import('./creator.js')).mountCreator(form);

refreshReleases().catch(() => {}).then(checkComputer);
