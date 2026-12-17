# The depth pass (12-17): one bot looks at the temple ruins, the badlands and the far valley with no HUD,
# measures the frame rate at each stop, then walks the new climbs and crossings for real (the Great
# Temple stair, the Twin Stairs, the step and round temples, a butte ramp, the log bridge and two plank bridges) and logs where it ends up.
#   powershell -ExecutionPolicy Bypass -File Tools\test-depth.ps1 -Builds Test -Shots C:\somewhere
# Port 7776, so a server on 7770-7775 is left alone.
param([string]$Tag = 'depth', [int]$Width = 1600, [int]$Height = 900, [int]$QuitAfter = 600, [int]$Port = 7776, [string]$Builds = '', [string]$Shots = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$logs = Join-Path $root 'Builds\Logs'
$shots = if ($Shots) { $Shots } else { Join-Path $root 'Temp\depth-shots' }
$db = Join-Path $logs 'test-depth.db'
New-Item -ItemType Directory -Force $logs, $shots | Out-Null
Remove-Item "$db*" -ErrorAction SilentlyContinue

function Stop([string]$name, [string]$where) { "$where; wait 3; fps 3; shot $shots\$Tag-$name.png" }
$s = @(
  'waitintro; hud off; say /level 10; say /god; say /heal; say /time 10; wait 2'
  (Stop 'temple-from-causeway' 'say /tp 1010 330; wait 4; faceat 1075 200; cam 0 3 3')
  (Stop 'temple-close' 'say /tp 1075 272; wait 4; faceat 1075 200; cam 0 3 6')
  (Stop 'south-bank-ruins' 'say /tp 1100 430; wait 4; face 180; cam 0 4 4')
  (Stop 'buttes-north' 'say /tp 1300 450; wait 4; face 0; cam 0 3 2')
  (Stop 'buttes-east' 'say /tp 1300 450; wait 4; face 90; cam 0 3 2')
  (Stop 'hoodoos' 'say /tp 1270 470; wait 4; faceat 1292 505; cam 0 3 2')
  (Stop 'forest-swells' 'say /tp 400 500; wait 4; face 0; cam 0 3 3')
  (Stop 'forest-swells-east' 'say /tp 400 500; wait 4; face 90; cam 0 3 3')
  (Stop 'watch-hill-west' 'say /tp 1478 540; wait 4; face 270; cam 0 5 6')
  'say /time 19.6; wait 2'
  (Stop 'golden-valley-east' 'say /tp 1300 450; wait 4; face 95; cam 0 3 1')
  (Stop 'golden-watch-hill-west' 'say /tp 1478 540; wait 4; face 270; cam 0 5 5')
  (Stop 'golden-temple' 'say /tp 1010 330; wait 4; faceat 1075 200; cam 0 3 3')
  'cam off; say /time 10; wait 1'
  # Walks: straight lines with the real character controller.
  'say /tp 1075 258; wait 4; faceat 1075 200; client; walk 1075 212 40; client; shot ' + "$shots\$Tag-walk-temple-top.png"
  'say /tp 1296.8 241.1; wait 4; walk 1302.1 191.3 45; client'
  'say /tp 1270.6 238.3; wait 4; walk 1275.9 188.5 45; client'
  'say /tp 1004.1 203.7; wait 4; walk 1000.5 174 40; client'
  'say /tp 1145 313.5; wait 4; walk 1149.4 292.9 30; client'
  'say /tp 1176 454; wait 4; walk 1203 530 60; walk 1213 556 20; client; shot ' + "$shots\$Tag-walk-butte-top.png"
  'say /tp 1010 402; wait 4; walk 1010 330 45; client'
  'say /tp 1335 402; wait 4; walk 1335 328 45; client'
  'say /tp 1765 398; wait 4; walk 1765 326 45; client'
  'wait 1; quit'
) -join '; '

$server = Start-Process (Join-Path $root "Builds\Server$Builds\WaterRoadServer.exe") -PassThru -WindowStyle Hidden `
    -ArgumentList @('-batchmode', '-nographics', '-dev', '-port', "$Port", "-db=$db", '-logFile', "$logs\depth-server.log")
Start-Sleep 4
$bot = Start-Process (Join-Path $root "Builds\Client$Builds\WaterRoad.exe") -PassThru -ArgumentList @(
  '-screen-fullscreen', '0', '-screen-width', "$Width", '-screen-height', "$Height", '-connect', '127.0.0.1', '-port', "$Port",
  '-login', 'depth:river1217', '-character', 'Dax:modern:building', '-script', "`"$s`"", '-quitafter', "$QuitAfter",
  '-logFile', "$logs\depth-bot.log")
$bot.WaitForExit(($QuitAfter + 20) * 1000) | Out-Null
Start-Sleep 2
if (-not $server.HasExited) { Stop-Process -Id $server.Id -Force }

Write-Host "== bot =="
Get-Content "$logs\depth-bot.log" | Select-String '\[WaterRoad\] bot:|Exception|error CS' | ForEach-Object { $_.Line }
