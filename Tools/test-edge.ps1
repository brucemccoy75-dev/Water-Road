# The forest edge: a dev server and one scripted bot that walks out of the woods along the bank path
# into the Plains, takes a wide look at the transition band from both banks and the mountain foot,
# shoots each stop (Builds\Logs\terrain-edge-*.png) and measures the frame rate there.
#   powershell -ExecutionPolicy Bypass -File Tools\test-edge.ps1
# Port 7773, so a server on 7770-7772 is left alone.
param([int]$Width = 1600, [int]$Height = 900, [int]$QuitAfter = 240, [int]$Port = 7773, [string]$Builds = '')
# -Builds Test runs Builds\ServerTest and Builds\ClientTest instead of the launcher's builds.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$logs = Join-Path $root 'Builds\Logs'
$db = Join-Path $logs 'test-edge.db'
New-Item -ItemType Directory -Force $logs | Out-Null
Remove-Item "$db*" -ErrorAction SilentlyContinue

# Each stop: teleport, face a compass yaw (0 north, 90 east), camera (yaw from facing, metres back, pitch).
$s = @(
  'waitintro; say /level 8; say /heal'
  # Where the woods meet the mountains, north and south (first, while it is still day).
  "say /tp 760 655; wait 4; face 10; cam 0 6 8; wait 3; fps 4; shot $logs\terrain-edge-8-north-foot.png"
  "say /tp 720 135; wait 4; face 190; cam 0 6 8; wait 3; fps 4; shot $logs\terrain-edge-9-south-foot.png"
  # Walking out of the forest along the bank path: still in the woods, the trees thinning, the open edge.
  "say /tp 975 400; wait 4; face 78; cam 20 4 6; wait 3; fps 4; shot $logs\terrain-edge-1-woods.png"
  "say /tp 1040 381; wait 4; face 72; cam 0 4 8; wait 3; fps 4; shot $logs\terrain-edge-2-thinning.png"
  "say /tp 1110 370; wait 4; face 66; cam 0 4 8; wait 3; fps 4; shot $logs\terrain-edge-3-hill.png"
  "say /tp 1190 373; wait 4; face 66; cam 0 4 6; wait 3; fps 4; shot $logs\terrain-edge-4-plains.png"
  # Looking back at the tree line from the grass.
  "say /tp 1260 400; wait 4; face 280; cam 0 5 6; wait 3; fps 4; shot $logs\terrain-edge-5-back.png"
  # Wide views of the band: north bank from out on the Plains, south bank past Raider Camp 1.
  "say /tp 1330 520; wait 4; face 265; cam 0 45 32; wait 3; fps 4; shot $logs\terrain-edge-6-wide-north.png"
  "say /tp 1320 230; wait 4; face 285; cam 0 45 32; wait 3; fps 4; shot $logs\terrain-edge-7-wide-south.png"
  'cam off; wait 1; client; quit'
) -join '; '

$server = Start-Process (Join-Path $root "Builds\Server$Builds\WaterRoadServer.exe") -PassThru -WindowStyle Hidden `
    -ArgumentList @('-batchmode', '-nographics', '-dev', '-port', "$Port", "-db=$db", '-logFile', "$logs\edge-server.log")
Start-Sleep 4
$bot = Start-Process (Join-Path $root "Builds\Client$Builds\WaterRoad.exe") -PassThru -ArgumentList @(
  '-screen-fullscreen', '0', '-screen-width', "$Width", '-screen-height', "$Height", '-connect', '127.0.0.1', '-port', "$Port",
  '-login', 'edge:river321', '-character', 'Edge:modern:building', '-script', "`"$s`"", '-quitafter', "$QuitAfter",
  '-logFile', "$logs\edge-bot.log")
$bot.WaitForExit(($QuitAfter + 20) * 1000) | Out-Null
Start-Sleep 2
if (-not $server.HasExited) { Stop-Process -Id $server.Id -Force }
Copy-Item (Join-Path $root 'Assets\WaterRoad\World\Map.png') "$logs\terrain-edge-map.png" -Force

Write-Host "== bot =="
Get-Content "$logs\edge-bot.log" | Select-String '\[WaterRoad\] bot:|Exception|error CS' | ForEach-Object { $_.Line }
