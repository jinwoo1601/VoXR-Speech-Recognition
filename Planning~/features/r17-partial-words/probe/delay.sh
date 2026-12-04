#!/usr/bin/env bash
# Probe: does a lower incremental-determinization delay close the words-on lag?
set -u
P=.scratch/r17-partial-words/proto
for spec in "2 1" "10 5"; do
  set -- $spec
  M="$P/model-d$1"
  rm -rf "$M"
  cp -r NativeBridge~/vendor/overlaid/continuous-default "$M"
  printf -- '--determinize-max-delay=%s\n--determinize-min-chunk-size=%s\n' "$1" "$2" >> "$M/conf/model.conf"
  python3 -I -c "import json,sys;p=json.load(open(sys.argv[1],encoding='utf-8'));p['modelConf']=open(sys.argv[2],'rb').read().decode('utf-8');open(sys.argv[3],'w',encoding='utf-8',newline='\n').write(json.dumps(p,indent=4))" \
    NativeBridge~/harness/expectations.json "$M/conf/model.conf" "$P/pin-d$1.json"
  (cd NativeBridge~ && ./build-windows/bin/vosk-bridge-harness.exe --model "../$M" --fixtures "../Tests~/Fixtures/audio/tts" \
    --manifest "../$P/pin-d$1.json" --partial-words --dump "../$P/on-d$1.jsonl" > "../$P/on-d$1.json" 2> "../$P/pairs-d$1.txt")
  echo "delay $1 chunk $2: harness exit $?"
  grep -E '"(passed|failed)"' "$P/on-d$1.json"
  python3 "Planning~/features/r17-partial-words/probe/pairs.py" "$P/pairs-d$1.txt" | head -2
done
