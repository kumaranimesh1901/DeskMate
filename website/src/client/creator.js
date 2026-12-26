// "Try a look" on the Create Your Character page.
import { compose } from './wardrobe.js';
import { drawFrame, calm } from './sprites.js';

export function mountCreator(form) {
  const view = document.querySelector('#look'), ctx = view.getContext('2d'), status = document.querySelector('#look-status');
  let current = null, job = 0, start = 0, visible = true;
  const read = () => {
    const v = Object.fromEntries(new FormData(form));
    return [{ ...v, glasses: 'glasses' in v, beard: 'beard' in v }, v.clip];
  };
  const draw = (now) => {
    if (!current) return;
    const [, , , frames, fps] = current.info;
    ctx.clearRect(0, 0, view.width, view.height);
    drawFrame(ctx, current.canvas, current.info, calm.matches || document.documentElement.dataset.motion === 'off' ? 0 : Math.floor(((now - start) / 1000) * fps) % frames, view.width / 2, view.height - 26, false);
  };
  const update = async () => {
    const id = ++job, [look, clip] = read();
    view.setAttribute('aria-busy', 'true');
    try {
      const r = await compose(look, clip);
      if (id !== job) return;
      current = r; start = performance.now(); status.textContent = ''; draw(start);
    } catch { if (id === job) status.textContent = 'This look could not be loaded. Check your connection and try again.'; }
    if (id === job) view.removeAttribute('aria-busy');
  };
  let wait;
  form.addEventListener('input', () => { clearTimeout(wait); wait = setTimeout(update, 60); });
  form.addEventListener('submit', (e) => e.preventDefault());
  form.querySelector('[data-surprise]').addEventListener('click', () => {
    const any = (a) => a[Math.floor(Math.random() * a.length)];
    for (const n of ['hairStyle', 'outfit']) { const s = form.elements[n]; s.value = any([...s.options]).value; }
    const set = (n, a) => { form.elements[n].value = any(a); };
    set('skin', ['#f3cfb3', '#e6b899', '#c98f68', '#9a6543', '#6b432b']); set('hair', ['#2e211c', '#5a3524', '#c98f4e', '#d9dce6', '#e4709a', '#6b5be0']);
    set('top', ['#406b8f', '#ff7a45', '#7c5cff', '#2fa37c', '#f2f0fa', '#d9466f']); set('bottom', ['#333d52', '#1f2233', '#6e6a86', '#8a5a3c']);
    set('shoes', ['#f0f0f0', '#23202e', '#e8c14a']); set('accent', ['#ffffff', '#ffd166', '#6ee7ff']);
    form.elements.glasses.checked = Math.random() < 0.3; form.elements.beard.checked = Math.random() < 0.15;
    update();
  });
  new IntersectionObserver(([e]) => { visible = e.isIntersecting; }).observe(view);
  const loop = (now) => { if (visible) draw(now); requestAnimationFrame(loop); };
  if (!calm.matches) requestAnimationFrame(loop);
  update();
}
