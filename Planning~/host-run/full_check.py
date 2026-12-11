# ============================================================================
# Purpose:  The full check: host_run.py, then the gates the diff calls for
# Layer:    Planning~.host-run
# Owns:     (script, no public types)
# Depends:  Planning~/host-run/host_run.py, D:/Workspace/harness/plugins/harness/scripts/run.py (both run, not imported)
# ============================================================================
import json
import os
import posixpath
import subprocess
import sys
import xml.etree.ElementTree as ElementTree
from collections import namedtuple

BASH = "C:/Program Files/Git/bin/bash.exe"
RUN = "D:/Workspace/harness/plugins/harness/scripts/run.py"
BASE_DEFAULT = "main"
TAIL_LINES = 30
GREEN, RED, STOP = "green", "red", "stop"
LABELS = {GREEN: "green", RED: "not green", STOP: "stop"}
CONFGEN = "NativeBridge~/harness/confgen/confgen.csproj"
SO = "NativeBridge~/build/libvosk-bridge.so"
EXPECTATIONS = "NativeBridge~/harness/expectations.json"
RECIPE = "Planning~/verification-recipe.md"
LISTING_HEADING = "### SamplesCompile.csproj"
PROVISIONING = 'NativeBridge~/harness/README.md "## Provisioning a branch tree"'
FIXTURES = "Tests~/Fixtures/audio/tts/"
VENDOR = (
    ("vosk-win64-0.3.45", os.path.isdir),
    ("vosk-model-small-en-us-0.15", os.path.isdir),
    ("webrtc-audio-processing-2.1.tar.xz", os.path.isfile),
    ("abseil-cpp-20240722.0.tar.gz", os.path.isfile),
)

ARM64_BLOCK = r'''CMAKE="/c/Program Files/Unity/Hub/Editor/6000.4.7f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/cmake/3.22.1/bin/cmake.exe"
NDK_WIN="C:/Program Files/Unity/Hub/Editor/6000.4.7f1/Editor/Data/PlaybackEngines/AndroidPlayer/NDK"

"$CMAKE" -B "NativeBridge~/build" \
         -S "NativeBridge~" \
         -DCMAKE_TOOLCHAIN_FILE="$NDK_WIN/build/cmake/android.toolchain.cmake" \
         -DANDROID_ABI=arm64-v8a -DANDROID_PLATFORM=android-27 -DANDROID_STL=c++_shared \
         -DCMAKE_BUILD_TYPE=Release \
         -DCMAKE_MAKE_PROGRAM="C:/Program Files/Unity/Hub/Editor/6000.4.7f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/cmake/3.22.1/bin/ninja.exe" \
         -G Ninja

"$CMAKE" --build "NativeBridge~/build" --config Release -j 4'''

DESKTOP_PREFIX = "(cd NativeBridge~ && ls -d 'C:/Program Files/Microsoft Visual Studio/2022/Community' 'C:/Program Files/Unity/Hub/Editor/6000.4.7f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/cmake/3.22.1/bin/cmake.exe' >/dev/null && 'C:/Program Files/Unity/Hub/Editor/6000.4.7f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/cmake/3.22.1/bin/cmake.exe' --preset windows-x64 '-DCMAKE_GENERATOR_INSTANCE=C:/Program Files/Microsoft Visual Studio/2022/Community' && 'C:/Program Files/Unity/Hub/Editor/6000.4.7f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/cmake/3.22.1/bin/cmake.exe' --build --preset windows-x64 && dotnet build harness/confgen/confgen.csproj --artifacts-path build-confgen && dotnet build-confgen/bin/confgen/debug/confgen.dll --model vendor/vosk-model-small-en-us-0.15 --out vendor/overlaid/continuous-default --profile Automatic --mode Continuous)"

DESKTOP_HARNESS = '(cd NativeBridge~ && ./build-windows/bin/vosk-bridge-harness.exe --model vendor/overlaid/continuous-default --fixtures "../Tests~/Fixtures/audio/tts" --manifest harness/expectations.json)'

TREE = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))).replace("\\", "/")
HOST_RUN = f"{TREE}/Planning~/host-run/host_run.py"
LOGS = f"{TREE}/.scratch/full-check"
SAMPLES_DIR = f"{TREE}/.scratch/samples-compile"

Gate = namedtuple("Gate", "name trigger run")


class Refused(Exception):
    pass


def out(line):
    print(line, flush=True)


def stop(what):
    out(f"stop: {what}")
    return 3


def same_path(a, b):
    return os.path.normcase(os.path.normpath(a)) == os.path.normcase(os.path.normpath(b))


def parse_json(data):
    try:
        return json.loads(data)
    except ValueError:
        return None


def parse_args(argv):
    if not argv:
        return BASE_DEFAULT, None
    if argv[0] != "--base":
        return None, f"bad argument: {argv[0]}"
    if len(argv) < 2 or not argv[1]:
        return None, "bad argument: --base needs a ref"
    if argv[1].startswith("-"):
        return None, f"bad argument: --base {argv[1]}"
    if len(argv) > 2:
        return None, f"bad argument: {argv[2]}"
    return argv[1], None


def run_logged(argv, log, cwd=TREE):
    done = subprocess.run(argv, cwd=cwd, capture_output=True, encoding="utf-8", errors="replace")
    with open(log, "a", encoding="utf-8") as f:
        f.write(f"$ {' '.join(argv)}\n{done.stdout}{done.stderr}exit {done.returncode}\n")
    return done


def run_heavy(argv, log, cwd=TREE):
    done = run_logged([sys.executable, RUN, "--", *argv], log, cwd)
    lines = done.stdout.splitlines(keepends=True)
    # Only a `run: exit` line shows run.py ran the command, so a crash is never read as its exit.
    if not any(line.startswith("run: exit") for line in lines):
        refused = [line.strip() for line in lines if line.startswith("run: refused")]
        raise Refused(refused[0] if refused else f"run.py exit {done.returncode} without running the command")
    done.stdout = "".join(line for line in lines if not line.startswith("run: "))
    return done


def changed_paths(base):
    done = subprocess.run(
        ["git", "-C", TREE, "diff", "--name-only", "--no-renames", "-z", f"{base}...HEAD"],
        capture_output=True,
        encoding="utf-8",
        errors="replace",
    )
    if done.returncode != 0:
        return None, f"git diff --name-only {base}...HEAD exited {done.returncode}: {' '.join(done.stderr.split())}"
    return [path for path in done.stdout.split("\0") if path], None


def confgen_sources():
    folder = posixpath.dirname(CONFGEN)
    root = ElementTree.parse(f"{TREE}/{CONFGEN}").getroot()
    includes = (item.get("Include") for item in root.iter("Compile"))
    return {posixpath.normpath(posixpath.join(folder, include.replace("\\", "/"))) for include in includes if include}


def always(paths):
    return True


def touches_native(paths):
    linked = confgen_sources()
    return any(path.startswith("NativeBridge~/") or path in linked for path in paths)


def touches_desktop(paths):
    return touches_native(paths) or any(path.startswith(FIXTURES) for path in paths)


def touches_samples(paths):
    return any((path.startswith("Runtime/") and path.endswith(".cs")) or path.startswith("Samples~/") for path in paths)


def leftovers(porcelain):
    found = []
    for line in porcelain.splitlines():
        paths = [path.strip('"') for path in line[3:].split(" -> ")]
        if any(path == "Tests.meta" or path.split("/")[0] == "Tests" for path in paths):
            found.append(line)
    return found


def tests_leftovers(log, paths=()):
    done = run_logged(["git", "-C", TREE, "status", "--porcelain", "--untracked-files=normal"], log)
    if done.returncode != 0:
        return STOP, f"git status exited {done.returncode}"
    found = leftovers(done.stdout)
    if found:
        return RED, f"left in the tree: {'; '.join(found)}"
    modified = [line for line in done.stdout.splitlines() if not line.startswith("??")]
    if modified:
        return RED, f"tracked changes not in HEAD, so the run did not test HEAD: {'; '.join(modified)}"
    return GREEN, "no Tests or Tests.meta, no tracked change in git status"


def native_arm64(log, paths=()):
    so = f"{TREE}/{SO}"
    try:
        os.remove(so)
    except OSError:
        pass
    if os.path.lexists(so):
        return RED, f"{SO} from an earlier build not removed"
    done = run_heavy([BASH, "-e", "-c", ARM64_BLOCK], log)
    if done.returncode != 0:
        return RED, f"build exit {done.returncode}"
    if not os.path.isfile(so):
        return RED, f"build exit 0 but {SO} not built"
    return GREEN, f"build exit 0, {SO} built"


def expected_cases():
    try:
        with open(f"{TREE}/{EXPECTATIONS}", encoding="utf-8") as f:
            cases = parse_json(f.read()).get("cases")
    except (OSError, AttributeError):
        return None
    return len(cases) if isinstance(cases, list) else None


def native_desktop(log, paths=(), prefix=DESKTOP_PREFIX, harness=DESKTOP_HARNESS):
    if EXPECTATIONS in paths:
        return STOP, f"{EXPECTATIONS} changed in the diff: a re-pin, for the human's verdict"
    vendor = f"{TREE}/NativeBridge~/vendor"
    missing = [name for name, present in VENDOR if not present(f"{vendor}/{name}")]
    if missing:
        return RED, f"NativeBridge~/vendor/ lacks {', '.join(missing)}; provision it per {PROVISIONING}"
    done = run_heavy([BASH, "-c", prefix], log)
    if done.returncode != 0:
        return RED, f"build chain exit {done.returncode}"
    done = run_heavy([BASH, "-c", harness], log)
    report = parse_json(done.stdout)
    if not isinstance(report, dict):
        report = {}
    passed, total = report.get("passed"), report.get("total")
    shown = f"{'-' if passed is None else passed}/{'-' if total is None else total}"
    out(f"transcripts: {shown}")
    if done.returncode == 1:
        return STOP, f"harness exit 1, a transcript mismatch for the human's ruling, never a re-pin of {EXPECTATIONS}"
    if done.returncode != 0:
        return RED, f"harness exit {done.returncode}"
    cases = expected_cases()
    if cases is None:
        return RED, f"{EXPECTATIONS} holds no readable cases list"
    if not (passed == total == cases):
        return RED, f"harness exit 0 but transcripts {shown} against {cases} cases in {EXPECTATIONS}"
    return GREEN, f"harness exit 0, transcripts {shown}"


def recipe_listing():
    try:
        with open(f"{TREE}/{RECIPE}", encoding="utf-8") as f:
            lines = f.read().splitlines()
        start = lines.index(LISTING_HEADING)
        first = lines.index("```xml", start) + 1
        end = lines.index("```", first)
    except (OSError, ValueError):
        return None
    return "\n".join(lines[first:end]) + "\n"


def samples(log, paths=()):
    listing = recipe_listing()
    if listing is None:
        return STOP, f"no ```xml block after {LISTING_HEADING!r} in {RECIPE}"
    os.makedirs(SAMPLES_DIR, exist_ok=True)
    with open(f"{SAMPLES_DIR}/SamplesCompile.csproj", "w", encoding="utf-8", newline="\n") as f:
        f.write(listing)
    done = run_heavy(["dotnet", "build", "SamplesCompile.csproj", "-v", "m", "-nologo"], log, SAMPLES_DIR)
    lines = [line.strip() for line in (done.stdout + done.stderr).splitlines()]
    succeeded = any(line.startswith("Build succeeded") for line in lines)
    if not (done.returncode == 0 and succeeded and "0 Error(s)" in lines):
        return RED, f"dotnet build exit {done.returncode}"
    shown = compiled_samples(log)
    if shown is not None:
        return RED, f"dotnet build: Build succeeded, 0 Error(s), but {shown}"
    return GREEN, f"dotnet build: Build succeeded, 0 Error(s); {len(samples_on_disk())} Samples~ files in the compile set"


def samples_on_disk():
    found = set()
    for folder, _, files in os.walk(f"{TREE}/Samples~"):
        found.update(os.path.normcase(os.path.normpath(os.path.join(folder, name))) for name in files if name.endswith(".cs"))
    return found


def compiled_samples(log):
    # The recipe's cheap check, as a gate: every Samples~ .cs file on disk is in the compile set. None when it is.
    done = run_logged(["dotnet", "msbuild", "SamplesCompile.csproj", "-getItem:Compile", "-nologo"], log, SAMPLES_DIR)
    report = parse_json(done.stdout)
    try:
        items = report["Items"]["Compile"]
    except (TypeError, KeyError):
        return f"dotnet msbuild -getItem:Compile exit {done.returncode}, no item list"
    compiled = {os.path.normcase(os.path.normpath(item.get("FullPath", ""))) for item in items}
    expected = samples_on_disk()
    if not expected:
        return f"no .cs file under {TREE}/Samples~"
    absent = expected - compiled
    if absent:
        return f"the compile set holds {len(expected) - len(absent)}/{len(expected)} Samples~ files"
    return None


GATES = (
    Gate("tests leftovers", always, tests_leftovers),
    Gate("native arm64", touches_native, native_arm64),
    Gate("native desktop", touches_desktop, native_desktop),
    Gate("samples", touches_samples, samples),
)


def exit_code(kinds):
    if STOP in kinds:
        return 3
    if RED in kinds:
        return 1
    return 0


def tail(log):
    try:
        with open(log, encoding="utf-8", errors="replace") as f:
            return f.read().splitlines()[-TAIL_LINES:]
    except OSError:
        return []


def run_gates(chosen, paths=()):
    os.makedirs(LOGS, exist_ok=True)
    kinds = []
    for gate, picked in zip(GATES, chosen):
        if not picked:
            out(f"{gate.name}: skipped (no matching change)")
            continue
        log = f"{LOGS}/{gate.name.replace(' ', '-')}.log"
        open(log, "w").close()
        try:
            kind, detail = gate.run(log, paths)
        except OSError as error:
            kind, detail = RED, f"could not run ({error})"
        except Refused as refusal:
            kind, detail = RED, str(refusal)
        out(f"{gate.name}: {LABELS[kind]} — {detail}")
        if kind != GREEN:
            out(f"{gate.name}: last {TAIL_LINES} lines of {log}")
            for line in tail(log):
                out(line)
        kinds.append(kind)
    return kinds


def run_host():
    process = subprocess.Popen([sys.executable, HOST_RUN, "EditMode", "PlayMode"], cwd=TREE)
    while True:
        try:
            return process.wait()
        except KeyboardInterrupt:
            out("full_check: interrupt; waiting for host_run to restore the host")


def main(argv):
    sys.stdout.reconfigure(encoding="utf-8")
    base, error = parse_args(argv)
    if error is not None:
        return stop(error)
    cwd = os.getcwd().replace("\\", "/")
    if not same_path(TREE, cwd):
        return stop(f"tree {TREE} is not the working directory {cwd}")
    paths, error = changed_paths(base)
    if error is not None:
        return stop(error)
    out(f"changed: {len(paths)} paths in {base}...HEAD")
    try:
        chosen = [gate.trigger(paths) for gate in GATES]
    except (OSError, ElementTree.ParseError) as error:
        return stop(f"{CONFGEN} unreadable ({error})")
    code = run_host()
    if code != 0:
        out(f"host_run: not green — exit {code}")
        out("full check: not green")
        return code
    out("host_run: green — exit 0")
    code = exit_code(run_gates(chosen, paths))
    out(f"full check: {'green' if code == 0 else 'not green'}")
    return code


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
