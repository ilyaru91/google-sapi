const fs = require('fs'), zlib = require('zlib'), crypto = require('crypto');
const I = 'bjbcblmdcnggnibecjikpoljcgkbgphl';
(async () => {
  const q = { request: { '@os': 'win', '@updater': 'chrome', acceptformat: 'crx3', app: [{ appid: I, updatecheck: {}, version: '0.0.0.0' }], arch: 'x64', dedup: 'cr', os: { arch: 'x86_64', platform: 'Windows', version: '10.0' }, prodversion: '145.0.0.0', protocol: '3.1', updaterversion: '145.0.0.0' } };
  const j = JSON.parse((await (await fetch('https://update.googleapis.com/service/update2/json', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(q) })).text()).replace(/^\)\]\}'\s*/, ''));
  const c = j.response.app[0].updatecheck, m = c.manifest, p = m.packages.package[0], base = c.urls.url.map(u => u.codebase).find(u => u.startsWith('https://dl.google.com/'));
  const get = async (a, b) => { const r = await fetch(base + p.name, { headers: { Range: `bytes=${a}-${b}` } }); console.log('range', r.status, r.headers.get('content-range')); return Buffer.from(await r.arrayBuffer()); };
  const tail = await get(p.size - 65536, p.size - 1); let e = tail.lastIndexOf(Buffer.from('504b0506', 'hex')); const n = tail.readUInt16LE(e + 10), cs = tail.readUInt32LE(e + 12), co = tail.readUInt32LE(e + 16), shift = p.size - 65536 + e - cs - co;
  let at = e - cs, hit; for (let i = 0; i < n; i++) { const nl = tail.readUInt16LE(at + 28), x = tail.readUInt16LE(at + 30), k = tail.readUInt16LE(at + 32), name = tail.toString('utf8', at + 46, at + 46 + nl); const o = { name, method: tail.readUInt16LE(at + 10), c: tail.readUInt32LE(at + 20), u: tail.readUInt32LE(at + 24), off: tail.readUInt32LE(at + 42) }; console.log(JSON.stringify(o)); if (name === 'voices.json') hit = o; at += 46 + nl + x + k; }
  const raw = await get(shift + hit.off, shift + hit.off + 30 + 300 + hit.c), s = 30 + raw.readUInt16LE(26) + raw.readUInt16LE(28), body = raw.subarray(s, s + hit.c), text = (hit.method ? zlib.inflateRawSync(body) : body).toString();
  const N = JSON.parse(text), O = JSON.parse(fs.readFileSync('e/20260917.1/voices.json')), on = new Map(O.map(x => [x.id, x])), nn = new Map(N.map(x => [x.id, x]));
  console.log('official', m.version, N.length, 'ours', O.length, 'keys', Object.keys(N[0]).join());
  for (const x of N) { const o = on.get(x.id); if (!o) console.log('NEW', JSON.stringify(x).slice(0, 400)); else { const d = Object.keys({ ...x, ...o }).filter(k => JSON.stringify(x[k]) !== JSON.stringify(o[k])); if (d.length) console.log('DIFF', x.id, o.fileId, '->', x.fileId, d.join(), d.includes('speakers') ? JSON.stringify(x.speakers).slice(0, 160) + ' WAS ' + JSON.stringify(o.speakers).slice(0, 160) : ''); } }
  console.log('ONLY OURS', O.filter(x => !nn.has(x.id)).map(x => x.id).join(' ')); console.log('ODD', N.filter(x => !/-r\d+$/.test(x.fileId)).map(x => x.fileId).join());
  console.log(JSON.stringify(nn.get('ru-ru-x-multi-seanet')));
  const { Engine } = require('../src/server/engine.js'), g = new Engine('e/20260917.1', 'v'); await g.load();
  for (const v of ['ru-ru-x-multi:dfc', 'ru-ru-x-multi-seanet:dfc']) for (const t of ['замок', 'за\u0301мок', 'замо\u0301к', 'з+амок', 'зам+ок', 'NVDA', 'эн ви ди эй']) { const h = crypto.createHash('md5'); let ms = 0; try { for (const x of g.speak(v, t, 1, 1)) if (x.pcm) { h.update(x.pcm); ms += x.pcm.length / 48; } console.log('SAY', v, t, ms | 0, h.digest('hex').slice(0, 8)); } catch (q) { console.log('SAY', v, t, String(q)); } }
  process.exit();
})();
