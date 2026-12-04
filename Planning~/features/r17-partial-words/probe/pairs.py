"""The PAIR lines pairs.patch writes: per partial call, the words-off and words-on texts on one decoder state (r17-partial-words blocked.md, evidence 3-4)."""
import sys
rows = []
for line in open(sys.argv[1], encoding='utf-8', errors='replace'):
    if line.startswith('PAIR\t'):
        parts = line.rstrip('\n').split('\t')
        rows.append((parts[1], parts[2]))
calls = len(rows)
nonempty = [(a, b) for a, b in rows if a.strip()]
eq = sum(1 for a, b in nonempty if a == b)
empty_on = sum(1 for a, b in nonempty if not b.strip())
other = len(nonempty) - eq - empty_on
prefix = sum(1 for a, b in nonempty if b.strip() and b != a and a.startswith(b))
print('calls', calls, 'off non-empty', len(nonempty), 'on equal', eq, 'on empty', empty_on, 'on other', other, 'of which on is a strict prefix of off', prefix)
# delivered: off text changes (dedupe on off text)
last = None
deliv = []
for a, b in rows:
    if a != last:
        deliv.append((a, b))
        last = a
dn = [(a, b) for a, b in deliv if a.strip()]
print('off-delivered non-empty', len(dn), 'on equal', sum(1 for a, b in dn if a == b), 'on empty', sum(1 for a, b in dn if not b.strip()))
for a, b in [x for x in dn if x[0] != x[1] and x[1].strip()][:12]:
    print('  off=%r on=%r' % (a, b))
