// Builds the website into dist/. Needs only Node.
import { createHash } from 'node:crypto';
import { cp, mkdir, readFile, readdir, rm, writeFile } from 'node:fs/promises';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { layout } from '../src/layout.mjs';
import { normalize, slots } from '../src/client/releases.js';
import { cast } from '../src/client/cast.js';

const here = join(dirname(fileURLToPath(import.meta.url)), '..'), dist = join(here, 'dist'), art = join(here, '../app/Resources');
const config = JSON.parse(await readFile(join(here, 'site.config.json'), 'utf8')), env = process.env;

const repo = env.GITHUB_REPOSITORY || config.repo || '';
if (repo && !/^[\w.-]+\/[\w.-]+$/.test(repo)) throw new Error('repo has to look like owner/name');
/** SITE_URL is for a custom domain. Otherwise Cloudflare tells the address: https://<build>.<project>.pages.dev */
function siteUrl() {
  const own = env.SITE_URL || config.siteUrl;
  if (own) return own.replace(/\/+$/, '');
  const m = /^https:\/\/[^.]+\.([^.]+\.pages\.dev)$/.exec(env.CF_PAGES_URL ?? '');
  return m ? `https://${m[1]}` : '';
}
async function loadReleases() {
  if (env.RELEASES_FILE) return normalize(JSON.parse(await readFile(env.RELEASES_FILE, 'utf8')), repo);
  if (!repo) return [];
  try {
    const res = await fetch(`https://api.github.com/repos/${repo}/releases?per_page=50`, { headers: { Accept: 'application/vnd.github+json', 'User-Agent': 'website-build', ...(env.GITHUB_TOKEN && { Authorization: `Bearer ${env.GITHUB_TOKEN}` }) } });
    if (!res.ok) throw new Error(`GitHub answered ${res.status}`);
    return normalize(await res.json(), repo);
  } catch (e) {
    console.warn(`Releases could not be loaded (${e.message}). Visitors' browsers will ask GitHub themselves.`);
    return null;
  }
}

await rm(dist, { recursive: true, force: true });
await mkdir(dist);
await cp(join(here, 'public'), dist, { recursive: true });

// ---- Code and artwork. The sprite sheets come straight from the app. ----
const client = {};
for (const f of await readdir(join(here, 'src/client'))) client[f] = await readFile(join(here, 'src/client', f), 'utf8');
// os.js has to run before the page appears, so it becomes one classic script instead of a module.
client['os.js'] = `(() => {\n${client['platform.js'].replace(/^export /gm, '')}\n${client['os.js'].replace(/^import .*$/gm, '')}\ndocument.documentElement.classList.add('js');\n})();\n`;

const copies = [], order = (i) => [i.width, i.height, i.columns, i.frames, i.fps, +i.loop, Math.round(i.anchorX), Math.round(i.anchorY)];
async function take(root, folder, target, wanted) {
  const all = JSON.parse(await readFile(join(art, root, folder, 'clips.json'), 'utf8')), out = {};
  for (const c of wanted) {
    if (!all[c]) throw new Error(`${folder} has no ${c} animation`);
    out[c] = order(all[c]);
    for (const s of ['', '.mask', '.back']) {
      const from = join(art, root, folder, `${c}${s}.webp`);
      try { copies.push([`${target}/${folder}/${c}${s}.webp`, await readFile(from)]); } catch (e) { if (!s || e.code !== 'ENOENT') throw e; }
    }
  }
  return out;
}
const common = ['idle', 'look', 'walk', 'sit_down', 'sit', 'lie_down', 'sleep', 'dance', 'jump', 'wave', 'interact', 'dragged', 'fall', 'land'], sheets = {}, wardrobe = {};
for (const [id, c] of Object.entries(cast)) sheets[id] = await take('Characters', id, 'sprites', [...new Set([...common, c.favourite])]);
for (const d of await readdir(join(art, 'Wardrobe'))) wardrobe[d] = await take('Wardrobe', d, 'wardrobe', ['idle', 'walk', 'dance', 'wave']);
client['clips.js'] = `export default ${JSON.stringify(sheets)};\n`;
client['wardrobe-clips.js'] = `export default ${JSON.stringify(wardrobe)};\n`;

// The folder name changes with its content, so browsers can keep it forever.
const hash = createHash('sha256');
for (const [name, data] of [...Object.entries(client).sort(), ...copies.sort((a, b) => (a[0] < b[0] ? -1 : 1))]) hash.update(name).update(data);
const assets = `/assets/${hash.digest('hex').slice(0, 10)}`;
for (const [name, data] of [...Object.entries(client), ...copies]) {
  const to = join(dist, assets, name);
  await mkdir(dirname(to), { recursive: true });
  await writeFile(to, data);
}

// ---- Pages ----
const releases = await loadReleases();
const site = { repo, url: siteUrl(), assets, releases, defaults: config.defaults, privacyDate: config.privacyDate, termsDate: config.termsDate };
const slot = (name) => slots[name](releases, repo, config.defaults);
const listed = [];
for (const f of (await readdir(join(here, 'src/pages'))).sort()) {
  const { page, body } = await import(`../src/pages/${f}`);
  const file = page.path.endsWith('.html') ? page.path : `${page.path}index.html`;
  await mkdir(dirname(join(dist, file)), { recursive: true });
  await writeFile(join(dist, file), layout(page, body({ slot, site }), site));
  if (!page.noindex) listed.push(page.path);
}

await writeFile(join(dist, 'releases.json'), JSON.stringify({ repo, defaults: config.defaults, releases }));
await writeFile(join(dist, 'robots.txt'), `User-agent: *\nAllow: /\n${site.url ? `Sitemap: ${site.url}/sitemap.xml\n` : ''}`);
if (site.url) await writeFile(join(dist, 'sitemap.xml'), `<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n${listed.sort().map((p) => `<url><loc>${site.url}${p}</loc></url>`).join('\n')}\n</urlset>\n`);
else console.warn('No site address known: canonical links, share images and sitemap.xml are left out. Set SITE_URL, or build on Cloudflare Pages.');

console.log(`Built ${listed.length + 1} pages. Repository: ${repo || 'none'}. Address: ${site.url || 'unknown'}. Release: ${releases === null ? 'unknown' : releases[0]?.version ?? 'none yet'}.`);
