import { sprite } from '../layout.mjs';
export const page = { path: '/download/', title: 'Download', description: 'Download DeskMate for Mac or Windows. See the latest version, supported systems, installation steps, release notes and the SHA-256 checksum.' };

const slotBox = (slot, name) => `<div data-release="${name}">${slot(name)}</div>`;
export const body = ({ slot, site }) => `
<div class="page-head"><div class="wrap"><h1>Download DeskMate</h1><p class="lead">Free, and native on macOS and Windows.</p></div></div>
<div class="wrap stack">
<div class="get"><div class="panel">
  <div class="other-os" role="note"><strong data-release="available">${slot('available')}</strong>Choose a system below to download it for another computer.</div>
  <div class="choose" role="group" aria-label="Your system"><button type="button" data-choose="mac">macOS</button><button type="button" data-choose="windows">Windows</button></div>
  ${slotBox(slot, 'panel')}
</div><div class="art">${sprite('mika', 'wave', 'Mika waving')}</div></div>
<div id="install" class="per-system"><h2>Install it</h2>${slotBox(slot, 'install')}</div>
<div id="notes"><h2>Release notes</h2>${slotBox(slot, 'notes')}</div>
<div id="checksum" class="per-system"><h2>Verify your download</h2>${slotBox(slot, 'checksum')}</div>
<div id="previous"><h2>Previous releases</h2>${slotBox(slot, 'previous')}</div>
<div><h2>Get updates</h2><p class="soft" data-for="windows">DeskMate looks for a new version once a day and tells you. Nothing is installed without your click, and the app checks every update before it opens it. You can switch this off, or download the new version here and install it over the old one. Your characters and settings are kept.</p>
<p class="soft" data-for="mac">New versions appear on this page: download the new one and drag it onto Applications to replace the old one. Your characters and settings are kept.</p>
<p class="soft">${site.repo ? `To hear about new versions by email, choose <em>Watch › Custom › Releases</em> on <a href="https://github.com/${site.repo}" rel="noopener">GitHub</a>.` : ''}</p></div>
</div><section class="tight"></section>`;
