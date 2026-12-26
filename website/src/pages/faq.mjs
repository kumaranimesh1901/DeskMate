import { soonNote } from '../layout.mjs';
export const page = { path: '/faq/', title: 'FAQ', description: 'Answers about DeskMate: which computers it runs on, why your computer asks before opening it, what happens to your photos, and what it costs.' };
const qa = [
  ['Which computers does it run on?', 'Macs with Apple Silicon (M1 or newer) and macOS 14 or later, and PCs with 64-bit Windows 11 or Windows 10 version 1809 or later. It does not run on Intel Macs.'],
  ['Is there a version for Linux, iPhone or Android?', 'No, only for macOS and Windows.'],
  ['Is it the same on both?', 'Almost. The characters, their habits and their animations are the same. Each app is made for its own system, so a few settings differ.'],
  ['What does it cost?', 'Nothing. There are no ads, accounts or purchases in the app. If you choose to connect an online AI service, that provider charges you directly.'],
  ['Why does my computer warn me when I open it?', 'macOS shows this for apps that Apple has not checked in advance, and Windows for apps from publishers it does not know. The <a href="/download/">download page</a> says whether the current version was checked, and shows how to open it.'],
  ['What happens to my photos?', 'They are read on your own computer and not uploaded. That only changes if you turn on one of the two optional AI services. The <a href="/privacy/">privacy policy</a> has the details.'],
  ['Does it need the internet?', 'No. The app works offline. Only the optional AI services need a connection, and on Windows the daily look for a new version, which you can switch off.'],
  ['Can I have several characters at once?', 'On this website, yes. In the app, one character is on your desktop at a time, and you can switch whenever you like.'],
  ['It is in the way. What can I do?', 'Drag it aside, make it smaller or more transparent, or hide it from its icon in the menu bar or beside the clock.'],
  ['How do I update it?', 'DeskMate tells you when there is a new version (on a Mac from version 1.1.0). On a Mac, download it from this website and drag it onto Applications. On Windows, it is installed when you click. Your characters and settings are kept.'],
  ['How do I remove it?', 'On a Mac, quit it, then move it from Applications to the Trash. On Windows, uninstall it under Settings › Apps. The <a href="/docs/#remove">documentation</a> explains how to delete your characters too.'],
];
export const body = ({ slot }) => `<div class="page-head"><div class="wrap"><h1>Good questions</h1><p class="lead">And short answers.</p></div></div>
<section class="tight"><div class="wrap">${soonNote(slot)}<div class="qa">${qa.map(([q, a]) => `<details><summary>${q}</summary><div><p>${a}</p></div></details>`).join('')}</div></div></section><section class="tight"></section>`;
