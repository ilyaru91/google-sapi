// Compares engines and voice families. node ci/engines.js <voices> <engine>...
const path = require('path'), fs = require('fs');
const { Engine } = require('../src/server/engine.js');
const [voices, ...engines] = process.argv.slice(2);
const T = { en: 'The committee will announce its decision on Thursday, after reviewing all the evidence carefully.', ru: 'Завтра утром мы поедем в город, чтобы купить новые книги.', he: 'מחר בבוקר ניסע לעיר לקנות ספרים חדשים.', de: 'Morgen früh fahren wir in die Stadt, um neue Bücher zu kaufen.', fr: 'Demain matin, nous irons en ville pour acheter des livres.' };
const list = ['ru-ru-x-multi:dfc', 'ru-ru-x-multi-seanet:dfc', 'he-il-x-multi:hea', 'he-il-x-multi-seanet:hea', 'en-us-x-multi', 'en-us-x-multi-seanet', 'en-us-x-news-lemonbalm', 'en-us-x-blueginger-lemonbalm', 'en-us-x-news-darwinnrio-lemonbalm', 'en-us-x-multi-locomel', 'fr-fr-x-multi:fra', 'fr-fr-x-multi-seanet:fra', 'fr-fr-x-multi-lemonbalm:fra', 'de-de-x-news-lemonbalm'];
function wav(f, b) { const h = Buffer.alloc(44); h.write('RIFF'); h.writeUInt32LE(36 + b.length, 4); h.write('WAVEfmt ', 8); h.writeUInt32LE(16, 16); h.writeUInt16LE(1, 20); h.writeUInt16LE(1, 22); h.writeUInt32LE(24000, 24); h.writeUInt32LE(48000, 28); h.writeUInt16LE(2, 32); h.writeUInt16LE(16, 34); h.write('data', 36); h.writeUInt32LE(b.length, 40); fs.writeFileSync(f, Buffer.concat([h, b])); }
function say(e, v, t, rate, pitch) {
  const s = performance.now(); let first = 0; const parts = []; let words = 0;
  for (const x of e.speak(v, t, rate, pitch)) { if (x.pcm && x.pcm.length) { if (!first) first = performance.now() - s; parts.push(Buffer.from(x.pcm)); } words += x.words.length; }
  const all = performance.now() - s, b = Buffer.concat(parts), n = b.length >> 1; return { first, all, b, ms: n / 24, words };
}
const pcm = b => { const o = new Float32Array(b.length >> 1); for (let i = 0; i < o.length; i++) o[i] = b.readInt16LE(i * 2); return o; };
function f0(b) { // median by autocorrelation
  const x = pcm(b), r = []; for (let at = 0; at + 1600 < x.length; at += 1200) { let e = 0; for (let i = 0; i < 800; i++) e += x[at + i] ** 2; if (e / 800 < 4e5) continue; let best = 0, lag = 0;
    for (let l = 60; l < 400; l++) { let s = 0, e2 = 0; for (let i = 0; i < 800; i++) { s += x[at + i] * x[at + i + l]; e2 += x[at + i + l] ** 2; } s /= Math.sqrt(e * e2) + 1; if (s > best + 0.02) { best = s; lag = l; } } if (best > 0.7) r.push(24000 / lag); }
  return r.sort((a, b) => a - b)[r.length >> 1] | 0; }
function high(b) { // share of energy above 6 kHz, in dB
  const x = pcm(b), N = 512; let hi = 0, tot = 0; for (let at = 0; at + N < x.length; at += 2048) for (let k = 0; k < 256; k += 4) { let c = 0, s = 0; for (let i = 0; i < N; i++) { const w = x[at + i] * (0.5 - 0.5 * Math.cos(2 * Math.PI * i / N)); c += w * Math.cos(2 * Math.PI * k * i / N); s += w * Math.sin(2 * Math.PI * k * i / N); } const p = c * c + s * s; tot += p; if (k >= 128) hi += p; } return (10 * Math.log10(hi / tot)).toFixed(0); }
(async () => {
  for (const dir of engines) {
    const tag = path.basename(dir); console.log('=== ' + tag);
    for (let v of list) {
      try {
        const e = new Engine(path.resolve(dir), voices); let t = performance.now(); await e.load(); const load = performance.now() - t;
        if (!v.includes(':')) v += ':' + e.packages.get(v).speakers[0].speaker;
        const text = T[v.slice(0, 2)]; t = performance.now(); say(e, v, '1', 1, 1); const init = performance.now() - t;
        const runs = [0, 1, 2].map(() => say(e, v, text, 1, 1)), m = k => runs.map(r => r[k]).sort((a, b) => a - b)[1], a = runs[0];
        const word = say(e, v, text.split(' ')[1], 1, 1), fast = say(e, v, text, 3, 1), slow = say(e, v, text, 0.5, 1), up = say(e, v, text, 1, 1.4);
        fs.mkdirSync('wav', { recursive: true }); wav(`wav/${v.replace(':', '_')}_${tag}.wav`, a.b); wav(`wav/${v.replace(':', '_')}_${tag}_fast.wav`, fast.b);
        console.log(`${v} load ${load | 0} init ${init | 0} | first ${m('first') | 0} all ${m('all') | 0} for ${a.ms | 0} ms, x${(a.ms / m('all')).toFixed(1)} | word first ${word.first | 0} | rate3 ${fast.ms | 0} rate.5 ${slow.ms | 0} | f0 ${f0(a.b)} up ${f0(up.b)} | hi ${high(a.b)} dB peak ${pcm(a.b).reduce((m, x) => Math.max(m, Math.abs(x)), 0)} words ${a.words} mem ${process.memoryUsage().rss >> 20}`);
      } catch (x) { console.log(v + ' FAILED ' + String(x && x.message || x).slice(0, 200)); }
    }
  }
})();
