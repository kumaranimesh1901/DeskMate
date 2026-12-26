import { sprite, onlyMac } from '../layout.mjs';
export const page = { path: '/download/', title: 'Download', description: 'Download DeskMate for Mac. See the latest version, supported macOS versions, installation steps, release notes and the SHA-256 checksum.' };

const slotBox = (slot, name) => `<div data-release="${name}">${slot(name)}</div>`;
export const body = ({ slot, site }) => `
<div class="page-head"><div class="wrap"><h1>Download DeskMate</h1><p class="lead">Free, and made only for the Mac.</p></div></div>
<div class="wrap stack">
<div class="get"><div class="panel">
  <div class="other-os" role="note"><strong>${onlyMac}</strong>Open this page on a Mac to download it.</div>
  ${slotBox(slot, 'panel')}
  <noscript><p>DeskMate only runs on macOS.</p></noscript>
</div><div class="art">${sprite('mika', 'wave', 'Mika waving')}</div></div>
<div id="install"><h2>Install it</h2>${slotBox(slot, 'install')}</div>
<div id="notes"><h2>Release notes</h2>${slotBox(slot, 'notes')}</div>
<div id="checksum"><h2>Verify your download</h2>${slotBox(slot, 'checksum')}</div>
<div id="previous"><h2>Previous releases</h2>${slotBox(slot, 'previous')}</div>
<div><h2>Get updates</h2><p class="soft">DeskMate does not update itself. New versions appear on this page: download the new one and drag it onto Applications to replace the old one. Your characters and settings are kept.${site.repo ? ` To hear about new versions by email, choose <em>Watch › Custom › Releases</em> on <a href="https://github.com/${site.repo}" rel="noopener">GitHub</a>.` : ''}</p></div>
</div><section class="tight"></section>`;
