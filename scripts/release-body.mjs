// Writes the text of a GitHub release: the notes, plus the facts the website shows.
//   node scripts/release-body.mjs <version> <dmg> <notarized: true|false> <minimum macOS> <arch,arch>
import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { basename } from 'node:path';

const [version, dmg, notarized, minimumMacOS, archs] = process.argv.slice(2);
if (!archs || !['true', 'false'].includes(notarized)) { console.error('Usage: release-body.mjs <version> <dmg> <true|false> <minimum macOS> <archs>'); process.exit(1); }
const sha256 = createHash('sha256').update(readFileSync(dmg)).digest('hex');
const facts = { minimumMacOS, architectures: archs.split(','), notarized: notarized === 'true', sha256 };
process.stdout.write(`${readFileSync(new URL(`../release-notes/${version}.md`, import.meta.url), 'utf8').trim()}

<!-- For readers on GitHub. The website shows this in its own way. -->
<!-- deskmate-release ${JSON.stringify(facts)} -->
<!-- ${basename(dmg)} -->
`);
