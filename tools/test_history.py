#!/usr/bin/env python3
"""Save one compact record per suite and compare first results across local and downloaded CI folders."""
import argparse
from collections import Counter, defaultdict
import json
from math import ceil
from pathlib import Path
from statistics import median


def failure(lines):
    detail = "no failure detail"
    for line in lines:
        if line.endswith((": startup-timeout", ": script-timeout")):
            return line.rsplit(": ", 1)[1]
    for line in lines:
        if line.startswith("== AUTOTEST FAILED "):
            if ": it did not run (" in line:
                return line.split(": it did not run (", 1)[1].partition(";")[0]
            if ": invalid result (" in line:
                return "invalid result"
            if ": no result on the PC" in line:
                return "missing result"
        if line.startswith(("FAIL ", "STOPPED ")):
            return line.partition(":")[0]
        if "timed out waiting for " in line:
            return "wait for " + line.split("timed out waiting for ", 1)[1].partition(";")[0][:100]
        if line.startswith(("== result: FAIL", "== crash:", "== timeout")):
            return line[:120]
        if " ERROR " in line and detail == "no failure detail":
            detail = line.partition(" ERROR ")[2][:120]
    return detail


def result(folder, name, verdicts):
    path = folder / (name + ".out")
    lines = path.read_text(errors="replace").splitlines() if path.exists() else []
    timing = next((line for line in lines if line.startswith("== timing ")), "")
    times = dict(word.split("=", 1) for word in timing.split() if "=" in word)
    # Exclude time in the PC queue. The sim measures from slot acquisition.
    seconds = int(times["total"]) - int(times.get("wait", 0)) if "total" in times else None
    reason = None
    if len(verdicts) != 1:
        reason = "duplicate results" if verdicts else "missing result"
    elif verdicts != ["PASS"]:
        reason = failure(lines)
    return dict(seconds=seconds, failure=reason)


def record(folder, runner, names, target):
    verdicts = defaultdict(list)
    for line in (folder / "summary.txt").read_text().splitlines():
        verdict, _, name = line.partition(" ")
        verdicts[name].append(verdict)
    state = (folder / "ended").read_text().strip() if runner == "pc" else "done"
    data = dict(runner=runner, suite=target.name, state=state,
                revision=(folder / "revision.txt").read_text().strip(),
                tests={name: result(folder, name, verdicts[name]) for name in names})
    target.parent.mkdir(parents=True, exist_ok=True)
    temp = target.with_suffix(".tmp")
    temp.write_text(json.dumps(data, ensure_ascii=True) + "\n")
    temp.replace(target)


def report(roots):
    groups = defaultdict(list)
    seen = set()
    for root in roots:
        for path in sorted(root.rglob("*.history.txt")):
            data = json.loads(path.read_text())
            key = data["runner"], data["suite"], data["revision"]
            if key in seen:
                continue
            seen.add(key)
            if data["state"] != "done":
                print(f"{data['suite']} ended as {data['state']}")
            for name, row in data["tests"].items():
                groups[data["runner"], name].append(row)
    if not groups:
        raise SystemExit("No test history found")
    print("runner test failures/runs median_s p95_s failure_counts")
    for (runner, name), rows in sorted(groups.items()):
        times = sorted(r["seconds"] for r in rows if r["seconds"] is not None)
        causes = Counter(r["failure"] for r in rows if r["failure"])
        durations = (median(times), times[ceil(len(times) * .95) - 1]) if times else ("-", "-")
        print(runner, name, f"{sum(causes.values())}/{len(rows)}", *durations,
              ", ".join(f"{n}x {cause}" for cause, n in causes.most_common()))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--record", type=Path, metavar="RUN_DIR")
    parser.add_argument("--runner")
    parser.add_argument("--target", type=Path)
    parser.add_argument("items", nargs="*")
    args = parser.parse_args()
    if args.record:
        if not (args.runner and args.target and args.items):
            parser.error("record needs a runner, target and test names")
        record(args.record, args.runner, args.items, args.target)
    else:
        report([Path(p) for p in args.items] or [Path(__file__).resolve().parents[2] / ".state/test-history"])
