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
#   PC_MACHINE="my-pc"   # the kitshn machine name of the PC that runs Cosmoteer, as "kitshn run" takes it
LOCAL_CONFIG="$(dirname "${BASH_SOURCE[0]}")/pc.local.sh"
if [[ -f "$LOCAL_CONFIG" ]]; then source "$LOCAL_CONFIG"; fi
PC_MACHINE="${PC_MACHINE:?set PC_MACHINE in scripts/pc.local.sh (see the top of scripts/pc.sh)}"
PC_GAME_DIR="${PC_GAME_DIR:-C:\\Program Files (x86)\\Steam\\steamapps\\common\\Cosmoteer}"
SLOT="${SLOT:-main}"
# Path of the kitshn CLI. A specific name, so a variable of a script that sources pc.sh cannot shadow it.
KITSHN_CLI="${KITSHN_CLI:-$HOME/.local/bin/kitshn}"
REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
SHARED_GAME="$REPO_ROOT/../.game"

# pc <PowerShell script>: runs the script on the PC with "kitshn run", as the calling agent's thread: T3 gives each agent
# session a kitshn attestation (KITSHN_ATTEST_FILE) and removes it when the session ends. The script runs in Windows
# PowerShell (powershell.exe -NoProfile -NonInteractive -OutputFormat Text -EncodedCommand, in the user's home folder).
# Without -OutputFormat Text, -EncodedCommand writes errors to stderr as CLIXML.
# - stdin streams to the script byte for byte. With no stdin (a terminal or /dev/null), pc sends none (-n).
# - stdout comes back byte for byte (a tar works), then stderr. The exit code is the script's.
# - Exit code 3: kitshn refused the call (PC_REFUSED_TEXTS) or waits for the owner's approval; kitshn's message, with the
#   /ask link, is on stderr. The PC scripts never exit with 3 themselves. Other failures of the link exit with 1.
#   An approval of one call does not cover the next one (each call sends a new script): approve a time window, or give
#   the thread a control Wire on the PC.
# Known limits: a script of at most about 12,000 characters, because the Windows command line takes 32,767 and
# -EncodedCommand needs 8 for every 3. deploy.sh sends the longest, about 3,900; revisit with a script file on the PC when
# a caller needs more. While the cut-off guard (below) is in place, the output comes when the script ends.
pc() (
  set -o pipefail
  [[ $# -eq 1 ]] || { echo "pc: takes one PowerShell script, not $# arguments" >&2; exit 2; }
  script="$(pc_encode '$ProgressPreference = "SilentlyContinue"; '"$1")"
  (( ${#script} <= 32000 )) || { echo "pc: the script has ${#1} characters; the Windows command line takes about 12,000" >&2; exit 2; }
  no_stdin=""; if [[ -t 0 || /dev/stdin -ef /dev/null ]]; then no_stdin=-n; fi
  tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
  rc=0
  # The cut-off guard: PC_CUT_GUARD runs the script (PC_SCRIPT) on the PC, and pc_cut_guard checks its output here.
  "$KITSHN_CLI" run "$PC_MACHINE" ${no_stdin:+"$no_stdin"} --intent "Hot Cargo: a PC script (scripts/pc.sh)" --env "PC_SCRIPT=$script" \
    -- powershell.exe -NoProfile -NonInteractive -OutputFormat Text -EncodedCommand "$(pc_encode "$PC_CUT_GUARD")" > "$tmp/out" 2> "$tmp/err" || rc=$?
  if pc_cut_guard "$tmp/out"; then
    cat "$tmp/err" >&2
    # Windows exit codes take 32 bits and bash keeps the low 8, so a crash code whose low 8 bits are 0 stays a failure.
    if (( code != 0 && (code & 255) == 0 )); then code=1; fi
    exit $(( code & 255 ))
  fi
  cat "$tmp/err" >&2
  for refused in "${PC_REFUSED_TEXTS[@]}"; do if grep -qF -- "$refused" "$tmp/err"; then rc=3; fi; done
  if (( rc == 3 )); then
    echo "pc: kitshn refused the PC call or waits for approval: this thread has no kitshn identity now (its turn ended), no Wire on $PC_MACHINE, or an Ask waits (link above)" >&2
    exit 3
  fi
  echo "pc: the output of the PC script is cut off or has no end line ($(wc -c < "$tmp/out" | tr -d ' ') bytes, kitshn exit code $rc): kitshn cut it (the kitshn bug at PC_CUT_GUARD), the link failed, or the script did not start (stderr above)" >&2
  exit 1
)

# pc_encode <text>: the text as UTF-16LE in base64, as powershell.exe -EncodedCommand takes it.
pc_encode() { printf '%s' "$1" | iconv -f UTF-8 -t UTF-16LE | base64 | tr -d '\n'; }

# kitshn's texts for a call that this thread may not make (kitshn 50ecfd65). kitshn prints "<op>: <message> (refused)." for an
# attestation that is not valid, an unknown member or no Wire, and "(paused)." while kitshn is paused (exit code 255). The
# machine CLI names KITSHN_ATTEST_FILE when T3 removed the file, and asks for an identity when there is none (exit code 1).
# An approval wait is exit code 3. scripts/test-pc-suite.sh fakes each one.
PC_REFUSED_TEXTS=("(refused)." "(paused)." "KITSHN_ATTEST_FILE names " "set KITSHN_TOKEN, KITSHN_ATTEST or KITSHN_ATTEST_FILE")

# The cut-off guard. kitshn's job shim on Windows closes the stdout pipe on a fixed 2 s timer, so "kitshn run" cuts long
# output off at a random point and still exits 0 (kitshn 50ecfd65; a kitshn fix is on its way). PC_CUT_GUARD ends the
# script's stdout with the line "PC_END <bytes> <sha256> <exit code>", and pc_cut_guard passes on only output that matches it.
# Delete the guard once the kitshn fix is live on the PC (scripts/check-pc-link.sh then passes its large download): delete
# PC_CUT_GUARD and pc_cut_guard, and let pc run powershell.exe -EncodedCommand "$script" itself, with stdout, stderr and the
# exit code of "kitshn run" as they come.
# PC_CUT_GUARD: starts PC_SCRIPT in its own powershell.exe, which takes the stdin and stderr of this one as they are. It
# passes the script's stdout on while it counts and hashes it, then writes the PC_END line and exits with the script's exit
# code. Progress records stay off: with redirected output, Windows PowerShell can write them to stderr as "#< CLIXML".
PC_CUT_GUARD="$(cat <<'PS'
$ProgressPreference = "SilentlyContinue"; $ErrorActionPreference = "Stop"
$p = New-Object Diagnostics.Process; $s = $p.StartInfo
$s.FileName = "powershell.exe"; $s.Arguments = "-NoProfile -NonInteractive -OutputFormat Text -EncodedCommand $env:PC_SCRIPT"
$s.WorkingDirectory = $env:USERPROFILE; $s.UseShellExecute = $false; $s.CreateNoWindow = $true; $s.RedirectStandardOutput = $true
Remove-Item Env:PC_SCRIPT
[void]$p.Start()
$from = $p.StandardOutput.BaseStream; $to = [Console]::OpenStandardOutput(); $sha = [Security.Cryptography.SHA256]::Create()
$buffer = New-Object byte[] 65536; [long]$bytes = 0
while (($n = $from.Read($buffer, 0, $buffer.Length)) -gt 0) { $to.Write($buffer, 0, $n); [void]$sha.TransformBlock($buffer, 0, $n, $null, 0); $bytes += $n }
[void]$sha.TransformFinalBlock($buffer, 0, 0); $p.WaitForExit()
$end = [Text.Encoding]::ASCII.GetBytes("`nPC_END $bytes " + [BitConverter]::ToString($sha.Hash).Replace("-", "").ToLower() + " " + $p.ExitCode + "`n")
$to.Write($end, 0, $end.Length); $to.Flush()
exit $p.ExitCode
PS
)"
# pc_cut_guard <output file>: true when the file ends with a PC_END line that matches the bytes before it. Then it prints those
# bytes (the script's own stdout) and sets code to the script's exit code.
pc_cut_guard() {
  local end mark bytes sha content
  end="$(tail -c 200 "$1" | tail -n 1 | tr -d '\0')"
  read -r mark bytes sha code <<<"$end" || true
  [[ "$mark" == PC_END && -n "$bytes" && "$bytes" != *[!0-9]* && -n "${code#-}" && "${code#-}" != *[!0-9]* ]] || return 1
  (( $(wc -c < "$1") == bytes + ${#end} + 2 )) || return 1
  # BSD head refuses -c 0.
  content=(head -c "$bytes" "$1"); (( bytes > 0 )) || content=(true)
  [[ "$("${content[@]}" | shasum -a 256 | cut -d' ' -f1)" == "$sha" ]] || return 1
  "${content[@]}"
}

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
