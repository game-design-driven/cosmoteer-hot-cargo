# Hot Cargo logs local time without a date. A phase lasts less than half a day, so use the closest day.
function Get-ScriptTime([string]$log, [string]$eventName, [datetime]$start) {
  if ($log -notmatch "(?m)^(\d\d:\d\d:\d\d\.\d{3}) INFO (?:\(\d+ log lines lost before this one\) )?AUTOTEST $eventName\b") { return $null }
  $time = $start.Date.Add([TimeSpan]::Parse($Matches[1], [Globalization.CultureInfo]::InvariantCulture))
  if ($time -lt $start.AddHours(-12)) { return $time.AddDays(1) }
  if ($time -gt $start.AddHours(12)) { return $time.AddDays(-1) }
  return $time
}
