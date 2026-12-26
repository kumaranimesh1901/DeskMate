import { sprite } from '../layout.mjs';
import { cast } from '../client/cast.js';
export const page = { path: '/characters/', title: 'Characters', description: 'Meet Kai, Mika, Ren, Luna, Bolt and Nyx, the six original characters in DeskMate. Watch each one walk, sit, dance and do what they like best.' };

const bar = (v) => `<svg viewBox="0 0 100 8" preserveAspectRatio="none" aria-hidden="true"><rect width="100" height="8" rx="4"/><rect width="${Math.round((v / 3) * 100)}" height="8" rx="4"/></svg>`;
export const body = () => `
<div class="page-head"><div class="wrap"><h1>Choose your housemate</h1><p class="lead">All six come with the app, and you can switch at any time. Press the buttons to see how they move.</p></div></div>
<div class="wrap">${Object.entries(cast).map(([id, c]) => `
<article class="person ${id}" id="${id}">
  <div class="pod" data-player>${sprite(id, 'idle', c.name)}
    <div class="actions">${[['idle', 'Idle'], ['walk', 'Walk'], ['sit', 'Sit'], ['dance', 'Dance'], [c.favourite, c.does]].map(([k, t], i) => `<button type="button" class="btn small" data-play="${k}" aria-pressed="${i === 0}">${t}</button>`).join('')}</div></div>
  <div><h2>${c.name}</h2><p class="tag">${c.tagline}</p><p class="soft">${c.summary}</p><blockquote>“${c.quote}”</blockquote>
    <dl class="likes">${Object.entries(c.likes).map(([k, v]) => `<div><dt>${k}</dt><dd>${bar(v)}<span class="sr">${v} out of 3</span></dd></div>`).join('')}</dl></div>
</article>`).join('')}</div>
<section><div class="wrap split"><div><h2>Nobody here like you?</h2><p class="lead">Make a character with your hair, your clothes and your colours.</p><div class="actions"><a class="btn primary" href="/create/">Create your character</a></div></div>
<img class="looks" src="/img/looks.webp" width="880" height="280" alt="Five characters made with the character builder" loading="lazy" decoding="async"></div></section>`;
