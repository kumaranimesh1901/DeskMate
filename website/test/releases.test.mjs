import assert from 'node:assert/strict';
import test from 'node:test';
import { available, checksum, compareVersions, cta, downloadPanel, heroMeta, history, installSteps, normalize, soon, notesHTML, previous, slots } from '../src/client/releases.js';

const repo = 'someone/DeskMate', sha = 'a'.repeat(64), d = { minimumMacOS: '14.0', architectures: ['arm64'] };
const release = (v, o = {}, asset = {}) => ({
  tag_name: `v${v}`, draft: false, prerelease: false, published_at: '2026-12-27T10:00:00Z', body: `Hello\n<!-- deskmate-release {"minimumMacOS":"15.0","architectures":["arm64"],"notarized":false,"sha256":"${sha}"} -->`,
  assets: [{ name: `DeskMate-${v}.dmg.sha256`, browser_download_url: 'x' }, { name: `DeskMate-${v}.dmg`, size: 24e6, download_count: 7, browser_download_url: `https://github.com/${repo}/releases/download/v${v}/DeskMate-${v}.dmg`, ...asset }], ...o,
});

test('the newest stable release with an installer wins', () => {
  const list = normalize([release('1.2.0'), release('1.10.0'), release('2.0.0', { prerelease: true }), release('3.0.0', { draft: true }), release('4.0.0', { assets: [] })], repo);
  assert.deepEqual(list.map((r) => r.version), ['1.10.0', '1.2.0']);
  assert.ok(compareVersions('1.0.0', '1.0') === 0);
});
test('reads the facts and hides them from the notes', () => {
  const [r] = normalize([release('1.0.0')], repo);
  assert.equal(r.minimumMacOS, '15.0'); assert.equal(r.notarized, false); assert.equal(r.file.sha256, sha); assert.equal(r.notes, 'Hello');
});
test('GitHub’s own checksum goes before the one in the notes', () => {
  assert.equal(normalize([release('1.0.0', {}, { digest: `sha256:${'b'.repeat(64)}` })], repo)[0].file.sha256, 'b'.repeat(64));
});
test('an installer from elsewhere is not offered', () => assert.equal(normalize([release('1.0.0', {}, { browser_download_url: 'https://evil.example/DeskMate.dmg' })], repo).length, 0));

// ---- Windows ----
const exe = (v, a) => ({ name: `DeskMate-${v}-${a}.exe`, size: 82e6, download_count: 3, digest: `sha256:${(a === 'x64' ? 'c' : 'd').repeat(64)}`, browser_download_url: `https://github.com/${repo}/releases/download/v${v}/DeskMate-${v}-${a}.exe` });
const both = (v, body) => { const r = release(v, body && { body }); r.assets.push(exe(v, 'x64'), exe(v, 'arm64'), { name: 'update.json', browser_download_url: `https://github.com/${repo}/releases/download/v${v}/update.json` }); return r; };
const part = (html, os) => html.split(`<div data-for="${os}">`)[1].split('<div data-for=')[0];

test('before the first Windows release nothing pretends that there is one', () => {
  const list = normalize([release('1.0.0')], repo);
  assert.equal(list[0].windows, null); assert.match(soon(list), /isn’t out yet/); assert.match(available(list), /for macOS\. The Windows/); assert.doesNotMatch(cta(list), /Download for Windows/);
  assert.doesNotMatch(part(downloadPanel(list, repo, d), 'windows'), /<a /); assert.match(part(downloadPanel(list, repo, d), 'mac'), /DeskMate-1\.0\.0\.dmg/);
});
test('a release for both systems offers each its own files', () => {
  const list = normalize([both('1.1.0')], repo), html = part(downloadPanel(list, repo, d), 'windows');
  for (const t of ['DeskMate-1.1.0-x64.exe', 'DeskMate-1.1.0-arm64.exe', '82 MB', 'version 1809', 'Not signed']) assert.ok(html.includes(t), t);
  assert.doesNotMatch(html, /\.dmg/); assert.equal(soon(list), ''); assert.equal(available(list), 'DeskMate is currently available for macOS, and as a beta for Windows.'); assert.match(cta(list), /Download for Windows/);
  const sums = part(checksum(list), 'windows'); assert.ok(sums.includes('c'.repeat(64)) && sums.includes('d'.repeat(64))); assert.match(sums, /Get-FileHash/); assert.match(history(list), /macOS and Windows/);
});
test('each system keeps its own newest version', () => {
  const list = normalize([release('1.2.0'), both('1.1.0')], repo), html = downloadPanel(list, repo, d);
  assert.match(part(html, 'mac'), /1\.2\.0/); assert.match(part(html, 'windows'), /1\.1\.0/);
});
test('SmartScreen is explained only when it is needed', () => {
  assert.match(part(installSteps(normalize([both('1.1.0')], repo)), 'windows'), /Run anyway[\s\S]*Smart App Control/);
  assert.doesNotMatch(part(installSteps(normalize([both('1.1.0', '<!-- deskmate-release {"windows":{"signed":true}} -->')], repo)), 'windows'), /Run anyway/);
});
test('without a release there is no download button', () => {
  assert.doesNotMatch(downloadPanel([], repo, d), /<a /); assert.doesNotMatch(downloadPanel([], repo, d), /undefined|null/);
  assert.match(downloadPanel(null, repo, d), /releases\/latest/);
});
test('the panel shows this release’s own facts', () => {
  const html = downloadPanel(normalize([release('1.0.0')], repo), repo, d);
  for (const t of ['24 MB', 'macOS 15 or later', '27 December 2026', 'Not supported', 'Not notarized', 'DeskMate-1.0.0.dmg']) assert.ok(html.includes(t), t);
  assert.match(heroMeta([], d), /macOS 14 or later/);
});
test('Open Anyway is explained only when it is needed', () => {
  const [r] = normalize([release('1.0.0')], repo);
  assert.match(installSteps([r]), /Open Anyway/); assert.doesNotMatch(installSteps([{ ...r, notarized: true }]), /Open Anyway/);
});
test('release notes cannot inject HTML', () => {
  assert.equal(notesHTML('# A\n- **b** <img src=x onerror=y>'), '<h4>A</h4><ul><li><strong>b</strong> &lt;img src=x onerror=y&gt;</li></ul>');
});
test('versions before the last security fix are listed without a download', () => {
  const html = previous(normalize([release('1.0.0'), release('1.0.1'), release('1.1.0')], repo), '1.0.1');
  assert.doesNotMatch(html, /href="[^"]*DeskMate-1\.0\.0\.dmg/); assert.match(html, /no longer offered/); assert.match(html, /href="[^"]*DeskMate-1\.0\.1\.dmg/);
});
test('no field of a release can inject HTML', () => {
  const x = '"><img src=x onerror=y>', evil = release(`1.0.0${x}`, { body: `${x}\n<!-- deskmate-release ${JSON.stringify({ minimumMacOS: x, architectures: [x], sha256: x })} -->` },
    { name: `${x}.dmg`, browser_download_url: `https://github.com/${repo}/releases/download/v1/${x}.dmg`, digest: x });
  const list = normalize([evil, evil], repo);
  assert.equal(list.length, 2);
  for (const [name, slot] of Object.entries(slots)) assert.doesNotMatch(slot(list, repo, d), /<img/, name);
});
test('previous releases leave out the latest', () => {
  const html = previous(normalize([release('1.0.0'), release('1.1.0')], repo));
  assert.match(html, /DeskMate-1\.0\.0\.dmg/); assert.doesNotMatch(html, /1\.1\.0/);
});
