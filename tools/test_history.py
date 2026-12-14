#!/usr/bin/env python3
"""Save one compact record per suite and compare first results across local and downloaded CI folders."""

import argparse
import hashlib
import json
import os
import platform
import shlex
import subprocess
import sys
from collections import Counter, defaultdict
from math import ceil
from pathlib import Path
from statistics import median


def failure(lines):
    detail = "no failure detail"
    for line in lines:
        if line.startswith("== runner error:"):
            return line[3:160]
        if ".sh: line " in line:
            script, _, message = line.partition(".sh: line ")
            return f"runner error: {Path(script).name}.sh: line {message}"[:160]
    for line in lines:
        if line.endswith((": startup-timeout", ": script-timeout")):
            return line.rsplit(": ", 1)[1]
    # The connection or integrity error can precede a later generic step timeout.
    for line in lines:
        if (
            "MP OUT OF SYNC" in line
            or "MP DESYNC" in line
            or line.startswith("   desync in game ")
        ):
            return "desync"
        if "ConnectionLost" in line:
            return "ConnectionLost"
        if " ERROR invariant " in line:
            return (
                "invariant "
                + line.split(" ERROR invariant ", 1)[1].partition(":")[0][:80]
            )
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
            return (
                "wait for "
                + line.split("timed out waiting for ", 1)[1].partition(";")[0][:100]
            )
        if line.startswith(("== result: FAIL", "== crash:", "== timeout")):
            return line[:120]
        if " ERROR " in line and detail == "no failure detail":
            detail = line.partition(" ERROR ")[2][:120]
    return detail


def result(folder, name, verdicts):
    path = folder / (name + ".out")
    lines = path.read_text(errors="replace").splitlines() if path.exists() else []
    timing = next((line for line in lines if line.startswith("== timing ")), "")
    times = {}
    for word in timing.split():
        key, sep, value = word.partition("=")
        if sep:
            times[key] = value
    # Exclude time in the PC queue. The sim measures from slot acquisition.
    seconds = (
        int(times["total"]) - int(times.get("wait", 0)) if "total" in times else None
    )
    reason = None
    if len(verdicts) != 1:
        reason = "duplicate results" if verdicts else "missing result"
    elif verdicts != ["PASS"]:
        reason = failure(lines)
    return {"seconds": seconds, "failure": reason}


ROOT = Path(__file__).resolve().parents[1]


def inputs(names):
    files = set()
    for name in names:
        prefix, _, case = name.rpartition(":")
        if prefix and prefix not in {"mp", *(f"mp{i}" for i in range(2, 9))}:
            return None
        if not case or not case[0].isalnum() or not all(c.isalnum() or c in "_-" for c in case):
            return None  # PC also accepts arbitrary scripts outside the checkout.
        folder = "tests/autotest-mp" if prefix else "tests/autotest"
        files.add(f"{folder}/{case}.txt")
        if prefix:
            files.add(f"{folder}/client.txt")
    return {
        file: hashlib.sha256((ROOT / file).read_bytes()).hexdigest()
        for file in sorted(files)
    }


def capture(folder, timeout, names):
    env = os.environ
    data = {
        "timeout": int(timeout),
        "order": names,
        "inputs": inputs(names),
        "jobs": env.get("HOT_CARGO_SIM_JOBS", ""),
        "speed": env.get("HOT_CARGO_TEST_SPEED") or "1",
        "seed": env.get("SIM_JITTER", ""),
        "coop_timeout": env.get("PC_SUITE_COOP_TIMEOUT", ""),
        "shard": env.get("CI_SHARD", ""),
        "attempt": int(env.get("GITHUB_RUN_ATTEMPT", "1")),
        "pr": env.get("CI_PR", ""),
        "staged": bool(env.get("HOT_CARGO_STAGE")),
        "replay_of": env.get("HOT_CARGO_REPLAY", ""),
    }
    if env.get("GITHUB_ACTIONS"):
        data["url"] = (
            f"https://github.com/{env['GITHUB_REPOSITORY']}/actions/runs/{env['GITHUB_RUN_ID']}"
        )
    (folder / "inputs.txt").write_text(json.dumps(data) + "\n")


def replay(data, execute):
    # Replay the full shard so the failing test sees the same neighbors and script settings.
    runner = data["runner"]
    if runner not in ("pc", "sim-" + platform.system()):
        raise SystemExit(f"Replay requires {runner}")
    names = data.get("order")
    if (
        not isinstance(names, list)
        or not names
        or sorted(names) != sorted(data["tests"])
        or not data.get("inputs")
        or data["inputs"] != inputs(names)
        or data.get("staged")
    ):
        raise SystemExit("Replay requires matching tracked scripts and a normal build")
    if not (0 < int(data["timeout"]) and float(data["speed"]) > 0):
        raise SystemExit("Invalid replay speed or timeout")
    if data["coop_timeout"] and not data["coop_timeout"].isdecimal():
        raise SystemExit("Invalid co-op timeout")
    if data["seed"] and not -(2**31) <= int(data["seed"]) < 2**31:
        raise SystemExit("Invalid jitter seed")
    head = subprocess.check_output(
        ["git", "rev-parse", "HEAD"], cwd=ROOT, text=True
    ).strip()
    if head != data["revision"] or subprocess.check_output(
        ["git", "status", "--porcelain"], cwd=ROOT
    ):
        raise SystemExit(f"Replay requires clean revision {data['revision']}")
    command = [
        "scripts/autotest-all.sh" if runner == "pc" else "scripts/autotest-sim.sh",
        str(int(data["timeout"])),
        *names,
    ]
    if (
        runner != "pc"
        and data.get("jobs")
        and os.environ.get("HOT_CARGO_SIM_JOBS") != data["jobs"]
    ):
        print(
            f"Original sim capacity {data['jobs']}. Replay respects this machine's slot cap.",
            file=sys.stderr,
        )
    settings = {
        "HOT_CARGO_TEST_SPEED": data["speed"],
        "SIM_JITTER": data["seed"],
        "PC_SUITE_COOP_TIMEOUT": data["coop_timeout"],
    }
    print(shlex.join([f"{k}={v}" for k, v in settings.items()] + command), flush=True)
    if execute:
        env = os.environ | settings
        env.pop("HOT_CARGO_STAGE", None)
        env["HOT_CARGO_REPLAY"] = data["suite"]
        raise SystemExit(subprocess.call(command, cwd=ROOT, env=env))


def record(folder, runner, names, target):
    verdicts = defaultdict(list)
    for line in (folder / "summary.txt").read_text().splitlines():
        verdict, _, name = line.partition(" ")
        verdicts[name].append(verdict)
    state = (folder / "ended").read_text().strip() if runner == "pc" else "done"
    data = {
        "runner": runner,
        "suite": target.name,
        "state": state,
        "revision": (folder / "revision.txt").read_text().strip(),
        "tests": {name: result(folder, name, verdicts[name]) for name in names},
    }
    if (folder / "inputs.txt").exists():
        data.update(json.loads((folder / "inputs.txt").read_text()))
    target.parent.mkdir(parents=True, exist_ok=True)
    temp = target.with_suffix(".tmp")
    temp.write_text(json.dumps(data, ensure_ascii=True) + "\n")
    temp.replace(target)


def report(roots):
    if __package__:
        from .reliability import parse
    else:
        from reliability import parse

    groups = defaultdict(list)
    seen = set()
    for root in roots:
        for path in sorted(root.rglob("*.history.txt")):
            data = json.loads(path.read_text())
            key = data["runner"], data["suite"], data["revision"]
            rows = parse(data)
            if key in seen or rows is None:
                continue
            seen.add(key)
            if data["state"] != "done":
                print(f"{data['suite']} ended as {data['state']}")
            for row in rows:
                groups[row.test[:2]].append(row)
    if not groups:
        raise SystemExit("No test history found")
    print("runner test failures/runs median_s p95_s failure_counts")
    for (runner, name), rows in sorted(groups.items()):
        times = sorted(r.seconds for r in rows if r.seconds is not None)
        causes = Counter(r.failure for r in rows if r.failure)
        durations = (
            (median(times), times[ceil(len(times) * 0.95) - 1]) if times else ("-", "-")
        )
        print(
            runner,
            name,
            f"{sum(causes.values())}/{len(rows)}",
            *durations,
            ", ".join(f"{n}x {cause}" for cause, n in causes.most_common()),
        )


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", type=Path)
    parser.add_argument("--replay", type=Path)
    parser.add_argument("--execute", action="store_true")
    parser.add_argument("--record", type=Path, metavar="RUN_DIR")
    parser.add_argument("--runner")
    parser.add_argument("--target", type=Path)
    parser.add_argument("items", nargs="*")
    args = parser.parse_args()
    if args.replay:
        replay(json.loads(args.replay.read_text()), args.execute)
    elif args.capture:
        capture(args.capture, args.items[0], args.items[1:])
    elif args.record:
        if not (args.runner and args.target and args.items):
            parser.error("record needs a runner, target and test names")
        record(args.record, args.runner, args.items, args.target)
    else:
        report(
            [Path(p) for p in args.items]
            or [Path(__file__).resolve().parents[2] / ".state/test-history"]
        )
