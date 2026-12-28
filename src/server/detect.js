'use strict';
// Tells apart languages that share an alphabet, by the words. The recogniser is ELD (Apache 2.0, folder eld). It takes a quarter
// of a second to load and 60 MB, so it is loaded only for those who gave one alphabet voices of several languages.
const path = require('path');
const { pathToFileURL } = require('url');

// Voices call some languages differently.
const NAMES = { nb: 'no', fil: 'tl', bs: 'hr', id: 'ms' };
const code = voice => { const l = voice.split('-')[0].toLowerCase(); return NAMES[l] || l; };
// Letters that a language does not have settle the matter even for one word.
const ALIEN = { ru: /[іїєґўјљњћђџѓќѕ]/iu, uk: /[ыэёъўјљњћђџѓќѕ]/iu, bg: /[ыэёіїєґўјљњћђџѓќѕ]/iu, sr: /[ыэёъщьюяйіїєґў]/iu };
// Addresses, file names, codes and short abbreviations belong to no language.
const NOISE = /\S*[@\\/_\d]\S*|[\p{L}\p{N}-]+\.\p{L}\S*|(?<![\p{L}\p{M}])\p{Lu}{2,5}(?![\p{L}\p{M}])/gu;
const WORD = /[\p{L}\p{M}][\p{L}\p{M}'’]*/gu;
const SENTENCE = /[^.!?…\n]*(?:[.!?…\n]+(?!\s|$)[^.!?…\n]*)*[.!?…\n]*/gu;
const CLAUSE = /[^,;:()«»"“”|—–]+/gu;

let eld = null, loading = null;
/** Loads the recogniser in the background. Until then the first voice of an alphabet reads all of it. */
function prepare() {
  return loading ||= import(pathToFileURL(path.join(__dirname, 'eld', 'src', 'entries', 'static.extrasmall.js')).href).then(m => { m.eld.detect('ready'); eld = m.eld; }, () => {});
}

/** One of the voices, or null when it is not clear. The first is the one to doubt for. */
function decide(words, voices) {
  if (!words.length) return null;
  const text = words.join(' ');
  const clean = voices.filter(v => !ALIEN[code(v)] || !ALIEN[code(v)].test(text));
  if (clean.length === 1) return clean[0];
  const able = clean.length ? clean : voices, scores = eld.detect(text).getScores(), score = v => scores[code(v)] || 0;
  const [best, next] = [...able].sort((a, b) => score(b) - score(a));
  // The fewer the words, the surer it has to be.
  const margin = words.length > 3 ? 0 : words.length > 1 ? 0.005 : 0.01;
  return score(best) > score(next) + margin ? best : null;
}

/** Returns a function that names the voice for a place in the text. Places must be asked for in order. letters: of this alphabet, voices: the first is for doubtful cases. */
function speakers(text, letters, voices) {
  if (!eld) return () => voices[0];
  const plain = text.replace(NOISE, x => ' '.repeat(x.length));
  const words = s => (s.match(WORD) || []).filter(w => letters.test(w));
  const parts = [];                                        // [end, voice]
  let last = decide(words(plain.slice(0, 1000)), voices) || voices[0];
  for (const { 0: sentence, index } of plain.matchAll(SENTENCE)) {
    const all = words(sentence);
    if (!all.length) continue;
    // Not clear: the language goes on.
    last = decide(all, voices) || last;
    if (all.length > 7)                                    // a longer quotation inside a sentence
      for (const c of sentence.matchAll(CLAUSE)) {
        const own = words(c[0]);
        parts.push([index + c.index + c[0].length, own.length > 3 && decide(own, voices) || last]);
      }
    parts.push([index + sentence.length, last]);
  }
  let i = 0;
  return at => { while (i < parts.length && parts[i][0] <= at) i++; return i < parts.length ? parts[i][1] : last; };
}
module.exports = { prepare, speakers };
