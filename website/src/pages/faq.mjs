export const page = { path: '/faq/', title: 'FAQ', description: 'Answers about DeskMate: which Macs it runs on, why macOS asks before opening it, what happens to your photos, and what it costs.' };
const qa = [
  ['Which Macs does it run on?', 'Macs with Apple Silicon (M1 or newer) and macOS 14 or later. It does not run on Intel Macs.'],
  ['Is there a version for Windows, iPhone or Android?', 'No. DeskMate is currently available exclusively for macOS.'],
  ['What does it cost?', 'Nothing. There are no ads, accounts or purchases in the app. If you choose to connect an online AI service, that provider charges you directly.'],
  ['Why does my Mac warn me when I open it?', 'macOS shows this for apps that Apple has not checked in advance. The <a href="/download/">download page</a> says whether the current version was checked, and shows how to open it.'],
  ['What happens to my photos?', 'They are read on your Mac and not uploaded. That only changes if you turn on one of the two optional AI services. The <a href="/privacy/">privacy policy</a> has the details.'],
  ['Does it need the internet?', 'No. The app works offline. Only the optional AI services need a connection.'],
  ['Can I have several characters at once?', 'On this website, yes. In the app, one character is on your desktop at a time, and you can switch whenever you like.'],
  ['It is in the way. What can I do?', 'Drag it aside, make it smaller or more transparent, or hide it from the menu bar icon.'],
  ['How do I update it?', 'Download the new version from this website and drag it onto Applications. Your characters and settings are kept.'],
  ['How do I remove it?', 'Quit it, then move it from Applications to the Trash. The <a href="/docs/#remove">documentation</a> explains how to delete your characters too.'],
];
export const body = () => `<div class="page-head"><div class="wrap"><h1>Good questions</h1><p class="lead">And short answers.</p></div></div>
<section class="tight"><div class="wrap"><div class="qa">${qa.map(([q, a]) => `<details><summary>${q}</summary><div><p>${a}</p></div></details>`).join('')}</div></div></section><section class="tight"></section>`;
