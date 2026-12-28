// The pronunciation dictionary: replacing, and finding the way back to the original text.
const assert = require('assert'), fs = require('fs'), os = require('os'), path = require('path');
const { compile, apply, Dictionary } = require('../src/server/dictionary.js');
const E = (from, to, more) => ({ from, to, word: true, case: false, ...more });
const go = (text, ...e) => { const r = apply(text, compile(e)); return r ? r.text : null; };
assert.equal(go('Открой NVDA.', E('nvda', 'эн ви ди эй')), 'Открой эн ви ди эй.');
assert.equal(go('NVDAx xNVDA', E('NVDA', '?')), null);
assert.equal(go('NVDAx', E('NVDA', 'n', { word: false })), 'nx');
assert.equal(go('IT it', E('IT', 'ай ти', { case: true })), 'ай ти it');
assert.equal(go('C++ и .NET, 1.5', E('C++', 'си плюс плюс'), E('.NET', 'дот нет')), 'си плюс плюс и дот нет, 1.5');
assert.equal(go('New  York', E('New York', 'Нью-Йорк')), 'Нью-Йорк');                 // any space
assert.equal(go('a b', E('a', 'b'), E('b', 'a')), 'b a');                              // no replacing of replacements
assert.equal(go('big apple', E('big', '1'), E('big apple', '2')), '2');                // the longest wins
assert.equal(go('замок', E('замок', 'замо\u0301к')), 'замо\u0301к');
assert.equal(go('שלום עולם', E('עולם', 'x')), 'שלום x');
assert.equal(go('a$b $1', E('$1', '$& $1')), 'a$b $& $1');                             // signs of patterns are plain signs
assert.equal(go('лишнее слово', E('лишнее', '')), ' слово');
assert.equal(go('abc', E('', 'x'), { from: 5 }, null, E('q', 'x')), null);
{
  const text = 'Да, NVDA и NVDA тут.', r = apply(text, compile([E('NVDA', 'эн ви ди эй')]));
  const word = w => { const at = r.text.lastIndexOf(w), [s, n] = r.source(at, w.length); return s + ':' + text.substr(s, n); };
  assert.equal(word('Да'), '0:Да'); assert.equal(word(' и '), '8: и '); assert.equal(word('ви'), '11:NVDA'); assert.equal(word('тут'), '16:тут');
  assert.deepEqual(r.source(r.text.indexOf('ди эй и'), 7), [4, 6]);                    // across the border
  let last = 0; for (let i = 0; i < r.text.length; i++) { const [s] = r.source(i, 1); assert(s >= last); last = s; }
}
{
  const f = path.join(fs.mkdtempSync(path.join(os.tmpdir(), 'dict')), 'd.json'), d = new Dictionary(f), put = (x, n) => { fs.writeFileSync(f, x); fs.utimesSync(f, n, n); };
  assert.equal(d.apply('a'), null); put('\ufeff' + JSON.stringify({ entries: [E('a', 'b')] }), 1); assert.equal(d.apply('a').text, 'b');
  put('{"entr', 2); assert.equal(d.apply('a').text, 'b'); put('{"entries": []}', 3); assert.equal(d.apply('a'), null);
  put(JSON.stringify({ entries: [E('a', 'c')] }), 4); assert.equal(d.apply('a').text, 'c'); fs.unlinkSync(f); assert.equal(d.apply('a'), null);
}
const many = compile(Array.from({ length: 1000 }, (_, i) => E('слово' + i, 'x'))), t = 'слово7 и ещё немного текста '.repeat(9), t0 = performance.now();
for (let i = 0; i < 20; i++) apply(t, many);
console.log('dictionary ok; 1000 entries on a paragraph:', ((performance.now() - t0) / 20).toFixed(1), 'ms');
