const { start, connect } = require('./client.js');
const N = 'ru-ru-x-multi-seanet:dfc', B = 'ru-ru-x-multi:dfc', H = 'he-il-x-multi:hea';
function f0(r) { // median voice pitch by autocorrelation
  const b = Buffer.concat(r.pcm), x = new Int16Array(b.buffer.slice(b.byteOffset, b.byteOffset + b.length)), v = [];
  for (let s = 4800; s + 2000 < x.length; s += 1200) {
    let e = 0; for (let i = 0; i < 960; i++) e += x[s + i] ** 2;
    if (e / 960 < 4e6) continue;
    let best = 0, l = 0;
    for (let k = 60; k < 340; k++) {
      let a = 0, p = 0; for (let i = 0; i < 960; i++) { a += x[s + i] * x[s + i + k]; p += x[s + i + k] ** 2; }
      const c = a / Math.sqrt(e * p + 1); if (c > best + .02) { best = c; l = k; }
    }
    if (best > .6) v.push(24000 / l);
  }
  return v.sort((a, b) => a - b)[v.length >> 1] | 0;
}
(async () => {
  const t = performance.now(), { p, name } = start(2), c = await connect(name);
  const connected = performance.now() - t | 0;
  let r = await c.speak(N, 'Кнопка');
  console.log('connected', connected, 'cold start to end of first word', performance.now() - t | 0, 'err', r.error);
  const W = ['Файл', 'Правка', 'Вид', 'Папка', 'Документы', 'Кнопка ОК', 'Список', 'Меню'];
  for (const v of [N, B]) { const a = []; for (const w of W) a.push((await c.speak(v, w)).first | 0); console.log('short', v, a.join(' ')); }
  const S = 'Сегодня хорошая погода, и мы пойдём гулять в парк.';
  for (const v of [N, B]) for (const pitch of [.75, 1, 1.33]) {
    r = await c.speak(v, S, { pitch });
    console.log('pitch', v, pitch, 'f0', f0(r), 'ms', r.bytes / 48 | 0, 'last word', JSON.stringify(r.words.at(-1)));
  }
  const s = '\u{1F600} Привет \u{1F600} мир. Второе предложение, конец.';
  r = await c.speak(B, s); console.log('words', r.words.map(w => s.substr(w[1], w[2])).join('|'));
  r = await c.speak(B, (S + ' ').repeat(30)); console.log('1500 chars: first', r.first | 0, 'err', r.error, 'audio s', r.bytes / 48000 | 0);
  r = await c.speak(H, 'שלום, זה קול בעברית.'); console.log('hebrew first use', r.first | 0, r.error);
  const sw = []; for (let i = 0; i < 6; i++) sw.push((await c.speak(i % 2 ? H : N, i % 2 ? 'שלום' : 'Привет')).first | 0);
  console.log('ru/he alternating, first sound', sw.join(' '));
  console.log('bad voice:', (await c.speak('xx:yy', 'a')).error, '| missing file:', (await c.speak('en-us-x-multi:tpc', 'a')).error, '| blank:', (await c.speak(B, '  ')).error);
  const { execFileSync } = require('child_process');
  console.log('server MB working, private:', execFileSync('powershell', ['-NoProfile', '-c', `$p=Get-Process -Id ${p.pid};"$([int]($p.WorkingSet64/1MB)) $([int]($p.PrivateMemorySize64/1MB))"`]).toString().trim());
  c.s.end(); const z = performance.now(); await new Promise(k => p.on('exit', k));
  console.log('server exited by itself after', performance.now() - z | 0, 'ms idle, code', p.exitCode);
  process.exit();
})();
