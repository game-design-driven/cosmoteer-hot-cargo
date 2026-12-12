#!/usr/bin/env bash
# Exercise the actual CI plan and shard runner without the game or a network connection.
set -euo pipefail
cd "$(dirname "$0")/.."
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
mkdir -p "$tmp/repo/scripts"
cp scripts/{ci-sim-tests,autotest-lib}.sh "$tmp/repo/scripts"
cat > "$tmp/repo/scripts/autotest-sim.sh" <<'STUB'
#!/usr/bin/env bash
shift
printf '%s\n' "$@" >> "$selected"
exit "${worker_exit:-0}"
STUB
chmod +x "$tmp/repo/scripts/autotest-sim.sh"
plan="$(GITHUB_REPOSITORY=local scripts/ci-test-set.sh --all)"
export CI_TESTS
CI_TESTS="$(sed -n 's/^TESTS //p' <<<"$plan")"
shards="$(sed -n 's/^SHARDS //p' <<<"$plan")"
export selected="$tmp/selected"
unset GITHUB_STEP_SUMMARY
runner="$tmp/repo/scripts/ci-sim-tests.sh"
for ((i = 1; i <= shards; i++)); do "$runner" "$i" "$shards" > /dev/null; done
# Derive the expected inventory from the test files independently of the planner.
for file in tests/autotest{,-mp}/*.txt; do
  [[ "$file" == tests/autotest-mp/client.txt ]] && continue
  grep -qx '# runner: pc' "$file" && continue
  name="${file##*/}"
  if [[ "$file" == tests/autotest-mp/* ]]; then printf 'mp:'; fi
  echo "${name%.txt}"
done | sort > "$tmp/expected"
diff -u "$tmp/expected" <(sort "$selected")
if worker_exit=1 "$runner" 1 1 >/dev/null; then echo "lost worker failure"; exit 1; fi
if CI_TESTS="" "$runner" 1 1 >/dev/null 2>&1; then echo "accepted an empty shard"; exit 1; fi
if "$runner" 2 1 >/dev/null 2>&1; then echo "accepted an invalid shard"; exit 1; fi
echo "test-ci-shards: every sim test exactly once across $shards shards"
