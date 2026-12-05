#!/usr/bin/env bash
# Tests the Mac side of the PC transport (pc in scripts/pc.sh) and of the PC suite runner (scripts/pc-suite.sh, the suite locks
# of autotest-lib.sh) with a stand-in for kitshn and the PC: no PC, no game, no build, own lock and log folders. The stand-in
# plays the PC side of pc (PS_PC_APPEND, PS_PC_RUN, PS_PC_FETCH) and answers each script from files that the test writes.
# Usage: test-pc-suite.sh   exit code 0 when all checks hold.
# Checks: pc carries binary stdin in parts and binary stdout both ways byte for byte, keeps the script's exit code and stderr,
# fails on a damaged download, and turns kitshn's refusals and approval waits into exit code 3; a start hands the slots to the
# suite; a refused link and a dropped link stop the wait loudly and keep the suite and its locks; a later wait collects each
# result once and gives the verdicts; the locks end with the suite.
# Called by: CI (check.yml, build), and by hand after a change to pc.sh, pc-suite.sh or the lock code.
set -uo pipefail
cd "$(dirname "$0")/.."
# pc reads stdin when it is not a terminal: the PC calls of this test get none, also in CI.
exec < /dev/null
T="$(mktemp -d)"; trap 'rm -rf "$T"' EXIT
mkdir -p "$T/locks" "$T/state" "$T/stage/build"; echo testhash > "$T/stage/hash"; : > "$T/calls"

# The stand-in for "kitshn op exec.call|exec.run --input - --reason <text>". "$STUB/fail" holds "<exit code> <message>": a
# kitshn failure for every call. The script of a run call (PC_SCRIPT) decides its output: a test word for the pc checks, the
# suite calls by their text.
cat > "$T/kitshn" <<'STUB'
#!/usr/bin/env bash
set -uo pipefail
op="$2"; input="$(cat)"
if [[ -f "$STUB/fail" ]]; then read -r code message < "$STUB/fail"; echo "$message" >&2; exit "$code"; fi
call="$(jq -r .env.PC_CALL <<<"$input")"; script="$(jq -r '.env.PC_SCRIPT // empty' <<<"$input")"
if [[ "$op" == exec.run ]]; then
  # PS_PC_FETCH: the kept stdout; "$STUB/damage" drops its last byte.
  echo download >> "$STUB/calls"
  if [[ -e "$STUB/damage" ]]; then head -c "$(( $(wc -c < "$STUB/out.$call") - 1 ))" "$STUB/out.$call"; else cat "$STUB/out.$call"; fi
  rm -f "$STUB/out.$call"; exit 0
fi
jq -j '.stdin // ""' <<<"$input" >> "$STUB/in.$call"
if [[ -z "$script" ]]; then echo append >> "$STUB/calls"; echo '{"exitCode": 0, "stdout": "", "stderr": "", "truncated": false}'; exit 0; fi
# PS_PC_RUN: the script's stdin (all parts, gunzipped), stdout, stderr and exit code.
if [[ -s "$STUB/in.$call" ]]; then base64 -d < "$STUB/in.$call" | gunzip > "$STUB/stdin.$call"; else : > "$STUB/stdin.$call"; fi
out="$STUB/out.$call" err="" rc=0
case "$script" in
  ECHO_STDIN) cp "$STUB/stdin.$call" "$out" ;;
  BIG_OUTPUT) cp "$STUB/big" "$out" ;;
  FAIL_7) printf partial > "$out"; err=boom rc=7 ;;
  *SUITE_STARTED*) echo start >> "$STUB/calls"; echo "SUITE_STARTED cached build testhash" > "$out" ;;
  *'"<<<FILE "'*) tag="$(sed -n 's/.*StartsWith("\([^"]*\)\.").*/\1/p' <<<"$script")"; echo "fetch $tag" >> "$STUB/calls"; cat "$STUB/fetch-$tag" > "$out" ;;
  *'"job "'*) cat "$STUB/status" > "$out" ;;
  *suite=ended*) cat "$STUB/lock-answer" > "$out" ;;
  *Get-SlotProcess*) echo closed > "$out" ;;
  *) : > "$out"; err="the stand-in does not know this script" rc=1 ;;
esac
rm -f "$STUB/in.$call" "$STUB/stdin.$call"
size="$(wc -c < "$out" | tr -d ' ')"; sha="$(shasum -a 256 "$out" | cut -d' ' -f1)"
# PowerShell ends its lines with CRLF.
if (( size <= 131072 )); then report="PC_OUT inline $size $sha"$'\r\n'"$(base64 < "$out" | tr -d '\n')"$'\r\n'; rm -f "$out"
else report="PC_OUT spool $size $sha"$'\r\n'; fi
jq -n --arg out "$report" --arg err "$err" --argjson rc "$rc" '{exitCode: $rc, stdout: $out, stderr: $err, truncated: false}'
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

echo "pc"
head -c 3000 /dev/urandom > "$T/data"
OUT="$(PC_PART_BYTES=1000 pc ECHO_STDIN < "$T/data" | shasum -a 256)"
check "binary stdin goes up in parts and comes back byte for byte" '[[ "$OUT" == "$(shasum -a 256 < "$T/data")" && "$(grep -c "^append$" "$T/calls")" -ge 3 ]]'
head -c 200000 /dev/urandom > "$T/big"
OUT="$(pc BIG_OUTPUT < /dev/null | shasum -a 256)"
check "stdout above 128 KiB comes in a second call, byte for byte" '[[ "$OUT" == "$(shasum -a 256 < "$T/big")" && "$(grep -c "^download$" "$T/calls")" == 1 ]]'
touch "$T/damage"; pc BIG_OUTPUT < /dev/null > /dev/null 2> "$T/err"; RC=$?; rm "$T/damage"
check "a damaged download fails" '[[ $RC == 1 && "$(cat "$T/err")" == *damaged* ]]'
OUT="$(pc FAIL_7 < /dev/null 2> "$T/err")"; RC=$?
check "the script's exit code, stdout and stderr" '[[ $RC == 7 && "$OUT" == partial && "$(cat "$T/err")" == boom ]]'
RCS=""
for fail in "1 kitshn: exec.call: The attestation is not valid: the token expired. (refused)." \
  "1 kitshn: exec.call: Refused: needs control on card:stand-in. (refused)." "1 kitshn: exec.call: kitshn is paused. (paused)." \
  "1 kitshn: KITSHN_ATTEST_FILE names $T/attest, which cannot be read: ENOENT: no such file or directory" \
  "1 kitshn: Set KITSHN_ATTEST, KITSHN_ATTEST_FILE, KITSHN_TOKEN, or pass --as-machine to act as this machine." \
  "3 kitshn: exec.call waits for approval. Approve it here: https://kitshn.example/ask/a1"; do
  echo "$fail" > "$T/fail"; pc x < /dev/null 2> /dev/null; RCS+="$?"
done
echo "1 kitshn: exec.call: The machine stand-in is not connected. (not-found)." > "$T/fail"; pc x < /dev/null 2> /dev/null; RC=$?; rm "$T/fail"
check "exit code 3 for a refusal or an approval wait, 1 for an offline PC" '[[ "$RCS" == 333333 && $RC == 1 ]]'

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
echo "1 kitshn: exec.call: The machine stand-in is not connected. (not-found)." > "$T/fail"
OUT="$(scripts/pc-suite.sh wait "$ID" 2 2>&1)"; RC=$?
rm "$T/fail"
check "exit code 124, the suite runs on" '[[ $RC == 124 && "$OUT" == *"trying again"* ]]'
check "the suite keeps its slots" '[[ "$(locks)" == 3 ]]'

echo "wait while the suite runs: one result is ready"
printf 'suite=running\njob core\n' > "$T/status"
printf '<<<FILE core.1.host.log>>>\n12:00:00 INFO AUTOTEST line 1: telename core\n12:00:09 INFO AUTOTEST DONE\n<<<FILE core.1.timing>>>\nwait=0 deploy=1 start=2 script=3 teardown=0 total=6\n<<<FILE core.done>>>\nattempts=1 slots=t1\n' > "$T/fetch-core"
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
