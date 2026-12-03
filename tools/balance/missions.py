"""Hot Cargo mission pay and offer chances against vanilla (BALANCE.md, finding 10).

Reads the content list from a log of the game test content-check (the `content_list` command: each content mission with its offer,
its chance and gates, and its pay factors at the default tunables). Reads the vanilla mission multipliers from the game data.
Prints a Markdown table: each Hot Cargo mission, its pay, the vanilla mission that it compares to, and that mission's pay.

Usage: uv run --no-project tools/balance/missions.py <game Data folder> <content-check sim log>
"""

import re
import sys
from pathlib import Path

DATA = Path(sys.argv[1])
LOG = Path(sys.argv[2])

# The vanilla mission of the same risk and time for each Hot Cargo mission ID. A design judgment: no field of the mission data names it.
# Every paying mission must have a row (the script stops otherwise). Chain stages share one row, by their offer kind.
PEER = {
    "convoy": ("StationRescue", "defend ships under attack, several waves"),
    "joint_strike": ("FactionBaseDestruction", "attack a fleet above the system tier"),
    "stage": ("StationRescue", "story stage: escort, careful fight, salvage race; the 1x stages are Return and Arrival stages, straight to the log"),
    "courier": ("Explore", "fly across the system and back"),
    "blind_courier": ("StationRescue", "lead an unarmed courier to a jump point through raids"),
    "drone_siege": ("StationRescue", "hold a post against waves; its waves pay no kill fame"),
    "prototype": ("PirateHunt", "hunt one pirate, careful targeting"),
    "sun_mining": ("ResourceDelivery", "mine and deliver ore"),
    "salvage_rights": ("Explore", "tow a hulk to a station"),
    "repossession": ("PirateHunt", "take a ship intact past its escorts"),
    "shady_bounty": ("Bounty", "destroy one target"),
    "survey": ("Explore", "visit 3 points in clouds and storms"),
    "claim_jumpers": ("ClearAsteroidFieldPirates", "guard a barge in an asteroid field; its waves pay no kill fame"),
    "listening_post": ("StationRescue", "escort a scout through 4 waves; its waves pay no kill fame"),
    "mining_escort": ("StationRescue", "escort a miner to a field and back through 2 waves; its waves pay no kill fame"),
    "hold_pass": ("ClearAsteroidFieldPirates", "clear a pass, then hold it against waves"),
    "close_pass": ("ClearAsteroidFieldPirates", "clear raiders out of a pass"),
    "sundive": ("Explore", "dive into a heat zone; the heat burns vault tech"),
    "lair_raid": ("PirateBaseDestruction", "find and raid a pirate lair"),
    "debt_collect": ("Bounty", "collect a debt from one ship"),
    "rivals": ("FleetBounty", "destroy a rival crew's fleet; fame: the ships' kill fame"),
    "rivals_return": ("FleetBounty", "destroy a rival crew's fleet again; fame: the ships' kill fame"),
    "freighter_siege": ("StationRescue", "drive raiders off a freighter"),
    "bounty_hunters": ("Bounty", "destroy one bounty hunter; fame: the hunter's kill fame"),
    "tow_job": ("Explore", "tow a dead freighter to a station"),
}


def multipliers(block: str, whole: str) -> tuple[float, float]:
    """The money and fame multipliers of a vanilla mission spawner's reward list."""
    ref = re.search(r"Rewards = &~/(\w+)", block)
    if ref:
        body = whole.split(f"\n{ref.group(1)}\n", 1)[1]
        block = body.split("\n]\n" if body.startswith("[") else "\n}\n", 1)[0]
    else:
        block = block[block.rfind("Rewards"):]
    money = re.search(r"MoneyPerTierMultiplier = ([\d.]+)", block)
    fame = re.search(r"FamePerTierMultiplier = ([\d.]+)", block)
    m = float(money.group(1)) if money else (1.0 if "Type = Money" in block else 0.0)
    return m, float(fame.group(1)) if fame else (1.0 if "Type = Fame" in block else 0.0)


vanilla = {}
for f in (DATA / "modes/career/sectors").glob("*.rules"):
    text = f.read_text()
    hits = list(re.finditer(r"Metatype = (\w+)", text))
    for i, m in enumerate(hits):
        end = hits[i + 1].start() if i + 1 < len(hits) else len(text)
        vanilla.setdefault(m.group(1), multipliers(text[m.start():end], text))

PREFIX = "AUTOTEST CONTENT mission "
missions = [dict(field.split("=", 1) for field in line.split(PREFIX, 1)[1].split()) for line in LOG.read_text().splitlines() if PREFIX in line]
if not missions:
    raise SystemExit(f"no content list in {LOG}: run the game test content-check (it runs content_list)")


def offered(m: dict) -> str:
    match m["offer"], m.get("roll"):
        case "board", "SystemGenerate":
            gates = ([f"needs {m['needs']}"] if m["needs"] != "-" else []) + ([f"not with {m['notIn']}"] if m["notIn"] != "-" else [])
            return f"{float(m['chance']):.0%}, {'; '.join(gates) or 'any system'}"
        case "board", "StationVisit":
            return f"{float(m['chance']):.0%} (first trade station of a system)"
        case "board", "Slot":
            return "a C# area offers it (a slot)"
        case "outcome", _:
            return "event outcome, straight to the log"
        case "stage", _:
            return "a chain stage"
        case other:
            raise SystemExit(f"no text for the offer {other} of {m['id']}")


paying = [m for m in missions if float(m["money"]) > 0 or float(m["fame"]) > 0]
unpaid = sorted(m["id"] for m in missions if m not in paying)
key = {m["id"]: "stage" if m["offer"] == "stage" else m["id"] for m in paying}
missing = sorted({k for k in key.values() if k not in PEER})
if missing:
    raise SystemExit(f"no vanilla peer for {missing}: add a PEER row")
print("| Hot Cargo mission | Offered | Money × std | Fame × std | Vanilla peer (same risk and time) | Peer money | Peer fame |")
print("|---|---|---|---|---|---|---|")
for m in sorted(paying, key=lambda m: (m["offer"] != "board", m["id"])):
    peer, why = PEER[key[m["id"]]]
    pm, pf = vanilla.get(peer, (1.0, 1.0))
    money, fame = float(m["money"]), float(m["fame"])
    flag = "" if money >= pm and (fame >= pf or "kill fame" in why) else " ⚠"
    print(f"| {m['id']} | {offered(m)} | {money:g} | {fame:g} | {peer}: {why} | {pm:g} | {pf:g} |{flag}")

# Offers per system: board missions that any system can roll (no sector flag), with a plain per-system chance.
plain = {m["id"]: float(m["chance"]) for m in missions if m["offer"] == "board" and m["roll"] == "SystemGenerate" and m["needs"] == "-"}
print()
print(f"No pay of their own (loot, an outcome pays, or not a job): {', '.join(unpaid) or 'none'}.")
print(f"Board missions that any system can offer, with a per-system chance: {len(plain)}. Expected offers of them per system: {sum(plain.values()):.1f}.")
print(f"Rule for enough types: no type above 50%, so that a type shows in at most every other system. Highest chance: {max(plain.values()):.0%}. "
      f"{'Holds' if max(plain.values()) <= 0.5 else 'Breaks'}.")
