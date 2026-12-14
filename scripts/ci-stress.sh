#!/usr/bin/env bash
# Plan a single loaded shard. No retry. Co-op uses real time, single-player uses seeded frame jitter.
set -euo pipefail
cd "$(dirname "$0")/.."
sessions=(coop-scavenge coop-tech-left coop-economy-trade coop-telemetry coop-events-world coop-sharedchoice-restore)
singles=(missions-withdraw core-reload onboarding-hints events-ship-pages ai-learn shipai-formation ui-rows-fit)
tests=()
for session in "${sessions[@]}"; do tests+=("mp:$session"); done
tests+=("${singles[@]}")
plan="$(GITHUB_REPOSITORY=local scripts/ci-test-set.sh --all)"
allowed="$(sed -n 's/^TESTS //p' <<<"$plan")"
for test in "${tests[@]}"; do
  [[ " $allowed " == *" $test "* ]] || { echo "Missing CI stress case $test" >&2; exit 1; }
done
echo "== Scheduled stress tests"
echo "TESTS ${tests[*]}"
echo "SHARDS 1"
echo "FULL no"
