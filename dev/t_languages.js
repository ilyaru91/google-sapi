// Text division, then real speech in three languages. usage: node t_languages.js [folder with Russian, Hebrew and English voices]
const assert = require('assert'), { parse, byLanguage } = require('../src/server/languages.js');
const R = 'ru-ru-x-multi-seanet:dfc', H = 'he-il-x-multi-seanet:hea', E = 'en-au-x-multi-seanet:afh', all = `${R}|Cyrl=${R}|Hebr=${H}|Latn=${E}`;
const show = (t, spec = all) => { const p = byLanguage(t, parse(spec)); assert.equal(p.map(x => x.text).join(''), t); for (const x of p) assert.equal(t.substr(x.start, x.text.length), x.text); return p.map(x => x.voice[0] + (x.joined ? '+' : '') + ':' + x.text.trim()).join(' / '); };
const cases = [
  ['Привет, мир 2024.', 'r:Привет, мир 2024.'],
  ['Открой файл README и нажми OK.', 'r+:Открой файл / e+:README / r+:и нажми / e:OK.'],
  ['Windows 11 установлена', 'e+:Windows / r:11 установлена'],
  ['12 «Hello»', 'r+:12 « / e:Hello»'],
  ['Слово שָׁלוֹם значит «мир», hello.', 'r+:Слово / h+:שָׁלוֹם / r:значит «мир», / e:hello.'],
  ['PDF-файл', 'e+:PDF- / r:файл'],
  ['Cтол', 'r:Cтол'],                                  // the first letter is Latin
  ['Hello, world! OK?', 'e:Hello, world! OK?'],      // commas and stops stay with their phrase
  ['It is -3.5 now', 'e+:It is / r+:-3.5 / e:now'], ['at 12:30, ok', 'e+:at / r:12:30, / e:ok'],
  ['MP3 and 3.5km', 'e:MP3 and 3.5km'],              // digits inside a word belong to it
  ['up 50% today', 'e+:up / r+:50% / e:today'], ['a $5 & b', 'e+:a / r+:$5 & / e:b'], ['me@site.com', 'e+:me / r+:@ / e:site.com'],
  ['בשנת ב-2024 שלום', 'h+:בשנת ב- / r+:2024 / h:שלום'], ['hi 😀 hi', 'e+:hi / r+:😀 / e:hi'],
  ['it’s `ok`', 'e:it’s `ok`'], ['COVID ١٢', 'e:COVID ١٢'],
  ['123, 45!', 'r:123, 45!'], ['', 'r:'], ['Ωmega αβγ', 'e+:Ωmega / r:αβγ'],
];
for (const [t, want] of cases) assert.equal(show(t), want);
assert.equal(show('Привет hello', R), 'r:Привет hello');                             // switched off
assert.equal(show('שלום Привет', `${H}|Cyrl=${R}|Hebr=x:y|Nope=${E}|=|`), 'x+:שלום / r:Привет');
assert.equal(show('Привет 50% hello, 7 & мир', `${R}|Zsym=${H}|Cyrl=${R}|Hebr=${H}|Latn=${E}`), 'r+:Привет / h+:50% / e:hello, / h+:7 & / r:мир');   // another voice for signs
assert.equal(show('Привет 5', `${R}|Zsym=${E}`), 'r+:Привет / e:5'); assert.equal(show('5, ...', `${R}|Zsym=${E}`), 'e:5, ...');
const P = parse(`${R}*75|Zsym=${H}*0|Cyrl=${R}*75|Hebr=${H}*0|Latn=${E}`); assert.equal(P.main, R); assert.equal(P.signs, H); assert.equal(P.readers[0].voice, R);
assert(Math.abs(P.rates.get(R) - Math.sqrt(3)) < 1e-9); assert.equal(P.rates.get(H), 1 / 3); assert(!P.rates.has(E));
const J = 'j:a', Z = 'z:a';
assert.equal(show('漢字かな', `${R}|Jpan=${J}|Hani=${Z}`), 'j:漢字かな');
// Languages with the same letters. Until the recogniser is loaded, the first voice reads them.
const F = 'fr-fr-x-multi:f', G = 'de-de-x-multi:g', U = 'uk-ua-x-multi:u', two = `${R}|Cyrl=${R}|Latn=${E}|Latn=${F}|Latn=${G}|Cyrl=${U}|Hebr=${H}`;
const same = [
  ['The house is big. La maison est grande. Das Haus ist sehr groß.', 'e:The house is big. / f:La maison est grande. / d:Das Haus ist sehr groß.'],
  ['OK', 'e:OK'], ['Menu', 'e:Menu'], ['README.txt', 'e:README.txt'],
  ['Il habite à Paris. Marie. Elle est très contente.', 'f:Il habite à Paris. Marie. Elle est très contente.'],   // a name goes along
  ['Он прочитал книгу. Він учора прочитав цю книжку.', 'r:Он прочитал книгу. / u:Він учора прочитав цю книжку.'],
  ['Їжак', 'u:Їжак'], ['Объект', 'r:Объект'],
  ['Нажмите Enregistrer les modifications и ждите', 'r+:Нажмите / f+:Enregistrer les modifications / r:и ждите'],
  ['He looked at me and said quietly: «Je ne veux pas partir demain matin», then he left.', 'e+:He looked at me and said quietly: « / f:Je ne veux pas partir demain matin», / e:then he left.'],
];
assert.equal(show(same[0][0], two), 'e:' + same[0][0]);
const { prepare } = require('../src/server/detect.js');
let t0 = performance.now(); byLanguage('Привет hello שלום '.repeat(20000), parse(all)); console.log('division ok; 360 000 characters in', performance.now() - t0 | 0, 'ms');
prepare().then(() => {
  for (const [t, want] of same) assert.equal(show(t, two), want);
  t0 = performance.now(); byLanguage('The house is big. La maison est grande. '.repeat(9000), parse(two)); console.log('same letters ok; 360 000 characters in', performance.now() - t0 | 0, 'ms');
  if (process.argv[2]) live();
});
if (process.argv[2]) process.env.VOICES = process.argv[2];
const { start, connect } = require('./client.js'), { execFileSync } = require('child_process');
const wait = ms => new Promise(r => setTimeout(r, ms));
const quiet = r => { const b = Buffer.concat(r.pcm); let run = 0, worst = 0, begun = false; for (let i = 0; i + 1 < b.length; i += 2) { if (Math.abs(b.readInt16LE(i)) < 150) run++; else { if (begun) worst = Math.max(worst, run); begun = true; run = 0; } } return worst / 24 | 0; };
async function live() {
  const { p, name } = start(60), c = await connect(name);
  const mem = l => console.log('memory MB', l, execFileSync('powershell', ['-NoProfile', '-c', `[int]((Get-Process -Id ${p.pid}).WorkingSet64/1MB)`]).toString().trim());
  await c.speak(R, 'раз'); mem('one language'); let t = performance.now(); c.warm(all); await wait(100);
  await c.speak(E, 'one'); await c.speak(H, 'שלום'); console.log('two more languages loaded in', performance.now() - t | 0, 'ms'); mem('three languages');
  const text = 'Открой файл README и слово שלום тоже.';
  let r = await c.speak(all, text); assert(!r.error);
  console.log('mixed phrase: first sound', r.first | 0, 'ms, length', r.bytes / 48 | 0, 'ms, longest silence inside', quiet(r), 'ms');
  console.log('words:', r.words.map(w => text.substr(w[1], w[2])).filter(w => /\p{L}/u.test(w)).join('|'));
  assert(r.words.every((w, i) => !i || w[0] >= r.words[i - 1][0]), 'word times go forward'); assert(r.words.at(-1)[0] * 2 < r.bytes);
  let bad = 0; const ref = r.bytes, lat = [];
  for (let i = 0; i < 60; i++) { await c.speak(all, text, { cancelAfter: 1 + i * 1500 }); const q = await c.speak(all, i % 2 ? 'OK' : 'שלום'); lat.push(q.first | 0); if (q.error || !q.bytes) bad++; }
  r = await c.speak(all, text); console.log('60 interruptions: wrong', bad, '| same phrase afterwards', r.bytes === ref, '| first sound after them, worst', Math.max(...lat), 'ms');
  const long = async v => (await c.speak(v, 'Сегодня хорошая погода, и мы пойдём гулять.')).bytes / 48 | 0, [slow, normal, fast] = [await long(R + '*25'), await long(R), await long(R + '*75')];
  console.log('own rate 25, 50, 75:', slow, normal, fast, 'ms'); assert(slow > normal * 1.4 && fast < normal * 0.75);
  const broken = `${R}|Cyrl=${R}|Latn=en-us-x-multi:none`; r = await c.speak(broken, 'Слово hello конец'); console.log('extra voice missing: error', r.error, ', words', r.words.length, ', sound', r.bytes / 48 | 0, 'ms');
  assert(!r.error && r.bytes > 48000);
  p.kill(); console.log('ok'); process.exit();
}
