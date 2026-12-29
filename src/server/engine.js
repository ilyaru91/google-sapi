'use strict';
// Direct access to Google's WASM speech engine. No browser involved.
const fs = require('fs');
const path = require('path');

const SAMPLE_RATE = 24000;

// --- Minimal protobuf helpers for the one request and one response we need ---
const f32 = v => { const b = Buffer.alloc(4); b.writeFloatLE(v); return b; };
function varint(n) {
  const out = [];
  while (n > 127) { out.push((n & 127) | 128); n = Math.floor(n / 128); }
  out.push(n);
  return Buffer.from(out);
}
const field = (id, body) => Buffer.concat([Buffer.from([(id << 3) | 2]), varint(body.length), body]);

function encodeRequest(text, rate, pitch) {
  const item = field(1, field(2, field(1, field(2, Buffer.from(text, 'utf8')))));
  const prosody = Buffer.concat([Buffer.from([0x0d]), f32(rate), Buffer.from([0x35]), f32(pitch)]);
  return field(2, Buffer.concat([item, field(2, field(3, prosody))]));
}
const encodeSpeaker = code => field(1, Buffer.from(code, 'utf8'));

function* fields(b) {
  let i = 0;
  const read = () => {
    let r = 0, s = 1, c;
    do {
      if (i >= b.length) throw new Error('truncated engine event');
      c = b[i++]; r += (c & 127) * s; s *= 128;
    } while (c > 127);
    return r;
  };
  while (i < b.length) {
    const tag = read(), type = tag & 7, id = Math.floor(tag / 8);
    if (type === 0) yield [id, read()];
    else if (type === 2) { const n = read(); if (i + n > b.length) throw new Error('truncated engine event'); yield [id, b.subarray(i, i + n)]; i += n; }
    else if (type === 1) i += 8;
    else if (type === 5) i += 4;
    else throw new Error('unexpected engine event');
  }
}
function decodePcm(event) {
  let pcm = null, rate = SAMPLE_RATE;
  for (const [id, value] of fields(event)) {
    if (id !== 4 || typeof value === 'number') continue;
    for (const [sub, v] of fields(value)) {
      if (sub === 1) pcm = v;
      else if (sub === 2) rate = v;
    }
  }
  if (pcm && rate !== SAMPLE_RATE) throw new Error('unexpected sample rate ' + rate);
  return pcm;
}

const UNSUPPORTED = /locomel|lemonbalm/i;

/**
 * Folders with engines, the newest first. The manager puts them into "engines\\<version>" after trying them.
 * Up to 1.13 one came with the program, in "engine", where the list of voices is. The older ones stay in case the newest does not start.
 */
function runtimes(engineDir) {
  const list = [], add = dir => {
    try { list.push([dir, JSON.parse(fs.readFileSync(path.join(dir, 'manifest.json'), 'utf8')).version.split('.').map(Number)]); } catch { /* not an engine */ }
  };
  add(engineDir);
  const more = path.join(engineDir, '..', 'engines');
  try { for (const name of fs.readdirSync(more)) if (/^\d+(\.\d+)+$/.test(name)) add(path.join(more, name)); } catch { /* there are none */ }
  return list.sort(([, a], [, b]) => b[0] - a[0] || b[1] - a[1]).map(([dir]) => path.resolve(dir));
}

// An engine writes its log to the output, and this process may have none. Google's file stays as it is:
// it only gets an fs and a console that say nothing.
function loadBindings(file) {
  const quiet = () => {}, load = require('module').createRequire(file);
  const silentFs = { ...fs, writeSync: (fd, ...rest) => fd === 1 || fd === 2 ? 0 : fs.writeSync(fd, ...rest) };
  const silentConsole = { log: quiet, warn: quiet, error: quiet, info: quiet, debug: quiet };
  const module = { exports: {} };
  require('vm').compileFunction(fs.readFileSync(file, 'utf8'), ['module', 'exports', 'require', '__filename', '__dirname', 'console'], { filename: file })
    (module, module.exports, id => /^(node:)?fs$/.test(id) ? silentFs : load(id), file, path.dirname(file), silentConsole);
  return module.exports;
}

class Engine {
  constructor(engineDir, voicesDir, dirs = runtimes(engineDir)) {
    this.voicesDir = voicesDir;
    this.dirs = dirs;
    this.packages = new Map(JSON.parse(fs.readFileSync(path.join(engineDir, 'voices.json'), 'utf8')).map(p => [p.id, p]));
    this.installed = new Map();
    this.pipeline = '';
    this.M = null;
  }

  /** Starts the newest engine that starts. */
  async load() {
    for (;;) {
      try {
        if (!this.dirs.length) throw new Error('no engine');
        this.M = await loadBindings(path.join(this.dirs[0], 'bindings_main.js'))({});
        this.M.FS.mkdir('/voices');
        return;
      } catch (e) { if (!await this.older(false)) throw e; }
    }
  }
  /** Gives up the engine in use for the one before it. False: there is none. */
  async older(load = true) {
    if (this.dirs.length < 2) return false;
    this.dirs = this.dirs.slice(1);
    this.installed.clear();
    this.pipeline = '';
    if (load) await this.load();
    return true;
  }

  _put(bytes) {
    const p = this.M._malloc(bytes.length);
    if (!p) throw new Error('engine is out of memory');
    this.M.HEAPU8.set(bytes, p);
    return p;
  }
  _str(s) { return this._put(Buffer.from(s + '\0', 'utf8')); }

  /** Where a package lies. The manager replaces packages with newer ones; the entry beside the file describes that very file. */
  _file(id, extension) { return path.join(this.voicesDir, id + extension); }
  _entries(id) {
    if (!/^[A-Za-z0-9_-]+$/.test(id) || UNSUPPORTED.test(id)) return [];
    let own = null;
    try { own = JSON.parse(fs.readFileSync(this._file(id, '.json'), 'utf8').replace(/^\ufeff/, '')); } catch { /* the package came with this version of the program */ }
    return [own, this.packages.get(id)].filter(p => p && p.id === id && p.fileId && Array.isArray(p.speakers));
  }

  _install(id) {
    const had = this.installed.get(id);
    if (had) return '/voices/' + had.fileId;
    const entries = this._entries(id);
    if (!entries.length) throw new Error('unknown voice package ' + id);
    if (entries[0].dependentVoiceId) this._install(entries[0].dependentVoiceId);
    const data = fs.readFileSync(this._file(id, '.zvoice')), pkg = entries.find(p => p.compressedSize === data.length);
    if (!pkg) throw new Error('damaged voice package ' + id);
    const dir = '/voices/' + pkg.fileId;
    this.M.FS.mkdirTree(dir);
    const p = this._put(data), q = this._str(dir);
    const ok = this.M._GoogleTtsInstallVoice(q, p, data.length);
    this.M._free(p); this.M._free(q);
    if (ok !== 1) throw new Error('engine rejected voice package ' + id);
    this.installed.set(id, pkg);
    return dir;
  }

  /** voiceId is "package:speaker". Switching packages is the only slow part. */
  select(voiceId) {
    const cut = voiceId.indexOf(':'), id = voiceId.slice(0, cut), speaker = voiceId.slice(cut + 1);
    const pkg = this.installed.get(id) || this._entries(id)[0];
    if (!pkg || !pkg.speakers.some(s => s.speaker === speaker)) throw new Error('unknown voice ' + voiceId);
    if (this.pipeline !== id) {
      const dir = this._install(id);
      this.pipeline = '';
      const a = this._str(dir + '/pipeline.pb'), b = this._str(dir);
      const ok = this.M._GoogleTtsInit(a, b);
      this.M._free(a); this.M._free(b);
      if (ok !== 1) throw new Error('engine could not start ' + id);
      this.pipeline = id;
    }
    return encodeSpeaker(speaker);
  }

  /**
   * Yields {pcm} and {word} in order. The caller may stop iterating at any point;
   * the engine is always released.
   */
  *speak(voiceId, text, rate, pitch) {
    const speaker = this.select(voiceId), M = this.M;
    const request = encodeRequest(text, rate, pitch);
    const a = this._put(request), b = this._put(speaker);
    const ok = M._GoogleTtsInitBuffered(a, b, request.length, speaker.length);
    M._free(a); M._free(b);
    if (!ok) throw new Error('engine refused the text');
    try {
      for (;;) {
        const more = M._GoogleTtsReadBuffered();
        if (more < 0) throw new Error('synthesis failed');
        const words = [];
        for (let i = 0, n = M._GoogleTtsGetTimepointsCount(); i < n; i++) {
          const index = Number(M._GoogleTtsGetTimepointsCharIndexAtIndex(i));
          const length = Number(M._GoogleTtsGetTimepointsCharLengthAtIndex(i));
          const at = M._GoogleTtsGetTimepointsTimeInSecsAtIndex(i);
          if (index >= 0 && length > 0) words.push({ index, length, at });
        }
        const p = M._GoogleTtsGetEventBufferPtr();
        // Copy: the engine reuses this memory on the next read.
        const pcm = decodePcm(Buffer.from(M.HEAPU8.slice(p, p + M._GoogleTtsGetEventBufferLen())));
        yield { pcm, words };
        if (more === 0) return;
      }
    } finally {
      M._GoogleTtsFinalizeBuffered();
    }
  }
}

module.exports = { runtimes, Engine, encodeRequest, encodeSpeaker, SAMPLE_RATE };
