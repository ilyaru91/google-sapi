const { start, connect } = require('./client.js');
const B = 'ru-ru-x-multi:dfc', N = 'ru-ru-x-multi-seanet:dfc';
(async () => {
  const { p, name } = start(30), c = await connect(name);
  const S = 'Сегодня хорошая погода, и мы пойдём гулять в парк. Потом домой.';
  const ref = (await c.speak(N, 'Кнопка')).bytes;
  let bad = 0, stale = 0, n = 0; const lat = [], t = performance.now();
  while (performance.now() - t < 25000) {
    await c.speak(n % 3 ? N : B, S, { cancelAfter: 1 + (n * 977) % 60000 });
    const r = await c.speak(N, 'Кнопка');
    lat.push(r.first); if (r.bytes !== ref || r.error) bad++; stale += r.stale; n++;
  }
  lat.sort((a, b) => a - b);
  console.log('cancel+speak cycles', n, 'wrong result', bad, 'late frames ignored by number', stale, 'first sound median', lat[n >> 1] | 0, 'p95', lat[n * .95 | 0] | 0, 'max', lat.at(-1) | 0);
  for (let i = 0; i < 200; i++) c.speak(N, S + i);
  const r = await c.speak(N, 'Кнопка');
  console.log('200 requests superseded at once, last one sounds after', r.first | 0, 'ok', r.bytes === ref);
  p.kill(); process.exit();
})();
