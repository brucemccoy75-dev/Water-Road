# Copies fresh Server and Client builds into the folders the desktop launcher runs, without touching the
# save. The launcher server keeps its save inside its own folder (Builds\Server\ServerData\waterroad.db,
# SaveDatabase.DefaultPath), so a plain mirror copy deletes it: that happened on 2026-12-20.
#   powershell -ExecutionPolicy Bypass -File Tools\install-launcher-builds.ps1 -From C:\Users\bruce\water-road-sunrise\Builds
# -From: the Builds folder holding the new Server and Client (default: this checkout's Builds).
# -To:   the launcher's Builds folder (default: C:\Users\bruce\water-road\Builds).
# Before copying, ServerData is backed up to <To>\SaveBackups\<time>. ServerData and Logs are never
# copied over or deleted. Stops if the launcher server or client is still running from <To>.
param([string]$From = '', [string]$To = 'C:\Users\bruce\water-road\Builds')
$ErrorActionPreference = 'Stop'
if (-not $From) { $From = Join-Path (Split-Path $PSScriptRoot -Parent) 'Builds' }
$From = (Resolve-Path $From).Path
if ($From.TrimEnd('\') -ieq $To.TrimEnd('\')) { throw "From and To are the same folder: $To" }
foreach ($p in @('Server\WaterRoadServer.exe', 'Client\WaterRoad.exe')) {
  if (-not (Test-Path (Join-Path $From $p))) { throw "No build at $(Join-Path $From $p)" }
}
$running = Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($To, [StringComparison]::OrdinalIgnoreCase) }
if ($running) { throw "Close these first: $(($running | ForEach-Object { "$($_.ProcessName) ($($_.Id))" }) -join ', ')" }

$save = Join-Path $To 'Server\ServerData'
if (Test-Path $save) {
  $backup = Join-Path $To ("SaveBackups\" + (Get-Date -Format 'yyyy-MM-dd_HHmmss'))
  New-Item -ItemType Directory -Force $backup | Out-Null
  Copy-Item -Recurse $save $backup
  Write-Host "Save backed up to $backup"
}
foreach ($part in @('Server', 'Client')) {
  # /MIR with /XD: excluded folders are neither copied nor purged, so ServerData stays as it is.
  robocopy (Join-Path $From $part) (Join-Path $To $part) /MIR /XD ServerData Logs /NFL /NDL /NJH /NJS /NP | Out-Null
  if ($LASTEXITCODE -ge 8) { throw "robocopy $part failed ($LASTEXITCODE)" }
  Write-Host "Installed $part"
}
if (Test-Path $save) { Write-Host "Save kept: $save" } else { Write-Host "No save yet: the server makes one on first start." }
