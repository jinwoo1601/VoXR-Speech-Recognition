"""Per case, the delivered partial and final texts of two harness dumps: prints each differing case and a count line (r17-partial-words blocked.md, evidence 1-2)."""
import json, sys
from collections import defaultdict

def load(p):
    seq = defaultdict(list)
    for line in open(p, encoding='utf-8'):
        r = json.loads(line)
        if r['kind'] == 'result':
            pl = r.get('payload', {})
            if r['final']:
                seq[r['case']].append(('F', pl.get('text')))
            else:
                seq[r['case']].append(('P', pl.get('partial'), pl.get('partial_result')))
    return seq

off, on = load(sys.argv[1]), load(sys.argv[2])
diff = 0
mismatch_join = 0
nonempty = 0
for case in off:
    a = [(x[0], x[1]) for x in off[case]]
    b = [(x[0], x[1]) for x in on[case]]
    if a != b:
        diff += 1
        print('DIFF', case)
        print('  off', a)
        print('  on ', b)
    for x in on[case]:
        if x[0] == 'P' and x[1]:
            nonempty += 1
            words = x[2] or []
            if ' '.join(w['word'] for w in words) != x[1]:
                mismatch_join += 1
print('cases', len(off), 'differing', diff, 'nonempty partials on', nonempty, 'join mismatches', mismatch_join)
