"""Batch 3 of spec 2697: writes the pages of mod/events/events.rules and mod/chains/pages.rules, and the chains of mod/chains/chains.rules,
as C# story files in mod/content. Run once; the batch deletes this tool and the rules files.

Game IDs come from tools/content-check/GameIds.g.cs, so the C# names match the generated class Game.
Usage: uv run --no-project tools/content-convert.py
"""

import importlib.util
import re
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).parents[1]
spec = importlib.util.spec_from_file_location("inv", ROOT / "tools/missions-inventory.py")
inv = importlib.util.module_from_spec(spec)
spec.loader.exec_module(inv)
Obj = inv.Obj
OUT = ROOT / "mod/content"


# ---- Game IDs: id -> C# member path, read from the generated file.


def game_ids():
    ids = {}
    stack = []
    for line in (ROOT / "tools/content-check/GameIds.g.cs").read_text().splitlines():
        m = re.match(r"\s*public static class (\w+)", line)
        if m:
            stack.append(m.group(1))
            continue
        m = re.match(r'\s*public static readonly \w+ (\w+) = GameId\.(\w+)\("([^"]*)"\);', line)
        if m:
            ids[(m.group(2), m.group(3))] = ".".join(stack + [m.group(1)])
            continue
        if line.strip() == "}" and stack:
            stack.pop()
    return ids


GAME = game_ids()


def gid(kind, value):
    try:
        return GAME[(kind, value)]
    except KeyError:
        raise SystemExit(f"no generated game ID for {kind} '{value}': run scripts/content-ids.sh")


def pascal(s):
    return "".join(p[:1].upper() + p[1:] for p in re.split(r"[^A-Za-z0-9]+", s) if p)


def camel(s):
    p = pascal(s)
    return p[:1].lower() + p[1:]


# ---- Values

FLOATS = {"Money", "MoneyTech", "Fame", "Heat", "Reputation", "BuyerPrice", "HullDamage", "HandOverPay", "Weight", "WeightPerHeat",
          "WeightPerTech", "CallbackChance", "MinHeat", "MaxHeat", "MoneyPerHeat", "NeedPoints", "NeedPointsPerHeat", "Unit", "UnitPerTier",
          "UnitPerHeat", "MinUnits", "MaxUnits", "StepUnits", "Points", "RiskChance", "PerTier", "AcceptFee", "FlatHeat", "TrailWeight",
          "InformantChance"}
INTS = {"Tech", "Crew", "CrewLeaves", "MaxPerRun", "VaultSpace", "Bunks", "MinSector", "MaxSector", "MinSectorsLeft", "MaxSectorsLeft",
        "AfterSectors", "Amount", "MinSectors"}
BOOLS = {"CarrierHails", "HideEffects", "JoinDeal", "HideIfUnmet", "ScaleByPoints", "UnlockOffer", "OfferPrice", "ClearWanted", "HandOver",
         "Chat", "Sure", "OfferUnits", "Wanted", "HeatBuyOpen"}
ENUMS = {"Trigger": "EventTrigger", "Category": "EventCategory", "HailTarget": "HailTarget", "Offer": "OfferKind", "Recalls": "MemoryKind",
         "Pay": "PayKind", "ContactTurns": "ContactReaction", "Where": "StageWhere"}
TOKENS = {"crates": "Crates", "mem_ship": "MemShip", "mem_system": "MemSystem", "join_deal": "JoinDeal", "offer_techs": "OfferTechs",
          "offer_units": "OfferUnits", "offer_worth": "OfferWorth", "offer_value": "OfferValue", "offer_price": "OfferPrice",
          "ob_price": "ObPrice", "ob_risk": "ObRisk", "ob_quote": "ObQuote", "ob_quote_risk": "ObQuoteRisk", "ob_sting": "ObSting"}


def num(field, v):
    v = str(v)
    if field in BOOLS:
        return v.lower()
    if v.endswith("%"):
        v = repr(float(v[:-1]) / 100)
    if field in INTS:
        return str(int(float(v)))
    f = float(v)
    return (str(int(f)) if f == int(f) else repr(f)) + "f"


def text(s):
    """A rules string (escapes kept) as a C# Text expression: interpolated with typed tokens, or a plain literal."""
    keys = re.findall(r"\{([a-z_]+)\}", s)
    if not any(k in TOKENS for k in keys):
        return '"' + s + '"'
    out = []
    for part in re.split(r"(\{[a-z_0-9]+\})", s):
        m = re.fullmatch(r"\{([a-z_]+)\}", part)
        if m and m.group(1) in TOKENS:
            out.append("{Token." + TOKENS[m.group(1)] + "}")
        else:
            out.append(part.replace("{", "{{").replace("}", "}}"))
    return '$"' + "".join(out) + '"'


# ---- Writers. Each returns C# source; ctx resolves references to handles.


class Ctx:
    def __init__(self, page_field, spawn_field, flag_field, result_field):
        self.page = page_field
        self.spawn = spawn_field
        self.flag = flag_field
        self.result = result_field


def lst(items):
    items = list(items)
    if not items:
        return "[]"
    return "[" + ", ".join(items) + "]"


def amounts(v):
    return lst(f"new({gid('Resource', r.get('ID'))}, {num('Amount', r.get('Amount', 0))}"
               + (f", {num('PerTier', r.get('PerTier'))}" if r.get('PerTier') is not None else "") + ")" for r in v)


def need(o, ctx, ind):
    if not isinstance(o, Obj):
        return "null"
    parts = []
    for k, v in o:
        if k == "Resources":
            parts.append(f"Resources = {amounts(v)}")
        elif k == "Parts":
            parts.append(f"Parts = {lst(gid('Part', x) for x in v)}")
        elif k in ("Flags", "NotFlags"):
            parts.append(f"{k} = {lst(ctx.flag(x) for x in v)}")
        elif k == "FlagAges":
            parts.append(f"FlagAges = {lst('(' + ctx.flag(a.get('Flag')) + ', ' + num('MinSectors', a.get('MinSectors')) + ')' for a in v)}")
        else:
            parts.append(f"{k} = {num(k, v)}")
    return "new() { " + ", ".join(parts) + " }"


def outcome(o, ctx, ind):
    parts = []
    for k, v in o:
        if k == "Text":
            parts.append(f"Text = {text(v)}")
        elif k == "Resources":
            parts.append(f"Resources = {amounts(v)}")
        elif k == "Spawn":
            parts.append(f"Spawn = {ctx.spawn(v)}")
        elif k == "Next":
            parts.append(f"Next = {ctx.page(v)}")
        elif k in ("SetFlags", "ClearFlags"):
            parts.append(f"{k} = {lst(ctx.flag(x) for x in v)}")
        elif k == "ChainResult":
            parts.append(f"Result = {ctx.result(v)}")
        elif k == "Effect":
            parts.append(f"Effect = {gid('Effect', v)}")
        elif k == "DropNear":
            parts.append(f"DropNear = {gid('Tag', v)}")
        elif k in ENUMS:
            parts.append(f"{k} = {ENUMS[k]}.{v}")
        else:
            parts.append(f"{k} = {num(k, v)}")
    return "new() { " + ", ".join(parts) + " }"


def choice(c, ctx, ind):
    inner = []
    for k, v in c:
        if k == "Text":
            continue
        if k == "Need":
            inner.append(f"Need = {need(v, ctx, ind)}")
        elif k == "Cost":
            cp = []
            for ck, cv in v:
                cp.append(f"Resources = {amounts(cv)}" if ck == "Resources" else f"{ck} = {num(ck, cv)}")
            inner.append("Cost = new() { " + ", ".join(cp) + " }")
        elif k == "Outcomes":
            outs = [outcome(o, ctx, ind + "\t") for o in v]
            inner.append("Outcomes =\n" + ind + "\t[\n" + "".join(f"{ind}\t\t{x},\n" for x in outs) + ind + "\t]")
        else:
            inner.append(f"{k} = {num(k, v)}")
    outs_raw = c.get("Outcomes") or []
    keys = {tuple((k, str(v)) for k, v in o if k not in ("Text", "Weight", "WeightPerHeat", "WeightPerTech")) for o in outs_raw}
    if len(keys) > 1:
        # Spec 2622: the choice was a gamble before the content checks; it stays one until the user decides (spec 77, Q1).
        inner.insert(0, "Gamble = true")
    head = f"new({text(c.get('Text', ''))})"
    if not inner:
        return head
    return head + "\n" + ind + "{\n" + "".join(f"{ind}\t{x},\n" for x in inner) + ind + "}"


def option(o, ctx, ind):
    inner = []
    for k, v in o:
        if k == "Text":
            continue
        if k == "Resource":
            inner.append("HandOverResource = true" if v == "@handover" else f"Resource = {gid('Resource', v)}")
        elif k == "Need":
            inner.append(f"Need = {need(v, ctx, ind)}")
        elif k in ("Effect", "Once", "Risk"):
            inner.append(f"{k} = {outcome(v, ctx, ind)}")
        elif k == "ValueText":
            inner.append(f'ValueText = "{v}"')
        elif k in ENUMS:
            inner.append(f"{k} = {ENUMS[k]}.{v}")
        else:
            inner.append(f"{k} = {num(k, v)}")
    head = f"new({text(o.get('Text', ''))})"
    return head + ("\n" + ind + "{\n" + "".join(f"{ind}\t{x},\n" for x in inner) + ind + "}" if inner else "")


def page(e, ctx, ind):
    parts = []
    for k, v in e:
        if k == "ID":
            continue
        if k in ("Title", "Text", "HailLine", "OfferLine"):
            parts.append(f"{k} = {text(v)}")
        elif k == "Carrier":
            parts.append(f"Carrier = {ctx.spawn(v)}")
        elif k == "Need":
            parts.append(f"Need = {need(v, ctx, ind)}")
        elif k == "Wreck":
            parts.append(f'Wreck = "{v}"')
        elif k == "Choices":
            cs = [choice(c, ctx, ind + "\t") for c in v]
            parts.append("Choices =\n" + ind + "[\n" + "".join(f"{ind}\t{x},\n" for x in cs) + ind + "]")
        elif k == "Options":
            os_ = [option(o, ctx, ind + "\t") for o in v]
            parts.append("Options =\n" + ind + "[\n" + "".join(f"{ind}\t{x},\n" for x in os_) + ind + "]")
        elif k in ENUMS:
            parts.append(f"{k} = {ENUMS[k]}.{v}")
        else:
            parts.append(f"{k} = {num(k, v)}")
    return "new()\n" + ind[:-1] + "{\n" + "".join(f"{ind}{x},\n" for x in parts) + ind[:-1] + "}"


# ---- Read the rules


def read(path):
    return inv.read_rules(ROOT / path)


events_doc = read("mod/events/events.rules")
pages_doc = read("mod/chains/pages.rules")
chains_doc = read("mod/chains/chains.rules")
events = list(events_doc.get("Events")) + list(pages_doc.get("Events"))


def block_comments(path, key):
    """The // comment lines inside each top-level list entry of a rules file, by the entry's ID."""
    lines = (ROOT / path).read_text().splitlines()
    out, depth, current, buf = {}, 0, None, []
    for line in lines:
        stripped = line.strip()
        if depth == 2 and stripped.startswith("ID = "):
            current = stripped[5:].split()[0]
        if depth >= 2 and stripped.startswith("//"):
            buf.append(stripped)
        depth += line.count("{") + line.count("[") - line.count("}") - line.count("]")
        if depth <= 1 and current is not None:
            out[current] = buf
            current, buf = None, []
        elif depth <= 1:
            buf = []
    return out


COMMENTS = {**block_comments("mod/events/events.rules", "Events"), **block_comments("mod/chains/pages.rules", "Events"),
            **block_comments("mod/chains/chains.rules", "Chains")}
chains = list(chains_doc.get("Chains"))
by_id = {e.get("ID"): e for e in events}

# Pages reachable from each chain's stages (Page and Next).
def reach(start):
    seen, todo = [], [start]
    while todo:
        i = todo.pop(0)
        if i in seen:
            continue
        seen.append(i)
        for _, o in inv.walk(by_id[i]):
            if isinstance(o, Obj) and o.get("Next"):
                todo.append(o.get("Next"))
    return seen

owner = {}
for c in chains:
    for s in c.get("Stages"):
        if s.get("Page"):
            for p in reach(s.get("Page")):
                owner.setdefault(p, c.get("ID"))

# The other events: one story for each group that Next joins (both ways), named after its first event with a trigger.
parent = {}
def find(x):
    while parent.setdefault(x, x) != x:
        x = parent[x]
    return x
for e in events:
    if e.get("ID") in owner:
        continue
    for _, o in inv.walk(e):
        if isinstance(o, Obj) and o.get("Next") and o.get("Next") not in owner:
            parent[find(o.get("Next"))] = find(e.get("ID"))
groups = defaultdict(list)
for e in events:
    if e.get("ID") not in owner:
        groups[find(e.get("ID"))].append(e.get("ID"))

# Spawns and flags that pages name.
spawn_names = sorted({v for e in events for _, o in inv.walk(e) if isinstance(o, Obj) for k, v in o if k in ("Spawn", "Carrier") and isinstance(v, str)})
run_flags = sorted({x for e in events for _, o in inv.walk(e) if isinstance(o, Obj) for k, v in o if k in ("SetFlags", "ClearFlags", "Flags", "NotFlags") for x in v}
                   | {a.get("Flag") for e in events for _, o in inv.walk(e) if isinstance(o, Obj) for k, v in o if k == "FlagAges" for a in v}
                   | {x for c in chains for s in c.get("Stages") for r in s.get("Results", []) if isinstance(r.get("Effects"), Obj)
                      for k, v in r.get("Effects") if k in ("SetFlags", "ClearFlags") for x in v})

def spawn_ref(name):
    return f"EventSpawns.{pascal(name)}"

def flag_ref(name):
    return f"RunFlags.{pascal(name)}"

HEADER = "// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.\nusing HotCargo.Chains;\nusing HotCargo.Content;\nusing HotCargo.Events;\n\n"

def write(rel, src):
    path = OUT / rel
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(src)

# Shared spawns and flags.
src = HEADER + "/// <summary>The spawners of mod/events/spawns.rules that pages name, until the spawns are content (spec 2697, batch 8).</summary>\nsealed class EventSpawns : Story\n{\n"
for n in spawn_names:
    src += f"\t[Id(\"spawn_{n}\")] public static readonly Spawn {pascal(n)} = new();\n"
src += "\n\tpublic override void Define()\n\t{\n"
for n in spawn_names:
    src += f"\t\t{pascal(n)}.Is(Legacy.Spawn(\"events/spawns.rules\", \"{n}\"));\n"
src += "\t}\n}\n"
write("Shared/EventSpawns.cs", src)

src = HEADER + "/// <summary>Run flags: a page sets one, another page or a chain row reads it (spec 22). The ID is the flag name.</summary>\nsealed class RunFlags : Story\n{\n"
for n in run_flags:
    src += f"\t[Id(\"{n}\")] public static readonly Flag {pascal(n)} = new();\n"
src += "\n\tpublic override void Define() { }\n}\n"
write("Shared/RunFlags.cs", src)

def story(name, page_ids, extra_fields="", extra_define=""):
    cls = pascal(name)
    local = {i: camel(i) for i in page_ids}
    def page_ref(i):
        return local[i] if i in local else f"{pascal(page_story[i])}.{pascal(i)}"
    results = sorted({o.get("ChainResult") for i in page_ids for _, o in inv.walk(by_id[i]) if isinstance(o, Obj) and o.get("ChainResult")})
    ctx = Ctx(page_ref, spawn_ref, flag_ref, lambda r: camel(r) + "Result")
    src = HEADER + f"sealed class {cls} : Story\n{{\n"
    for i in page_ids:
        mod = "public static readonly" if i in shared_pages else "readonly"
        fname = pascal(i) if i in shared_pages else local[i]
        src += f"\t[Id(\"{i}\")] {mod} Page {fname} = new();\n"
    for r in results:
        src += f"\t[Id(\"{name}.{r}\")] readonly PageResult {camel(r)}Result = new();\n"
    src += extra_fields
    src += "\n\tpublic override void Define()\n\t{\n"
    for i in page_ids:
        fname = pascal(i) if i in shared_pages else local[i]
        src += "".join(f"\t\t{c}\n" for c in COMMENTS.get(i, []))
        src += f"\t\t{fname}.Is({page(by_id[i], ctx, chr(9) * 3)});\n"
    src += extra_define
    src += "\t}\n}\n"
    return src

# Which story owns each page, for references across stories. Pages that another story names are static fields.
page_story = {}
for c in chains:
    for i in [p for p, o in owner.items() if o == c.get("ID")]:
        page_story[i] = c.get("ID")
for root, ids in groups.items():
    for i in ids:
        page_story[i] = root
shared_pages = set()
for e in events:
    for _, o in inv.walk(e):
        if isinstance(o, Obj) and o.get("Next") and page_story[o.get("Next")] != page_story[e.get("ID")]:
            shared_pages.add(o.get("Next"))

for root, ids in sorted(groups.items()):
    write(f"Events/{pascal(root)}.cs", story(root, ids))

for c in chains:
    cid = c.get("ID")
    pids = [p for p, o in owner.items() if o == cid]
    stages = c.get("Stages")
    flags = sorted({x for s in stages for r in s.get("Results", []) for k in ("IfFlags", "NotFlags", "SetFlags", "ClearFlags") for x in r.get(k, [])})
    fields = f"\t[Id(\"{cid}\")] readonly Chain chain = new();\n"
    # Stage, result and flag IDs keep the chain as a prefix: unique in the mod, and the runtime names them by the last part.
    fields += "".join(f"\t[Id(\"{cid}.{s.get('ID')}\")] readonly Stage {camel(s.get('ID'))}Stage = new();\n" for s in stages)
    fields += "".join(f"\t[Id(\"{cid}.{f}\")] readonly ChainFlag {camel(f)}Flag = new();\n" for f in flags)
    ctx = Ctx(lambda i: camel(i), spawn_ref, flag_ref, lambda r: camel(r) + "Result")
    define = ""
    for s in stages:
        parts = []
        if s.get("Mission"):
            parts.append(f"Mission = Legacy.Mission(\"{s.get('Mission')}\")")
        if s.get("Page"):
            parts.append(f"Page = {camel(s.get('Page'))}")
        for k in ("Title",):
            if s.get(k):
                parts.append(f'{k} = "{s.get(k)}"')
        if s.get("Text"):
            parts.append(f"Text = {text(s.get('Text'))}")
        if s.get("Where"):
            parts.append(f"Where = StageWhere.{s.get('Where')}")
        if s.get("AfterSectors") is not None:
            parts.append(f"AfterSectors = {num('AfterSectors', s.get('AfterSectors'))}")
        if isinstance(s.get("Terms"), Obj):
            tp = [f'{k} = "{v}"' if k == "RivalGroup" else f"{k} = {num(k, v)}" for k, v in s.get("Terms")]
            parts.append("Terms = new() { " + ", ".join(tp) + " }")
        rows = []
        for r in s.get("Results", []):
            rp = []
            on = r.get("On")
            mission_results = {"success", "fail", "timeout", "lost", "abandoned", "any"}
            rp.append(f"On = StageResult.{pascal(on)}" if on in mission_results and s.get("Mission") else (f"On = StageResult.Any" if on == "any" else f"OnPage = {camel(on)}Result"))
            for k in ("IfFlags", "NotFlags", "SetFlags", "ClearFlags"):
                if r.get(k):
                    rp.append(f"{k} = {lst(camel(x) + 'Flag' for x in r.get(k))}")
            if r.get("Next"):
                rp.append(f"Next = {camel(r.get('Next'))}Stage")
            if r.get("Story"):
                rp.append(f'Story = "{r.get("Story")}"')
            if isinstance(r.get("Effects"), Obj):
                rp.append(f"Effects = {outcome(r.get('Effects'), ctx, chr(9) * 4)}")
            if r.get("Reputation") is not None:
                rp.append(f"Reputation = {num('Reputation', r.get('Reputation'))}")
            rows.append("new() { " + ", ".join(rp) + " }")
        parts.append("Rows =\n\t\t\t[\n" + "".join(f"\t\t\t\t{x},\n" for x in rows) + "\t\t\t]")
        define += f"\t\t{camel(s.get('ID'))}Stage.Is(new()\n\t\t{{\n" + "".join(f"\t\t\t{x},\n" for x in parts) + "\t\t});\n"
    cp = [f'Title = "{c.get("Title")}"']
    for k in ("Weight", "MinSector", "MaxSector"):
        if c.get(k) is not None:
            cp.append(f"{k} = {num(k, c.get(k))}")
    if c.get("Stations"):
        cp.append(f"Stations = {lst('StationKind.' + x for x in c.get('Stations'))}")
    cp.append(f"Stages = {lst(camel(s.get('ID')) + 'Stage' for s in stages)}")
    define = "".join(f"\t\t{x}\n" for x in COMMENTS.get(cid, [])) + define
    define += "\t\tchain.Is(new()\n\t\t{\n" + "".join(f"\t\t\t{x},\n" for x in cp) + "\t\t});\n"
    write(f"Chains/{pascal(cid)}.cs", story(cid, pids, fields, define))

print(f"content-convert: {len(events)} pages in {len(groups)} event stories, {len(chains)} chains, {len(spawn_names)} spawns, {len(run_flags)} run flags")
