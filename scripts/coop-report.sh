#!/usr/bin/env bash
# Verdict of a co-op session from its two Hot Cargo logs. It reads only the logs (no PC calls), so any runner can use it.
# Usage: coop-report.sh <host log> <client log>
# Prints one line per step, then "== result: PASS" or "== result: FAIL: <reasons>". Exit code 0 only on PASS.
# Reasons: join failed, no steps ran, steps failed: <names>, host did not finish, client did not finish, desync, start world differs,
# state differs, integrity hash trail differs, state hash gap, errors.
set -euo pipefail
export LC_ALL=C
HOST="$(tr -d '\r' < "${1:?usage: coop-report.sh <host log> <client log>}")"
CLIENT="$(tr -d '\r' < "${2:?usage: coop-report.sh <host log> <client log>}")"
REASONS=()

# Step starts by game and the host's sim tick at the start: "game tick step" lines. Each game (a resync, a load, mprestart)
# counts ticks from 0, so a tick names a step only together with its game number.
STEP_TICKS="$(awk '/AUTOTEST MP game [0-9]+:/ { g = $6 + 0 }
  /AUTOTEST STEP START [^ ]+ tick=[0-9]+/ { t = $7; sub("tick=", "", t); print g, t, $6 }' <<<"$HOST")"
# The step that ran at game $1, sim tick $2: the last step that started before it, in this game or an earlier one.
step_at() { awk -v g="$1" -v t="$2" '$1 < g || ($1 == g && $2 <= t) { s = $3 } END { print (s == "" ? "(before the first step)" : s) }' <<<"$STEP_TICKS"; }

if ! grep -q 'AUTOTEST MP game' <<<"$CLIENT"; then
  REASONS+=("join failed")
  grep -E 'join failed|timed out waiting for joining|AUTOTEST FAIL' <<<"$CLIENT" | head -3 | sed 's/^/   client: /' || true
fi

# Steps: every started step, failed when the host logged a STEP FAIL for it (a sim line can fail it after its result line).
# Check each result even if the log also reports a clean shutdown.
FAILED=()
while read -r step; do
  [[ -z "$step" ]] && continue
  reason="$(grep -F "AUTOTEST STEP FAIL $step:" <<<"$HOST" | head -1 | sed "s/.*AUTOTEST STEP FAIL $step: //" || true)"
  if [[ -n "$reason" ]]; then echo "FAIL $step: $reason"; FAILED+=("$step")
  elif grep -qF "AUTOTEST STEP RESULT $step FAIL" <<<"$HOST"; then echo "FAIL $step"; FAILED+=("$step")
  elif ! grep -qF "AUTOTEST STEP RESULT $step PASS" <<<"$HOST"; then
    echo "STOPPED $step: the host stopped in this step"
    REASONS+=("missing step result: $step")
  else echo "PASS $step"; fi
done < <(sed -n 's/.*AUTOTEST STEP START \([^ ]*\).*/\1/p' <<<"$HOST")
grep -q 'AUTOTEST STEP START' <<<"$HOST" || REASONS+=("no steps ran")
[[ ${#FAILED[@]} -gt 0 ]] && REASONS+=("steps failed: ${FAILED[*]}")
grep -q 'AUTOTEST STEPS ' <<<"$HOST" && grep -q 'AUTOTEST DONE' <<<"$HOST" || REASONS+=("host did not finish")
grep -q 'AUTOTEST MP game' <<<"$CLIENT" && ! grep -q 'AUTOTEST DONE' <<<"$CLIENT" && REASONS+=("client did not finish")

# The summary must account for every step, even if a log lost the line that explained a failure.
starts="$(grep -c 'AUTOTEST STEP START ' <<<"$HOST" || true)"
totals="$(sed -n 's/.*AUTOTEST STEPS //p' <<<"$HOST")"
if [[ -n "$totals" && "$totals" != "passed=$starts failed=0" ]]; then
  REASONS+=("step totals differ")
fi

# Desyncs that the game detected, with the step that ran at that sim tick.
DESYNCS="$( { grep -hE 'MP DESYNC|MP OUT OF SYNC' <<<"$HOST"; grep -hE 'MP DESYNC|MP OUT OF SYNC' <<<"$CLIENT"; } || true)"
if [[ -n "$DESYNCS" ]]; then
  REASONS+=("desync")
  while read -r line; do
    game="$(sed -n 's/.*game=\([0-9]*\).*/\1/p' <<<"$line")" tick="$(sed -n 's/.*sim tick[= ]\([0-9]*\).*/\1/p' <<<"$line")"
    echo "   desync in game ${game:-?} at sim tick ${tick:-?}, step $( [[ -n "$game" && -n "$tick" ]] && step_at "$game" "$tick" || echo '?')"
  done <<<"$DESYNCS"
fi

# The state hashes of the ticks that both machines logged. The first difference names the members that differ.
# Lines are keyed by "game=N tick=T".
hashes() { sed -n 's/.*MPHASH \(game=[0-9]* tick=[0-9]* .*\)/\1/p' <<<"$1" | sort -u; }
keys() { hashes "$1" | cut -d' ' -f1,2 | sort -u; }
# Keys that both machines logged with different lines, in game and tick order.
FIRST="$(comm -3 <(hashes "$HOST") <(hashes "$CLIENT") | sed 's/^\t//' | cut -d' ' -f1,2 | sort | uniq -d \
  | sed 's/game=\([0-9]*\) tick=\([0-9]*\)/\1 \2/' | sort -n -k1,1 -k2,2 | sed -n '1p')"
common="$(comm -12 <(keys "$HOST") <(keys "$CLIENT") | wc -l | tr -d ' ')"
echo "== state hash: $common common ticks compared"
(( common > 0 )) || REASONS+=("no common state hash")
if [[ -n "$FIRST" ]]; then
  read -r GAME TICK <<<"$FIRST"
  REASONS+=("state differs")
  echo "   first difference in game $GAME at sim tick $TICK, step $(step_at "$GAME" "$TICK")"
  fields() { grep -m1 "MPFIELDS game=$GAME tick=$TICK " <<<"$1" | sed 's/.*MPFIELDS game=[0-9]* tick=[0-9]* //' | tr ' ' '\n'; }
  echo "   members that differ: $(comm -3 <(fields "$HOST" | sort) <(fields "$CLIENT" | sort) | sed 's/^\t//; s/=.*//' | sort -u | tr '\n' ' ')"
  grep -m1 "MPHASH game=$GAME tick=$TICK " <<<"$HOST" | sed 's/.*MPHASH/   host:  /'
  grep -m1 "MPHASH game=$GAME tick=$TICK " <<<"$CLIENT" | sed 's/.*MPHASH/   client:/'
fi

# Spec 1513: the start world of each game, one MPWORLD line per game on each machine, paired by n. The first pair that differs
# names its parts, with the content lists of both machines.
worlds() { sed -n 's/.*MPWORLD \(n=[0-9]* .*\)/\1/p' <<<"$1"; }
HOST_WORLDS="$(worlds "$HOST")" CLIENT_WORLDS="$(worlds "$CLIENT")"
echo "== start worlds: $(grep -c . <<<"$HOST_WORLDS" || true) host, $(grep -c . <<<"$CLIENT_WORLDS" || true) client"
# Each game needs one world on each side, including a resync and a load.
game_ids() { sed -n 's/.*AUTOTEST MP game \([0-9]*\):.*/n=\1/p' <<<"$1"; }
games="$(game_ids "$HOST")"
if [[ -z "$games" || "$games" != "$(game_ids "$CLIENT")" ||
      "$games" != "$(cut -d' ' -f1 <<<"$HOST_WORLDS")" || "$games" != "$(cut -d' ' -f1 <<<"$CLIENT_WORLDS")" ]]; then
  REASONS+=("start world gap")
fi
while read -r hline; do
  [[ -z "$hline" ]] && continue
  n="${hline%% *}"
  cline="$(grep -m1 "^$n " <<<"$CLIENT_WORLDS" || true)"
  [[ -z "$cline" || "$cline" == "$hline" ]] && continue
  REASONS+=("start world differs")
  echo "   start world $n differs in: $(comm -3 <(tr ' ' '\n' <<<"$hline" | sort) <(tr ' ' '\n' <<<"$cline" | sort) | sed 's/^\t//; s/=.*//' | sort -u | tr '\n' ' ')"
  grep -m1 "MPWORLDLIST $n " <<<"$HOST" | sed 's/.*MPWORLDLIST/   host:  /' || true
  grep -m1 "MPWORLDLIST $n " <<<"$CLIENT" | sed 's/.*MPWORLDLIST/   client:/' || true
  break
done <<<"$HOST_WORLDS"

# The hash trail that both machines log at a desync (Dev/HashTrail.cs): the first input tick whose parts differ, the parts, and the
# ships whose own hash differs. Lines are keyed by "game=N input=T". A part named "last" differs one tick after the real split.
trail() { sed -n "s/.*$1 \(game=[0-9]* input=[0-9]* .*\)/\1/p" <<<"$2" | sed 's/ sim=[0-9]*//' | sort -u; }
SPLIT="$(comm -3 <(trail MPHASHTRAIL "$HOST") <(trail MPHASHTRAIL "$CLIENT") | sed 's/^\t//' | cut -d' ' -f1,2 | sort | uniq -d \
  | sed 's/game=\([0-9]*\) input=\([0-9]*\)/\1 \2/' | sort -n -k1,1 -k2,2 | sed -n '1p')"
if [[ -n "$SPLIT" ]]; then
  REASONS+=("integrity hash trail differs")
  read -r GAME INPUT <<<"$SPLIT"
  key="game=$GAME input=$INPUT"
  words() { trail "$1" "$2" | grep "^$key " | cut -d' ' -f3- | tr ' ' '\n' | sort; }
  echo "   hash trail: game $GAME splits at input tick $INPUT in: $(comm -3 <(words MPHASHTRAIL "$HOST") <(words MPHASHTRAIL "$CLIENT") | sed 's/^\t//; s/=.*//' | sort -u | tr '\n' ' ')"
  ships="$(comm -3 <(words MPHASHSHIPS "$HOST") <(words MPHASHSHIPS "$CLIENT") | sed 's/^\t//; s/:.*//' | sort -u)"
  if [[ -n "$ships" ]]; then
    echo "   ships that differ: $(tr '\n' ' ' <<<"$ships")"
    # A live ship can leave the sim and return with the same ID. Count entries per game and peer.
    for side in host client; do
      if [[ "$side" == host ]]; then log="$HOST"; else log="$CLIENT"; fi
      awk -v ids="$ships" -v game="$GAME" -v tick="$INPUT" -v side="$side" '
        BEGIN { n=split(ids, a, "\n"); for (i=1; i<=n; i++) wanted["id=" a[i]]=1 }
        /MP ship / {
          for (i=1; i<=NF; i++) if (($i in wanted) && $(i+1) == "game=" game && substr($(i+2),7)+0 <= tick)
            print "   " side " entry " (++entries[$i]) ": " $0
        }' <<<"$log"
    done
  fi
fi

# A member that the hash cannot serialize is a gap that hides desyncs in it.
GAPS="$(sed -n 's/.*MPHASH cannot serialize \([^ ]*\) .*/\1/p' <<<"$HOST$CLIENT" | sort -u | tr '\n' ' ')"
if [[ -n "$GAPS" ]]; then REASONS+=("state hash gap"); echo "   the state hash cannot serialize: $GAPS"; fi

# Other errors (for example a failing Harmony patch). Step failures, client "on" failures and desyncs are counted above.
ERRORS="$( { grep -h ' ERROR ' <<<"$HOST"; grep -h ' ERROR ' <<<"$CLIENT"; } | grep -vE 'AUTOTEST STEP FAIL|MP DESYNC|MP OUT OF SYNC' || true)"
if [[ -n "$ERRORS" ]]; then REASONS+=("errors"); head -5 <<<"$ERRORS" | sed 's/^/   /'; fi

# A machine whose log has no AUTOTEST DONE stopped early (a crash, a hang, a kill). Its last script line, its exceptions and its
# last log lines say why. Queue run 45616874495 said only "host did not finish". The runners print the process side of a crash
# (the sim's "== crash:" lines, the vanilla game log on the PC).
for side in host client; do
  log="$([[ "$side" == host ]] && echo "$HOST" || echo "$CLIENT")"
  if (( ${#REASONS[@]} )); then
    grep 'AUTOTEST tech_leave' <<<"$log" | tail -4 | cut -c1-300 | sed "s/^/   $side switch: /" || true
    grep 'MP STALL' <<<"$log" | tail -3 | cut -c1-300 | sed "s/^/   $side stall: /" || true
  fi
  grep -q 'AUTOTEST DONE' <<<"$log" && continue
  if [[ -z "${log//[[:space:]]/}" ]]; then echo "   $side: the log is empty"; continue; fi
  echo "   $side: did not finish; last script line: $(grep 'AUTOTEST line [0-9]*:' <<<"$log" | tail -1 | sed 's/.*AUTOTEST line/line/' || true)"
  grep -m3 'Exception' <<<"$log" | sed "s/^/   $side exception: /" || true
  echo "   $side: last 30 log lines (no state hash lines):"
  grep -vE 'MPHASH|MPFIELDS|MPWORLD' <<<"$log" | tail -30 | cut -c1-300 | sed "s/^/   | /"
done

if [[ ${#REASONS[@]} -eq 0 ]]; then echo "== result: PASS"; exit 0; fi
printf -v JOINED '%s; ' "${REASONS[@]}"
echo "== result: FAIL: ${JOINED%; }"; exit 1
