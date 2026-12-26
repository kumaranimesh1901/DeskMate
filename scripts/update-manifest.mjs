// Writes update.json, which tells the Windows app about the newest version. The release workflow signs the result.
//   node scripts/update-manifest.mjs <version> <folder with DeskMate-<version>-x64.exe and -arm64.exe> > update.json
import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';

const [version, folder] = process.argv.slice(2);
if (!/^\d+\.\d+\.\d+$/.test(version ?? '') || !folder) { console.error('Usage: update-manifest.mjs <version> <folder>'); process.exit(1); }
const windows = Object.fromEntries(['x64', 'arm64'].map((arch) => {
  const name = `DeskMate-${version}-${arch}.exe`, data = readFileSync(join(folder, name));
  return [arch, { name, size: data.length, sha256: createHash('sha256').update(data).digest('hex') }];
}));
// The app shows plain text.
const notes = readFileSync(new URL(`../release-notes/${version}.md`, import.meta.url), 'utf8').replace(/<!--[\s\S]*?-->/g, '').replace(/^#+\s*/gm, '').replace(/\*\*|`/g, '').replace(/^- /gm, '• ').trim();
process.stdout.write(`${JSON.stringify({ version, published: new Date().toISOString().slice(0, 10), minimumWindows: '10.0.17763', notes, windows }, null, 2)}\n`);
