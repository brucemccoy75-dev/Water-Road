# The painted icons and faces in the real client: a dev server and one scripted bot that fills the
# hotbar with abilities and an item, talks to Maud at the Ford (her painted face plate), then
# opens the bag (with a tooltip) and crafting. Shots go to Temp\icon-shots\<tag>-*.png (Temp is git-ignored).
#   powershell -ExecutionPolicy Bypass -File Tools\test-icons.ps1 -Tag after
# Port 7775, so a server on 7770-7774 is left alone.
param([string]$Tag = 'icons', [int]$Width = 1600, [int]$Height = 900, [int]$QuitAfter = 150, [int]$Port = 7775)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$logs = Join-Path $root 'Builds\Logs'
$shots = Join-Path $root 'Temp\icon-shots'
$db = Join-Path $logs 'test-icons.db'
New-Item -ItemType Directory -Force $logs, $shots | Out-Null
Remove-Item "$db*" -ErrorAction SilentlyContinue

$give = 'copper_axe rusty_sword stalker_vest welding_mask bark_shield hunting_bow ration_xp ration_speed eel_cell wood stone reeds copper_ore salvage bone wolf_pelt boar_hide' -split ' ' |
    ForEach-Object { "say /give $_" }
$s = @(
  'waitintro; say /level 8; say /heal; say /dawn; wait 2'
  ($give -join '; ')
  'hotbar 1 taunt; hotbar 2 warcry; hotbar 3 quick_wall; hotbar 4 spark; hotbar 5 item:ration_xp; hotbar 6 recall; wait 2'
  "shot $shots\$Tag-1-hotbar.png"
  "say /tp 309 513; wait 3; talk builder; wait 3; shot $shots\$Tag-2-dialog-maud.png; choose bye; wait 1"
  "window Bag; hover bag1; wait 2; shot $shots\$Tag-4-bag.png; hover"
  "window Craft; wait 2; shot $shots\$Tag-5-craft.png"
  'wait 1; quit'
) -join '; '

$server = Start-Process (Join-Path $root 'Builds\Server\WaterRoadServer.exe') -PassThru -WindowStyle Hidden `
    -ArgumentList @('-batchmode', '-nographics', '-dev', '-port', "$Port", "-db=$db", '-logFile', "$logs\icons-server.log")
Start-Sleep 4
$bot = Start-Process (Join-Path $root 'Builds\Client\WaterRoad.exe') -PassThru -ArgumentList @(
  '-screen-fullscreen', '0', '-screen-width', "$Width", '-screen-height', "$Height", '-connect', '127.0.0.1', '-port', "$Port",
  '-login', 'icons:river321', '-character', 'Moor:modern:building', '-script', "`"$s`"", '-quitafter', "$QuitAfter",
  '-logFile', "$logs\icons-bot.log")
$bot.WaitForExit(($QuitAfter + 20) * 1000) | Out-Null
Start-Sleep 2
if (-not $server.HasExited) { Stop-Process -Id $server.Id -Force }

Write-Host "== bot =="
Get-Content "$logs\icons-bot.log" | Select-String '\[WaterRoad\] bot:|Exception|error CS' | ForEach-Object { $_.Line }
Write-Host "== server =="
Get-Content "$logs\icons-server.log" | Select-String 'Exception' | ForEach-Object { $_.Line }
Get-ChildItem $shots -Filter "$Tag-*.png" | ForEach-Object { $_.FullName }
