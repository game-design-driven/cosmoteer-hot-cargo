#!/usr/bin/env bash
# Run a co-op session in the headless sim: two tools/headless-sim processes, a host and a client, over UDP on 127.0.0.1.
# Usage: autotest-sim-mp.sh tests/autotest-mp/<session>.txt [timeout-seconds]
# The same session files, scripts (coop_host_script, coop_client_script) and verdict (scripts/coop-report.sh) as the PC runner.
# Both processes keep the real-time clock (SIM_REALTIME=1, see tools/headless-sim/Program.cs).
# SIM_STAGE=<dir>: use a stage that scripts/stage.sh made (and a built host); else this script builds both.
# Full log: <container>/.state/logs/<worktree>/mp-<session>.<time>.sim.log. Exit code 0 only on "== result: PASS".
# Called by: autotest-sim.sh (test names mp:<session>), or by hand.
set -uo pipefail
cd "$(dirname "$0")/.." || exit 1
SESSION="${1:?usage: autotest-sim-mp.sh <session file> [timeout]}"
TIMEOUT="${2:-600}"
source scripts/autotest-lib.sh
NAME="$(basename "$SESSION" .txt)"
# Both standalone and suite sessions reserve their pair. The first slot gives the session an exclusive port.
locks="$(take_sim_slots "$$" 2)" || exit 1
read -r first second <<<"$locks"
slot="${first%.lock}"
PORT=$((40000 + ${slot##*_}))
STAGE="${SIM_STAGE:-}" OWN_STAGE="" HOST_SAVE="" CLIENT_SAVE=""
cleanup() {
  rm -rf "$first" "$second" "$HOST_SAVE" "$CLIENT_SAVE"
  if [[ -n "$OWN_STAGE" ]]; then rm -rf "$OWN_STAGE" "$OWN_STAGE.build.log"; fi
}
trap cleanup EXIT
if [[ -z "$STAGE" ]]; then
  STAGE="$(mktemp -d)" OWN_STAGE="$STAGE"
  { dotnet build tools/headless-sim/HeadlessSim.csproj -c Release -nologo -v quiet -clp:ErrorsOnly && scripts/stage.sh "$STAGE"; } > "$STAGE.build.log" 2>&1 \
    || { cat "$STAGE.build.log"; echo "== build failed"; exit 1; }
fi
T0=$SECONDS
HOST_SAVE="$(mktemp -d)" CLIENT_SAVE="$(mktemp -d)"
HOST_LOG="$HOST_SAVE/Mods/hot_cargo/csharp/hot_cargo_log.txt" CLIENT_LOG="$CLIENT_SAVE/Mods/hot_cargo/csharp/hot_cargo_log.txt"
coop_host_script "$SESSION" "$PORT" > "$HOST_SAVE/script.txt"
coop_client_script "$SESSION" "$PORT" > "$CLIENT_SAVE/script.txt"
SIM_REALTIME=1 SIM_STAGE="$STAGE" SIM_SAVE="$HOST_SAVE" timeout "$TIMEOUT" tools/headless-sim/run.sh autotest "$HOST_SAVE/script.txt" > "$HOST_SAVE/out.txt" 2>&1 &
HOST_PID=$!
# The client starts when the host hosts. A host that exits first ends the run.
CLIENT_PID=""
while kill -0 "$HOST_PID" 2>/dev/null && (( SECONDS - T0 < TIMEOUT )); do
  if grep -q "AUTOTEST hosting" "$HOST_LOG" 2>/dev/null; then
    SIM_REALTIME=1 SIM_STAGE="$STAGE" SIM_SAVE="$CLIENT_SAVE" timeout "$TIMEOUT" tools/headless-sim/run.sh autotest "$CLIENT_SAVE/script.txt" > "$CLIENT_SAVE/out.txt" 2>&1 &
    CLIENT_PID=$!
    break
  fi
  sleep 1
done
host_rc=0 client_rc=0
wait "$HOST_PID" || host_rc=$?
if [[ -n "$CLIENT_PID" ]]; then wait "$CLIENT_PID" || client_rc=$?; else client_rc=1; fi

# The end of a process's output. A crash ends it with a "crash: <type>: <message> <frame>" line (tools/headless-sim/Program.cs, #312),
# so the message survives the cut of a long stack (#307).
process_tail() { [[ -f "$1" ]] && tail -20 "$1" || true; }
RUN_LOG="$LOG_DIR/mp-$NAME.$(date +%Y%m%d-%H%M%S).$$.sim.log"
{ echo "=== host"; cat "$HOST_LOG" 2>/dev/null; echo "=== client"; cat "$CLIENT_LOG" 2>/dev/null
  echo "=== host process"; process_tail "$HOST_SAVE/out.txt"; echo "=== client process"; process_tail "$CLIENT_SAVE/out.txt"; } > "$RUN_LOG"
grep -h "^crash: " "$HOST_SAVE/out.txt" "$CLIENT_SAVE/out.txt" 2>/dev/null | sed 's/^/== /' | tee -a "$RUN_LOG" || true
echo "== timing mp-$NAME (sim) total=$((SECONDS - T0)) port=$PORT" | tee -a "$RUN_LOG"
echo "== $NAME: log $RUN_LOG"
RC=0
if [[ ! -s "$HOST_LOG" ]]; then startup_failure host "$HOST_SAVE/out.txt" "$host_rc"; RC=1; fi
if [[ -n "$CLIENT_PID" && ! -s "$CLIENT_LOG" ]]; then startup_failure client "$CLIENT_SAVE/out.txt" "$client_rc"; RC=1; fi
if (( host_rc || client_rc )); then
  echo "== crash: host exit $host_rc, client exit $client_rc" | tee -a "$RUN_LOG"
  RC=1
fi
scripts/coop-report.sh <(cat "$HOST_LOG" 2>/dev/null) <(cat "$CLIENT_LOG" 2>/dev/null) | tee -a "$RUN_LOG" || RC=1
if [[ $RC -eq 0 ]]; then echo "== MP AUTOTEST OK $NAME (sim)"; else echo "== MP AUTOTEST FAILED $NAME (sim, log $RUN_LOG)"; fi
exit $RC
