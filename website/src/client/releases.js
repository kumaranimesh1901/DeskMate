// Turns GitHub's release list into what the website shows.
// Used twice: by the build, to put the current release into the HTML, and by the browser, to refresh it.

export const esc = (s) => String(s ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);

/** Release facts the workflow writes into the notes as <!-- deskmate-release {...} --> */
function facts(body) {
  const m = /<!--\s*deskmate-release\s*(\{[\s\S]*?\})\s*-->/.exec(body ?? '');
  if (!m) return {};
  try { return JSON.parse(m[1]); } catch { return {}; }
}

/** Drops drafts, prereleases and releases without an installer, newest first. */
export function normalize(list, repo) {
  if (!Array.isArray(list)) return [];
  const home = `https://github.com/${repo}/releases/download/`.toLowerCase();
  return list.filter((r) => r && !r.draft && !r.prerelease).map((r) => {
    const f = facts(r.body);
    const dmg = (r.assets ?? []).find((a) => /\.dmg$/i.test(a.name) && String(a.browser_download_url).toLowerCase().startsWith(home));
    if (!dmg) return null;
    const digest = /^sha256:([0-9a-f]{64})$/i.exec(dmg.digest ?? '')?.[1] ?? (/^[0-9a-f]{64}$/i.test(f.sha256 ?? '') ? f.sha256 : null);
    return {
      version: String(r.tag_name).replace(/^v/, ''),
      date: r.published_at,
      page: `https://github.com/${repo}/releases/tag/${encodeURIComponent(r.tag_name)}`,
      notes: String(r.body ?? '').replace(/<!--[\s\S]*?-->/g, '').trim(),
      file: { name: dmg.name, url: dmg.browser_download_url, size: dmg.size, downloads: dmg.download_count ?? null, sha256: digest?.toLowerCase() ?? null },
      minimumMacOS: typeof f.minimumMacOS === 'string' ? f.minimumMacOS : null,
      architectures: Array.isArray(f.architectures) ? f.architectures.map(String) : null,
      notarized: f.notarized === true,
    };
  }).filter(Boolean).sort((a, b) => compareVersions(b.version, a.version));
}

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

const releasesPage = (repo) => `https://github.com/${repo}/releases`;

export function heroMeta(releases, d) {
  const r = releases?.[0];
  const os = osName(r?.minimumMacOS ?? d.minimumMacOS), cpu = chips(r?.architectures ?? d.architectures).line;
  return `${r ? `Version ${esc(r.version)} · ` : ''}Free · ${esc(os)} · ${esc(cpu)}`;
}

export function downloadPanel(releases, repo, d) {
  const r = releases?.[0];
  if (!r) {
    return releases === null && repo
      ? `<h2>Get the latest version</h2><p>The release details could not be loaded just now. The installer is on the GitHub release page.</p><p class="only-mac"><a class="btn primary" href="${esc(releasesPage(repo))}/latest">Open the release page</a></p>`
      : `<h2>The first version is almost here</h2><p>The installer has not been published yet. The download button will appear on this page as soon as it is out.</p>`;
  }
  const c = chips(r.architectures ?? d.architectures);
  const row = (k, v) => `<div><dt>${k}</dt><dd>${v}</dd></div>`;
  return `<h2>DeskMate ${esc(r.version)}</h2>
<p class="only-mac"><a class="btn primary big" href="${esc(r.file.url)}" data-download>Download for macOS</a></p>
<p class="mac-warning" data-min="${esc(r.minimumMacOS ?? d.minimumMacOS)}" data-archs="${esc((r.architectures ?? d.architectures).join(' '))}" hidden></p>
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

export function installSteps(releases) {
  const r = releases?.[0];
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

export function checksum(releases) {
  const r = releases?.[0];
  if (!r?.file.sha256) return '<p>The checksum appears here with each release.</p>';
  return `<p>The SHA-256 checksum of ${esc(r.file.name)} is:</p>
<p class="sum"><code id="sum">${esc(r.file.sha256)}</code><button type="button" class="btn small" data-copy="sum">Copy</button></p>
<p>To compare it, open Terminal and run:</p>
<pre><code>shasum -a 256 ~/Downloads/${esc(r.file.name)}</code></pre>`;
}

export function latestNotes(releases) {
  const r = releases?.[0];
  if (!r) return '<p>Release notes appear here with the first version.</p>';
  return `<h3>${esc(r.version)} <small>${esc(longDate(r.date))}</small></h3>${notesHTML(r.notes)}<p><a href="${esc(r.page)}" rel="noopener">View on GitHub</a></p>`;
}

/** Versions before the last security fix stay in the list, but are no longer offered for download. */
export function previous(releases, oldest = '0') {
  const old = (releases ?? []).slice(1);
  if (!old.length) return '<p>There are no earlier versions yet.</p>';
  return old.map((r) => `<details class="old"><summary><strong>${esc(r.version)}</strong> <span>${esc(longDate(r.date))}</span> <span>${fileSize(r.file.size)}</span>${r.file.downloads === null ? '' : ` <span>${plural(r.file.downloads)}</span>`}</summary>
<div>${notesHTML(r.notes)}${compareVersions(r.version, oldest) < 0 ? '<p>This version is no longer offered, because newer ones fix security problems.</p>' : `<p class="only-mac"><a href="${esc(r.file.url)}">Download ${esc(r.file.name)} (${esc(r.version)})</a></p>`}${r.file.sha256 ? `<p class="hash">SHA-256 <code>${esc(r.file.sha256)}</code></p>` : ''}</div></details>`).join('');
}

/** Fills every [data-release] slot. */
export const slots = {
  hero: (r, repo, d) => heroMeta(r, d),
  panel: (r, repo, d) => downloadPanel(r, repo, d),
  install: (r) => installSteps(r),
  checksum: (r) => checksum(r),
  notes: (r) => latestNotes(r),
  previous: (r, repo, d) => previous(r, d.oldestSafeVersion),
};
