# Zips the client build into Builds\WaterRoad-Client.zip, to hand to friends on the home network.
# They unzip it, run WaterRoad.exe, type this PC's address (shown at the end) and press Join.
$root = Split-Path $PSScriptRoot -Parent
$client = Join-Path $root 'Builds\Client'
$zip = Join-Path $root 'Builds\WaterRoad-Client.zip'
if (-not (Test-Path (Join-Path $client 'WaterRoad.exe'))) { throw "No client build at $client. Build it first (Water Road > Build Client)." }
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path (Join-Path $client '*') -DestinationPath $zip
$size = [math]::Round((Get-Item $zip).Length / 1MB)
Write-Host "Wrote $zip ($size MB)"
$ips = Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue | Where-Object { $_.IPAddress -like '192.168.*' -or $_.IPAddress -like '10.*' } | Select-Object -ExpandProperty IPAddress
Write-Host "Friends join at: $($ips -join ', ')  (port 7770)"
