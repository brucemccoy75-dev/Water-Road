# Milestone 2 check: accounts, characters and saving.
# Run 1 (-Fresh wipes the test save): two players log in (accounts made on the spot), create a
# character each, walk, quit. Run 2: the same players log back in and must appear where they stopped.
#   powershell -ExecutionPolicy Bypass -File Tools\test-save.ps1 -Fresh
param([switch]$Fresh, [int]$Seconds = 14)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$logs = Join-Path $root 'Builds\Logs'
$db = Join-Path $root 'Builds\Logs\test-save.db'
New-Item -ItemType Directory -Force $logs | Out-Null
if ($Fresh) { Remove-Item "$db*" -ErrorAction SilentlyContinue }

function Run-Round([int]$round) {
    $server = Start-Process (Join-Path $root 'Builds\Server\WaterRoadServer.exe') -PassThru -WindowStyle Hidden `
        -ArgumentList @('-batchmode', '-nographics', "-db=$db", '-logFile', "$logs\save-server-$round.log")
    Start-Sleep 3
    $common = @('-screen-fullscreen', '0', '-screen-width', '640', '-screen-height', '360', '-connect', '127.0.0.1', '-quitafter', "$Seconds")
    $walk = if ($round -eq 1) { @('-autowalk') } else { @() }
    $c1 = Start-Process (Join-Path $root 'Builds\Client\WaterRoad.exe') -PassThru -ArgumentList ($common + $walk + @(
        '-login', 'alice:river123', '-character', 'Ash:stone_age:building', '-shot', "$logs\save-$round-alice.png", '-logFile', "$logs\save-alice-$round.log"))
    $c2 = Start-Process (Join-Path $root 'Builds\Client\WaterRoad.exe') -PassThru -ArgumentList ($common + $walk + @(
        '-login', 'bob:river456', '-character', 'Wren:modern:electronics', '-logFile', "$logs\save-bob-$round.log"))
    $c1.WaitForExit(60000) | Out-Null
    $c2.WaitForExit(60000) | Out-Null
    Start-Sleep 2
    if (-not $server.HasExited) { Stop-Process -Id $server.Id -Force }
    Write-Host "== round $round server =="
    Get-Content "$logs\save-server-$round.log" | Select-String '\[WaterRoad\] (save file|account|.* logged|.* created|.* plays|saved)' | ForEach-Object { $_.Line }
}

Run-Round 1
Run-Round 2
