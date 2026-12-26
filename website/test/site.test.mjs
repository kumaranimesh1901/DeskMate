// Checks the built website. Run `npm run build` first.
import assert from 'node:assert/strict';
import { existsSync, readFileSync, readdirSync, statSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import test from 'node:test';

const dist = join(dirname(fileURLToPath(import.meta.url)), '../dist');
const all = (d) => readdirSync(d).flatMap((f) => (statSync(join(d, f)).isDirectory() ? all(join(d, f)) : [join(d, f)]));
const pages = all(dist).filter((f) => f.endsWith('.html')).map((f) => [f.slice(dist.length), readFileSync(f, 'utf8')]);

test('all pages exist', () => {
  for (const p of ['', 'features/', 'characters/', 'create/', 'download/', 'docs/', 'faq/', 'about/', 'privacy/', 'terms/', 'security/', 'release-notes/']) assert.ok(existsSync(join(dist, p, 'index.html')), p);
});
for (const [name, html] of pages) {
  test(`${name}: links, files and anchors exist`, () => {
    for (const [, link] of html.matchAll(/(?:href|src)="(\/[^"]*|#[^"]*)"/g)) {
      const [path, id] = link.split('#'), file = path ? join(dist, path.endsWith('/') ? `${path}index.html` : path) : join(dist, name);
      assert.ok(existsSync(file), link);
      if (id) assert.ok(readFileSync(file, 'utf8').includes(`id="${id}"`), link);
    }
  });
  test(`${name}: title, description, one h1, and nothing the security policy blocks`, () => {
    assert.match(html, /<title>[^<]{5,70}<\/title>/); assert.match(html, /name="description" content="[^"]{20,200}"/);
    assert.equal(html.match(/<h1/g).length, 1);
    assert.doesNotMatch(html, / style="| on[a-z]+="|<style/);
    for (const [img] of html.matchAll(/<img [^>]*>/g)) assert.match(img, / alt="/);
  });
}
test('security headers are complete and allow no inline or foreign code', () => {
  const h = readFileSync(join(dist, '_headers'), 'utf8').split('\n/assets')[0], csp = /Content-Security-Policy: (.*)/.exec(h)[1];
  for (const part of ["default-src 'none'", "script-src 'self'", "style-src 'self'", "base-uri 'none'", "form-action 'none'", "frame-ancestors 'none'"]) assert.ok(csp.split('; ').includes(part), part);
  assert.doesNotMatch(csp, /unsafe-|\*/);
  assert.match(h, /Strict-Transport-Security: max-age=(\d{8,})/); assert.match(h, /X-Content-Type-Options: nosniff/); assert.match(h, /X-Frame-Options: DENY/); assert.match(h, /Referrer-Policy: strict-origin/);
});
for (const [name, html] of pages) test(`${name}: outside links use https`, () => assert.doesNotMatch(html, /(?:href|src)="(?:http:|\/\/|javascript:|data:)/));
test('no keys or tokens in the published files', () => {
  for (const f of all(dist).filter((x) => /\.(html|js|json|txt|css)$/.test(x))) assert.doesNotMatch(readFileSync(f, 'utf8'), /sk-ant-|sk-proj-|ghp_|github_pat_|gho_|BEGIN [A-Z ]*PRIVATE KEY/, f);
});
test('sitemap lists the pages when the address is known', { skip: !existsSync(join(dist, 'sitemap.xml')) }, () => assert.equal(readFileSync(join(dist, 'sitemap.xml'), 'utf8').match(/<loc>/g).length, 12));
