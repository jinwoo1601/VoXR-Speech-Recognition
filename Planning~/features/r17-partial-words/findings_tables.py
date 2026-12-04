"""Print findings.md's per-run tables, every cell copied from a run's partial-probe.md.

Usage: python3 findings_tables.py <OUT>
  (holds clean/, grid/, voices/, paced/ run with --partial-words, and base/, grid-off/, voices-off/, paced-off/ without)

Per gated run and group: the gated and the ungated (same words-on partials) wrong-fire rates with
their phrase counts, negative clips' would-be fires, the wrong fires the final got right, rescues
and truth gain; the non-empty partials judged with the switch off (the off run's Groups table) and
on; and the host decoder cost. Nothing is computed but the layout and 100/b, a rate's resolution.
"""

import re
import sys
from pathlib import Path

RUNS = [("clean", "base"), ("grid", "grid-off"), ("voices", "voices-off"), ("paced", "paced-off")]
SETTINGS = ["k=1", "k=2", "k=3", "T=100 ms", "T=200 ms"]


def cells(line):
    return [c.strip() for c in line.strip().strip("|").split("|")]


def tables(path):
    """{section heading: [row cells, header first]} for every table in the report."""
    out = {}
    section = None
    for line in path.read_text(encoding="utf-8").splitlines():
        if line.startswith("## "):
            section = line[3:].strip()
            continue
        if section and line.startswith("|"):
            row = cells(line)
            if not set(row[0]) <= {"-"}:
                out.setdefault(section, []).append(row)
    return out


def truth(report, heading):
    rows = {r[0]: r for r in report[heading][1:]}
    if list(rows) != SETTINGS:
        sys.exit(f"{heading}: settings {list(rows)}")
    return rows


def short(cell, unit):
    m = re.match(rf"^(\d+) of (\d+) {unit}$", cell)
    if not m:
        sys.exit(f"unparsed cell {cell!r}")
    return f"{m.group(1)}/{m.group(2)}"


def resolution(rate):
    m = re.match(r"^\d+/(\d+) ", rate)
    b = int(m.group(1)) if m else 0
    return "-" if b == 0 else f"{100 / b:.1f} %"


def table(head, rows):
    print("| " + " | ".join(head) + " |")
    print("|" + "---|" * len(head))
    for row in rows:
        print("| " + " | ".join(row) + " |")
    print()


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    if len(sys.argv) != 2:
        sys.exit("usage: findings_tables.py <OUT>")
    root = Path(sys.argv[1])
    for run, off in RUNS:
        on_report = tables(root / run / "partial-probe.md")
        off_report = tables(root / off / "partial-probe.md")
        groups = [r[0] for r in on_report["Groups"][1:]]
        judged_on = {r[0]: r[3] for r in on_report["Groups"][1:]}
        judged_off = {r[0]: r[3] for r in off_report["Groups"][1:]}
        cost = {r[0]: r for r in on_report["Decoder cost, host-only"][1:]}
        print(f"### Run: {run}")
        print()
        print("Wrong-fire rate, gated, then ungated over the same words-on partials; each with the phrases in its denominator and its resolution (100/b):")
        print()
        rows = []
        for g in groups:
            gated, ungated = truth(on_report, "Gated truth — " + g), truth(on_report, "Truth — " + g)
            for s in SETTINGS:
                rows.append([
                    g, s,
                    f"{gated[s][1]}, {gated[s][2]} phr", resolution(gated[s][1]),
                    f"{ungated[s][1]}, {ungated[s][2]} phr",
                    gated[s][8], ungated[s][8],
                ])
        table(["Group", "Setting", "Gated wrong / with a would-be fire", "Gated resolution",
               "Ungated wrong / with a would-be fire", "Gated negative would-be fires / clips",
               "Ungated negative would-be fires / clips"], rows)
        print("Beside each gated rate: the wrong fires the final got right, rescues, and truth gain (gated, then ungated):")
        print()
        rows = []
        for g in groups:
            gated, ungated = truth(on_report, "Gated truth — " + g), truth(on_report, "Truth — " + g)
            for s in SETTINGS:
                def gain(r):
                    return "none" if r[7] == "0" else f"{r[5]} / {r[6]}, n={r[7]}"
                rows.append([
                    g, s,
                    short(gated[s][3], "wrong would-be fires"), short(gated[s][4], "right would-be fires"), gain(gated[s]),
                    short(ungated[s][3], "wrong would-be fires"), short(ungated[s][4], "right would-be fires"), gain(ungated[s]),
                ])
        table(["Group", "Setting", "Gated: final got right", "Gated: rescues", "Gated: gain p50 / p90",
               "Ungated: final got right", "Ungated: rescues", "Ungated: gain p50 / p90"], rows)
        print(f"The stream and the cost: non-empty partials judged, switch off (run {off}) and on (run {run}); the host-only decoder cost per partial call:")
        print()
        rows = []
        for g in groups:
            c = cost[g]
            rows.append([g, judged_off.get(g, "absent"), judged_on[g], c[1],
                         f"{c[2]} / {c[3]} / {c[4]}", f"{c[5]} / {c[6]} / {c[7]}"])
        table(["Group", "Partials judged, off", "Partials judged, on", "Calls (n)",
               "Off p50 / p90 / max", "On p50 / p90 / max"], rows)


if __name__ == "__main__":
    sys.exit(main())
