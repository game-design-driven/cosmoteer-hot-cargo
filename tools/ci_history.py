"""Fetch compact first-attempt records for the recent reliability report. No game logs or archive paths are extracted."""

import json
import os
import subprocess
import sys
from io import BytesIO
from pathlib import Path
from zipfile import ZipFile


def fetch(path):
    return subprocess.check_output(
        ["gh", "api", f"repos/{os.environ['GITHUB_REPOSITORY']}/actions/{path}"]
    )


def collect(target):
    # Scan the newest page only. Fetch at most 30 shards. The artifact archive remains available for 90 days.
    count = 0
    target.mkdir(parents=True, exist_ok=True)
    for item in json.loads(fetch("artifacts?per_page=100"))["artifacts"]:
        if item["expired"] or not item["name"].startswith("test-history-1-"):
            continue
        if item["size_in_bytes"] > 2_000_000:
            raise ValueError("oversized history archive")
        with ZipFile(BytesIO(fetch(f"artifacts/{int(item['id'])}/zip"))) as archive:
            entries = archive.infolist()
            if (
                len(entries) != 1
                or entries[0].file_size > 2_000_000
                or not entries[0].filename.endswith(".history.txt")
            ):
                raise ValueError("expected one compact history file")
            record = archive.read(entries[0])
            data = json.loads(record)
            run_id = int(item["workflow_run"]["id"])
            if not data["suite"].startswith(f"{run_id}-1-"):
                raise ValueError("history does not match its run")
            (target / f"{int(item['id'])}.history.txt").write_bytes(record)
        count += 1
        if count == 30:
            break
    print(f"Collected {count} recent shard records")


if __name__ == "__main__":
    collect(Path(sys.argv[1]))
