// Test client for the pipe protocol.
const net = require('net'), { spawn } = require('child_process'), path = require('path');
const root = path.resolve(__dirname, '..');
exports.start = (idle = 600) => {
  const name = 'gsapi-test-' + process.pid + '-' + Math.random().toString(36).slice(2);
  const p = spawn(process.execPath, [root + '/src/server/server.js', name, root + '/devdata/engine', process.env.VOICES || root + '/devdata/voices', '' + idle],
    { stdio: ['ignore', 'inherit', 'inherit'] });
  return { p, name };
};
exports.connect = async name => {
  for (let i = 0; ; i++) {
    try {
      return await new Promise((ok, no) => { const s = net.connect('\\\\.\\pipe\\' + name, () => ok(new Client(s))); s.once('error', no); });
    } catch (e) { if (i > 200) throw e; await new Promise(r => setTimeout(r, 20)); }
  }
};
class Client {
  constructor(s) {
    this.s = s; this.b = Buffer.alloc(0); this.seq = 0; this.h = () => {};
    s.on('error', () => {});
    s.on('data', d => {
      this.b = Buffer.concat([this.b, d]);
      while (this.b.length >= 4) {
        const n = this.b.readUInt32LE(0);
        if (this.b.length < n + 4) break;
        const f = this.b.subarray(4, n + 4);
        this.b = this.b.subarray(n + 4);
        this.h(f[0], f.readUInt32LE(1), f.subarray(5));
      }
    });
  }
  f(op, b) { const h = Buffer.alloc(5); h.writeUInt32LE(b.length + 1, 0); h[4] = op; this.s.write(Buffer.concat([h, b])); }
  used(seq, n) { const c = Buffer.alloc(8); c.writeUInt32LE(seq, 0); c.writeUInt32LE(n, 4); this.f(4, c); }
  warm(v) { this.f(1, Buffer.from(v)); }
  cancel() { this.f(3, Buffer.alloc(0)); }
  speak(v, t, { rate = 1, pitch = 1, cancelAfter = 0, realtime = 0 } = {}) {
    const seq = ++this.seq, h = Buffer.alloc(13), t0 = performance.now();
    h.writeUInt32LE(seq, 0); h.writeFloatLE(rate, 4); h.writeFloatLE(pitch, 8); h[12] = v.length;
    return new Promise(ok => {
      const r = { bytes: 0, words: [], stale: 0, pcm: [], maxAhead: 0 };
      let used = 0, tm;
      const end = e => { clearInterval(tm); r.error = e; r.total = performance.now() - t0; ok(r); };
      this.h = (op, q, b) => {
        if (q !== seq) { r.stale++; return; }
        if (op === 1) {
          r.first ??= performance.now() - t0; r.bytes += b.length; r.pcm.push(b); r.maxAhead = Math.max(r.maxAhead, r.bytes - used);
          if (!realtime) { used += b.length; this.used(seq, b.length); }
          if (cancelAfter && r.bytes >= cancelAfter) { this.cancel(); end(); }
        } else if (op === 2) r.words.push([b.readUInt32LE(0), b.readUInt32LE(4), b.readUInt32LE(8)]);
        else if (op === 3) end(); else end(b.toString());
      };
      if (realtime) tm = setInterval(() => { const n = Math.min(r.bytes - used, 48000 * realtime * .05 | 0); if (n > 0) { used += n; this.used(seq, n); } }, 50);
      this.f(2, Buffer.concat([h, Buffer.from(v), Buffer.from(t)]));
    });
  }
}
