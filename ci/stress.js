// Does the stress mark change the sound, in standard and Natural voices?
const { Engine } = require('../src/server/engine.js'); const v = process.argv[2];
(async () => { for (const id of ['ru-ru-x-multi:dfc', 'ru-ru-x-multi-seanet:dfc']) { const e = new Engine(require('path').resolve('devdata/engine'), v); await e.load();
  const h = t => { const c = require('crypto').createHash('md5'); let n = 0; for (const { pcm } of e.speak(id, t, 1, 1)) if (pcm) { c.update(Buffer.from(pcm.buffer || pcm, pcm.byteOffset, pcm.byteLength)); n += pcm.byteLength; } return n + ' ' + c.digest('hex').slice(0, 8); };
  console.log('STRESS', id, 'plain', h('Это замок'), h('Это замок'), 'first', h('Это за\u0301мок'), 'second', h('Это замо\u0301к')); } process.exit(0); })();
