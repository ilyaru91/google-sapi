const { start, connect } = require('./client.js');
const B = 'ru-ru-x-multi:dfc', wait = ms => new Promise(r => setTimeout(r, ms));
(async () => {
  const { p, name } = start(30), a = await connect(name), b = await connect(name);
  await a.speak(B, 'раз');
  const reading = a.speak(B, 'Сегодня хорошая погода, и мы пойдём гулять в парк. '.repeat(12), { realtime: 4 });
  const f = []; for (let i = 0; i < 20; i++) { f.push((await b.speak(B, 'Кнопка')).first | 0); await wait(300); }
  const r = await reading;
  console.log('reader finished', r.error || 'ok', r.bytes / 48000 | 0, 's audio, max buffered s', (r.maxAhead / 48000).toFixed(1));
  console.log('second program, first sound while the first reads:', f.join(' '));
  a.s.write(Buffer.from([255, 255, 255, 255, 1])); await wait(300);
  console.log('garbage input from one client: other still works', (await b.speak(B, 'раз')).error || 'ok');
  p.kill(); process.exit();
})();
