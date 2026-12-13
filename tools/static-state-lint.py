"""Static mutable state lint: catches process-lifetime static state that can leak across runs, loads, or co-op games.

Usage: python3 tools/static-state-lint.py               (from the repo root; CI runs it in check.yml and check-rules.sh)
       python3 tools/static-state-lint.py --check-self  (runs built-in self-tests)
Exit code 1 when any checked file has an unmarked finding. Legitimate process-lifetime caches, registries, and
run-reset statics pass with an explicit inline comment "// static-state: <reason>" (with a non-empty reason)
on the same line or on the line immediately above the declaration.

Scope: src/HotCargo/**/*.cs and mod/content/**/*.cs, excluding Dev/, Telemetry/, *Autotest.cs, Log.cs,
StartupHook.cs and Core/TunablesFile.cs. UI files check collections only. Widget handlers can retain whole games.

Rules:
- mutable-static: non-readonly static field or static property with a setter (excludes const, event, delegates,
  ConditionalWeakTable<,>, read-only properties, and methods).
- static-collection: static readonly mutable collection (List, Dictionary, HashSet, Queue, Stack, Concurrent*, etc.)
  that is mutated in the file (Add/Remove/Clear/Insert/Push/Pop/Enqueue/Dequeue/etc. or indexer assignment).

Limit: line/regex level. It does not parse full C# syntax or track cross-file mutations of internal collections.
Revisit with a Roslyn analyzer if leaks slip through.
"""
import re
import sys
from pathlib import Path

UI_PATH = re.compile(r"(^|/)(Ui|Ux)/|Ui\.cs$|Panel|Window|Overlay|Gui|Hud|Dialog|Screen|Tooltip|Menu")
EXEMPT = re.compile(
    r"^src/HotCargo/(Dev|Telemetry)/|Autotest\.cs$|^src/HotCargo/(Log|StartupHook|Core/TunablesFile)\.cs$"
)

COLLECTION_TYPES = (
    "List", "Dictionary", "HashSet", "Queue", "Stack", "SortedSet", "SortedDictionary",
    "SortedList", "LinkedList", "ConcurrentDictionary", "ConcurrentBag", "ConcurrentQueue",
    "ConcurrentStack", "ObservableCollection", "Collection", "StringBuilder",
)
COLLECTION_DECL = re.compile(
    r"\bstatic\s+readonly\s+(?:[\w.]+\.)?(?:" + "|".join(COLLECTION_TYPES) + r")\b"
)
MUTATION_OPS = (
    r"\.\s*(?:Add|AddRange|TryAdd|Remove|RemoveAll|RemoveAt|Clear|Insert|InsertRange|Push|Pop|"
    r"Enqueue|Dequeue|TryDequeue|TryPop|TryRemove|GetOrAdd|AddOrUpdate|Set|Append|AppendLine|"
    r"Sort|Reverse|UnionWith|IntersectWith|ExceptWith|SymmetricExceptWith|AddFirst|AddLast|"
    r"RemoveFirst|RemoveLast)\s*\(|\[[^\]]+\]\s*(?:[+\-*/&|^]?=)(?!=)"
)
TYPE_DECL = re.compile(
    r"^(?:(?:public|internal|private|protected|file|new|unsafe|partial|sealed|abstract|static|ref|readonly)\s+)+"
    r"(?:class|struct|interface|record|enum|delegate)\b"
)
DELEGATE_TYPE = re.compile(r"^(?:System\.)?(?:Action|Func|Predicate|Comparison|EventHandler)\b")
STATIC_CTOR = re.compile(r"^(?:(?:public|internal|private|protected|unsafe)\s+)*static\s+\w+\s*\(\s*\)")
STATIC_MODIFIERS = re.compile(
    r"^(?:(?:public|internal|private|protected|file|new|unsafe|volatile|extern|ref)\s+)*"
    r"static\s+(?:(?:public|internal|private|protected|file|new|unsafe|volatile|extern|ref|async|partial)\s+)*(.+)$"
)
MARK = "// static-state:"
MARK_WITH_REASON = re.compile(r"//\s*static-state:\s*\S")


def strip_comment(line: str) -> str:
    """Strip a // line comment while ignoring // inside double-quoted string literals."""
    in_str = False
    esc = False
    for i, ch in enumerate(line):
        if esc:
            esc = False
            continue
        if in_str:
            if ch == "\\":
                esc = True
            elif ch == '"':
                in_str = False
            continue
        if ch == '"':
            in_str = True
        elif ch == "/" and i + 1 < len(line) and line[i + 1] == "/":
            return line[:i]
    return line


def classify_non_readonly_static(rest: str, block_lines: list[str]) -> str | None:
    """Classify a non-readonly static member after its modifiers. Returns 'mutable-static' or None."""
    if DELEGATE_TYPE.match(rest):
        return None
    # Walk top-level tokens (outside <>, (), []) to locate the first '=', '=>', '{', ';', or method parameter '('.
    depth_a = depth_p = depth_b = 0
    sep = None
    n = len(rest)
    i = 0
    while i < n:
        ch = rest[i]
        if depth_a == 0 and depth_p == 0 and depth_b == 0:
            if ch == "=" and i + 1 < n and rest[i + 1] == ">":
                sep = "=>"
                break
            if ch in ("=", "{", ";"):
                sep = ch
                break
        if ch == "<":
            depth_a += 1
        elif ch == ">" and depth_a > 0:
            depth_a -= 1
        elif ch == "(":
            if depth_a == 0 and depth_p == 0 and depth_b == 0:
                head_so_far = rest[:i].strip()
                # If head_so_far already has `<type> <name>`, then '(' begins a method parameter list.
                # A tuple field type starts at index 0 with '(' so head_so_far is empty.
                if head_so_far and re.search(r"[\s>\]?)]\w+(?:<[^<>]*>)?$", head_so_far):
                    return None
            depth_p += 1
        elif ch == ")" and depth_p > 0:
            depth_p -= 1
        elif ch == "[":
            depth_b += 1
        elif ch == "]" and depth_b > 0:
            depth_b -= 1
        i += 1

    if sep == "=>":
        return None  # expression-bodied read-only property or method
    if sep == "{":
        # Property block: only mutable when it has a real setter (not init-only, not get-only).
        # Stop scanning once the property's braces close so we don't bleed into the next member.
        buf = []
        braces = 0
        opened = False
        for line in block_lines:
            buf.append(line)
            for ch in line:
                if ch == "{":
                    braces += 1
                    opened = True
                elif ch == "}":
                    braces -= 1
            if opened and braces <= 0:
                break
        block = "\n".join(buf)
        if re.search(r"\bset\s*(?:;|=>|\{)", block):
            return "mutable-static"
        return None
    if sep in ("=", ";"):
        return "mutable-static"
    return None


def extract_field_names(decl_code: str) -> list[str]:
    """Extract declared field name(s) from a static readonly collection declaration."""
    # Find top-level '=' or ';' after the type
    depth_a = depth_p = depth_b = 0
    end = len(decl_code)
    for i, ch in enumerate(decl_code):
        if ch == "<":
            depth_a += 1
        elif ch == ">" and depth_a > 0:
            depth_a -= 1
        elif ch == "(":
            depth_p += 1
        elif ch == ")" and depth_p > 0:
            depth_p -= 1
        elif ch == "[":
            depth_b += 1
        elif ch == "]" and depth_b > 0:
            depth_b -= 1
        elif depth_a == 0 and depth_p == 0 and depth_b == 0 and ch in ("=", ";"):
            end = i
            break
    head = decl_code[:end].strip()
    m = re.search(r"(\w+)\s*$", head)
    return [m.group(1)] if m else []


def scan_lines(rel: str, source_lines: list[str]) -> tuple[list[tuple[int, str, str]], int]:
    """Scan one file's lines. Returns (unmarked findings as (line_no, rule, text), inline_mark_count)."""
    if EXEMPT.search(rel):
        return [], 0
    code_lines = [strip_comment(l) for l in source_lines]
    full_code = "\n".join(code_lines)
    found: list[tuple[int, str, str]] = []
    marked = 0
    prev = ""
    for no, (raw, code) in enumerate(zip(source_lines, code_lines), 1):
        s = code.strip()
        rule: str | None = None
        if s and "static " in s:
            s_noattr = re.sub(r"^(?:\[[^\]]*\]\s*)+", "", s)
            if (
                not TYPE_DECL.match(s_noattr)
                and not s_noattr.startswith("using static ")
                and " extern " not in f" {s_noattr} "
                and " const " not in f" {s_noattr} "
                and " event " not in f" {s_noattr} "
                and "ConditionalWeakTable" not in s_noattr
                and not STATIC_CTOR.match(s_noattr)
                # Static lambda inside an expression, e.g. `static (w, x) =>` or `static async () =>`
                and not re.search(r"\bstatic\s+(?:async\s+)?\([^)]*\)\s*=>", s_noattr)
            ):
                if " readonly " in f" {s_noattr} ":
                    if COLLECTION_DECL.search(s_noattr):
                        for name in extract_field_names(s_noattr):
                            if re.search(rf"\b{re.escape(name)}\s*(?:{MUTATION_OPS})", full_code):
                                rule = "static-collection"
                                break
                elif not UI_PATH.search(rel):
                    m = STATIC_MODIFIERS.match(s_noattr)
                    if m:
                        rule = classify_non_readonly_static(
                            m.group(1), code_lines[no - 1 : min(len(code_lines), no + 20)]
                        )
        if rule is not None:
            has_mark = bool(MARK_WITH_REASON.search(raw) or MARK_WITH_REASON.search(prev))
            if has_mark:
                marked += 1
            else:
                found.append((no, rule, raw.strip()))
        prev = raw
    return found, marked


def findings() -> tuple[dict[str, list[tuple[int, str, str]]], int, int]:
    """Scan the repo. Returns (unmarked findings by file, marked hit count, marked file count)."""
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
    """Self-test detection, exemptions, and inline opt-outs."""
    cases = [
        ("src/HotCargo/Foo/Bar.cs", ["static int _count;"], [(1, "mutable-static")]),
        ("src/HotCargo/Foo/Bar.cs", ["internal static (Run R, string S)? _pair;"], [(1, "mutable-static")]),
        ("src/HotCargo/Foo/Bar.cs", ["public static int Count { get; private set; }"], [(1, "mutable-static")]),
        ("src/HotCargo/Foo/Bar.cs", ["public static int Count { get; } = 1;"], []),
        ("src/HotCargo/Foo/Bar.cs", ["public static int Count => 1;"], []),
        ("src/HotCargo/Foo/Bar.cs", ["const int Max = 5;"], []),
        ("src/HotCargo/Foo/Bar.cs", ["public static event Action? Fired;"], []),
        ("src/HotCargo/Foo/Bar.cs", ["public static Func<int, int> Fn = x => x;"], []),
        ("src/HotCargo/Foo/Bar.cs", ["static readonly ConditionalWeakTable<object, object> Map = new();"], []),
        ("src/HotCargo/Foo/Bar.cs", ["static int Add(int a, int b = 1) => a + b;"], []),
        ("src/HotCargo/Foo/Bar.cs", ["Tele.Emit(x, static (w, y) => {});"], []),
        ("src/HotCargo/Foo/Bar.cs", ["static readonly List<int> Items = [];", "void F() => Items.Add(1);"], [(1, "static-collection")]),
        ("src/HotCargo/Foo/Bar.cs", ["static readonly Dictionary<int, int> Map = [];", "void F() { Map[1] = 2; }"], [(1, "static-collection")]),
        ("src/HotCargo/Foo/Bar.cs", ["static readonly List<int> Fixed = [1, 2];", "int F() => Fixed.Count;"], []),
        ("src/HotCargo/Foo/Bar.cs", ["static int _count; // static-state: process-lifetime cache"], []),
        ("src/HotCargo/Foo/Bar.cs", ["// static-state: process-lifetime cache", "static int _count;"], []),
        ("src/HotCargo/Foo/Bar.cs", ["static int _count; // static-state:   "], [(1, "mutable-static")]),
        ("src/HotCargo/Ui/Foo.cs", ["static int _count;"], []),
        ("src/HotCargo/Ui/Hud.cs", ["static readonly HashSet<Widget> Ours = [];", "void F(Widget w) => Ours.Add(w);"], [(1, "static-collection")]),
        ("src/HotCargo/Ux/Foo.cs", ["static int _count;"], []),
        ("src/HotCargo/Events/EventDialog.cs", ["static int _count;"], []),
        ("src/HotCargo/Dev/Autotest.cs", ["static int _count;"], []),
        ("src/HotCargo/Foo/FooAutotest.cs", ["static int _count;"], []),
        ("src/HotCargo/Telemetry/Session.cs", ["static int _count;"], []),
        ("src/HotCargo/Log.cs", ["static int _count;"], []),
        ("src/HotCargo/StartupHook.cs", ["static int _count;"], []),
        ("src/HotCargo/Core/TunablesFile.cs", ["static int _count;"], []),
    ]
    for rel, lines, expected in cases:
        got, _ = scan_lines(rel, lines)
        actual = [(no, rule) for no, rule, _ in got]
        if actual != expected:
            print(f"== static-state lint self-test FAILED for {rel} {lines!r}: expected {expected}, got {actual}")
            return 1
    print(f"== static-state lint self-test: ok ({len(cases)} cases)")
    return 0


def main() -> int:
    if sys.argv[1:] == ["--check-self"]:
        return check_self()
    if sys.argv[1:]:
        print(f"usage: {sys.argv[0]} [--check-self]", file=sys.stderr)
        return 2
    by_file, marked_hits, marked_files = findings()
    if by_file:
        total = sum(len(v) for v in by_file.values())
        for path, items in sorted(by_file.items()):
            print(f"== {path}: {len(items)} unmarked finding(s):")
            for no, rule, text in items:
                print(f"  {path}:{no}: {rule}: {text}")
        print(
            f"== static-state lint: {total} unmarked mutable static(s) across {len(by_file)} file(s). "
            f"Move run-scoped state onto Run, RunState, Run.Test, or ConditionalWeakTable<Run, ...>, "
            f"or reset on Run.Hooks.GameStarted and add '{MARK} <reason>' (tools/static-state-lint.py)."
        )
        return 1
    print(f"== static-state lint: ok ({marked_hits} inline-marked lines across {marked_files} files)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
