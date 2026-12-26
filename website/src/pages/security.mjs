import { soonNote } from '../layout.mjs';
export const page = { path: '/security/', title: 'Security', description: 'How DeskMate is protected, how to check a download, and how to report a security problem.' };
export const body = ({ site, slot }) => `<div class="page-head"><div class="wrap"><h1>Security</h1><p class="lead">What protects you, what doesn’t yet, and how to check for yourself.</p></div></div>
<section class="tight"><div class="wrap"><div class="prose solo">${soonNote(slot)}
<h2>What the app can do</h2><p>DeskMate shows a character and reads where windows are. It does not read what you type, copy or see, and it does not accept connections from outside. It never needs an administrator password.</p>
<ul><li><strong>On a Mac</strong> it runs in Apple’s App Sandbox: macOS itself keeps it away from your files, apart from photos you choose.</li><li><strong>On Windows</strong> it runs with ordinary user rights. There is no sandbox around it there, as with most Windows programs.</li></ul>
<h2>Updates</h2><p>The Windows app only opens an update after three checks: a signature that proves who made it, a version newer than the one you have, and the exact checksum of the file. If one of them fails, the download is deleted. The Mac app does not update itself.</p>
<h2>What is missing</h2><p>DeskMate has no paid certificate from Apple or for Windows yet. Your computer therefore can’t confirm who made a download and warns you the first time. The <a href="/download/#install">download page</a> says for each version whether this has changed.</p>
<h2>Check a download</h2><p>Download DeskMate only from this website or its GitHub releases. The <a href="/download/#checksum">download page</a> shows the SHA-256 checksum of each file and how to compare it.</p>
<h2>Report a problem</h2><p>${site.repo ? `Please don’t describe a security problem in public before it is fixed. The <a href="https://github.com/${site.repo}/blob/main/SECURITY.md" rel="noopener">security policy</a> explains how to report it.` : 'Please report security problems privately.'} Only the newest version gets security fixes.</p>
</div></div></section><section class="tight"></section>`;
