// What the real engine makes of lone signs, and of mixed text around them.
process.env.VOICES = process.cwd() + '\\devdata\\voices';
const { start, connect } = require('../dev/client.js'), { parse, byLanguage } = require('../src/server/languages.js');
const R = 'ru-ru-x-multi:dfc', H = 'he-il-x-multi:hea', E = 'en-au-x-multi:afh', all = `${R}|Cyrl=${R}|Hebr=${H}|Latn=${E}`;
(async () => { const { p, name } = start(60), c = await connect(name);
  for (const v of [R, H, E]) { console.log(v); for (const t of ['&', '@', '%', '+', '=', '/', '//', '\\', '_', '#', '*', '$', '😀', '★', '|', '^', '§', '12:30', '-3.5']) { const r = await c.speak(v, t); console.log('  ', t, r.bytes / 48 | 0, 'ms', r.error || ''); } }
  let bad = 0;
  for (const t of ['Tom & Jerry', 'hi 😀 there', 'sale 50% off', 'https://example.com/a_b?c=1', 'me@site.com', 'Windows 11 готова', 'שלום 2024 hello', 'a | b ★ c', 'C++ and C#', 'x = y + 5']) {
    const r = await c.speak(all, t); if (r.error || !r.bytes) bad++;
    console.log(JSON.stringify(t), byLanguage(t, parse(all)).map(x => x.voice.slice(0, 2) + ':' + x.text).join(' / '), '|', r.bytes / 48 | 0, 'ms, first', r.first | 0, r.error || ''); }
  p.kill(); console.log('bad', bad); process.exit(bad ? 1 : 0); })();
