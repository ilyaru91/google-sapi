'use strict';
// One background process per Windows session, shared by every program that speaks.
//   node server.js <pipe> <engineDir> <voicesDir> [idleSeconds]
// Frames in both directions: u32 length, u8 operation, payload (little endian).
// Client:  1 WARM voices | 2 SPEAK u32 seq, f32 rate, f32 pitch, u8 n, voices, text | 3 CANCEL | 4 CONSUMED u32 seq, u32 bytes
// Server:  1 AUDIO u32 seq, pcm | 2 WORD u32 seq, sample, start, length | 3 DONE u32 seq | 4 ERROR u32 seq, message
const net = require('net');
const fs = require('fs');
const path = require('path');
const { Worker } = require('worker_threads');
const { split } = require('./text.js');
const { parse, byLanguage } = require('./languages.js');
const { Dictionary, standard } = require('./dictionary.js');

const [pipe, engine, voices, idle = '600'] = process.argv.slice(2);
const IDLE_MS = Number(idle) * 1000;
const MAX_FRAME = 4 * 1024 * 1024;
const AHEAD_BYTES = 6 * 48000;      // stop preparing once a client has 6 s in hand
let maxEngines = 3;                 // so many languages stay ready at the same time; more if the user has assigned more, up to 6

let nextJob = 1;
const engines = new Map();          // language package -> Host
const clients = new Set();
const dictionary = new Dictionary(standard);

class Host {
  constructor(key) {
    this.key = key; this.queue = []; this.job = null; this.used = Date.now(); this.stamp = stamp(key); this.voice = '';
    this.worker = new Worker(path.join(__dirname, 'worker.js'), { workerData: { engine, voices } });
    this.worker.on('message', m => this.message(m));
    this.worker.on('error', e => this.fail(e));
    this.worker.on('exit', () => this.fail(new Error('engine stopped')));
  }
  fail(e) {
    if (this.dead) return;
    this.dead = true;
    if (engines.get(this.key) === this) engines.delete(this.key);
    const jobs = this.job ? [this.job, ...this.queue] : this.queue;
    this.job = null; this.queue = [];
    this.worker.terminate();
    for (const j of jobs) j.end(String(e.message || e));
  }
  add(job) { this.queue.push(job); this.next(); }
  next() {
    if (this.job || this.dead) return;
    // Cancelled work never reaches the engine.
    while (this.queue.length) {
      const job = this.queue.shift();
      if (Atomics.load(job.flagView, 0)) { job.end(); continue; }
      this.job = job; this.used = Date.now();
      this.worker.postMessage(job.request);
      return;
    }
    if (this.retired) this.fail(new Error('replaced'));
  }
  /** The manager has put a newer engine or package on the disk: get ready beside the engine that speaks now, then take its place. */
  renew() {
    const now = stamp(this.key);
    // One language at a time: for a moment both the old engine and the new one are in memory.
    if (renewing || now === this.stamp || this.dead || !this.voice) return;
    this.stamp = now;
    renewing = true;
    const next = new Host(this.key);
    next.voice = this.voice;
    next.add(job(this.voice, { warm: true }, () => {}, error => {
      renewing = false;
      if (error || engines.get(this.key) !== this) { next.fail(new Error('not needed')); return; }
      engines.set(this.key, next);
      this.retired = true;
      this.next();
    }));
  }
  message(m) {
    const job = this.job;
    if (!job || m.id !== job.request.id) return;
    if (m.pcm || m.marks) { job.data(m); return; }
    this.job = null; this.used = Date.now();
    job.end(m.error, m.samples);
    this.next();
  }
}
const { runtimes } = require('./engine.js');
// Changes when the manager has put a newer engine or package on the disk.
const stamp = key => runtimes(engine)[0] + ['', '-seanet'].map(x => { try { return fs.statSync(path.join(voices, key + x + '.json')).mtimeMs; } catch { return 0; } }).join();
let renewing = false;
const family = voice => voice.slice(0, voice.indexOf(':')).replace(/-seanet$/, '');
function host(voice) {
  const key = family(voice);
  let h = engines.get(key);
  if (h) return h;
  if (engines.size >= maxEngines) {
    const free = [...engines.values()].filter(x => !x.job && !x.queue.length).sort((a, b) => a.used - b.used)[0];
    // Everything is busy: use an existing engine, it can switch languages itself.
    if (!free) return [...engines.values()].sort((a, b) => a.queue.length - b.queue.length)[0];
    free.fail(new Error('replaced'));
  }
  h = new Host(key);
  engines.set(key, h);
  return h;
}
/** The voices of a request, and room for their languages. */
function assigned({ main, signs, readers }) {
  const all = [...new Set([main, signs, ...readers.map(r => r.voice)])];
  maxEngines = Math.max(maxEngines, Math.min(6, new Set(all.map(family)).size));
  return all;
}
function job(voice, extra, data, end) {
  const flag = new SharedArrayBuffer(4);
  return { request: { id: nextJob++, voice, flag, ...extra }, flagView: new Int32Array(flag), data, end };
}
function submit(voice, extra, data, end) {
  const j = job(voice, extra, data, end), h = host(voice);
  if (h.key === family(voice)) h.voice = voice;
  h.add(j);
  return j;
}

class Client {
  constructor(socket) {
    this.socket = socket; this.current = null; this.chunks = []; this.size = 0;
    socket.on('data', d => { try { this.receive(d); } catch { socket.destroy(); } });
    socket.on('error', () => {});
    socket.on('close', () => { this.cancel(); clients.delete(this); touch(); });
    clients.add(this); touch();
  }
  receive(d) {
    this.chunks.push(d); this.size += d.length;
    while (this.size >= 4) {
      if (this.chunks[0].length < 4) this.chunks = [Buffer.concat(this.chunks)];
      const n = this.chunks[0].readUInt32LE(0);
      if (n < 1 || n > MAX_FRAME) throw new Error('bad frame');
      if (this.size < n + 4) return;
      const all = this.chunks.length > 1 ? Buffer.concat(this.chunks) : this.chunks[0];
      this.chunks = all.length > n + 4 ? [all.subarray(n + 4)] : [];
      this.size = all.length - n - 4;
      this.frame(all[4], all.subarray(5, n + 4));
    }
  }
  frame(op, b) {
    if (op === 1) {
      for (const v of assigned(parse(b.toString('utf8'))).slice(0, maxEngines)) submit(v, { warm: true }, () => {}, () => {});
    }
    else if (op === 2) {
      const n = b[12];
      this.speak(b.readUInt32LE(0), b.readFloatLE(4), b.readFloatLE(8), b.toString('utf8', 13, 13 + n), b.toString('utf8', 13 + n));
    } else if (op === 3) this.cancel();
    else if (op === 4) {
      const u = this.current;
      if (u && u.seq === b.readUInt32LE(0)) { u.ahead -= b.readUInt32LE(4); this.advance(u); }
    } else throw new Error('bad operation');
  }
  send(op, seq, body) {
    const h = Buffer.alloc(9);
    h.writeUInt32LE(5 + (body ? body.length : 0), 0); h[4] = op; h.writeUInt32LE(seq, 5);
    this.socket.write(body ? Buffer.concat([h, body]) : h);
  }
  cancel() {
    if (!this.current) return;
    if (this.current.job) Atomics.store(this.current.job.flagView, 0, 1);
    this.current = null;
  }
  speak(seq, rate, pitch, spec, text) {
    this.cancel();
    if (!(rate > 0) || !(pitch > 0)) throw new Error('bad request');
    // First the dictionary: a replacement is then read by the voice of its own letters.
    const voices = parse(spec); assigned(voices);
    const pieces = [], replaced = dictionary.apply(text);
    if (replaced) text = replaced.text;
    for (const part of byLanguage(text, voices)) {
      const list = split(part.text);
      list.forEach((p, i) => pieces.push({ start: part.start + p.start, text: p.text, voice: part.voice, joined: part.joined && i === list.length - 1 }));
    }
    this.current = { seq, rate, pitch, main: voices.main, rates: voices.rates, source: replaced && replaced.source, pieces, next: 0, samples: 0, ahead: 0, job: null };
    this.advance(this.current);
  }
  advance(u) {
    if (u !== this.current || u.job || (u.next && u.ahead > AHEAD_BYTES)) return;
    if (u.next >= u.pieces.length) { this.current = null; this.send(3, u.seq); return; }
    const piece = u.pieces[u.next++], base = u.samples;
    const live = () => u === this.current;
    const before = u.pieces[u.next - 2];
    u.job = submit(piece.voice, { text: piece.text, rate: u.rate * (u.rates.get(piece.voice) || 1), pitch: u.pitch, trimStart: !!(before && before.joined), trimEnd: piece.joined }, m => {
      if (!live()) return;
      for (const [sample, begin, count] of m.marks) {
        const [start, length] = u.source ? u.source(piece.start + begin, count) : [piece.start + begin, count];
        const w = Buffer.alloc(12);
        w.writeUInt32LE(base + sample, 0); w.writeUInt32LE(start, 4); w.writeUInt32LE(length, 8);
        this.send(2, u.seq, w);
      }
      if (m.pcm) { u.ahead += m.pcm.length; this.send(1, u.seq, m.pcm); }
    }, (error, samples) => {
      if (!live()) return;
      u.job = null;
      // A broken or deleted extra voice must not silence the text: the main one reads it.
      if (error && piece.voice !== u.main && !samples) { piece.voice = u.main; u.next--; this.advance(u); return; }
      // A lone sign the engine cannot pronounce must not silence the rest.
      if (error && !samples && u.pieces.length > 1 && !/[\p{L}\p{N}]/u.test(piece.text)) { this.advance(u); return; }
      if (error) { this.current = null; this.send(4, u.seq, Buffer.from(error, 'utf8')); return; }
      u.samples += samples || 0;
      this.advance(u);
    });
  }
}

let quitAt = Date.now() + IDLE_MS;
function touch() { quitAt = Date.now() + IDLE_MS; }
setInterval(() => {
  const now = Date.now();
  if (!clients.size && now > quitAt) process.exit(0);
  for (const h of [...engines.values()]) h.renew();
  // Give back the memory of a second language nobody has used for a while.
  if (engines.size > 1) for (const h of engines.values())
    if (!h.job && !h.queue.length && now - h.used > IDLE_MS && engines.size > 1) h.fail(new Error('idle'));
}, Math.min(5000, IDLE_MS / 2)).unref();

const server = net.createServer(s => new Client(s));
server.on('error', () => process.exit(3));     // another copy already serves this session
server.listen('\\\\.\\pipe\\' + pipe);
