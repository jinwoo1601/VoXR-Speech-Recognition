"""A6: the re-made runs reproduce the probe's logs.

Every rate cell in the probe's findings tables (contradicted / with a would-be fire, and
the phrase count) is compared with the same group and setting in the re-made run's
partial-probe.md `## Rates — <group>` table.

Usage: python3 reproduce.py <runs-root>   (holds clean/, grid/, voices/, paced/)
Exit 0 only when every findings cell was found and equal.
"""

import re
import sys
from pathlib import Path

FINDINGS = Path(__file__).resolve().parent.parent / "r17-partial-probe" / "findings.md"
SETTINGS = ["k=1", "k=2", "k=3", "T=100 ms", "T=200 ms"]
SECTIONS = {
    "## Clean, the baseline voice": "clean",
    "## The grid, seed 7, per condition": "grid",
    "## The 12 Kokoro voices, per voice": "voices",
    "## Paced, the device-like 20 ms cadence": "paced",
}
FINDINGS_CELL = re.compile(r"^(\d+)/(\d+) \((?:[\d.]+ %|no would-be fire)\), (\d+) phr$")
REPORT_RATE = re.compile(r"^(\d+)/(\d+) \((?:[\d.]+ %|no would-be fire)\)$")


def cells(line):
    return [c.strip() for c in line.strip().strip("|").split("|")]


def findings_cells():
    """{(run, group, setting): (contradicted, with_fire, phrases)} from each section's rate table."""
    out = {}
    run = None
    header = None
    for line in FINDINGS.read_text(encoding="utf-8").splitlines():
        if line.startswith("## "):
            run = SECTIONS.get(line.strip())
            header = None
            continue
        if not line.startswith("|"):
            header = None
            continue
        if run is None:
            continue
        row = cells(line)
        if header is None:
            header = row
            continue
        if set(row[0]) <= {"-"} or header[-1] != "Negative would-be fires":
            continue
        if header[1:6] != SETTINGS:
            sys.exit(f"findings: unexpected header {header}")
        for setting, cell in zip(SETTINGS, row[1:6]):
            m = FINDINGS_CELL.match(cell)
            if not m:
                sys.exit(f"findings: unparsed cell {run}/{row[0]}/{setting}: {cell!r}")
            out[(run, row[0], setting)] = tuple(int(g) for g in m.groups())
    return out


def report_cells(path, run):
    """{(run, group, setting): (contradicted, with_fire, phrases)} from the report's Rates tables."""
    out = {}
    group = None
    header = None
    for line in path.read_text(encoding="utf-8").splitlines():
        if line.startswith("## "):
            m = re.match(r"^## Rates — (.+)$", line)
            group = m.group(1) if m else None
            header = None
            continue
        if group is None or not line.startswith("|"):
            continue
        row = cells(line)
        if header is None:
            header = row
            continue
        if set(row[0]) <= {"-"}:
            continue
        m = REPORT_RATE.match(row[1])
        if not m:
            sys.exit(f"{path}: unparsed rate cell {group}/{row[0]}: {row[1]!r}")
        out[(run, group, row[0])] = (int(m.group(1)), int(m.group(2)), int(row[2]))
    return out


def main():
    if len(sys.argv) != 2:
        sys.exit("usage: reproduce.py <runs-root>")
    root = Path(sys.argv[1])
    want = findings_cells()
    have = {}
    for run in SECTIONS.values():
        report = root / run / "partial-probe.md"
        if not report.is_file():
            sys.exit(f"missing {report}")
        have.update(report_cells(report, run))
    mismatches = 0
    for key, expected in sorted(want.items()):
        got = have.get(key)
        if got != expected:
            mismatches += 1
            print(f"MISMATCH {key}: findings {expected}, re-made {got}")
    print(f"{len(want)} cells compared, {mismatches} mismatches")
    return 0 if mismatches == 0 and want else 1


if __name__ == "__main__":
    sys.exit(main())
