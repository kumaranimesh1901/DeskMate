import { sprite, onlyMac } from '../layout.mjs';
import { cast } from '../client/cast.js';

export const page = { path: '/', title: 'Home', description: 'Little characters. Big personality. Always on your desktop. DeskMate is a free companion app for Mac with six animated characters, and one you make from a photo.' };

const ids = Object.keys(cast);
export const body = ({ slot }) => `
<div class="desktop">
  <div class="intro">
    <h1>Meet your new desktop companion.</h1>
    <p class="lead">Little characters. Big personality. Always on your desktop.</p>
    <div class="actions"><a class="btn primary big" href="/download/">Download for Mac</a><a class="btn big" href="/characters/">Explore Characters</a></div>
    <p class="meta only-mac" data-release="hero">${slot('hero')}</p>
    <p class="other-os">${onlyMac}</p>
  </div>
  <div id="stage"></div>
  <div class="stills">${['kai', 'mika', 'bolt'].map((c) => `<img src="/img/still-${c}.webp" width="300" height="290" alt="">`).join('')}</div>
  <div class="room"></div>
  <div class="dock" role="group" aria-label="Try the characters">
    <div class="faces">${ids.map((c) => `<button type="button" class="face" data-summon="${c}" aria-pressed="false" aria-label="${cast[c].name}" title="${cast[c].name}"><img src="/img/face-${c}.webp" width="116" height="116" alt=""></button>`).join('')}</div>
    <div class="acts">${[['walk', 'Walk'], ['sit', 'Sit'], ['dance', 'Dance'], ['sleep', 'Sleep']].map(([a, t]) => `<button type="button" class="act" data-act="${a}">${t}</button>`).join('')}<button type="button" class="act" data-motion-toggle hidden>Pause</button></div>
  </div>
</div>

<section><div class="wrap">
  <h2>That was a preview.<br>On your Mac, they move in.</h2>
  <p class="lead">DeskMate has no window around the character. It stands on your actual desktop, above your apps, while you work.</p>
  <div class="bento">
    <div class="tile wide"><h3>Right-click for a favour</h3><p>Ask for a dance, a nap or a snack. Or switch to someone else.</p>
      <div class="duo">${sprite('mika', 'dance', 'Mika dancing')}<ul class="ctx" aria-label="Part of the menu"><li>Change Character</li><li>Change Action</li><li class="sep"></li><li class="on">Dance</li><li>Sit</li><li>Sleep</li><li>Follow Cursor</li></ul></div></div>
    <div class="tile blue"><h3>They notice your cursor</h3><p>Move it close and they look. Click and they answer.</p>${sprite('nyx', 'float', 'Nyx floating')}</div>
    <div class="tile"><h3>They keep their own hours</h3><p>Characters get tired, take naps and wake up again.</p>${sprite('luna', 'sleep', 'Luna sleeping')}</div>
    <div class="tile wide"><h3>Pick them up, let them drop</h3><p>Drag a character anywhere. Let go too high and you will hear about it.</p>
      <div class="duo">${sprite('bolt', 'dragged', 'Bolt being lifted')}${sprite('kai', 'dragged', 'Kai being lifted')}</div></div>
  </div>
</div></section>

<section class="floor"><div class="wrap">
  <h2>Six housemates to choose from</h2>
  <div class="lineup">${ids.map((c) => `<a href="/characters/#${c}" data-hover="${cast[c].favourite}">${sprite(c, 'idle')}<strong>${cast[c].name}</strong><small>${cast[c].tagline}</small></a>`).join('')}</div>
</div></section>

<section><div class="wrap split">
  <div><h2>Or make one that looks like you</h2><p class="lead">Choose a photo. DeskMate reads the hair, clothes and colours, and dresses a character in that look, with 20 animations.</p>
  <p class="soft">The photo is read on your Mac. It is not uploaded unless you turn on an online service yourself.</p>
  <div class="actions"><a class="btn" href="/create/">Try it here</a></div></div>
  <img class="looks" src="/img/looks.webp" width="880" height="280" alt="Five characters with different hairstyles, skin tones and clothes, all made with the character builder" loading="lazy" decoding="async">
</div></section>

<section class="closing"><div class="wrap">
  <h2>Your desktop has room for one more</h2>
  <div class="actions"><a class="btn primary big" href="/download/">Download for Mac</a></div>
  <p class="meta" data-release="hero">${slot('hero')}</p>
  ${sprite('mika', 'wave', 'Mika waving')}
</div></section>`;
