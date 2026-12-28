'use strict';
// Tries downloaded packages before they are installed. Not every new package works with this engine.
//   node check.js <engineDir> <voicesDir> <folder with the new packages and add.json>
// Prints {"package": [{"speaker", "gender"}, ...]}: the voices that really speak. Any error means the packages do not fit.
const fs = require('fs');
const path = require('path');
const { Engine } = require('./engine.js');
const [engineDir, voicesDir, fresh] = process.argv.slice(2);

/** The voices a package says it has. */
function listed(text) {
  const out = [];
  for (const block of text.split(/\bspeakers\s*\{/).slice(1)) {
    // Up to the closing brace of this block, or the next one: the names stand first.
    const name = /\bspeaker:\s*"([A-Za-z0-9_-]+)"/.exec(block), gender = /\bgender:\s*"(\w+)"/.exec(block);
    if (name && !out.some(s => s.speaker === name[1])) out.push({ speaker: name[1], gender: gender && /^male$/i.test(gender[1]) ? 'male' : 'female' });
  }
  return out;
}

class Trial extends Engine {
  constructor() {
    super(engineDir, voicesDir);
    this.fresh = new Map(JSON.parse(fs.readFileSync(path.join(fresh, 'add.json'), 'utf8').replace(/^\ufeff/, '')).map(p => [p.id, p]));
  }
  _entries(id) { return this.fresh.has(id) ? [this.fresh.get(id)] : super._entries(id); }
  _file(id, extension) { return path.join(this.fresh.has(id) && fs.existsSync(path.join(fresh, id + extension)) ? fresh : voicesDir, id + extension); }
}

(async () => {
  const engine = new Trial(), result = {};
  await engine.load();
  for (const [id, entry] of engine.fresh) {
    const dir = engine._install(id);
    let more = [];
    try { more = listed(Buffer.from(engine.M.FS.readFile(dir + '/backend_pipeline.textproto')).toString('utf8')); } catch { /* an unknown layout: only the voices we know */ }
    entry.speakers = [...entry.speakers, ...more.filter(m => !entry.speakers.some(s => s.speaker === m.speaker))];
    result[id] = [];
    for (const s of entry.speakers) {
      let sound = 0;
      try { for (const { pcm } of engine.speak(id + ':' + s.speaker, '1', 1, 1)) if (pcm) for (const b of pcm) sound += b ? 1 : 0; } catch (e) { if (/could not start/.test(e.message)) throw e; }
      if (sound > 1000) result[id].push({ speaker: s.speaker, gender: s.gender });
    }
    if (!result[id].length) throw new Error('no voice speaks in ' + id);
  }
  fs.writeSync(1, JSON.stringify(result) + '\n');
  process.exit(0);
})().catch(e => { fs.writeSync(2, String(e && e.message || e) + '\n'); process.exit(1); });
