"""Summarize first test results from local and downloaded CI history as Markdown."""

from __future__ import annotations

import argparse
import json
from collections import Counter, defaultdict
from dataclasses import dataclass
from math import isfinite
from pathlib import Path
from statistics import median
from urllib.parse import urlsplit


def category(reason):
    if "desync" in reason.lower() or "hash trail differs" in reason or "state differs" in reason:
        return "multiplayer divergence"
    if "ConnectionLost" in reason or "join failed" in reason:
        return "connection"
    if "invariant " in reason:
        return "game invariant"
    if reason in {"missing result", "duplicate results", "invalid result"}:
        return "result collection"
    if reason.startswith("runner error:"):
        return "runner error"
    if reason.startswith(("startup-timeout", "worker-", "== crash:")):
        return "startup or crash"
    if reason.startswith(("script-timeout", "== timeout", "wait for ")):
        return "timeout"
    if reason.startswith(("FAIL ", "STOPPED ", "== result: FAIL")):
        return "test failure"
    return "other"


def code(value):
    return (
        "`"
        + " ".join(str(value).split()).replace("`", "'").replace("|", "\\|")[:120]
        + "`"
    )


@dataclass(frozen=True)
class Result:
    run: tuple
    test: tuple
    failure: str | None
    seconds: float | None
    url: str
    pr: str
    suite: str
    shard: str

    def evidence(self):
        if not self.url:
            return code(self.suite)
        label = f"run {self.run[1]}" if self.run[0] == "CI" else "suite"
        if self.pr:
            label += f", PR #{self.pr}"
        if self.shard:
            label += f", shard {self.shard}"
        return f"[{label}]({self.url})"


def incomplete(data):
    return data["state"] != "done" or any(
        str(row["failure"]).startswith("runner error:") or row["failure"] in {"missing result", "duplicate results", "invalid result", "worker-crashed", "no reason"}
        for row in data["tests"].values()
    )


def parse(data):
    runner, suite, revision, state = (
        data[k] for k in ("runner", "suite", "revision", "state")
    )
    if not all(
        isinstance(v, str) and v.strip() for v in (runner, suite, revision, state)
    ):
        raise ValueError
    url = data.get("url") or ""
    if not url.startswith("https://github.com/") or any(
        c.isspace() or c in "<>()[]|\\" for c in url
    ):
        url = ""
    # Legacy CI suite names start with RUN_ID-ATTEMPT-JOB-SHARD-.
    parts = suite.split("-", 2)
    attempts = [int(data.get("attempt") or 1)]
    run = ("local", suite, revision)
    if len(parts) == 3 and parts[0].isdecimal() and parts[1].isdecimal():
        run = ("CI", int(parts[0]))
        attempts.append(int(parts[1]))
    path = urlsplit(url).path.partition("/actions/runs/")[2].split("/")
    if path[0].isdecimal():
        run = ("CI", int(path[0]))
        if len(path) >= 3 and path[1] == "attempts":
            attempts.append(int(path[2]))
    if data.get("replay_of") or any(n != 1 for n in attempts):
        return None

    if run[0] == "CI" and not url:
        url = f"https://github.com/game-design-driven/cosmoteer-hot-cargo/actions/runs/{run[1]}"

    def number(key):
        value = str(data.get(key, "")).removeprefix("#")
        return value if value.isdecimal() else ""

    seed = str(data.get("seed", ""))
    speed = str(data.get("speed", ""))
    # A new jitter seed per scheduled run must not create one comparison group per run.
    if seed and data.get("order"):
        seed = "jitter"
    exclude_times = incomplete(data)
    rows = []
    for name, row in data["tests"].items():
        reason, seconds = row["failure"], row["seconds"]
        if reason is not None and (not isinstance(reason, str) or not reason.strip()):
            raise ValueError
        if seconds is not None and (
            type(seconds) not in (int, float) or not isfinite(seconds) or seconds < 0
        ):
            raise ValueError
        if exclude_times:
            seconds = None
        rows.append(
            Result(
                run,
                (runner, name, "" if name.startswith("mp:") else seed, speed),
                reason,
                seconds,
                url,
                number("pr"),
                suite,
                number("shard"),
            )
        )
    return rows


def scan(roots):
    results = {}
    unfinished = set()
    counts = Counter()
    for path in sorted({p for root in roots for p in root.rglob("*.history.txt")}):
        try:
            data = json.loads(path.read_text(encoding="utf-8"))
            rows = parse(data)
        except (
            OSError,
            ValueError,
            KeyError,
            TypeError,
            AttributeError,
            OverflowError,
        ):
            counts["invalid files"] += 1
            continue
        if rows is None:
            counts["retry files excluded"] += 1
            continue
        if incomplete(data):
            unfinished.add((data["runner"], data["suite"], data["revision"]))
        for row in rows:
            key = row.run, row.test[:2]
            old = results.get(key)
            if old:
                counts["duplicate results excluded"] += 1
                # Keep a failure visible even when another shard reports a pass.
                if (bool(old.failure), bool(old.url), bool(old.pr)) >= (
                    bool(row.failure),
                    bool(row.url),
                    bool(row.pr),
                ):
                    continue
            results[key] = row
    if unfinished:
        counts["incomplete suites"] = len(unfinished)
    return results, counts


def timing(rows, baseline):
    timed = [r for r in rows if not r.failure and r.seconds is not None]
    if baseline is None:
        if any(r.run[0] == "local" and not r.suite.startswith("run-") for r in timed):
            return None
        timed.sort(key=lambda r: r.run)
        baseline, timed = timed[:-3], timed[-3:]
    before = [r.seconds for r in baseline if not r.failure and r.seconds is not None]
    if len(before) < 3 or len(timed) < 3:
        return None
    old, new = median(before), median([r.seconds for r in timed])
    if old and new >= old * 1.2 and new - old >= 2:
        return (
            (new - old) / old,
            f"{old:g}s → {new:g}s ({len(before)} vs {len(timed)})",
            timed[-1],
        )
    return None


def section(title, lines):
    if not lines:
        return []
    return [
        "",
        f"### {title}",
        *lines[:10],
        *([f"… plus {len(lines) - 10} more"] if len(lines) > 10 else []),
    ]


def report(roots, baseline=None):
    results, counts = scan(roots)
    reference = defaultdict(list)
    if baseline:
        previous, skipped = scan(baseline)
        counts.update(skipped)
        for key, row in previous.items():
            if key not in results:
                reference[row.test, row.run[0]].append(row)
    groups = defaultdict(list)
    for row in results.values():
        groups[row.test, row.run[0]].append(row)
    lines = [
        "## Test reliability",
        "",
        f"First results {len(results)} · Runs {len({r.run for r in results.values()})}",
    ]
    if counts:
        lines.append(" · ".join(f"{k} {n}" for k, n in sorted(counts.items())))
    if not results:
        return "\n".join(lines + ["No usable first results."])

    failures, regressions, categories = [], [], Counter()
    for key, rows in sorted(groups.items()):
        (runner, name, seed, speed), source = key
        label = f"{source} {code(runner)} {code(name)}"
        if seed:
            label += f" seed {code(seed)}"
        if speed:
            label += f" speed {code(speed)}"
        bad = sorted((r for r in rows if r.failure), key=lambda r: r.run, reverse=True)
        if bad:
            categories.update(category(r.failure) for r in bad)
            status = (
                "flaky candidate"
                if len(bad) < len(rows)
                else "persistent"
                if len(bad) > 1
                else "single failure"
            )
            prs = {r.pr for r in bad if r.pr}
            causes = Counter(r.failure for r in bad)
            reason, n = causes.most_common(1)[0]
            sample = next(r for r in bad if r.failure == reason)
            evidence = [sample.evidence()]
            if len(bad) > 1:
                other = next(
                    (r for r in bad if r.pr and r.pr != sample.pr),
                    bad[-1] if sample == bad[0] else bad[0],
                )
                evidence.append(other.evidence())
            failures.append(
                (
                    len(bad),
                    f"- **{status}** {label} · {len(bad)}/{len(rows)} failed"
                    + (
                        f" across {len(prs)} known PRs"
                        if len(prs) > 1
                        else " on 1 known PR"
                        if prs
                        else ""
                    )
                    + f" · {n}× {code(reason)} · "
                    + ", ".join(evidence),
                )
            )
        delta = timing(rows, reference[key] if baseline else None)
        if delta:
            change, times, sample = delta
            regressions.append(
                (change, f"- {label} · {times} +{change:.0%} · {sample.evidence()}")
            )
    if categories:
        lines.extend(["", " · ".join(f"{k} {n}" for k, n in categories.most_common())])
    else:
        lines.append("No failures recorded.")
    lines += section("Failures by test", [s for _, s in sorted(failures, reverse=True)])
    window = "baseline vs current" if baseline else "earlier vs latest 3"
    lines += section(
        f"Slower pass medians ({window})",
        [s for _, s in sorted(regressions, reverse=True)],
    )
    return "\n".join(lines)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("roots", type=Path, nargs="+", metavar="DIR")
    parser.add_argument(
        "--baseline",
        type=Path,
        action="append",
        metavar="DIR",
        help="Separate timing reference (repeatable)",
    )
    args = parser.parse_args()
    print(report(args.roots, args.baseline))
