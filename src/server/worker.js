'use strict';
// One engine in its own thread. Receives one sentence at a time.
const { parentPort, workerData } = require('worker_threads');
const { Engine, SAMPLE_RATE } = require('./engine.js');
const GAIN = 1.25;

const engine = new Engine(workerData.engine, workerData.voices);
const ready = engine.load();
const warmed = new Set();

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

function speak(job) {
  const natural = job.voice.includes('-seanet:');
  const shift = natural ? job.pitch : 1;
  const shaper = new Shaper(shift);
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
    const marks = words.map(w => {
      const start = at16(w.index);
      return [Math.round(w.at * SAMPLE_RATE / shift), start, at16(w.index + w.length) - start];
    });
    let data = null;
    if (pcm && pcm.length) {
      // Int16Array needs even alignment.
      const samples = shaper.run(pcm.byteOffset & 1 ? Buffer.from(new Uint8Array(pcm).buffer) : pcm);
      produced += samples.length;
      data = new Uint8Array(samples.byteLength);
      data.set(new Uint8Array(samples.buffer, samples.byteOffset, samples.byteLength));
    }
    if (data || marks.length) parentPort.postMessage({ id: job.id, pcm: data, marks }, data ? [data.buffer] : []);
  }
  return produced;
}

parentPort.on('message', async job => {
  try {
    await ready;
    if (job.warm) {
      if (!warmed.has(job.voice)) {
        for (const _ of engine.speak(job.voice, '1', 1, 1));
        warmed.add(job.voice);
      }
      parentPort.postMessage({ id: job.id, done: true, samples: 0 });
      return;
    }
    const samples = speak(job);
    warmed.add(job.voice);
    parentPort.postMessage({ id: job.id, done: true, samples });
  } catch (e) {
    parentPort.postMessage({ id: job.id, error: String(e && e.message || e) });
  }
});
