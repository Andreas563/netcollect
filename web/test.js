// Parser smoke tests on the synthetic samples in web/samples (no real network data in this repository).
const fs = require('fs'), path = require('path'), assert = require('assert');
const P = require('./parser.js');
const dir = path.join(__dirname, 'samples');
let n = 0;
for (const f of fs.readdirSync(dir).filter(f => f.endsWith('.txt') && !/routes/.test(f))) {
  const d = P.parse(fs.readFileSync(path.join(dir, f), 'utf8'), f);
  assert(d.vendor && d.vendor !== 'unknown', f + ': vendor not detected');
  assert(d.hostname, f + ': no hostname');
  n++;
}
// clock / NTP / BPDU timer
const t = P.parse('#STPCOLLECT vendor=aruba\n#STPCOLLECT pctime=2026-12-05T21:40:00+01:00\nsw1# show running-config\nhostname sw1\nntp server 10.0.0.5 iburst\nspanning-tree bpdu-protection-timeout 120\nspanning-tree 1-4 bpdu-protection\nsw1# show time\nSat Dec  5 21:43:30 2026\n');
assert.strictEqual(t.time.driftSec, 210);
assert.deepStrictEqual(t.time.ntp.servers, ['10.0.0.5']);
assert.strictEqual(t.bpduTimer.sec, 120);
assert(t.ports['1'].bpduGuard);
console.log(`ok - ${n} sample files + clock/NTP/BPDU checks`);
