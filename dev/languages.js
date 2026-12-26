// Writes src/manager/languages.tsv: names of all catalogue languages in Russian, English and Hebrew.
const fs = require('fs'), root = require('path').resolve(__dirname, '..');
const codes = new Set(JSON.parse(fs.readFileSync(root + '/devdata/engine/voices.json', 'utf8')).map(p => p.id.split('-')).map(([l, r]) => l.toLowerCase() + '-' + r.toUpperCase()));
const names = ['ru', 'en', 'he'].map(l => new Intl.DisplayNames([l], { type: 'language' }));
const nice = s => s.replace(/ \[[^\]]*\]| SAR China/g, '').replace(/^\p{L}/u, c => c.toUpperCase());
fs.writeFileSync(root + '/src/manager/languages.tsv', [...codes].sort().map(c => [c, ...names.map(n => nice(n.of(c)))].join('\t')).join('\n') + '\n');
