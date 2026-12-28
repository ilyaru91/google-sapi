# Every text of the manager has its translations, with the same placeholders.
import glob, os, re
root = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'src', 'manager')
LIT = r'"((?:[^"\\]|\\.)*)"'
src = open(os.path.join(root, 'Texts.cs'), encoding='utf-8-sig').read()
rows = re.findall(LIT, re.sub(r'(?m)^\s*//.*$', '', src[src.index('Rows =\n'):]))
assert len(rows) % 3 == 0, len(rows)
table = {rows[i]: rows[i + 1:i + 3] for i in range(0, len(rows), 3)}
used = set()
for f in glob.glob(os.path.join(root, '*.cs')):
    if f.endswith('Texts.cs'): continue
    for line in open(f, encoding='utf-8-sig'):
        used |= {t for t in re.findall(LIT, line.split(' // ')[0]) if re.search('[А-Яа-яЁё]', t) and not t.endswith('.lnk') and 'Так звучит' not in t}  # the spoken sample stays Russian
used |= {t for t in table if t in ('{0}, {1}: {2}', '{0}: {1}')}
print('texts', len(table), 'missing', sorted(used - set(table)), 'unused', sorted(set(table) - used))
bad = [r for r, t in table.items() for x in t if sorted(re.findall(r'\{[^}]*\}', r)) != sorted(re.findall(r'\{[^}]*\}', x)) or x.count('&') != r.count('&') or not x]
bad += [r for r, (e, h) in table.items() if re.search('[А-Яа-яא-ת]', e) or re.search('[А-Яа-я]', h)]
print('bad', bad)
assert not bad and used <= set(table)
