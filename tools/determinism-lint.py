"""Co-op determinism lint (CLAUDE.md, "Co-op determinism"): code that can make two co-op machines disagree.

Usage: python3 tools/determinism-lint.py               (from the repo root; CI runs it in the build job of check.yml)
       python3 tools/determinism-lint.py --check-self  (runs built-in self-tests)
Exit code 1 when any file has an unmarked finding. A line that never changes the sim passes with an explicit inline
comment "// determinism: <reason>" (with a non-empty reason) on the same line or on the line immediately above it.

Rules for sim code (src/HotCargo/**/*.cs and the content mod/content/**/*.cs (spec 77), except Dev/, Telemetry/, *Autotest.cs and Log.cs, which never change the sim):
- clock: DateTime.Now/UtcNow/Today, Stopwatch, Environment.TickCount, App.Clock (use sim time: sim.Tick, State.GameSeconds).
- random: System.Random, new Random(, Random.Shared, Guid.NewGuid (use sim.Rand or a FastRand seeded from sim data).
- local: LocalPlayerIndex/ID/Money/Ships, IsLocalPlayerShip (each machine has another local player).
- hash: GetHashCode() (string and object hashes differ per process; an ObjectID hash is its id and is safe).
- threads: Parallel, AsParallel, Task.Run, ThreadPool (thread order changes the order of float sums and list adds).
- fs-order: a Directory listing without a sort on the same line (file order differs between Windows and macOS).
Rule for UI files (Ui/, Ux/, a name ending in Ui.cs, or a name with Panel, Window, Overlay, Gui, Hud, Dialog, Screen, Tooltip, Menu):
- ui-mutation: a direct sim change (AddHeat, ForceNextStage, AddMoney, Vaults.Add/Remove, an assignment to State.<field>).
  A UI change goes through an MPInput (NetManager.EnqueueInput).
Not a rule: Dictionary and HashSet iteration. .NET enumerates them in the order of their adds and removes, which the lockstep
keeps equal on every machine; the hash only places entries in buckets.
Limit: grep level. It sees a line, not where the method runs (a UI method in a sim file needs an inline mark).
The co-op state hash (tests/autotest-mp) catches what it misses. Revisit with a Roslyn analyzer if real desyncs get through.
"""
import re
import sys
from pathlib import Path

UI_PATH = re.compile(r"(^|/)(Ui|Ux)/|Ui\.cs$|Panel|Window|Overlay|Gui|Hud|Dialog|Screen|Tooltip|Menu")
EXEMPT = re.compile(r"^src/HotCargo/(Dev|Telemetry)/|Autotest\.cs$|^src/HotCargo/Log\.cs$")
SIM_RULES = {
    "clock": re.compile(r"DateTime\.(Now|UtcNow|Today)|\bStopwatch\b|Environment\.TickCount|\bApp\.Clock\b"),
    "random": re.compile(r"\bSystem\.Random\b|\bnew Random\(|\bRandom\.Shared\b|Guid\.NewGuid"),
    "local": re.compile(r"\bLocalPlayer(Index|ID|Money|Ships)\b|\bIsLocalPlayerShip\b"),
    "hash": re.compile(r"\.GetHashCode\(\)"),
    "threads": re.compile(r"\bParallel\.|\.AsParallel\(|\bTask\.Run\(|\bThreadPool\."),
    "fs-order": re.compile(r"\bDirectory\.(Enumerate|Get)(Files|Directories|FileSystemEntries)\((?!.*\bOrder(By)?\()"),
}
UI_RULES = {
    "ui-mutation": re.compile(r"\.AddHeat\(|\.ForceNextStage\(|\.AddMoney\(|\bVaults\.(Add|Remove)\(|\bState\.\w+(\.\w+)*\s*([+\-*/]?=)(?!=)"),
}
MARK = "// determinism:"
MARK_WITH_REASON = re.compile(r"//\s*determinism:\s*\S")


def scan_lines(rel: str, source_lines: list[str]) -> tuple[list[tuple[int, str, str]], int]:
    """Scan one file's lines. Returns (unmarked findings as (line_no, rule, text), inline_mark_count)."""
    if EXEMPT.search(rel):
        return [], 0
    rules = UI_RULES if UI_PATH.search(rel) else SIM_RULES
    found: list[tuple[int, str, str]] = []
    marked = 0
    prev = ""
    for no, text in enumerate(source_lines, 1):
        has_mark = bool(MARK_WITH_REASON.search(text) or MARK_WITH_REASON.search(prev))
        code = text.split("//")[0]
        matched_rules = [rule for rule, pattern in rules.items() if pattern.search(code)]
        if matched_rules:
            if has_mark:
                marked += len(matched_rules)
            else:
                for rule in matched_rules:
                    found.append((no, rule, text.strip()))
        prev = text
    return found, marked


def findings() -> tuple[dict[str, list[tuple[int, str, str]]], int, int]:
    """Scan the repo. Returns (unmarked findings by file, total marked hits, marked file count)."""
    by_file: dict[str, list[tuple[int, str, str]]] = {}
    marked_hits = 0
    marked_files = 0
    for path in sorted(p for root in ("src/HotCargo", "mod/content") for p in Path(root).rglob("*.cs")):
        rel = path.as_posix()
        found, marked = scan_lines(rel, path.read_text(encoding="utf-8").splitlines())
        if found:
            by_file[rel] = found
        if marked:
            marked_hits += marked
            marked_files += 1
    return by_file, marked_hits, marked_files


def check_self() -> int:
    """Self-test inline mark handling, rule matching, and exemptions."""
    cases = [
        ("src/HotCargo/Foo/Bar.cs", ["var t = DateTime.UtcNow;"], [(1, "clock")]),
        ("src/HotCargo/Foo/Bar.cs", ["var r = new Random(1);"], [(1, "random")]),
        ("src/HotCargo/Foo/Bar.cs", ["int p = game.LocalPlayerIndex;"], [(1, "local")]),
        ("src/HotCargo/Foo/Bar.cs", ["int h = id.GetHashCode();"], [(1, "hash")]),
        ("src/HotCargo/Foo/Bar.cs", ["Task.Run(() => {});"], [(1, "threads")]),
        ("src/HotCargo/Foo/Bar.cs", ["Directory.GetFiles(dir);"], [(1, "fs-order")]),
        ("src/HotCargo/Foo/Bar.cs", ["Directory.GetFiles(dir).OrderBy(x => x);"], []),
        ("src/HotCargo/Foo/Bar.cs", ["var t = DateTime.UtcNow; // determinism: UI rate limit only"], []),
        ("src/HotCargo/Foo/Bar.cs", ["// determinism: UI rate limit only", "var t = DateTime.UtcNow;"], []),
        ("src/HotCargo/Foo/Bar.cs", ["var t = DateTime.UtcNow; // determinism:   "], [(1, "clock")]),
        ("src/HotCargo/Ux/FooPanel.cs", ["run.State.Heat = 1f;"], [(1, "ui-mutation")]),
        ("src/HotCargo/Ux/FooPanel.cs", ["run.State.Heat = 1f; // determinism: autotest helper"], []),
        ("src/HotCargo/Ux/FooPanel.cs", ["var t = DateTime.UtcNow;"], []),
        ("src/HotCargo/Dev/Autotest.cs", ["var t = DateTime.UtcNow;"], []),
        ("src/HotCargo/Log.cs", ["var t = DateTime.UtcNow;"], []),
    ]
    for rel, lines, expected in cases:
        got, _ = scan_lines(rel, lines)
        actual = [(no, rule) for no, rule, _ in got]
        if actual != expected:
            print(f"== determinism lint self-test FAILED for {rel} {lines!r}: expected {expected}, got {actual}")
            return 1
    print(f"== determinism lint self-test: ok ({len(cases)} cases)")
    return 0


def main() -> int:
    if sys.argv[1:] == ["--check-self"]:
        return check_self()
    if sys.argv[1:]:
        print(f"usage: {sys.argv[0]} [--check-self]", file=sys.stderr)
        return 2
    by_file, marked_hits, marked_files = findings()
    if by_file:
        for path, items in sorted(by_file.items()):
            print(f"== {path}: {len(items)} unmarked finding(s):")
            for no, rule, text in items:
                print(f"  {path}:{no}: {rule}: {text}")
        print(f"== determinism lint: lines that can desync co-op. Use sim time, sim.Rand, an MPInput or a sorted order; "
              f"if the line never changes the sim, add '{MARK} <reason>' (tools/determinism-lint.py).")
        return 1
    print(f"== determinism lint: ok ({marked_hits} inline-marked lines across {marked_files} files)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
