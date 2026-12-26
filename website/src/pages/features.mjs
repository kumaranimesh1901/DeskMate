import { sprite } from '../layout.mjs';
export const page = { path: '/features/', title: 'Features', description: 'What DeskMate does on your computer: characters that walk, sit, dance and nap on the desktop, react to your cursor and follow your settings.' };

const rows = [
  ['kai', 'walk', 'They live on the desktop itself', 'There is no app window around your character. It walks along the bottom of the screen, stops, looks around and carries on. If you have a second screen, that is theirs too.'],
  ['mika', 'dance', 'Every movement is animated', 'Walking, running, sitting, dancing, sleeping, eating, working, waving, jumping: each is a full animation, and they connect. A character that wants to sleep sits down first, then lies down.'],
  ['ren', 'read', 'Each one has a personality', 'Ren reads. Bolt runs after his ball. Luna sings until her energy is gone. What they choose, how long they stay and what they say depends on who they are.'],
  ['nyx', 'interact', 'They react to you', 'They look at your cursor when it comes near and answer when you click them. Drag one up and let go, and it falls, lands and complains.'],
  ['bolt', 'sleep', 'Easy on your computer', 'The animation slows down while a character rests, and stops when it is hidden or your display is off.'],
];
export const body = ({ slot }) => `
<div class="page-head"><div class="wrap"><h1>Small app.<br>Lots of life.</h1><p class="lead">What your companion does all day, and how much of it you decide.</p></div></div>
<div class="wrap">${rows.map(([c, k, h, p]) => `<div class="feature">${sprite(c, k)}<div><h2>${h}</h2><p>${p}</p></div></div>`).join('')}</div>
<section><div class="wrap split">
  <div><h2>You set the house rules</h2><p class="lead">Everything is in one control panel, which you open from the menu bar on a Mac or from beside the clock on Windows.</p></div>
  <ul class="ticks"><li>Character size and opacity</li><li>Walking speed</li><li>How often they do something</li><li>How long they rest</li><li>Reactions to the cursor</li><li>Speech bubbles on or off</li><li>Sounds on or off</li><li>Always on top</li><li>Launch at startup</li><li>Pause or hide at any time</li></ul>
</div></section>
<section class="closing"><div class="wrap"><h2>Ready to share your screen?</h2><div class="actions"><span data-release="cta">${slot('cta')}</span><a class="btn big" href="/docs/">Read the documentation</a></div>${sprite('luna', 'jump')}</div></section>`;
