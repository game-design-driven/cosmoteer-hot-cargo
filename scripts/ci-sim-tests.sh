#!/usr/bin/env bash
# One CI shard of the game tests in the headless sim (.github/workflows/check.yml, job game-tests-shard).
# Usage: ci-sim-tests.sh <shard> <shards> [timeout-per-test]   (shard counts from 1)
# The planner lists co-op sessions first, then single-player tests. Deal the list round-robin across shards.
# Limit: the split counts tests, not their run times. If one shard often runs much longer than the others, revisit it.
# CI_TESTS, when set, limits the tests to these names (scripts/ci-test-set.sh, the set of the pull requests); unset runs all.
# Writes the shard's results to $GITHUB_STEP_SUMMARY when it is set. Exit code 0 only when every test of the shard passed.
set -uo pipefail
cd "$(dirname "$0")/.." || exit 1
source scripts/autotest-lib.sh
SHARD="${1:?usage: ci-sim-tests.sh <shard> <shards> [timeout]}" SHARDS="${2:?usage: ci-sim-tests.sh <shard> <shards> [timeout]}"
TIMEOUT="${3:-400}"
if [[ ! "$SHARD" =~ ^[1-9][0-9]*$ || ! "$SHARDS" =~ ^[1-9][0-9]*$ ]] || (( SHARD > SHARDS )); then
  echo "invalid shard $SHARD of $SHARDS" >&2; exit 2
fi
# The planner puts co-op first. Use the same ordered list here so each name goes to exactly one shard.
if [[ -z "${CI_TESTS+set}" ]]; then
  plan="$(GITHUB_REPOSITORY=local scripts/ci-test-set.sh --all)" || exit 1
  CI_TESTS="$(sed -n 's/^TESTS //p' <<<"$plan")"
fi
read -r -a tests <<<"$CI_TESTS"
MINE=()
for ((i = SHARD - 1; i < ${#tests[@]}; i += SHARDS)); do MINE+=("${tests[i]}"); done
echo "== frame jitter: ${SIM_JITTER:-off} (rerun a failure here with SIM_JITTER=<this seed> scripts/autotest-sim.sh <name>)"
if [[ -r /proc/meminfo ]]; then
  echo "== runner: $(nproc) cores, $(awk '/^MemTotal:/ { printf "%.1f", $2 / 1048576 }' /proc/meminfo) GB, $(sim_jobs) sims at once"
fi
echo "== shard $SHARD of $SHARDS: ${MINE[*]:-none}"
(( ${#MINE[@]} > 0 )) || { echo "empty CI shard" >&2; exit 1; }
OUT="$(mktemp)" || exit 1
trap 'rm -f "$OUT"' EXIT
# Merge queue refs end in pr-N-<sha>. Keep the source run link even when the ref is not a PR.
if [[ "${GITHUB_REF_NAME:-}" =~ /pr-([0-9]+)- ]]; then export CI_PR="${BASH_REMATCH[1]}"; fi
CI_SHARD="$SHARD" scripts/autotest-sim.sh "$TIMEOUT" "${MINE[@]}" 2>&1 | tee "$OUT"
RC=$?
if [[ -n "${GITHUB_STEP_SUMMARY:-}" ]]; then
  { echo "### Game tests, shard $SHARD of $SHARDS"; echo
    echo "Frame jitter seed: ${SIM_JITTER:-off}. Speed: ${HOT_CARGO_TEST_SPEED:-$HOT_CARGO_DEFAULT_TEST_SPEED}. Logs: game-test-logs-$SHARD."
    echo; grep -E '^(PASS|FAIL) ' "$OUT" | sed 's/^/- /'
    grep -E '^== failed|^== result: FAIL' "$OUT" | sed 's/^/- /'
    if (( RC != 0 )); then
      # Include early worker failures even when no scenario produced a verdict.
      echo
      awk '/: line [0-9]+:|^== (crash|runner error|missing result):/ && ++errors <= 20 { print "    " substr($0,1,300) }' "$OUT"
      tail -40 "$OUT" | cut -c1-300 | sed 's/^/    /'
    fi
  } >> "$GITHUB_STEP_SUMMARY"
fi
exit "$RC"
