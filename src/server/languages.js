'use strict';
// Decides which voice reads which part of a text, by its letters.
// A program names the voices as "main" or as "main|Cyrl=voice|Hebr=voice|...". The main voice reads everything nobody else claims.
const LETTERS = {
  Hani: /\p{Script=Hani}/u, Jpan: /[\p{Script=Hira}\p{Script=Kana}\p{Script=Hani}ー]/u, Kore: /[\p{Script=Hang}\p{Script=Hani}]/u,
};
for (const s of 'Latn Cyrl Hebr Arab Deva Grek Thai Beng Guru Gujr Orya Taml Telu Knda Mlym Sinh Khmr Olck'.split(' ')) LETTERS[s] = new RegExp(`\\p{Script=${s}}`, 'u');
const WORD = /[\p{L}\p{M}\p{N}][\p{L}\p{M}\p{N}'’׳״]*/gu;
// Between two languages a pause belongs only where the text has one.
const PAUSE = /[.!?…,;:)\]}—–\n。！？，、׃][\s"'»”)\]]*$/u;

function parse(spec) {
  const [main, ...rest] = spec.split('|'), readers = [];
  for (const part of rest) {
    const at = part.indexOf('='), letters = LETTERS[part.slice(0, at)], voice = part.slice(at + 1);
    // The main voice always keeps its own alphabet.
    if (at > 0 && letters && voice) voice === main ? readers.unshift({ letters, voice }) : readers.push({ letters, voice });
  }
  return { main, readers };
}

/** The voice for one word: whoever can read most of its letters. Null: no letters, goes along with its neighbours. */
function reader(word, now, { main, readers }) {
  const votes = new Map();
  for (const c of word) {
    if (!/[\p{L}\p{M}]/u.test(c)) continue;
    const able = readers.filter(r => r.letters.test(c)).map(r => r.voice);
    // The same characters serve Chinese and Japanese: stay with the voice that is already reading.
    const v = able.length ? (able.includes(now) ? now : able[0]) : /\p{M}|\p{Script=Common}/u.test(c) ? null : main;
    if (v) votes.set(v, (votes.get(v) || 0) + 1);
  }
  let best = null;
  for (const [v, n] of votes) if (!best || n > votes.get(best)) best = v;
  return best;
}

/** Returns [{start, text, voice, joined}] covering the whole text. joined: the next part continues the same phrase. */
function byLanguage(text, voices) {
  if (!voices.readers.length) return [{ start: 0, text, voice: voices.main, joined: false }];
  const parts = [];
  let from = 0, now = null, m;
  WORD.lastIndex = 0;
  while ((m = WORD.exec(text))) {
    const v = reader(m[0], now, voices);
    if (!v || v === now) continue;
    if (now) { parts.push({ start: from, text: text.slice(from, m.index), voice: now }); from = m.index; }
    now = v;                                   // what stands before the first word goes to its voice
  }
  parts.push({ start: from, text: text.slice(from), voice: now || voices.main });
  parts.forEach((p, i) => { p.joined = i < parts.length - 1 && !PAUSE.test(p.text); });
  return parts;
}
module.exports = { parse, byLanguage };
