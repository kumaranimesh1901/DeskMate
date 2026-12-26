// Turns GitHub's release list into what the website shows.
// Used twice: by the build, to put the current release into the HTML, and by the browser, to refresh it.

export const esc = (s) => String(s ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);

/** Release facts the workflow writes into the notes as <!-- deskmate-release {...} --> */
function facts(body) {
  const m = /<!--\s*deskmate-release\s*(\{[\s\S]*?\})\s*-->/.exec(body ?? '');
  if (!m) return {};
  try { return JSON.parse(m[1]); } catch { return {}; }
}

/** Drops drafts, prereleases and releases without an installer, newest first. A release can have files for the Mac (`file`), for Windows, or both. */
export function normalize(list, repo) {
  if (!Array.isArray(list)) return [];
  const home = `https://github.com/${repo}/releases/download/`.toLowerCase();
  return list.filter((r) => r && !r.draft && !r.prerelease).map((r) => {
    const f = facts(r.body);
    const find = (end) => (r.assets ?? []).find((a) => end.test(a.name) && String(a.browser_download_url).toLowerCase().startsWith(home));
    const file = (a, noted) => a && {
      name: a.name, url: a.browser_download_url, size: a.size, downloads: a.download_count ?? null,
      sha256: (/^sha256:([0-9a-f]{64})$/i.exec(a.digest ?? '')?.[1] ?? (/^[0-9a-f]{64}$/i.test(noted ?? '') ? noted : null))?.toLowerCase() ?? null,
    };
    const dmg = find(/\.dmg$/i), x64 = find(/-x64\.exe$/i), arm64 = find(/-arm64\.exe$/i);
    if (!dmg && !x64) return null;
    return {
      version: String(r.tag_name).replace(/^v/, ''),
      date: r.published_at,
      page: `https://github.com/${repo}/releases/tag/${encodeURIComponent(r.tag_name)}`,
      notes: withoutComments(String(r.body ?? '')).trim(),
      file: file(dmg, f.sha256) ?? null,
      windows: x64 ? { x64: file(x64), arm64: file(arm64) ?? null, signed: f.windows?.signed === true } : null,
      minimumMacOS: typeof f.minimumMacOS === 'string' ? f.minimumMacOS : null,
      architectures: Array.isArray(f.architectures) ? f.architectures.map(String) : null,
      notarized: f.notarized === true,
    };
  }).filter(Boolean).sort((a, b) => compareVersions(b.version, a.version));
}

/** Everything from an opening mark to its closing mark goes, or to the end when there is none. */
const withoutComments = (s) => s.split('<!--').map((part, i) => i ? part.split('-->').slice(1).join('-->') : part).join('');

export function compareVersions(a, b) {
  const x = String(a).split('.').map(Number), y = String(b).split('.').map(Number);
  for (let i = 0; i < Math.max(x.length, y.length); i++) { const d = (x[i] || 0) - (y[i] || 0); if (d) return d; }
  return 0;
}

export const fileSize = (n) => `${(n / 1e6).toFixed(n < 1e7 ? 1 : 0)} MB`;
export const longDate = (d) => new Date(d).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' });
const osName = (v) => `macOS ${String(v).replace(/\.0$/, '')} or later`;
const plural = (n) => `${n.toLocaleString('en-US')} ${n === 1 ? 'download' : 'downloads'}`;

export function chips(archs) {
  const apple = archs.includes('arm64'), intel = archs.includes('x86_64');
  return {
    apple: apple ? 'Yes, M1 or newer' : 'No',
    intel: intel ? 'Yes' : 'Not supported',
    line: apple && intel ? 'Apple Silicon and Intel' : intel ? 'Intel' : 'Apple Silicon (M1 or newer)',
  };
}

/** Headings, bullets, bold, code and paragraphs. Everything is escaped first. */
export function notesHTML(md) {
  const inline = (s) => esc(s).replace(/`([^`]+)`/g, '<code>$1</code>').replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>');
  let out = '', list = false;
  for (const raw of String(md).split(/\r?\n/)) {
    const line = raw.trim(), li = /^[-*]\s+(.*)/.exec(line), h = /^#{1,6}\s+(.*)/.exec(line);
    if (!li && list) { out += '</ul>'; list = false; }
    if (li) { if (!list) { out += '<ul>'; list = true; } out += `<li>${inline(li[1])}</li>`; }
    else if (h) out += `<h4>${inline(h[1])}</h4>`;
    else if (line) out += `<p>${inline(line)}</p>`;
  }
  return out + (list ? '</ul>' : '');
}

// ---- What each part of a page shows. `releases` is null when GitHub could not be asked. ----
// Parts marked data-for="mac", "windows" or "other" are shown to those visitors, or after a click on the choice of system.

const releasesPage = (repo) => `https://github.com/${repo}/releases`;
const newest = (releases, os) => releases?.find((r) => (os === 'mac' ? r.file : r.windows));
const row = (k, v) => `<div><dt>${k}</dt><dd>${v}</dd></div>`;
const only = (os, html, tag = 'span') => `<${tag} data-for="${os}">${html}</${tag}>`;
export const windowsName = 'Windows 10 (version 1809) or later';

export const soon = (releases) => (newest(releases, 'windows') ? '' : 'The Windows version is being tested and isn’t out yet.');
export const available = (releases) => (newest(releases, 'windows') ? 'DeskMate is currently available for macOS, and as a beta for Windows.' : 'DeskMate is currently available for macOS. The Windows version is being tested.');

export function heroMeta(releases, d) {
  const m = newest(releases, 'mac'), w = newest(releases, 'windows');
  const line = (r, os, cpu) => `${r ? `Version ${esc(r.version)} · ` : ''}Free · ${esc(os)} · ${esc(cpu)}`;
  return only('mac', line(m, osName(m?.minimumMacOS ?? d.minimumMacOS), chips(m?.architectures ?? d.architectures).line))
    + only('windows', w ? line(w, windowsName, w.windows.arm64 ? 'Intel, AMD and ARM' : 'Intel and AMD') : soon(releases)) + only('other', available(releases));
}

export const cta = (releases) => `<a class="btn primary big" href="/download/">${only('mac', 'Download for macOS')}${only('windows', newest(releases, 'windows') ? 'Download for Windows' : 'See the Windows version')}${only('other', 'Download DeskMate')}</a>`;

function macPanel(releases, repo, d) {
  const r = newest(releases, 'mac');
  if (!r) {
    return releases === null && repo
      ? `<h2>Get the latest version</h2><p>The release details could not be loaded just now. The installer is on the GitHub release page.</p><p><a class="btn primary" href="${esc(releasesPage(repo))}/latest">Open the release page</a></p>`
      : `<h2>The first version is almost here</h2><p>The installer has not been published yet. The download button will appear on this page as soon as it is out.</p>`;
  }
  const c = chips(r.architectures ?? d.architectures);
  return `<h2>DeskMate ${esc(r.version)} for macOS</h2>
<p><a class="btn primary big" href="${esc(r.file.url)}" data-download>Download for macOS</a></p>
<p class="pc-warning" data-check="mac" data-min="${esc(r.minimumMacOS ?? d.minimumMacOS)}" data-archs="${esc((r.architectures ?? d.architectures).join(' '))}" hidden></p>
<dl class="facts">
${row('Latest stable version', esc(r.version))}
${row('Released', esc(longDate(r.date)))}
${row('Installer size', fileSize(r.file.size))}
${row('Works on', esc(osName(r.minimumMacOS ?? d.minimumMacOS)))}
${row('Apple Silicon', c.apple)}
${row('Intel', c.intel)}
${row('Checked by Apple', r.notarized ? 'Yes, notarized' : 'Not notarized')}
${r.file.downloads === null ? '' : row('Downloads', r.file.downloads.toLocaleString('en-US'))}
</dl>`;
}

function windowsPanel(releases, repo) {
  const r = newest(releases, 'windows');
  if (!r) {
    return releases === null && repo
      ? `<h2>Get the latest version</h2><p>The release details could not be loaded just now. If there is a Windows version, it is on the GitHub release page.</p><p><a class="btn primary" href="${esc(releasesPage(repo))}/latest">Open the release page</a></p>`
      : `<h2>The Windows version is on its way</h2><p>${soon([])} The download button will appear here as soon as it is.</p>`;
  }
  const { x64, arm64, signed } = r.windows, count = [x64, arm64].reduce((n, f) => (f?.downloads == null ? n : (n ?? 0) + f.downloads), null);
  return `<h2>DeskMate ${esc(r.version)} for Windows (beta)</h2>
<p><strong>This is a beta.</strong> It passed automated tests on Windows 11 and Windows Server, but it has not been tried by a person on their own PC yet. ${signed ? '' : 'It is not signed with a paid certificate, so Windows warns you the first time. '}Please <a href="https://github.com/${esc(repo)}/issues" rel="noopener">report problems</a>.</p>
<p class="actions"><a class="btn primary big" href="${esc(x64.url)}" data-download data-arch="x64">Download for Windows</a>${arm64 ? `<a class="btn big" href="${esc(arm64.url)}" data-download data-arch="arm64">For ARM PCs</a>` : ''}</p>
<p class="pc-warning" data-check="windows" hidden></p>
<dl class="facts">
${row('Latest version', esc(r.version))}
${row('Released', esc(longDate(r.date)))}
${row('Installer size', arm64 ? `${fileSize(x64.size)} (ARM: ${fileSize(arm64.size)})` : fileSize(x64.size))}
${row('Works on', esc(windowsName))}
${row('Intel and AMD', 'Yes, 64-bit')}
${row('ARM', arm64 ? 'Yes, with its own installer' : 'Not supported')}
${row('Signed by its publisher', signed ? 'Yes' : 'Not signed')}
${count === null ? '' : row('Downloads', count.toLocaleString('en-US'))}
</dl>`;
}

export const downloadPanel = (releases, repo, d) => only('mac', macPanel(releases, repo, d), 'div') + only('windows', windowsPanel(releases, repo), 'div');

function macSteps(r) {
  const start = `<li><strong>Open the download.</strong> Double-click <em>${esc(r?.file.name ?? 'DeskMate.dmg')}</em> in your Downloads folder.</li>
<li><strong>Drag DeskMate onto Applications.</strong> Both are in the window that opens.</li>`;
  const end = `<li><strong>Meet your companion.</strong> The control panel opens and a character drops onto your desktop.</li>`;
  if (r?.notarized) return `<ol class="steps">${start}<li><strong>Open DeskMate</strong> from your Applications folder.</li>${end}</ol>`;
  return `<ol class="steps">${start}
<li><strong>Open DeskMate once.</strong> Your Mac says it can’t verify the app. Click <em>Done</em>, not <em>Move to Trash</em>.</li>
<li><strong>Allow it.</strong> Open <em>System Settings › Privacy &amp; Security</em>, scroll down to Security and click <em>Open Anyway</em> next to DeskMate. Confirm with your password or Touch ID.</li>
${end}</ol>
<div class="note"><h3>Why does macOS stop it?</h3><p>Apple checks apps from developers in its paid programme. DeskMate isn’t in it yet, so its downloads are not notarized and macOS asks you to decide. You do this once per version. Only continue if you downloaded DeskMate from this website, and compare the checksum below if you want to be sure. <a href="https://support.apple.com/en-us/102445" rel="noopener">Apple’s explanation</a></p></div>`;
}

function windowsSteps(r) {
  const start = `<li><strong>Open the download.</strong> Double-click <em>${esc(r?.windows.x64.name ?? 'DeskMate-x64.exe')}</em> in your Downloads folder. On a PC with an ARM processor, use the ARM file.</li>`;
  const end = `<li><strong>Follow the installer.</strong> It installs DeskMate only for you and doesn’t ask for an administrator password.</li>
<li><strong>Meet your companion.</strong> The control panel opens and a character drops onto your desktop.</li>`;
  if (r?.windows.signed) return `<ol class="steps">${start}${end}</ol>`;
  return `<ol class="steps">${start}
<li><strong>Allow it.</strong> Windows shows <em>Windows protected your PC</em>. Click <em>More info</em>, then <em>Run anyway</em>. Your browser may ask before that whether to keep the file.</li>
${end}</ol>
<div class="note"><h3>Why does Windows stop it?</h3><p>Microsoft Defender SmartScreen warns about files from publishers it doesn’t know. A certificate that names the publisher costs money every year, and DeskMate doesn’t have one yet. Only continue if you downloaded DeskMate from this website, and compare the checksum below if you want to be sure.</p><p>If <em>Smart App Control</em> is on in Windows 11, it blocks apps like this without a way to allow one of them. DeskMate then can’t be installed. We don’t recommend switching that protection off for it.</p></div>`;
}

export const installSteps = (releases) => only('mac', macSteps(newest(releases, 'mac')), 'div') + only('windows', windowsSteps(newest(releases, 'windows')), 'div');

export function checksum(releases) {
  const sum = (f, id) => (f?.sha256 ? `<p>The SHA-256 checksum of ${esc(f.name)} is:</p>
<p class="sum"><code id="${id}">${esc(f.sha256)}</code><button type="button" class="btn small" data-copy="${id}">Copy</button></p>` : '');
  const none = '<p>The checksum appears here with each release.</p>';
  const m = newest(releases, 'mac'), w = newest(releases, 'windows')?.windows;
  const mac = sum(m?.file, 'sum'), windows = sum(w?.x64, 'sum-x64') + sum(w?.arm64, 'sum-arm64');
  return only('mac', mac ? `${mac}<p>To compare it, open Terminal and run:</p>
<pre><code>shasum -a 256 ~/Downloads/${esc(m.file.name)}</code></pre>` : none, 'div') + only('windows', windows ? `${windows}<p>To compare it, open Terminal or PowerShell and run:</p>
<pre><code>Get-FileHash ~\\Downloads\\${esc(w.x64.name)}</code></pre>` : none, 'div');
}

export function latestNotes(releases) {
  const r = releases?.[0];
  if (!r) return '<p>Release notes appear here with the first version.</p>';
  return `<h3>${esc(r.version)} <small>${esc(longDate(r.date))}</small></h3>${notesHTML(r.notes)}<p><a href="${esc(r.page)}" rel="noopener">View on GitHub</a></p>`;
}

/** Every version with everything that changed. */
export function history(releases) {
  if (!releases?.length) return '<p>Release notes appear here with each version.</p>';
  return releases.map((r) => `<article class="version"><h2>${esc(r.version)} <small>${esc(longDate(r.date))} · ${[r.file && 'macOS', r.windows && 'Windows'].filter(Boolean).join(' and ')}</small></h2>${notesHTML(r.notes)}<p><a href="${esc(r.page)}" rel="noopener">View on GitHub</a></p></article>`).join('');
}

/** Versions before the last security fix stay in the list, but are no longer offered for download. */
export function previous(releases, oldest = '0') {
  const old = (releases ?? []).slice(1);
  if (!old.length) return '<p>There are no earlier versions yet.</p>';
  return old.map((r) => {
    const files = [[r.file, 'mac'], [r.windows?.x64, 'windows'], [r.windows?.arm64, 'windows']].filter(([f]) => f);
    const count = files.reduce((n, [f]) => (f.downloads === null ? n : (n ?? 0) + f.downloads), null);
    return `<details class="old"><summary><strong>${esc(r.version)}</strong> <span>${esc(longDate(r.date))}</span>${count === null ? '' : ` <span>${plural(count)}</span>`}</summary>
<div>${notesHTML(r.notes)}${compareVersions(r.version, oldest) < 0 ? '<p>This version is no longer offered, because newer ones fix security problems.</p>'
      : files.map(([f, os]) => only(os, `<p><a href="${esc(f.url)}">Download ${esc(f.name)}</a> (${fileSize(f.size)})</p>${f.sha256 ? `<p class="hash">SHA-256 <code>${esc(f.sha256)}</code></p>` : ''}`, 'div')).join('')}</div></details>`;
  }).join('');
}

/** Fills every [data-release] slot. */
export const slots = {
  hero: (r, repo, d) => heroMeta(r, d),
  cta: (r) => cta(r),
  soon: (r) => soon(r),
  available: (r) => available(r),
  panel: (r, repo, d) => downloadPanel(r, repo, d),
  install: (r) => installSteps(r),
  checksum: (r) => checksum(r),
  notes: (r) => latestNotes(r),
  history: (r) => history(r),
  previous: (r, repo, d) => previous(r, d.oldestSafeVersion),
};
