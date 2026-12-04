"""Print findings.md's per-run tables from each run's partial-probe.md `## Truth — <group>` tables.

Usage: python3 truth_tables.py <runs-root>   (holds clean/, grid/, voices/, paced/)
Every cell is copied from a report cell; nothing is computed but the layout.
"""

import re
import sys
from pathlib import Path

RUNS = ["clean", "grid", "voices", "paced"]
SETTINGS = ["k=1", "k=2", "k=3", "T=100 ms", "T=200 ms"]


def cells(line):
    return [c.strip() for c in line.strip().strip("|").split("|")]


def truth_rows(path):
    """[(group, {setting: row cells})] in report order."""
    groups = []
    rows = None
    header = None
    for line in path.read_text(encoding="utf-8").splitlines():
        if line.startswith("## "):
            m = re.match(r"^## Truth — (.+)$", line)
            rows = {} if m else None
            header = None
            if m:
                groups.append((m.group(1), rows))
            continue
        if rows is None or not line.startswith("|"):
            continue
        row = cells(line)
        if header is None:
            header = row
            continue
        if set(row[0]) <= {"-"}:
            continue
        rows[row[0]] = row
    for group, rows in groups:
        if list(rows) != SETTINGS:
            sys.exit(f"{path}: group {group} has settings {list(rows)}")
    return groups


def short(cell, unit):
    """`3 of 36 right would-be fires` -> `3/36`."""
    m = re.match(rf"^(\d+) of (\d+) {unit}$", cell)
    if not m:
        sys.exit(f"unparsed cell {cell!r}")
    return f"{m.group(1)}/{m.group(2)}"


def table(title, groups, cell, extra=None):
    print(title)
    print()
    head = ["Group"] + SETTINGS + ([extra[0]] if extra else [])
    print("| " + " | ".join(head) + " |")
    print("|" + "---|" * len(head))
    for group, rows in groups:
        out = [group] + [cell(rows[s]) for s in SETTINGS]
        if extra:
            out.append(extra[1](rows))
        print("| " + " | ".join(out) + " |")
    print()


def negatives(rows):
    """The negative column, one value when every setting agrees, else each setting's."""
    values = [rows[s][8] for s in SETTINGS]
    if len(set(values)) == 1:
        return values[0]
    return "; ".join(f"{s} {v}" for s, v in zip(SETTINGS, values))


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    if len(sys.argv) != 2:
        sys.exit("usage: truth_tables.py <runs-root>")
    root = Path(sys.argv[1])
    for run in RUNS:
        groups = truth_rows(root / run / "partial-probe.md")
        print(f"### Run: {run}")
        print()
        table(
            "Wrong-fire rate, wrong ÷ positive clips with a would-be fire, with the phrases in that denominator:",
            groups,
            lambda r: f"{r[1]}, {r[2]} phr",
            ("Negative would-be fires / clips, every setting", negatives),
        )
        table(
            "Wrong fires the final got right, out of the wrong would-be fires:",
            groups,
            lambda r: short(r[3], "wrong would-be fires"),
        )
        table(
            "Rescues (right would-be fire, final fired nothing or not the truth), out of the right would-be fires:",
            groups,
            lambda r: short(r[4], "right would-be fires"),
        )
        table(
            "Truth gain, p50 / p90 with n (right would-be fire, final fired the same command):",
            groups,
            lambda r: "none" if r[7] == "0" else f"{r[5]} / {r[6]}, n={r[7]}",
        )


if __name__ == "__main__":
    sys.exit(main())
