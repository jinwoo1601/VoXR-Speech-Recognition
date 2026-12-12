#!/usr/bin/env python3
# =============================================================================
# Purpose:  Write or extend the R5 store's speaker-split list, speakers.json, from a seeded assignment before a speaker's first take; self-check the writer
# Layer:    Tests.Fixtures
# Owns:     extend (the assignment), the speakers.json writer and its self-check
# Depends:  assemble (Refusal, SPLIT, SCRATCH, dumps, load_json, read_split, speaker_key); the standard library only. The file contract is R5-STORE.md beside this file
# =============================================================================

import argparse
import contextlib
import io
import os
import random
import re
import shutil
import sys
from pathlib import Path

# No __pycache__ in Tests~/Fixtures: git would see it.
sys.dont_write_bytecode = True
from assemble import SCRATCH, SPLIT, Refusal, dumps, load_json, read_split, speaker_key  # noqa: E402

CHECK = SCRATCH / "r5-recorder" / "speakers-check"
SPEAKER_ID = re.compile(r"S\d{2,}")
DEV, SEALED = SPLIT


def extend(entries, seed, pilot, campaign):
    entries = dict(entries)
    added = []
    for speaker in sorted(set(pilot) - entries.keys(), key=speaker_key):
        entries[speaker] = DEV
        added.append(speaker)
    batch = sorted(set(campaign) - entries.keys(), key=speaker_key)
    # A string seed is hashed with SHA-512, so the shuffle is the same on every run and machine.
    random.Random(f"{seed}:{' '.join(batch)}").shuffle(batch)
    sides = list(entries.values())
    first = SEALED if sides.count(SEALED) < sides.count(DEV) else DEV
    order = (first, DEV if first == SEALED else SEALED)
    for i, speaker in enumerate(batch):
        entries[speaker] = order[i % 2]
        added.append(speaker)
    return entries, added


def write_split(store, seed, pilot, campaign):
    path = Path(store) / "speakers.json"
    if path.exists():
        old = read_split(path, ())
        old_seed = load_json(path)["seed"]
        if seed is not None and seed != old_seed:
            raise Refusal(path, f"its seed is {old_seed}, not {seed}: an assignment keeps the seed it was written with")
        seed = old_seed
    elif seed is None:
        raise Refusal(path, "missing; give --seed to write a new one")
    else:
        old = {}

    entries, added = extend(old, seed, pilot, campaign)
    for speaker in sorted(set(pilot) | set(campaign), key=speaker_key):
        if speaker in old:
            print(f"unchanged {speaker} {old[speaker]}")
    for speaker in added:
        print(f"added {speaker} {entries[speaker]}")
    if added:
        path.parent.mkdir(parents=True, exist_ok=True)
        doc = {"seed": seed, "speakers": {s: entries[s] for s in sorted(entries, key=speaker_key)}}
        tmp = path.with_name(path.name + ".tmp")
        tmp.write_bytes(dumps(doc))
        os.replace(tmp, path)
    sides = list(entries.values())
    print(f"{path.as_posix()}: seed {seed}, {len(added)} added, {sides.count(DEV)} dev, {sides.count(SEALED)} sealed")
    return 0


def run_cli(*argv):
    buf = io.StringIO()
    with contextlib.redirect_stdout(buf), contextlib.redirect_stderr(buf):
        try:
            code = main([str(a) for a in argv])
        except SystemExit as e:
            code = e.code
    return code, buf.getvalue()


def ids(first, last):
    return [f"S{n:02d}" for n in range(first, last + 1)]


def self_check():
    shutil.rmtree(CHECK, ignore_errors=True)
    results = []

    def check(ok, passed, failed):
        results.append(ok)
        print(passed if ok else "FAIL " + failed)

    def write(name, *argv):
        store = CHECK / name
        code, output = run_cli(store, *argv)
        file = store / "speakers.json"
        return code, output, file

    def split(file):
        try:
            return read_split(file, ())
        except Refusal:
            return {}

    def seed_of(file):
        try:
            return load_json(file)["seed"]
        except (Refusal, KeyError, TypeError):
            return None

    seed = 20261214
    campaign = ids(3, 12)

    code, output, a = write("a", "--seed", seed, "--campaign", *campaign)
    sides = list(split(a).values()) if code == 0 else []
    check(code == 0 and sorted(split(a)) == sorted(campaign) and sides.count(DEV) == 5 and sides.count(SEALED) == 5,
          "ok balanced: 10 campaign ids give 5 dev and 5 sealed",
          f"balanced: exit {code}, {sides.count(DEV)} dev, {sides.count(SEALED)} sealed: {output.strip()}")

    code, output, b = write("b", "--seed", seed, "--campaign", *reversed(campaign))
    check(code == 0 and b.read_bytes() == a.read_bytes(),
          "ok same seed: a second store from the same seed and ids, listed in another order, is byte-identical",
          f"same seed: exit {code}, files differ: {output.strip()}")

    code, output, c = write("c", "--seed", seed + 1, "--campaign", *campaign)
    check(code == 0 and split(c) != split(a),
          f"ok different seed: seed {seed + 1} gives a different assignment from seed {seed}",
          f"different seed: exit {code}, same assignment: {output.strip()}")

    code, output, d = write("d", "--seed", seed, "--pilot", "S01", "S02", "--campaign", *campaign)
    entries = split(d) if code == 0 else {}
    new = [entries.get(s) for s in campaign]
    check(code == 0 and entries.get("S01") == DEV and entries.get("S02") == DEV
          and new.count(DEV) == 5 and new.count(SEALED) == 5,
          "ok pilot: S01 and S02 written dev; the 10 campaign ids beside them still 5 dev and 5 sealed",
          f"pilot: exit {code}: {entries}: {output.strip()}")

    code, output, e = write("e", "--seed", seed, "--pilot", "S01", "--campaign", "S01", "S02")
    check(code == 0 and split(e).get("S01") == DEV,
          "ok pilot and campaign: an id listed as both is written dev",
          f"pilot and campaign: exit {code}: {split(e) if code == 0 else {}}: {output.strip()}")

    before = split(a)
    code, output = run_cli(a.parent, "--campaign", *ids(3, 16))
    after = split(a)
    kept = {s: after.get(s) for s in before}
    added = [after.get(s) for s in ids(13, 16)]
    unchanged_lines = sum(f"unchanged {s} {v}" in output for s, v in before.items())
    check(code == 0 and kept == before and len(after) == 14 and added.count(DEV) == 2 and added.count(SEALED) == 2
          and unchanged_lines == 10 and seed_of(a) == seed,
          "ok extend: a re-run with 4 more ids and no --seed adds them (2 dev, 2 sealed), keeps the file's seed, "
          "and leaves the 10 old entries unchanged",
          f"extend: exit {code}: before {before}, after {after}: {output.strip()}")

    sealed = next((s for s, v in after.items() if v == SEALED), None)
    code, output = run_cli(a.parent, "--pilot", sealed)
    check(code == 0 and split(a) == after and f"unchanged {sealed} sealed" in output,
          f"ok never changed: {sealed}, already sealed, listed again as pilot stays sealed",
          f"never changed: exit {code}: {split(a)}: {output.strip()}")

    held = a.read_bytes()
    code, output = run_cli(a.parent, "--seed", seed + 7, "--campaign", "S99")
    check(code == 2 and f"refused: {a.as_posix()}: its seed is {seed}" in output and a.read_bytes() == held,
          "ok conflicting seed: refused with exit 2, naming the file, and the file is byte-identical",
          f"conflicting seed: exit {code}, file {'unchanged' if a.read_bytes() == held else 'changed'}: {output.strip()}")

    keys = list(after)
    check(not held.startswith(b"\xef\xbb\xbf") and b"\r" not in held and held.decode("utf-8")
          and keys == sorted(keys, key=speaker_key),
          "ok bytes: UTF-8 with no byte-order mark, LF line ends, speaker keys in order",
          f"bytes: starts {held[:3]!r}, {held.count(b'\r')} CR, keys {keys}")

    try:
        read = read_split(a, ids(3, 16))
        accepted, detail = read == after, f"read {read}"
    except Refusal as refusal:
        accepted, detail = False, str(refusal)
    check(accepted, "ok assembler: assemble.py's read_split accepts the file with all 14 speakers",
          f"assembler: {detail}")

    code, output, f = write("f", "--campaign", "S03")
    check(code == 2 and "give --seed" in output and not f.parent.exists(),
          "ok no seed: a new file with no --seed is refused with exit 2, nothing written",
          f"no seed: exit {code}: {output.strip()}")

    code, output, g = write("g", "--seed", seed, "--campaign", "S03", "S4")
    check(code == 2 and "S4" in output and not g.parent.exists(),
          "ok bad id: S4 is refused with exit 2, nothing written",
          f"bad id: exit {code}: {output.strip()}")

    print(f"self-check: {sum(results)}/{len(results)} ok")
    return 0 if all(results) else 1


def speaker_id(text):
    if not SPEAKER_ID.fullmatch(text):
        raise argparse.ArgumentTypeError(f"{text!r} is not S and two or more digits")
    return text


def main(argv=None):
    ap = argparse.ArgumentParser(
        description="Write or extend <store>/speakers.json from a seeded split (Tests~/Fixtures/R5-STORE.md).")
    ap.add_argument("store", nargs="?", type=Path, help="the store whose speakers.json to write or extend")
    ap.add_argument("--seed", type=int, help="the assignment's seed; default the existing file's")
    ap.add_argument("--pilot", type=speaker_id, nargs="+", default=[], metavar="ID", help="pilot speakers, written dev")
    ap.add_argument("--campaign", type=speaker_id, nargs="+", default=[], metavar="ID",
                    help="campaign speakers, split between dev and sealed")
    ap.add_argument("--self-check", action="store_true")
    args = ap.parse_args(argv)

    if args.self_check:
        if args.store or args.seed is not None or args.pilot or args.campaign:
            ap.error("--self-check takes no other argument")
        return self_check()
    if args.store is None or not (args.pilot or args.campaign):
        ap.error("give a store and at least one --pilot or --campaign id, or --self-check")

    try:
        return write_split(args.store, args.seed, args.pilot, args.campaign)
    except Refusal as refusal:
        print(f"refused: {refusal}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    sys.exit(main())
