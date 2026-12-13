"""Report worktree overlaps and local Hot Cargo slot reservations."""

import argparse
import os
import subprocess
import sys
import time
from collections import defaultdict
from pathlib import Path


def git(root, *args):
    return os.fsdecode(
        subprocess.check_output(
            ["git", "--no-optional-locks", "--no-lazy-fetch", *args], cwd=root
        )
    )


def changed(tree, start, head):
    paths = git(tree, "diff", "--name-only", "-z", "--no-renames", start, head, "--")
    return set(paths.split("\0")) - {""}


def ownership(root):
    remote = "refs/remotes/origin/main"
    refs = git(root, "for-each-ref", "--format=%(refname)", remote).splitlines()
    base = remote if remote in refs else "refs/heads/main"
    tip = git(root, "rev-parse", base).strip()
    owners = defaultdict(list)
    trees = git(root, "worktree", "list", "--porcelain", "-z")
    count = 0
    for record in trees.rstrip("\0").split("\0\0"):
        fields = dict(field.partition(" ")[::2] for field in record.split("\0"))
        if "bare" in fields or "prunable" in fields:
            continue
        tree = Path(fields["worktree"])
        head = fields["HEAD"]
        count += 1
        # Disable rename detection so both the old and new paths count.
        status = git(tree, "status", "--porcelain=v1", "-z", "--no-renames", "-uall")
        local = {entry[3:] for entry in status.split("\0") if entry}
        ancestor = git(tree, "merge-base", tip, head).strip()
        committed = set()
        if ancestor != head:
            committed = changed(tree, ancestor, head)
            # Drop paths already identical on main after a squash or cherry-pick.
            if ancestor != tip:
                committed &= changed(tree, tip, head)
        for path in committed | local:
            kind = "local" if path in local else "committed"
            if path in local and path in committed:
                kind = "both"
            owners[path].append((tree, kind))
    print(
        f"{count} worktrees against {base.removeprefix('refs/remotes/').removeprefix('refs/heads/')}"
    )
    overlaps = current = 0
    for path, claims in sorted(owners.items()):
        if len(claims) < 2:
            continue
        overlaps += 1
        here = any(tree == root for tree, _ in claims)
        current += here
        labels = [f"{tree.name} ({kind})" for tree, kind in claims]
        print("*" if here else "-", repr(path), " | ".join(labels))
    print(f"{overlaps} overlaps, {current} in this worktree (*)")
    return current


def read(path):
    try:
        return path.read_text().strip()
    except FileNotFoundError:
        return ""


def recent(path, now):
    try:
        return now - int(path.stat().st_mtime) <= 60
    except FileNotFoundError:
        return False


def holder(lock, now):
    if not lock.is_dir():
        return None
    if (lock / "suite").is_file():
        suite = read(lock / "suite")
        until = read(lock / "until")
        if suite and until.isdecimal() and now > int(until):
            return None
        return f"suite {suite or '?'}"
    pid = read(lock / "pid")
    if not pid:
        return "pending" if recent(lock, now) else None
    if not pid.isdecimal() or not 0 < int(pid) < 2**31:
        return "unknown"
    try:
        os.kill(int(pid), 0)
    except ProcessLookupError:
        return None
    except PermissionError:
        pass
    return f"pid {pid}"


def slots(folder, prefix, now):
    held = {}
    for lock in sorted(folder.glob(prefix + "[0-9]*.lock")):
        number = lock.stem.removeprefix(prefix)
        if number.isdecimal() and (who := holder(lock, now)):
            held[number] = (read(lock / "owner"), who)
    return held


def default_sim_jobs():
    if sys.platform == "darwin":
        cores, memory = map(
            int,
            subprocess.check_output(["sysctl", "-n", "hw.ncpu", "hw.memsize"]).split(),
        )
    else:
        cores = int(subprocess.check_output(["nproc"]))
        memory = int(read(Path("/proc/meminfo")).split()[1]) * 1024
    return max(1, min(cores - 2, memory // (2 * 1024**3)))


def capacity(root):
    state = root.parent / ".state"
    settings = {}
    for line in read(state / "slots.env").splitlines():
        key, _, value = (
            line.partition("#")[0].strip().removeprefix("export ").partition("=")
        )
        if key.startswith("HOT_CARGO_"):
            settings[key] = value.strip().strip("'\"")

    def setting(name):
        key = "HOT_CARGO_" + name
        return settings.get(key, os.getenv(key, ""))

    def cap(name, default=0):
        return int(setting(name) or default)

    now = int(time.time())
    folder = Path(setting("LOCK_DIR") or "/tmp")
    pc = slots(folder, "hot_cargo_slot_", now)
    sim = slots(folder, "hot_cargo_sim_slot_", now)
    jobs = setting("SIM_JOBS")
    limit = int(jobs) if jobs.isdecimal() else default_sim_jobs()
    total = cap("SLOTS", 6)
    playing = cap("SLOTS_WHILE_PLAYING", 4)
    cache = folder / "hot_cargo_player_playing"
    player = read(cache) if recent(cache, now) else ""
    if player not in ("yes", "no"):
        player = "unknown"
    reserve = cap("INTEGRATOR_RESERVE")
    agent = cap("SLOTS_PER_AGENT")
    mine = sum(owner == str(root) for owner, _ in pc.values())

    def available(n):
        if root.name != "main" and n > reserve:
            n -= reserve
        free = min(n, total) - len(pc)
        if root.name != "main" and agent:
            free = min(free, agent - mine)
        return max(0, free)

    free = str(available(total if player == "no" else playing))
    if player == "unknown":
        free += f" playing / {available(total)} idle"
    hold = "yes" if (state / "player-hold").exists() else "no"
    main_lock = folder / "hot_cargo_main_slot.lock"
    main = holder(main_lock, now) or "free"
    if main_lock.is_dir() and not read(main_lock / "pid"):
        main = "pending"
    print(
        f"PC {len(pc)}/{total} held, free here {free}, player {player}, hold {hold}, main lock {main}"
    )
    print(f"Sim {len(sim)}/{limit} held")
    for label, locks in (("t", pc), ("sim", sim)):
        groups = defaultdict(list)
        for number in sorted(locks, key=int):
            groups[locks[number]].append(f"{label}{number}")
        for (owner, who), names in groups.items():
            print(f"  {','.join(names)} {Path(owner).name or '?'} ({who})")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--fail-on-overlap",
        action="store_true",
        help="Exit 1 for overlaps in this worktree",
    )
    args = parser.parse_args()
    try:
        root = Path(git(Path.cwd(), "rev-parse", "--show-toplevel").rstrip("\n"))
        current = ownership(root)
        capacity(root)
    except (OSError, ValueError, subprocess.CalledProcessError) as error:
        print(f"Incomplete report: {error}", file=sys.stderr)
        return 2
    return int(args.fail_on_overlap and current > 0)


if __name__ == "__main__":
    sys.exit(main())
