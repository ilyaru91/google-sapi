// node ci/natural.js id revBase revNatural engine
const fs = require('fs'), path = require('path'), { execFileSync } = require('child_process'), { Engine } = require('../src/server/engine.js');
const [lang, sp, base, nat, dir, show] = process.argv.slice(2), mid = a => a.sort((x, y) => x - y)[a.length >> 1];
const T = lang[0] === 'r' ? ['книги', 'Завтра утром мы поедем в город, чтобы купить новые книги.'] : lang[0] === 'h' ? ['ספרים', 'מחר בבוקר ניסע לעיר לקנות ספרים חדשים.'] : ['books', 'Tomorrow morning we will go to the city to buy some new books.'];
(async () => {
  const e = new Engine(dir, 'v' + base + '_' + nat); fs.mkdirSync(e.voicesDir, { recursive: true });
  for (const [id, r] of [[lang + '-x-multi', base], [lang + '-x-multi-seanet', nat]]) { const p = e.packages.get(id), f = path.join(e.voicesDir, id + '.zvoice'); if (!fs.existsSync(f)) fs.writeFileSync(f, Buffer.from(await (await fetch(p.url.replace(/-r\d+\.zvoice/, `-r${r}.zvoice`))).arrayBuffer())); p.compressedSize = fs.statSync(f).size; p.fileId = id + '-r' + r; }
  await e.load();
  if (show) { const M = e.M; e.select(lang + '-x-multi-seanet:' + sp); const d = '/voices/' + lang + '-x-multi-seanet-r' + nat; const walk = q => { for (const n of M.FS.readdir(q)) if (n[0] !== '.') { const s = M.FS.stat(q + '/' + n); if (M.FS.isDir(s.mode)) walk(q + '/' + n); else console.log('NF', q + '/' + n, s.size); } }; walk('/voices'); }
  for (const id of ['', '-seanet']) { const v = `${lang}-x-multi${id}:${sp}`; try { const say = t => { const s = performance.now(); let f = 0, n = 0; for (const c of e.speak(v, t, 1, 1)) if (c.pcm && c.pcm.length) { if (!f) f = performance.now() - s; n += c.pcm.length; } return [f, performance.now() - s, n / 48]; };
    let t = performance.now(); say(T[0]); const init = performance.now() - t; for (let i = 0; i < 4; i++) say(T[1]); const w = [], f = [], a = []; let l; for (let i = 0; i < 11; i++) { w.push(say(T[0])[0]); const r = say(T[1]); f.push(r[0]); a.push(r[1]); l = r[2]; }
    console.log(`NAT ${path.basename(dir)} ${v} r${base}/r${nat}: init ${init | 0} word ${mid(w) | 0} first ${mid(f) | 0} all ${mid(a) | 0} for ${l | 0} ms, mem ${process.memoryUsage().rss >> 20}`); } catch (q) { console.log(`NAT ${path.basename(dir)} ${v} r${base}/r${nat} FAILED ${q.message}`); } }
  process.exit();
})();
