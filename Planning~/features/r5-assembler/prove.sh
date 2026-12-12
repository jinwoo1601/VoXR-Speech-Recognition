#!/usr/bin/env bash
# =============================================================================
# Purpose:  Run every Run proof of the r5-assembler requirements (A1-A12) as written, and print PASS or FAIL per criterion
# Layer:    Planning.R5Assembler
# Owns:     (script, no public types)
# Depends:  Tests~/Fixtures/assemble.py; the native harness built per Planning~/verification-recipe.md (NativeBridge~/build-windows); ab-rig stage.sh and joined.sh; the .NET SDK 10
# =============================================================================
# Run from the tree root in Git Bash: bash Planning~/features/r5-assembler/prove.sh
# It writes only under .scratch/r5/, needs no Unity and no device, and exits 1 on any FAIL.
# Lines starting with two spaces report what a criterion reports but does not gate.
set -uo pipefail

[ -f "Tests~/Fixtures/assemble.py" ] || { echo "prove.sh: run from the tree root" >&2; exit 2; }

ASSEMBLE="Tests~/Fixtures/assemble.py"
RIG="Planning~/features/coverage-in-selection/ab-rig"
LOG=.scratch/r5/prove
FAILED=0
why=""

# first <reason>: keep the first reason a criterion fails.
first() { [ -n "$why" ] || why="$1"; }
verdict() {
  if [ -z "$why" ]; then echo "PASS A$1"; else echo "FAIL A$1: $why"; FAILED=1; fi
  why=""
}
fresh() { if [ -e "$1" ]; then find "$1" -mindepth 1 -delete; fi; mkdir -p "$1"; }
has() { grep -Eq "$1" "$2"; }
abs() { cygpath -am "$1"; }
listing() { (cd "$1" && find . -type f | LC_ALL=C sort | xargs -d '\n' sha256sum); }
harness() { (cd "NativeBridge~" && ./build-windows/bin/vosk-bridge-harness.exe --model vendor/overlaid/continuous-default "$@"); }
truth() {
  local manifest root
  manifest="$(abs "$1")" root="$(abs "$2")"
  (cd .scratch/r5/rig && dotnet run --no-build -- --bench truth-check --manifest "$manifest" --fixtures-root "$root")
}

mkdir -p .scratch/r5
fresh "$LOG"
git status --short > "$LOG/status-before.txt"

# A1
py "$ASSEMBLE" --check-prompts > "$LOG/a1.out" 2>&1 || first "--check-prompts exit $?"
has '^16/16 prompts match the fixture manifest$' "$LOG/a1.out" || first "no '16/16 prompts match the fixture manifest' line"
py -c 'import json, sys
d = json.loads(open(sys.argv[1], encoding="utf-8").read())
d["prompts"][1]["expectedIntent"] = "resume_fire"
open(sys.argv[2], "w", encoding="utf-8").write(json.dumps(d, indent=2))' "Tests~/Fixtures/prompts-pilot.json" .scratch/r5/prompts-mut.json
py "$ASSEMBLE" --check-prompts --prompts .scratch/r5/prompts-mut.json > "$LOG/a1-mut.out" 2>&1
rc=$?
[ "$rc" -ne 0 ] || first "the mutated list exits 0"
has "^prompt 'cease_fire': \`expectedIntent\`" "$LOG/a1-mut.out" || first "the mutated list's output does not name cease_fire's expectedIntent"
echo "  mutated list: exit $rc: $(head -1 "$LOG/a1-mut.out")"
verdict 1

# A2
py "$ASSEMBLE" --make-test-store .scratch/r5/store > "$LOG/a2-make.out" 2>&1 || first "--make-test-store exit $?"
py "$ASSEMBLE" --self-check > "$LOG/selfcheck.out" 2>&1 || first "--self-check exit $?: $(grep '^FAIL' "$LOG/selfcheck.out" | head -1)"
refused=$(grep -c '^ok refused: ' "$LOG/selfcheck.out")
[ "$refused" -eq 6 ] || first "$refused 'ok refused:' lines, not 6"
has '^ok assembles: the unaltered store$' "$LOG/selfcheck.out" || first "the unaltered copy did not assemble"
grep '^ok refused: ' "$LOG/selfcheck.out" | sed 's/^/  /'
verdict 2

# A3
listing .scratch/r5/store > "$LOG/a3-before.txt"
fresh .scratch/r5/out
py "$ASSEMBLE" .scratch/r5/store --out .scratch/r5/out > "$LOG/a3.out" 2>&1 || first "assemble exit $?"
listing .scratch/r5/store > "$LOG/a3-after.txt"
cmp -s "$LOG/a3-before.txt" "$LOG/a3-after.txt" || first "the store's SHA-256 listing changed"
has '^missing: S01 quiet enable_all$' "$LOG/a3.out" || first "the output does not name the missing prompt"
takes=$(py -B - .scratch/r5/out/manifest.json <<'EOF'
import json, sys
sys.path.insert(0, "Tests~/Fixtures")
from assemble import TEST_CHOSEN
cases = json.loads(open(sys.argv[1], encoding="utf-8").read())["cases"]
wrong = []
for c in cases:
    prompt = c["file"].split("/")[-1][len(c["session"]) + 1:].rsplit("_t", 1)[0]
    want = TEST_CHOSEN.get((c["speaker"], prompt), (c["speaker"] + "-quiet-1", 1))
    if want is None or (c["session"], c["take"]) != want:
        wrong.append(f"{c['file']} is {c['session']} take {c['take']}, expected {want}")
print("; ".join(wrong))
EOF
)
[ -z "$takes" ] || first "$takes"
grep '^missing: ' "$LOG/a3.out" | sed 's/^/  /'
verdict 3

# A4
has '^manifest keys ok$' "$LOG/selfcheck.out" || first "no 'manifest keys ok' line: $(grep '^FAIL manifest' "$LOG/selfcheck.out")"
verdict 4

# A5
fresh .scratch/r5/out1
fresh .scratch/r5/out2
py "$ASSEMBLE" .scratch/r5/store --out .scratch/r5/out1 > "$LOG/a5-1.out" 2>&1 || first "first assemble exit $?"
py "$ASSEMBLE" .scratch/r5/store --out .scratch/r5/out2 > "$LOG/a5-2.out" 2>&1 || first "second assemble exit $?"
printed=$(cmp .scratch/r5/out1/manifest.json .scratch/r5/out2/manifest.json 2>&1)
[ -z "$printed" ] || first "cmp printed: $printed"
py "$ASSEMBLE" --make-test-store .scratch/r5/store-again > "$LOG/a5-make.out" 2>&1 || first "second --make-test-store exit $?"
listing .scratch/r5/store-again > "$LOG/a5-store-again.txt"
cmp -s "$LOG/a3-before.txt" "$LOG/a5-store-again.txt" || first "the test store is not byte-identical across two builds"
verdict 5

# A6
for reason in low-margin bursts before-cue touches-end; do
  has "^flag ok: $reason$" "$LOG/selfcheck.out" || first "no 'flag ok: $reason' line"
done
has '^ok flags: exactly the four crafted takes$' "$LOG/selfcheck.out" || first "the flag list is not exactly the four crafted takes"
flags=$(grep -c '^flag: ' "$LOG/a3.out")
[ "$flags" -eq 4 ] || first "the assembler printed $flags flag lines, not 4"
grep '^flag: ' "$LOG/a3.out" | sed 's/^/  /'
verdict 6

# A7
has '^ok review: ' "$LOG/selfcheck.out" || first "the review entry did not move its bound and mark it reviewed"
has '^ok parameter change: .*, [1-9][0-9]* bound\(s\) moved' "$LOG/selfcheck.out" || first "no parameter change with a non-zero moved count"
grep -E '^ok (review|parameter change): ' "$LOG/selfcheck.out" | sed 's/^/  /'
verdict 7

# A8
has '^ok seal: S01 false and S02 true on every case$' "$LOG/selfcheck.out" || first "S01 or S02 sealed marks wrong"
has '^ok seal: S02 removed from the split list refuses the store, naming S02$' "$LOG/selfcheck.out" || first "removing S02 did not refuse naming S02"
has '^ok seal: S01 marked sealed still false on every S01 case \(pilot\)$' "$LOG/selfcheck.out" || first "S01 marked sealed was not kept dev"
verdict 8

# A9
{ env -u MSYS_NO_PATHCONV bash "$RIG/stage.sh" WORKTREE .scratch/r5/rig recogniser > "$LOG/a9-stage.out" 2>&1 \
  && (cd .scratch/r5/rig && dotnet build -v q --nologo) > "$LOG/a9-build.out" 2>&1; } || first "rig stage or build failed"
truth .scratch/r5/out/manifest.json .scratch/r5/store > "$LOG/a9-truth.out" 2>&1
rc=$?
! grep -Eqi 'key|is not an? ' "$LOG/a9-truth.out" || first "the store manifest's truth-check names a key: $(grep -Ei 'key|is not an? ' "$LOG/a9-truth.out" | head -1)"
ok=$(grep -c '^ok ' "$LOG/a9-truth.out")
bad=$(grep -c '^FAIL ' "$LOG/a9-truth.out")
cases=$(py -c 'import json, sys; print(len(json.loads(open(sys.argv[1], encoding="utf-8").read())["cases"]))' .scratch/r5/out/manifest.json)
[ $((ok + bad)) -eq "$cases" ] || first "the truth-check did not read the store manifest's $cases cases: $(tail -1 "$LOG/a9-truth.out")"
echo "  store manifest truth-check: exit $rc, $ok ok, $bad FAIL of $cases clips (reported, not gated)"
grep '^FAIL ' "$LOG/a9-truth.out" | sed 's/^/    /'
py - .scratch/r5/out/manifest.json .scratch/r5/manifest-bogus-case.json .scratch/r5/manifest-bogus-top.json <<'EOF'
import json, sys
text = open(sys.argv[1], encoding="utf-8").read()
case = json.loads(text)
case["cases"][0]["bogus"] = 1
open(sys.argv[2], "w", encoding="utf-8").write(json.dumps(case, indent=2))
top = json.loads(text)
top["bogus"] = 1
open(sys.argv[3], "w", encoding="utf-8").write(json.dumps(top, indent=2))
EOF
for kind in case top; do
  refusal='unknown key "bogus"'
  [ "$kind" = top ] && refusal='unknown top-level key "bogus"'
  truth ".scratch/r5/manifest-bogus-$kind.json" .scratch/r5/store > "$LOG/a9-bogus-$kind.out" 2>&1
  rc=$?
  { [ "$rc" -eq 2 ] && grep -Fq "$refusal" "$LOG/a9-bogus-$kind.out"; } || first "the $kind key bogus was not refused with exit 2 naming it (exit $rc)"
  echo "  $kind key bogus: exit $rc: $(grep -F "$refusal" "$LOG/a9-bogus-$kind.out" | head -1)"
done
{ env -u MSYS_NO_PATHCONV bash "$RIG/stage.sh" WORKTREE .scratch/r5/doccheck > "$LOG/a9-doccheck-stage.out" 2>&1 \
  && (cd .scratch/r5/doccheck && dotnet build -v q --nologo && dotnet run --no-build -- --doccheck) > "$LOG/a9-doccheck.out" 2>&1; }
rc=$?
claims=$(grep -E '^[0-9]+/[0-9]+ doc claims verified' "$LOG/a9-doccheck.out")
echo "  DocCheck: exit $rc: $claims"
{ [ "$rc" -eq 0 ] && ! has '^FAIL' "$LOG/a9-doccheck.out" && echo "$claims" | grep -Eq '^([0-9]+)/\1 doc claims verified'; } \
  || first "DocCheck not green: exit $rc, '$claims'"
truth "Tests~/Fixtures/audio/manifest.json" "Tests~/Fixtures" > "$LOG/a9-demo-truth.out" 2>&1
rc=$?
[ "$rc" -eq 0 ] || first "the demo manifest's truth-check exit $rc"
echo "  demo manifest truth-check: exit $rc: $(tail -1 "$LOG/a9-demo-truth.out")"
verdict 9

# A10
py "$ASSEMBLE" .scratch/r5/store > "$LOG/a10-assemble.out" 2>&1 || first "assemble exit $?"
replay=$(sed -n 's/^replay: \(.*\) ([0-9]* take(s))$/\1/p' "$LOG/a10-assemble.out")
PIN=.scratch/r5/store/corpus/pin.json
MANIFEST=.scratch/r5/store/corpus/manifest.json
harness --fixtures "$(abs "$replay")" --manifest "$(abs "$PIN")" --write-baseline > "$LOG/a10-baseline.json" 2> "$LOG/a10-baseline.err" \
  || first "harness baseline exit $?"
harness --fixtures "$(abs "$replay")" --manifest "$(abs "$PIN")" --dump "$(abs .scratch/r5/dump.jsonl)" > "$LOG/a10-dump.json" 2> "$LOG/a10-dump.err"
rc=$?
[ "$rc" -eq 0 ] || first "harness dump run exit $rc"
echo "  harness dump run: exit $rc, replay $replay"
joined() {
  bash "$RIG/joined.sh" --vary parser --dump .scratch/r5/dump.jsonl --ref-a WORKTREE --ref-b WORKTREE \
    --manifest "$MANIFEST" --pin "$PIN" "$@"
}
joined --out .scratch/r5/joined > "$LOG/a10-joined.out" 2>&1 || first "joined.sh exit $?"
joined --out .scratch/r5/joined-eval --evaluate > "$LOG/a10-joined-eval.out" 2>&1 || first "joined.sh --evaluate exit $?"
report=$(py - "$MANIFEST" .scratch/r5/joined/report.md .scratch/r5/joined-eval/report.md <<'EOF'
import json, re, sys
cases = json.loads(open(sys.argv[1], encoding="utf-8").read())["cases"]
plain, evaluated = (open(p, encoding="utf-8").read() for p in sys.argv[2:])
def rows(report):
    return {m[1]: m[2] for m in re.finditer(r"^\| (\S+\.wav) \| ([^|]+?) \|", report, re.M)}
s01 = [c["file"].split("/")[-1] for c in cases if c["speaker"] == "S01"]
s02 = [c["file"].split("/")[-1] for c in cases if c["speaker"] == "S02"]
problems = []
plain_rows, eval_rows = rows(plain), rows(evaluated)
problems += [f"{n} not listed, or listed sealed" for n in s01 if plain_rows.get(n, "sealed") == "sealed"]
problems += [f"{n} not sealed-skipped" for n in s02 if plain_rows.get(n) != "sealed"]
if f"| sealed-skipped | {len(s02)} | {len(s02)} |" not in plain:
    problems.append(f"no sealed-skipped count of {len(s02)}")
if "## Flips: 0" not in plain:
    problems.append("flips not 0")
if "HOLDOUT EVALUATION" not in evaluated:
    problems.append("the --evaluate report lacks HOLDOUT EVALUATION")
problems += [f"{n} not scored under --evaluate" for n in s02 if eval_rows.get(n, "sealed") == "sealed"]
print("; ".join(problems) if problems else
      f"ok {len(s01)} S01 cases listed, 0 flips, {len(s02)} S02 cases sealed-skipped; with --evaluate HOLDOUT EVALUATION and all scored")
EOF
)
case "$report" in ok*) echo "  joined: ${report#ok }" ;; *) first "$report" ;; esac
verdict 10

# A11
cp "$PIN" .scratch/r5/pin-baselined.json
py "$ASSEMBLE" --make-test-store .scratch/r5/store --live-finals .scratch/r5/pin-baselined.json > "$LOG/a11-make.out" 2>&1 \
  || first "--make-test-store --live-finals exit $?"
altered=$(sed -n 's/^live finals: .*; \(.*\) altered on purpose$/\1/p' "$LOG/a11-make.out")
py "$ASSEMBLE" --agreement .scratch/r5/store --pin .scratch/r5/pin-baselined.json > "$LOG/a11.out" 2>&1
rc=$?
[ "$rc" -eq 0 ] || first "--agreement exit $rc"
has '^agreement: [0-9]+ agree, 1 disagree, ' "$LOG/a11.out" || first "not exactly 1 disagreement: $(grep '^agreement:' "$LOG/a11.out")"
{ [ "$(grep -c '^DISAGREE: ' "$LOG/a11.out")" -eq 1 ] && has "^DISAGREE: $altered: device \[.*\] desktop \[.*\]$" "$LOG/a11.out"; } \
  || first "the disagreement is not the altered take $altered with its two finals"
grep -E '^(DISAGREE|agreement|device libvosk|desktop libvosk)' "$LOG/a11.out" | sed 's/^/  /'
verdict 11

# A12
wavs=$(git diff --name-only main...HEAD | grep -ci '\.wav$' || true)
[ "$wavs" = "0" ] || first "git diff --name-only main...HEAD names $wavs .wav file(s)"
[ -z "$(ls "Tests~/Fixtures/audio/human")" ] || first "ls Tests~/Fixtures/audio/human prints files"
[ -z "$(git diff --stat main...HEAD -- "Tests~/Fixtures/audio" "NativeBridge~/harness/expectations.json")" ] \
  || first "the branch changes Tests~/Fixtures/audio or expectations.json"
git status --short > "$LOG/status-after.txt"
cmp -s "$LOG/status-before.txt" "$LOG/status-after.txt" \
  || first "the runs changed git status outside .scratch/: $(diff "$LOG/status-before.txt" "$LOG/status-after.txt" | head -3)"
! git status --short --untracked-files=all | grep -qi '\.wav' || first "git status shows a .wav"
[ -z "$(git diff main -- "Tests~/Fixtures/audio" "NativeBridge~/harness/expectations.json")$(git status --short --untracked-files=all -- "Tests~/Fixtures/audio" "NativeBridge~/harness/expectations.json")" ] \
  || first "the working tree's Tests~/Fixtures/audio or expectations.json differs from main"
echo "  git status --short: $(wc -l < "$LOG/status-before.txt") path(s) before the runs and the same after (0 once committed)"
verdict 12

exit "$FAILED"
