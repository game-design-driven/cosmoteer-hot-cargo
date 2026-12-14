#!/usr/bin/env bash
# Checks the verdicts of scripts/coop-report.sh on small fake logs: a host that stops in a step (a crash), and a session that passes.
# Usage: scripts/test-coop-report.sh. Exit code 1 when a check fails. Called by: check.yml (build job) and by hand.
set -euo pipefail
cd "$(dirname "$0")/.."
T="$(mktemp -d)"; trap 'rm -rf "$T"' EXIT
fail() { echo "test-coop-report: $*" >&2; exit 1; }
has() { grep -qF -- "$2" <<<"$1" || fail "$3: no line '$2' in:"$'\n'"$1"; }

cat > "$T/host-start" <<'EOF'
10:00:00.000 INFO MPWORLD n=1 ships=abc
10:00:00.000 INFO AUTOTEST MP game 1: start
10:00:00.001 INFO MPHASH game=1 tick=1 all=abc
10:00:00.100 INFO AUTOTEST STEP START s1 tick=10
10:00:01.000 INFO AUTOTEST STEP RESULT s1 PASS
10:00:01.000 INFO AUTOTEST STEP START s2 tick=40
10:00:01.100 INFO AUTOTEST line 7: waitfor x == 1 60
EOF
cat > "$T/client-start" <<'EOF'
10:00:00.000 INFO MPWORLD n=1 ships=abc
10:00:00.000 INFO AUTOTEST MP game 1: start
10:00:00.001 INFO MPHASH game=1 tick=1 all=abc
10:00:01.100 INFO AUTOTEST line 0: follow
10:00:01.120 INFO AUTOTEST tech_leave finished in 11000 ms
10:00:01.200 INFO MP STALL 10.1 s
EOF

# A crash in step s2: neither machine logs AUTOTEST DONE.
{ cat "$T/host-start"; echo "10:00:02.000 INFO System.ArgumentOutOfRangeException: quantity"; } > "$T/host"
out="$(scripts/coop-report.sh "$T/host" "$T/client-start")" && fail "crash: the report passed"
has "$out" "PASS s1" crash
has "$out" "STOPPED s2: the host stopped in this step" crash
has "$out" "== result: FAIL: missing step result: s2; host did not finish; client did not finish" crash
has "$out" "   host: did not finish; last script line: line 7: waitfor x == 1 60" crash
has "$out" "   host exception: 10:00:02.000 INFO System.ArgumentOutOfRangeException: quantity" crash
has "$out" "   client: did not finish; last script line: line 0: follow" crash

has "$out" "   client switch: 10:00:01.120 INFO AUTOTEST tech_leave finished in 11000 ms" crash
has "$out" "   client stall: 10:00:01.200 INFO MP STALL 10.1 s" crash

# Both machines finish.
{ cat "$T/host-start"; printf '%s\n' "10:00:03.000 INFO AUTOTEST STEP RESULT s2 PASS" "10:00:03.100 INFO AUTOTEST STEPS passed=2 failed=0" "10:00:03.200 INFO AUTOTEST DONE"; } > "$T/host"
{ cat "$T/client-start"; echo "10:00:03.300 INFO AUTOTEST DONE"; } > "$T/client"
out="$(scripts/coop-report.sh "$T/host" "$T/client")" || fail "pass: the report failed:"$'\n'"$out"
has "$out" "PASS s2" pass
grep -q "did not finish" <<<"$out" && fail "pass: a finished machine has a 'did not finish' line"
reject() {
  out="$(scripts/coop-report.sh "$1" "$2")" && fail "accepted $3"
  has "$out" "$3" "$3"
}
sed '/RESULT s2/d' "$T/host" > "$T/bad"
reject "$T/bad" "$T/client" "missing step result: s2"
sed 's/RESULT s2 PASS/RESULT s2 FAIL/' "$T/host" > "$T/bad"
reject "$T/bad" "$T/client" "steps failed: s2"
sed 's/failed=0/failed=1/' "$T/host" > "$T/bad"
reject "$T/bad" "$T/client" "step totals differ"
{ cat "$T/host"; echo "10:00:03.150 INFO AUTOTEST STEPS passed=1 failed=1"; } > "$T/bad"
reject "$T/bad" "$T/client" "step totals differ"
sed '/MPWORLD/d' "$T/client" > "$T/bad"
reject "$T/host" "$T/bad" "start world gap"
sed 's/ships=abc/ships=def/' "$T/client" > "$T/bad"
reject "$T/host" "$T/bad" "start world differs"
{ cat "$T/client"; echo "10:00:03.350 ERROR MP OUT OF SYNC at sim tick 42, input tick 42, game=1"; } > "$T/bad"
reject "$T/host" "$T/bad" "desync"
reject "$T/host" "$T/bad" "desync in game 1 at sim tick 42, step s2"
sed '/MPHASH/d' "$T/client" > "$T/bad"
reject "$T/host" "$T/bad" "no common state hash"
sed 's/all=abc/all=def/' "$T/client" > "$T/bad"
reject "$T/host" "$T/bad" "state differs"
for side in host client; do
  { cat "$T/$side"
    echo "INFO MP ship Old id=abc game=1 input=2 junk=True"
    echo "INFO MP ship Courier id=abc game=2 input=1 junk=False"
    echo "INFO MP ship Courier id=abc game=2 input=4 junk=False"
    echo "INFO MP ship Later id=abc game=2 input=5 junk=False"
    echo "INFO MPHASHTRAIL game=2 input=4 sim=4 ships=$side"
    echo "INFO MPHASHSHIPS game=2 input=4 abc:$side"
  } > "$T/$side-split"
done
out="$(scripts/coop-report.sh "$T/host-split" "$T/client-split")" && fail "a split with clean step totals passed"
has "$out" "integrity hash trail differs" split
for side in host client; do
  has "$out" "$side entry 1: INFO MP ship Courier id=abc game=2 input=1 junk=False" split
  has "$out" "$side entry 2: INFO MP ship Courier id=abc game=2 input=4 junk=False" split
done
[[ "$out" != *"MP ship Later"* ]] || fail "reported entry after the split"
[[ "$out" != *"MP ship Old"* ]] || fail "reported entry from another game"
echo "test-coop-report: ok"

# A clean report cannot override a failed process. Run the real pair launcher with stand-in games.
mkdir -p "$T/repo/scripts" "$T/repo/tools/headless-sim" "$T/locks"
cp scripts/{autotest-sim-mp,autotest-lib,coop-report}.sh "$T/repo/scripts"
echo 'mphost {PORT}' > "$T/session.txt"
echo 'mpjoin {PORT}' > "$T/client.txt"
cat > "$T/repo/tools/headless-sim/run.sh" <<'STUB'
#!/usr/bin/env bash
set -eu
log="$SIM_SAVE/Mods/hot_cargo/csharp/hot_cargo_log.txt"
mkdir -p "$(dirname "$log")"
if grep -q '^mphost ' "$2"; then
  cp "$SIM_STAGE/host" "$log"
  echo 'AUTOTEST hosting' >> "$log"
  until [[ -f "$SIM_STAGE/joined" ]]; do sleep 0.1; done
  exit "$host_exit"
fi
cp "$SIM_STAGE/client" "$log"
touch "$SIM_STAGE/joined"
exit "$client_exit"
STUB
chmod +x "$T/repo/tools/headless-sim/run.sh"
for exits in '0 0' '1 0' '0 1'; do
  read -r host_exit client_exit <<<"$exits"
  export host_exit client_exit
  rm -f "$T/joined"
  rc=0
  HOT_CARGO_SIM_JOBS=2 HOT_CARGO_LOCK_DIR="$T/locks" SIM_STAGE="$T" \
    "$T/repo/scripts/autotest-sim-mp.sh" "$T/session.txt" 10 > "$T/report" || rc=$?
  grep -q '== result: PASS' "$T/report" || fail "stand-in games did not finish"
  (( rc == host_exit + client_exit )) || fail "wrong verdict for exits $exits"
  [[ -z "$(ls -A "$T/locks")" ]] || fail "pair did not free its slots"
done
echo "test-coop-report: both process exits checked"

# A failed stage copy only reaches process stderr. The game never opens a log.
cat > "$T/repo/tools/headless-sim/run.sh" <<'STUB'
#!/usr/bin/env bash
echo "cp: stage unavailable" >&2
exit 1
STUB
if HOT_CARGO_SIM_JOBS=2 HOT_CARGO_LOCK_DIR="$T/locks" SIM_STAGE="$T" \
    "$T/repo/scripts/autotest-sim-mp.sh" "$T/session.txt" 10 > "$T/report"; then
  fail "accepted a failed launch"
fi
source "$T/repo/scripts/autotest-lib.sh"
out="$(coop_failure_lines "$T/report")"
has "$out" "== runner error: host exited without a game log (exit 1)" launch
has "$out" "cp: stage unavailable" launch
[[ "$out" != *"runner error: client"* ]] || fail "reported a client that never started"
echo "test-coop-report: early launcher failure checked"
