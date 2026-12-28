// Five languages, two alphabets with two languages each, on the real engine. usage: node letters.js <server.js> <engine> <voices>
const { spawn, execFileSync } = require('child_process'), fs = require('fs'), path = require('path');
const { connect } = require('../dev/client.js');
const [server, engine, voices] = process.argv.slice(2), root = path.dirname(server);
const { parse, byLanguage, prepare } = require(path.join(root, 'languages.js'));
const list = JSON.parse(fs.readFileSync(path.join(engine, 'voices.json'), 'utf8')), id = l => { const v = list.find(x => x.id === l); return v.id + ':' + v.speakers[0].speaker; };
const R = 'ru-ru-x-multi:dfc', H = 'he-il-x-multi:hea', E = 'en-au-x-multi:afh', F = id('fr-fr-x-multi'), U = id('uk-ua-x-multi');
const old = `${R}|Cyrl=${R}|Hebr=${H}|Latn=${E}`, all = `${old}|Latn=${F}|Cyrl=${U}`;
const wait = ms => new Promise(r => setTimeout(r, ms));
(async () => {
  const name = 'letters-' + process.pid, p = spawn(process.execPath, [server, name, engine, voices, '60'], { stdio: 'inherit' }), c = await connect(name);
  const mem = l => console.log('memory MB,', l, execFileSync('powershell', ['-NoProfile', '-c', `[int]((Get-Process -Id ${p.pid}).PrivateMemorySize64/1MB)`]).toString().trim());
  let bad = 0; const check = (ok, what) => { if (!ok) { bad++; console.log('BAD', what); } };
  c.warm(old); for (const v of [R, H, E]) await c.speak(v, 'one раз'); mem('three languages');
  for (let i = 0; i < 5; i++) await c.speak(old, 'The house is big');
  let before = []; for (let i = 0; i < 15; i++) before.push((await c.speak(old, 'The house is big')).first);
  let r = await c.speak(all, 'La maison est grande'); console.log('the very first phrase: first sound', r.first | 0, 'ms', r.error || '');
  await wait(1500); for (const v of [F, U]) await c.speak(v, 'one раз'); await wait(500); mem('five languages and the recogniser');
  const alone = async (v, t) => (await c.speak(v, t)).bytes;
  for (const [v, t] of [[E, 'The house is big'], [F, 'La maison est grande'], [F, 'Enregistrer les modifications'], [R, 'Настройки программы сохранены'], [U, 'Налаштування програми збережено'], [E, 'Menu'], [H, 'שלום עולם']]) {
    const mixed = (await c.speak(all, t)).bytes, own = await alone(v, t); console.log('  ', t, mixed / 48 | 0, own / 48 | 0); check(mixed === own, t); }
  let after = []; for (let i = 0; i < 20; i++) after.push((await c.speak(all, 'The house is big')).first);
  const mid = a => a.sort((x, y) => x - y)[a.length >> 1]; console.log('first sound, middle of many: one voice per alphabet', mid(before).toFixed(1), 'ms, several', mid(after).toFixed(1), 'ms');
  await prepare(); const text = 'Скажи «La vie est belle et longue». The end is near. Він учора прийшов додому.';
  console.log(byLanguage(text, parse(all)).map(x => x.voice.slice(0, 2) + ':' + x.text).join(' / ')); r = await c.speak(all, text); check(!r.error && r.bytes > 48 * 3000, 'mixed'); console.log('mixed', r.bytes / 48 | 0, 'ms, words', r.words.length);
  let worst = 0; for (let i = 0; i < 40; i++) { await c.speak(all, text, { cancelAfter: 1 + i * 1500 }); const q = await c.speak(all, i % 2 ? 'La maison est grande' : 'Він учора прийшов додому'); worst = Math.max(worst, q.first); check(!q.error && q.bytes, 'after interruption'); }
  console.log('40 interruptions, first sound after them, worst', worst | 0, 'ms');
  p.kill(); console.log('bad', bad); process.exit(bad ? 1 : 0);
})();
