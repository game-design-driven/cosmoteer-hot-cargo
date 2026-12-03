#!/usr/bin/env bash
# Run the autotests that the changes since a base commit touch, in parallel (through autotest-all.sh).
# Usage: autotest-affected.sh [--detach] [base-ref] [timeout-per-test]   (base default: origin/main)
#        LIST_ONLY=1 autotest-affected.sh ...   prints the tests and runs nothing.
#        COMMITTED_ONLY=1 ignores uncommitted changes.
#        RUNNER=pc keeps only the affected tests that CI does not run (the line "# runner: pc"); RUNNER=sim only the others.
#        LIST_ONLY=1 RUNNER=pc autotest-affected.sh   the tests outside CI that a PR's owner checks before auto-merge.
#        CHANGED_FILE=<file> reads the changed paths from that file (one per line) in place of git; CI uses it with the
#        file list of a pull request (scripts/ci-test-set.sh).
# --detach: only start. The PC tests run as a suite on the PC (collect: scripts/pc-suite.sh wait), the Mac tests in their
#   own session (scripts/detach.sh; wait: scripts/suite-wait.sh <log>).
# Runner: tests run on this Mac (scripts/autotest-sim.sh; co-op sessions as two sim processes on 127.0.0.1), and tests with
# the line "# runner: pc" on the PC (scripts/autotest-all.sh), both at the same time. On macOS, the script prints explicit
# Mac-vs-PC routing and warns before sending any test to the shared Windows PC (pass RUNNER=sim to skip PC tests).
#   AUTOTEST_SIM=0 runs every test on the PC.
#   Without dotnet or the game files on the Mac (scripts/pull-game.sh), every test falls back to the PC with a warning.
# Rule, derived from the folder names (plus explicit aliases where test prefixes differ):
# - A changed file under src/HotCargo/<A>/<B>/... or mod/<a>/<b>/... touches the areas a, b (lowercase).
# - An area runs the single-player tests named "<area>-*.txt" and every co-op session with a "step <area>.<name>" line.
#   Aliases: storyteller -> story, scavenge -> scavengers, stash -> content-stash + content.stash, cut/weld -> edit, missions -> mechanics.
# - A changed test script runs itself. A changed generic co-op client (tests/autotest-mp/client.txt) runs every session.
# - Docs (*.md, docs/), CI (.github/), scripts and unit tests (tests/HotCargo.Tests) add no autotest beyond core.
# - A mod rules file that overrides the vanilla system generation (OverrideIn "<modes/career/sectors/...") or that rules of
#   another area reference (for example contracts/system_scale.rules) changes every system, so it runs the full suite.
# - A change of the generated world (including Dev/TestWorld* and Dev/TestGalaxy*) runs every test, at every tier (WORLD below):
#   most tests start in that world, so a change there can break any of them (issue 383, PR #452). Rule, from the path or file
#   contents (the changed version or the version on BASE): Dev/TestWorld*, Dev/TestGalaxy*, a rules file that makes a galaxy
#   ("MapGenerator") or overrides the vanilla system generation (OverrideIn "<modes/career/sectors/"), or C# code that is a
#   galaxy spawner (": GalaxySpawner") or patches the galaxy start (InitGalaxyMap).
# - Shared runtime/test infrastructure (Core/*, Content/* engine, mod/content/Shared/*, Dev/Autotest*, Dev/MpAutotest*,
#   Dev/Invariants*, shared UI, root files, or a folder with no tests of its own) runs the full suite (all smoke tests at
#   tier smoke locally; CI ci-change-kind.sh escalates them to every CI test).
# The "core" smoke test always runs.
# Tiers (tests/TIERS.md): AUTOTEST_TIER=smoke (default) or full.
# - smoke: an area runs only its tests with the line "# tier: smoke" (evaluated separately for sim and PC tests so a PC-only
#   smoke test never hides an area's sim tests), and every co-op session with a step of the area. "Full suite" runs every
#   smoke test: single player, and the co-op sessions with the line.
# - full: the rules above without the filter.
# Exit code 0 when every test passed, nothing ran or LIST_ONLY=1; 1 when a test failed; 2 for a bad AUTOTEST_TIER or RUNNER.
# Called by: agents before a push, check.yml (LIST_ONLY=1 RUNNER=pc), and ci-test-set.sh (CHANGED_FILE).
set -euo pipefail
cd "$(dirname "$0")/.."
source scripts/autotest-lib.sh
DETACH=no
if [[ "${1:-}" == "--detach" ]]; then DETACH=yes; shift; fi
BASE="${1:-origin/main}"
TIMEOUT="${2:-400}"

# Committed changes since BASE, plus uncommitted ones unless COMMITTED_ONLY=1.
if [[ -n "${CHANGED_FILE:-}" ]]; then CHANGED="$(sort -u "$CHANGED_FILE")"
else
  CHANGED="$( { git diff --name-only "$BASE"...HEAD
    if [[ "${COMMITTED_ONLY:-}" != 1 ]]; then git diff --name-only HEAD; git ls-files --others --exclude-standard; fi; } | sort -u)"
fi
TESTS=("core")
FULL=no
WORLD=no
TIER="${AUTOTEST_TIER:-smoke}"
[[ "$TIER" == smoke || "$TIER" == full ]] || { echo "AUTOTEST_TIER must be smoke or full (got '$TIER')" >&2; exit 2; }
smoke() { grep -qx '# tier: smoke' "$1"; }
add() { local x; for x in "${TESTS[@]}"; do [[ "$x" == "$1" ]] && return; done; TESTS+=("$1"); }

# Adds the tests of one prefix (single-player "<prefix>-*.txt" and co-op "step <prefix>."); returns 1 when it has none.
# Smoke tier is checked separately for sim and PC tests so a PC-only smoke test never hides an area's CI/sim tests
# (Telemetry, Diplomacy, Onboarding).
add_prefix() {
  local area found=1 f
  area="$(tr '[:upper:]' '[:lower:]' <<<"$1")"
  local sim_smoke_only=no pc_smoke_only=no
  if [[ "$TIER" == smoke ]]; then
    for f in tests/autotest/"$area"-*.txt; do
      [[ -f "$f" ]] || continue
      if smoke "$f"; then
        if grep -qx '# runner: pc' "$f"; then pc_smoke_only=yes; else sim_smoke_only=yes; fi
      fi
    done
  fi
  for f in tests/autotest/"$area"-*.txt; do
    [[ -f "$f" ]] || continue
    found=0
    if grep -qx '# runner: pc' "$f"; then
      if [[ "$pc_smoke_only" == no ]] || smoke "$f"; then add "$(basename "$f" .txt)"; fi
    else
      if [[ "$sim_smoke_only" == no ]] || smoke "$f"; then add "$(basename "$f" .txt)"; fi
    fi
  done
  for n in $(coop_sessions); do grep -qE "^(@[0-9]+p )?step $area\." "tests/autotest-mp/$n.txt" && { add "mp:$n"; found=0; }; done
  return $found
}

# Adds the tests of an area folder, plus any test prefix whose name differs from the folder name.
add_area() {
  local area found=1
  area="$(tr '[:upper:]' '[:lower:]' <<<"$1")"
  add_prefix "$area" && found=0
  case "$area" in
    storyteller) add_prefix story && found=0 ;;
    scavenge) add_prefix scavengers && found=0 ;;
    stash)
      [[ -f tests/autotest/content-stash.txt ]] && { add content-stash; found=0; }
      for n in $(coop_sessions); do grep -qE '^(@[0-9]+p )?step content\.stash\b' "tests/autotest-mp/$n.txt" && { add "mp:$n"; found=0; }; done ;;
    cut|weld) add_prefix edit && found=0 ;;
    missions) add_prefix mechanics && found=0 ;;
  esac
  return $found
}

# world_change <path>: true when the file makes or changes the generated world (see the rule list at the top).
world_change() {
  local path="$1" text
  case "$path" in
    src/HotCargo/Dev/TestWorld*|src/HotCargo/Dev/TestGalaxy*|src/HotCargo.Dev/Dev/TestWorld*|src/HotCargo.Dev/Dev/TestGalaxy*) return 0 ;;
  esac
  text="$( { [[ -f "$path" ]] && cat "$path"; git show "$BASE:$path" 2>/dev/null; } || true)"
  case "$path" in
    *.rules) grep -qE 'MapGenerator|OverrideIn = "<modes/career/sectors/' <<<"$text" ;;
    *.cs) grep -qE ': GalaxySpawner|InitGalaxyMap' <<<"$text" ;;
    *) return 1 ;;
  esac
}

# shared_rules <path>: true when a mod rules file changes every system (see the rule list at the top).
shared_rules() {
  local path="$1" rel area
  [[ -f "$path" ]] || return 1
  rel="${path#mod/}"; area="${rel%%/*}"
  grep -q 'OverrideIn = "<modes/career/sectors/' "$path" && return 0
  grep -rlF --include='*.rules' "$rel>" mod | grep -qv "^mod/$area/"
}

while IFS= read -r path; do
  [[ -z "$path" ]] && continue
  world_change "$path" && WORLD=yes
  case "$path" in
    *.md|docs/*|tests/HotCargo.Tests/*|tests/screens/*|tests/balance/*|tests/runmodes/*|tools/*|.claude/*|.github/*) ;;
    # Test and tool scripts do not change the game; the core smoke test (always in the list) runs them.
    scripts/*) ;;
    tests/autotest/*.txt) [[ -f "$path" ]] && add "$(basename "$path" .txt)" ;;
    tests/autotest-mp/client.txt) for n in $(coop_sessions); do add "mp:$n"; done ;;
    tests/autotest-mp/*.txt) [[ -f "$path" ]] && add "mp:$(basename "$path" .txt)" ;;
    src/HotCargo/Core/*|src/HotCargo/Content/*|mod/content/Shared/*) FULL=yes ;;
    src/HotCargo/Dev/Invariants*|src/HotCargo/Dev/DesyncLog.cs|src/HotCargo/Dev/WorldHash.cs) FULL=yes ;;
    src/HotCargo.Dev/Dev/Autotest*|src/HotCargo.Dev/Dev/MpAutotest*|src/HotCargo.Dev/Dev/Invariants*|src/HotCargo.Dev/DevBootstrap.cs|src/HotCargo.Dev/HotCargo.Dev.csproj) FULL=yes ;;
    src/HotCargo.Dev/Dev/Playthrough.cs) add core-playthrough ;;
    src/HotCargo.Dev/Dev/ShipCheckAutotest.cs) add core-ships ;;
    mod/*/*.rules) shared_rules "$path" && FULL=yes ;&
    src/HotCargo/*/*|src/HotCargo.Dev/*/*|mod/*/*)
      rest="${path#src/HotCargo.Dev/}"; rest="${rest#src/HotCargo/}"; rest="${rest#mod/}"
      dirs="$(dirname "$rest")"
      any=no
      IFS='/' read -r -a parts <<<"$dirs"
      for part in "${parts[@]}"; do add_area "$part" && any=yes; done
      [[ "$any" == no ]] && FULL=yes ;;
    *) FULL=yes ;;
  esac
done <<<"$CHANGED"

if [[ "$WORLD" == yes ]]; then
  echo "== the generated world changed: every test, at every tier"
  FULL=yes
elif [[ "$FULL" == yes && "$TIER" == smoke ]]; then
  FULL=no
  for f in tests/autotest/*.txt; do if smoke "$f"; then add "$(basename "$f" .txt)"; fi; done
  for n in $(coop_sessions); do if smoke "tests/autotest-mp/$n.txt"; then add "mp:$n"; fi; done
  echo "== shared code changed: every smoke test"
fi
if [[ "$FULL" == yes ]]; then
  echo "== shared code changed: full suite"
  TESTS=()
  for f in tests/autotest/*.txt; do TESTS+=("$(basename "$f" .txt)"); done
  for n in $(coop_sessions); do TESTS+=("mp:$n"); done
fi
# RUNNER=pc keeps the affected tests that CI does not run (the line "# runner: pc"); RUNNER=sim keeps the others.
test_file() { if [[ "$1" == mp:* ]]; then echo "tests/autotest-mp/${1#mp:}.txt"; else echo "tests/autotest/$1.txt"; fi; }
if [[ -n "${RUNNER:-}" ]]; then
  [[ "$RUNNER" == pc || "$RUNNER" == sim ]] || { echo "RUNNER must be pc or sim (got '$RUNNER')" >&2; exit 2; }
  KEPT=()
  for t in "${TESTS[@]}"; do
    if grep -qx '# runner: pc' "$(test_file "$t")"; then [[ "$RUNNER" == pc ]] && KEPT+=("$t"); else [[ "$RUNNER" == sim ]] && KEPT+=("$t"); fi
  done
  TESTS=("${KEPT[@]+"${KEPT[@]}"}")
fi
echo "== affected${RUNNER:+ (runner $RUNNER)}: ${TESTS[*]:-none}"
[[ "${LIST_ONLY:-}" == 1 ]] && exit 0
[[ ${#TESTS[@]} -gt 0 && -n "${TESTS[0]}" ]] || { echo "== nothing to run"; exit 0; }

sim_missing_reason() {
  if (( $(sim_jobs) < 1 )); then echo "HOT_CARGO_SIM_JOBS=0"; return 0; fi
  if ! command -v dotnet >/dev/null; then echo "dotnet is not on PATH"; return 0; fi
  if [[ -z "$(find ../.game/Data -name '*.ship.png' -print -quit 2>/dev/null)" ]]; then echo "no game files in ../.game/Data (run scripts/pull-game.sh)"; return 0; fi
  return 1
}
warn_pc_routing() {
  local reason="$1" count="$2" list="$3"
  if [[ "$(uname)" == Darwin ]]; then
    echo "== WARNING (macOS -> shared Windows PC): sending $count test(s) to the PC ($reason): $list" >&2
    echo "==   Pass RUNNER=sim to run Mac headless sim tests only, or LIST_ONLY=1 to preview." >&2
  fi
}

sim_miss=""
if [[ "${AUTOTEST_SIM:-1}" == 0 ]] || sim_miss="$(sim_missing_reason)"; then
  if [[ "${AUTOTEST_SIM:-1}" == 0 ]]; then
    echo "== routing: shared Windows PC only (AUTOTEST_SIM=0): ${TESTS[*]}"
    warn_pc_routing "AUTOTEST_SIM=0" "${#TESTS[@]}" "${TESTS[*]}"
  else
    echo "== routing: Mac headless sim unavailable ($sim_miss); falling back to shared Windows PC: ${TESTS[*]}"
    warn_pc_routing "Mac sim unavailable: $sim_miss" "${#TESTS[@]}" "${TESTS[*]}"
  fi
  if [[ "$DETACH" == yes ]]; then exec scripts/autotest-all.sh --detach "$TIMEOUT" "${TESTS[@]}"; fi
  exec scripts/autotest-all.sh "$TIMEOUT" "${TESTS[@]}"
fi

MAC=() PC=()
for t in "${TESTS[@]}"; do
  if ! grep -qx '# runner: pc' "$(test_file "$t")"; then MAC+=("$t"); else PC+=("$t"); fi
done
echo "== routing: Mac headless sim (${#MAC[@]}): ${MAC[*]:-none}"
echo "== routing: shared Windows PC (${#PC[@]}): ${PC[*]:-none}"
if [[ ${#PC[@]} -gt 0 ]]; then
  warn_pc_routing "# runner: pc" "${#PC[@]}" "${PC[*]}"
fi
if [[ "$DETACH" == yes ]]; then
  # The PC suite needs this turn only for its start; the Mac tests run in their own session.
  if [[ ${#PC[@]} -gt 0 ]]; then scripts/autotest-all.sh --detach "$TIMEOUT" "${PC[@]}" || exit $?; fi
  if [[ ${#MAC[@]} -gt 0 ]]; then
    LOG="$(scripts/detach.sh "autotest-sim-$(basename "$PWD")" scripts/autotest-sim.sh "$TIMEOUT" "${MAC[@]}")"
    echo "== the Mac tests run detached. Wait for them: scripts/suite-wait.sh $LOG"
  fi
  exit 0
fi
if [[ ${#MAC[@]} -eq 0 && ${#PC[@]} -gt 0 ]]; then
  exec scripts/autotest-all.sh "$TIMEOUT" "${PC[@]}"
fi
PC_OUT="$(mktemp)" PC_PID="" rc=0
if [[ ${#PC[@]} -gt 0 ]]; then scripts/autotest-all.sh "$TIMEOUT" "${PC[@]}" > "$PC_OUT" 2>&1 & PC_PID=$!; fi
MAC_OUT="$(mktemp)"
if [[ ${#MAC[@]} -gt 0 ]]; then scripts/autotest-sim.sh "$TIMEOUT" "${MAC[@]}" 2>&1 | tee "$MAC_OUT" || rc=1; fi
if [[ -n "$PC_PID" ]]; then
  echo "== waiting for the PC tests"
  wait "$PC_PID" || rc=1
  cat "$PC_OUT"
fi
# One line with every failed test, in the format of autotest-all.sh.
FAILED="$(grep -h '^FAIL ' "$MAC_OUT" "$PC_OUT" | cut -d' ' -f2- | tr '\n' ' ' || true)"
rm -f "$MAC_OUT" "$PC_OUT"
if [[ $rc -ne 0 ]]; then echo "== failed: ${FAILED% } (Mac and PC)"; exit 1; fi
echo "== all affected tests passed"
