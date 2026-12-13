#!/usr/bin/env bash
# Coordinator's agent watch: one compact line per agent worktree, plus the slot and main-slot locks.
# ownership.py reports live reservations by checkout. Below it show commit age, push state,
# dirty file count and PC link refusals in the five newest logs.
# Usage: agent-watch.sh   (from any worktree; it reads the container folder that holds .bare)
# This command only reads state.
# Called by: the coordinator, by hand or from a scheduled check (hot-cargo-coordinate skill).
set -uo pipefail
cd "$(dirname "$0")/.." || exit 1
uv run tools/ownership.py || exit 2
cd .. || exit 1
now=$(date +%s)
for w in $(git --git-dir .bare worktree list --porcelain | awk '/^worktree /{print $2}' | xargs -n1 basename); do
  [[ "$w" == .bare || "$w" == play ]] && continue
  [[ -d "$w" ]] || continue
  last=$(git -C "$w" log -1 --format=%ct 2>/dev/null || echo "$now")
  pushed=$(git -C "$w" status -sb 2>/dev/null | head -1 | grep -o 'ahead [0-9]*' || true)
  dirty=$(git -C "$w" status --porcelain 2>/dev/null | wc -l | tr -d ' ')
  refused=$(ls -t "$(pwd)/.state/logs/$w"/*.log 2>/dev/null | head -5 | xargs grep -l "LINK REFUSED\|kitshn refused the PC call" 2>/dev/null | wc -l | tr -d ' ')
  printf "  %-16s commit %4dm ago  %-9s dirty %-3s refused-logs %s\n" "$w" $(( (now - last) / 60 )) "${pushed:-pushed}" "$dirty" "$refused"
done
