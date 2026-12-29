'use strict';
// Tries what has been downloaded before it is installed.
//
// Packages: not every new one works with the engine in use.
//   node check.js <engineDir> <voicesDir> <folder with the new packages and add.json>
// Prints {"package": [{"speaker", "gender"}, ...]}: the voices that really speak. Any error means the packages do not fit.
//
// An engine: every downloaded voice must speak with it, with word positions, and not slower than now.
//   node check.js --engine <engineDir> <voicesDir> <folder with the new engine>
// The first engine, when there is nothing to compare it with, only has to start: --start instead of --engine.
const fs = require('fs');
const path = require('path');
const { Worker, isMainThread, workerData, parentPort } = require('worker_threads');
const { Engine } = require('./engine.js');
const mode = process.argv[2], wholeEngine = mode === '--engine', onlyStart = mode === '--start';
const [engineDir, voicesDir, fresh] = process.argv.slice(wholeEngine || onlyStart ? 3 : 2);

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

const TEXT = '1 2 3 4 5 6 7 8 9 10';
function measure(engine, voice, text) {
  const start = process.hrtime.bigint(), ms = () => Number(process.hrtime.bigint() - start) / 1e6;
  let first = 0, sound = 0, marks = 0;
  for (const { pcm, words } of engine.speak(voice, text, 1, 1)) {
    if (pcm && pcm.length) { first = first || ms(); for (const b of pcm) if (b) sound++; }
    marks += words.length;
  }
  return { first, all: ms(), sound, marks };
}

/** One package in a thread of its own, so that its memory goes back at the end. */
async function compare(id) {
  const now = new Engine(engineDir, voicesDir), next = new Engine(engineDir, voicesDir, [fresh]);
  await now.load(); await next.load();
  const speakers = now._entries(id)[0].speakers.map(s => id + ':' + s.speaker), one = [], two = [];
  for (const v of speakers) {
    let had;
    try { had = measure(now, v, '1'); } catch { continue; }
    if (had.sound > 1000 && measure(next, v, '1').sound <= 1000) throw new Error(v + ' is silent');
    if (!one.length) for (let i = 0; i < 6; i++) {
      // In turns, and the order changes: other programs are working too.
      for (const [e, list] of i % 2 ? [[now, one], [next, two]] : [[next, two], [now, one]]) list.push(measure(e, v, TEXT));
    }
  }
  if (!one.length) return id + ': no voice to compare';
  const least = (list, k) => Math.min(...list.map(x => x[k]));
  const text = `${id}: first sound ${least(one, 'first').toFixed()} -> ${least(two, 'first').toFixed()} ms, all ${least(one, 'all').toFixed()} -> ${least(two, 'all').toFixed()} ms, words ${one[0].marks} -> ${two[0].marks}`;
  if (two[0].marks < one[0].marks) throw new Error('word positions are missing, ' + text);
  for (const k of ['first', 'all']) if (least(two, k) > least(one, k) * 1.3 + 15) throw new Error('slower, ' + text);
  return text;
}

async function tryEngine() {
  const known = new Engine(engineDir, voicesDir, []);
  const ids = fs.readdirSync(voicesDir).filter(f => f.endsWith('.zvoice')).map(f => f.slice(0, -7)).filter(id => known._entries(id).length);
  if (!ids.length) throw new Error('no voices to try');
  for (const id of ids) {
    const text = await new Promise((yes, no) => {
      const w = new Worker(__filename, { workerData: id, argv: process.argv.slice(2) });
      w.on('message', yes); w.on('error', no); w.on('exit', () => no(new Error('the engine stopped')));
    });
    fs.writeSync(1, text + '\n');
  }
  process.exit(0);
}

const failed = e => { fs.writeSync(2, String(e && e.message || e) + '\n'); process.exit(1); };
if (!isMainThread) compare(workerData).then(text => { parentPort.postMessage(text); setImmediate(() => process.exit(0)); }, e => { throw e; });
else if (wholeEngine) tryEngine().catch(failed);
else if (onlyStart) new Engine(engineDir, voicesDir, [fresh]).load().then(() => process.exit(0), failed);
else (async () => {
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
})().catch(failed);
