#!/usr/bin/env bash
# Shared settings for scripts that act on the Windows PC that runs Cosmoteer.
# Override with environment variables when the PC or paths differ.
#
# SLOT selects the game instance:
# - empty or "main": the player's own Cosmoteer save folder and Mods folder. The game runs with a window (minimized).
# - any other name, for example "t1": a test instance with its own save folder %USERPROFILE%\HotCargoSlots\<SLOT>.
#   It runs headless (no window, no graphics, no audio) with --nosteam, so several can run at the same time.
# Sourced by every script that calls the PC. refuse_if_player_hold exits the caller with code 3.
set -euo pipefail
# Machine-specific values (PC_MACHINE, optional PC_GAME_DIR) live in scripts/pc.local.sh, which git ignores.
# Put it in ../_shared/scripts/pc.local.sh so every worktree gets it. Example content:
#   PC_MACHINE="windows-1a2b3c"   # the kitshn machine id of the PC that runs Cosmoteer: its place card in "kitshn state"
LOCAL_CONFIG="$(dirname "${BASH_SOURCE[0]}")/pc.local.sh"
if [[ -f "$LOCAL_CONFIG" ]]; then source "$LOCAL_CONFIG"; fi
PC_MACHINE="${PC_MACHINE:?set PC_MACHINE in scripts/pc.local.sh (see the top of scripts/pc.sh)}"
PC_GAME_DIR="${PC_GAME_DIR:-C:\\Program Files (x86)\\Steam\\steamapps\\common\\Cosmoteer}"
SLOT="${SLOT:-main}"
# Path of the kitshn CLI. A specific name, so a variable of a script that sources pc.sh cannot shadow it.
KITSHN_CLI="${KITSHN_CLI:-$HOME/.local/bin/kitshn}"
REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
SHARED_GAME="$REPO_ROOT/../.game"

# pc <PowerShell script>: runs the script on the PC in Windows PowerShell (powershell.exe -NoProfile -NonInteractive
# -OutputFormat Text -EncodedCommand, in the user's home folder) with stdin, stdout, stderr and the exit code. Without
# -OutputFormat Text, -EncodedCommand writes errors to stderr as CLIXML. It calls the kitshn ops exec.call
# and exec.run on the PC's place card as the calling agent's thread: T3 gives each agent session a kitshn attestation
# (KITSHN_ATTEST_FILE) and removes it when the session ends.
# - stdin, when it is not a terminal, reaches the script byte for byte. exec takes at most 256 KiB of text as stdin, so pc
#   sends it gzipped and base64-encoded in parts: one call for each part but the last, which goes with the call that runs
#   the script. A new 11 MB build takes about 24 parts.
# - stdout comes back byte for byte, so a tar works. Up to 128 KiB comes with the answer. More waits on the PC for one
#   exec.run, which streams bytes but drops the exit code and mixes in stderr. pc checks the size and SHA-256 of both.
# - stderr comes back as text (its last 64 KiB), after stdout. The exit code is the script's.
# - Exit code 3: kitshn refused the call (PC_REFUSED_TEXTS) or waits for the owner's approval; kitshn's message, with the
#   /ask link, is on stderr. The PC scripts never exit with 3 themselves. Other failures of the link exit with 1.
#   An approval of one call does not cover the next one (each call sends new input): approve a time window, or give the
#   thread a control Wire on the PC.
# Known limits: a script of at most about 12,000 characters, because the Windows command line takes 32,767 and
# -EncodedCommand needs 8 for every 3 (PS_PC_RUN checks it). deploy.sh sends the longest, about 3,900; revisit with a
# script file on the PC when a caller needs more. A call ends after 9 minutes, the longest exec.call. The output comes when
# the script ends, not while it runs.
pc() (
  set -o pipefail
  [[ $# -eq 1 ]] || { echo "pc: takes one PowerShell script, not $# arguments" >&2; exit 2; }
  tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
  call="$(od -An -N8 -tx1 /dev/urandom | tr -d ' \n')"
  last=""
  if [[ ! -t 0 ]]; then cat > "$tmp/in" || exit 1; fi
  if [[ -s "$tmp/in" ]]; then
    gzip -c < "$tmp/in" | base64 | tr -d '\n' > "$tmp/in.b64" && split -b "$PC_PART_BYTES" "$tmp/in.b64" "$tmp/part." || exit 1
    for part in "$tmp"/part.*; do
      if [[ -n "$last" ]]; then
        pc_op exec.call "$PS_PC_APPEND" "$call" "" "$last" > "$tmp/answer" || exit $?
        jq -e '.exitCode == 0' "$tmp/answer" > /dev/null || { jq -j .stderr "$tmp/answer" >&2; echo "pc: the PC did not take a part of stdin" >&2; exit 1; }
      fi
      last="$part"
    done
  fi
  pc_op exec.call "$PS_PC_RUN" "$call" "$1" "$last" > "$tmp/answer" || exit $?
  code="$(jq -r .exitCode "$tmp/answer")"
  [[ "$code" =~ ^-?[0-9]+$ ]] || { cat "$tmp/answer" >&2; echo "pc: kitshn answered no exit code" >&2; exit 1; }
  [[ "$(jq -r .truncated "$tmp/answer")" == false ]] || { echo "pc: kitshn cut the answer at 256 KiB (exit code $code)" >&2; exit 1; }
  jq -j .stdout "$tmp/answer" | tr -d '\r' > "$tmp/report"
  read -r mark kind size sha < "$tmp/report" || true
  if [[ "${mark:-}" != PC_OUT ]]; then
    cat "$tmp/report" >&2; jq -j .stderr "$tmp/answer" >&2
    echo "pc: the PC gave no output report (exit code $code): the script did not run, or its output is lost" >&2; exit 1
  fi
  # A broken payload fails the size and SHA-256 check below.
  if [[ "$kind" == inline ]]; then tail -n +2 "$tmp/report" | tr -d '\n' | base64 -d > "$tmp/out" || true
  else pc_op exec.run "$PS_PC_FETCH" "$call" > "$tmp/out" || exit $?; fi
  got="$(wc -c < "$tmp/out" | tr -d ' ')"
  if [[ "$got" != "$size" || "$(shasum -a 256 "$tmp/out" | cut -d' ' -f1)" != "$sha" ]]; then
    jq -j .stderr "$tmp/answer" >&2
    echo "pc: the output of the script arrived damaged: $got of $size bytes ($kind, exit code $code)" >&2; exit 1
  fi
  cat "$tmp/out"
  jq -j .stderr "$tmp/answer" >&2
  # Windows exit codes take 32 bits and bash keeps the low 8, so a crash code whose low 8 bits are 0 stays a failure.
  if (( code != 0 && (code & 255) == 0 )); then code=1; fi
  exit $(( code & 255 ))
)

# pc_op <op> <PowerShell text> <call id> [script] [stdin file]: one kitshn op on the PC that runs the text in its own
# powershell.exe, with the call id in PC_CALL and the script in PC_SCRIPT. Prints kitshn's answer: the JSON of exec.call, or
# the bytes of exec.run. On a failure it prints kitshn's message on stderr and returns pc's exit code (3 or 1).
pc_op() {
  local op="$1" err rc=0 message refused
  err="$(mktemp)"
  jq -n --arg op "$op" --arg card "$PC_MACHINE" --arg call "$3" --arg script "${4:-}" --rawfile stdin "${5:-/dev/null}" \
    --arg command "$(printf '%s' "$2" | iconv -f UTF-8 -t UTF-16LE | base64 | tr -d '\n')" \
    '{cardId: $card, argv: ["powershell.exe", "-NoProfile", "-NonInteractive", "-OutputFormat", "Text", "-EncodedCommand", $command], cwd: null,
      env: ({PC_CALL: $call} + (if $script == "" then {} else {PC_SCRIPT: $script} end))}
     + (if $stdin == "" then {} else {stdin: $stdin} end) + (if $op == "exec.call" then {timeoutMs: 540000} else {} end)' \
    | "$KITSHN_CLI" op "$op" --input - --reason "Hot Cargo: a PC script (scripts/pc.sh)" 2> "$err" || rc=$?
  message="$(cat "$err")"; rm -f "$err"
  [[ $rc -ne 0 ]] || return 0
  printf '%s\n' "$message" >&2
  for refused in "${PC_REFUSED_TEXTS[@]}"; do if [[ "$message" == *"$refused"* ]]; then rc=3; fi; done
  [[ $rc -eq 3 ]] || return 1
  echo "pc: kitshn refused the PC call or waits for approval: this thread has no kitshn identity now (its turn ended), no Wire on $PC_MACHINE, or an Ask waits (link above)" >&2
  return 3
}

# exec takes at most 256 KiB of stdin text a call (kitshn STDIN_MAX_BYTES). Only scripts/test-pc-suite.sh sets less.
PC_PART_BYTES="${PC_PART_BYTES:-262144}"
# kitshn's texts for a call that this thread may not make (kitshn 19fcbadf). The CLI prints "<op>: <message> (refused)." for
# an attestation that is not valid, an unknown member or no Wire, and "(paused)." while kitshn is paused. The machine CLI
# names KITSHN_ATTEST_FILE when T3 removed the file, and asks for an identity when there is none. An approval wait is exit
# code 3 of the CLI. scripts/test-pc-suite.sh fakes each one.
PC_REFUSED_TEXTS=("(refused)." "(paused)." "KITSHN_ATTEST_FILE names " "Set KITSHN_ATTEST, KITSHN_ATTEST_FILE, KITSHN_TOKEN")

# The PC side of pc. Each call keeps its files in %TEMP%\hot_cargo_pc\<call id>.* until it ends; PS_PC_RUN removes the files
# of calls older than a day (the Mac stopped between two calls, or a virus scan held a file). Each one turns off progress records first: with redirected
# output, Windows PowerShell can write them to stderr as "#< CLIXML" (for example when it loads a module).
# PS_PC_APPEND: adds one part of stdin (base64 text) to <call>.in.
PS_PC_APPEND="$(cat <<'PS'
$ProgressPreference = "SilentlyContinue"; $ErrorActionPreference = "Stop"
$dir = Join-Path $env:TEMP "hot_cargo_pc"; New-Item -ItemType Directory -Force $dir | Out-Null
[IO.File]::AppendAllText((Join-Path $dir ($env:PC_CALL + ".in")), [Console]::In.ReadToEnd())
PS
)"
# PS_PC_RUN: runs PC_SCRIPT in its own powershell.exe, with <call>.in and its own stdin (the last part) as the script's stdin,
# gunzipped. It prints "PC_OUT inline <bytes> <sha256>" and stdout in base64, or "PC_OUT spool <bytes> <sha256>" and keeps
# stdout in <call>.out for PS_PC_FETCH. Then it writes the script's stderr to its own and exits with the script's exit code.
PS_PC_RUN="$(cat <<'PS'
$ProgressPreference = "SilentlyContinue"; $ErrorActionPreference = "Stop"
$dir = Join-Path $env:TEMP "hot_cargo_pc"; $base = Join-Path $dir $env:PC_CALL
New-Item -ItemType Directory -Force $dir | Out-Null
Get-ChildItem $dir -File | Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-1) } | Remove-Item -Force -ErrorAction SilentlyContinue
$script = $env:PC_SCRIPT; Remove-Item Env:PC_SCRIPT, Env:PC_CALL
$command = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes('$ProgressPreference = "SilentlyContinue"; ' + $script))
if ($command.Length -gt 32000) { throw "pc: the script has $($script.Length) characters; the Windows command line takes about 12,000" }
$in = [Console]::In.ReadToEnd()
if (Test-Path "$base.in") { $in = [IO.File]::ReadAllText("$base.in") + $in; Remove-Item "$base.in" -ErrorAction SilentlyContinue }
# The script's stdin, decoded before the script starts, so that broken input fails before the script runs.
$data = [IO.MemoryStream]::new()
if ($in) { [IO.Compression.GZipStream]::new([IO.MemoryStream]::new([Convert]::FromBase64String($in)), [IO.Compression.CompressionMode]::Decompress).CopyTo($data); $data.Position = 0 }
$p = New-Object Diagnostics.Process; $s = $p.StartInfo
$s.FileName = "powershell.exe"; $s.Arguments = "-NoProfile -NonInteractive -OutputFormat Text -EncodedCommand $command"; $s.WorkingDirectory = $env:USERPROFILE
$s.UseShellExecute = $false; $s.CreateNoWindow = $true
$s.RedirectStandardInput = $true; $s.RedirectStandardOutput = $true; $s.RedirectStandardError = $true
# .NET Framework writes the preamble of [Console]::InputEncoding into a redirected stdin first. A UTF-8 code page has one.
if ($data.Length -and [Console]::InputEncoding.GetPreamble().Length) { throw "pc: [Console]::InputEncoding ($([Console]::InputEncoding.WebName)) would put a byte order mark before stdin; PS_PC_RUN needs a change for this PC" }
[void]$p.Start()
$out = [IO.File]::Create("$base.out"); $err = [IO.File]::Create("$base.err")
$copies = $p.StandardOutput.BaseStream.CopyToAsync($out), $p.StandardError.BaseStream.CopyToAsync($err)
# A script that does not read all of its stdin ends the pipe early, as with any pipe: the rest is lost, with no error.
try { $data.CopyTo($p.StandardInput.BaseStream); $p.StandardInput.Close() } catch { }
$p.WaitForExit(); foreach ($c in $copies) { $c.Wait() }; $out.Close(); $err.Close()
$size = (Get-Item "$base.out").Length; $hash = (Get-FileHash "$base.out" -Algorithm SHA256).Hash.ToLower()
if ($size -le 131072) { "PC_OUT inline $size $hash"; [Convert]::ToBase64String([IO.File]::ReadAllBytes("$base.out")); Remove-Item "$base.out" -ErrorAction SilentlyContinue }
else { "PC_OUT spool $size $hash" }
$e = [IO.File]::ReadAllBytes("$base.err"); Remove-Item "$base.err" -ErrorAction SilentlyContinue
$keep = [Math]::Min($e.Length, 65536); $stderr = [Console]::OpenStandardError(); $stderr.Write($e, $e.Length - $keep, $keep); $stderr.Flush()
exit $p.ExitCode
PS
)"
# PS_PC_FETCH: streams <call>.out (exec.run) and removes it. exec.run mixes stderr into the bytes, so it uses .NET calls only.
PS_PC_FETCH="$(cat <<'PS'
$ProgressPreference = "SilentlyContinue"; $ErrorActionPreference = "Stop"
$f = [IO.Path]::Combine($env:TEMP, "hot_cargo_pc", $env:PC_CALL + ".out")
$in = [IO.File]::OpenRead($f); $out = [Console]::OpenStandardOutput(); $in.CopyTo($out); $out.Flush(); $in.Close()
# A file that a virus scan holds for a moment stays, and PS_PC_RUN removes it after a day.
try { [IO.File]::Delete($f) } catch { }
PS
)"

# The player hold: while <container>/.state/player-hold exists, the main slot belongs to the player.
# Then nothing may start or stop a game in slot main, even when it looks closed (the player can be between two sessions).
# scripts/player-hold.sh sets and clears it. Only the coordinator clears it, when the player says the PC is free.
PLAYER_HOLD="$REPO_ROOT/../.state/player-hold"
# refuse_if_player_hold start (scripts that start a game) also refuses a windowed test slot (SLOT_WINDOWED=1,
# scripts/screens.sh): a window could take focus or GPU time from the player. Stopping one stays allowed; headless test
# slots stay allowed.
refuse_if_player_hold() {
  if [[ "$SLOT" == main && -e "$PLAYER_HOLD" ]]; then
    echo "refused: the player holds the main slot ($PLAYER_HOLD). Use test slots, or ask the coordinator." >&2
    exit 3
  fi
  if [[ "${1:-}" == start && "$SLOT" != main && "${SLOT_WINDOWED:-}" == 1 && -e "$PLAYER_HOLD" ]]; then
    echo "refused: the player plays ($PLAYER_HOLD); a windowed test slot could disturb the game. Try again when the hold ends." >&2
    exit 3
  fi
}

# PowerShell snippet that sets:
#   $game     game install folder
#   $mainMods the player's own Mods folder (used for the default mod path)
#   $root     save folder of the selected slot
#   $mods     Mods folder of the selected slot
#   $modDir   hot_cargo folder in $mods
#   $pidFile  file with the process id of the slot's game, for slots other than main (information only)
# Get-SlotProcess finds games by their command line, never by a pid file: Windows reuses process ids, so a stale pid
# file can name the player's game (a stop of a test slot then kills it).
# - main: every Cosmoteer process whose command line has no "HotCargoSlots\" path, with or without --headless. A process
#   whose command line cannot be read counts as main too, so an unknown game is never taken for a test game.
# - a test slot: only games with this slot's --rootsavepath folder (the closing quote keeps t1 apart from t10), windowed
#   (scripts/screens.sh) or headless. So a windowed test game is never taken for the player's game.
#   $slotArgs extra game arguments for the slot: test slots run headless, or with a window when SLOT_WINDOWED=1
# PS_PATHS_BODY is the part after $slot and $windowed: the PC-side suite runner (scripts/pc-suite.ps1) sets those two itself
# and runs the body once for each slot that it uses.
PS_PATHS_BODY='$game="'"$PC_GAME_DIR"'";
$mainRoot = Get-ChildItem "$env:USERPROFILE\Saved Games\Cosmoteer" -Directory | Where-Object { Test-Path (Join-Path $_.FullName "Mods") } | Select-Object -First 1 -ExpandProperty FullName
if (-not $mainRoot) { throw "Cosmoteer save folder not found" }
$mainMods = Join-Path $mainRoot "Mods"
if ($slot -eq "main") { $root = $mainRoot; $slotArgs = @() }
else { $root = Join-Path $env:USERPROFILE "HotCargoSlots\$slot"; $slotArgs = @("--nosteam", "--cores", "2", "--rootsavepath", "`"$root`"", "--rootcachepath", "`"$root\Caches`""); if (-not $windowed) { $slotArgs = @("--headless") + $slotArgs } }
$mods = Join-Path $root "Mods"; $modDir = Join-Path $mods "hot_cargo"; $pidFile = Join-Path $root "hot_cargo.pid";
function Get-SlotProcess { $all = @(Get-CimInstance Win32_Process -Filter ("Name = " + [char]39 + "Cosmoteer.exe" + [char]39)); if ($slot -eq "main") { $all | Where-Object { -not ($_.CommandLine -like "*HotCargoSlots\*") } | ForEach-Object { Get-Process -Id $_.ProcessId -ErrorAction SilentlyContinue } } else { $mark = "HotCargoSlots\" + $slot + [char]34; $all | Where-Object { $_.CommandLine -like "*$mark*" } | ForEach-Object { Get-Process -Id $_.ProcessId -ErrorAction SilentlyContinue } } }
'
PS_PATHS='$slot="'"$SLOT"'"; $windowed = "'"${SLOT_WINDOWED:-}"'" -eq "1";'"$PS_PATHS_BODY"

# PowerShell snippet that reads a tar from stdin into the new folder $unpackDir and makes sure that the build $hash is in the
# build cache (%USERPROFILE%\HotCargoSlots\_builds\<hash>, the 30 newest stay). Set $hash and $unpackDir before it. It sets
# $cache and $cacheState. When the cache has no such build and the tar has no "build" folder, it removes $unpackDir, prints
# NEED_UPLOAD and ends the PC call: the caller then sends the tar again with the build. A complete build folder has the file
# "ok" and moves into place in one step. Used by deploy.sh and pc-suite.sh.
PS_RECEIVE_BUILD='
$builds = Join-Path $env:USERPROFILE "HotCargoSlots\_builds"; $cache = Join-Path $builds $hash; $cacheState = "cached build " + $hash
if (Test-Path $unpackDir) { Remove-Item $unpackDir -Recurse -Force }
New-Item -ItemType Directory -Force $unpackDir | Out-Null
$tar = Join-Path $unpackDir "in.tar"; $in = [Console]::OpenStandardInput(); $out = [IO.File]::Create($tar); $in.CopyTo($out); $out.Close()
tar.exe -xf $tar -C $unpackDir; if ($LASTEXITCODE -ne 0) { throw "tar failed" }
Remove-Item $tar -Force
$new = Join-Path $unpackDir "build"
if (-not (Test-Path (Join-Path $cache "ok"))) {
  if (-not (Test-Path $new)) { Remove-Item $unpackDir -Recurse -Force; "NEED_UPLOAD"; return }
  New-Item -ItemType File (Join-Path $new "ok") | Out-Null
  if ((Test-Path $cache) -and -not (Test-Path (Join-Path $cache "ok"))) { Remove-Item $cache -Recurse -Force }
  # Another slot can upload the same build at the same time. Then its copy wins.
  try { Move-Item $new $cache } catch { }
  if (-not (Test-Path (Join-Path $cache "ok"))) { throw "build $hash is not in the cache after the upload" }
  $cacheState = "uploaded build " + $hash
  Get-ChildItem $builds -Directory | Where-Object { $_.Name -notlike "tmp-*" } | Sort-Object LastWriteTime -Descending | Select-Object -Skip 30 | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
}
if (Test-Path $new) { Remove-Item $new -Recurse -Force }
(Get-Item $cache).LastWriteTime = Get-Date
'

# PowerShell snippet that starts the slot's game (needs PS_PATHS before it). run.sh and deploy.sh (autotest mode) use it.
# main: with a window, minimized, so it does not take focus. Test slots: headless, no window at all; with SLOT_WINDOWED=1
# (scripts/screens.sh) with graphics, minimized.
PS_START='
if (Get-SlotProcess) { "already running in slot $slot" } else {
  $exe = Join-Path $game "Bin\Cosmoteer.exe"; $bin = Join-Path $game "Bin"
  if ($slot -eq "main") { Start-Process -FilePath $exe -WorkingDirectory $bin -WindowStyle Minimized; "started (main, minimized)" }
  else {
    $style = if ($windowed) { "Minimized" } else { "Hidden" }
    $p = Start-Process -FilePath $exe -WorkingDirectory $bin -ArgumentList $slotArgs -WindowStyle $style -PassThru
    [IO.File]::WriteAllText($pidFile, [string]$p.Id); "started (slot $slot, " + $(if ($windowed) { "windowed, minimized" } else { "headless" }) + ", pid " + $p.Id + ")"
  }
}'
