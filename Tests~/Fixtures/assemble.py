#!/usr/bin/env python3
# =============================================================================
# Purpose:  Assemble the R5 store's checked takes into a corpus manifest, replay folder and harness pin with the pinned speech detector; check the prompt list, build the test store, self-check, and report device-to-desktop agreement
# Layer:    Tests.Fixtures
# Owns:     Refusal (exception), Prompt, SessionHeader, Take, Store, Detection, Case (dataclasses)
# Depends:  generate (LEAD_SILENCE_S); the standard library only. The store's file contract is R5-STORE.md beside this file
# =============================================================================

import argparse
import contextlib
import hashlib
import io
import json
import math
import random
import re
import shutil
import sys
import wave
import zlib
from array import array
from collections import defaultdict
from dataclasses import dataclass, field
from datetime import datetime, timedelta
from pathlib import Path

# No __pycache__ in Tests~/Fixtures: git would see it.
sys.dont_write_bytecode = True
from generate import LEAD_SILENCE_S  # noqa: E402

REPO = Path(__file__).resolve().parents[2]
FIXTURES = REPO / "Tests~" / "Fixtures"
PROMPTS = FIXTURES / "prompts-pilot.json"
FIXTURE_MANIFEST = FIXTURES / "audio" / "manifest.json"
COMMITTED_PIN = REPO / "NativeBridge~" / "harness" / "expectations.json"
SCRATCH = REPO / ".scratch"
TEST_STORE = SCRATCH / "r5" / "store"
SELFCHECK = SCRATCH / "r5" / "selfcheck"

RATE = 48000
FULL_SCALE = 32767
TAIL_SAMPLES = RATE

# The pinned detector (adr-0018). A value changes only by editing it here, a recorded change. The
# values are provisional, chosen on the test store: see the r5-assembler trail.
DETECTOR = {
    "name": "r5-energy-1",
    "params": {
        "frameMs": 10,
        "floorPercentile": 20,
        "thresholdDb": 12.0,
        "minGapMs": 400,
        "minBurstMs": 100,
        "marginDb": 20.0,
    },
}

CONDITIONS = ("quiet", "game-audio", "post-exertion")
PHASES = ("pilot", "campaign")
REDO_REASONS = ("misread", "cough-or-noise", "spoke-before-cue", "interrupted")
SPLIT = ("dev", "sealed")
CAPTURE = {"sampleRate": 48000, "channels": 1, "format": "pcm16", "leadSeconds": 0.5, "tailSeconds": 1.0}
PILOT_CATEGORIES = ("clean", "homophone", "slot-variant", "filler", "split", "silence")
REGIME_KEYS = ("gain", "grammar", "libvosk", "modelConf")

# A prompt's key, and the paired TTS case's key it must equal.
PROMPT_FIELDS = (
    ("text", "phrase"),
    ("segments", "segments"),
    ("silenceSeconds", "silenceSeconds"),
    ("expectedIntent", "expectedIntent"),
    ("expectedSlots", "expectedSlots"),
    ("expectedTranscript", "expectedTranscript"),
)


class Refusal(Exception):
    def __init__(self, file, reason):
        super().__init__(f"{Path(file).as_posix()}: {reason}")
        self.file = Path(file)
        self.reason = reason


@dataclass(frozen=True)
class Prompt:
    id: str
    text: str | None
    segments: tuple[str, ...]
    silence_seconds: float | None
    expected_intent: str
    expected_slots: list
    expected_transcript: str

    @property
    def bursts(self):
        return len(self.segments) or (1 if self.text else 0)


@dataclass(frozen=True)
class SessionHeader:
    session: str
    speaker: str
    condition: str
    phase: str
    started: datetime
    device: str
    libvosk: str


@dataclass(frozen=True)
class Take:
    header: SessionHeader
    prompt: str
    take: int
    status: str
    tap_overflow: bool
    ring_overflow: bool
    cue: int
    finals: tuple[str, ...]
    path: Path
    pcm: array = field(repr=False, compare=False)

    @property
    def file(self):
        return self.path.name

    @property
    def usable(self):
        return self.status == "ok" and not self.tap_overflow and not self.ring_overflow


@dataclass(frozen=True)
class Store:
    root: Path
    headers: tuple[SessionHeader, ...]
    takes: tuple[Take, ...]
    split: dict
    reviews: dict


@dataclass(frozen=True)
class Detection:
    floor_db: float
    loudest_db: float | None
    spans: tuple[tuple[int, int], ...]
    end: int


@dataclass(frozen=True)
class Case:
    take: Take
    prompt: Prompt
    tts: dict
    flags: tuple[tuple[str, str], ...]
    speech: tuple[tuple[int, int], ...]
    reviewed: bool
    sealed: bool

    def entry(self):
        t, p, h = self.take, self.prompt, self.take.header
        e = {"file": f"sessions/{h.session}/{t.file}", "category": self.tts["category"]}
        if p.text is not None:
            e["phrase"] = p.text
        if p.segments:
            e["segments"] = list(p.segments)
        e["peak"] = round(max(max(t.pcm), -min(t.pcm)) / FULL_SCALE, 4)
        e["expectedIntent"] = p.expected_intent
        e["expectedSlots"] = p.expected_slots
        e["expectedTranscript"] = p.expected_transcript
        e["description"] = (f"{h.speaker}, {h.condition}, session {h.session}, take {t.take}; "
                            f"paired TTS case {self.tts['file']}")
        e["speech"] = [{"start": s, "end": end} for s, end in self.speech]
        e["sealed"] = self.sealed
        if "layer" in self.tts:
            e["layer"] = self.tts["layer"]
        e["speaker"] = h.speaker
        e["session"] = h.session
        e["condition"] = h.condition
        e["take"] = t.take
        e["reviewed"] = self.reviewed
        return e


def is_int(v):
    return isinstance(v, int) and not isinstance(v, bool)


def is_str(v):
    return isinstance(v, str)


def is_bool(v):
    return isinstance(v, bool)


def is_hex64(v):
    return is_str(v) and re.fullmatch(r"[0-9a-f]{64}", v) is not None


def utc_time(v):
    if not is_str(v) or not v.endswith("Z"):
        return None
    try:
        t = datetime.fromisoformat(v)
    except ValueError:
        return None
    return t if t.utcoffset() == timedelta(0) else None


def game_audio_ok(v, condition):
    if condition != "game-audio":
        return v is None
    return (isinstance(v, dict) and set(v) == {"clip", "start", "volume"} and is_str(v["clip"])
            and is_int(v["start"]) and v["start"] >= 0
            and isinstance(v["volume"], (int, float)) and not is_bool(v["volume"]) and 0 <= v["volume"] <= 1)


# Each log key: what it must be, and the test.
HEADER_KEYS = {
    "kind": ('"header"', lambda v: v == "header"),
    "schema": ("1", lambda v: is_int(v) and v == 1),
    "session": ("a string", is_str),
    "speaker": ("S and two or more digits", lambda v: is_str(v) and re.fullmatch(r"S\d{2,}", v) is not None),
    "condition": ("one of " + ", ".join(CONDITIONS), lambda v: v in CONDITIONS),
    "phase": ("pilot or campaign", lambda v: v in PHASES),
    "started": ("a UTC ISO 8601 time ending in Z", lambda v: utc_time(v) is not None),
    "device": ("a string", is_str),
    "os": ("a string", is_str),
    "package": ("a string", is_str),
    "recorder": ("a string", is_str),
    "libvosk": ("a string", is_str),
    "capture": (json.dumps(CAPTURE), lambda v: v == CAPTURE),
    "grammarSha256": ("64 lowercase hex digits", is_hex64),
    "promptsSha256": ("64 lowercase hex digits", is_hex64),
    "seed": ("an integer", is_int),
}

HEADER_RULES = (
    ("`session` equals the session folder's name", lambda h, folder: h["session"] == folder.name),
    ("`session` is <speaker>-<condition>-<n>, n from 1",
     lambda h, folder: re.fullmatch(re.escape(f"{h['speaker']}-{h['condition']}-") + r"[1-9]\d*",
                                    h["session"]) is not None),
)

TAKE_KEYS = {
    "kind": ('"take"', lambda v: v == "take"),
    "prompt": ("a string", is_str),
    "take": ("an integer from 1", lambda v: is_int(v) and v >= 1),
    "status": ("ok or redo", lambda v: v in ("ok", "redo")),
    "reason": ("null or one of " + ", ".join(REDO_REASONS), lambda v: v is None or v in REDO_REASONS),
    "file": ("a string", is_str),
    "samples": ("an integer", is_int),
    "clipped": ("a count", lambda v: is_int(v) and v >= 0),
    "tapOverflow": ("a boolean", is_bool),
    "ringOverflow": ("a boolean", is_bool),
    "cue": ("an integer", is_int),
    "done": ("an integer", is_int),
    "finals": ("an array of strings", lambda v: isinstance(v, list) and all(map(is_str, v))),
    "gameAudio": ("an object or null", lambda v: v is None or isinstance(v, dict)),
}

TAKE_RULES = (
    ("`prompt` is a prompt id of the prompt list", lambda r, h, ids: r["prompt"] in ids),
    ("`reason` is null with ok and a redo reason with redo",
     lambda r, h, ids: (r["status"] == "ok") == (r["reason"] is None)),
    ("`file` is <session>_<prompt>_t<take>.wav",
     lambda r, h, ids: r["file"] == f"{h.session}_{r['prompt']}_t{r['take']}.wav"),
    ("0 < cue < done <= samples", lambda r, h, ids: 0 < r["cue"] < r["done"] <= r["samples"]),
    ("`gameAudio` is {clip, start, volume 0..1} under game-audio, else null",
     lambda r, h, ids: game_audio_ok(r["gameAudio"], h.condition)),
)


def load_json(path):
    try:
        return json.loads(Path(path).read_bytes().decode("utf-8"))
    except FileNotFoundError:
        raise Refusal(path, "missing") from None
    except ValueError as e:
        raise Refusal(path, f"not valid JSON ({e})") from None


def dumps(doc):
    return (json.dumps(doc, indent=2, ensure_ascii=False) + "\n").encode("utf-8")


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def parse_prompt(p):
    if sum(k in p for k in ("text", "segments", "silenceSeconds")) != 1:
        raise ValueError(f"prompt {p.get('id')!r} needs exactly one of text, segments, silenceSeconds")
    return Prompt(id=p["id"], text=p.get("text"), segments=tuple(p.get("segments", ())),
                  silence_seconds=p.get("silenceSeconds"), expected_intent=p["expectedIntent"],
                  expected_slots=p["expectedSlots"], expected_transcript=p["expectedTranscript"])


def read_prompts(path):
    path = Path(path)
    if not path.is_file():
        raise Refusal(path, "missing")
    raw = path.read_bytes()
    try:
        prompts = tuple(parse_prompt(p) for p in json.loads(raw.decode("utf-8"))["prompts"])
    except (ValueError, KeyError, TypeError, AttributeError) as e:
        raise Refusal(path, f"not a prompt list ({e})") from None
    if len({p.id for p in prompts}) != len(prompts):
        raise Refusal(path, "a prompt id is listed twice")
    return prompts, sha256(raw.replace(b"\r\n", b"\n"))


def paired_tts(prompts, prompts_path):
    cases = {Path(c["file"]).stem: c for c in load_json(FIXTURE_MANIFEST)["cases"]}
    for p in prompts:
        if p.id not in cases:
            raise Refusal(prompts_path, f"prompt {p.id} has no paired TTS case in {FIXTURE_MANIFEST.as_posix()}")
    return {p.id: cases[p.id] for p in prompts}


def read_pcm(path, data):
    try:
        with wave.open(io.BytesIO(data)) as w:
            shape = (w.getframerate(), w.getnchannels(), 8 * w.getsampwidth())
            frames = w.readframes(w.getnframes())
    except (wave.Error, EOFError) as e:
        raise Refusal(path, f"not a PCM WAV ({e}): not 48 kHz mono 16-bit PCM") from None
    if shape != (RATE, 1, 16):
        raise Refusal(path, "{} Hz, {} channel(s), {}-bit: not 48 kHz mono 16-bit PCM".format(*shape))
    return array("h", frames)


def wav_bytes(pcm, rate=RATE):
    buf = io.BytesIO()
    with wave.open(buf, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(pcm.tobytes())
    return buf.getvalue()


def check_record(record, keys, log, n):
    if not isinstance(record, dict):
        raise Refusal(log, f"line {n}: not a JSON object")
    for key, (what, ok) in keys.items():
        if key not in record:
            raise Refusal(log, f"line {n}: no key `{key}`")
        if not ok(record[key]):
            raise Refusal(log, f"line {n}: `{key}` is {json.dumps(record[key])}, not {what}")


def read_log(log):
    if not log.is_file():
        raise Refusal(log, "missing: a session folder needs its log")
    try:
        lines = log.read_bytes().decode("utf-8").split("\n")
    except UnicodeDecodeError as e:
        raise Refusal(log, f"not UTF-8 ({e})") from None
    if lines[-1] == "":
        lines.pop()
    if not lines:
        raise Refusal(log, "empty: no header line")
    records = []
    for n, line in enumerate(lines, 1):
        try:
            records.append(json.loads(line))
        except ValueError as e:
            raise Refusal(log, f"line {n}: not valid JSON ({e})") from None
    return records


def read_sha_list(folder, wavs):
    path = folder / "sha256.txt"
    if not path.is_file():
        raise Refusal(path, "missing")
    hashes = {}
    for n, line in enumerate(path.read_bytes().decode("utf-8", "replace").split("\n"), 1):
        if line == "":
            continue
        m = re.fullmatch(r"([0-9a-f]{64})  (.+)", line)
        if m is None:
            raise Refusal(path, f"line {n}: not '<64 lowercase hex digits>  <file>'")
        if m[2] in hashes:
            raise Refusal(path, f"line {n}: {m[2]} listed twice")
        if m[2] not in wavs:
            raise Refusal(path, f"line {n}: {m[2]} is not in the session folder")
        hashes[m[2]] = m[1]
    return hashes


def read_session(folder, prompt_ids, prompts_sha):
    log = folder / "log.jsonl"
    records = read_log(log)
    h = records[0]
    check_record(h, HEADER_KEYS, log, 1)
    for rule, ok in HEADER_RULES:
        if not ok(h, folder):
            raise Refusal(log, f"line 1: breaks the rule: {rule}")
    if h["promptsSha256"] != prompts_sha:
        raise Refusal(log, f"line 1: promptsSha256 {h['promptsSha256']} differs from the prompt list's {prompts_sha}")
    header = SessionHeader(session=h["session"], speaker=h["speaker"], condition=h["condition"], phase=h["phase"],
                           started=utc_time(h["started"]), device=h["device"], libvosk=h["libvosk"])

    logged = {}
    for n, r in enumerate(records[1:], 2):
        check_record(r, TAKE_KEYS, log, n)
        for rule, ok in TAKE_RULES:
            if not ok(r, header, prompt_ids):
                raise Refusal(log, f"line {n}: breaks the rule: {rule}")
        if r["file"] in logged:
            raise Refusal(log, f"line {n}: {r['file']} is logged twice")
        logged[r["file"]] = (n, r)

    found = [p for p in sorted(folder.rglob("*")) if p.is_file() and p.suffix.lower() == ".wav"]
    for path in found:
        if path.parent != folder:
            raise Refusal(path, "a WAV in a subfolder of a session folder: takes sit at the folder's top level")
    wavs = {p.name: p for p in found}
    for name, path in wavs.items():
        if name not in logged:
            raise Refusal(path, f"not in the session log {log.as_posix()}")
    for name, (n, r) in logged.items():
        if name not in wavs:
            raise Refusal(folder / name, f"logged at {log.name} line {n}, but missing")
    hashes = read_sha_list(folder, wavs)

    takes = []
    for name, (n, r) in logged.items():
        path = wavs[name]
        data = path.read_bytes()
        if name not in hashes:
            raise Refusal(path, "has no line in sha256.txt")
        if sha256(data) != hashes[name]:
            raise Refusal(path, "SHA-256 differs from its line in sha256.txt")
        pcm = read_pcm(path, data)
        if len(pcm) != r["samples"]:
            raise Refusal(path, f"{len(pcm)} samples; its log record ({log.name} line {n}) says {r['samples']}")
        takes.append(Take(header=header, prompt=r["prompt"], take=r["take"], status=r["status"],
                          tap_overflow=r["tapOverflow"], ring_overflow=r["ringOverflow"], cue=r["cue"],
                          finals=tuple(r["finals"]), path=path, pcm=pcm))
    return header, takes


def read_split(path, speakers):
    doc = load_json(path)
    entries = doc.get("speakers") if isinstance(doc, dict) else None
    if not (isinstance(entries, dict) and is_int(doc.get("seed")) and all(v in SPLIT for v in entries.values())):
        raise Refusal(path, 'not {"seed": <integer>, "speakers": {"<speaker>": "dev" or "sealed"}}')
    for speaker in sorted(speakers):
        if speaker not in entries:
            raise Refusal(path, f"speaker {speaker} has no entry")
    return entries


def read_spans(value, samples):
    if not isinstance(value, list):
        return None
    spans, previous = [], 0
    for s in value:
        if not (isinstance(s, dict) and set(s) == {"start", "end"} and is_int(s["start"]) and is_int(s["end"])
                and previous <= s["start"] < s["end"] <= samples):
            return None
        spans.append((s["start"], s["end"]))
        previous = s["end"]
    return tuple(spans)


def read_reviews(path, takes_by_file):
    if not path.exists():
        return {}
    doc = load_json(path)
    entries = doc.get("reviews") if isinstance(doc, dict) else None
    if not isinstance(entries, list):
        raise Refusal(path, 'not {"reviews": [...]}')
    reviews = {}
    for i, e in enumerate(entries):
        if not (isinstance(e, dict) and is_str(e.get("file")) and set(e) <= {"file", "speech", "note"}):
            raise Refusal(path, f"entry {i}: not {{file, speech, note}}")
        take = takes_by_file.get(e["file"])
        if take is None:
            raise Refusal(path, f"entry {i} names {e['file']}, not a take file in the store")
        if e["file"] in reviews:
            raise Refusal(path, f"entry {i}: {e['file']} is reviewed twice")
        spans = read_spans(e.get("speech"), len(take.pcm))
        if spans is None:
            raise Refusal(path, f"entry {i} ({e['file']}): `speech` is not ascending {{start, end}} sample spans "
                                "inside the take")
        reviews[e["file"]] = spans
    return reviews


def read_store(root, prompts, prompts_sha):
    sessions = root / "sessions"
    folders = sorted(sessions.iterdir()) if sessions.is_dir() else []
    for entry in folders:
        if not entry.is_dir():
            raise Refusal(entry,"not a folder: sessions/ holds only session folders")
    if not folders:
        raise Refusal(sessions, "missing or empty: the store has no session folder")
    ids = {p.id for p in prompts}
    headers, takes = [], []
    for folder in folders:
        header, session_takes = read_session(folder, ids, prompts_sha)
        headers.append(header)
        takes += session_takes
    split = read_split(root / "speakers.json", {h.speaker for h in headers})
    reviews = read_reviews(root / "review.json", {t.file: t for t in takes})
    return Store(root=root, headers=tuple(headers), takes=tuple(takes), split=split, reviews=reviews)


def speaker_key(speaker):
    return len(speaker), speaker


def choose(store, prompts):
    usable = defaultdict(list)
    for t in store.takes:
        if t.usable:
            usable[t.header.speaker, t.header.condition, t.prompt].append(t)
    pairs = sorted({(h.speaker, h.condition) for h in store.headers},
                   key=lambda sc: (speaker_key(sc[0]), CONDITIONS.index(sc[1])))
    chosen, missing = [], []
    for speaker, condition in pairs:
        for p in prompts:
            takes = usable.get((speaker, condition, p.id))
            if takes:
                chosen.append(max(takes, key=lambda t: (t.header.started, t.take)))
            else:
                missing.append((speaker, condition, p.id))
    return chosen, missing


def frame_db(frame):
    return 10 * math.log10(max(math.sumprod(frame, frame) / len(frame), 1.0) / FULL_SCALE ** 2)


def detect(pcm, cue, params):
    size = RATE * params["frameMs"] // 1000
    count = len(pcm) // size
    levels = [frame_db(pcm[i * size:(i + 1) * size]) for i in range(count)]
    before = sorted(levels[:max(1, cue // size)])
    floor = before[int(params["floorPercentile"] / 100 * (len(before) - 1))]
    runs = []
    for i, level in enumerate(levels):
        if level < floor + params["thresholdDb"]:
            continue
        if runs and (i - runs[-1][1] - 1) * params["frameMs"] < params["minGapMs"]:
            runs[-1][1] = i
        else:
            runs.append([i, i])
    bursts = [(a, b) for a, b in runs if (b - a + 1) * params["frameMs"] >= params["minBurstMs"]]
    loudest = max((levels[i] for a, b in bursts for i in range(a, b + 1)), default=None)
    return Detection(floor, loudest, tuple((a * size, (b + 1) * size) for a, b in bursts), count * size)


def low_margin(d, take, prompt, params):
    if d.loudest_db is not None and d.loudest_db - d.floor_db < params["marginDb"]:
        return (f"loudest frame {d.loudest_db - d.floor_db:.1f} dB above the floor ({d.floor_db:.1f} dBFS), "
                f"under marginDb {params['marginDb']}")
    return None


def burst_count(d, take, prompt, params):
    if len(d.spans) != prompt.bursts:
        return f"{len(d.spans)} burst(s); the prompt expects {prompt.bursts}"
    return None


def before_cue(d, take, prompt, params):
    if d.spans and d.spans[0][0] < take.cue:
        return f"a burst starts at sample {d.spans[0][0]}, before the cue at {take.cue}"
    return None


def touches_end(d, take, prompt, params):
    if d.spans and d.spans[-1][1] >= d.end:
        return f"a burst ends at sample {d.spans[-1][1]}, the take's end"
    return None


FLAG_RULES = (
    ("low-margin", low_margin),
    ("bursts", burst_count),
    ("before-cue", before_cue),
    ("touches-end", touches_end),
)


def build_cases(store, prompts, tts, params):
    by_id = {p.id: p for p in prompts}
    pilot = {h.speaker for h in store.headers if h.phase == "pilot"}
    chosen, missing = choose(store, prompts)
    cases = []
    for take in chosen:
        prompt = by_id[take.prompt]
        detection = detect(take.pcm, take.cue, params)
        flags = tuple((reason, detail) for reason, rule in FLAG_RULES
                      if (detail := rule(detection, take, prompt, params)) is not None)
        review = store.reviews.get(take.file)
        speaker = take.header.speaker
        cases.append(Case(take=take, prompt=prompt, tts=tts[prompt.id], flags=flags,
                          speech=review if review is not None else detection.spans, reviewed=review is not None,
                          sealed=store.split[speaker] == "sealed" and speaker not in pilot))
    unused = sorted(set(store.reviews) - {t.file for t in chosen})
    return cases, missing, unused


def corpus_manifest(store, cases, params):
    speakers = sorted({h.speaker for h in store.headers}, key=speaker_key)
    devices = sorted({h.device for h in store.headers})
    phases = [p for p in PHASES if any(h.phase == p for h in store.headers)]
    days = sorted(h.started.date().isoformat() for h in store.headers)
    return {
        "voice": "human: " + ", ".join(speakers),
        "provenance": "; ".join(("human", ", ".join(devices), ", ".join(phases),
                                 f"recorded {days[0]} to {days[-1]}")),
        "detector": {"name": DETECTOR["name"], "params": params},
        "cases": [c.entry() for c in cases],
    }


def detector_changes(old_path, manifest):
    try:
        old = json.loads(old_path.read_bytes().decode("utf-8"))
        old_detector = old.get("detector") or {}
        old_params = old_detector.get("params") or {}
        old_speech = {c["file"]: c.get("speech") for c in old.get("cases", [])}
    except (OSError, ValueError, AttributeError, KeyError, TypeError):
        return []
    detector = manifest["detector"]
    lines = []
    if old_detector.get("name") != detector["name"]:
        lines.append(f"detector: name: {old_detector.get('name')} -> {detector['name']}")
    for name in dict.fromkeys([*old_params, *detector["params"]]):
        if old_params.get(name) != detector["params"].get(name):
            lines.append(f"detector: {name}: {old_params.get(name)} -> {detector['params'].get(name)}")
    if lines:
        moved = sum(1 for e in manifest["cases"] if e["file"] in old_speech and old_speech[e["file"]] != e["speech"])
        lines.append(f"detector: {moved} bound(s) moved")
    return lines


def write_pin(path, regime, files):
    if path.is_file():
        try:
            old = json.loads(path.read_bytes().decode("utf-8"))
            kept = (all(old.get(k) == regime[k] for k in REGIME_KEYS)
                    and sorted(c.get("file") for c in old.get("cases", [])) == sorted(files))
        except (ValueError, AttributeError, TypeError):
            kept = False
        if kept:
            return f"pin: {path.as_posix()}: regime and cases match; kept as is"
    path.write_bytes(dumps({**regime, "cases": [{"file": f} for f in files]}))
    return f"pin: {path.as_posix()}: written; run the harness baseline (--write-baseline) before a replay"


def assemble(store_root, out, prompts_path, overrides):
    params = {**DETECTOR["params"], **overrides}
    prompts, prompts_sha = read_prompts(prompts_path)
    tts = paired_tts(prompts, prompts_path)
    committed = load_json(COMMITTED_PIN)
    store = read_store(store_root, prompts, prompts_sha)
    cases, missing, unused = build_cases(store, prompts, tts, params)
    manifest = corpus_manifest(store, cases, params)

    for name, value in overrides.items():
        print(f"detector: {name} set to {value} for this run; pinned {DETECTOR['params'][name]}")
    for speaker, condition, prompt in missing:
        print(f"missing: {speaker} {condition} {prompt}")
    for c in cases:
        for reason, detail in c.flags:
            print(f"flag: {c.take.file}: {reason}: {detail}" + ("; reviewed" if c.reviewed else ""))
    for file in unused:
        print(f"review: {file}: not a chosen take; kept, not used")
    for line in detector_changes(out / "manifest.json", manifest):
        print(line)

    replay = out / "replay"
    replay.mkdir(parents=True, exist_ok=True)
    chosen = {c.take.file for c in cases}
    for stale in replay.glob("*.wav"):
        if stale.name not in chosen:
            stale.unlink()
    for c in cases:
        shutil.copyfile(c.take.path, replay / c.take.file)
    (out / "manifest.json").write_bytes(dumps(manifest))
    print(f"replay: {replay.as_posix()} ({len(cases)} take(s))")
    print(write_pin(out / "pin.json", {k: committed[k] for k in REGIME_KEYS}, [c.take.file for c in cases]))
    flagged = sum(1 for c in cases if c.flags)
    print(f"assembled: {len(cases)} case(s), {len(missing)} missing, {flagged} flagged -> "
          f"{(out / 'manifest.json').as_posix()}")
    return 0


def check_prompts(prompts_path):
    doc = load_json(prompts_path)
    listed = doc.get("prompts") if isinstance(doc, dict) else None
    if not isinstance(listed, list):
        raise Refusal(prompts_path, 'not {"name": ..., "prompts": [...]}')
    pilot = {Path(c["file"]).stem: c for c in load_json(FIXTURE_MANIFEST)["cases"]
             if c["category"] in PILOT_CATEGORIES}
    problems, seen, bad = [], [], set()
    known = {"id"} | {mine for mine, _ in PROMPT_FIELDS}
    for p in listed:
        pid = p.get("id") if isinstance(p, dict) else None
        if pid not in pilot or pid in seen:
            problems.append(f"prompt {pid!r}: not a pilot TTS case's file stem, or listed twice")
            continue
        seen.append(pid)
        for mine, theirs in PROMPT_FIELDS:
            if p.get(mine) != pilot[pid].get(theirs):
                problems.append(f"prompt {pid!r}: `{mine}` is {json.dumps(p.get(mine))}; "
                                f"the fixture manifest's `{theirs}` is {json.dumps(pilot[pid].get(theirs))}")
                bad.add(pid)
        for key in sorted(set(p) - known):
            problems.append(f"prompt {pid!r}: unknown key `{key}`")
            bad.add(pid)
    for stem in pilot:
        if stem not in seen:
            problems.append(f"fixture case {stem!r}: no prompt")
    for line in problems:
        print(line)
    print(f"{sum(1 for pid in seen if pid not in bad)}/{len(pilot)} prompts match the fixture manifest")
    return 1 if problems else 0


def agreement(store_root, pin_path, prompts_path):
    prompts, prompts_sha = read_prompts(prompts_path)
    store = read_store(store_root, prompts, prompts_sha)
    chosen, _ = choose(store, prompts)
    pin = load_json(pin_path)
    if not (isinstance(pin, dict) and isinstance(pin.get("cases"), list)):
        raise Refusal(pin_path, "not a harness pin: no `cases` array")
    desktop = {c.get("file"): c.get("expectedFinals") for c in pin["cases"] if isinstance(c, dict)}
    print("device libvosk: " + ", ".join(sorted({h.libvosk for h in store.headers})))
    print(f"desktop libvosk: {pin.get('libvosk')} ({Path(pin_path).as_posix()})")
    counts = {"agree": 0, "DISAGREE": 0, "no desktop finals": 0}
    for t in chosen:
        theirs = desktop.get(t.file)
        verdict = ("no desktop finals" if theirs is None
                   else "agree" if list(t.finals) == theirs else "DISAGREE")
        counts[verdict] += 1
        print(f"{verdict}: {t.file}: device {json.dumps(list(t.finals))} desktop {json.dumps(theirs)}")
    print(f"agreement: {counts['agree']} agree, {counts['DISAGREE']} disagree, "
          f"{counts['no desktop finals']} without desktop finals, of {len(chosen)} chosen take(s)")
    return 0


# The test store: two speakers, quiet, built from the TTS fixtures.
TEST_SPLIT = {"seed": 20261214, "speakers": {"S01": "dev", "S02": "sealed"}}
TEST_SESSIONS = (
    # session, phase, started, seed, the prompts it records (None: every prompt)
    ("S01-quiet-1", "pilot", "2026-12-14T10:05:00Z", 101, None),
    ("S01-quiet-2", "pilot", "2026-12-14T11:05:00Z", 102, ("switch_to_weapons",)),
    ("S02-quiet-1", "campaign", "2026-12-15T10:05:00Z", 202, None),
)
TEST_CUE = RATE // 2
TEST_NOISE = FULL_SCALE * 10 ** (-60 / 20)
# The takes of a prompt where it differs from one ok take: (status, reason, tapOverflow) in order.
TEST_TAKES = {
    ("S01-quiet-1", "resume_fire"): (("redo", "misread", False), ("ok", None, False)),
    ("S01-quiet-1", "approach_target_alpha_one"): (("ok", None, False), ("ok", None, True)),
    ("S01-quiet-1", "enable_all"): (("redo", "interrupted", False),),
    ("S01-quiet-1", "switch_to_weapons"): (("ok", None, False), ("ok", None, False)),
}
# The (session, take) the assembler must choose there; None is a missing prompt. Every other
# (speaker, prompt): take 1 of the speaker's first session.
TEST_CHOSEN = {
    ("S01", "resume_fire"): ("S01-quiet-1", 2),
    ("S01", "approach_target_alpha_one"): ("S01-quiet-1", 1),
    ("S01", "enable_all"): None,
    ("S01", "switch_to_weapons"): ("S01-quiet-2", 1),
}


def craft_quiet(x, cue, done, spans):
    return [v * 0.08 for v in x], cue, done


def craft_burst(x, cue, done, spans):
    start, amplitude = cue + RATE, 0.05 * FULL_SCALE
    for k in range(RATE * 3 // 10):
        x[start + k] += amplitude * math.sin(2 * math.pi * 440 * k / RATE)
    return x, cue, done


def craft_late_cue(x, cue, done, spans):
    return x, spans[0][0] + RATE // 4, done


def craft_cut(x, cue, done, spans):
    cut = (spans[0][0] + spans[-1][1]) // 2
    return x[:cut], cue, cut


# One crafted S02 take per flag reason: the prompt, and how its audio or cue is altered.
TEST_CRAFTS = {
    "low-margin": ("navigation_mode", craft_quiet),
    "bursts": ("silence_negative", craft_burst),
    "before-cue": ("disable_all", craft_late_cue),
    "touches-end": ("fall_back_from_target_bravo_two", craft_cut),
}
TEST_CRAFTED_SESSION = "S02-quiet-1"


def test_take(prompt, tts_case, craft, seed):
    tts_pcm = read_pcm(FIXTURES / tts_case["file"], (FIXTURES / tts_case["file"]).read_bytes())
    silent = prompt.silence_seconds is not None
    lead = 0 if silent else int(tts_case.get("leadSilenceSeconds", LEAD_SILENCE_S) * RATE)
    pad = TEST_CUE - lead
    x = [0.0] * pad + list(tts_pcm) + ([0.0] * TAIL_SAMPLES if silent else [])
    cue, done = TEST_CUE, len(x) - TAIL_SAMPLES
    spans = [(s["start"] + pad, s["end"] + pad) for s in tts_case["speech"]]
    if craft is not None:
        x, cue, done = craft(x, cue, done, spans)
    rng = random.Random(seed)
    pcm, clipped = array("h"), 0
    for v in x:
        q = round(v + rng.gauss(0.0, TEST_NOISE))
        if abs(q) > FULL_SCALE:
            clipped += 1
            q = FULL_SCALE if q > 0 else -FULL_SCALE
        pcm.append(q)
    return pcm, cue, done, clipped


def live_finals(pin_path):
    pin = load_json(pin_path)
    cases = pin.get("cases", []) if isinstance(pin, dict) else []
    if not cases or any(not isinstance(c, dict) or "expectedFinals" not in c for c in cases):
        raise Refusal(pin_path, "not a baselined store pin: every case needs its expectedFinals")
    finals = {c["file"]: list(c["expectedFinals"]) for c in cases}
    altered = next((f for f in finals if f.startswith("S01-")), None)
    if altered is None:
        raise Refusal(pin_path, "no S01 case to alter")
    finals[altered] = finals[altered] + ["[unk]"]
    return finals, altered


def make_test_store(dest, live_pin, prompts_path):
    dest = Path(dest).resolve()
    if SCRATCH.resolve() not in dest.parents:
        raise Refusal(dest, f"outside {SCRATCH.as_posix()}: the test store is written only under .scratch/")
    live, altered = live_finals(live_pin) if live_pin else ({}, None)
    if dest.exists() and any(dest.iterdir()) and not (dest / "speakers.json").is_file():
        raise Refusal(dest, "not empty and not a test store; left as it is")
    prompts, prompts_sha = read_prompts(prompts_path)
    tts = paired_tts(prompts, prompts_path)
    committed = load_json(COMMITTED_PIN)
    tts_finals = {c["file"]: c["expectedFinals"] for c in committed["cases"]}
    crafts = {(TEST_CRAFTED_SESSION, prompt): craft for prompt, craft in TEST_CRAFTS.values()}

    shutil.rmtree(dest, ignore_errors=True)
    dest.mkdir(parents=True)
    (dest / "speakers.json").write_bytes(dumps(TEST_SPLIT))
    for session, phase, started, seed, only in TEST_SESSIONS:
        folder = dest / "sessions" / session
        folder.mkdir(parents=True)
        speaker, condition, _ = session.split("-")
        log = [{"kind": "header", "schema": 1, "session": session, "speaker": speaker, "condition": condition,
                "phase": phase, "started": started, "device": "Quest 3", "os": "test store (synthetic)",
                "package": "test store", "recorder": "assemble.py --make-test-store",
                "libvosk": "0.3.45 arm64-v8a (test store)", "capture": CAPTURE,
                "grammarSha256": sha256(json.dumps(committed["grammar"]).encode("utf-8")),
                "promptsSha256": prompts_sha, "seed": seed}]
        sums = []
        for prompt in (p for p in prompts if only is None or p.id in only):
            for n, (status, reason, tap) in enumerate(TEST_TAKES.get((session, prompt.id), (("ok", None, False),)), 1):
                file = f"{session}_{prompt.id}_t{n}.wav"
                pcm, cue, done, clipped = test_take(prompt, tts[prompt.id], crafts.get((session, prompt.id)),
                                                    zlib.crc32(file.encode("utf-8")))
                data = wav_bytes(pcm)
                (folder / file).write_bytes(data)
                sums.append(f"{sha256(data)}  {file}\n")
                log.append({"kind": "take", "prompt": prompt.id, "take": n, "status": status, "reason": reason,
                            "file": file, "samples": len(pcm), "clipped": clipped, "tapOverflow": tap,
                            "ringOverflow": False, "cue": cue, "done": done,
                            "finals": live.get(file, tts_finals[f"{prompt.id}.wav"]), "gameAudio": None})
        (folder / "sha256.txt").write_bytes("".join(sums).encode("utf-8"))
        (folder / "log.jsonl").write_bytes("".join(json.dumps(r) + "\n" for r in log).encode("utf-8"))
    if altered:
        print(f"live finals: from {Path(live_pin).as_posix()}; {altered} altered on purpose")
    print(f"test store: {dest.as_posix()}")
    return 0


def run_cli(*argv):
    buf = io.StringIO()
    with contextlib.redirect_stdout(buf), contextlib.redirect_stderr(buf):
        try:
            code = main([str(a) for a in argv])
        except SystemExit as e:
            code = e.code
    return code, buf.getvalue()


def fresh_copy(store, name):
    dest = SELFCHECK / name / "store"
    shutil.copytree(store, dest, ignore=lambda folder, names: ["corpus"] if Path(folder) == store else [])
    return dest


def edit_log(store, session, edit):
    log = store / "sessions" / session / "log.jsonl"
    records = [json.loads(line) for line in log.read_text(encoding="utf-8").splitlines()]
    edit(records)
    log.write_bytes("".join(json.dumps(r) + "\n" for r in records).encode("utf-8"))
    return log


def rehash(folder, name):
    path = folder / "sha256.txt"
    lines = path.read_text(encoding="utf-8").splitlines()
    digest = sha256((folder / name).read_bytes())
    path.write_bytes("".join((f"{digest}  {name}" if line.endswith(f"  {name}") else line) + "\n"
                             for line in lines).encode("utf-8"))


ALTERED_SESSION = "S01-quiet-1"
ALTERED_FILE = "S01-quiet-1_cease_fire_t1.wav"


def alter_unlogged(store):
    folder = store / "sessions" / ALTERED_SESSION
    shutil.copyfile(folder / ALTERED_FILE, folder / "S01-quiet-1_cease_fire_t9.wav")
    return folder / "S01-quiet-1_cease_fire_t9.wav", "not in the session log"


def alter_missing(store):
    path = store / "sessions" / ALTERED_SESSION / ALTERED_FILE
    path.unlink()
    return path, "but missing"


def alter_hash(store):
    path = store / "sessions" / ALTERED_SESSION / ALTERED_FILE
    data = bytearray(path.read_bytes())
    data[-1] ^= 0x01
    path.write_bytes(bytes(data))
    return path, "SHA-256 differs"


def alter_samples(store):
    def grow(records):
        for r in records:
            if r.get("file") == ALTERED_FILE:
                r["samples"] += 1
    edit_log(store, ALTERED_SESSION, grow)
    return store / "sessions" / ALTERED_SESSION / ALTERED_FILE, "its log record"


def alter_format(store):
    folder = store / "sessions" / ALTERED_SESSION
    path = folder / ALTERED_FILE
    with wave.open(str(path)) as w:
        frames = w.readframes(w.getnframes())
    path.write_bytes(wav_bytes(array("h", frames), rate=44100))
    rehash(folder, ALTERED_FILE)
    return path, "not 48 kHz mono 16-bit PCM"


def alter_prompts_hash(store):
    def stale(records):
        records[0]["promptsSha256"] = "0" * 64
    return edit_log(store, ALTERED_SESSION, stale), "differs from the prompt list's"


# A2's six alterations: each makes the store refuse, naming the file it returns.
ALTERATIONS = (
    ("WAV not in any log", alter_unlogged),
    ("logged WAV missing", alter_missing),
    ("SHA-256 differs from sha256.txt", alter_hash),
    ("sample count differs from the log", alter_samples),
    ("not 48 kHz mono 16-bit PCM", alter_format),
    ("prompt-list hash differs", alter_prompts_hash),
)


def alter_stray(store):
    path = store / "sessions" / "stray.wav"
    shutil.copyfile(store / "sessions" / ALTERED_SESSION / ALTERED_FILE, path)
    return path, "not a folder"


def alter_nested(store):
    path = store / "sessions" / ALTERED_SESSION / "nested" / ALTERED_FILE
    path.parent.mkdir()
    shutil.copyfile(store / "sessions" / ALTERED_SESSION / ALTERED_FILE, path)
    return path, "in a subfolder of a session folder"


# A WAV the session folders would not list: each refuses the store, naming the file it returns.
MISPLACED = (
    ("directly under sessions", alter_stray),
    ("in a session subfolder", alter_nested),
)

CASE_KEYS = ("file", "category", "peak", "expectedIntent", "expectedSlots", "expectedTranscript", "description",
             "speech", "sealed", "speaker", "session", "condition", "take", "reviewed")


def listing(root):
    return {p.relative_to(root).as_posix(): sha256(p.read_bytes()) for p in sorted(root.rglob("*")) if p.is_file()}


def flag_lines(output):
    return {(m[1], m[2]) for m in re.finditer(r"^flag: (\S+): ([a-z-]+): ", output, re.M)}


def case_prompt(case):
    return case["file"].split("/")[-1][len(case["session"]) + 1:].rsplit("_t", 1)[0]


def manifest_key_problems(manifest, prompts):
    problems = []
    by_id = {p.id: p for p in prompts}
    for c in manifest["cases"]:
        prompt = by_id[case_prompt(c)]
        missing = [k for k in CASE_KEYS if k not in c]
        if prompt.text is not None and "phrase" not in c:
            missing.append("phrase")
        if prompt.segments and ("segments" not in c or c.get("layer") != "recogniser"):
            missing.append("segments and layer recogniser")
        if not prompt.segments and "layer" in c:
            problems.append(f"{c['file']}: `layer` on a prompt not split")
        if missing:
            problems.append(f"{c['file']}: no {', '.join(missing)}")
        if not all(isinstance(s, dict) and set(s) == {"start", "end"} for s in c.get("speech", [None])):
            problems.append(f"{c['file']}: `speech` is not sample ranges")
    fields = manifest.get("provenance", "").split("; ")
    want = ["human", "Quest 3", "pilot, campaign", "recorded 2026-12-14 to 2026-12-15"]
    if fields != want:
        problems.append(f"provenance {fields}, not {want}")
    if manifest.get("voice") != "human: S01, S02":
        problems.append(f"voice {manifest.get('voice')!r}, not 'human: S01, S02'")
    if manifest.get("detector") != DETECTOR:
        problems.append(f"detector {manifest.get('detector')}, not {DETECTOR}")
    return problems


def self_check(store):
    store = Path(store).resolve()
    if not (store / "speakers.json").is_file():
        raise Refusal(store, "no test store here; run --make-test-store first")
    shutil.rmtree(SELFCHECK, ignore_errors=True)
    prompts, _ = read_prompts(PROMPTS)
    results = []

    def check(ok, passed, failed):
        results.append(ok)
        print(passed if ok else "FAIL " + failed)

    def refuses(prefix, name, alter):
        copy = fresh_copy(store, prefix + re.sub(r"\W+", "-", name))
        file, reason = alter(copy)
        code, output = run_cli(copy)
        named = f"refused: {file.as_posix()}: " in output and reason in output
        return (code == 2 and named and not (copy / "corpus").exists(),
                f"{name}: exit {code}, expected 2 naming {file.as_posix()} ({reason}), nothing written: "
                f"{output.strip()}")

    for name, alter in ALTERATIONS:
        ok, detail = refuses("refuse-", name, alter)
        check(ok, f"ok refused: {name}", f"refused: {detail}")
    misplaced = [refuses("layout-", name, alter) for name, alter in MISPLACED]
    check(all(ok for ok, _ in misplaced), "ok layout: a WAV outside a session folder refuses the store, naming it",
          "layout: " + "; ".join(detail for ok, detail in misplaced if not ok))

    base = fresh_copy(store, "unaltered")
    out = SELFCHECK / "unaltered" / "out"
    before = listing(base)
    code, output = run_cli(base, "--out", out)
    check(code == 0, "ok assembles: the unaltered store", f"assembles: exit {code}: {output.strip()}")
    if code != 0:
        print(f"self-check: {sum(results)}/{len(results)} ok")
        return 1
    manifest = json.loads((out / "manifest.json").read_text(encoding="utf-8"))
    cases = manifest["cases"]

    problems = manifest_key_problems(manifest, prompts)
    check(not problems, "manifest keys ok", "manifest keys: " + "; ".join(problems))

    flagged = flag_lines(output)
    crafted = {(f"{TEST_CRAFTED_SESSION}_{prompt}_t1.wav", reason) for reason, (prompt, _) in TEST_CRAFTS.items()}
    for reason, (prompt, _) in TEST_CRAFTS.items():
        file = f"{TEST_CRAFTED_SESSION}_{prompt}_t1.wav"
        check((file, reason) in flagged, f"flag ok: {reason}", f"flag: {reason}: {file} not flagged so")
    check(flagged == crafted, "ok flags: exactly the four crafted takes",
          f"flags: {sorted(flagged - crafted)} besides, {sorted(crafted - flagged)} missing")

    wrong = []
    for c in cases:
        want = TEST_CHOSEN.get((c["speaker"], case_prompt(c)), (f"{c['speaker']}-quiet-1", 1))
        if (c["session"], c["take"]) != want:
            wrong.append(f"{c['file']}: {c['session']} take {c['take']}, expected {want}")
    gaps = [(s, p) for (s, p), chosen in TEST_CHOSEN.items() if chosen is None]
    check(not wrong, f"ok chosen: every case's session and take as expected ({len(cases)} cases)",
          "chosen: " + "; ".join(wrong))
    for speaker, prompt in gaps:
        line = f"missing: {speaker} quiet {prompt}"
        check(re.findall(r"^missing: .*$", output, re.M) == [line] and not any(
            c["speaker"] == speaker and case_prompt(c) == prompt for c in cases),
            f"ok {line}", f"missing: expected exactly '{line}' and no case for it")
    check(listing(base) == before, f"ok store unchanged: {len(before)} files, SHA-256 listing identical",
          "store unchanged: the SHA-256 listing differs after assembling")

    seal = {(c["speaker"], c["sealed"]) for c in cases}
    check(seal == {("S01", False), ("S02", True)}, "ok seal: S01 false and S02 true on every case",
          f"seal: {sorted(seal)}")
    copy = fresh_copy(store, "split-no-s02")
    split = json.loads((copy / "speakers.json").read_text(encoding="utf-8"))
    del split["speakers"]["S02"]
    (copy / "speakers.json").write_bytes(dumps(split))
    code, output = run_cli(copy)
    check(code == 2 and f"refused: {(copy / 'speakers.json').as_posix()}: speaker S02" in output,
          "ok seal: S02 removed from the split list refuses the store, naming S02",
          f"seal: exit {code}: {output.strip()}")
    copy = fresh_copy(store, "split-s01-sealed")
    split["speakers"].update(S01="sealed", S02="sealed")
    (copy / "speakers.json").write_bytes(dumps(split))
    code, output = run_cli(copy)
    s01 = [c["sealed"] for c in json.loads((copy / "corpus" / "manifest.json").read_text(encoding="utf-8"))["cases"]
           if c["speaker"] == "S01"] if code == 0 else [None]
    check(code == 0 and s01 and not any(s01), "ok seal: S01 marked sealed still false on every S01 case (pilot)",
          f"seal: exit {code}, S01 sealed {s01}")

    copy = fresh_copy(store, "review")
    low = f"{TEST_CRAFTED_SESSION}_{TEST_CRAFTS['low-margin'][0]}_t1.wav"
    detected = next(c["speech"] for c in cases if c["file"].endswith("/" + low))
    entry = [{"start": s["start"] + 480, "end": s["end"] + 480} for s in detected]
    redo = f"{ALTERED_SESSION}_resume_fire_t1.wav"
    (copy / "review.json").write_bytes(dumps({"reviews": [
        {"file": low, "speech": entry, "note": "self-check"},
        {"file": redo, "speech": [{"start": 24000, "end": 48000}]}]}))
    code, output = run_cli(copy)
    reviewed = json.loads((copy / "corpus" / "manifest.json").read_text(encoding="utf-8"))["cases"] if code == 0 else []
    mine = [c for c in reviewed if c["file"].endswith("/" + low)]
    others = [c for c in reviewed if not c["file"].endswith("/" + low)]
    kept = {c["file"]: c["speech"] for c in cases}
    check(code == 0 and len(mine) == 1 and mine[0]["speech"] == entry and mine[0]["reviewed"] is True
          and all(c["reviewed"] is False and c["speech"] == kept[c["file"]] for c in others)
          and f"review: {redo}: not a chosen take" in output,
          f"ok review: {low} moved to the entry's bounds and reviewed; the others unreviewed and unmoved; "
          "the entry on a take not chosen reported",
          f"review: exit {code}: {output.strip()}")
    threshold = DETECTOR["params"]["thresholdDb"]
    code, output = run_cli(copy, "--detector-set", f"thresholdDb={threshold + 3}")
    moved = re.search(r"^detector: (\d+) bound\(s\) moved$", output, re.M)
    after = json.loads((copy / "corpus" / "manifest.json").read_text(encoding="utf-8"))["cases"] if code == 0 else []
    check(code == 0 and f"detector: thresholdDb: {threshold} -> {threshold + 3}" in output
          and moved is not None and int(moved[1]) > 0
          and any(c["file"].endswith("/" + low) and c["speech"] == entry for c in after),
          f"ok parameter change: thresholdDb {threshold} -> {threshold + 3}, {moved[1] if moved else '?'} bound(s) "
          "moved, the reviewed bound kept",
          f"parameter change: exit {code}: {output.strip()}")

    print(f"self-check: {sum(results)}/{len(results)} ok")
    return 0 if all(results) else 1


def detector_override(text):
    name, _, value = text.partition("=")
    if name not in DETECTOR["params"] or not value:
        raise argparse.ArgumentTypeError(f"not name=value with name one of {', '.join(DETECTOR['params'])}")
    try:
        return name, type(DETECTOR["params"][name])(value)
    except ValueError:
        raise argparse.ArgumentTypeError(f"{name}: {value!r} is not a {type(DETECTOR['params'][name]).__name__}")


def main(argv=None):
    ap = argparse.ArgumentParser(description="Assemble the R5 store into a corpus manifest (Tests~/Fixtures/R5-STORE.md).")
    ap.add_argument("store", nargs="?", type=Path, help="the store to assemble")
    ap.add_argument("--out", type=Path, help="output folder; default <store>/corpus")
    ap.add_argument("--detector-set", type=detector_override, action="append", default=[], metavar="NAME=VALUE",
                    help="try a detector value for this run")
    ap.add_argument("--prompts", type=Path, default=PROMPTS)
    mode = ap.add_mutually_exclusive_group()
    mode.add_argument("--check-prompts", action="store_true")
    mode.add_argument("--make-test-store", type=Path, metavar="DIR")
    mode.add_argument("--self-check", action="store_true")
    mode.add_argument("--agreement", type=Path, metavar="STORE")
    ap.add_argument("--live-finals", type=Path, metavar="PIN", help="with --make-test-store")
    ap.add_argument("--store", type=Path, dest="test_store", default=TEST_STORE, metavar="DIR",
                    help="with --self-check")
    ap.add_argument("--pin", type=Path, help="with --agreement; default <store>/corpus/pin.json")
    args = ap.parse_args(argv)

    assembling = not (args.check_prompts or args.make_test_store or args.self_check or args.agreement)
    if assembling != (args.store is not None):
        ap.error("give a store to assemble, or one of --check-prompts, --make-test-store, --self-check, --agreement")
    if not assembling and (args.out or args.detector_set):
        ap.error("--out and --detector-set go with a store to assemble")
    if args.live_finals and not args.make_test_store:
        ap.error("--live-finals goes with --make-test-store")
    if args.pin and not args.agreement:
        ap.error("--pin goes with --agreement")

    try:
        if args.check_prompts:
            return check_prompts(args.prompts)
        if args.make_test_store:
            return make_test_store(args.make_test_store, args.live_finals, args.prompts)
        if args.self_check:
            return self_check(args.test_store)
        if args.agreement:
            return agreement(args.agreement, args.pin or args.agreement / "corpus" / "pin.json", args.prompts)
        return assemble(args.store, args.out or args.store / "corpus", args.prompts, dict(args.detector_set))
    except Refusal as refusal:
        print(f"refused: {refusal}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    sys.exit(main())
