# Starts the headless server and two clients that walk in circles, lets them run,
# then stops them and prints what each one saw. Run after Water Road > Build Server and Client.
#   powershell -ExecutionPolicy Bypass -File Tools\run-local-test.ps1 [-Seconds 25] [-Keep]
# -Keep leaves everything running (close the windows yourself; stop the server with Stop-Process).
param([int]$Seconds = 25, [switch]$Keep)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$logs = Join-Path $root 'Builds\Logs'
New-Item -ItemType Directory -Force $logs | Out-Null
Remove-Item "$logs\*.log", "$logs\*.png" -ErrorAction SilentlyContinue

$server = Start-Process (Join-Path $root 'Builds\Server\WaterRoadServer.exe') -PassThru -WindowStyle Hidden `
    -ArgumentList @('-batchmode', '-nographics', '-logFile', "$logs\server.log")
Start-Sleep 3
$clients = @()
foreach ($n in 1, 2) {
    $clients += Start-Process (Join-Path $root 'Builds\Client\WaterRoad.exe') -PassThru -ArgumentList @(
        '-screen-fullscreen', '0', '-screen-width', '640', '-screen-height', '360', '-popupwindow',
        '-connect', '127.0.0.1', '-autowalk', '-shot', "$logs\client$n.png", '-logFile', "$logs\client$n.log")
}
if ($Keep) { Write-Host "Running. Server PID $($server.Id)."; return }

Start-Sleep $Seconds
$clients + $server | ForEach-Object { if (-not $_.HasExited) { Stop-Process -Id $_.Id -Force } }
Start-Sleep 1
foreach ($f in 'server', 'client1', 'client2') {
    Write-Host "== $f =="
    Get-Content "$logs\$f.log" | Select-String '\[WaterRoad\]' | Select-Object -Last 4 | ForEach-Object { $_.Line }
}
