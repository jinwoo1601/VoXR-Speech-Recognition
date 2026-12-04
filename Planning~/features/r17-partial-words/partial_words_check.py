"""A2, A3 and A13 (A3 as the requirements' dated note of 2026-12-04T08:10Z amends it).

Usage: python3 partial_words_check.py <off-run> <on-run> [<on-run> ...]

A2: in the first on-run's dump.jsonl, every non-empty partial carries `partial_result`, each word with
`word`, `start`, `end` and `conf`, its words joined by single spaces equal to its `partial`.
A3: per clip of the off-run's dump.jsonl and the first on-run's, whether the delivered partial-text
sequences differ, the non-empty partials delivered off and on, and every final's text equal.
A13: per dump of each on-run, within a segment (the partials since the last final, and that final),
each partial word whose final word at the same index has the same text: |partial start - final start|,
p50, p90 and max, nearest-rank, with n.
Exit 0 only when A2 has no failure and no final differs.
"""

import json
import math
import sys
from pathlib import Path

DUMPS = ["dump.jsonl", "cond.jsonl", "voice.jsonl", "matched.jsonl", "paced.jsonl"]


def records(path):
    for line in path.read_text(encoding="utf-8").splitlines():
        yield json.loads(line)


def by_case(path):
    """{case: [(final, payload)]} in delivery order."""
    out = {}
    for r in records(path):
        if r["kind"] == "case":
            out[r["case"]] = []
        elif r["kind"] == "result" and "payload" in r:
            out[r["case"]].append((r["final"], r["payload"]))
    return out


def nearest_rank(sorted_values, p):
    return sorted_values[max(1, math.ceil(p * len(sorted_values) / 100)) - 1]


def a2(cases):
    checked = failures = 0
    for case, results in cases.items():
        for final, payload in results:
            text = payload.get("partial", "")
            if final or not text.strip():
                continue
            checked += 1
            words = payload.get("partial_result")
            ok = isinstance(words, list) and all(
                isinstance(w, dict) and {"word", "start", "end", "conf"} <= w.keys()
                and all(isinstance(w[k], (int, float)) for k in ("start", "end", "conf"))
                for w in words
            )
            if not ok or " ".join(w["word"] for w in words) != text:
                failures += 1
                print(f"A2 failure: {case}: {json.dumps(payload)[:200]}")
    print(f"A2: {checked} non-empty partials checked, {failures} failures")
    if checked == 0:
        print("A2 failure: no non-empty partial to check")
        return 1
    return failures


def a3(off, on):
    differing = final_differences = off_partials = on_partials = 0
    for case in off:
        def partials(results):
            return [p.get("partial", "") for f, p in results if not f]

        def finals(results):
            return [p.get("text", "") for f, p in results if f]

        a, b = on.get(case, []), off[case]
        off_partials += sum(1 for t in partials(b) if t.strip())
        on_partials += sum(1 for t in partials(a) if t.strip())
        differs = partials(a) != partials(b)
        differing += differs
        print(f"A3: clip {case}: partial-text sequences {'differ' if differs else 'equal'}; "
              f"non-empty partials off {sum(1 for t in partials(b) if t.strip())}, "
              f"on {sum(1 for t in partials(a) if t.strip())}")
        if finals(a) != finals(b):
            final_differences += 1
            print(f"A3 final difference: {case}: off {finals(b)}, on {finals(a)}")
    print(f"A3: {len(off)} clips compared; partial-text sequences differing: {differing} of {len(off)}")
    print(f"A3: non-empty partials delivered: off {off_partials}, on {on_partials}")
    print(f"A3: finals: {final_differences} differences")
    return final_differences


def a13(run):
    for name in DUMPS:
        path = run / name
        if not path.exists():
            continue
        diffs = []
        for results in by_case(path).values():
            pending = []
            for final, payload in results:
                if not final:
                    pending.append(payload.get("partial_result") or [])
                    continue
                words = payload.get("result") or []
                for partial in pending:
                    for i, w in enumerate(partial):
                        if i < len(words) and words[i]["word"] == w["word"]:
                            diffs.append(abs(w["start"] - words[i]["start"]))
                pending = []
        diffs.sort()
        if diffs:
            shown = ", ".join(
                f"{label} {v:.3f} s"
                for label, v in (("p50", nearest_rank(diffs, 50)), ("p90", nearest_rank(diffs, 90)), ("max", diffs[-1]))
            )
        else:
            shown = "none"
        print(f"A13: {run.name}/{name}: |partial start - final start|: {shown}, n={len(diffs)}")


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    if len(sys.argv) < 3:
        sys.exit("usage: partial_words_check.py <off-run> <on-run> [<on-run> ...]")
    off_run, on_runs = Path(sys.argv[1]), [Path(a) for a in sys.argv[2:]]
    on = by_case(on_runs[0] / "dump.jsonl")
    bad = a2(on) + a3(by_case(off_run / "dump.jsonl"), on)
    for run in on_runs:
        a13(run)
    return 0 if bad == 0 else 1


if __name__ == "__main__":
    sys.exit(main())
