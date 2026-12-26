'use strict';
// Cuts text into pieces the engine can start speaking quickly. Its delay grows
// much faster than the length of a piece, so whole paragraphs must not reach it.
const FIRST_MAX = 160, NEXT_MAX = 240;
const ABBREVIATION = /(?:^|[\s(«"])(?:т|г|гг|в|вв|др|пр|см|ср|стр|рис|ул|им|руб|коп|тыс|млн|млрд|проф|акад|mr|mrs|ms|dr|st|vs|etc|e\.g|i\.e|\p{L})\.$/iu;

function sentenceEnd(text, from, limit) {
  const re = /[.!?…。！？׃]+["'»”)\]]*(?=\s)|\n\s*/gu;
  re.lastIndex = from;
  for (let m; (m = re.exec(text));) {
    const end = m.index + m[0].length;
    if (end - from > limit) return -1;
    const isStop = m[0][0] === '.' && m[0].length === 1;
    if (isStop && ABBREVIATION.test(text.slice(Math.max(from, end - 12), end))) continue;
    if (/[\p{L}\p{N}]/u.test(text.slice(from, end))) return end;
  }
  return text.length - from <= limit ? text.length : -1;
}
function softEnd(text, from, limit) {
  const part = text.slice(from, from + limit);
  for (const re of [/[,;:—–](?=\s)/g, /\s/g]) {
    let best = -1;
    for (let m; (m = re.exec(part));) best = m.index + m[0].length;
    if (best > limit / 4) return from + best;
  }
  const last = text.charCodeAt(from + limit - 1);
  return from + limit - (last >= 0xd800 && last <= 0xdbff ? 1 : 0);
}

/** Returns [{start, text}], start being a UTF-16 index into the original text. */
function split(text) {
  const out = [];
  for (let at = 0; at < text.length;) {
    const limit = out.length ? NEXT_MAX : FIRST_MAX;
    let end = sentenceEnd(text, at, limit);
    if (end < 0) end = softEnd(text, at, limit);
    const raw = text.slice(at, end), lead = raw.length - raw.trimStart().length;
    const piece = raw.trim();
    if (piece) out.push({ start: at + lead, text: piece });
    at = end;
  }
  return out;
}
module.exports = { split };
