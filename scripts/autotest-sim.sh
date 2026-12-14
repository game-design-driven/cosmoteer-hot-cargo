#!/usr/bin/env bash
# Run autotests in the headless sim host (tools/headless-sim) on this machine (macOS or Linux, also in CI), in parallel,
# and print a summary.
# Usage: autotest-sim.sh [--mp] [timeout-per-test] [test ...]   (the first non-flag argument is the timeout only when it is a number)
# - Single-player runs reserve direct waits plus 60 s and honor a longer "# timeout: N".
# - --mp: every non-PC co-op session (mp:<session>).
# - No test names: every tests/autotest/*.txt. Co-op sessions run with their names (mp:<session>, scripts/autotest-sim-mp.sh):
#   two processes on 127.0.0.1 with the real-time clock. A session takes 2 slots and has no retry (its steps report on their own).
# - Same pass rule as autotest.sh: the log has "telename <name>", AUTOTEST DONE, and no AUTOTEST FAIL or ERROR line.
# - Same log place as the PC runner: <container>/.state/logs/<worktree>/<name>.<time>.sim.log, summary in run-sim-<time>/.
#   Each run first prunes old test output (prune_all_test_output in autotest-lib.sh) and deletes its stage copy at the end.
# - Parallel runs: the Mac sim cap (sim_jobs in autotest-lib.sh: HOT_CARGO_SIM_JOBS, else from the cores and the memory).
#   The cap is for the whole machine: runs of every worktree, and Mac screenshot games (screens.sh RUNNER=mac), share the
#   slot locks /tmp/hot_cargo_sim_slot_<n>.lock (take_sim_slots in autotest-lib.sh).
# - SIM_JITTER=<seed>: the single-player runs vary their frame length like a real machine (tools/headless-sim/Boot.cs). Use it
#   for a test that passes here and fails on the PC, and before you trust a new test that reads a value right after a command.
# Needs the game files in ../.game (scripts/pull-game.sh). Exit code 0 only if every test passed.
# Called by: agents, autotest-affected.sh and ci-sim-tests.sh (CI).
set -uo pipefail
cd "$(dirname "$0")/.." || exit 1
TIMEOUT=400 MP_ONLY=no
if [[ "${1:-}" == "--mp" ]]; then MP_ONLY=yes; shift; fi
if [[ -n "${1:-}" && "$1" != *[!0-9]* ]]; then TIMEOUT="$1"; shift; fi
source scripts/autotest-lib.sh

TESTS=()
if [[ $# -gt 0 ]]; then TESTS=("$@"); elif [[ "$MP_ONLY" == yes ]]; then
  for n in $(coop_sessions); do grep -qx '# runner: pc' "tests/autotest-mp/$n.txt" || TESTS+=("mp:$n"); done
else for t in tests/autotest/*.txt; do TESTS+=("$(basename "$t" .txt)"); done; fi
declare -A selected=()
for t in "${TESTS[@]}"; do
  [[ -n "$t" && -z "${selected[$t]:-}" ]] || { echo "autotest-sim: empty or duplicate test: $t" >&2; exit 2; }
  selected[$t]=1
  if [[ "$t" == mp:* ]]; then f="tests/autotest-mp/${t#mp:}.txt"; else f="tests/autotest/$t.txt"; fi
  if [[ -n "${CI_TESTS+set}" ]] && grep -qx '# runner: pc' "$f"; then echo "PC-only test in CI: $t" >&2; exit 2; fi
  [[ -f "$f" ]] || { echo "autotest-sim: no test $t ($f)" >&2; exit 2; }
done

JOBS="$(sim_jobs)"
if (( JOBS < 1 )); then
  echo "autotest-sim: Mac sim cap HOT_CARGO_SIM_JOBS is $JOBS; run tests on the PC (scripts/autotest-all.sh)" >&2
  exit 1
fi

prune_all_test_output
RUN_DIR="$LOG_DIR/run-sim-$(date +%Y%m%d-%H%M%S)-$$"
mkdir -p "$RUN_DIR"
test_revision "$RUN_DIR" "$TIMEOUT" "${TESTS[@]}" || exit 1
SUITE_START=$SECONDS
STAGE="$RUN_DIR/stage"
# The stage is a copy of the mod (about 7 MB); the logs stay.
trap 'rm -rf "$STAGE"' EXIT
{ dotnet build tools/headless-sim/HeadlessSim.csproj -c Release -nologo -v quiet -clp:ErrorsOnly && scripts/stage.sh "$STAGE"; } > "$RUN_DIR/build.log" 2>&1 \
  || { cat "$RUN_DIR/build.log"; echo "== build failed"; exit 1; }
echo "== build and stage: $((SECONDS - SUITE_START)) s"

# One co-op session. Prints its result line; returns 0 on a pass.
run_mp() {
  local name="${1#mp:}" t
  t="$(test_timeout "tests/autotest-mp/$name.txt" "$TIMEOUT")" || return 1
  # The real-time budget of a session: its timeout (the "# timeout:" line or the runner's), doubled. Its waits count game
  # seconds (requirement 1007), so a sim that runs at half speed on a loaded machine needs twice the wall time. Revisit if
  # sessions often run near this budget.
  SIM_STAGE="$STAGE" scripts/autotest-sim-mp.sh "tests/autotest-mp/$name.txt" "$((t * 2 + 200))" >> "$RUN_DIR/$1.out" 2>&1 || {
    if ! grep -qE "^== (result|crash|runner error):|: line [0-9]+:" "$RUN_DIR/$1.out"; then
      echo "== runner error: co-op worker exited without a verdict for $name" >> "$RUN_DIR/$1.out"
    fi
    return 1
  }
}

# One run. Prints the log path; returns 0 on a pass.
run_once() {
  local name="$1" log save lock rc=0 t0 me=$BASHPID t
  t="$(single_timeout "tests/autotest/$name.txt" "$TIMEOUT")" || return 1
  # $me: this run's process. Inside "$(...)" $BASHPID is the short-lived substitution subshell (see run_mp).
  lock="$(take_sim_slots "$me" 1)" || { echo "== runner error: no sim slot for $name" >&2; return 1; }
  t0=$SECONDS
  log="$LOG_DIR/$name.$(date +%Y%m%d-%H%M%S).$$.sim.log"
  save="$(mktemp -d)"
  { echo "telename $name"; speed_line "tests/autotest/$name.txt"; cat "tests/autotest/$name.txt"; } > "$save/script.txt"
  SIM_STAGE="$STAGE" SIM_SAVE="$save" timeout "$t" tools/headless-sim/run.sh autotest "$save/script.txt" > "$log" 2>&1 || rc=$?
  rm -rf "$lock"
  if [[ ! -s "$save/Mods/hot_cargo/csharp/hot_cargo_log.txt" ]]; then
    startup_failure "$name" "$log" "$rc" >> "$RUN_DIR/$name.out"
    if (( rc == 0 )); then rc=1; fi
  fi
  { echo; echo "=== hot_cargo_log.txt"; cat "$save/Mods/hot_cargo/csharp/hot_cargo_log.txt" 2>/dev/null; } >> "$log"
  [[ $rc -eq 124 ]] && echo "== timeout after $t s" | tee -a "$RUN_DIR/$name.out" >> "$log"
  echo "== timing $name total=$((SECONDS - t0))" | tee -a "$RUN_DIR/$name.out" >> "$log"
  rm -rf "$save"
  echo "$log"
  [[ $rc -eq 0 ]] && log_passed < "$log" && grep -qF "telename $name" "$log"
}

run_test() {
  local name="$1" log
  if [[ "$name" == mp:* ]]; then
    if run_mp "$name"; then echo "PASS $name"; else echo "FAIL $name"; fi
    return
  fi
  if log="$(run_once "$name")"; then echo "PASS $name"; return; fi
  if [[ -f "$log" ]]; then
    { echo "== AUTOTEST FAILED $name (log $log)"; failure_lines "$log"; } >> "$RUN_DIR/$name.out"
  else
    echo "== runner error: $name ended before the game log was available" >> "$RUN_DIR/$name.out"
  fi
  echo "FAIL $name"
}

{
  for t in "${TESTS[@]}"; do
    # A co-op session counts as one job here; the session runner reserves both slots.
    while [[ $(jobs -rp | wc -l) -ge $JOBS ]]; do sleep 1; done
    run_test "$t" 2>> "$RUN_DIR/$t.out" &
  done
  wait
} | tee "$RUN_DIR/summary.txt" || exit 1

record_history "$RUN_DIR" "sim-$(uname -s)" "${TESTS[@]}"
FAILED="$(grep '^FAIL ' "$RUN_DIR/summary.txt" | cut -d' ' -f2- | tr '\n' ' ')"
echo "== $(grep -c . "$RUN_DIR/summary.txt") tests, $JOBS parallel, wall $((SECONDS - SUITE_START)) s ($RUN_DIR)"
if suite_passed "$RUN_DIR/summary.txt" "${TESTS[@]}"; then echo "== all passed in the sim"; exit 0; fi
for t in "${TESTS[@]}"; do
  if ! grep -qFx "FAIL $t" "$RUN_DIR/summary.txt"; then
    grep -qFx "PASS $t" "$RUN_DIR/summary.txt" && continue
    echo "== missing result: $t"
  fi
  echo "--- $t"
  # A co-op session: its step lines and one result line with the reason.
  if [[ "$t" == mp:* ]]; then coop_failure_lines "$RUN_DIR/$t.out"; else head -40 "$RUN_DIR/$t.out"; fi
done
echo "== failed in the sim: $FAILED"
exit 1
