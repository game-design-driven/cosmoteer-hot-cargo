#!/usr/bin/env bash
# Checks the affected-test and CI change-kind rules (scripts/autotest-affected.sh, scripts/ci-change-kind.sh):
# - a change of the generated world (including Dev/TestWorld*) selects every game test at every tier;
# - shared test/runtime infrastructure escalates to "harness" in ci-change-kind.sh;
# - areas with PC-only smoke tests (Telemetry, Diplomacy, Onboarding) still select their sim tests under RUNNER=sim;
# - areas whose test prefix differs from the folder name (Storyteller, Scavenge, Stash, Cut/Weld, Missions) map cleanly;
# - an ordinary single-area change does not select the full suite.
# Usage: scripts/test-affected-world.sh. Exit code 1 when a check fails. Called by: check.yml (build job).
set -euo pipefail
cd "$(dirname "$0")/.."
source scripts/autotest-lib.sh
T="$(mktemp -d)"; trap 'rm -rf "$T"' EXIT
fail() { echo "test-affected-world: $*" >&2; exit 1; }

all=$(( $(ls tests/autotest/*.txt | wc -l) + $(coop_sessions | wc -w) ))
affected() { # affected <tier> <runner or empty> <changed file>...
  local tier="$1" runner="$2"; shift 2
  printf '%s\n' "$@" > "$T/changed"
  CHANGED_FILE="$T/changed" LIST_ONLY=1 AUTOTEST_TIER="$tier" RUNNER="$runner" scripts/autotest-affected.sh origin/main \
    | sed -n 's/^== affected[^:]*: //p'
}
count() { affected "$1" "" "${@:2}" | wc -w | tr -d ' '; }
has_test() {
  local label="$1" list="$2" want="$3"
  [[ " $list " == *" $want "* ]] || fail "$label: expected '$want' in '$list'"
}

# 1. Generated world changes (including TestWorld.cs) select every test at every tier.
galaxy_rules=$(grep -rlE 'MapGenerator' mod --include='*.rules' | head -1)
galaxy_code=$(grep -rlE ': GalaxySpawner|InitGalaxyMap' src/HotCargo src/HotCargo.Dev --include='*.cs' | head -1)
[[ -n "$galaxy_rules" && -n "$galaxy_code" ]] || fail "no galaxy rules file or galaxy code found to test with"
for tier in smoke full; do
  for f in "$galaxy_rules" "$galaxy_code" src/HotCargo.Dev/Dev/TestWorld.cs src/HotCargo.Dev/Dev/TestGalaxy.cs; do
    n=$(count "$tier" "$f")
    [[ "$n" == "$all" ]] || fail "$f at tier $tier selects $n tests, not all $all"
  done
done

# 2. Shared test/runtime infrastructure escalates to "harness" in ci-change-kind.sh.
check_kind() {
  local path="$1" want="$2" got
  got="$(printf '%s\n' "$path" | scripts/ci-change-kind.sh)"
  [[ "${got%% *}" == "$want" ]] || fail "ci-change-kind($path): expected '$want', got '$got'"
}
for f in src/HotCargo.Dev/Dev/TestWorld.cs src/HotCargo.Dev/Dev/TestGalaxy.cs src/HotCargo.Dev/Dev/Autotest.cs \
         src/HotCargo.Dev/Dev/MpAutotest.cs src/HotCargo.Dev/DevBootstrap.cs src/HotCargo/Dev/Invariants.cs \
         src/HotCargo/Core/Run.cs src/HotCargo/Content/ContentRuntime.cs src/HotCargo/Mod.cs mod/tunables.rules; do
  check_kind "$f" harness
done
check_kind src/HotCargo/Stash/StashHub.cs game
check_kind src/HotCargo.Dev/Tech/TechAutotest.cs game
check_kind mod/content/RumouredStash.cs game
check_kind README.md none

# 3. Areas whose only smoke test has "# runner: pc" still select their CI/sim tests under RUNNER=sim.
has_test "Telemetry sim" "$(affected smoke sim src/HotCargo/Telemetry/Relay.cs)" telemetry-notes
has_test "Telemetry pc" "$(affected smoke pc src/HotCargo/Telemetry/Relay.cs)" telemetry-basic
has_test "Diplomacy sim" "$(affected smoke sim src/HotCargo/Diplomacy/DiplomacyArea.cs)" diplomacy-demand-odds
has_test "Diplomacy pc" "$(affected smoke pc src/HotCargo/Diplomacy/DiplomacyArea.cs)" diplomacy-surrender
has_test "Onboarding sim" "$(affected smoke sim src/HotCargo/Onboarding/OnboardingArea.cs)" onboarding-log
has_test "Onboarding pc" "$(affected smoke pc src/HotCargo/Onboarding/OnboardingArea.cs)" onboarding-hints

# 4. Area aliases map folder names whose test prefix differs.
has_test "Storyteller" "$(affected smoke sim src/HotCargo/Storyteller/StorytellerArea.cs)" story-profile
has_test "Scavenge" "$(affected smoke sim src/HotCargo/Scavenge/ScavengeArea.cs)" scavengers-faction
has_test "Stash" "$(affected smoke sim src/HotCargo/Stash/StashHub.cs)" content-stash
has_test "Cut edit-end" "$(affected smoke sim src/HotCargo/Cut/EditEndModel.cs)" edit-end
has_test "Missions mechanics" "$(affected smoke sim src/HotCargo/Missions/MissionArea.cs)" mechanics-placement

# 5. One area file: only its tests, not all.
area=$(ls src/HotCargo/Stash/*.cs | head -1)
n=$(count smoke "$area")
(( n < all )) || fail "$area at tier smoke selects all $all tests"

# 6. HOT_CARGO_SIM_JOBS=0 is honored by sim_jobs() and makes autotest-sim.sh fail fast.
zero_jobs="$(HOT_CARGO_SIM_JOBS=0 bash -c 'source scripts/autotest-lib.sh; sim_jobs')"
[[ "$zero_jobs" == 0 ]] || fail "HOT_CARGO_SIM_JOBS=0 gave sim_jobs=$zero_jobs (expected 0)"
if HOT_CARGO_SIM_JOBS=0 scripts/autotest-sim.sh core >/dev/null 2>&1; then
  fail "autotest-sim.sh succeeded with HOT_CARGO_SIM_JOBS=0"
fi
echo "test-affected-world: ok ($all tests for world/infra escalation, area/runner mappings, sim_jobs=0 verified)"
