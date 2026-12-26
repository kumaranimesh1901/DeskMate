import { sprite } from '../layout.mjs';
export const page = { path: '/about/', title: 'About', description: 'DeskMate is an independent Mac app about small characters with their own lives. Read how it is made.' };
export const body = ({ site }) => `<div class="page-head"><div class="wrap"><h1>Computers could use<br>more company</h1></div></div>
<section class="tight"><div class="wrap split"><div class="prose"><p>Desktop pets used to be everywhere: a sheep on the taskbar, a cat chasing the pointer. DeskMate brings the idea to today’s Mac. It adds one small character that has moods, habits and opinions about being dropped.</p>
<p>It is an independent project. The app is written in Swift with Apple’s own frameworks and contains no third-party code. The six characters are original designs, modelled and animated for DeskMate.</p>
<p>It does not ask for an account, show ads or watch what you do. It sits there, and sometimes it dances.</p>${site.repo ? `<p>The source code is public. You can read it, report a problem or suggest an idea on <a href="https://github.com/${site.repo}" rel="noopener">GitHub</a>.</p>` : ''}</div>
<div>${sprite('ren', 'read', 'Ren reading a book')}</div></div></section><section class="tight"></section>`;
