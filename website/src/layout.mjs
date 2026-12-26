import { esc, windowsName } from './client/releases.js';

export const nav = [
  ['/features/', 'Features'], ['/characters/', 'Characters'], ['/create/', 'Create Your Character'], ['/docs/', 'Documentation'], ['/faq/', 'FAQ'], ['/about/', 'About'],
];

/** A character that plays one animation. The still picture shows until, or instead of, the animation. */
export const sprite = (char, clip, alt = '') => `<span class="sprite"><img src="/img/still-${char}.webp" width="300" height="290" alt="${esc(alt)}" loading="lazy" decoding="async"><canvas data-char="${char}" data-clip="${clip}" width="300" height="290" aria-hidden="true"></canvas></span>`;

/** Vanishes by itself with the first Windows release. */
export const soonNote = (slot) => `<p class="soon" data-release="soon">${slot('soon')}</p>`;
const more = [['/release-notes/', 'Release Notes'], ['/security/', 'Security'], ['/privacy/', 'Privacy Policy'], ['/terms/', 'Terms of Service']];

export function layout(page, body, site) {
  const { path, title, description } = page, url = site.url ? site.url + path : null, cur = (h) => (h === path ? ' aria-current="page"' : '');
  const links = nav.map(([h, t]) => `<a href="${h}"${cur(h)}>${t}</a>`).join('');
  const full = path === '/' ? 'DeskMate: a little companion for your desktop' : `${title} · DeskMate`;
  const app = {
    '@context': 'https://schema.org', '@type': 'SoftwareApplication', name: 'DeskMate', applicationCategory: 'EntertainmentApplication', operatingSystem: `macOS ${site.defaults.minimumMacOS} or later${site.releases?.some((r) => r.windows) ? `, ${windowsName}` : ''}`,
    description, offers: { '@type': 'Offer', price: '0', priceCurrency: 'USD' }, ...(site.url && { url: `${site.url}/`, image: `${site.url}/img/og.jpg` }), ...(site.releases?.[0] && { softwareVersion: site.releases[0].version }),
  };
  return `<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>${esc(full)}</title>
<meta name="description" content="${esc(description)}">
<meta name="theme-color" content="#130e33">
${page.noindex ? '<meta name="robots" content="noindex">' : ''}${url && !page.noindex ? `<link rel="canonical" href="${url}">` : ''}
<meta property="og:type" content="website"><meta property="og:site_name" content="DeskMate">
<meta property="og:title" content="${esc(full)}"><meta property="og:description" content="${esc(description)}">
${url ? `<meta property="og:url" content="${url}"><meta property="og:image" content="${site.url}/img/og.jpg"><meta property="og:image:width" content="1200"><meta property="og:image:height" content="630"><meta property="og:image:alt" content="Six small characters standing on a purple and blue desktop"><meta name="twitter:card" content="summary_large_image">` : ''}
<link rel="icon" href="/img/icon-64.png" type="image/png"><link rel="apple-touch-icon" href="/img/icon-180.png">
<link rel="preload" href="/fonts/gabarito.woff2" as="font" type="font/woff2" crossorigin>
<link rel="stylesheet" href="${site.assets}/style.css">
<script src="${site.assets}/os.js"></script>
<script type="module" src="${site.assets}/main.js"></script>
${path === '/' ? `<script type="application/ld+json">${JSON.stringify(app).replace(/</g, '\\u003c')}</script>` : ''}
</head>
<body>
<a class="skip" href="#main">Skip to content</a>
<header class="bar"><div class="wrap">
<a class="brand" href="/"><img src="/img/icon-64.png" width="34" height="34" alt="">DeskMate</a>
<nav class="links" aria-label="Main">${links}</nav>
<a class="btn primary small" href="/download/"${cur('/download/')}>Download</a>
<details class="menu"><summary>Menu</summary><nav aria-label="Menu">${links}</nav></details>
</div></header>
<main id="main">${body}</main>
<footer><div class="wrap">
<div><p>DeskMate is a free app for your desktop.<br>Its six characters are original designs.</p><p><button type="button" data-motion-toggle hidden>Pause</button></p></div>
<nav aria-label="Footer"><a href="/">Home</a>${links}<a href="/download/">Download</a>${more.map(([h, t]) => `<a href="${h}"${cur(h)}>${t}</a>`).join('')}${site.repo ? `<a href="https://github.com/${esc(site.repo)}" rel="noopener">Source code</a>` : ''}</nav>
</div></footer>
</body>
</html>
`;
}
