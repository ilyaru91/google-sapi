const fs = require('fs'), crypto = require('crypto'), { execFileSync } = require('child_process');
const O = JSON.parse(fs.readFileSync('e/20260917.1/voices.json')), m = new Map(O.map(x => [x.id, x]));
const head = async u => { const r = await fetch(u, { method: 'HEAD' }); return r.status === 200 ? `200 ${r.headers.get('content-length')} ${r.headers.get('last-modified')} etag ${r.headers.get('etag')} ${[...r.headers.keys()].filter(k => /hash|md5|digest/.test(k)).map(k => k + '=' + r.headers.get(k))}` : r.status; };
(async () => {
  const vs = {}; for (const x of O) { const k = x.url.match(/tts\/(v\d+)/)[1]; vs[k] = (vs[k] || 0) + 1; } console.log('PR dirs', JSON.stringify(vs));
  const ids = ['ru-ru-x-multi', 'ru-ru-x-multi-seanet', 'he-il-x-multi', 'he-il-x-multi-seanet', 'en-au-x-multi', 'ar-xa-x-multi', 'en-in-x-multi', 'uk-ua-x-multi'];
  await Promise.all(ids.map(async id => { const x = m.get(id), r = +x.fileId.match(/-r(\d+)$/)[1]; const out = [];
    for (let d = -1; d <= 6; d++) for (const v of ['v26', 'v27', 'v28']) { const s = await head(x.url.replace(/\/v\d+\//, `/${v}/`).replace(/-r\d+\.zvoice/, `-r${r + d}.zvoice`)); if (s !== 404) out.push(`${v} r${r + d}: ${s}`); }
    console.log('PR', id, 'ours', r, x.compressedSize, '\n   ' + out.join('\n   ')); }));
  // do all known speakers survive an update?
  const { Engine } = require('../src/server/engine.js');
  for (const [id, rev] of [['en-us-x-multi', 86], ['en-au-x-multi', 69], ['ru-ru-x-multi', 59], ['he-il-x-multi', 0]]) {
    const x = m.get(id); let u = x.url; if (rev) u = u.replace(/-r\d+\.zvoice/, `-r${rev}.zvoice`); const r = await fetch(u); if (!r.ok) { console.log('PR no', u); continue; }
    const b = Buffer.from(await r.arrayBuffer()); fs.writeFileSync(`v/${id}.zvoice`, b); const e = new Engine('e/20260917.1', 'v'); await e.load(); Object.assign(e.packages.get(id), { compressedSize: b.length, fileId: id + '-r' + rev });
    const ok = [], bad = []; for (const s of x.speakers) { let n = 0; try { for (const c of e.speak(id + ':' + s.speaker, 'Hello 1', 1, 1)) if (c.pcm) n += c.pcm.length; } catch (q) { bad.push(s.speaker + ' ' + q.message); continue; } (n > 4800 ? ok : bad).push(s.speaker); } console.log('PR speakers', id, rev, 'ok', ok.join(), 'BAD', bad.join());
    let n = 0; try { for (const c of e.speak(id + ':zzz', 'Hello 1', 1, 1)) if (c.pcm) n += c.pcm.length; console.log('PR unknown speaker gives', n); } catch (q) { console.log('PR unknown speaker', q.message); }
  }
  process.exit();
})();
