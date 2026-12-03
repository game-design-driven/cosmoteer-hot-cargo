"""Spec requirement IDs: per-file prefixed IDs, frozen legacy numbers, references, and renumbering.

  python3 tools/spec_refs.py check            the rules below; exit code 1 with one line per problem and its fix
  python3 tools/spec_refs.py renumber <map>   applies "<old> <new>" lines to definitions and references in every tracked file;
                                              add the lines to spec/renumbered.txt, so the check names the new ID

Rules (check):
- Section numbers (the "42-" prefix of a spec file) are unique across spec/*.md.
- Requirement IDs are unique across spec/*.md:
  - New requirements use the file's section prefix: "S<section>-<n>. " or "- S<section>-<n>. " at a line start
    in spec/<section>-*.md (no leading zeros, n >= 1, for example S77-1 in 77-mission-content.md).
  - Existing plain numeric requirements ("1004. " at a line start) stay valid as frozen legacy IDs.
    New plain numbers are rejected so parallel branches never collide on global numbers.
- References: an ID after "spec", "requirement(s)" or "req." (with lists: "1592, 1593", "1984 to 1986", "S77-1, S77-2")
  in a tracked text file. A listed ID must exist as a requirement or (for plain numbers) a section.
  A prefixed range "SA-x to SA-y" needs the same section, x < y, and both ends to exist.
  A legacy range "A to B" needs both ends to be requirements (A < B), or A to exist with every defined requirement in
  [A, B] belonging to the same spec file and B within 30 of the highest defined requirement in [A, B].
  The requirements column of spec/16-default-tunables.md counts as references too when present.
Limit: a reference without one of those words (a bare "(1880)") is not seen. Revisit if such references appear.
Called by: scripts/check-spec-numbers.sh (CI spec-numbers and pr-text).
"""
from __future__ import annotations

import re
import subprocess
import sys
from collections import defaultdict
from pathlib import Path

SPEC_DIR = Path("spec")
RENUMBERED_REL = Path("spec/renumbered.txt")
TABLE_REL = Path("spec/16-default-tunables.md")
SELF_TEST_REL = Path("tools/test_spec_refs.py")

NUM = r"\d+(?![\d.,]\d)"
PREF = r"[Ss]\d+-\d+"
ID = rf"(?:{PREF}|{NUM})"
PHRASE = re.compile(rf"(?i)\b(?:specs?|requirements?|req\.)\s+({ID}(?:\s*(?:,|and|or|to|–)\s*{ID})*)")
ITEM = re.compile(rf"({ID})(?:\s*(?:to|–)\s*({ID}))?")
LEGACY_DEF = re.compile(r"^(\d+)\. ")
PREFIXED_DEF = re.compile(r"^(?:-\s+)?([Ss](\d+)-(\d+))\. ")
PREFIXED_TOKEN = re.compile(r"^([Ss])(\d+)-(\d+)$")
TEXT_SUFFIXES = (".md", ".cs", ".txt", ".rules", ".sh", ".py", ".yml", ".ps1", ".json", ".bat")

# Legacy range tail tolerance for historical block citations (e.g. "spec 1360 to 1399" where max defined is 1371).
LEGACY_RANGE_MAX_TAIL = 30

# Frozen plain numeric requirement IDs present when spec/blocks.txt was retired (1,161 IDs).
# Never add new plain numbers here: new requirements use S<section>-<n>.
LEGACY_RANGES: tuple[tuple[int, int], ...] = (
    (1, 98), (100, 108), (130, 141), (160, 175), (190, 202), (220, 229), (300, 306), (330, 336),
    (360, 369), (400, 427), (440, 449), (470, 477), (480, 507), (530, 545), (560, 598), (600, 608),
    (640, 645), (650, 653), (655, 665), (680, 689), (720, 726), (730, 734), (760, 771), (800, 816),
    (850, 854), (870, 875), (900, 907), (910, 925), (930, 935), (940, 944), (950, 961), (970, 977),
    (990, 1018), (1030, 1034), (1050, 1090), (1100, 1109), (1111, 1127), (1131, 1139), (1141, 1144), (1150, 1151),
    (1220, 1233), (1240, 1249), (1300, 1303), (1305, 1322), (1330, 1346), (1350, 1352), (1360, 1371), (1400, 1426),
    (1430, 1439), (1470, 1476), (1480, 1482), (1500, 1506), (1510, 1510), (1512, 1513), (1520, 1529), (1531, 1535),
    (1540, 1554), (1560, 1569), (1580, 1593), (1597, 1597), (1601, 1602), (1610, 1617), (1700, 1702), (1720, 1734),
    (1760, 1763), (1770, 1773), (1775, 1786), (1801, 1809), (1813, 1813), (1815, 1815), (1832, 1835), (1850, 1855),
    (1860, 1870), (1877, 1877), (1881, 1897), (1900, 1907), (1920, 1927), (1970, 1973), (1984, 1988), (1990, 1998),
    (2000, 2005), (2010, 2016), (2120, 2129), (2200, 2213), (2220, 2226), (2230, 2230), (2240, 2243), (2250, 2252),
    (2260, 2261), (2270, 2270), (2280, 2280), (2290, 2293), (2300, 2300), (2310, 2310), (2320, 2326), (2330, 2330),
    (2340, 2341), (2350, 2355), (2360, 2360), (2370, 2370), (2380, 2385), (2390, 2390), (2400, 2400), (2410, 2414),
    (2420, 2420), (2430, 2434), (2440, 2446), (2460, 2477), (2480, 2494), (2500, 2510), (2520, 2527), (2550, 2567),
    (2580, 2586), (2590, 2591), (2600, 2606), (2610, 2639), (2650, 2678), (2697, 2709),
)
LEGACY_IDS: frozenset[int] = frozenset(n for lo, hi in LEGACY_RANGES for n in range(lo, hi + 1))


def file_section(name: str) -> int | None:
    """Numeric section prefix of a spec filename (e.g. '05-run.md' -> 5), or None."""
    head = name.split("-", 1)[0]
    return int(head) if head.isdigit() else None


def parse_prefixed(token: str) -> tuple[str, int, int, str] | None:
    """If token looks like S<sec>-<num> (any case), returns (letter, sec, num, canonical)."""
    m = PREFIXED_TOKEN.match(token)
    if not m:
        return None
    sec, num = int(m.group(2)), int(m.group(3))
    return m.group(1), sec, num, f"S{sec}-{num}"


def tracked(root: Path = Path(".")) -> list[Path]:
    files = subprocess.run(["git", "ls-files"], cwd=root, capture_output=True, text=True, check=True).stdout.split()
    out = []
    for f in files:
        p = Path(f)
        if f.endswith(TEXT_SUFFIXES) and not f.startswith(".game") and p != SELF_TEST_REL:
            out.append(p)
    return out


def table_cells(line: str) -> tuple[int, int] | None:
    """The span of the requirements column (the last cell) of a table row in spec/16-default-tunables.md."""
    if not line.startswith("|") or line.startswith("|--") or line.count("|") < 3:
        return None
    end = line.rstrip().rfind("|")
    start = line.rfind("|", 0, end)
    return start + 1, end


def references(rel_path: Path, text: str):
    """(line number, start, end, first_token, last_token) of each referenced ID or range; last_token is None for a single ID."""
    for no, line in enumerate(text.splitlines(), 1):
        spans = [(m.start(1), m.group(1)) for m in PHRASE.finditer(line)]
        if rel_path == TABLE_REL and (cell := table_cells(line)):
            spans.append((cell[0], line[cell[0]:cell[1]]))
        for base, chunk in spans:
            for m in ITEM.finditer(chunk):
                yield no, base + m.start(), base + m.end(), m.group(1), m.group(2)


def read_map(path: Path) -> dict[str, str]:
    """"<old> <new>" lines; "#" starts a comment. spec/renumbered.txt keeps moves for branches that cite an old number."""
    if not path.exists():
        return {}
    pairs = (line.split("#")[0].split() for line in path.read_text(encoding="utf-8").splitlines())
    return {p[0]: p[1] for p in pairs if p}


def valid_legacy_range(first: int, last: int, legacy_reqs: dict[int, str]) -> bool:
    if first >= last:
        return False
    if first in legacy_reqs and last in legacy_reqs:
        return True
    if first not in legacy_reqs:
        return False
    owner = legacy_reqs[first]
    max_defined = first
    for k in range(first, last + 1):
        if k in legacy_reqs:
            if legacy_reqs[k] != owner:
                return False
            max_defined = k
    return (last - max_defined) < LEGACY_RANGE_MAX_TAIL


def collect_problems(
    root: Path = Path("."),
    files: list[Path] | None = None,
    legacy_ids: frozenset[int] = LEGACY_IDS,
) -> tuple[list[str], int, int]:
    """Check spec files and references under root. Returns (problems, legacy_count, prefixed_count)."""
    problems: list[str] = []
    spec_dir = root / SPEC_DIR
    renumbered = read_map(root / RENUMBERED_REL)

    spec_files = sorted(spec_dir.glob("*.md"))
    sec_files: dict[int, list[str]] = defaultdict(list)
    for f in spec_files:
        sec = file_section(f.name)
        if sec is not None:
            sec_files[sec].append(f.name)
    for sec, names in sorted(sec_files.items()):
        if len(names) > 1:
            problems.append(
                f"spec files {', '.join(names)} share section number {sec}. "
                f"Fix: give the newer file the next free section number."
            )

    legacy_reqs: dict[int, str] = {}
    prefixed_reqs: dict[str, str] = {}
    max_prefixed_by_sec: dict[int, int] = defaultdict(int)

    # First pass: track highest existing prefixed number per section for helpful Fix hints.
    for f in spec_files:
        sec = file_section(f.name)
        for line in f.read_text(encoding="utf-8").splitlines():
            if m := PREFIXED_DEF.match(line):
                psec, pnum = int(m.group(2)), int(m.group(3))
                if sec is not None and psec == sec and pnum > max_prefixed_by_sec[sec]:
                    max_prefixed_by_sec[sec] = pnum

    # Second pass: validate definitions.
    for f in spec_files:
        sec = file_section(f.name)
        for line in f.read_text(encoding="utf-8").splitlines():
            if m := LEGACY_DEF.match(line):
                raw = m.group(1)
                n = int(raw)
                if raw != str(n):
                    problems.append(f"requirement {raw} in {f.name} has leading zeros. Fix: use the file's prefix S{sec}-.")
                    continue
                if n in legacy_reqs:
                    problems.append(
                        f"requirement {n} is defined twice ({legacy_reqs[n]} and {f.name}). "
                        f"Fix: keep the existing one and give the new requirement a prefixed ID (S{sec}-{max_prefixed_by_sec[sec] + 1 if sec is not None else 1})."
                    )
                else:
                    legacy_reqs[n] = f.name
                    if n not in legacy_ids:
                        if sec is not None:
                            nxt = max_prefixed_by_sec[sec] + 1
                            problems.append(
                                f"requirement {n} in {f.name} uses a new plain number; plain numbers are frozen for legacy requirements. "
                                f"Fix: use the file's prefix S{sec}- (for example S{sec}-{nxt})."
                            )
                        else:
                            problems.append(
                                f"requirement {n} in {f.name} uses a new plain number; plain numbers are frozen for legacy requirements. "
                                f"Fix: put it in a numbered spec/<section>-<name>.md file with prefix S<section>-."
                            )
            elif m := PREFIXED_DEF.match(line):
                raw, sec_s, num_s = m.group(1), m.group(2), m.group(3)
                psec, pnum = int(sec_s), int(num_s)
                canon = f"S{psec}-{pnum}"
                if pnum < 1:
                    problems.append(
                        f"requirement {raw} in {f.name} must start at 1. "
                        f"Fix: use S{sec if sec is not None else psec}-{max_prefixed_by_sec[sec] + 1 if sec is not None else 1}."
                    )
                    continue
                if raw != canon:
                    problems.append(f"requirement {raw} in {f.name} is not canonical. Fix: write {canon}.")
                    continue
                if sec is None:
                    problems.append(
                        f"requirement {canon} is in {f.name}, which has no section number. "
                        f"Fix: put it in a numbered spec/<section>-<name>.md file."
                    )
                    continue
                if psec != sec:
                    nxt = max_prefixed_by_sec[sec] + 1
                    problems.append(
                        f"requirement {canon} is in {f.name} (section {sec}). "
                        f"Fix: use the file's prefix S{sec}- (for example S{sec}-{nxt})."
                    )
                    continue
                if canon in prefixed_reqs:
                    problems.append(
                        f"requirement {canon} is defined twice ({prefixed_reqs[canon]} and {f.name}). "
                        f"Fix: use the next free number S{sec}-{max_prefixed_by_sec[sec] + 1}."
                    )
                else:
                    prefixed_reqs[canon] = f.name

    secs = set(sec_files.keys())
    scan_files = tracked(root) if files is None else files

    for rel in scan_files:
        full = root / rel
        if not full.exists():
            continue
        text = full.read_text(encoding="utf-8", errors="replace")
        for no, _, _, first, last in references(rel, text):
            p1 = parse_prefixed(first)
            if last is None:
                if p1 is not None:
                    _, _, _, canon = p1
                    if first != canon:
                        problems.append(f"{rel}:{no}: non-canonical requirement ID {first}. Fix: write {canon}.")
                    elif canon not in prefixed_reqs:
                        if canon in renumbered:
                            problems.append(
                                f"{rel}:{no}: requirement {canon} was renumbered to {renumbered[canon]}. "
                                f"Fix: python3 tools/spec_refs.py renumber spec/renumbered.txt, or write {renumbered[canon]}."
                            )
                        else:
                            problems.append(
                                f"{rel}:{no}: references requirement {canon}, which does not exist. "
                                f"Fix: point it at the right requirement, or drop it."
                            )
                else:
                    n = int(first)
                    if n not in legacy_reqs and n not in secs:
                        if first in renumbered:
                            problems.append(
                                f"{rel}:{no}: requirement {first} was renumbered to {renumbered[first]}. "
                                f"Fix: python3 tools/spec_refs.py renumber spec/renumbered.txt (it rewrites every old number), or write {renumbered[first]}."
                            )
                        else:
                            problems.append(
                                f"{rel}:{no}: references requirement {first}, which does not exist. "
                                f"Fix: point it at the right requirement, or drop it."
                            )
            else:
                p2 = parse_prefixed(last)
                if (p1 is None) != (p2 is None):
                    problems.append(
                        f"{rel}:{no}: range {first} to {last} mixes plain and prefixed IDs. "
                        f"Fix: list them separately or use matching IDs."
                    )
                elif p1 is not None and p2 is not None:
                    _, s1, k1, c1 = p1
                    _, s2, k2, c2 = p2
                    if first != c1 or last != c2:
                        problems.append(f"{rel}:{no}: non-canonical range {first} to {last}. Fix: write {c1} to {c2}.")
                    elif s1 != s2 or k1 >= k2 or c1 not in prefixed_reqs or c2 not in prefixed_reqs:
                        problems.append(
                            f"{rel}:{no}: range {c1} to {c2} is invalid (both ends must exist in the same section with first < last). "
                            f"Fix: use existing requirements of the same section."
                        )
                else:
                    a, b = int(first), int(last)
                    if not valid_legacy_range(a, b, legacy_reqs):
                        problems.append(
                            f"{rel}:{no}: range {first} to {last} is invalid (both ends must exist, or it must be a single-file legacy range). "
                            f"Fix: use the first and last requirement it means."
                        )

    return problems, len(legacy_reqs), len(prefixed_reqs)


def check(root: Path = Path(".")) -> int:
    problems, n_legacy, n_prefixed = collect_problems(root)
    for p in problems:
        print(f"check-spec-numbers: {p}")
    if not problems:
        total = n_legacy + n_prefixed
        print(f"check-spec-numbers: OK ({total} requirements: {n_legacy} legacy, {n_prefixed} prefixed)")
    return 1 if problems else 0


def renumber(map_file: str, root: Path = Path("."), files: list[Path] | None = None) -> int:
    mapping = read_map(Path(map_file))
    flagged: list[str] = []
    scan_files = tracked(root) if files is None else files
    for rel in scan_files:
        full = root / rel
        if not full.exists():
            continue
        text = full.read_text(encoding="utf-8", errors="replace")
        lines = text.splitlines(keepends=True)
        edits: dict[int, list[tuple[int, int, str]]] = defaultdict(list)
        for no, start, end, first, last in references(rel, text):
            if last is None:
                if first in mapping:
                    edits[no].append((start, end, mapping[first]))
            elif first in mapping or last in mapping:
                a, b = mapping.get(first, first), mapping.get(last, last)
                if first in mapping and last in mapping and _same_span(first, last, a, b):
                    span_text = lines[no - 1][start:end]
                    replaced = span_text.replace(first, a, 1)
                    head, tail = replaced[: len(a)], replaced[len(a) :]
                    edits[no].append((start, end, head + tail.replace(last, b, 1)))
                else:
                    flagged.append(f"{rel}:{no}: the range {first} to {last} breaks apart; fix it by hand")
        if rel.parent == SPEC_DIR and rel.suffix == ".md":
            for i, line in enumerate(lines):
                if (m := LEGACY_DEF.match(line)) and m.group(1) in mapping:
                    if not any(s == 0 for s, _, _ in edits[i + 1]):
                        edits[i + 1].append((0, len(m.group(1)), mapping[m.group(1)]))
                elif (m := PREFIXED_DEF.match(line)) and m.group(1) in mapping:
                    s, e = m.start(1), m.end(1)
                    if not any(es == s for es, _, _ in edits[i + 1]):
                        edits[i + 1].append((s, e, mapping[m.group(1)]))
        if not edits:
            continue
        for no, items in edits.items():
            line = lines[no - 1]
            for start, end, new in sorted(set(items), reverse=True):
                print(f"{rel}:{no}: {line[start:end]} -> {new}")
                line = line[:start] + new + line[end:]
            lines[no - 1] = line
        full.write_text("".join(lines), encoding="utf-8")
    for f in flagged:
        print(f)
    return 1 if flagged else 0


def _same_span(first: str, last: str, a: str, b: str) -> bool:
    p1, p2 = parse_prefixed(first), parse_prefixed(last)
    q1, q2 = parse_prefixed(a), parse_prefixed(b)
    if p1 is None and p2 is None and q1 is None and q2 is None:
        return int(b) - int(a) == int(last) - int(first)
    if p1 is not None and p2 is not None and q1 is not None and q2 is not None:
        return p1[1] == p2[1] and q1[1] == q2[1] and (q2[2] - q1[2]) == (p2[2] - p1[2])
    if p1 is None and p2 is None and q1 is not None and q2 is not None:
        return q1[1] == q2[1] and (q2[2] - q1[2]) == (int(last) - int(first))
    return False


if __name__ == "__main__":
    cmd = sys.argv[1] if len(sys.argv) > 1 else "check"
    if cmd == "check":
        sys.exit(check())
    if cmd == "renumber":
        sys.exit(renumber(sys.argv[2]))
    raise SystemExit(__doc__)
