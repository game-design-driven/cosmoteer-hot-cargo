"""Generate catalog sections in root docs from typed C# definitions and rules.

  python3 tools/gen-catalog-docs.py          update generated blocks in TUNABLES.md, TELEMETRY.md, MISSIONS.md,
                                             WORLDS.md, CHAINS.md, and EVENTS.md
  python3 tools/gen-catalog-docs.py --check  exit 1 if any generated block is out of date or missing markers

Sources of truth:
- src/HotCargo/**/*Hub.cs, Core/Tunables.cs, *Tunables.cs, TunablesMenu/TunableTiming.cs -> TUNABLES.md, TELEMETRY.md
- mod/content/**/*.cs -> MISSIONS.md, WORLDS.md, CHAINS.md, EVENTS.md
- mod/worlds/archetypes.rules, mod/worlds/strings.en.rules, WorldsTunables.cs -> WORLDS.md

Each doc keeps its hand-authored design prose outside explicit markers:
  <!-- BEGIN GENERATED: <name> — tools/gen-catalog-docs.py (do not edit by hand) -->
  ...
  <!-- END GENERATED: <name> -->

Called by: scripts/check-rules.sh (CI pr-text) and .github/workflows/check.yml (CI build).
"""
from __future__ import annotations

import html
import re
import sys
from collections import defaultdict
from dataclasses import dataclass, field
from pathlib import Path

BEGIN_FMT = "<!-- BEGIN GENERATED: {name} — tools/gen-catalog-docs.py (do not edit by hand) -->"
END_FMT = "<!-- END GENERATED: {name} -->"
MARKER_RE_CACHE: dict[str, re.Pattern[str]] = {}

APPLIES_LABELS: dict[str, str] = {
    "Now": "Now",
    "NextUse": "Next time it shows",
    "NextSpawn": "Next spawned ships",
    "NextOffer": "Next mission offers",
    "NextSystem": "Next new system",
    "NewRun": "New runs only",
    "NextGame": "Next new or loaded game",
}

APPLIES_ORDER: list[str] = [
    "NewRun",
    "NextGame",
    "NextSystem",
    "NextOffer",
    "NextSpawn",
    "NextUse",
]

BOARD_LABELS: dict[str, str] = {
    "Board.Stations": "Stations",
    "Board.Bounties": "Bounties",
    "Board.Deliveries": "Deliveries",
    "Board.FactionWars": "Faction wars",
    "Board.Exploration": "Exploration",
    "Board.Encounter": "Encounter",
}

STATION_LABELS: dict[str, str] = {
    "Station.Trade": "trade station",
    "Station.Military": "military station",
    "StationKind.Trade": "trade stations",
    "StationKind.Military": "military stations",
}

TRIGGER_ORDER: list[str] = [
    "Arrival",
    "Station",
    "Signal",
    "Wanted",
    "Callback",
    "Relic",
    "Hail",
    "Follow-up and scripted",
]


# ---------------------------------------------------------------------------
# Minimal C# lexical helpers (handles strings, verbatim/interpolated strings, comments, balanced delimiters)
# ---------------------------------------------------------------------------


def strip_comments(text: str) -> str:
    """Remove // and /* */ comments while preserving strings and newlines."""
    out: list[str] = []
    i, n = 0, len(text)
    while i < n:
        ch = text[i]
        nxt = text[i + 1] if i + 1 < n else ""
        # String literals: "...", @"...", $"...", $@"...", @$"..."
        if ch == '"' or (ch in ("@", "$") and nxt == '"') or (ch in ("@", "$") and nxt in ("@", "$") and i + 2 < n and text[i + 2] == '"'):
            start = i
            verbatim = False
            while i < n and text[i] in ("@", "$"):
                if text[i] == "@":
                    verbatim = True
                i += 1
            # Triple-quoted raw string
            if text[i : i + 3] == '"""':
                i += 3
                end = text.find('"""', i)
                i = n if end < 0 else end + 3
            else:
                i += 1  # opening "
                while i < n:
                    if verbatim:
                        if text[i] == '"':
                            if i + 1 < n and text[i + 1] == '"':
                                i += 2
                                continue
                            i += 1
                            break
                        i += 1
                    else:
                        if text[i] == "\\":
                            i += 2
                            continue
                        if text[i] == '"':
                            i += 1
                            break
                        i += 1
            out.append(text[start:i])
        elif ch == "'" and i + 1 < n:
            start = i
            i += 1
            while i < n:
                if text[i] == "\\":
                    i += 2
                    continue
                if text[i] == "'":
                    i += 1
                    break
                i += 1
            out.append(text[start:i])
        elif ch == "/" and nxt == "/":
            end = text.find("\n", i)
            i = n if end < 0 else end
        elif ch == "/" and nxt == "*":
            end = text.find("*/", i + 2)
            i = n if end < 0 else end + 2
        else:
            out.append(ch)
            i += 1
    return "".join(out)


def find_matching(text: str, open_idx: int) -> int:
    """Given index of '(', '{', or '[', return index of its matching closing delimiter (skipping strings/comments)."""
    pairs = {"(": ")", "{": "}", "[": "]"}
    open_ch = text[open_idx]
    close_ch = pairs[open_ch]
    depth = 0
    i, n = open_idx, len(text)
    while i < n:
        ch = text[i]
        nxt = text[i + 1] if i + 1 < n else ""
        if ch == '"' or (ch in ("@", "$") and nxt == '"') or (ch in ("@", "$") and nxt in ("@", "$") and i + 2 < n and text[i + 2] == '"'):
            verbatim = False
            while i < n and text[i] in ("@", "$"):
                if text[i] == "@":
                    verbatim = True
                i += 1
            i += 1
            while i < n:
                if verbatim:
                    if text[i] == '"':
                        if i + 1 < n and text[i + 1] == '"':
                            i += 2
                            continue
                        i += 1
                        break
                    i += 1
                else:
                    if text[i] == "\\":
                        i += 2
                        continue
                    if text[i] == '"':
                        i += 1
                        break
                    i += 1
            continue
        if ch == "/" and nxt == "/":
            end = text.find("\n", i)
            i = n if end < 0 else end + 1
            continue
        if ch == "/" and nxt == "*":
            end = text.find("*/", i + 2)
            i = n if end < 0 else end + 2
            continue
        if ch == open_ch:
            depth += 1
        elif ch == close_ch:
            depth -= 1
            if depth == 0:
                return i
        i += 1
    raise ValueError(f"Unmatched {open_ch!r} at index {open_idx}")


def split_top_level(text: str, sep: str = ",") -> list[str]:
    """Split text on sep at nesting depth 0 (outside strings, comments, (), [], {})."""
    parts: list[str] = []
    buf_start = 0
    depth = 0
    i, n = 0, len(text)
    while i < n:
        ch = text[i]
        nxt = text[i + 1] if i + 1 < n else ""
        if ch == '"' or (ch in ("@", "$") and nxt == '"') or (ch in ("@", "$") and nxt in ("@", "$") and i + 2 < n and text[i + 2] == '"'):
            verbatim = False
            while i < n and text[i] in ("@", "$"):
                if text[i] == "@":
                    verbatim = True
                i += 1
            i += 1
            while i < n:
                if verbatim:
                    if text[i] == '"':
                        if i + 1 < n and text[i + 1] == '"':
                            i += 2
                            continue
                        i += 1
                        break
                    i += 1
                else:
                    if text[i] == "\\":
                        i += 2
                        continue
                    if text[i] == '"':
                        i += 1
                        break
                    i += 1
            continue
        if ch == "/" and nxt == "/":
            end = text.find("\n", i)
            i = n if end < 0 else end + 1
            continue
        if ch == "/" and nxt == "*":
            end = text.find("*/", i + 2)
            i = n if end < 0 else end + 2
            continue
        if ch in "([{":
            depth += 1
        elif ch in ")]}":
            depth -= 1
        elif ch == sep and depth == 0:
            part = text[buf_start:i].strip()
            if part:
                parts.append(part)
            buf_start = i + 1
        i += 1
    tail = text[buf_start:].strip()
    if tail:
        parts.append(tail)
    return parts


def parse_initializer(body: str) -> dict[str, str]:
    """Parse top-level 'Key = Value' entries from inside '{ ... }' (comments stripped)."""
    cleaned = strip_comments(body).strip()
    if cleaned.startswith("{") and cleaned.endswith("}"):
        cleaned = cleaned[1:-1]
    out: dict[str, str] = {}
    for entry in split_top_level(cleaned, ","):
        # Find top-level '=' (not '==' or '=>')
        eq_idx = _find_assign(entry)
        if eq_idx < 0:
            continue
        key = entry[:eq_idx].strip()
        val = entry[eq_idx + 1 :].strip()
        if re.fullmatch(r"[A-Za-z_]\w*", key):
            out[key] = val
    return out


def _find_assign(expr: str) -> int:
    depth = 0
    i, n = 0, len(expr)
    while i < n:
        ch = expr[i]
        if ch == '"':
            i += 1
            while i < n:
                if expr[i] == "\\":
                    i += 2
                    continue
                if expr[i] == '"':
                    i += 1
                    break
                i += 1
            continue
        if ch in "([{":
            depth += 1
        elif ch in ")]}":
            depth -= 1
        elif ch == "=" and depth == 0:
            prev = expr[i - 1] if i > 0 else ""
            nxt = expr[i + 1] if i + 1 < n else ""
            if prev not in ("=", "!", "<", ">") and nxt not in ("=", ">"):
                return i
        i += 1
    return -1


def parse_list_items(expr: str) -> list[str]:
    """Extract top-level elements of '[a, b, c]'."""
    s = strip_comments(expr).strip()
    if s.startswith("[") and s.endswith("]"):
        return split_top_level(s[1:-1], ",")
    return []


def unquote_cs_string(expr: str) -> str:
    """Best-effort decode of a C# string or interpolated string literal."""
    s = expr.strip()
    if not s:
        return ""
    if s.startswith(('$"', '@"', '$@"', '@$"')):
        verbatim = "@" in s[:2]
        start = s.index('"') + 1
        end = s.rfind('"')
        inner = s[start:end] if end >= start else s[start:]
        if verbatim:
            inner = inner.replace('""', '"')
        else:
            inner = _unescape_cs(inner)
        # Replace {Token.X(...)} with readable placeholders
        inner = re.sub(r"\{Token\.(\w+)\([^)]*\)\}", lambda m: f"{{{snake_case(m.group(1))}}}", inner)
        inner = re.sub(r"\{Token\.(\w+)\}", lambda m: f"{{{snake_case(m.group(1))}}}", inner)
        inner = re.sub(r"\{[^}]+\}", "{value}", inner)
        return inner
    if s.startswith('"') and s.endswith('"'):
        return _unescape_cs(s[1:-1])
    return s


def _unescape_cs(s: str) -> str:
    return (
        s.replace('\\"', '"')
        .replace("\\n", "\n")
        .replace("\\r", "")
        .replace("\\t", " ")
        .replace("\\\\", "\\")
    )


def clean_xml_doc(lines: list[str]) -> str:
    """Clean /// <summary>...</summary> lines into one markdown-safe sentence."""
    raw = " ".join(l.lstrip("/").strip() for l in lines)
    m = re.search(r"<summary>(.*?)</summary>", raw, re.DOTALL)
    text = m.group(1) if m else raw
    text = re.sub(r'<see\s+cref="[^"]*?([^".]+)"\s*/>', r"`\1`", text)
    text = re.sub(r'<paramref\s+name="([^"]+)"\s*/>', r"`\1`", text)
    text = re.sub(r"<[^>]+>", "", text)
    text = html.unescape(text)
    text = re.sub(r"\s+", " ", text).strip()
    return text


def fmt_num(expr: str) -> str:
    """Format a C# numeric literal like 1.5f or -10f cleanly."""
    s = expr.strip()
    if re.fullmatch(r"-?\d+(?:\.\d+)?[fFdDmM]?", s):
        s = s.rstrip("fFdDmM")
        if "." in s:
            s = s.rstrip("0").rstrip(".")
        return s
    return s


def md_cell(text: str) -> str:
    """Escape text for a Markdown table cell (strip Cosmoteer rich-text tags, preserve placeholders)."""
    text = re.sub(r"</?(?:b|i|bad|good|gray|color|s\d+)(?:\s+[^>]*)?>", "", text)
    text = text.replace("\n", " ").replace("|", r"\|")
    return re.sub(r"\s+", " ", text).strip()


def snake_case(name: str) -> str:
    s = re.sub(r"([A-Z]+)([A-Z][a-z])", r"\1_\2", name)
    s = re.sub(r"([a-z0-9])([A-Z])", r"\1_\2", s)
    return s.lower()


# ---------------------------------------------------------------------------
# 1. Tunables extraction (TUNABLES.md & TELEMETRY.md)
# ---------------------------------------------------------------------------


@dataclass
class TunableField:
    name: str
    typ: str
    default_raw: str
    doc: str
    owner_class: str


@dataclass
class TunableClass:
    name: str
    doc: str
    fields: list[TunableField] = field(default_factory=list)


def parse_tunable_timing(root: Path) -> dict[tuple[str, str], str]:
    path = root / "src/HotCargo/TunablesMenu/TunableTiming.cs"
    text = strip_comments(path.read_text(encoding="utf-8"))
    out: dict[tuple[str, str], str] = {}
    for m in re.finditer(r'\["(\w+)\.(\w+)"\]\s*=\s*Applies\.(\w+)', text):
        out[(m.group(1), m.group(2))] = m.group(3)
    return out


def parse_tunables(root: Path) -> tuple[list[tuple[str, str]], dict[str, TunableClass]]:
    """Return ([(section_name, class_name), ...], {class_name: TunableClass})."""
    sections: list[tuple[str, str]] = []
    for p in sorted((root / "src/HotCargo").rglob("*.cs")):
        text = strip_comments(p.read_text(encoding="utf-8"))
        for m in re.finditer(r"partial\s+class\s+Tunables\s*\{", text):
            end = find_matching(text, m.end() - 1)
            body = text[m.end() : end]
            for fm in re.finditer(
                r"\[Serialize[^\]]*\]\s*public\s+([\w.]+)\s+(\w+)\s*=\s*new\(\)\s*;",
                body,
            ):
                cls_name = fm.group(1).split(".")[-1]
                sec_name = fm.group(2)
                sections.append((sec_name, cls_name))
    sections.sort(key=lambda x: x[0])

    classes: dict[str, TunableClass] = {}
    for p in sorted((root / "src/HotCargo").rglob("*Tunables.cs")):
        raw = p.read_text(encoding="utf-8")
        lines = raw.splitlines()
        # Find every class declaration in this file
        i = 0
        while i < len(lines):
            m = re.match(r"^\s*public\s+(?:sealed\s+)?(?:partial\s+)?class\s+(\w+)\b", lines[i])
            if not m or m.group(1) == "Tunables":
                i += 1
                continue
            cls_name = m.group(1)
            cls_doc = _doc_above(lines, i)
            # Find opening brace in full text
            offset = sum(len(l) + 1 for l in lines[:i])
            brace_open = raw.find("{", offset)
            brace_close = find_matching(raw, brace_open)
            cls_body = raw[brace_open + 1 : brace_close]
            cls_fields = _parse_class_fields(cls_name, cls_body)
            classes[cls_name] = TunableClass(cls_name, cls_doc, cls_fields)
            # Advance line index past brace_close
            i = raw[: brace_close + 1].count("\n") + 1

    return sections, classes


def _doc_above(lines: list[str], idx: int) -> str:
    """Collect /// doc comment lines immediately preceding idx (skipping [Attributes])."""
    j = idx - 1
    while j >= 0 and (lines[j].strip().startswith("[") or lines[j].strip() == ""):
        if lines[j].strip() == "":
            break
        j -= 1
    doc_lines: list[str] = []
    while j >= 0 and lines[j].strip().startswith("///"):
        doc_lines.append(lines[j].strip())
        j -= 1
    doc_lines.reverse()
    return clean_xml_doc(doc_lines) if doc_lines else ""


def _parse_class_fields(cls_name: str, body: str) -> list[TunableField]:
    """Parse all [Serialize...] public fields inside a class body."""
    out: list[TunableField] = []
    # Walk line-by-line at top level of the class body
    i, n = 0, len(body)
    doc_buf: list[str] = []
    depth = 0
    while i < n:
        line_end = body.find("\n", i)
        if line_end < 0:
            line_end = n
        line = body[i:line_end]
        stripped = line.strip()
        if depth == 0:
            if stripped.startswith("///"):
                doc_buf.append(stripped)
                i = line_end + 1
                continue
            if stripped.startswith("[Serialize"):
                # Gather full field declaration up to top-level ';'
                decl_start = i
                semi = _find_field_semicolon(body, decl_start)
                if semi < 0:
                    break
                decl = strip_comments(body[decl_start:semi]).strip()
                m = re.match(
                    r"^\[Serialize[^\]]*\]\s*public\s+([\w.<>\[\]?]+)\s+(.*)$",
                    decl,
                    re.DOTALL,
                )
                if m:
                    ftyp, rest = m.group(1), m.group(2).strip()
                    doc_str = clean_xml_doc(doc_buf)
                    for part in split_top_level(rest, ","):
                        eq = _find_assign(part)
                        if eq >= 0:
                            fname = part[:eq].strip()
                            fdef = part[eq + 1 :].strip()
                        else:
                            fname = part.strip()
                            fdef = ""
                        if re.fullmatch(r"[A-Za-z_]\w*", fname):
                            out.append(TunableField(fname, ftyp, fdef, doc_str, cls_name))
                doc_buf = []
                i = semi + 1
                continue
            if stripped and not stripped.startswith("["):
                doc_buf = []
        # Track brace depth for methods/nested blocks
        cleaned_line = strip_comments(line)
        depth += cleaned_line.count("{") - cleaned_line.count("}")
        i = line_end + 1
    return out


def _find_field_semicolon(text: str, start: int) -> int:
    depth = 0
    i, n = start, len(text)
    while i < n:
        ch = text[i]
        nxt = text[i + 1] if i + 1 < n else ""
        if ch == '"':
            i += 1
            while i < n:
                if text[i] == "\\":
                    i += 2
                    continue
                if text[i] == '"':
                    i += 1
                    break
                i += 1
            continue
        if ch == "/" and nxt == "/":
            end = text.find("\n", i)
            i = n if end < 0 else end + 1
            continue
        if ch == "/" and nxt == "*":
            end = text.find("*/", i + 2)
            i = n if end < 0 else end + 2
            continue
        if ch in "([{":
            depth += 1
        elif ch in ")]}":
            depth -= 1
        elif ch == ";" and depth == 0:
            return i
        i += 1
    return -1


def default_for_type(typ: str) -> str:
    if typ == "bool":
        return "false"
    if typ in ("int", "float", "double", "long"):
        return "0"
    if typ == "string":
        return '""'
    return "(default)"


def format_default(field: TunableField, classes: dict[str, TunableClass]) -> str:
    raw = field.default_raw.strip()
    if not raw:
        return default_for_type(field.typ)
    # Enum like Halfling.Input.ViKey.BackslashPipe or TechDecayMode.Pause
    if re.fullmatch(r"(?:[A-Za-z_]\w*\.)+[A-Za-z_]\w*", raw):
        return raw.split(".")[-1]
    if raw.startswith("[") and raw.endswith("]"):
        items = parse_list_items(raw)
        if not items:
            return "[]"
        # Array of structs/objects: new() { ... }
        if any(it.startswith("new") for it in items):
            return _format_object_array(items)
        cleaned = [fmt_num(it) for it in items]
        if len(cleaned) <= 6 and sum(len(c) for c in cleaned) <= 60:
            return "[" + ", ".join(cleaned) + "]"
        return f"[{', '.join(cleaned[:4])}, …] ({len(cleaned)} items)"
    return fmt_num(raw)


def _format_object_array(items: list[str]) -> str:
    summaries: list[str] = []
    for it in items:
        m = re.search(r"\{(.*)\}", it, re.DOTALL)
        if not m:
            continue
        kv = parse_initializer(m.group(1))
        if not kv:
            continue
        vals = [f"{k}={fmt_num(v).strip(chr(34))}" for k, v in kv.items()]
        summaries.append(", ".join(vals))
    if not summaries:
        return f"({len(items)} items)"
    joined = "; ".join(summaries)
    if len(joined) <= 130:
        return joined
    return "; ".join(summaries[:3]) + f"; … ({len(summaries)} entries)"


def flatten_section_fields(
    cls_name: str,
    classes: dict[str, TunableClass],
    timing: dict[tuple[str, str], str],
    prefix: str = "",
    overrides: dict[str, str] | None = None,
) -> list[tuple[str, str, str, str]]:
    """Return [(display_path, formatted_default, applies_enum, doc), ...] for a tunable class."""
    cls = classes.get(cls_name)
    if not cls:
        return []
    rows: list[tuple[str, str, str, str]] = []
    # Support Max-field inheriting Min-field doc just like TunableDocs.cs
    docs_by_name = {f.name: f.doc for f in cls.fields}
    for f in cls.fields:
        path = f"{prefix}.{f.name}" if prefix else f.name
        val_raw = overrides[f.name] if overrides and f.name in overrides else f.default_raw
        eff_field = TunableField(f.name, f.typ, val_raw, f.doc, f.owner_class)
        # Nested single tunable object (not an array)
        nested_cls = f.typ.split(".")[-1]
        if nested_cls in classes and not f.typ.endswith("[]"):
            sub_overrides: dict[str, str] = {}
            if "{" in val_raw:
                open_b = val_raw.find("{")
                close_b = find_matching(val_raw, open_b)
                sub_overrides = parse_initializer(val_raw[open_b : close_b + 1])
            rows.extend(flatten_section_fields(nested_cls, classes, timing, path, sub_overrides))
            continue
        applies = timing.get((f.owner_class, f.name), "Now")
        doc = f.doc
        if not doc and f.name.endswith("Max"):
            doc = docs_by_name.get(f.name[:-3] + "Min", "")
        rows.append((path, format_default(eff_field, classes), applies, doc))
    return rows


def build_tunables_lookup(
    sections: list[tuple[str, str]],
    classes: dict[str, TunableClass],
    timing: dict[tuple[str, str], str],
) -> dict[str, str]:
    """Map 'Section.Field' -> formatted default string (for resolving tunable references in missions/worlds)."""
    lookup: dict[str, str] = {}
    for sec, cls_name in sections:
        for path, default, _, _ in flatten_section_fields(cls_name, classes, timing):
            lookup[f"{sec}.{path}"] = default
    return lookup


def generate_tunables_timing(
    sections: list[tuple[str, str]],
    classes: dict[str, TunableClass],
    timing: dict[tuple[str, str], str],
) -> str:
    lines = [
        "| Section | Delayed fields (all others apply Now) |",
        "|---|---|",
    ]
    for sec, cls_name in sections:
        by_applies: dict[str, list[str]] = defaultdict(list)
        # Walk both direct fields and element classes of arrays
        cls = classes.get(cls_name)
        if not cls:
            continue
        seen_names: set[str] = set()
        for path, _, applies, _ in flatten_section_fields(cls_name, classes, timing):
            if applies != "Now" and path not in seen_names:
                seen_names.add(path)
                by_applies[applies].append(f"`{path}`")
        # Also include element-type fields (e.g. DifficultyRow.HunterShips, StageResponse.*)
        for f in cls.fields:
            if f.typ.endswith("[]"):
                elem = f.typ[:-2].split(".")[-1]
                if elem in classes:
                    elem_applies: dict[str, list[str]] = defaultdict(list)
                    for ef in classes[elem].fields:
                        a = timing.get((elem, ef.name), "Now")
                        if a != "Now":
                            elem_applies[a].append(ef.name)
                    for a, efields in elem_applies.items():
                        parent_a = timing.get((cls_name, f.name), "Now")
                        if parent_a == a:
                            continue  # already covered by the parent array field
                        tag = f"`{f.name}` ({', '.join(f'`{x}`' for x in efields)})"
                        if tag not in seen_names:
                            seen_names.add(tag)
                            by_applies[a].append(tag)
        if not by_applies:
            lines.append(f"| {sec} | (all apply now) |")
        else:
            parts = []
            for a in APPLIES_ORDER:
                if by_applies[a]:
                    parts.append(f"**{APPLIES_LABELS[a]}:** {', '.join(by_applies[a])}")
            lines.append(f"| {sec} | {'; '.join(parts)} |")
    return "\n".join(lines)


def generate_tunables_defaults(
    sections: list[tuple[str, str]],
    classes: dict[str, TunableClass],
    timing: dict[tuple[str, str], str],
) -> str:
    blocks: list[str] = []
    for sec, cls_name in sections:
        cls = classes.get(cls_name)
        if not cls:
            continue
        rows = flatten_section_fields(cls_name, classes, timing)
        block = [f"### {sec}"]
        if cls.doc:
            block.append("")
            block.append(cls.doc)
        block.extend(
            [
                "",
                "| Field | Default | Applies | Description |",
                "|---|---|---|---|",
            ]
        )
        for path, default, applies, doc in rows:
            applies_str = APPLIES_LABELS.get(applies, applies)
            block.append(f"| `{path}` | `{md_cell(default)}` | {applies_str} | {md_cell(doc)} |")
        blocks.append("\n".join(block))
    return "\n\n".join(blocks)


def generate_telemetry_tunables(
    classes: dict[str, TunableClass],
    timing: dict[tuple[str, str], str],
) -> str:
    rows = flatten_section_fields("TelemetryTunables", classes, timing)
    lines = [
        "| Tunable | Default | Description |",
        "|---|---|---|",
    ]
    for path, default, _, doc in rows:
        lines.append(f"| `{path}` | `{md_cell(default)}` | {md_cell(doc)} |")
    return "\n".join(lines)


# ---------------------------------------------------------------------------
# 2. Content C# parsing (Missions, Chains, Events)
# ---------------------------------------------------------------------------


@dataclass
class MissionInfo:
    id: str
    var: str
    file: str
    title: str
    text: str
    offer: str
    pay: str
    terms: str
    offer_kind: str  # board, world, slot, board_slot, station_visit, outcome, stage
    sector_flag: str = ""
    summary_doc: str = ""


@dataclass
class PageOutcomeInfo:
    weight: str
    weight_per_heat: str
    weight_per_tech: str
    effects: list[str]
    next_var: str
    result_var: str
    mission_var: str


@dataclass
class PageChoiceInfo:
    label: str
    gamble: bool
    need: list[str]
    cost: list[str]
    need_points: str
    outcomes: list[PageOutcomeInfo]


@dataclass
class PageInfo:
    id: str
    var: str
    file: str
    title: str
    trigger: str
    category: str
    weight: str
    weight_per_heat: str
    max_per_run: str
    carrier: str
    slot: str
    hail_target: str
    hail_line: str
    callback_chance: str
    recalls: str
    offer_kind: str
    need: list[str]
    options: list[str]
    choices: list[PageChoiceInfo]


@dataclass
class StageRowInfo:
    on: str
    next_var: str
    effects: list[str]
    set_flags: list[str]
    clear_flags: list[str]
    reputation: str


@dataclass
class StageInfo:
    id: str
    var: str
    mission: str
    page: str
    title: str
    where: str
    after_sectors: str
    terms: str
    rows: list[StageRowInfo]


@dataclass
class ChainInfo:
    id: str
    file: str
    title: str
    stations: list[str]
    min_sector: str
    max_sector: str
    weight: str
    stage_vars: list[str]
    stages: dict[str, StageInfo]
    pages: dict[str, PageInfo]
    page_results: dict[str, str]


def parse_story_handles(text: str, story_name: str) -> dict[str, tuple[str, str]]:
    """Map variable name -> (kind, full_id) for Mission/Page/Chain/Stage/PageResult/Flag handles."""
    out: dict[str, tuple[str, str]] = {}
    cleaned = strip_comments(text)
    pat = re.compile(
        r'(?:\[Id\("([^"]+)"\)\]\s*)?(?:public\s+static\s+)?readonly\s+'
        r"(Mission|Page|Chain|Stage|PageResult|ChainFlag)\s+([^;]+);"
    )
    for m in pat.finditer(cleaned):
        explicit_id, kind, decls = m.group(1), m.group(2), m.group(3)
        for item in split_top_level(decls, ","):
            vm = re.match(r"(\w+)\s*=\s*new", item.strip())
            if not vm:
                continue
            var = vm.group(1)
            hid = explicit_id or f"{snake_case(story_name)}.{snake_case(var)}"
            out[var] = (kind, hid)
    return out


def find_is_calls(text: str) -> list[tuple[str, str]]:
    """Find all '<var>.Is(<arg>);' calls (including multiline) -> [(var, arg_expr)]."""
    cleaned = strip_comments(text)
    out: list[tuple[str, str]] = []
    for m in re.finditer(r"\b(\w+)\.Is\(", cleaned):
        var = m.group(1)
        open_p = m.end() - 1
        close_p = find_matching(cleaned, open_p)
        out.append((var, cleaned[open_p + 1 : close_p].strip()))
    return out


def _resolve_tunable_pct(expr: str, tunables: dict[str, str]) -> str:
    s = expr.strip()
    m = re.match(r"^[a-zA-Z_]\w*\s*=>\s*[a-zA-Z_]\w*\.([\w.]+)$", s)
    if m:
        path = m.group(1)
        if path in tunables:
            try:
                pct = float(tunables[path]) * 100
                pct_s = f"{pct:g}%"
                return f"{pct_s} (`{path}`)"
            except ValueError:
                return f"`{path}`"
        return f"`{path}`"
    m = re.match(r"^[a-zA-Z_]\w*\s*=>\s*(-?\d+(?:\.\d+)?)[fF]?$", s)
    if m:
        pct = float(m.group(1)) * 100
        return f"{pct:g}%"
    return s


def _resolve_tunable_factor(expr: str, tunables: dict[str, str]) -> str:
    s = expr.strip()
    m = re.match(r"^[a-zA-Z_]\w*\s*=>\s*[a-zA-Z_]\w*\.([\w.]+)$", s)
    if m:
        path = m.group(1)
        if path in tunables:
            return f"{tunables[path]}× (`{path}`)"
        return f"`{path}`"
    m = re.match(r"^[a-zA-Z_]\w*\s*=>\s*(-?\d+(?:\.\d+)?)[fF]?$", s)
    if m:
        return f"{fmt_num(m.group(1))}×"
    return fmt_num(s)


def format_terms(expr: str) -> str:
    if not expr or "{" not in expr:
        return "default"
    open_b = expr.find("{")
    close_b = find_matching(expr, open_b)
    kv = parse_initializer(expr[open_b : close_b + 1])
    parts: list[str] = []
    fee = fmt_num(kv["AcceptFee"]) if "AcceptFee" in kv else None
    if fee == "0":
        parts.append("free")
    elif fee:
        parts.append(f"fee {fee}")
    if "FlatHeat" in kv:
        h = fmt_num(kv["FlatHeat"])
        if h != "0":
            parts.append(f"heat +{h}" if not h.startswith("-") else f"heat {h}")
    if "TrailWeight" in kv:
        tw = fmt_num(kv["TrailWeight"])
        if tw != "1":
            parts.append(f"trail {tw}")
    if "RivalGroup" in kv:
        parts.append(f"rival `{unquote_cs_string(kv['RivalGroup'])}`")
    if "InformantChance" in kv:
        ic = fmt_num(kv["InformantChance"])
        if ic != "0":
            pct = float(ic) * 100
            parts.append(f"informant {pct:g}%")
    return ", ".join(parts) if parts else "none"


def format_pay(expr: str, tunables: dict[str, str], local_consts: dict[str, str] | None = None) -> str:
    s = expr.strip()
    if local_consts and s in local_consts:
        s = local_consts[s]
    items = parse_list_items(s)
    parts: list[str] = []
    for it in items:
        if it.startswith("Pay.StandardMoney("):
            inner = it[len("Pay.StandardMoney(") : -1]
            arg0 = split_top_level(inner, ",")[0]
            parts.append(f"{_resolve_tunable_factor(arg0, tunables)} money")
        elif it.startswith("Pay.StandardFame("):
            inner = it[len("Pay.StandardFame(") : -1]
            factor = _resolve_tunable_factor(inner, tunables) if "=>" in inner else f"{fmt_num(inner)}×"
            parts.append(f"{factor} fame")
        elif it.startswith("Pay.StandardReputation("):
            inner = it[len("Pay.StandardReputation(") : -1]
            parts.append(f"{fmt_num(inner)}× rep")
        elif it.startswith("Pay.EscortCover"):
            parts.append("escort heat cut")
    return ", ".join(parts) if parts else "—"


def format_offer(expr: str, tunables: dict[str, str]) -> tuple[str, str, str]:
    """Return (offer_kind, display_text, sector_flag)."""
    s = expr.strip()
    if s == "Offers.Stage":
        return "stage", "Chain stage", ""
    if s.startswith("Offers.Board("):
        inner = s[len("Offers.Board(") : -1]
        args = split_top_level(inner, ",")
        board = BOARD_LABELS.get(args[0].strip(), args[0].strip()) if args else ""
        station = ""
        chance = ""
        sector = ""
        for a in args[1:]:
            if a.startswith("at:"):
                station = STATION_LABELS.get(a[3:].strip(), a[3:].strip())
            elif a.startswith("chance:"):
                chance = _resolve_tunable_pct(a[7:].strip(), tunables)
            elif a.startswith("sector:"):
                sm = re.search(r'Game\.SpawnFlag\("([^"]+)"\)', a)
                if sm:
                    sector = sm.group(1)
        desc = board
        if station:
            desc += f" ({station})"
        if chance:
            desc += f", {chance}"
        kind = "world" if sector else "board"
        return kind, desc, sector
    if s.startswith("Offers.BoardSlot("):
        inner = s[len("Offers.BoardSlot(") : -1]
        args = split_top_level(inner, ",")
        board = BOARD_LABELS.get(args[1].strip(), args[1].strip()) if len(args) > 1 else ""
        slot = args[0].strip().removeprefix("Slots.") if args else ""
        return "board_slot", f"{board} (slot `{slot}`)", ""
    if s.startswith("Offers.Slot("):
        inner = s[len("Offers.Slot(") : -1]
        args = split_top_level(inner, ",")
        slot = args[0].strip().removeprefix("Slots.") if args else ""
        return "slot", f"Slot `{slot}`", ""
    if s.startswith("Offers.StationVisit("):
        inner = s[len("Offers.StationVisit(") : -1]
        args = split_top_level(inner, ",")
        board = BOARD_LABELS.get(args[0].strip(), args[0].strip()) if args else ""
        chance = _resolve_tunable_pct(args[1].strip(), tunables) if len(args) > 1 else ""
        return "station_visit", f"Station visit ({board}, {chance})", ""
    if s.startswith("Offers.FromOutcome("):
        return "outcome", "From event outcome", ""
    return "other", s, ""


def parse_all_missions(root: Path, tunables: dict[str, str]) -> list[MissionInfo]:
    missions: list[MissionInfo] = []
    content_dir = root / "mod/content"
    for p in sorted(content_dir.rglob("*.cs")):
        raw = p.read_text(encoding="utf-8")
        story_m = re.search(r"class\s+(\w+)\s*:\s*Story", raw)
        if not story_m:
            continue
        story_name = story_m.group(1)
        handles = parse_story_handles(raw, story_name)
        mission_vars = {v: hid for v, (k, hid) in handles.items() if k == "Mission"}
        if not mission_vars:
            continue

        # Capture local static pay shortcuts (e.g. StageMissions.StationPay / LogPay)
        local_consts: dict[str, str] = {}
        for cm in re.finditer(r"static\s+IReadOnlyList<PayDef>\s+(\w+)\s*=>\s*(\[[^\]]+\])\s*;", raw):
            local_consts[cm.group(1)] = cm.group(2)

        # Capture /// <summary> comments above helper methods (for StageMissions)
        method_docs: dict[str, str] = {}
        lines = raw.splitlines()
        for idx, line in enumerate(lines):
            mm = re.match(r"^\s*void\s+(\w+)\s*\(", line)
            if mm:
                method_docs[mm.group(1)] = _doc_above(lines, idx)
        # Also story class doc
        story_idx = next((i for i, l in enumerate(lines) if f"class {story_name}" in l), 0)
        story_doc = _doc_above(lines, story_idx)

        rel = str(p.relative_to(root))
        found_vars: set[str] = set()
        for var, arg in find_is_calls(raw):
            if var not in mission_vars or not arg.startswith("new"):
                continue
            found_vars.add(var)
            open_b = arg.find("{")
            close_b = find_matching(arg, open_b)
            kv = parse_initializer(arg[open_b : close_b + 1])
            offer_kind, offer_str, sector_flag = format_offer(kv.get("Offer", ""), tunables)
            missions.append(
                MissionInfo(
                    id=mission_vars[var],
                    var=var,
                    file=rel,
                    title=unquote_cs_string(kv.get("Title", var)),
                    text=unquote_cs_string(kv.get("Text", "")),
                    offer=offer_str,
                    pay=format_pay(kv.get("Pay", ""), tunables, local_consts),
                    terms=format_terms(kv.get("Terms", "")),
                    offer_kind=offer_kind,
                    sector_flag=sector_flag,
                    summary_doc=story_doc,
                )
            )

        # Handle helper-defined missions like Rivals.cs: DefineFleet(First, ..., money: 1)
        missing = [v for v in mission_vars if v not in found_vars]
        if missing:
            cleaned = strip_comments(raw)
            # Find the helper that calls <param>.Is(new() { ... })
            hm = re.search(r"void\s+(\w+)\s*\(([^)]*Mission\s+(\w+)[^)]*)\)\s*\{", cleaned)
            if hm:
                helper_name, params_str, param_var = hm.group(1), hm.group(2), hm.group(3)
                h_end = find_matching(cleaned, hm.end() - 1)
                h_body = cleaned[hm.end() : h_end]
                param_names = [p.strip().split()[-1].split("=")[0].strip() for p in split_top_level(params_str, ",")]
                is_calls = [arg for v, arg in find_is_calls(h_body) if v == param_var and arg.startswith("new")]
                if is_calls:
                    template_arg = is_calls[0]
                    for cm in re.finditer(rf"\b{helper_name}\s*\(", cleaned):
                        c_end = find_matching(cleaned, cm.end() - 1)
                        call_args = split_top_level(cleaned[cm.end() : c_end], ",")
                        if not call_args or call_args[0].strip() not in missing:
                            continue
                        var = call_args[0].strip()
                        subs: dict[str, str] = {}
                        for idx_a, a in enumerate(call_args):
                            if ":" in a and not a.startswith('"'):
                                k, v = a.split(":", 1)
                                subs[k.strip()] = v.strip()
                            elif idx_a < len(param_names):
                                subs[param_names[idx_a]] = a.strip()
                        inst = template_arg
                        for k, v in subs.items():
                            if k != param_var:
                                inst = re.sub(rf"\b{re.escape(k)}\b", v, inst)
                        open_b = inst.find("{")
                        close_b = find_matching(inst, open_b)
                        kv = parse_initializer(inst[open_b : close_b + 1])
                        offer_kind, offer_str, sector_flag = format_offer(kv.get("Offer", ""), tunables)
                        missions.append(
                            MissionInfo(
                                id=mission_vars[var],
                                var=var,
                                file=rel,
                                title=unquote_cs_string(kv.get("Title", var)),
                                text=unquote_cs_string(kv.get("Text", "")),
                                offer=offer_str,
                                pay=format_pay(kv.get("Pay", ""), tunables, local_consts),
                                terms=format_terms(kv.get("Terms", "")),
                                offer_kind=offer_kind,
                                sector_flag=sector_flag,
                                summary_doc=story_doc,
                            )
                        )
    return missions


def generate_missions_catalog(missions: list[MissionInfo]) -> str:
    non_stage = [m for m in missions if m.offer_kind != "stage"]
    groups = [
        ("Board missions", [m for m in non_stage if m.offer_kind == "board"]),
        ("World archetype missions", [m for m in non_stage if m.offer_kind == "world"]),
        ("Debt and special board slots", [m for m in non_stage if m.offer_kind == "board_slot"]),
        ("Event, station-visit, and slot missions", [m for m in non_stage if m.offer_kind in ("outcome", "station_visit", "slot", "other")]),
    ]
    blocks: list[str] = []
    for heading, items in groups:
        if not items:
            continue
        items = sorted(items, key=lambda m: (m.title, m.id))
        lines = [
            f"### {heading}",
            "",
            "| Mission | ID | Offer | Pay | Contract terms |",
            "|---|---|---|---|---|",
        ]
        for m in items:
            offer = m.offer
            if m.sector_flag:
                offer += f", `{m.sector_flag}`"
            lines.append(
                f"| {md_cell(m.title)} | `{m.id}` | {md_cell(offer)} | {md_cell(m.pay)} | {md_cell(m.terms)} |"
            )
        blocks.append("\n".join(lines))
    return "\n\n".join(blocks)


# ---------------------------------------------------------------------------
# 3. Worlds extraction (WORLDS.md)
# ---------------------------------------------------------------------------


def parse_worlds_archetypes(root: Path, classes: dict[str, TunableClass], missions: list[MissionInfo]) -> str:
    # Weights from WorldsTunables.SystemTypeWeights
    wt_cls = classes["WorldsTunables"]
    weights_field = next(f for f in wt_cls.fields if f.name == "SystemTypeWeights")
    weights: list[tuple[str, str]] = []
    for it in parse_list_items(weights_field.default_raw):
        open_b = it.find("{")
        if open_b < 0:
            continue
        kv = parse_initializer(it[open_b : find_matching(it, open_b) + 1])
        weights.append((unquote_cs_string(kv["Type"]), fmt_num(kv.get("Weight", "1"))))

    # MinTier from mod/worlds/archetypes.rules
    rules_text = strip_comments((root / "mod/worlds/archetypes.rules").read_text(encoding="utf-8"))
    min_tiers: dict[str, str] = {}
    for m in re.finditer(r"\{([^{}]+)\}", rules_text):
        block = m.group(1)
        tm = re.search(r"\bType\s*=\s*(\w+)", block)
        mm = re.search(r"\bMinTier\s*=\s*(\d+)", block)
        if tm and mm:
            min_tiers[tm.group(1)] = mm.group(1)

    # Display names & hazard lines from mod/worlds/strings.en.rules
    strings_text = (root / "mod/worlds/strings.en.rules").read_text(encoding="utf-8")
    strings: dict[str, str] = {}
    for m in re.finditer(r'^\s*(\w+)\s*=\s*"([^"]*)"', strings_text, re.MULTILINE):
        strings[m.group(1)] = m.group(2)

    nice_names = {
        "hc_trade_hub": strings.get("TradeHub", "Trade Hub"),
        "hc_mining_belt": strings.get("MiningBelt", "Mining Belt"),
        "hc_solar_zone": strings.get("SolarZone", "Solar Zone"),
        "hc_deep_space": strings.get("DeepSpace", "Deep Space"),
        "basic": "Basic (vanilla)",
        "binary": "Binary (vanilla)",
        "high_density_nebula": "High Density Nebula (vanilla)",
        "supernova": "Supernova (vanilla)",
        "electron": "Electron (vanilla)",
    }

    missions_by_sector: dict[str, list[str]] = defaultdict(list)
    for m in sorted(missions, key=lambda x: x.title):
        if m.sector_flag:
            missions_by_sector[m.sector_flag].append(m.title)

    lines = [
        "| Archetype | Sector ID | Weight | Min tier | Hazard | Missions |",
        "|---|---|---|---|---|---|",
    ]
    for sec_id, weight in weights:
        name = nice_names.get(sec_id, sec_id)
        mt = f"tier {min_tiers[sec_id]}+" if sec_id in min_tiers else "any"
        hazard = strings.get(f"Hazard_{sec_id}", "—")
        ms = ", ".join(missions_by_sector.get(sec_id, [])) or "—"
        lines.append(f"| {name} | `{sec_id}` | {weight} | {mt} | {md_cell(hazard)} | {ms} |")
    return "\n".join(lines)


def generate_worlds_missions(missions: list[MissionInfo]) -> str:
    world_ms = sorted([m for m in missions if m.offer_kind == "world"], key=lambda m: (m.sector_flag, m.title))
    lines = [
        "| Archetype | Mission | Offer | Pay | Contract terms | Brief |",
        "|---|---|---|---|---|---|",
    ]
    for m in world_ms:
        brief = m.text.splitlines()[0] if m.text else "—"
        lines.append(
            f"| `{m.sector_flag}` | {md_cell(m.title)} (`{m.id}`) | {md_cell(m.offer)} | {md_cell(m.pay)} | {md_cell(m.terms)} | {md_cell(brief)} |"
        )
    return "\n".join(lines)


# ---------------------------------------------------------------------------
# 4. Page / Event & Chain extraction (EVENTS.md & CHAINS.md)
# ---------------------------------------------------------------------------


def _parse_need(expr: str) -> list[str]:
    if not expr or "{" not in expr:
        return []
    open_b = expr.find("{")
    kv = parse_initializer(expr[open_b : find_matching(expr, open_b) + 1])
    parts: list[str] = []
    if "MinSector" in kv:
        parts.append(f"sector {fmt_num(kv['MinSector'])}+")
    if "MaxSector" in kv:
        parts.append(f"sector ≤{fmt_num(kv['MaxSector'])}")
    if "MinSectorsLeft" in kv or "MaxSectorsLeft" in kv:
        lo = fmt_num(kv.get("MinSectorsLeft", "0"))
        hi = fmt_num(kv.get("MaxSectorsLeft", ""))
        parts.append(f"{lo}–{hi} sectors before Buyer" if hi else f"{lo}+ sectors before Buyer")
    if "MinHeat" in kv:
        parts.append(f"heat {fmt_num(kv['MinHeat'])}+")
    if "MaxHeat" in kv:
        parts.append(f"heat ≤{fmt_num(kv['MaxHeat'])}")
    if "Tech" in kv:
        parts.append(f"{fmt_num(kv['Tech'])}+ tech")
    if "FreeVaultSlot" in kv or "VaultSlot" in kv:
        parts.append("free vault slot")
    if "FreeCrew" in kv or "FreeBunk" in kv:
        parts.append("free bunk")
    if "Crew" in kv:
        parts.append(f"{fmt_num(kv['Crew'])}+ crew")
    if "Parts" in kv:
        pnames = [re.sub(r'.*"(?:cosmoteer\.)?([^"]+)".*', r"\1", p) for p in parse_list_items(kv["Parts"])]
        parts.append("part: " + ", ".join(pnames))
    if "Flags" in kv:
        fnames = [x.split(".")[-1] for x in parse_list_items(kv["Flags"])]
        parts.append("flag " + ", ".join(f"`{snake_case(f)}`" for f in fnames))
    if "NotFlags" in kv:
        fnames = [x.split(".")[-1] for x in parse_list_items(kv["NotFlags"])]
        parts.append("no flag " + ", ".join(f"`{snake_case(f)}`" for f in fnames))
    if "FlagAges" in kv:
        ages = re.findall(r"\((\w+\.\w+),\s*(\d+)\)", kv["FlagAges"])
        for fl, age in ages:
            parts.append(f"flag `{snake_case(fl.split('.')[-1])}` ({age}+ sectors)")
    return parts


def _parse_cost(expr: str) -> list[str]:
    if not expr or "{" not in expr:
        return []
    open_b = expr.find("{")
    kv = parse_initializer(expr[open_b : find_matching(expr, open_b) + 1])
    parts: list[str] = []
    if "Money" in kv:
        m = fmt_num(kv["Money"])
        if "MoneyPerHeat" in kv:
            parts.append(f"{m} + {fmt_num(kv['MoneyPerHeat'])}×heat money")
        else:
            parts.append(f"{m} money")
    if "Tech" in kv:
        parts.append(f"{fmt_num(kv['Tech'])} tech")
    if "Crew" in kv:
        parts.append(f"{fmt_num(kv['Crew'])} crew")
    if "Resources" in kv:
        parts.append(_format_resources(kv["Resources"]))
    if kv.get("OfferUnits") == "true":
        parts.append("offer crates")
    if kv.get("JoinDeal") == "true":
        parts.append("join price (or free)")
    return parts


def _format_resources(expr: str) -> str:
    items = parse_list_items(expr)
    out: list[str] = []
    for it in items:
        rm = re.search(r'Game\.Resource\("([^"]+)"\)', it)
        res = rm.group(1) if rm else "resource"
        open_b = it.find("{")
        if open_b >= 0:
            kv = parse_initializer(it[open_b : find_matching(it, open_b) + 1])
            amt = fmt_num(kv.get("Amount", ""))
            pt = fmt_num(kv.get("PerTier", ""))
            if amt and pt:
                out.append(f"{amt}+{pt}/tier {res}")
            elif amt:
                out.append(f"{amt} {res}")
            else:
                out.append(res)
        else:
            out.append(res)
    return ", ".join(out) if out else "resources"


def _parse_outcome_effects(kv: dict[str, str], page_ids: dict[str, str], mission_ids: dict[str, str]) -> list[str]:
    eff: list[str] = []
    if "Money" in kv:
        v = fmt_num(kv["Money"])
        eff.append(f"{v} money")
    if "MoneyTech" in kv:
        eff.append(f"{fmt_num(kv['MoneyTech'])}× tech value")
    if "Fame" in kv:
        v = fmt_num(kv["Fame"])
        eff.append(f"fame +{v}" if not v.startswith("-") else f"fame {v}")
    if "Heat" in kv:
        v = fmt_num(kv["Heat"])
        eff.append(f"heat +{v}" if not v.startswith("-") else f"heat {v}")
    if "Reputation" in kv:
        v = fmt_num(kv["Reputation"])
        eff.append(f"rep +{v}" if not v.startswith("-") else f"rep {v}")
    if "Tech" in kv:
        v = fmt_num(kv["Tech"])
        eff.append(f"tech +{v}" if not v.startswith("-") else f"tech {v}")
    if "Crew" in kv:
        v = fmt_num(kv["Crew"])
        eff.append(f"crew +{v}" if not v.startswith("-") else f"crew {v}")
    if "Resources" in kv:
        eff.append(_format_resources(kv["Resources"]))
    if "HullDamage" in kv:
        eff.append(f"hull damage {float(fmt_num(kv['HullDamage'])) * 100:g}%")
    if "BuyerPrice" in kv:
        eff.append(f"Buyer ×{fmt_num(kv['BuyerPrice'])}")
    if kv.get("ClearWanted") == "true":
        eff.append("clears wanted")
    if kv.get("UnlockOffer") == "true":
        eff.append("unlocks research")
    if kv.get("SellOffer") == "true":
        eff.append("sells research copy")
    if "Spawn" in kv:
        eff.append(f"spawn `{kv['Spawn'].split('.')[-1]}`")
    if "Mission" in kv:
        mvar = kv["Mission"].split(".")[-1]
        eff.append(f"mission `{mission_ids.get(mvar, mvar)}`")
    if "Next" in kv:
        nvar = kv["Next"].split(".")[-1]
        eff.append(f"→ `{page_ids.get(nvar, nvar)}`")
    if "SetFlags" in kv:
        for f in parse_list_items(kv["SetFlags"]):
            eff.append(f"set `{snake_case(f.split('.')[-1])}`")
    if "ClearFlags" in kv:
        for f in parse_list_items(kv["ClearFlags"]):
            eff.append(f"clear `{snake_case(f.split('.')[-1])}`")
    if "Effect" in kv:
        em = re.search(r'Game\.Effect\("([^"]+)"\)', kv["Effect"])
        if em and em.group(1) != "leave":
            eff.append(f"effect `{em.group(1)}`")
    return eff


def parse_page_def(
    var: str,
    hid: str,
    rel: str,
    arg: str,
    page_ids: dict[str, str],
    mission_ids: dict[str, str],
) -> PageInfo:
    open_b = arg.find("{")
    kv = parse_initializer(arg[open_b : find_matching(arg, open_b) + 1])
    trigger = kv.get("Trigger", "").removeprefix("EventTrigger.")
    category = kv.get("Category", "").removeprefix("EventCategory.")
    options: list[str] = []
    if "Options" in kv:
        for oitem in parse_list_items(kv["Options"]):
            lm = re.match(r"new\s*\(", oitem)
            label = ""
            search_from = 0
            if lm:
                cp = find_matching(oitem, lm.end() - 1)
                label = unquote_cs_string(oitem[lm.end() : cp])
                search_from = cp + 1
            oob = oitem.find("{", search_from)
            okv = parse_initializer(oitem[oob : find_matching(oitem, oob) + 1]) if oob >= 0 else {}
            bits: list[str] = []
            pay_kind = okv.get("Pay", "").removeprefix("PayKind.")
            if pay_kind:
                unit = fmt_num(okv.get("Unit", ""))
                if pay_kind == "Resource" and "Resource" in okv:
                    rm = re.search(r'Game\.Resource\("([^"]+)"\)', okv["Resource"])
                    rname = rm.group(1) if rm else "resource"
                    pt = fmt_num(okv.get("UnitPerTier", ""))
                    bits.append(f"{unit}+{pt}/tier {rname}" if pt else (f"{unit} {rname}" if unit else rname))
                elif unit:
                    bits.append(f"{unit} {pay_kind.lower()}")
                else:
                    bits.append(pay_kind.lower())
            if okv.get("Sure") == "true":
                bits.append("sure")
            if "Effect" in okv and "{" in okv["Effect"]:
                eob = okv["Effect"].find("{")
                ekv = parse_initializer(okv["Effect"][eob : find_matching(okv["Effect"], eob) + 1])
                bits.extend(_parse_outcome_effects(ekv, page_ids, mission_ids))
            if label:
                options.append(f"{label} ({', '.join(bits)})" if bits else label)
    choices: list[PageChoiceInfo] = []
    if "Choices" in kv:
        for citem in parse_list_items(kv["Choices"]):
            lm = re.match(r"new\s*\(", citem)
            label = ""
            search_from = 0
            if lm:
                cp = find_matching(citem, lm.end() - 1)
                label = unquote_cs_string(citem[lm.end() : cp])
                search_from = cp + 1
            ob = citem.find("{", search_from)
            ckv = parse_initializer(citem[ob : find_matching(citem, ob) + 1]) if ob >= 0 else {}
            outcomes: list[PageOutcomeInfo] = []
            if "Outcomes" in ckv:
                for oit in parse_list_items(ckv["Outcomes"]):
                    oob = oit.find("{")
                    okv = parse_initializer(oit[oob : find_matching(oit, oob) + 1]) if oob >= 0 else {}
                    outcomes.append(
                        PageOutcomeInfo(
                            weight=fmt_num(okv.get("Weight", "")),
                            weight_per_heat=fmt_num(okv.get("WeightPerHeat", "")),
                            weight_per_tech=fmt_num(okv.get("WeightPerTech", "")),
                            effects=_parse_outcome_effects(okv, page_ids, mission_ids),
                            next_var=okv.get("Next", "").split(".")[-1],
                            result_var=okv.get("Result", "").split(".")[-1],
                            mission_var=okv.get("Mission", "").split(".")[-1],
                        )
                    )
            choices.append(
                PageChoiceInfo(
                    label=label,
                    gamble=ckv.get("Gamble") == "true",
                    need=_parse_need(ckv.get("Need", "")),
                    cost=_parse_cost(ckv.get("Cost", "")),
                    need_points=fmt_num(ckv.get("NeedPoints", "")),
                    outcomes=outcomes,
                )
            )
    return PageInfo(
        id=hid,
        var=var,
        file=rel,
        title=unquote_cs_string(kv.get("Title", hid)),
        trigger=trigger,
        category=category,
        weight=fmt_num(kv.get("Weight", "")),
        weight_per_heat=fmt_num(kv.get("WeightPerHeat", "")),
        max_per_run=fmt_num(kv.get("MaxPerRun", "")),
        carrier=kv.get("Carrier", "").split(".")[-1],
        slot=kv.get("Slot", "").removeprefix("Slots."),
        hail_target=kv.get("HailTarget", "").removeprefix("HailTarget."),
        hail_line=unquote_cs_string(kv.get("HailLine", "")),
        callback_chance=fmt_num(kv.get("CallbackChance", "")),
        recalls=kv.get("Recalls", "").removeprefix("MemoryKind."),
        offer_kind=kv.get("Offer", "").removeprefix("OfferKind."),
        need=_parse_need(kv.get("Need", "")),
        options=options,
        choices=choices,
    )


def parse_all_events(root: Path) -> list[PageInfo]:
    pages: list[PageInfo] = []
    for p in sorted((root / "mod/content/Events").glob("*.cs")):
        raw = p.read_text(encoding="utf-8")
        story_m = re.search(r"class\s+(\w+)\s*:\s*Story", raw)
        if not story_m:
            continue
        handles = parse_story_handles(raw, story_m.group(1))
        page_ids = {v: hid for v, (k, hid) in handles.items() if k == "Page"}
        mission_ids = {v: hid for v, (k, hid) in handles.items() if k == "Mission"}
        rel = str(p.relative_to(root))
        for var, arg in find_is_calls(raw):
            if var in page_ids and arg.startswith("new"):
                pages.append(parse_page_def(var, page_ids[var], rel, arg, page_ids, mission_ids))
    return pages


def _format_choice_summary(c: PageChoiceInfo) -> str:
    head = c.label.rstrip(".")
    tags: list[str] = []
    if c.cost:
        tags.append("cost: " + ", ".join(c.cost))
    if c.need:
        tags.append("need: " + ", ".join(c.need))
    if c.need_points:
        tags.append(f"options ≥{c.need_points}")
    if c.gamble:
        tags.append("gamble")
    prefix = f"**{head}**" + (f" ({'; '.join(tags)})" if tags else "")
    if not c.outcomes:
        return prefix
    if len(c.outcomes) == 1:
        eff = ", ".join(c.outcomes[0].effects) or "nothing"
        return f"{prefix}: {eff}"
    # Multiple outcomes: show weights
    total_w = 0.0
    all_plain = True
    for o in c.outcomes:
        if o.weight_per_heat or o.weight_per_tech or not o.weight:
            all_plain = False
        else:
            total_w += float(o.weight)
    out_parts: list[str] = []
    for o in c.outcomes:
        eff = ", ".join(o.effects) or "nothing"
        if all_plain and total_w > 0:
            pct = float(o.weight) * 100.0 / total_w
            w_str = f"{pct:g}%"
        else:
            w_bits = [o.weight or "1"]
            if o.weight_per_heat:
                sign = "+" if not o.weight_per_heat.startswith("-") else ""
                w_bits.append(f"{sign}{o.weight_per_heat}×heat")
            if o.weight_per_tech:
                sign = "+" if not o.weight_per_tech.startswith("-") else ""
                w_bits.append(f"{sign}{o.weight_per_tech}×tech")
            w_str = f"w {' '.join(w_bits)}"
        out_parts.append(f"{w_str}: {eff}")
    return f"{prefix}: " + " / ".join(out_parts)


def generate_events_catalog(pages: list[PageInfo]) -> str:
    by_trigger: dict[str, list[PageInfo]] = defaultdict(list)
    for p in pages:
        grp = p.trigger if p.trigger in TRIGGER_ORDER else "Follow-up and scripted"
        by_trigger[grp].append(p)

    blocks: list[str] = []
    for grp in TRIGGER_ORDER:
        items = sorted(by_trigger.get(grp, []), key=lambda p: (p.title, p.id))
        if not items:
            continue
        lines = [
            f"### {grp} ({len(items)})",
            "",
            "| Event | Meta & conditions | Choices and outcomes |",
            "|---|---|---|",
        ]
        for p in items:
            meta: list[str] = []
            if p.category:
                meta.append(p.category)
            if p.callback_chance:
                meta.append(f"{float(p.callback_chance) * 100:g}% chance")
            if p.recalls:
                meta.append(f"recalls `{p.recalls}`")
            if p.weight:
                w = f"w {p.weight}"
                if p.weight_per_heat:
                    w += f"+{p.weight_per_heat}×heat"
                meta.append(w)
            if p.max_per_run == "0":
                meta.append("no run limit")
            elif p.max_per_run and p.max_per_run != "1":
                meta.append(f"max {p.max_per_run}/run")
            if p.carrier:
                meta.append(f"carrier `{p.carrier}`")
            if p.hail_target:
                meta.append(f"hail {p.hail_target.lower()}")
            if p.slot:
                meta.append(f"slot `{p.slot}`")
            if p.offer_kind:
                meta.append(p.offer_kind)
            meta.extend(p.need)
            if p.options:
                meta.append("options: " + ", ".join(p.options))
            meta_str = "; ".join(meta) or "—"
            choices_str = "<br>".join(md_cell(_format_choice_summary(c)) for c in p.choices) or "—"
            lines.append(f"| **{md_cell(p.title)}**<br>`{p.id}` | {md_cell(meta_str)} | {choices_str} |")
        blocks.append("\n".join(lines))
    return "\n\n".join(blocks)


def parse_all_chains(root: Path) -> list[ChainInfo]:
    chains: list[ChainInfo] = []
    for p in sorted((root / "mod/content/Chains").glob("*.cs")):
        if p.name == "StageMissions.cs":
            continue
        raw = p.read_text(encoding="utf-8")
        story_m = re.search(r"class\s+(\w+)\s*:\s*Story", raw)
        if not story_m:
            continue
        handles = parse_story_handles(raw, story_m.group(1))
        page_ids = {v: hid for v, (k, hid) in handles.items() if k == "Page"}
        stage_ids = {v: hid for v, (k, hid) in handles.items() if k == "Stage"}
        result_ids = {v: hid for v, (k, hid) in handles.items() if k == "PageResult"}
        chain_ids = {v: hid for v, (k, hid) in handles.items() if k == "Chain"}
        rel = str(p.relative_to(root))

        pages: dict[str, PageInfo] = {}
        stages: dict[str, StageInfo] = {}
        chain_kv: dict[str, str] = {}
        chain_id = ""

        for var, arg in find_is_calls(raw):
            if not arg.startswith("new"):
                continue
            if var in page_ids:
                pages[var] = parse_page_def(var, page_ids[var], rel, arg, page_ids, {})
            elif var in stage_ids:
                open_b = arg.find("{")
                kv = parse_initializer(arg[open_b : find_matching(arg, open_b) + 1])
                rows: list[StageRowInfo] = []
                for rit in parse_list_items(kv.get("Rows", "")):
                    rob = rit.find("{")
                    rkv = parse_initializer(rit[rob : find_matching(rit, rob) + 1]) if rob >= 0 else {}
                    on_val = ""
                    if "On" in rkv:
                        on_val = rkv["On"].split(".")[-1].lower()
                    elif "OnPage" in rkv:
                        rv = rkv["OnPage"].split(".")[-1]
                        on_val = result_ids.get(rv, rv).split(".")[-1]
                    effs: list[str] = []
                    if "Effects" in rkv and "{" in rkv["Effects"]:
                        eob = rkv["Effects"].find("{")
                        ekv = parse_initializer(rkv["Effects"][eob : find_matching(rkv["Effects"], eob) + 1])
                        effs = _parse_outcome_effects(ekv, page_ids, {})
                    rep = fmt_num(rkv.get("Reputation", ""))
                    if rep:
                        effs.append(f"rep +{rep}" if not rep.startswith("-") else f"rep {rep}")
                    sflags = [snake_case(f.split(".")[-1]) for f in parse_list_items(rkv.get("SetFlags", ""))]
                    cflags = [snake_case(f.split(".")[-1]) for f in parse_list_items(rkv.get("ClearFlags", ""))]
                    rows.append(
                        StageRowInfo(
                            on=on_val or "any",
                            next_var=rkv.get("Next", "").split(".")[-1],
                            effects=effs,
                            set_flags=sflags,
                            clear_flags=cflags,
                            reputation=rep,
                        )
                    )
                stages[var] = StageInfo(
                    id=stage_ids[var],
                    var=var,
                    mission=kv.get("Mission", "").split(".")[-1],
                    page=kv.get("Page", "").split(".")[-1],
                    title=unquote_cs_string(kv.get("Title", "")),
                    where=kv.get("Where", "").removeprefix("StageWhere."),
                    after_sectors=fmt_num(kv.get("AfterSectors", "")),
                    terms=format_terms(kv.get("Terms", "")) if "Terms" in kv else "",
                    rows=rows,
                )
            elif var in chain_ids:
                open_b = arg.find("{")
                chain_kv = parse_initializer(arg[open_b : find_matching(arg, open_b) + 1])
                chain_id = chain_ids[var]

        if not chain_id:
            continue
        stations = [STATION_LABELS.get(s.strip(), s.strip()) for s in parse_list_items(chain_kv.get("Stations", ""))]
        stage_vars = [s.strip() for s in parse_list_items(chain_kv.get("Stages", ""))]
        chains.append(
            ChainInfo(
                id=chain_id,
                file=rel,
                title=unquote_cs_string(chain_kv.get("Title", chain_id)),
                stations=stations or ["any station"],
                min_sector=fmt_num(chain_kv.get("MinSector", "")),
                max_sector=fmt_num(chain_kv.get("MaxSector", "")),
                weight=fmt_num(chain_kv.get("Weight", "")),
                stage_vars=stage_vars,
                stages=stages,
                pages=pages,
                page_results=result_ids,
            )
        )
    return sorted(chains, key=lambda c: c.title)


def _mermaid_safe(text: str) -> str:
    return text.replace('"', "'").replace("[", "(").replace("]", ")").replace("\n", " ").strip()


def generate_chains_catalog(chains: list[ChainInfo]) -> str:
    blocks: list[str] = []
    for ch in chains:
        meta = [", ".join(ch.stations)]
        if ch.min_sector or ch.max_sector:
            lo = ch.min_sector or "1"
            hi = ch.max_sector or "end"
            meta.append(f"sectors {lo}–{hi}")
        if ch.weight:
            meta.append(f"weight {ch.weight}")
        first_stage = ch.stages.get(ch.stage_vars[0]) if ch.stage_vars else None
        if first_stage and first_stage.terms:
            meta.append(f"terms: {first_stage.terms}")

        lines = [
            f"### {ch.title} (`{ch.id}`)",
            "",
            f"Stations: {'; '.join(meta)}. Source: `{ch.file}`.",
            "",
            "```mermaid",
            "graph LR",
        ]
        # Build page outcome effects map by result short name so edges show page effects too
        page_result_effects: dict[tuple[str, str], list[str]] = {}
        for pvar, page in ch.pages.items():
            for c in page.choices:
                for o in c.outcomes:
                    if o.result_var:
                        short = ch.page_results.get(o.result_var, o.result_var).split(".")[-1]
                        bits = []
                        if c.cost:
                            bits.append("cost " + ", ".join(c.cost))
                        bits.extend(o.effects)
                        if bits:
                            page_result_effects.setdefault((pvar, short), []).extend(bits)

        # Node labels
        node_ids: dict[str, str] = {}
        for idx, svar in enumerate(ch.stage_vars):
            st = ch.stages.get(svar)
            if not st:
                continue
            nid = st.id.split(".")[-1]
            node_ids[svar] = nid
            when_prefix = ""
            if st.where == "Arrival":
                when_prefix = f"Arrival +{st.after_sectors or '0'}: "
            elif st.where == "Return":
                when_prefix = "Return: "
            if st.mission:
                label = _mermaid_safe(f"{when_prefix}{st.title or st.mission} ({st.mission})")
                lines.append(f'  {nid}["{label}"]')
            elif st.page and st.page in ch.pages:
                ptitle = ch.pages[st.page].title
                # Trim repeated "<Chain Title>: " prefix for compact graph nodes
                short_title = ptitle.split(": ", 1)[1] if ": " in ptitle else ptitle
                label = _mermaid_safe(f"{when_prefix}{short_title}")
                lines.append(f'  {nid}("{label}")')

        # Edges
        end_n = 0
        for svar in ch.stage_vars:
            st = ch.stages.get(svar)
            if not st:
                continue
            src = node_ids[svar]
            for row in st.rows:
                edge_effs: list[str] = []
                if st.page:
                    # Deduplicate while preserving order
                    for e in page_result_effects.get((st.page, row.on), []):
                        if e not in edge_effs:
                            edge_effs.append(e)
                for e in row.effects:
                    if e not in edge_effs:
                        edge_effs.append(e)
                label = row.on
                if edge_effs:
                    label += ": " + ", ".join(edge_effs)
                label = _mermaid_safe(label)
                if row.next_var and row.next_var in node_ids:
                    dst = node_ids[row.next_var]
                    lines.append(f'  {src} -->|"{label}"| {dst}')
                else:
                    end_n += 1
                    lines.append(f'  {src} -->|"{label}"| END{end_n}[END]')
        lines.append("```")
        blocks.append("\n".join(lines))
    return "\n\n".join(blocks)


def generate_stage_missions(missions: list[MissionInfo], root: Path) -> str:
    stage_ms = [m for m in missions if m.offer_kind == "stage"]
    # Grab per-mission summaries from StageMissions.cs comments where available
    raw = (root / "mod/content/Chains/StageMissions.cs").read_text(encoding="utf-8")
    lines_src = raw.splitlines()
    # Map each mission var to its nearest enclosing method or preceding comment
    per_var_doc: dict[str, str] = {}
    for m in stage_ms:
        for idx, line in enumerate(lines_src):
            if re.search(rf"\b{re.escape(m.var)}\.Is\(", line):
                # Walk up to comment or method summary
                doc_lines: list[str] = []
                j = idx - 1
                while j >= 0 and lines_src[j].strip().startswith("//"):
                    doc_lines.append(lines_src[j].strip())
                    j -= 1
                if doc_lines:
                    doc_lines.reverse()
                    per_var_doc[m.var] = clean_xml_doc(doc_lines)
                break

    lines = [
        "| Mission (`StageMissions`) | ID | Pay | Notes |",
        "|---|---|---|---|",
    ]
    for m in stage_ms:
        note = per_var_doc.get(m.var, "") or m.text or "—"
        lines.append(f"| `{m.var}` | `{m.id}` | {md_cell(m.pay)} | {md_cell(note)} |")
    return "\n".join(lines)


# ---------------------------------------------------------------------------
# Marker replacement & CLI
# ---------------------------------------------------------------------------


def replace_block(text: str, name: str, content: str) -> str:
    begin = BEGIN_FMT.format(name=name)
    end = END_FMT.format(name=name)
    pat = MARKER_RE_CACHE.get(name)
    if pat is None:
        pat = re.compile(re.escape(begin) + r".*?" + re.escape(end), re.DOTALL)
        MARKER_RE_CACHE[name] = pat
    if not pat.search(text):
        raise ValueError(f"missing marker block {begin!r} .. {end!r}")
    replacement = f"{begin}\n{content}\n{end}"
    return pat.sub(lambda _: replacement, text, count=1)


def compute_all_sections(root: Path) -> dict[Path, dict[str, str]]:
    timing = parse_tunable_timing(root)
    sections, classes = parse_tunables(root)
    tunables_lookup = build_tunables_lookup(sections, classes, timing)
    missions = parse_all_missions(root, tunables_lookup)
    events = parse_all_events(root)
    chains = parse_all_chains(root)

    return {
        Path("TUNABLES.md"): {
            "tunables-timing": generate_tunables_timing(sections, classes, timing),
            "tunables-defaults": generate_tunables_defaults(sections, classes, timing),
        },
        Path("TELEMETRY.md"): {
            "telemetry-tunables": generate_telemetry_tunables(classes, timing),
        },
        Path("MISSIONS.md"): {
            "missions-catalog": generate_missions_catalog(missions),
        },
        Path("WORLDS.md"): {
            "worlds-archetypes": parse_worlds_archetypes(root, classes, missions),
            "worlds-missions": generate_worlds_missions(missions),
        },
        Path("CHAINS.md"): {
            "chains-catalog": generate_chains_catalog(chains),
            "chains-stage-missions": generate_stage_missions(missions, root),
        },
        Path("EVENTS.md"): {
            "events-catalog": generate_events_catalog(events),
        },
    }


def run(root: Path = Path("."), check: bool = False) -> int:
    updates = compute_all_sections(root)
    stale: list[str] = []
    changed: list[str] = []
    for rel, blocks in updates.items():
        full = root / rel
        if not full.exists():
            stale.append(f"{rel}: file does not exist")
            continue
        original = full.read_text(encoding="utf-8")
        updated = original
        for name, content in blocks.items():
            try:
                updated = replace_block(updated, name, content)
            except ValueError as e:
                stale.append(f"{rel}: {e}")
                break
        if updated != original:
            if check:
                stale.append(f"{rel}: generated catalog is out of date")
            else:
                full.write_text(updated, encoding="utf-8")
                changed.append(str(rel))
    if check:
        if stale:
            for s in stale:
                print(f"gen-catalog-docs: {s}")
            print("gen-catalog-docs: Fix: run python3 tools/gen-catalog-docs.py")
            return 1
        print(f"gen-catalog-docs: OK ({len(updates)} docs up to date)")
        return 0
    if changed:
        print("gen-catalog-docs: updated " + ", ".join(changed))
    else:
        print("gen-catalog-docs: all docs already up to date")
    return 0


def main(argv: list[str]) -> int:
    check = "--check" in argv
    root = Path(".")
    if "--root" in argv:
        idx = argv.index("--root")
        root = Path(argv[idx + 1])
    return run(root=root, check=check)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
