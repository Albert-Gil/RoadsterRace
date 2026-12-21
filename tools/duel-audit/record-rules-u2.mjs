// NET-02.2c: records the C# Rules vectors into fixtures/net/rules-u2 under the Q146 twin, or checks the stored ones.
// Usage (re-record after any rules, compiler, contact, computer or track version change, after corpus-u2 and solo-u2):
//   node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/duel-audit/record-rules-u2.mjs [--write]
// Without --write it regenerates and compares; a difference exits 1.
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { parseArgs } from 'node:util';
import { gunzipSync, gzipSync } from 'node:zlib';
import { runDeterministicTask } from '../determinism/harness.ts';

const { values } = parseArgs({ options: { write: { type: 'boolean' } } });
const directory = new URL('../../fixtures/net/rules-u2/', import.meta.url);
const { result } = await runDeterministicTask(new URL('./record-rules-u2.ts', import.meta.url));
if (values.write) mkdirSync(directory, { recursive: true });
let changed = false;
for (const [name, vectors] of Object.entries(result)) {
  const file = new URL(`${name}.json.gz`, directory), text = JSON.stringify(vectors);
  if (values.write) writeFileSync(file, gzipSync(text, { level: 9 }));
  const same = existsSync(file) && gunzipSync(readFileSync(file)).toString('utf8') === text;
  changed ||= !same;
  console.log(`${name}: ${text.length} bytes of JSON, ${existsSync(file) ? readFileSync(file).length : 0} stored, ${same ? 'matches' : 'DIFFERS'}`);
}
if (changed) process.exit(1);
