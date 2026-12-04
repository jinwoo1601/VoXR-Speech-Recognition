"""A11 (as the requirements' dated note of 2026-12-04T08:10Z amends it): the switch-off runs reproduce r17-rescore.

Every cell of r17-rescore findings.md's per-run tables ("## The tables, per run") is compared with the
same cell laid out, by r17-rescore's own truth_tables.py, from this tree's switch-off run of that group.

Usage: python3 reproduce.py <OUT>   (holds base/, grid-off/, voices-off/, paced-off/)
Exit 0 only when every findings cell was found and equal.
"""

import contextlib
import importlib.util
import io
import sys
from pathlib import Path

RESCORE = Path(__file__).resolve().parent.parent / "r17-rescore"
RUNS = {"clean": "base", "grid": "grid-off", "voices": "voices-off", "paced": "paced-off"}


def load_truth_tables():
    spec = importlib.util.spec_from_file_location("truth_tables", RESCORE / "truth_tables.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def layout(tt, out):
    """The per-run tables truth_tables.py prints, for this tree's switch-off runs."""
    text = io.StringIO()
    with contextlib.redirect_stdout(text):
        for run, folder in RUNS.items():
            groups = tt.truth_rows(out / folder / "partial-probe.md")
            print(f"### Run: {run}")
            print()
            tt.table(
                "Wrong-fire rate, wrong ÷ positive clips with a would-be fire, with the phrases in that denominator:",
                groups,
                lambda r: f"{r[1]}, {r[2]} phr",
                ("Negative would-be fires / clips, every setting", tt.negatives),
            )
            tt.table(
                "Wrong fires the final got right, out of the wrong would-be fires:",
                groups,
                lambda r: tt.short(r[3], "wrong would-be fires"),
            )
            tt.table(
                "Rescues (right would-be fire, final fired nothing or not the truth), out of the right would-be fires:",
                groups,
                lambda r: tt.short(r[4], "right would-be fires"),
            )
            tt.table(
                "Truth gain, p50 / p90 with n (right would-be fire, final fired the same command):",
                groups,
                lambda r: "none" if r[7] == "0" else f"{r[5]} / {r[6]}, n={r[7]}",
            )
    return text.getvalue()


def cells(text):
    """{(run, title, group, column): cell} for every data cell of every table, Group column aside."""
    out = {}
    run = title = header = None
    for line in text.splitlines():
        if line.startswith("### Run: "):
            run, title, header = line[len("### Run: "):].strip(), None, None
        elif line.startswith("|") and run and title:
            row = [c.strip() for c in line.strip().strip("|").split("|")]
            if header is None:
                header = row
            elif not set(row[0]) <= {"-"}:
                for column, cell in zip(header[1:], row[1:]):
                    out[(run, title, row[0], column)] = cell
        elif line.strip():
            title, header = line.strip(), None
    return out


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    if len(sys.argv) != 2:
        sys.exit("usage: reproduce.py <OUT>")
    findings = (RESCORE / "findings.md").read_text(encoding="utf-8")
    at = findings.index("## The tables, per run")
    end = findings.find("\n## ", at + 1)
    want = cells(findings[at : end if end >= 0 else len(findings)])
    got = cells(layout(load_truth_tables(), Path(sys.argv[1])))
    mismatches = 0
    for key, cell in want.items():
        if got.get(key) != cell:
            mismatches += 1
            print(f"mismatch {key}: findings {cell!r}, run {got.get(key)!r}")
    print(f"findings cells {len(want)}, compared {len(want)}, {mismatches} mismatches")
    return 0 if mismatches == 0 and want else 1


if __name__ == "__main__":
    sys.exit(main())
