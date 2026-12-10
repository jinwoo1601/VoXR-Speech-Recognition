#!/usr/bin/env bash
# =============================================================================
# Purpose:  Run script for the paired A/B: two arms of bench.sh's configuration flags (--a, --b) on the same audio under the same shared flags, run interleaved and repeated (repeat k runs A then B for odd k, B then A for even k), each run in <out>/<arm>-r<k>/ with its stdout in <out>/<arm>-r<k>.log, each logged to <out>/runs.tsv; a failing run names its arm and repeat and exits with its code, writing no ab-report.md; then --bench ab from <out>/A-r1/stage writes <out>/ab-report.md and the script exits 0 whichever verdict; bench.sh's inputs --grammar, --manifest, --negatives, --fixtures and --fixtures-root are shared flags, refused with --voices, and --pin an arm flag that reaches the arm's harness (issue-208-bench-inputs)
# Layer:    Planning.AbRig
# Owns:     (script, no public types)
# Depends:  bench.sh, BenchAb
# =============================================================================
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

die() {
  echo "bench-ab.sh: $1" >&2
  exit 2
}

ARM_FLAGS=" --ref --buffer --window --profile --mode --gain --pin "
SHARED_FLAGS=" --out --repeats --paced --condition --seed --voices --audio-root --grammar --manifest --negatives --fixtures --fixtures-root "

A="" B="" HAVE_A="" HAVE_B="" OUT="" REPEATS="" PACED="" CONDITION="" SEED="" VOICES="" AUDIO_ROOT=""
GRAMMAR="" MANIFEST="" NEGATIVES="" FIXTURES="" FIXTURES_ROOT=""

take() {
  [ -z "${!1}" ] || die "$2 given twice"
  case "$3" in "" | --*) die "$2 needs a value" ;; esac
  printf -v "$1" '%s' "$3"
}

while [ $# -gt 0 ]; do
  opt="$1"
  case "$opt" in
    --paced)
      [ -z "$PACED" ] || die "--paced given twice"; PACED=1; shift; continue ;;
    --a | --b | --out | --repeats | --condition | --seed | --voices | --audio-root \
      | --grammar | --manifest | --negatives | --fixtures | --fixtures-root)
      [ $# -ge 2 ] || die "$opt needs a value" ;;
    *) die "unknown argument: $opt" ;;
  esac
  case "$opt" in
    --a) [ -z "$HAVE_A" ] || die "--a given twice"; A="$2"; HAVE_A=1 ;;
    --b) [ -z "$HAVE_B" ] || die "--b given twice"; B="$2"; HAVE_B=1 ;;
    --out) take OUT "$opt" "$2" ;;
    --repeats) take REPEATS "$opt" "$2" ;;
    --condition) take CONDITION "$opt" "$2" ;;
    --seed) take SEED "$opt" "$2" ;;
    --voices) take VOICES "$opt" "$2" ;;
    --audio-root) take AUDIO_ROOT "$opt" "$2" ;;
    --grammar) take GRAMMAR "$opt" "$2" ;;
    --manifest) take MANIFEST "$opt" "$2" ;;
    --negatives) take NEGATIVES "$opt" "$2" ;;
    --fixtures) take FIXTURES "$opt" "$2" ;;
    --fixtures-root) take FIXTURES_ROOT "$opt" "$2" ;;
  esac
  shift 2
done

[ -n "$HAVE_A" ] || die "--a is required: arm A's flags, quoted (\"\" for bench.sh's defaults)"
[ -n "$HAVE_B" ] || die "--b is required: arm B's flags, quoted (\"\" for bench.sh's defaults)"

check_arm() {
  local name="$1" i w seen=" "
  local -a words=()
  read -r -a words <<<"$2" || true
  for ((i = 0; i < ${#words[@]}; i += 2)); do
    w="${words[i]}"
    case "$SHARED_FLAGS" in
      *" $w "*) die "arm $name names the shared flag $w: shared flags apply to both arms alike and go outside --a and --b" ;;
    esac
    case "$ARM_FLAGS" in
      *" $w "*) ;;
      *) die "arm $name: $w is not an arm flag: an arm varies only$ARM_FLAGS(requirements §2 In 2)" ;;
    esac
    case "$seen" in *" $w "*) die "arm $name: $w given twice" ;; esac
    seen="$seen$w "
    [ $((i + 1)) -lt ${#words[@]} ] || die "arm $name: $w needs a value"
    case "${words[i + 1]}" in --*) die "arm $name: $w needs a value" ;; esac
  done
}
check_arm A "$A"
check_arm B "$B"

[ -z "$SEED" ] || [ -n "$CONDITION" ] || die "--seed needs --condition"
[ -z "$CONDITION" ] || [ -n "$SEED" ] || die "--condition needs --seed"
[ -z "$AUDIO_ROOT" ] || [ -n "$CONDITION$VOICES" ] || die "--audio-root needs --voices or --condition"
[ -z "$PACED" ] || [ "$CONDITION" != grid ] || die "--condition grid with --paced: pacing the grid is refused (adr-0003); name one condition"
[ -z "$VOICES" ] || [ -z "$PACED" ] || die "--voices with --paced: paced voices are refused (adr-0003)"
[ -z "$VOICES" ] || [ -z "$GRAMMAR$MANIFEST$NEGATIVES$FIXTURES$FIXTURES_ROOT" ] ||
  die "--voices with --grammar, --manifest, --negatives, --fixtures or --fixtures-root: the voiced set renders the demo corpus only"
if [ -z "$REPEATS" ]; then
  if [ -n "$PACED" ]; then REPEATS=3; else REPEATS=1; fi
fi
[[ $REPEATS =~ ^[1-9][0-9]*$ ]] || die "--repeats must be a positive integer: $REPEATS"
[ -z "$PACED" ] || [ "$REPEATS" -ge 2 ] ||
  die "--paced with --repeats $REPEATS: a paced A/B needs at least 2 repeats, since the compute part's spread needs two"
OUT="${OUT:-.scratch/bench-ab}"
OUT="${OUT%/}"
{ [[ $OUT == .scratch/?* ]] && [[ $OUT != *..* ]]; } ||
  die "--out must lie under .scratch/ (each run's conditioned or voiced audio and pin copy are written there): $OUT"

SHARED=()
[ -z "$PACED" ] || SHARED+=(--paced)
[ -z "$CONDITION" ] || SHARED+=(--condition "$CONDITION" --seed "$SEED")
[ -z "$VOICES" ] || SHARED+=(--voices "$VOICES")
[ -z "$AUDIO_ROOT" ] || SHARED+=(--audio-root "$AUDIO_ROOT")
[ -z "$GRAMMAR" ] || SHARED+=(--grammar "$GRAMMAR")
[ -z "$MANIFEST" ] || SHARED+=(--manifest "$MANIFEST")
[ -z "$NEGATIVES" ] || SHARED+=(--negatives "$NEGATIVES")
[ -z "$FIXTURES" ] || SHARED+=(--fixtures "$FIXTURES")
[ -z "$FIXTURES_ROOT" ] || SHARED+=(--fixtures-root "$FIXTURES_ROOT")
ARM_A=() ARM_B=()
read -r -a ARM_A <<<"$A" || true
read -r -a ARM_B <<<"$B" || true

mkdir -p "$OUT"
find "$OUT" -maxdepth 1 \( -name runs.tsv -o -name ab-report.md \) -delete
printf 'arm\trepeat\tstart\texit\n' >"$OUT/runs.tsv"

for ((k = 1; k <= REPEATS; k++)); do
  if ((k % 2 == 1)); then order="A B"; else order="B A"; fi
  for arm in $order; do
    if [ "$arm" = A ]; then words=("${ARM_A[@]}"); else words=("${ARM_B[@]}"); fi
    run="$OUT/$arm-r$k"
    start="$(date -u +%Y-%m-%dT%H:%M:%SZ)"
    echo "bench-ab.sh: arm $arm, repeat $k of $REPEATS, $start: bench.sh ${words[*]} ${SHARED[*]} --out $run > $run.log"
    rc=0
    env -u MSYS_NO_PATHCONV bash "$HERE/bench.sh" "${words[@]}" "${SHARED[@]}" --out "$run" >"$run.log" || rc=$?
    printf '%s\t%s\t%s\t%s\n' "$arm" "$k" "$start" "$rc" >>"$OUT/runs.tsv"
    if [ "$rc" -ne 0 ]; then
      echo "bench-ab.sh: arm $arm, repeat $k: bench.sh exit $rc: no comparison, no ab-report.md" >&2
      exit "$rc"
    fi
  done
done

abspath() {
  if command -v cygpath >/dev/null 2>&1; then
    cygpath -am "$1"
  else
    case "$1" in
      /*) printf '%s\n' "$1" ;;
      *) printf '%s\n' "$PWD/$1" ;;
    esac
  fi
}

OUT_W="$(abspath "$OUT")"
(cd "$OUT/A-r1/stage" && dotnet run --no-build -- --bench ab --out "$OUT_W" --runs "$OUT_W/runs.tsv" \
  --a "$A" --b "$B" --repeats "$REPEATS" ${PACED:+--paced} \
  ${CONDITION:+--condition "$CONDITION" --seed "$SEED"} ${VOICES:+--voices "$VOICES"} \
  ${AUDIO_ROOT:+--audio-root "$AUDIO_ROOT"} ${GRAMMAR:+--grammar-path "$GRAMMAR"} ${MANIFEST:+--manifest "$MANIFEST"} \
  ${NEGATIVES:+--negatives "$NEGATIVES"} ${FIXTURES:+--fixtures "$FIXTURES"} ${FIXTURES_ROOT:+--fixtures-root "$FIXTURES_ROOT"}) || exit $?

echo "$OUT_W/ab-report.md"
exit 0
