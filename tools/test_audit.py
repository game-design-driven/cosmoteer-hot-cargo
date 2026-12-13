"""Static audit of spec citations and state shared by autotest steps. Run from the repo root."""

import argparse
import json
import re
from pathlib import Path

if __package__:
    from . import spec_refs
else:
    import spec_refs

# Script comments also use ASCII hyphens for ranges.
ID = r"(?:S\d+-\d+|\d+)"
ITEM = rf"{ID}(?:\s*(?:to|–|-)\s*{ID})?"
CITATION = re.compile(
    rf"\b(specs?|requirements?|req\.)\s+({ITEM}(?:\s*(?:,\s*(?:and\s+)?|and|or)\s*{ITEM})*)(?!\w|[.]\d)",
    re.IGNORECASE,
)
RANGE = re.compile(rf"({ID})(?:\s*(?:to|–|-)\s*({ID}))?", re.IGNORECASE)


def key(token):
    section, _, number = token.rpartition("-")
    return section, int(number)


def catalog(root, errors):
    requirements = {}
    sections = set()
    for path in sorted((root / "spec").glob("*.md")):
        prefix = path.name.partition("-")[0]
        if prefix.isdigit():
            sections.add(str(int(prefix)))
        for line, raw in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
            if match := spec_refs.LEGACY_DEF.match(raw) or spec_refs.PREFIXED_DEF.match(raw):
                token = match[1].upper()
                location = f"{path.relative_to(root)}:{line}"
                if token in requirements:
                    errors.append(
                        f"Duplicate {token} at {requirements[token]['source']} and {location}"
                    )
                requirements[token] = {"source": location, "references": []}
    if not requirements:
        errors.append("No requirement definitions in spec/*.md")
    return requirements, sections


def cite(comment, site, case, requirements, sections, warnings):
    for phrase in CITATION.finditer(comment):
        for first, last in RANGE.findall(phrase[2].upper()):
            if last:
                section, low = key(first)
                other, high = key(last)
                if section != other or low >= high:
                    warnings.append(f"{site} unclear range {first} to {last}")
                    continue
                if first not in requirements or last not in requirements:
                    warnings.append(f"{site} incomplete range {first} to {last}")
                tokens = [
                    t
                    for t in requirements
                    if key(t)[0] == section and low <= key(t)[1] <= high
                ]
            else:
                tokens = [first]
            for token in tokens:
                if token not in requirements:
                    if token not in sections:
                        warnings.append(f"{site} unknown citation {token}")
                    continue
                scope = case["scope"]
                if (
                    not last
                    and token in sections
                    and phrase[1].lower().startswith("spec")
                ):
                    scope = "ambiguous section or requirement"
                requirements[token]["references"].append(
                    {
                        "case": case["name"],
                        "site": site,
                        "scope": scope,
                        "citation": phrase[0],
                    }
                )


def unwrap(words):
    conditional = bool(words and words[0].startswith("@"))
    if conditional:
        words = words[1:]
    if words and words[0] in ("on", "as"):
        words = words[2:]
    if words and words[0] == "mp":
        words = words[1:]
    return conditional, words


def risks(steps):
    """Compare observations within one script. A failure skips the rest of its step."""
    previous = {}
    saves = {}
    for step in steps:
        current = {}
        for line, code in step["commands"]:
            conditional, words = unwrap(code.split())
            if not words:
                continue
            verb = words[0]
            if not conditional and verb in ("newgame", "mpstart", "mprestart"):
                previous.clear()
                current.clear()
            evidence = {"case": step["name"], "line": line, "command": code}
            if len(words) > 1 and verb in ("expect", "waitfor"):
                field = words[1]
                if field in previous and field not in current:
                    yield {
                        "reason": f"both steps check {field}",
                        "before": previous[field],
                        "after": evidence,
                    }
                current[field] = evidence
            if len(words) > 1 and verb == "save":
                saves[words[1]] = evidence
            if len(words) > 1 and verb == "load":
                saved = saves.get(words[1])
                if saved and saved["case"] != step["name"]:
                    yield {
                        "reason": "loads an earlier step's save",
                        "before": saved,
                        "after": evidence,
                    }
            if (
                previous.get(None)
                and None not in current
                and verb not in ("end", "quit", "mp_sync", "wait")
            ):
                yield {
                    "reason": "same session without a fresh start",
                    "before": previous[None],
                    "after": evidence,
                }
            if verb not in ("end", "quit", "mp_sync", "wait"):
                current[None] = evidence
        previous.update(current)


def script(path, root, requirements, sections, warnings, errors):
    source = str(path.relative_to(root))
    multiplayer = path.parent.name == "autotest-mp"
    lines = path.read_text(encoding="utf-8-sig").splitlines()
    stepped = any(raw.partition("#")[0].strip().startswith("step ") for raw in lines)
    cases = []
    names = set()

    def start(name, line, scope):
        case = {
            "name": name,
            "line": line,
            "scope": scope,
            "checks": [],
            "commands": [],
        }
        cases.append(case)
        return case

    case = start(source, 1, "session" if stepped or multiplayer else "case")
    for line, raw in enumerate(lines, 1):
        code, _, comment = raw.partition("#")
        code = code.strip()
        site = f"{source}:{line}"
        if code.startswith("step "):
            name = code[5:].strip()
            if name in names:
                errors.append(f"{site} duplicate step {name} in one script")
            names.add(name)
            case = start(f"{source}#{name}", line, "case")
        elif code and not code.startswith("client:"):
            case["commands"].append((line, code))
            _, words = unwrap(code.split())
            if words and (
                words[0].startswith("expect") or words[0] in ("waitfor", "telecount")
            ):
                case["checks"].append((line, code))
        cite(comment, site, case, requirements, sections, warnings)
    findings = list(risks(c for c in cases if c["scope"] == "case"))
    for case in cases:
        del case["commands"]
    return cases, findings


def audit(root):
    errors, warnings, cases, findings = [], [], [], []
    requirements, sections = catalog(root, errors)
    counts = {}
    for folder in ("autotest", "autotest-mp"):
        paths = sorted((root / "tests" / folder).glob("*.txt"))
        if folder == "autotest-mp":
            paths = [p for p in paths if p.name != "client.txt"]
        counts[folder] = len(paths)
        if not paths:
            errors.append(f"No scripts in tests/{folder}")
        for path in paths:
            entries, risks_found = script(
                path, root, requirements, sections, warnings, errors
            )
            cases.extend(entries)
            findings.extend(risks_found)
    gaps = [
        token
        for token, entry in requirements.items()
        if not any(ref["scope"] == "case" for ref in entry["references"])
    ]
    cited = {
        ref["case"]
        for entry in requirements.values()
        for ref in entry["references"]
        if ref["scope"] == "case"
    }
    uncited = [
        case["name"]
        for case in cases
        if case["scope"] == "case" and case["name"] not in cited
    ]
    return {
        "scope": "Static citations only. Gaps lack a clear case citation. Checks do not prove coverage or execution.",
        "uncited_cases": uncited,
        "scripts": counts,
        "requirements": requirements,
        "cases": cases,
        "gaps": gaps,
        "risks": findings,
        "warnings": warnings,
        "errors": errors,
    }


def report(data):
    print(data["scope"])
    print(data["scripts"], len(data["requirements"]), "requirements")
    checks = {c["name"]: c["checks"] for c in data["cases"] if c["scope"] == "case"}
    print(
        len(checks),
        "cases,",
        len(data["gaps"]),
        "requirements without a clear case citation",
    )
    for token, entry in data["requirements"].items():
        print(token, entry["source"], "GAP" if token in data["gaps"] else "")
        for ref in entry["references"]:
            print(" ", ref["scope"], ref["case"], ref["site"], ref["citation"])
    print("Cases without clear citations", len(data["uncited_cases"]))
    for name in data["uncited_cases"]:
        print(" ", name)
    print(
        "Cases without recognized checks",
        [name for name, lines in checks.items() if not lines],
    )
    print(
        len(data["risks"]), "possible dependencies. Review intentional continuity too."
    )
    for risk in data["risks"]:
        print(risk["reason"])
        for item in (risk["before"], risk["after"]):
            print(f"  {item['case']} line {item['line']}  {item['command']}")
    for level in ("warnings", "errors"):
        for message in data[level]:
            print(level, message)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--json",
        action="store_true",
        help="include every recognized check and its line",
    )
    args = parser.parse_args()
    data = audit(Path("."))
    if args.json:
        print(json.dumps(data, indent=2))
    else:
        report(data)
    return int(bool(data["errors"]))


if __name__ == "__main__":
    raise SystemExit(main())
