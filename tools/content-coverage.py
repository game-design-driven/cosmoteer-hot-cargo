"""Content coverage (spec 77, requirement 2665): lists the content that no game test reached.

Usage: python3 tools/content-coverage.py <log file or folder> ...
       Give the logs of one suite run (a folder gives every *.log in it), for example the folder of a full suite in
       ../.state/logs/<worktree>/. At least one log must be a log of content-smoke or content-check: their content_list gives
       the content.

The content: each mission, step, page, page outcome (a choice and one of its outcomes) and roll outcome (hit or miss and one
of its outcomes) that content_list logs ("AUTOTEST CONTENT <kind> ..."). Reached: the game logged it in a test run.
- A mission: it ended with success ("content mission <id>: ends").
- A step of a content track: "content mission <id>: step <step> done". A step that runs as a vanilla objective (Defeat of an
  offer spawn, Protect, Bring, CollectPay) logs nothing of its own: it counts when its mission ended with success, because
  the mission ends only when each of these steps ended.
- A page: "event opened: <id>". A page outcome: "event choice: <id> choice <c> outcome <o>".
- A roll outcome: "content roll <id>: ... hit=<True|False> outcome=<n>".
Limit: a log line, not the state of the run, so a test that reaches content and then fails still counts. Revisit if that hides
broken content.

Exit code 0 when every item was reached, 1 when an item was not, 2 when no log has a content list.
"""
import sys
from pathlib import Path

LIST = "AUTOTEST CONTENT "


def after(line: str, marker: str) -> str | None:
    """The text after the marker, or None when the line has no marker."""
    at = line.find(marker)
    return None if at < 0 else line[at + len(marker):]


def fields(text: str) -> dict[str, str]:
    return dict(f.split("=", 1) for f in text.split() if "=" in f)


def read(paths: list[Path]) -> list[str]:
    files: list[Path] = []
    for p in paths:
        if p.is_dir():
            files += sorted(p.glob("*.log"))
        elif p.is_file():
            files.append(p)
        else:
            raise SystemExit(f"content-coverage: no file or folder {p}")
    return [line for f in files for line in f.read_text(errors="replace").splitlines()]


def content(lines: list[str]) -> tuple[dict[str, list[str]], dict[str, str]]:
    """Every item of the content lists, by kind, and the mission of each vanilla step."""
    items: dict[str, list[str]] = {"mission": [], "step": [], "page": [], "page outcome": [], "roll outcome": []}
    vanilla: dict[str, str] = {}

    def add(kind: str, key: str) -> None:
        if key not in items[kind]:
            items[kind].append(key)

    for line in lines:
        text = after(line, LIST)
        if text is None or " " not in text:
            continue
        kind, rest = text.split(" ", 1)
        f = fields(rest)
        match kind:
            case "mission":
                add("mission", f["full"])
            case "step":
                add("step", f["id"])
                if f["kind"] == "vanilla":
                    vanilla[f["id"]] = f["mission"]
            case "page":
                add("page", f["id"])
            case "outcome":
                for o in range(1, int(f["outcomes"]) + 1):
                    add("page outcome", f"{f['page']} choice {f['choice']} outcome {o}")
            case "roll":
                for side in ("hit", "miss"):
                    for o in range(int(f[side])):
                        add("roll outcome", f"{f['id']} {side} outcome {o}")
    return items, vanilla


def reached(lines: list[str], vanilla: dict[str, str]) -> set[str]:
    done: set[str] = set()
    ended: set[str] = set()
    for line in lines:
        if (text := after(line, "content mission ")) is not None and ": " in text:
            mission, what = text.split(": ", 1)
            if what.startswith("ends ("):
                ended.add(mission)
                done.add(mission)
            elif what.startswith("step ") and what.endswith(" done"):
                done.add(what.removeprefix("step ").removesuffix(" done"))
        elif (text := after(line, "event opened: ")) is not None:
            done.add(text.split(" ", 1)[0])
        elif (text := after(line, "event choice: ")) is not None:
            words = text.split()
            # <id> choice <c> outcome <o> by player <n>
            if len(words) >= 5 and words[1] == "choice" and words[3] == "outcome":
                done.add(" ".join(words[:5]))
        elif (text := after(line, "content roll ")) is not None and ": " in text:
            roll, rest = text.split(": ", 1)
            f = fields(rest)
            if "hit" in f and "outcome" in f:
                done.add(f"{roll} {'hit' if f['hit'] == 'True' else 'miss'} outcome {f['outcome']}")
    done.update(step for step, mission in vanilla.items() if mission in ended)
    return done


def main() -> int:
    if len(sys.argv) < 2:
        print(__doc__)
        return 2
    lines = read([Path(a) for a in sys.argv[1:]])
    items, vanilla = content(lines)
    if not items["mission"]:
        print("content-coverage: no content list in these logs; give a log of content-smoke or content-check", file=sys.stderr)
        return 2
    done = reached(lines, vanilla)
    missing = 0
    for kind, keys in items.items():
        left = [k for k in keys if k not in done]
        missing += len(left)
        print(f"{kind}s: {len(keys) - len(left)} of {len(keys)} reached")
        for k in left:
            print(f"  not reached: {kind} {k}")
    return 1 if missing else 0


if __name__ == "__main__":
    sys.exit(main())
