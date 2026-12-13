$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "pc-deadline.ps1")
$start = [datetime]"2026-12-12T23:57:30"
$log = @"
23:59:59.000 INFO AUTOTEST line 1: telename core
00:00:01.000 INFO AUTOTEST line 2: end
00:00:59.001 INFO AUTOTEST DONE
"@
$first = Get-ScriptTime $log "line" $start
if ($first -ne $start.AddSeconds(149)) { throw "missed on-time start across a late poll" }
$done = Get-ScriptTime $log "DONE" $first
if ($done -ne $first.AddSeconds(60).AddMilliseconds(1)) { throw "missed late completion across midnight" }
if (Get-ScriptTime "00:00:00.000 INFO AUTOTEST line 1: print AUTOTEST DONE" "DONE" $start) { throw "accepted echoed command" }
if (Get-ScriptTime "" "line" $start) { throw "empty log produced a start time" }
Write-Output "test-pc-deadline: ok"
