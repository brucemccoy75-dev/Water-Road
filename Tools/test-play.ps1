# Unattended play tests: a dev server (test commands on) and scripted bot clients.
#   powershell -ExecutionPolicy Bypass -File Tools\test-play.ps1 -Test m3
# Each bot logs in (making its account and character if needed) and runs a BotScript
# (see Assets/WaterRoad/Scripts/Runtime/BotScript.cs). The server's [WaterRoad] lines and
# the bots' own lines are printed at the end; screenshots land in Builds\Logs.
param([string]$Test = 'm3', [switch]$Keep, [int]$Width = 960, [int]$Height = 540)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$logs = Join-Path $root 'Builds\Logs'
$db = Join-Path $logs "test-$Test.db"
New-Item -ItemType Directory -Force $logs | Out-Null
if (-not $Keep) { Remove-Item "$db*" -ErrorAction SilentlyContinue }

# name, login, character, script
$tests = @{
  'm3' = @(
    @('ash', 'alice:river123', 'Ash:stone_age:building',
      "wait 1; say /status; walk 118 466 20; client; say /tpm 1; wait 1; interact; wait 1; say /status; say /hurt 40; wait 0.5; say /status; sit; wait 8; say /status; sit; shot $logs\m3-ash-bound.png; say /die; wait 3; say /status; client; say /die; wait 3; say /status; client; shot $logs\m3-ash-respawn.png; say /tp 400 330; wait 1; say /hurt 9999; wait 3; client; say /status; quit"),
    @('wren', 'bob:river456', 'Wren:modern:electronics',
      "wait 3; say hello from the riverbank; say /who; say /tpm 4; wait 1; interact; wait 1; say /status; shot $logs\m3-wren-plains.png; say /die; wait 3; client; say /status; quit")
  )
}

$bots = $tests[$Test]
if (-not $bots) { throw "no test named $Test" }
$server = Start-Process (Join-Path $root 'Builds\Server\WaterRoadServer.exe') -PassThru -WindowStyle Hidden `
    -ArgumentList @('-batchmode', '-nographics', '-dev', "-db=$db", '-logFile', "$logs\$Test-server.log")
Start-Sleep 4
$procs = @()
foreach ($b in $bots) {
  $procs += Start-Process (Join-Path $root 'Builds\Client\WaterRoad.exe') -PassThru -ArgumentList @(
    '-screen-fullscreen', '0', '-screen-width', "$Width", '-screen-height', "$Height", '-connect', '127.0.0.1',
    '-login', $b[1], '-character', $b[2], '-script', "`"$($b[3])`"", '-quitafter', '240', '-logFile', "$logs\$Test-$($b[0]).log")
  Start-Sleep 1
}
foreach ($p in $procs) { $p.WaitForExit(260000) | Out-Null }
Start-Sleep 2
if (-not $server.HasExited) { Stop-Process -Id $server.Id -Force }

Write-Host "== server =="
Get-Content "$logs\$Test-server.log" | Select-String '\[WaterRoad\]' | Where-Object { $_.Line -notmatch 'server sees' } | ForEach-Object { $_.Line }
foreach ($b in $bots) {
  Write-Host "== $($b[0]) =="
  Get-Content "$logs\$Test-$($b[0]).log" | Select-String '\[WaterRoad\] bot:|Exception|error CS' | ForEach-Object { $_.Line }
}
