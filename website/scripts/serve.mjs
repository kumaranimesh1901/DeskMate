// Shows dist/ at http://localhost:8788 with the headers from _headers, as Cloudflare Pages does.
import { createServer } from 'node:http';
import { readFile } from 'node:fs/promises';
import { dirname, extname, join, normalize } from 'node:path';
import { fileURLToPath } from 'node:url';

const dist = join(dirname(fileURLToPath(import.meta.url)), '../dist'), port = Number(process.env.PORT) || 8788;
const types = { '.html': 'text/html; charset=utf-8', '.css': 'text/css', '.js': 'text/javascript', '.json': 'application/json', '.svg': 'image/svg+xml', '.png': 'image/png', '.jpg': 'image/jpeg', '.webp': 'image/webp', '.woff2': 'font/woff2', '.xml': 'application/xml', '.txt': 'text/plain' };
const rules = [];
for (const line of (await readFile(join(dist, '_headers'), 'utf8')).split('\n')) {
  if (/^\//.test(line)) rules.push({ match: new RegExp(`^${line.trim().replace(/[\\^$.|?+()[\]{}]/g, '\\$&').replaceAll('*', '.*')}$`), headers: [] });
  else if (/^\s+\S/.test(line)) { const i = line.indexOf(':'); rules.at(-1).headers.push([line.slice(0, i).trim(), line.slice(i + 1).trim()]); }
}
createServer(async (req, res) => {
  const path = decodeURIComponent(new URL(req.url, 'http://x').pathname), file = normalize(path.endsWith('/') ? `${path}index.html` : path);
  for (const r of rules) if (r.match.test(path)) r.headers.forEach(([k, v]) => { if (k !== 'Strict-Transport-Security') res.setHeader(k, v.replace('; upgrade-insecure-requests', '')); });
  try { const data = await readFile(join(dist, file)); res.setHeader('Content-Type', types[extname(file)] ?? 'application/octet-stream'); res.end(data); }
  catch { res.statusCode = 404; res.setHeader('Content-Type', types['.html']); res.end(await readFile(join(dist, '404.html'))); }
}).listen(port, '127.0.0.1', () => console.log(`http://localhost:${port}`));
