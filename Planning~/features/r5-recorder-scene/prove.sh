#!/usr/bin/env bash
# =============================================================================
# Purpose:  Run every Run proof of the r5-recorder-scene requirements (A1-A12) as written, and print PASS or FAIL per criterion
# Layer:    Planning.R5RecorderScene
# Owns:     (script, no public types)
# Depends:  recorder/compile (A1), recorder/driver, Tests~/Fixtures/speakers.py and assemble.py; the .NET SDK 10; no Unity, no device
# =============================================================================
# Run from the tree root in Git Bash: bash Planning~/features/r5-recorder-scene/prove.sh
# It writes only under .scratch/, and exits 1 on any FAIL. A2 runs last, so it also sees that the
# other runs left git status as it was. Lines starting with two spaces report what a criterion shows.
# A10, A13, A14 and the Agent halves of A8 and A12 are judged by an agent, not here.
set -uo pipefail

[ -f "Tests~/Fixtures/assemble.py" ] || { echo "prove.sh: run from the tree root" >&2; exit 2; }

HERE="Planning~/features/r5-recorder-scene"
REC="$HERE/recorder"
ASSEMBLE="Tests~/Fixtures/assemble.py"
SPEAKERS="Tests~/Fixtures/speakers.py"
OUT=.scratch/r5-recorder
LOG=$OUT/prove
STORE=$OUT/store
SESSION=$STORE/sessions/S01-quiet-1
CASES=$OUT/cases
FAILED=0
why=""

first() { [ -n "$why" ] || why="$1"; }
verdict() {
  if [ -z "$why" ]; then echo "PASS A$1"; else echo "FAIL A$1: $why"; FAILED=1; fi
  why=""
}
fresh() { if [ -e "$1" ]; then find "$1" -mindepth 1 -delete; fi; mkdir -p "$1"; }
has() { grep -Eq "$1" "$2"; }
abs() { cygpath -am "$1"; }
listing() { (cd "$1" && find . -type f | LC_ALL=C sort | xargs -d '\n' sha256sum); }
driver_case() {
  has "^PASS $1\$" "$LOG/driver.out" \
    || first "the driver's $1 case: $(grep -m1 "^FAIL $1" "$LOG/driver.out" || echo 'did not run')"
}
splits() {
  if [ -f "$SPEAKERS" ]; then
    py "$SPEAKERS" "$@"
  else
    echo "Tests~/Fixtures/speakers.py is not there yet"
    return 3
  fi
}

fresh "$OUT"
mkdir -p "$LOG"
git status --short --untracked-files=all > "$LOG/status-before.txt"

# A1
EDITOR_PROJ="$REC/compile/R5Recorder.Editor.csproj"
dotnet build "$EDITOR_PROJ" --artifacts-path .scratch/r5-recorder-compile -nologo > "$LOG/a1.out" 2>&1 \
  || first "dotnet build exit $?"
has '^Build succeeded' "$LOG/a1.out" || first "no 'Build succeeded' line"
has '^ +0 Error\(s\)' "$LOG/a1.out" || first "not '0 Error(s)': $(grep -m1 ' error ' "$LOG/a1.out")"
for asm in Runtime R5Recorder.Core R5Recorder R5Recorder.Editor; do
  [ -f ".scratch/r5-recorder-compile/bin/R5Recorder.Editor/debug/Jinwoo1601.VoXR.$asm.dll" ] \
    || first "no Jinwoo1601.VoXR.$asm.dll built"
done
grep -v 'InternalsVisibleTo("Jinwoo1601.VoXR.R5Recorder")' Runtime/AssemblyInfo.cs > "$OUT/AssemblyInfo-without-grant.cs"
removed=$(diff --strip-trailing-cr Runtime/AssemblyInfo.cs "$OUT/AssemblyInfo-without-grant.cs" | grep -c '^<')
[ "$removed" -eq 1 ] || first "$removed lines of Runtime/AssemblyInfo.cs hold the grant, not 1"
dotnet build "$EDITOR_PROJ" --artifacts-path .scratch/r5-recorder-compile-without-grant \
  -p:RuntimeAssemblyInfo="$(abs "$OUT/AssemblyInfo-without-grant.cs")" -nologo > "$LOG/a1-without.out" 2>&1
rc=$?
[ "$rc" -ne 0 ] || first "without the grant line the build exits 0"
has 'error CS0122' "$LOG/a1-without.out" || first "without the grant line no CS0122 error"
echo "  with the grant: $(grep -m1 '^Build succeeded' "$LOG/a1.out"), $(grep -m1 -E '^ +[0-9]+ Error\(s\)' "$LOG/a1.out" | tr -s ' ' | sed 's/^ //')"
echo "  without it: exit $rc, $(grep -o '[A-Za-z0-9]*\.cs([0-9,]*): error CS0122' "$LOG/a1-without.out" | sort -u | wc -l) CS0122 error(s), the first: $(grep -m1 -o 'R5Tap.cs([0-9,]*): error CS0122: [^[]*' "$LOG/a1-without.out")"
verdict 1

dotnet run --project "$REC/driver/R5Driver.csproj" --artifacts-path .scratch/r5-recorder-driver -- --out "$OUT" \
  > "$LOG/driver.out" 2>&1
driver_rc=$?
splits "$CASES" --seed 20261214 --pilot S02 S03 S04 S05 S06 S07 > "$LOG/cases-speakers.out" 2>&1
fresh "$OUT/cases-out"
py "$ASSEMBLE" "$CASES" --out "$OUT/cases-out" > "$LOG/cases-assemble.out" 2>&1
cases_rc=$?
cases_ok() {
  [ "$cases_rc" -eq 0 ] || first "the driver's case sessions do not assemble (exit $cases_rc): $(grep -m1 -E 'refused|not there' "$LOG/cases-assemble.out" "$LOG/cases-speakers.out")"
}

# A3
driver_case store
missing=$(sed -n 's/^missing prompt: \(.*\)$/\1/p' "$LOG/driver.out")
splits "$STORE" --seed 20261214 --pilot S01 > "$LOG/a3-speakers.out" 2>&1 \
  || first "the split writer: $(tail -1 "$LOG/a3-speakers.out")"
fresh "$OUT/out"
py "$ASSEMBLE" "$STORE" --out "$OUT/out" > "$LOG/a3.out" 2>&1
store_rc=$?
[ "$store_rc" -eq 0 ] || first "assemble exit $store_rc: $(grep -m1 refused "$LOG/a3.out")"
[ "$(grep -c '^missing: ' "$LOG/a3.out")" -eq 1 ] || first "$(grep -c '^missing: ' "$LOG/a3.out") missing: lines, not 1"
[ -n "$missing" ] && has "^missing: $missing\$" "$LOG/a3.out" || first "no 'missing: $missing' line for the prompt left without an ok take"
named=$(py -B - "$OUT/out/manifest.json" <<'EOF'
import json, sys
cases = json.loads(open(sys.argv[1], encoding="utf-8").read())["cases"]
wrong = [c["file"] for c in cases if c["session"] != "S01-quiet-1" or not c["file"].startswith("sessions/S01-quiet-1/")]
print(f"{len(cases)} {len(wrong)}")
EOF
)
[ "${named#* }" = "0" ] && [ "${named% *}" -gt 0 ] || first "manifest cases not naming S01-quiet-1: ${named#* } of ${named% *}"
(cd "$SESSION" && sha256sum -c sha256.txt) > "$LOG/a3-sha.out" 2>&1 || first "sha256sum -c exit $?"
oks=$(grep -c ': OK$' "$LOG/a3-sha.out")
listed=$(grep -c . "$SESSION/sha256.txt")
wavs=$(find "$SESSION" -name '*.wav' | wc -l)
[ "$oks" -eq "$listed" ] && [ "$oks" -eq "$wavs" ] || first "sha256sum -c: $oks OK of $listed listed, $wavs WAVs"
echo "  assemble: exit $store_rc; $(grep '^missing: ' "$LOG/a3.out"); $(grep '^assembled: ' "$LOG/a3.out" | sed 's/ -> .*//'); every case names S01-quiet-1"
echo "  sha256sum -c sha256.txt in $SESSION: $oks of $listed OK"
verdict 3

# A4
driver_case sample-exact
cross=$(py -B - "$OUT/a4/stream.f32" "$OUT/a4/positions.json" <<'EOF'
import json, sys, wave
from array import array
stream = array("f")
stream.frombytes(open(sys.argv[1], "rb").read())
pos = json.loads(open(sys.argv[2], encoding="utf-8").read())
folder, name = pos["wav"].rsplit("/", 1)
with wave.open(pos["wav"]) as w:
    shape = (w.getframerate(), w.getnchannels(), w.getsampwidth())
    pcm = array("h", w.readframes(w.getnframes()))
record = next(r for r in map(json.loads, open(folder + "/log.jsonl", encoding="utf-8")) if r.get("file") == name)
take = stream[:len(pcm)]
expected = [round(max(-1.0, min(1.0, x)) * 32767) for x in take]
beyond = sum(1 for x in take if abs(x) > 1)
problems = []
if shape != (48000, 1, 2): problems.append(f"WAV shape {shape}")
if list(pcm) != expected: problems.append(f"{sum(a != b for a, b in zip(pcm, expected))} samples differ from round(clamp(x) * 32767)")
if record["clipped"] != beyond: problems.append(f"clipped {record['clipped']}, {beyond} beyond")
if (record["cue"], record["done"]) != (pos["cue"], pos["press"]): problems.append(f"cue/done {record['cue']}/{record['done']}, fed {pos['cue']}/{pos['press']}")
if record["cue"] < 24000: problems.append(f"cue {record['cue']} < 24000")
if record["samples"] - record["done"] != 48000: problems.append(f"{record['samples'] - record['done']} samples after done")
if record["samples"] != len(pcm): problems.append(f"samples {record['samples']}, WAV {len(pcm)}")
print("; ".join(problems) if problems else
      f"ok Python: {len(pcm)} samples equal round(clamp(x, -1, 1) * 32767); clipped {beyond}; cue {record['cue']}; done {record['done']}; tail {record['samples'] - record['done']}")
EOF
)
case "$cross" in ok*) echo "  ${cross#ok }" ;; *) first "the Python cross-check: $cross" ;; esac
grep -E '^ok sample-exact: (all|clipped|cue)' "$LOG/driver.out" | sed 's/^/  /'
verdict 4

# A5
driver_case grammar
n=$(py -B -c 'import json; print(len(json.loads(open("NativeBridge~/harness/expectations.json", encoding="utf-8").read())["grammar"]))')
has "^grammar matches pin \($n entries\)\$" "$LOG/driver.out" || first "no 'grammar matches pin ($n entries)' line"
grep '^grammar matches pin' "$LOG/driver.out" | sed 's/^/  /'
header=$(py -B - "$OUT/grammar.json" "$SESSION/log.jsonl" <<'EOF'
import hashlib, json, sys
sys.path.insert(0, "Tests~/Fixtures")
from assemble import CAPTURE, HEADER_KEYS
text = open(sys.argv[1], "rb").read()
pin = json.loads(open("NativeBridge~/harness/expectations.json", encoding="utf-8").read())["grammar"]
header = json.loads(open(sys.argv[2], encoding="utf-8").readline())
prompts = open("Tests~/Fixtures/prompts-pilot.json", "rb").read().replace(b"\r\n", b"\n")
problems = []
if json.loads(text) != pin: problems.append("the grammar text given to the bridge is not the pin's list")
if hashlib.sha256(text).hexdigest() != header["grammarSha256"]: problems.append("grammarSha256 is not the SHA-256 of that text")
if hashlib.sha256(json.dumps(pin).encode()).hexdigest() != header["grammarSha256"]: problems.append("grammarSha256 is not sha256(json.dumps(pin))")
if hashlib.sha256(prompts).hexdigest() != header["promptsSha256"]: problems.append("promptsSha256 is not the CRLF-to-LF hash of prompts-pilot.json")
lacking = sorted(set(HEADER_KEYS) - set(header))
if lacking: problems.append("the header lacks " + ", ".join(lacking))
if json.dumps(header.get("capture")) != json.dumps(CAPTURE): problems.append(f"capture is {json.dumps(header.get('capture'))}")
print("; ".join(problems) if problems else
      f"ok Python: the text given to the bridge parses to the pin's {len(pin)} entries and hashes to grammarSha256; "
      f"promptsSha256 is the CRLF-to-LF hash; all {len(HEADER_KEYS)} header keys; capture is exactly {json.dumps(CAPTURE)}")
EOF
)
case "$header" in ok*) echo "  ${header#ok }" ;; *) first "$header" ;; esac
[ "$store_rc" -eq 0 ] || first "the A3 assembly did not accept the session's header"
verdict 5

# A6
driver_case order
grep -E '^ok order: ' "$LOG/driver.out" | sed 's/^ok order: /  /'
grep -E '^  S01 starts' "$LOG/driver.out"
verdict 6

# A7
driver_case retake
cases_ok
listing "$OUT/retake-before/S02-quiet-1" > "$LOG/a7-before.txt"
listing "$OUT/retake-after/S02-quiet-1" > "$LOG/a7-after.txt"
gone=$(diff "$LOG/a7-before.txt" "$LOG/a7-after.txt" | grep '^<' | grep -v -E '[ *]\./(log\.jsonl|sha256\.txt)$')
added=$(diff "$LOG/a7-before.txt" "$LOG/a7-after.txt" | grep '^>' | grep -c '\.wav$')
[ -z "$gone" ] || first "a take file changed or went: $gone"
[ "$added" -eq 1 ] || first "$added take files added across the Redo, not 1"
for f in log.jsonl sha256.txt; do
  size=$(stat -c %s "$OUT/retake-before/S02-quiet-1/$f")
  head -c "$size" "$OUT/retake-after/S02-quiet-1/$f" | cmp -s - "$OUT/retake-before/S02-quiet-1/$f" \
    || first "$f was rewritten, not appended to"
done
echo "  SHA-256 listing across take 2's Redo (diff before after; log.jsonl and sha256.txt only grew):"
diff "$LOG/a7-before.txt" "$LOG/a7-after.txt" | grep '^[<>]' | sed 's/^/    /'
verdict 7

# A8
driver_case silence
cases_ok
grep -E '^ok silence: (silence:|the split prompt shows)' "$LOG/driver.out" | sed 's/^ok silence: /  /'
verdict 8

# A9
splits --self-check > "$LOG/a9.out" 2>&1 || first "--self-check: $(grep -m1 -E '^FAIL|not there' "$LOG/a9.out")"
has '^self-check: ([0-9]+)/\1 ok$' "$LOG/a9.out" || first "not every self-check line ok: $(grep '^self-check' "$LOG/a9.out")"
[ -f "$STORE/speakers.json" ] || first "the A3 store has no speakers.json from the writer"
grep -E '^(ok|self-check)' "$LOG/a9.out" | sed 's/^/  /'
echo "  the A3 store's speakers.json, from the writer: $(tr -d '\n ' < "$STORE/speakers.json" 2>/dev/null)"
verdict 9

# A11
driver_case liveness
cases_ok
grep -E '^ok liveness: ' "$LOG/driver.out" | sed 's/^ok liveness: /  /'
verdict 11

# A12
driver_case condition
cases_ok
grep -E '^  S06-' "$LOG/driver.out"
echo "  the case sessions assemble: exit $cases_rc; $(grep '^assembled: ' "$LOG/cases-assemble.out" | sed 's/ -> .*//')"
verdict 12

# A2
outside=$( { git diff --name-only main...HEAD; git diff --name-only main; git ls-files --others --exclude-standard; } \
  | grep -v '~/' | sed '/^$/d' | LC_ALL=C sort -u | tr '\n' ' ' | sed 's/ $//')
[ "$outside" = "Runtime/AssemblyInfo.cs" ] || first "outside the ~ folders the change holds: '$outside'"
public=$( { git diff main...HEAD -- Runtime/; git diff main -- Runtime/; } | grep -E '^\+.*\bpublic\b')
[ -z "$public" ] || first "Runtime/ gains a public line: $public"
[ -z "$(git ls-files --others --exclude-standard -- Runtime/)" ] || first "Runtime/ holds an untracked file"
pinned=("Tests~/Fixtures/audio" "Tests~/Fixtures/assemble.py" "Tests~/Fixtures/prompts-pilot.json" "NativeBridge~/harness/expectations.json")
[ -z "$(git diff --stat main...HEAD -- "${pinned[@]}")$(git diff --stat main -- "${pinned[@]}")$(git ls-files --others --exclude-standard -- "${pinned[@]}")" ] \
  || first "the change touches the fixture audio, assemble.py, prompts-pilot.json or expectations.json"
wavs=$( { git diff --name-only main...HEAD; git diff --name-only main; git ls-files --others --exclude-standard; } | grep -ci '\.wav$')
[ "$wavs" = "0" ] || first "the change names $wavs .wav file(s)"
git status --short --untracked-files=all > "$LOG/status-after.txt"
cmp -s "$LOG/status-before.txt" "$LOG/status-after.txt" \
  || first "the runs changed git status outside .scratch/: $(diff "$LOG/status-before.txt" "$LOG/status-after.txt" | head -3)"
echo "  main...HEAD outside ~/: '$(git diff --name-only main...HEAD | grep -v '~/' | tr '\n' ' ' | sed 's/ $//')'; with the working tree: '$outside'"
echo "  public lines added in Runtime/: $(printf '%s' "$public" | grep -c .); the pinned fixtures unchanged; .wav files in the change: $wavs"
echo "  git status --short: $(wc -l < "$LOG/status-before.txt") path(s) before the runs and the same after"
verdict 2

[ "$driver_rc" -eq 0 ] || { echo "FAIL: the driver exited $driver_rc: $(grep -m1 '^FAIL' "$LOG/driver.out")"; FAILED=1; }
exit "$FAILED"
