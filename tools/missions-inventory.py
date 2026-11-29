"""Mission inventory (spec 76): every mission, event, chain stage and primitive, derived from mod/**/*.rules and src/HotCargo.

Nothing in this file names a mission, an event or an objective. Each list comes from the data:
- rules types: every `[SerialDerivedType(TypeName = "...")]` class in the C# code, with its base class;
- missions: every rules block with `Type = Mission`, its metatype and its objective tree;
- missions made in code: every `new Mission(` call;
- events and pages: every entry of a top-level `Events` list, with the fields that it sets;
- chains: every entry of a top-level `Chains` list, with its stages;
- C# outcome effects: every `Effects.Add("...")` call;
- test commands: every `Autotest.Commands["..."]` key, by area folder.

Usage: uv run --no-project tools/missions-inventory.py [--json]
"""

import json
import sys
from collections import Counter, defaultdict
from pathlib import Path

ROOT = Path(__file__).parents[1]
MOD = ROOT / "mod"
SRC = ROOT / "src/HotCargo"
PUNCT = "{}[]=;,:"


# ---- A small reader for the Halfling object text format: objects, lists, values. Enough for keys, types and IDs.


def tokens(text: str):
    i, n = 0, len(text)
    while i < n:
        c = text[i]
        if c.isspace():
            i += 1
        elif text.startswith("//", i):
            j = text.find("\n", i)
            i = n if j < 0 else j
        elif text.startswith("/*", i):
            j = text.find("*/", i)
            if j < 0:
                raise ValueError("comment without end")
            i = j + 2
        elif c == '"':
            j = i + 1
            while j < n and text[j] != '"':
                j += 2 if text[j] == "\\" else 1
            yield ("str", text[i + 1 : j])
            i = j + 1
        elif c in PUNCT:
            yield ("p", c)
            i += 1
        else:
            j = i
            while j < n and not text[j].isspace() and text[j] not in PUNCT and not text.startswith("//", j):
                j += 1
            yield ("word", text[i:j])
            i = j


class Obj(list):
    """An object: (key, value) pairs in file order. Keys can repeat. base: the inherited object, after resolve()."""

    base = None

    def get(self, key, default=None):
        own = next((v for k, v in self if k == key), None)
        if own is not None:
            return own
        return self.base.get(key, default) if isinstance(self.base, Obj) else default


class Reader:
    def __init__(self, text: str, where: str):
        self.t = list(tokens(text))
        self.i = 0
        self.where = where

    def peek(self):
        return self.t[self.i] if self.i < len(self.t) else ("eof", "")

    def take(self):
        tok = self.peek()
        self.i += 1
        return tok

    def body(self, end: str | None) -> Obj:
        obj = Obj()
        while True:
            kind, val = self.peek()
            if kind == "eof":
                if end is not None:
                    raise ValueError(f"{self.where}: missing '{end}'")
                return obj
            if (kind, val) == ("p", end):
                self.take()
                return obj
            if (kind, val) in (("p", ";"), ("p", ",")):
                self.take()
                continue
            if kind == "p" and val == "{":
                # An unnamed object inside an object body (rare): keep it under the key "".
                obj.append(("", self.value()))
                continue
            self.take()
            key = val
            if self.peek() == ("p", "="):
                self.take()
            obj.append((key, self.value()))

    def value(self):
        kind, val = self.take()
        if (kind, val) == ("p", ":"):
            # Inheritance: ": <base> { own fields }". Keep the base reference; resolve() merges same-file bases.
            base = self.value()
            own = self.value() if self.peek() in (("p", "{"), ("p", "[")) else Obj()
            if isinstance(own, Obj):
                own.base = base
            return own
        if (kind, val) == ("p", "{"):
            return self.body("}")
        if (kind, val) == ("p", "["):
            items = []
            while True:
                if self.peek() == ("p", "]"):
                    self.take()
                    return items
                if self.peek() in (("p", ","), ("p", ";")):
                    self.take()
                    continue
                if self.peek()[0] == "eof":
                    raise ValueError(f"{self.where}: missing ']'")
                items.append(self.value())
        if kind in ("word", "str"):
            return val
        raise ValueError(f"{self.where}: unexpected '{val}'")


def read_rules(path: Path) -> Obj:
    doc = Reader(path.read_text(encoding="utf-8-sig"), str(path.relative_to(ROOT))).body(None)
    for _, o in list(walk(doc)):
        if isinstance(o.base, str):
            o.base = lookup(doc, o.base)
    return doc


def lookup(doc: Obj, ref: str):
    """A same-file reference (~/A/B or &~/A/B), else the reference text: other files stay unresolved."""
    ref = ref.removeprefix("&")
    if not ref.startswith("~/"):
        return ref
    node = doc
    for part in ref[2:].split("/"):
        node = node.get(part) if isinstance(node, Obj) else None
        if node is None:
            return ref
    return node


def walk(value, path=()):
    """Every object in a value, with its key path."""
    if isinstance(value, Obj):
        yield path, value
        for k, v in value:
            yield from walk(v, path + (k,))
    elif isinstance(value, list):
        for i, v in enumerate(value):
            yield from walk(v, path + (str(i),))


# ---- C# sources


def cs_files():
    return sorted(SRC.rglob("*.cs"))


def area_of(path: Path) -> str:
    return path.relative_to(SRC).parts[0]


def rules_types():
    """Every class with a SerialDerivedType name, with its base class (the text after ':' on its class line)."""
    out = []
    for f in cs_files():
        lines = f.read_text(encoding="utf-8").splitlines()
        for i, line in enumerate(lines):
            at = line.find('SerialDerivedType(TypeName = "')
            if at < 0:
                continue
            name = line[at + len('SerialDerivedType(TypeName = "') :].split('"', 1)[0]
            cls = next(l for l in lines[i + 1 : i + 6] if " class " in l)
            head = cls.split(" class ", 1)[1]
            cname = head.split(":", 1)[0].strip().split("(")[0]
            base = head.split(":", 1)[1].split(",")[0].strip() if ":" in head else ""
            out.append({"type": name, "class": cname, "base": base, "file": str(f.relative_to(ROOT)), "area": area_of(f)})
    return out


def calls(marker: str, end: str = '"'):
    """Every string literal that follows marker in the C# code, with its file."""
    out = []
    for f in cs_files():
        text = f.read_text(encoding="utf-8")
        start = 0
        while (at := text.find(marker, start)) >= 0:
            start = at + len(marker)
            out.append({"name": text[start:].split(end, 1)[0], "file": str(f.relative_to(ROOT)), "area": area_of(f)})
    return out


def code_missions():
    out = []
    for f in cs_files():
        for n, line in enumerate(f.read_text(encoding="utf-8").splitlines(), 1):
            if "new Mission(" in line:
                out.append({"file": f"{f.relative_to(ROOT)}:{n}", "area": area_of(f)})
    return out


# ---- Rules content


def objective_tree(value) -> str:
    """A compact view of an objective spawner list: Sequential[AnyOrder[HotCargoEscort, ProtectShips], ReceiveRewards]."""
    if isinstance(value, Obj):
        t = value.get("Type", "?")
    elif isinstance(value, list):
        return ", ".join(objective_tree(v) for v in value)
    else:
        return str(value)
    subs = value.get("SubObjectives")
    return f"{t}[{objective_tree(subs)}]" if subs else t


def nested_types(obj: Obj, key: str, doc: Obj) -> list[str]:
    value = obj.get(key, [])
    if isinstance(value, str):
        value = lookup(doc, value)
    found = []
    for _, o in walk(value):
        if o.get("Type") is not None:
            found.append(o.get("Type"))
    return found


def missions(files):
    out = []
    for path, doc in files:
        for keys, o in walk(doc):
            if o.get("Type") != "Mission":
                continue
            out.append(
                {
                    "file": str(path.relative_to(ROOT)),
                    "at": "/".join(k for k in keys if not k.isdigit()) or "(top)",
                    "metatype": o.get("Metatype", ""),
                    "objectives": objective_tree(o.get("Objectives", [])),
                    "rewards": nested_types(o, "Rewards", doc),
                    "spawners": sorted({t for t in nested_types(o, "SubSpawners", doc)}),
                }
            )
    return out


def top_list(files, name):
    for path, doc in files:
        for k, v in doc:
            if k == name and isinstance(v, list):
                for e in v:
                    yield path, e


def set_fields(value, prefix=""):
    """The field paths that an event sets, as Choices.Outcomes.Money, without list indexes."""
    if isinstance(value, Obj):
        for k, v in value:
            p = f"{prefix}.{k}" if prefix else k
            if isinstance(v, (Obj, list)) and k not in ("Resources", "Parts", "Flags", "NotFlags", "SetFlags", "ClearFlags"):
                yield from set_fields(v, p)
            else:
                yield p
    elif isinstance(value, list):
        for v in value:
            yield from set_fields(v, prefix)


def events(files):
    out = []
    for path, e in top_list(files, "Events"):
        outcomes = [o for _, o in walk(e) if o.get("Weight") is not None or o.get("Text") is not None]
        out.append(
            {
                "id": e.get("ID", ""),
                "file": str(path.relative_to(ROOT)),
                "trigger": e.get("Trigger", "None"),
                "carrier": e.get("Carrier", ""),
                "hail": e.get("HailTarget", ""),
                "fields": sorted(set(set_fields(e))),
                "effects": sorted({o.get("Effect") for o in outcomes if isinstance(o.get("Effect"), str)}),
                "spawns": sorted({o.get("Spawn") for o in outcomes if o.get("Spawn")}),
                "next": sorted({o.get("Next") for o in outcomes if o.get("Next")}),
                "results": sorted({o.get("ChainResult") for o in outcomes if o.get("ChainResult")}),
            }
        )
    return out


def chains(files):
    out = []
    for path, c in top_list(files, "Chains"):
        stages = [
            {
                "id": s.get("ID", ""),
                "mission": s.get("Mission", ""),
                "page": s.get("Page", ""),
                "where": s.get("Where", "Station"),
                "results": [r.get("On") for r in s.get("Results", [])],
            }
            for s in c.get("Stages", [])
        ]
        out.append({"id": c.get("ID", ""), "file": str(path.relative_to(ROOT)), "stages": stages})
    return out


def main():
    files = []
    for p in sorted(MOD.rglob("*.rules")):
        if p.name.startswith("strings."):
            continue
        try:
            files.append((p, read_rules(p)))
        except ValueError as ex:
            sys.exit(f"cannot read {ex}")
    inv = {
        "rules_types": rules_types(),
        "missions": missions(files),
        "code_missions": code_missions(),
        "events": events(files),
        "chains": chains(files),
        "effects": calls('Effects.Add("'),
        "commands": calls('Autotest.Commands["'),
    }
    if "--json" in sys.argv:
        print(json.dumps(inv, indent=1))
        return
    print_markdown(inv)


def print_markdown(inv):
    by_base = defaultdict(list)
    for t in inv["rules_types"]:
        by_base[t["base"]].append(t)
    print("## Rules types by base class\n")
    for base in sorted(by_base):
        print(f"- **{base}** ({len(by_base[base])}): " + ", ".join(f"`{t['type']}` ({t['area']})" for t in by_base[base]))
    used = Counter()
    for m in inv["missions"]:
        for name in m["objectives"].replace("[", ",").replace("]", ",").split(","):
            if name.strip():
                used[name.strip()] += 1
    print("\n## Objective types used in mission rules\n")
    for name, n in used.most_common():
        print(f"- `{name}`: {n}")
    print(f"\n## Missions in rules ({len(inv['missions'])})\n")
    print("| File | Block | Metatype | Objectives | Rewards |")
    print("|---|---|---|---|---|")
    for m in inv["missions"]:
        print(f"| {m['file']} | {m['at']} | {m['metatype']} | {m['objectives']} | {', '.join(m['rewards'])} |")
    print(f"\n## Missions made in code ({len(inv['code_missions'])})\n")
    for m in inv["code_missions"]:
        print(f"- {m['file']} ({m['area']})")
    evs = inv["events"]
    print(f"\n## Events and pages ({len(evs)})\n")
    print("| ID | File | Trigger | Carrier | Effects | Spawns | Next | Chain results |")
    print("|---|---|---|---|---|---|---|---|")
    for e in evs:
        print(
            f"| {e['id']} | {e['file']} | {e['trigger']} | {e['carrier']} | {', '.join(e['effects'])} | {', '.join(e['spawns'])} | {', '.join(e['next'])} | {', '.join(e['results'])} |"
        )
    fields = Counter(f for e in evs for f in e["fields"])
    print("\n## Event fields by number of events that set them\n")
    for f, n in fields.most_common():
        print(f"- `{f}`: {n}")
    print(f"\n## Chains ({len(inv['chains'])})\n")
    for c in inv["chains"]:
        stages = "; ".join(f"{s['id']} ({s['mission'] or 'page ' + s['page']}, {s['where']})" for s in c["stages"])
        print(f"- **{c['id']}**: {stages}")
    print(f"\n## C# outcome effects ({len(inv['effects'])})\n")
    for e in inv["effects"]:
        print(f"- `{e['name']}`: {e['file']}")
    per_area = Counter(c["area"] for c in inv["commands"])
    print(f"\n## Test commands by area ({len(inv['commands'])})\n")
    for a, n in per_area.most_common():
        print(f"- {a}: {n}")


if __name__ == "__main__":
    main()
