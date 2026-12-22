# The playtest heatmap: where players died, lingered, got stuck and fought, drawn over the valley map.
# The server logs these by itself while you play (Server/GameServer.Playtest.cs). This puts the logs and the
# map picture into one page, Builds\Heatmap\heatmap.html, and opens it in the browser. Double-click
# "Tools\Playtest Heatmap.bat", or:
#   powershell -ExecutionPolicy Bypass -File Tools\heatmap.ps1
# -Logs:   a log folder, or one .jsonl file (default: the launcher server's, Builds\Server\ServerData\waterroad-playtest;
#          test-play's are in Builds\Logs\test-<name>-playtest).
# -Last n: only the newest n sessions.   -Map: another map picture.   -Out: where the page goes.
# -Png:    also write heatmap.png, all four maps in one picture (needs Edge or Chrome).   -NoOpen: don't open it.
param([string]$Logs = '', [int]$Last = 0, [string]$Map = '', [string]$Out = '', [switch]$Png, [switch]$NoOpen)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (-not $Logs) { $Logs = Join-Path $root 'Builds/Server/ServerData/waterroad-playtest' }
if (-not $Map) { $Map = Join-Path $root 'Assets/WaterRoad/World/Map.png' }
if (-not $Out) { $Out = Join-Path $root 'Builds/Heatmap/heatmap.html' }
if (-not (Test-Path $Logs)) { Write-Host "No playtest logs at $Logs yet. The server starts one when you enter the world."; exit 1 }

# Sorted by name, which is the date and time each server run began.
$files = @(Get-ChildItem $Logs -Filter *.jsonl | Sort-Object Name)
if ($Last -gt 0) { $files = @($files | Select-Object -Last $Last) }
if ($files.Count -eq 0) { Write-Host "No playtest logs in $Logs yet."; exit 1 }

# Opened for sharing, so it works while the server is still writing.
function Read-Shared([string]$path) {
  $in = New-Object IO.FileStream($path, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::ReadWrite)
  try { $m = New-Object IO.MemoryStream; $in.CopyTo($m); return [Convert]::ToBase64String($m.ToArray()) } finally { $in.Dispose() }
}
$runs = foreach ($f in $files) { '{"name":"' + $f.BaseName + '","log":"' + (Read-Shared $f.FullName) + '"}' }
$picture = 'null'
if (Test-Path $Map) { $picture = '"' + (Read-Shared (Resolve-Path $Map).ProviderPath) + '"' } else { Write-Host "No map picture at $Map (Build World makes it); drawing without one." }
$data = '{"map":' + $picture + ',"runs":[' + ($runs -join ',') + ']}'

$page = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'heatmap/heatmap.html'))
$slot = '/*DATA*/null/*END*/'
if (-not $page.Contains($slot)) { throw 'heatmap.html has lost its DATA line' }
$folder = Split-Path $Out -Parent
if ($folder) { New-Item -ItemType Directory -Force $folder | Out-Null }
$Out = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out)
[IO.File]::WriteAllText($Out, $page.Replace($slot, $data), (New-Object Text.UTF8Encoding($false)))
Write-Host "Wrote $Out ($($files.Count) sessions)"

if ($Png) {
  $browser = @("${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe", "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe",
    "$env:ProgramFiles\Google\Chrome\Application\chrome.exe", '/usr/bin/google-chrome') | Where-Object { Test-Path $_ } | Select-Object -First 1
  if (-not $browser) { throw 'No Edge or Chrome found to draw the picture.' }
  $image = [IO.Path]::ChangeExtension($Out, '.png')
  if (Test-Path $image) { Remove-Item $image }
  $dir = Join-Path ([IO.Path]::GetTempPath()) ('wr-heatmap-' + [Guid]::NewGuid().ToString('N'))
  $url = ([Uri]$Out).AbsoluteUri + '#sheet'
  $p = Start-Process $browser -PassThru -ArgumentList @('--headless', '--disable-gpu', '--hide-scrollbars', '--no-first-run', "--user-data-dir=`"$dir`"",
    '--window-size=1500,5000', '--virtual-time-budget=20000', "--screenshot=`"$image`"", "`"$url`"")
  if (-not $p.WaitForExit(60000)) { $p.Kill() }
  Start-Sleep -Milliseconds 500
  if (Test-Path $dir) { Remove-Item -Recurse -Force $dir -ErrorAction SilentlyContinue }
  if (-not (Test-Path $image)) { throw 'The browser made no picture.' }
  Write-Host "Wrote $image"
}
if (-not $NoOpen) { Invoke-Item $Out }
