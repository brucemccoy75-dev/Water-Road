# The woods and Watch Hill: a dev server and one scripted bot that tours the trails, the clearings,
# the landmarks and the hill, takes screenshots (Builds\Logs\terrain-*.png) and measures the frame
# rate at each stop, then checks binding, gathering, NPCs and a raider camp still work.
#   powershell -ExecutionPolicy Bypass -File Tools\test-terrain.ps1
# Port 7772, so a server on the usual 7770 (or a test-play run on 7771) is left alone.
param([switch]$Keep, [int]$Width = 1600, [int]$Height = 900, [int]$QuitAfter = 420, [int]$Port = 7772)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$logs = Join-Path $root 'Builds\Logs'
$db = Join-Path $logs 'test-terrain.db'
New-Item -ItemType Directory -Force $logs | Out-Null
if (-not $Keep) { Remove-Item "$db*" -ErrorAction SilentlyContinue }

# Each stop: teleport, face a compass yaw (0 north, 90 east), set the camera, settle, measure, shoot.
$s = @(
  'waitintro; say /level 8; say /heal'
  # A trail in the wood: the Bone Tree loop between the Ford Stone and the too-perfect glade.
  "say /tp 622 552; wait 4; face 55; cam 0 4 6; wait 2; fps 4; shot $logs\terrain-trail.png"
  # Deepwood, south of the river, on the way to the Drowned Hollow.
  "say /tp 600 300; wait 4; face 160; cam 0 4 6; wait 2; fps 4; shot $logs\terrain-deepwood.png"
  # The Stone Ring from its south edge.
  "say /tp 318 582; wait 4; face 0; cam 0 7 12; wait 2; fps 4; shot $logs\terrain-clearing.png"
  # The Bone Tree over the canopy from the too-perfect glade.
  "say /tp 712 592; wait 4; face 74; cam 0 3 -14; wait 2; fps 3; shot $logs\terrain-bonetree.png"
  # The Moss Lantern Glade and the Drowned Hollow.
  "say /tp 870 228; wait 4; face 70; cam 0 6 10; wait 2; shot $logs\terrain-moss.png"
  "say /tp 612 236; wait 4; face 60; cam 0 6 12; wait 2; shot $logs\terrain-hollow.png"
  # The ford and the log bridge.
  "say /tp 590 478; wait 4; face 180; cam 0 5 14; wait 2; shot $logs\terrain-ford.png"
  "say /tp 1022 330; wait 4; face 330; cam 0 6 10; wait 2; shot $logs\terrain-bridge.png"
  # Watch Hill from the river bank, then the summit looking back down the valley.
  "say /tp 1436 374; wait 4; face 12; cam 0 4 -6; wait 2; fps 3; shot $logs\terrain-hill-river.png"
  "say /tp 1452 470; wait 4; face 30; cam 0 4 4; wait 2; shot $logs\terrain-hill-trail.png"
  "say /tp 1474 530; wait 5; face 250; cam 0 7 14; wait 2; fps 3; shot $logs\terrain-summit.png"
  # Plains tor and open country.
  "say /tp 1270 230; wait 4; face 60; cam 0 5 6; wait 2; fps 3; shot $logs\terrain-plains.png"
  # Still working: bind, gather, NPCs and a raider camp; the Stone Ring wakes; the minimap has trails.
  'cam off; say /tpm 1; wait 3; interact; wait 1; client; gather wood 1; say /bag'
  'say /tp 322 486; wait 4; say /npcs'
  'say /tp 1200 236; wait 4; say /npcs'
  "say /tp 318 610; wait 10; say /npcs; wait 1; shot $logs\terrain-hud.png"
  'say /tp 1478 548; wait 5; client; quit'
) -join '; '

$server = Start-Process (Join-Path $root 'Builds\Server\WaterRoadServer.exe') -PassThru -WindowStyle Hidden `
    -ArgumentList @('-batchmode', '-nographics', '-dev', '-port', "$Port", "-db=$db", '-logFile', "$logs\terrain-server.log")
Start-Sleep 4
$bot = Start-Process (Join-Path $root 'Builds\Client\WaterRoad.exe') -PassThru -ArgumentList @(
  '-screen-fullscreen', '0', '-screen-width', "$Width", '-screen-height', "$Height", '-connect', '127.0.0.1', '-port', "$Port",
  '-login', 'terra:river321', '-character', 'Terra:modern:building', '-script', "`"$s`"", '-quitafter', "$QuitAfter",
  '-logFile', "$logs\terrain-bot.log")
$bot.WaitForExit(($QuitAfter + 20) * 1000) | Out-Null
Start-Sleep 2
if (-not $server.HasExited) { Stop-Process -Id $server.Id -Force }

Write-Host "== server =="
Get-Content "$logs\terrain-server.log" | Select-String '\[WaterRoad\]' | Where-Object { $_.Line -notmatch 'server sees' } | ForEach-Object { $_.Line }
Write-Host "== bot =="
Get-Content "$logs\terrain-bot.log" | Select-String '\[WaterRoad\] bot:|Exception|error CS' | ForEach-Object { $_.Line }
