'use strict';
const { prepare, speakers } = require('./detect.js');
// Decides which voice reads which part of a text, by its letters.
// A program names the voices as "main" or as "main|Zsym=voice|Cyrl=voice|Hebr=voice|...". The main voice reads everything nobody else claims.
// Several voices for one alphabet, "Latn=english|Latn=french": the words decide, see detect.js, and the first reads what is not clear.
// Zsym: numbers and signs. A voice may end with its own rate, "voice*70": from 0, three times slower, through 50 to 100, three times faster.
const LETTERS = {
  Hani: /\p{Script=Hani}/u, Jpan: /[\p{Script=Hira}\p{Script=Kana}\p{Script=Hani}ー]/u, Kore: /[\p{Script=Hang}\p{Script=Hani}]/u,
};
for (const s of 'Latn Cyrl Hebr Arab Deva Grek Thai Beng Guru Gujr Orya Taml Telu Knda Mlym Sinh Khmr Olck'.split(' ')) LETTERS[s] = new RegExp(`\\p{Script=${s}}`, 'u');
// A number with its minus, point and colon; a word; signs that are read aloud. Commas, full stops, quotes and the like
// are not here: they are not spoken but shape the melody of the phrase they stand in, so they stay with it.
const TOKEN = /(?:(?<![^\s(])[-−])?\d+(?:[.,:]\d+)*[\p{L}\p{M}\p{N}'’׳״]*|[\p{L}\p{M}\p{N}][\p{L}\p{M}\p{N}'’׳״]*|[\p{Sc}\p{Sm}\p{So}%‰&@#*\/\\_§^]+/gu;
// One voice, normally the main one, reads these when there are no letters beside them. Digits of other scripts are not here: it may not know them.
const COMMON = /[0-9\p{Nl}\p{No}\p{Sc}\p{Sm}\p{So}%‰&@#*\/\\_§^]/u;
// Between two languages a pause belongs only where the text has one.
const PAUSE = /[.!?…,;:)\]}—–\n。！？，、׃][\s"'»”)\]]*$/u;

function parse(spec) {
  const rates = new Map(), readers = [];
  const plain = s => {
    const [, voice, rate] = /^(.*?)(?:\*(\d{1,3}))?$/s.exec(s);
    if (rate) rates.set(voice, 3 ** ((Math.min(100, rate) - 50) / 50));
    return voice;
  };
  const [first, ...rest] = spec.split('|'), main = plain(first);
  let signs = main;
  for (const part of rest) {
    const at = part.indexOf('='), code = part.slice(0, at), letters = LETTERS[code], voice = plain(part.slice(at + 1));
    if (part.startsWith('Zsym=') && voice) signs = voice;
    // The main voice always keeps its own alphabet.
    if (at > 0 && letters && voice) voice === main ? readers.unshift({ code, letters, voice }) : readers.push({ code, letters, voice });
  }
  // The alphabets with a choice of languages.
  const shared = [...new Set(readers.map(r => r.code))].map(code => readers.filter(r => r.code === code)).filter(g => new Set(g.map(r => r.voice)).size > 1);
  if (shared.length) prepare();
  return { main, signs, readers, rates, shared };
}

/** The voice for one token: whoever can read most of its letters, the one for signs if there are none. Null: goes along with its neighbours. */
function reader(word, now, { main, signs }, readers) {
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
  return best || (COMMON.test(word) ? signs : null);
}

/** Returns [{start, text, voice, joined}] covering the whole text. joined: the next part continues the same phrase. */
function byLanguage(text, voices) {
  if (!voices.readers.length && voices.signs === voices.main) return [{ start: 0, text, voice: voices.main, joined: false }];
  const parts = [];
  // Of the voices that share an alphabet only one is left for each place.
  const choices = voices.shared.map(g => ({ group: new Set(g), voice: speakers(text, g[0].letters, g.map(r => r.voice)) }));
  const at = place => { const now = choices.map(c => [c.group, c.voice(place)]); return voices.readers.filter(r => now.every(([g, v]) => !g.has(r) || r.voice === v)); };
  let from = 0, now = null, m;
  TOKEN.lastIndex = 0;
  while ((m = TOKEN.exec(text))) {
    const v = reader(m[0], now, voices, choices.length ? at(m.index) : voices.readers);
    if (!v || v === now) continue;
    if (now) { parts.push({ start: from, text: text.slice(from, m.index), voice: now }); from = m.index; }
    now = v;                                   // what stands before the first word goes to its voice
  }
  parts.push({ start: from, text: text.slice(from), voice: now || voices.main });
  parts.forEach((p, i) => { p.joined = i < parts.length - 1 && !PAUSE.test(p.text); });
  return parts;
}
module.exports = { parse, byLanguage, prepare };
