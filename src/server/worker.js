'use strict';
// One engine in its own thread. Receives one sentence at a time.
const { parentPort, workerData } = require('worker_threads');
const { Engine, SAMPLE_RATE } = require('./engine.js');
const GAIN = 1.25;

const engine = new Engine(workerData.engine, workerData.voices);
const ready = engine.load();
const warmed = new Set();
let proved = false;       // this engine has spoken at least once

// Natural voices ignore the engine's pitch setting. Resampling changes their pitch;
// the engine is asked for a correspondingly different speed, so the tempo stays put.
class Shaper {
  constructor(ratio) { this.ratio = ratio; this.pos = 0; this.prev = 0; }
  run(pcm) {
    const n = pcm.length >> 1, input = new Int16Array(pcm.buffer, pcm.byteOffset, n);
    const clip = v => v > 32767 ? 32767 : v < -32768 ? -32768 : v;
    if (this.ratio === 1) {
      const out = new Int16Array(n);
      for (let i = 0; i < n; i++) out[i] = clip(input[i] * GAIN);
      return out;
    }
    // pos is measured from the last sample of the previous block (index 0).
    const count = n ? Math.max(0, Math.ceil((n - this.pos) / this.ratio)) : 0, out = new Int16Array(count);
    let k = 0;
    for (; k < count && this.pos < n; k++, this.pos += this.ratio) {
      const i = Math.floor(this.pos), a = i ? input[i - 1] : this.prev, b = input[i];
      out[k] = clip((a + (b - a) * (this.pos - i)) * GAIN);
    }
    if (n) { this.pos -= n; this.prev = input[n - 1]; }
    return out.subarray(0, k);
  }
}

// Where two voices share one phrase, the engine's silence at the edges would sound like a full stop.
class Trimmer {
  constructor(start, end) { this.leading = start; this.end = end; this.cut = 0; this.held = []; }
  run(x) {
    let from = 0, to = x.length;
    if (this.leading) {
      while (from < to && Math.abs(x[from]) < QUIET) from++;
      this.cut += from;
      if (from === to) return x.subarray(0, 0);
      this.leading = false;
    }
    if (!this.end) return x.subarray(from);
    while (to > from && Math.abs(x[to - 1]) < QUIET) to--;
    const tail = x.slice(to);
    if (to === from) { this.held.push(tail); return x.subarray(0, 0); }
    const out = join([...this.held, x.subarray(from, to)]);
    this.held = [tail];
    return out;
  }
  finish() { return join(this.held).subarray(0, KEEP); }
}
const QUIET = 150, KEEP = SAMPLE_RATE * 0.05;
function join(list) {
  const out = new Int16Array(list.reduce((n, a) => n + a.length, 0));
  let at = 0;
  for (const a of list) { out.set(a, at); at += a.length; }
  return out;
}

function speak(job) {
  const natural = job.voice.includes('-seanet:');
  const shift = natural ? job.pitch : 1;
  const shaper = new Shaper(shift), trimmer = new Trimmer(job.trimStart, job.trimEnd);
  const cancelled = new Int32Array(job.flag);
  let produced = 0;
  // Engine word positions count code points; callers need UTF-16 units.
  const units = [0];
  for (const c of job.text) units.push(units[units.length - 1] + c.length);
  const at16 = i => units[Math.min(i, units.length - 1)];
  const rate = Math.min(10, Math.max(0.1, job.rate / shift));
  if (Atomics.load(cancelled, 0)) return 0;
  for (const { pcm, words } of engine.speak(job.voice, job.text, rate, natural ? 1 : job.pitch)) {
    if (Atomics.load(cancelled, 0)) return produced;
    let data = null;
    if (pcm && pcm.length) {
      // Int16Array needs even alignment.
      data = pack(trimmer.run(shaper.run(pcm.byteOffset & 1 ? Buffer.from(new Uint8Array(pcm).buffer) : pcm)));
    }
    const marks = words.map(w => {
      const start = at16(w.index);
      return [Math.max(0, Math.round(w.at * SAMPLE_RATE / shift) - trimmer.cut), start, at16(w.index + w.length) - start];
    });
    if (data) proved = true;
    if (data || marks.length) parentPort.postMessage({ id: job.id, pcm: data, marks }, data ? [data.buffer] : []);
  }
  const rest = pack(trimmer.finish());
  if (rest) parentPort.postMessage({ id: job.id, pcm: rest, marks: [] }, [rest.buffer]);
  return produced;

  function pack(samples) {
    if (!samples.length) return null;
    produced += samples.length;
    const data = new Uint8Array(samples.byteLength);
    data.set(new Uint8Array(samples.buffer, samples.byteOffset, samples.byteLength));
    return data;
  }
}

parentPort.on('message', async job => {
  try {
    await ready;
    await attempt(job);
  } catch (e) {
    parentPort.postMessage({ id: job.id, error: String(e && e.message || e) });
  }
});

async function attempt(job) {
  try {
    if (job.warm) {
      if (!warmed.has(job.voice)) {
        for (const _ of engine.speak(job.voice, '1', 1, 1));
        warmed.add(job.voice);
        proved = true;
      }
      parentPort.postMessage({ id: job.id, done: true, samples: 0 });
      return;
    }
    const samples = speak(job);
    warmed.add(job.voice);
    proved = true;
    parentPort.postMessage({ id: job.id, done: true, samples });
  } catch (e) {
    // An engine that has never spoken may be a bad new one: the one before it takes over.
    if (proved || !await engine.older()) throw e;
    await attempt(job);
  }
}
