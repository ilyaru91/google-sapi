'use strict';
// The pronunciation dictionary, shared by every program. The manager writes the file, a change counts from the next phrase.
//   {"entries": [{"from": "NVDA", "to": "эн ви ди эй", "word": true, "case": false}, ...]}
const fs = require('fs');
const path = require('path');

const escape = s => s.replace(/[\\^$.*+?()[\]{}|\/-]/g, '\\$&').replace(/\s+/gu, '\\s+');
const LETTER = '[\\p{L}\\p{M}\\p{N}]';

function compile(entries) {
  const rules = [];
  for (const e of Array.isArray(entries) ? entries : []) {
    const from = e && typeof e.from === 'string' ? e.from.trim() : '';
    if (!from || typeof e.to !== 'string') continue;
    // A border is looked for only beside a letter or a digit: "C++" and ".NET" have none on one side.
    const letter = new RegExp(LETTER, 'u'), all = [...from];
    const before = e.word !== false && letter.test(all[0]) ? `(?<!${LETTER})` : '', after = e.word !== false && letter.test(all[all.length - 1]) ? `(?!${LETTER})` : '';
    // key: a quick look whether the entry can fit at all, so that a thousand entries cost nothing.
    rules.push({ key: from.toLowerCase().split(/\s/u)[0], re: new RegExp(before + escape(from) + after, e.case ? 'gu' : 'giu'), to: e.to.trim() });
  }
  return rules;
}

/**
 * Replaces once: what has been put in is not looked at again. Where several entries fit, the longest wins.
 * Returns null if nothing fits, else {text, source}: source(start, length) gives [start, length] in the original text.
 */
function apply(text, rules) {
  const found = [], low = text.toLowerCase();
  rules.forEach((r, order) => { if (!low.includes(r.key)) return; r.re.lastIndex = 0; for (let m; (m = r.re.exec(text));) found.push({ at: m.index, end: m.index + m[0].length, to: r.to, order }); });
  if (!found.length) return null;
  found.sort((a, b) => a.at - b.at || b.end - a.end || a.order - b.order);
  const edits = [];
  let out = '', from = 0;
  for (const f of found) {
    if (f.at < from) continue;
    out += text.slice(from, f.at);
    edits.push({ at: out.length, end: out.length + f.to.length, from: f.at, to: f.end });
    out += f.to;
    from = f.end;
  }
  out += text.slice(from);
  // Positions inside a replacement mean the whole original word.
  const place = (i, end) => {
    let shift = 0;
    for (const e of edits) {
      if (i < e.at) break;
      if (i < e.end) return end ? e.to - 1 : e.from;
      shift = e.to - e.end;
    }
    return i + shift;
  };
  return { text: out, source: (start, length) => { const a = place(start, false); return [a, Math.max(0, length ? place(start + length - 1, true) + 1 - a : 0)]; } };
}

class Dictionary {
  constructor(file) { this.file = file; this.seen = ''; this.rules = []; }
  apply(text) {
    let now = '';
    try { const s = fs.statSync(this.file); now = s.mtimeMs + ' ' + s.size; } catch { /* no dictionary */ }
    if (now !== this.seen) {
      // A file that cannot be read right now leaves the entries as they were, and the next phrase tries again.
      try { this.rules = now ? compile(JSON.parse(fs.readFileSync(this.file, 'utf8').replace(/^\ufeff/, '')).entries) : []; this.seen = now; } catch { /* half-written */ }
    }
    return this.rules.length ? apply(text, this.rules) : null;
  }
}
const standard = process.env.GOOGLESAPI_DICTIONARY || path.join(process.env.ProgramData || 'C:\\ProgramData', 'GoogleSapi', 'dictionary.json');
module.exports = { compile, apply, Dictionary, standard };
