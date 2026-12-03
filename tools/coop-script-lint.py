"""Co-op autotest script lint: keeps tests/autotest-mp/*.txt isolated, race-free, and mapped to real areas.

Usage: python3 tools/coop-script-lint.py               (from the repo root; CI runs it in build and check-rules.sh)
       python3 tools/coop-script-lint.py --check-self  (runs built-in self-tests)
Exit code 1 when any session script (tests/autotest-mp/*.txt, except client.txt) breaks a rule:
- structure: requires mphost, mpstart, end, at least one step, and "mp shieldplayers on" or "noshield <reason>"
  before the first step.
- bare-wait: flags bare "wait <n>" (or "on <p> wait <n>") directly after "mp "/"as "/"on "; use mp_sync or waitfor,
  or opt out with "# lint: <reason>" on the line or the line above.
- session-cap: caps sessions at 3 steps and 120 command lines so split sessions cannot regrow into mega-sessions
  (opt out with a top-level "# lint: <reason>" comment before the first step for the multi-step smoke session).
- step-area: every "step <area>.<name>" prefix must match a lowercase area folder under src/HotCargo/ or an alias
  in scripts/autotest-affected.sh (story, scavengers, edit, mechanics).
"""
import re
import sys
from pathlib import Path

MAX_STEPS = 3
MAX_COMMANDS = 120
# Aliases from scripts/autotest-affected.sh where test prefixes differ from src/HotCargo/<Area> folder names.
AREA_ALIASES = {"story", "scavengers", "edit", "mechanics"}
LINT_MARK = re.compile(r"#\s*lint:\s*\S")
PLAYER_PREFIX = re.compile(r"^@\d+p\s+")
MP_SEND = re.compile(r"^(?:mp|as|on)\s+")
BARE_WAIT = re.compile(r"^(?:on\s+\S+\s+)?wait\s+\d+(?:\.\d+)?$")
STEP_NAME = re.compile(r"^([a-z0-9]+)\.([a-z0-9][a-z0-9_-]*)$")


def repo_areas() -> set[str]:
    root = Path("src/HotCargo")
    folders = {p.name.lower() for p in root.iterdir() if p.is_dir() and p.name not in {"bin", "obj"}} if root.is_dir() else set()
    return folders | AREA_ALIASES


def lint_lines(lines: list[str], valid_areas: set[str]) -> list[tuple[int, str, str]]:
    """Lint one co-op session script. Returns findings as (line_no, rule, message)."""
    found: list[tuple[int, str, str]] = []
    has_host = has_start = has_shield = has_end = has_cap_optout = False
    first_step_line: int | None = None
    last_step_line = 0
    end_line = 0
    steps: list[int] = []
    cmd_count = 0
    prev_cmd = ""
    prev_raw = ""

    for no, raw in enumerate(lines, 1):
        code = raw.split("#", 1)[0].strip()
        if not code:
            if first_step_line is None and LINT_MARK.search(raw):
                has_cap_optout = True
            prev_raw = raw
            continue
        if code.startswith("client:"):
            prev_raw = raw
            continue

        cmd = PLAYER_PREFIX.sub("", code)
        cmd_count += 1
        name, _, arg = cmd.partition(" ")
        arg = arg.strip()

        if name == "step":
            if first_step_line is None:
                first_step_line = no
            last_step_line = no
            steps.append(no)
            m = STEP_NAME.match(arg)
            if not m:
                found.append((no, "step-area", f"invalid step name '{arg}' (expected <area>.<name>)"))
            elif m.group(1) not in valid_areas:
                found.append((no, "step-area", f"unknown area '{m.group(1)}' in 'step {arg}'"))
        else:
            if first_step_line is None:
                if name == "mphost" and arg:
                    has_host = True
                elif name == "mpstart":
                    has_start = True
                elif (name == "mp" and arg == "shieldplayers on") or (name == "noshield" and arg):
                    has_shield = True
            if name == "end":
                has_end = True
                end_line = no
            if BARE_WAIT.match(cmd) and MP_SEND.match(prev_cmd):
                if not (LINT_MARK.search(raw) or LINT_MARK.search(prev_raw)):
                    found.append((no, "bare-wait", f"'{cmd}' directly after '{prev_cmd}' — use mp_sync or waitfor, or '# lint: <reason>'"))

        prev_cmd = cmd
        prev_raw = raw

    if not has_host:
        found.append((1, "structure", "missing 'mphost <port>' before first step"))
    if not has_start:
        found.append((1, "structure", "missing 'mpstart' before first step"))
    if first_step_line is None:
        found.append((1, "structure", "missing 'step <area>.<name>'"))
    elif not has_shield:
        found.append((first_step_line, "structure", "missing 'mp shieldplayers on' or 'noshield <reason>' before first step"))
    if not has_end or end_line < last_step_line:
        found.append((len(lines) or 1, "structure", "missing 'end' after steps"))
    if not has_cap_optout:
        if len(steps) > MAX_STEPS:
            found.append((steps[MAX_STEPS], "session-cap", f"{len(steps)} steps (max {MAX_STEPS}); split session or add '# lint: <reason>'"))
        if cmd_count > MAX_COMMANDS:
            found.append((1, "session-cap", f"{cmd_count} command lines (max {MAX_COMMANDS}); split session or add '# lint: <reason>'"))
    return found


def check_self() -> int:
    """Self-test structure, bare-wait, session-cap, and step-area rules."""
    areas = {"core", "events", "mechanics"}
    good = ["mphost {PORT}", "mpstart {PLAYERS}", "mp shieldplayers on", "step core.ok", "mp heat 10", "mp_sync", "end"]
    cases = [
        (good, []),
        (["mphost {PORT}", "mpstart 2", "noshield needs damage", "step core.ok", "end"], []),
        (["mphost {PORT}", "mpstart 2", "noshield", "step core.ok", "end"], ["structure"]),
        (["mpstart 2", "mp shieldplayers on", "step core.ok"], ["structure", "structure"]),
        (good[:-2] + ["wait 2", "end"], ["bare-wait"]),
        (good[:-2] + ["on 1 wait 3", "end"], ["bare-wait"]),
        (good[:-2] + ["wait 2  # lint: let sim tick", "end"], []),
        (good[:-2] + ["# lint: let sim tick", "wait 2", "end"], []),
        (good[:-2] + ["wait 2  # lint:   ", "end"], ["bare-wait"]),
        (["mphost {PORT}", "mpstart 2", "mp shieldplayers on", "step bogus.x", "end"], ["step-area"]),
        (["mphost {PORT}", "mpstart 2", "mp shieldplayers on", "step core.a", "step core.b", "step core.c", "step core.d", "end"], ["session-cap"]),
        (["# lint: smoke session", "mphost {PORT}", "mpstart 2", "mp shieldplayers on", "step core.a", "step core.b", "step core.c", "step core.d", "end"], []),
    ]
    for lines, want_rules in cases:
        got = [rule for _, rule, _ in lint_lines(lines, areas)]
        if got != want_rules:
            print(f"== coop script lint self-test FAILED for {lines!r}: expected {want_rules}, got {got}")
            return 1
    print(f"== coop script lint self-test: ok ({len(cases)} cases)")
    return 0


def main() -> int:
    if sys.argv[1:] == ["--check-self"]:
        return check_self()
    if sys.argv[1:]:
        print(f"usage: {sys.argv[0]} [--check-self]", file=sys.stderr)
        return 2
    areas = repo_areas()
    files = [p for p in sorted(Path("tests/autotest-mp").glob("*.txt")) if p.name != "client.txt"]
    total = 0
    for path in files:
        rel = path.as_posix()
        items = lint_lines(path.read_text(encoding="utf-8").splitlines(), areas)
        if items:
            total += len(items)
            print(f"== {rel}: {len(items)} issue(s):")
            for no, rule, msg in items:
                print(f"  {rel}:{no}: {rule}: {msg}")
    if total:
        print(f"== coop script lint: {total} issue(s) found (tools/coop-script-lint.py).")
        return 1
    print(f"== coop script lint: ok ({len(files)} sessions)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
