#!/usr/bin/env python3
# =============================================================================
# Purpose:  Rendering the bench's voiced set into the add-on cache with Kokoro or the Piper stand-in, each case's `respell` words spoken as respelt, and its known-value self-check (--self-check)
# Layer:    Tests.Fixtures
# Owns:     (script, no public types)
# Depends:  generate (build_case, write_wav, read_pcm, speech_truth, synth, silence, TruthStop); numpy, soxr; kokoro, misaki for --engine kokoro and --live (venv-installed by voices.sh)
# =============================================================================

import argparse
import hashlib
import importlib.metadata
import json
import math
import shutil
import sys
import tempfile
import types
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import generate
import numpy as np
import soxr

IDS = ["af_heart", "af_bella", "af_nicole", "af_sarah", "bf_emma", "bf_isabella",
       "am_michael", "am_fenrir", "am_puck", "bm_george", "bm_fable", "bm_lewis"]
PIPER_VOICE = "en_US-lessac-medium"
KOKORO_SOURCE = "huggingface.co/hexgrad/Kokoro-82M (packs by inference)"
KOKORO_RATE = 24000
TEMPO = {"af_bella": 0.8, "af_heart": 0.8, "af_sarah": 0.8, "am_fenrir": 0.8, "am_puck": 0.85}
SPEEDS = (9, 11)
FRAME_TOLERANCE = 960
ATTEMPTS = 5


def unspoken(tokens):
    return [text for text, phonemes in tokens
            if any(ch.isalnum() for ch in text) and (not phonemes or "❓" in phonemes)]


def gpl_dists(names):
    return [n for n in names if "espeak" in n.lower() or "phonemizer" in n.lower()]


def pick(spec):
    if spec == "all":
        return list(IDS)
    named = []
    for x in spec.split(","):
        if x not in IDS:
            raise ValueError(f'voices: unknown voice "{x}": valid: {", ".join(IDS)}')
        if x in named:
            raise ValueError(f'voices: voice "{x}" named twice')
        named.append(x)
    return [vid for vid in IDS if vid in named]


def pause(case):
    return case.get("category") in ("pause-lead", "ladder")


def voiced_set(pauses=False):
    corpus = json.loads((HERE / "audio" / "manifest.json").read_text(encoding="utf-8"))
    negatives = json.loads(
        (HERE / "audio" / "negatives" / "manifest.json").read_text(encoding="utf-8"))
    positives = [c for c in corpus["cases"]
                 if (pauses or not pause(c)) and (c.get("phrase") or c.get("segments"))]
    return positives, negatives["cases"]


def stem(case):
    return Path(case["file"]).name.removesuffix(".wav")


def texts(case):
    return case["segments"] if case.get("segments") else [case["phrase"]]


def respelt(case, text):
    respell = case.get("respell", {})
    return " ".join(respell.get(word, word) for word in text.split(" "))


def lang(vid):
    return "a" if vid.startswith(("af_", "am_")) else "b"


def sha256(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def stop(message):
    print(message, file=sys.stderr)
    sys.exit(2)


def g2p(code):
    from misaki import en
    return en.G2P(trf=False, british=code == "b", fallback=None)


def heard(convert, text):
    return unspoken([(t.text, t.phonemes) for t in convert(text)[1]])


def refusals(code, convert, cases):
    lines = []
    for case in cases:
        for text in (respelt(case, t) for t in texts(case)):
            words = heard(convert, text)
            if words:
                lines.append(f'voices: {code}: "{text}": no phonemes for: {", ".join(words)}; '
                             f'respell it in the case\'s "respell" key, as {{"{words[0]}": "<spoken text>"}}')
    return lines


def clip(case, path, spans):
    entry = {k: case[k] for k in ("file", "phrase", "segments", "gapSeconds", "peak", "respell",
                                  "leadSilenceSeconds", "noiseFloorDbfs")
             if k in case}
    entry["speech"] = [{"start": s, "end": e} for s, e in spans]
    entry["realizedPeak"] = round(max(abs(v) for v in generate.read_pcm(path)) / 32767, 6)
    entry["sha256"] = sha256(path)
    return entry


def gated(case, x):
    if "noiseFloorDbfs" in case:
        return x
    above = np.flatnonzero(np.abs(np.round(np.clip(x, -1.0, 1.0) * 32767.0)) >= generate.TRUTH_FLOOR)
    if len(above) == 0:
        return x
    x = np.array(x, copy=True)
    x[above[-1] + 1:] = 0
    return x


def scaled(x, num, den=10):
    return (2 * den * x + num) // (2 * num)


def resampled(src, num, ks, den=10):
    # BenchConditions.Resample at the output samples ks, so the render sees what the speed stage will:
    # its product order, and a sequential sum (cumsum), since numpy's pairwise sum rounds differently.
    c = min(1.0, den / num)
    w = 32 / c
    x = ks * num / den
    j = np.ceil(x - w).astype(np.int64)[:, None] + np.arange(int(2 * w) + 2)[None, :]
    ok = (j >= 0) & (j <= len(src) - 1) & (j <= np.floor(x + w)[:, None])
    t = x[:, None] - j
    cw = np.cos(np.pi * t / w)
    terms = src[np.clip(j, 0, len(src) - 1)] * c * np.sinc(c * t) * (0.42 + 0.5 * cw + 0.08 * (2 * cw * cw - 1))
    return np.cumsum(np.where(ok, terms, 0.0), axis=1)[:, -1]


def unstable(pcm, end):
    src = np.asarray(pcm, dtype=np.float64) / 32768.0
    bad = []
    for f in SPEEDS:
        e = scaled(end, f)
        ks = np.arange(max(0, e - 4000), scaled(len(src), f) - scaled(generate.TARGET_RATE, f))
        above = np.flatnonzero(np.abs(np.trunc(resampled(src, f, ks) * 32768)) >= generate.TRUTH_FLOOR)
        diff = None if len(above) == 0 else e - int(ks[above[-1]]) - 1
        if diff is None or abs(diff) > FRAME_TOLERANCE:
            bad.append((f / 10, diff))
    return bad


def render(vid, cases, speak, root, head):
    voices = root / "voices"
    partial = voices / f".{vid}.partial"
    shutil.rmtree(partial, ignore_errors=True)
    partial.mkdir(parents=True)
    try:
        clips = []
        for case in cases:
            name = stem(case) + ".wav"
            for attempt in range(1, ATTEMPTS + 1):
                generate.write_wav(partial / name, gated(
                    case, generate.build_case(case, lambda text: speak(respelt(case, text)))))
                try:
                    spans = generate.speech_truth(dict(case, file=name), partial)
                except generate.TruthStop as refusal:
                    sys.exit(f"voices: {vid}: {name}: {refusal}")
                bad = unstable(generate.read_pcm(partial / name), spans[-1][1])
                if not bad:
                    break
                print(f"voices: {vid}: {name}: speed-stage truth unstable at "
                      + ", ".join(f"{v} (diff {d})" for v, d in bad)
                      + f"; synthesis {attempt}/{ATTEMPTS}", file=sys.stderr)
            else:
                sys.exit(f"voices: {vid}: {name}: speed-stage truth unstable in {ATTEMPTS} syntheses")
            clips.append(clip(case, partial / name, spans))
        held = {"pauses": True} if any(pause(c) for c in cases) else {}
        text = json.dumps(dict(head, **held, clips=clips), indent=2, ensure_ascii=False) + "\n"
        (partial / "voice.json").write_bytes(text.encode("utf-8"))
    except SystemExit:
        shutil.rmtree(partial, ignore_errors=True)
        raise
    target = voices / vid
    if target.exists():
        shutil.rmtree(target)
    partial.rename(target)
    digests = "\n".join(c["sha256"] for c in clips)
    print(f"voices: {vid}: {len(clips)} clips, "
          f"render {hashlib.sha256(digests.encode('utf-8')).hexdigest()[:12]}")


def kokoro_speaker(vid, pipeline, pack):
    def speak(text):
        results = list(pipeline(text, voice=str(pack), speed=TEMPO.get(vid, 1.0)))
        if len(results) != 1:
            sys.exit(f'voices: {vid}: "{text}": split into {len(results)} chunks')
        return soxr.resample(results[0].audio.numpy(), KOKORO_RATE, generate.TARGET_RATE)
    return speak


def render_kokoro(ids, cases, root, model_dir):
    gpl = gpl_dists([d.metadata["Name"] or "" for d in importlib.metadata.distributions()])
    if gpl:
        stop(f"voices: GPL fallback installed: {', '.join(gpl)}")
    config = model_dir / "config.json"
    weights = model_dir / "kokoro-v1_0.pth"
    packs = {vid: model_dir / "voices" / f"{vid}.pt" for vid in ids}
    for path in [config, weights, *packs.values()]:
        if not path.is_file():
            stop(f"voices: missing file: {path}")
    langs = sorted({lang(vid) for vid in ids})
    refused = [line for code in langs for line in refusals(code, g2p(code), cases)]
    for line in refused:
        print(line, file=sys.stderr)
    if refused:
        sys.exit(1)
    # kokoro/pipeline.py imports misaki.espeak unconditionally; voices.sh uninstalls that GPL fallback, so an empty module stands in.
    sys.modules.setdefault("misaki.espeak", types.ModuleType("misaki.espeak"))
    from kokoro import KModel, KPipeline
    model = KModel(config=str(config), model=str(weights))
    pipelines = {code: KPipeline(lang_code=code, model=model) for code in langs}
    head = {"licence": "Apache-2.0", "licenceSource": KOKORO_SOURCE, "engine": "kokoro",
            "kokoroVersion": importlib.metadata.version("kokoro"),
            "misakiVersion": importlib.metadata.version("misaki"),
            "modelSha256": sha256(weights)}
    for vid in ids:
        render(vid, cases, kokoro_speaker(vid, pipelines[lang(vid)], packs[vid]), root,
               {"id": vid, **head, "kokoroSpeed": str(TEMPO.get(vid, 1.0)),
                "voicePackSha256": sha256(packs[vid])})


def render_piper(ids, cases, root, piper_bin, data_dir):
    model = data_dir / f"{PIPER_VOICE}.onnx"
    for path in (Path(piper_bin), model):
        if not path.is_file():
            stop(f"voices: missing file: {path}")
    head = {"licence": "stand-in, not a Kokoro voice", "licenceSource": f"{PIPER_VOICE} (Piper)",
            "engine": "stand-in", "kokoroVersion": None, "misakiVersion": None, "kokoroSpeed": None,
            "modelSha256": sha256(model), "voicePackSha256": None}
    with tempfile.TemporaryDirectory() as d:
        tmp_path = Path(d) / "voxr_tts_tmp.wav"
        speak = lambda text: generate.synth(piper_bin, PIPER_VOICE, data_dir, text, tmp_path)
        for vid in ids:
            render(vid, cases, speak, root, {"id": vid, **head})


def toy_truth(case):
    speak = lambda text: np.full(4800, 0.5, dtype=np.float32)
    with tempfile.TemporaryDirectory() as d:
        generate.write_wav(Path(d) / case["file"], generate.build_case(case, speak))
        return generate.speech_truth(case, Path(d))


def toy_pcm(tail):
    L = int(generate.LEAD_SILENCE_S * generate.TARGET_RATE)
    x = np.zeros(L + 4800 + 3000 + generate.TARGET_RATE)
    x[L:L + 4800] = 0.5
    x[L + 4800:L + 7800] = tail * (-1.0) ** np.arange(3000)
    return np.round(x * 32767.0).astype(np.int64)


def rig_resampled(src, num, ks, den=10):
    # BenchConditions.Resample transcribed sample by sample, the reference the vectorized resampled() must equal bitwise.
    c = min(1.0, den / num)
    w = 32 / c
    out = []
    for k in ks:
        x = (int(k) * num) / den
        total = 0.0
        for j in range(max(0, math.ceil(x - w)), min(len(src) - 1, math.floor(x + w)) + 1):
            t = x - j
            z = c * t
            sinc = 1.0 if z == 0 else math.sin(math.pi * z) / (math.pi * z)
            cw = math.cos(math.pi * t / w)
            total += float(src[j]) * c * sinc * (0.42 + 0.5 * cw + 0.08 * (2 * cw * cw - 1))
        out.append(total)
    return out


def toy_g2p(text):
    return None, [types.SimpleNamespace(text=w, phonemes=None if w == "pdc" else "x")
                  for w in text.split()]


def refusal_text(spec):
    try:
        return pick(spec)
    except ValueError as refusal:
        return str(refusal)


def self_check(live):
    L = int(generate.LEAD_SILENCE_S * generate.TARGET_RATE)
    G = len(generate.silence(0.7))
    positives, negatives = voiced_set()
    paused, _ = voiced_set(pauses=True)
    corpus = json.loads((HERE / "audio" / "manifest.json").read_text(encoding="utf-8"))["cases"]
    noise = np.random.default_rng(7).integers(-20000, 20000, 600) / 32768.0
    toys = [
        ("unspoken open", lambda: unspoken([("open", "ˈOpən")]), []),
        ("unspoken None", lambda: unspoken([("zorblax", None)]), ["zorblax"]),
        ("unspoken empty", lambda: unspoken([("zorblax", "")]), ["zorblax"]),
        ("unspoken unknown mark", lambda: unspoken([("zorblax", "❓")]), ["zorblax"]),
        ("unspoken punctuation", lambda: unspoken([(",", None)]), []),
        ("gpl espeak and phonemizer",
         lambda: gpl_dists(["numpy", "espeakng-loader", "phonemizer-fork"]),
         ["espeakng-loader", "phonemizer-fork"]),
        ("gpl none", lambda: gpl_dists(["misaki"]), []),
        ("gpl case-blind", lambda: gpl_dists(["EspeakNG"]), ["EspeakNG"]),
        ("truth phrase",
         lambda: toy_truth({"file": "toy.wav", "phrase": "toy", "peak": 0.2}),
         [(L, L + 4800)]),
        ("truth split",
         lambda: toy_truth({"file": "toy.wav", "segments": ["a", "b"], "gapSeconds": 0.7,
                            "peak": 0.2}),
         [(L, L + 4800), (L + 4800 + G, L + 9600 + G)]),
        ("voiced set",
         lambda: (len(positives), len(negatives),
                  len({stem(c) for c in positives + negatives})),
         (15, 16, 31)),
        ("voiced set with the pauses",
         lambda: (len(paused), len(negatives), len({stem(c) for c in paused + negatives})),
         (51, 16, 67)),
        ("voiced set with the pauses keeps manifest order",
         lambda: [stem(c) for c in paused],
         [stem(c) for c in corpus if c.get("phrase") or c.get("segments")]),
        ("gate after the last sample at the floor",
         lambda: gated({}, np.array([0, 0.5, 0.009, 0.01, 0.009, 0.005])).tolist(),
         [0, 0.5, 0.009, 0.01, 0, 0]),
        ("speed stage keeps a sharp end", lambda: unstable(toy_pcm(0.0), L + 4800), []),
        ("speed stage loses a Nyquist tail at 1.1",
         lambda: [v for v, d in unstable(toy_pcm(0.0105), L + 4800 + 3000)], [1.1]),
        ("speed stage sums as the rig's Resample, bitwise",
         lambda: [f for f in SPEEDS
                  if resampled(noise, f, np.arange(500)).tolist() != rig_resampled(noise, f, range(500))],
         []),
        ("gate leaves a noise-floor case",
         lambda: gated({"noiseFloorDbfs": -60}, np.array([0.5, 0.009])).tolist(), [0.5, 0.009]),
        ("tempo as ruled", lambda: [str(TEMPO.get(v, 1.0)) for v in IDS],
         ["0.8", "0.8", "1.0", "0.8", "1.0", "1.0", "1.0", "0.8", "0.85", "1.0", "1.0", "1.0"]),
        ("voices all", lambda: pick("all"), IDS),
        ("voices order", lambda: pick("bf_emma,af_heart"), ["af_heart", "bf_emma"]),
        ("voices repeat", lambda: refusal_text("af_heart,af_heart"),
         'voices: voice "af_heart" named twice'),
        ("voices unknown", lambda: refusal_text("xx"),
         f'voices: unknown voice "xx": valid: {", ".join(IDS)}'),
        ("respelt: whole words, case-sensitive",
         lambda: respelt({"respell": {"pdc": "p d c"}}, "set pdc to pdcs PDC pdc"),
         "set p d c to pdcs PDC p d c"),
        ("respelt: no respell", lambda: respelt({}, "set pdc to defensive"), "set pdc to defensive"),
        ("refusal names the word and the respell key",
         lambda: refusals("a", toy_g2p, [{"phrase": "set pdc to defensive"}]),
         ['voices: a: "set pdc to defensive": no phonemes for: pdc; '
          'respell it in the case\'s "respell" key, as {"pdc": "<spoken text>"}']),
        ("refusal checks the respelt text",
         lambda: refusals("a", toy_g2p, [{"segments": ["set pdc", "to defensive"],
                                          "respell": {"pdc": "p d c"}}]),
         []),
    ]
    if live:
        for code in ("a", "b"):
            toys.append((f"live G2P {code}",
                         lambda code=code: heard(g2p(code), "open zorblax fire"),
                         ["zorblax"]))
        toys.append(("live G2P a: pdc", lambda: heard(g2p("a"), "set pdc to defensive"), ["pdc"]))
        toys.append(("live G2P a: pdc respelt",
                     lambda: heard(g2p("a"), respelt({"respell": {"pdc": "p d c"}},
                                                     "set pdc to defensive")),
                     []))
    passed = 0
    for n, (name, run, want) in enumerate(toys, 1):
        got = run()
        if got == want:
            passed += 1
            print(f"PASS {n} {name}")
        else:
            print(f"FAIL {n} {name}: got {got} want {want}")
    print(f"{passed}/{len(toys)} voices checks verified against known-value toys.")
    return 0 if passed == len(toys) else 1


def main():
    ap = argparse.ArgumentParser(description="Render the bench's voiced set into the add-on cache.")
    ap.add_argument("--self-check", action="store_true")
    ap.add_argument("--live", action="store_true")
    ap.add_argument("--pauses", action="store_true")
    ap.add_argument("--engine", choices=["kokoro", "piper"])
    ap.add_argument("--root")
    ap.add_argument("--voices", default="all")
    ap.add_argument("--model-dir")
    ap.add_argument("--piper-bin")
    ap.add_argument("--data-dir")
    args = ap.parse_args()

    if args.self_check:
        if args.engine or args.root or args.pauses:
            ap.error("--self-check takes only --live")
        sys.exit(self_check(args.live))
    if args.live:
        ap.error("--live needs --self-check")
    if args.engine is None or args.root is None:
        ap.error("the following arguments are required: --engine, --root")
    if args.engine == "kokoro" and args.model_dir is None:
        ap.error("--engine kokoro needs --model-dir")
    if args.engine == "piper" and (args.piper_bin is None or args.data_dir is None):
        ap.error("--engine piper needs --piper-bin and --data-dir")
    try:
        ids = pick(args.voices)
    except ValueError as refusal:
        stop(str(refusal))
    positives, negatives = voiced_set(args.pauses)
    if args.engine == "kokoro":
        render_kokoro(ids, positives + negatives, Path(args.root), Path(args.model_dir))
    else:
        render_piper(ids, positives + negatives, Path(args.root), args.piper_bin,
                     Path(args.data_dir))


if __name__ == "__main__":
    main()
