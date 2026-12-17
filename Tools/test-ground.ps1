# The ground and grass pass: a dev server and one scripted bot that stops at seven places (Plains by
# the river, the Stone Ring, the deep forest floor, the riverbank, the forest edge, a trail, the Ford
# hamlet), looks from just behind the shoulder, measures the frame rate and shoots each one to
# Temp\ground-shots\<tag>-*.png (Temp is git-ignored).
#   powershell -ExecutionPolicy Bypass -File Tools\test-ground.ps1 -Tag after
# Port 7774, so a server on 7770-7773 is left alone.
param([string]$Tag = 'shot', [int]$Width = 1600, [int]$Height = 900, [int]$QuitAfter = 200, [int]$Port = 7774, [string]$Builds = '', [string]$Shots = '')
# -Builds Test runs Builds\ServerTest and Builds\ClientTest; -Shots writes the pictures somewhere other than Temp\ground-shots.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$logs = Join-Path $root 'Builds\Logs'
$shots = if ($Shots) { $Shots } else { Join-Path $root 'Temp\ground-shots' }
$db = Join-Path $logs 'test-ground.db'
New-Item -ItemType Directory -Force $logs, $shots | Out-Null
Remove-Item "$db*" -ErrorAction SilentlyContinue

# Each stop: teleport, face a compass yaw (0 north, 90 east), camera (yaw from facing, metres back, pitch).
$s = @(
  'waitintro; say /level 8; say /heal; say /dawn; wait 2'
  "say /tp 1300 398; wait 4; face 51; cam 0 3.5 4; wait 3; fps 4; shot $shots\$Tag-1-plains.png"
  "say /tp 308 600; wait 4; face 50; cam 0 3.5 4; wait 3; fps 4; shot $shots\$Tag-2-stone-ring.png"
  "say /tp 600 650; wait 4; face 20; cam 0 3.5 6; wait 3; fps 4; shot $shots\$Tag-3-deep-forest.png"
  "say /tp 700 488; wait 4; face 190; cam 0 3.5 10; wait 3; fps 4; shot $shots\$Tag-4-riverbank.png"
  "say /tp 1090 400; wait 4; face 80; cam 0 3.5 4; wait 3; fps 4; shot $shots\$Tag-5-forest-edge.png"
  "say /tp 640 484; wait 4; face 90; cam 0 3.5 8; wait 3; fps 4; shot $shots\$Tag-6-trail.png"
  "say /tp 488 498; wait 4; face 160; cam 0 5 12; wait 3; fps 4; shot $shots\$Tag-7-ford.png"
  'cam off; wait 1; quit'
) -join '; '

$server = Start-Process (Join-Path $root "Builds\Server$Builds\WaterRoadServer.exe") -PassThru -WindowStyle Hidden `
    -ArgumentList @('-batchmode', '-nographics', '-dev', '-port', "$Port", "-db=$db", '-logFile', "$logs\ground-server.log")
Start-Sleep 4
$bot = Start-Process (Join-Path $root "Builds\Client$Builds\WaterRoad.exe") -PassThru -ArgumentList @(
  '-screen-fullscreen', '0', '-screen-width', "$Width", '-screen-height', "$Height", '-connect', '127.0.0.1', '-port', "$Port",
  '-login', 'ground:river321', '-character', 'Moor:modern:building', '-script', "`"$s`"", '-quitafter', "$QuitAfter",
  '-logFile', "$logs\ground-bot.log")
$bot.WaitForExit(($QuitAfter + 20) * 1000) | Out-Null
Start-Sleep 2
if (-not $server.HasExited) { Stop-Process -Id $server.Id -Force }

Write-Host "== bot =="
Get-Content "$logs\ground-bot.log" | Select-String '\[WaterRoad\] bot:|Exception|error CS' | ForEach-Object { $_.Line }
