// One engine, one voice, one process: node ci/race.js <voices> <voice> <engine>. Prints JSON.
const path = require('path'), { Engine } = require('../src/server/engine.js');
const [voices, v, dir] = process.argv.slice(2);
const T = { ru: ['книги', 'Завтра утром мы поедем в город, чтобы купить новые книги.'], he: ['ספרים', 'מחר בבוקר ניסע לעיר לקנות ספרים חדשים.'], en: ['books', 'Tomorrow morning we will go to the city to buy some new books.'] }[v.slice(0, 2)];
const mid = a => a.sort((x, y) => x - y)[a.length >> 1];
(async () => {
  const e = new Engine(path.resolve(dir), voices); let t = performance.now(); await e.load(); const load = performance.now() - t;
  const say = x => { const s = performance.now(); let f = 0; for (const c of e.speak(v, x, 1, 1)) if (!f && c.pcm && c.pcm.length) f = performance.now() - s; return [f, performance.now() - s]; };
  t = performance.now(); say(T[0]); const init = performance.now() - t; for (let i = 0; i < 5; i++) say(T[1]);
  const w = [], f = [], a = []; for (let i = 0; i < 15; i++) { w.push(say(T[0])[0]); const r = say(T[1]); f.push(r[0]); a.push(r[1]); }
  console.log(JSON.stringify({ load, init, word: mid(w), first: mid(f), all: mid(a) })); process.exit();
})();
