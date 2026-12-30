/* Independent cross-check: the repository's second recognition engine, with
   Swift's tie-break (no template-score key, ordinal name comparison). */
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const html = fs.readFileSync(path.join(__dirname, '../index.html'), 'utf8');
const source = html.match(/<script id="chord-core">([\s\S]*?)<\/script>/)[1]
  .replace('if (a.templateScore !== b.templateScore) return b.templateScore - a.templateScore;', '')
  .replace('return a.name.localeCompare(b.name);', 'return a.name < b.name ? -1 : a.name > b.name ? 1 : 0;');
const sandbox = {};
vm.runInNewContext(source, sandbox);
const lines = fs.readFileSync(0, 'utf8').trim().split(/\r?\n/);
let failures = 0;
for (const line of lines) {
  const [input, ...actual] = line.split('|');
  const result = sandbox.ChordCore.recognizeMidi(input.split(',').map(Number), {showNo5:false,maxCandidates:8});
  const expected = [result.name, ...result.candidates.map(c=>c.name)];
  if (actual.join('|') !== expected.join('|')) {
    if (++failures <= 5) console.log(input, expected, actual);
  }
}
console.log('Pitch sets and bass choices:', lines.length, 'differences:', failures);
if (lines.length !== 24576 || failures) process.exitCode = 1;
