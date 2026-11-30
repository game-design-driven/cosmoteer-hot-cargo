#!/usr/bin/env bash
# Spec 2654, 2660: tools/content-check passes Hot Cargo's own content and finds the error of each bad fixture in tests/content.
# Needs a Release build of src/HotCargo. CI runs it in the build job.
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet build tools/content-check/content-check.csproj -c Release -nologo -v quiet -clp:ErrorsOnly
run() { dotnet tools/content-check/bin/Release/net10.0/content-check.dll "$@"; }
run mod/content
declare -A expect=(
  [random]="content may not use System.Random"
  [interpolation]="an interpolated string builds a plain string"
  [undefined]="has no definition"
  [typo]="does not contain a definition for 'PoiTargetAreaa'"
  [hidden]="the step is hidden and no earlier step of its branch starts it"
  [gamble]="needs Gamble = true"
)
for case in "${!expect[@]}"; do
  run "tests/content/$case" --mod test.bad --expect-error "${expect[$case]}" > /dev/null || { echo "test-content-check: FAIL $case: no error '${expect[$case]}'"; run "tests/content/$case" --mod test.bad || true; exit 1; }
  echo "test-content-check: ok $case"
done
