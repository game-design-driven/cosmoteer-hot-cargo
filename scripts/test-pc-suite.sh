#!/usr/bin/env bash
# Tests the Mac side of the PC transport (pc in scripts/pc.sh) and of the PC suite runner (scripts/pc-suite.sh, the suite locks
# of autotest-lib.sh) with a stand-in for "kitshn run" and the PC: no PC, no game, no build, own lock and log folders. The
# stand-in answers each script from files that the test writes.
# Usage: test-pc-suite.sh   exit code 0 when all checks hold.
# Checks: pc streams binary stdin and stdout byte for byte, sends no stdin for /dev/null, keeps the script's exit code and
# stderr, passes kitshn's own exit code on, and turns kitshn's refusals and approval waits into exit code 3; a start hands
# the slots to the suite; a refused link and a dropped link stop the wait loudly and keep the suite and its locks; a later
# wait collects each result once and gives the verdicts; the locks end with the suite.
# Called by: CI (check.yml, build), and by hand after a change to pc.sh, pc-suite.sh or the lock code.
set -uo pipefail
cd "$(dirname "$0")/.." || exit 1
# pc sends no stdin for /dev/null: the PC calls of this test get none unless a check gives some, also in CI.
exec < /dev/null
T="$(mktemp -d)"; trap 'rm -rf "$T"' EXIT
mkdir -p "$T/locks" "$T/state" "$T/stage/build"; echo testhash > "$T/stage/hash"; : > "$T/calls"

# The stand-in for "kitshn run <machine> [-n] --intent <text> --env PC_SCRIPT=<script> -- <PC_RUN command>".
# "$STUB/fail" holds "<exit code> <message>": a kitshn failure for every call. The script decides the output: a test word for
# the pc checks, the suite calls by their text.
cat > "$T/kitshn" <<'STUB'
#!/usr/bin/env bash
set -uo pipefail
if [[ -f "$STUB/fail" ]]; then read -r code message < "$STUB/fail"; echo "$message" >&2; exit "$code"; fi
stdin=yes script=""
shift 2
while [[ $# -gt 0 && "$1" != -- ]]; do
  case "$1" in
    -n) stdin=no; shift ;;
    --env) if [[ "$2" == PC_SCRIPT=* ]]; then script="$(printf '%s' "${2#PC_SCRIPT=}" | base64 -d | iconv -f UTF-16LE -t UTF-8)"; fi; shift 2 ;;
    *) shift 2 ;;
  esac
done
prefix='$ProgressPreference = "SilentlyContinue"; '; script="${script#"$prefix"}"
echo "run stdin=$stdin" >> "$STUB/calls"
out="$(mktemp)"; rc=0
if [[ "$stdin" == yes ]]; then cat > "$out.in"; else : > "$out.in"; fi
case "$script" in
  ECHO_STDIN) cp "$out.in" "$out" ;;
  FAIL_7) printf partial > "$out"; echo boom >&2; rc=7 ;;
  *SUITE_STARTED*) gzip -t "$out.in" && tar -tf "$out.in" | grep -qx './suite.txt' || exit 1
    echo start >> "$STUB/calls"; echo "SUITE_STARTED cached build testhash" > "$out" ;;
  *'"<<<FILE "'*) tag="$(sed -n 's/.*StartsWith("\([^"]*\)\.").*/\1/p' <<<"$script")"; echo "fetch $tag" >> "$STUB/calls"; cat "$STUB/fetch-$tag" > "$out" ;;
  *'"job "'*) cat "$STUB/status" > "$out" ;;
  *suite=ended*) cat "$STUB/lock-answer" > "$out" ;;
  *Get-SlotProcess*) echo closed > "$out" ;;
  *) echo "the stand-in does not know this script" >&2; rc=1 ;;
esac
cat "$out"
rm -f "$out" "$out.in"; exit "$rc"
STUB
chmod +x "$T/kitshn"
export STUB="$T" KITSHN_CLI="$T/kitshn" PC_MACHINE=stand-in HOT_CARGO_LOCK_DIR="$T/locks" HOT_CARGO_STATE="$T/state" HOT_CARGO_LOG_DIR="$T/state/logs"
export HOT_CARGO_STAGE="$T/stage" HOT_CARGO_SLOTS=4 HOT_CARGO_SLOTS_PER_AGENT=0 HOT_CARGO_INTEGRATOR_RESERVE=0 AUTOTEST_POLL=1
source scripts/autotest-lib.sh
source scripts/pc.sh
set +e
FAILED=0
check() { if eval "$2"; then echo "  ok   $1"; else echo "  FAIL $1"; FAILED=1; fi; }
locks() { ls -d "$T"/locks/hot_cargo_slot_[0-9]*.lock 2>/dev/null | wc -l | tr -d ' '; }

echo "lock timestamps and worker exits"
mkdir "$T/probe"
check "real stat returns seconds" '[[ "$(mtime "$T/probe")" =~ ^[0-9]+$ ]]'
check "a missing path has no timestamp" '! mtime "$T/missing"'
check "a new ownerless lock stays" '! lock_is_stale "$T/probe"'
touch -t 202001010000 "$T/probe"
check "an abandoned lock expires" 'lock_is_stale "$T/probe"'
(
  stat() { echo "File: probe"; }
  ! lock_is_stale "$T/probe" || exit 1
  stat() { echo 1; return 1; }
  ! lock_is_stale "$T/probe" || exit 1
  stat() { touch "$T/probe/pid"; echo 1; }
  ! lock_is_stale "$T/probe"
) || { echo "FAIL unsafe lock cleanup"; FAILED=1; }
echo "scripts/autotest-lib.sh: line 98: File: unbound variable" > "$T/crash"
echo "== result: FAIL" >> "$T/crash"
check "shell error survives a later verdict" '[[ "$(coop_failure_lines "$T/crash")" == "$(cat "$T/crash")" ]]'
echo "launcher broke" > "$T/crash"
check "unrecognized early exit" '[[ "$(coop_failure_lines "$T/crash")" == "launcher broke" ]]'

echo "single-player limits"
printf 'wait 1.5\nWaItFor field == 1000 # default\nwaitforreal other > 0 400\n' > "$T/waits"
check "reserve all waits and command time, including the default field timeout" '[[ "$(single_timeout "$T/waits" 400)" == 522 ]]'
check "a longer caller limit wins" '[[ "$(single_timeout "$T/waits" 700)" == 700 ]]'
echo "# timeout: 800" >> "$T/waits"
check "a longer script limit wins" '[[ "$(single_timeout "$T/waits" 700)" == 800 ]]'

echo "sim slot recovery"
stale="$T/locks/hot_cargo_sim_slot_1.lock"
mkdir "$stale"
bash -c 'exit 0' & dead=$!; wait "$dead"
echo "$dead" > "$stale/pid"
pair="$(HOT_CARGO_SIM_JOBS=2 take_sim_slots "$$" 2)"
check "a dead sim releases its slot for a pair" '[[ "$pair" == "$stale $T/locks/hot_cargo_sim_slot_2.lock" && "$(cat "$stale/pid")" == "$$" ]]'

echo "pc"
head -c 300000 /dev/urandom > "$T/data"
OUT="$(pc ECHO_STDIN < "$T/data" | shasum -a 256)"
check "binary stdin streams to the script and its stdout comes back, byte for byte" '[[ "$OUT" == "$(shasum -a 256 < "$T/data")" && "$(tail -1 "$T/calls")" == "run stdin=yes" ]]'
pc FAIL_7 < /dev/null > "$T/out" 2> "$T/err"; RC=$?
check "no stdin for /dev/null; the script's exit code, stdout and stderr" '[[ $RC == 7 && "$(cat "$T/out")" == partial && "$(cat "$T/err")" == boom && "$(tail -1 "$T/calls")" == "run stdin=no" ]]'
RCS=""
for fail in "255 kitshn: exec.run: The attestation is not valid: the token expired. (refused)." \
  "255 kitshn: exec.run: Refused: needs control on card:stand-in. (refused)." "255 kitshn: exec.run: kitshn is paused. (paused)." \
  "1 kitshn: KITSHN_ATTEST_FILE names $T/attest, which cannot be read: ENOENT: no such file or directory" \
  "1 kitshn: not signed in to https://kitshn.example. (Scripts and CI: set KITSHN_TOKEN, KITSHN_ATTEST or KITSHN_ATTEST_FILE instead.)" \
  "3 kitshn: exec.run waits for approval. Approve it here: https://kitshn.example/ask/a1"; do
  echo "$fail" > "$T/fail"; pc x 2> /dev/null; RCS+="$?"
done
echo "255 kitshn: exec.run: The machine stand-in is offline. (offline)." > "$T/fail"; pc x 2> /dev/null; RC=$?; rm "$T/fail"
check "exit code 3 for a refusal or an approval wait, kitshn's 255 for an offline PC" '[[ "$RCS" == 333333 && $RC == 255 ]]'

echo "start"
echo "suite=open" > "$T/lock-answer"
ID="$(scripts/pc-suite.sh start 100 core mp:coop-core 2> "$T/start.err")"
check "the start prints the suite id" '[[ -n "$ID" ]]'
check "the suite holds 3 slots (the session's 2, and 1 more that was free)" '[[ "$(locks)" == 3 ]]'
LOCK="$(ls -d "$T"/locks/hot_cargo_slot_[0-9]*.lock | head -1)"
check "a suite lock names the suite, and its holder process lives after the start ended" '[[ "$(cat "$LOCK/suite")" == "$ID" ]] && kill -0 "$(cat "$LOCK/pid")"'
check "a suite lock holds while the suite runs" '! lock_is_stale "$LOCK"'
HOLDER="$(cat "$LOCK/pid")"

echo "wait while the PC refuses the calls (the turn is not active)"
echo "1 kitshn: KITSHN_ATTEST_FILE names $T/attest, which cannot be read: ENOENT: no such file or directory" > "$T/fail"
OUT="$(scripts/pc-suite.sh wait "$ID" 5 2>&1)"; RC=$?
rm "$T/fail"
check "exit code 3" '[[ $RC == 3 ]]'
check "the output says LINK REFUSED and how to collect the results" '[[ "$OUT" == *"LINK REFUSED"* && "$OUT" == *"pc-suite.sh wait $ID"* ]]'
check "the suite keeps its slots" '[[ "$(locks)" == 3 ]]'

echo "wait while the link is down"
echo "255 kitshn: exec.run: The machine stand-in is offline. (offline)." > "$T/fail"
OUT="$(scripts/pc-suite.sh wait "$ID" 2 2>&1)"; RC=$?
rm "$T/fail"
check "exit code 124, the suite runs on" '[[ $RC == 124 && "$OUT" == *"trying again"* ]]'
check "the suite keeps its slots" '[[ "$(locks)" == 3 ]]'

echo "wait while the suite runs: one result is ready"
printf 'suite=running\njob core\n' > "$T/status"
printf '<<<FILE core.1.host.log>>>\nlegacy byte: \377\n12:00:00 INFO AUTOTEST line 1: telename core\n12:00:09 INFO AUTOTEST DONE\n<<<FILE core.1.timing>>>\nwait=0 deploy=1 start=2 script=3 teardown=0 total=6\n<<<FILE core.done>>>\nattempts=1 slots=t1\n' > "$T/fetch-core"
OUT="$(scripts/pc-suite.sh wait "$ID" 2 2>&1)"; RC=$?
check "the result is collected, the wait goes on (exit code 124)" '[[ $RC == 124 && "$OUT" == *"PASS core"* ]]'

echo "a later wait, after the suite ended"
printf 'suite=done\njob core\njob mp-coop-core\n' > "$T/status"
printf '<<<FILE mp-coop-core.1.deploy.log>>>\nstart of slot t2 failed: no memory\n<<<FILE mp-coop-core.done>>>\nattempts=1 slots=t2-t3\n' > "$T/fetch-mp-coop-core"
OUT="$(scripts/pc-suite.sh wait "$ID" 30 2>&1)"; RC=$?
check "exit code 1: the session failed" '[[ $RC == 1 && "$OUT" == *"FAIL mp:coop-core"* && "$OUT" == *"== failed: mp:coop-core"* ]]'
check "each result is fetched once" '[[ "$(grep -c "^fetch core$" "$T/calls")" == 1 && "$(grep -c "^fetch mp-coop-core$" "$T/calls")" == 1 ]]'
check "the summary has both tests" '[[ "$(sort "$T"/state/logs/run-*/summary.txt | tr "\n" ,)" == "FAIL mp:coop-core,PASS core," ]]'
check "the slots are free and the holder is gone" '[[ "$(locks)" == 0 ]] && ! kill -0 "$HOLDER" 2>/dev/null'
OUT="$(scripts/pc-suite.sh wait "$ID" 30 2>&1)"; RC=$?
check "one more wait prints the same verdict with no PC call" '[[ $RC == 1 && "$(grep -c "^fetch" "$T/calls")" == 2 ]]'

echo "suite verdict"
printf 'PASS two\nPASS one\n' > "$T/results"
check "completion order does not matter" 'suite_passed "$T/results" one two'
for bad in '' 'PASS one' 'PASS one\nPASS one' 'PASS one\nFAIL two' 'PASS one\nFLAKY two' 'PASS one\nPASS two\nPASS extra'; do
  printf '%b\n' "$bad" > "$T/results"
  check "reject incomplete or contradictory results ($bad)" '! suite_passed "$T/results" one two >/dev/null'
done
for state in done stopped deadline dead missing failed; do
  dir="$T/state/logs/run-$state"
  mkdir -p "$dir"
  echo "$state" > "$dir/suite"
  echo "$state" > "$dir/ended"
  echo "core 1 100 core core" > "$dir/jobs.txt"
  echo "PASS core" > "$dir/summary.txt"
  echo "$state" > "$dir/pass-sha"
  scripts/pc-suite.sh wait "$state" >/dev/null; RC=$?
  if [[ "$state" == done ]]; then check "completed suite records a pass" '[[ $RC == 0 && -f "$T/state/autotest_pass_$state" ]]'
  else check "$state blocks a pass even with clean logs" '[[ $RC == 1 && ! -f "$T/state/autotest_pass_$state" ]]'; fi
done

echo "deadline wins over a late completion"
for reason in startup-timeout script-timeout; do
  ID="$(scripts/pc-suite.sh start 100 core 2> "$T/start.err")"
  printf 'suite=done\njob core\n' > "$T/status"
  printf '<<<FILE core.1.host.log>>>\ntelename core\nAUTOTEST DONE\n<<<FILE core.done>>>\nattempts=1 slots=t1 reason=%s\n' "$reason" > "$T/fetch-core"
  OUT="$(scripts/pc-suite.sh wait "$ID" 10 2>&1)"; RC=$?
  check "$reason suppresses success" '[[ "$OUT" != *"AUTOTEST OK"* ]]'
  check "$reason prevents a pass and appears in the report" '[[ $RC == 1 && "$OUT" == *"$reason"* ]]'
done

ID="$(scripts/pc-suite.sh start 100 mp:coop-core 2> "$T/start.err")"
printf 'suite=done\njob mp-coop-core\n' > "$T/status"
printf '<<<FILE mp-coop-core.done>>>\nattempts=1 slots=t2-t3 reason=startup-timeout\n' > "$T/fetch-mp-coop-core"
OUT="$(scripts/pc-suite.sh wait "$ID" 10 2>&1)"; RC=$?
check "session report names the expired phase" '[[ $RC == 1 && "$OUT" == *"== result: FAIL: startup-timeout"* ]]'

echo "a suite that nobody collects"
ID="$(scripts/pc-suite.sh start 100 core 2> "$T/start.err")"
LOCK="$(ls -d "$T"/locks/hot_cargo_slot_[0-9]*.lock | head -1)"
check "its lock holds while it runs" '! lock_is_stale "$LOCK"'
echo "suite=ended" > "$T/lock-answer"; rm -f "$T"/locks/hot_cargo_suite_*.checked
check "its lock ends when the suite ended on the PC" 'lock_is_stale "$LOCK"'
echo "suite=open" > "$T/lock-answer"; rm -f "$T"/locks/hot_cargo_suite_*.checked; echo 1 > "$LOCK/until"
check "its lock ends at its time limit" 'lock_is_stale "$LOCK"'

kill "$(cat "$LOCK/pid" 2>/dev/null)" 2>/dev/null
if [[ $FAILED -eq 0 ]]; then echo "== pc suite test: all checks hold"; else echo "== pc suite test: FAILED"; cat "$T/start.err"; fi
exit $FAILED
