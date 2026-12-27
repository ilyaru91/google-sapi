const { execFileSync } = require('child_process'); const v = process.argv[2], E = { old: 'e/20260917.1', new: 'e/20261110.1' }, r = { old: [], new: [] };
const run = k => JSON.parse(execFileSync(process.execPath, ['ci/race.js', 'v', v, E[k]], { encoding: 'utf8' }));
run('old'); run('new'); // not counted: the disk cache
for (const k of 'old new new old old new new old old new new old'.split(' ')) r[k].push(run(k));
for (const m of ['load', 'init', 'word', 'first', 'all']) { const s = k => r[k].map(x => x[m]).sort((a, b) => a - b), f = a => `${((a[2] + a[3]) / 2).toFixed(1)} (${a[0].toFixed(1)}-${a[5].toFixed(1)})`; console.log(`RES ${v} ${m}: old ${f(s('old'))} new ${f(s('new'))}`); }
