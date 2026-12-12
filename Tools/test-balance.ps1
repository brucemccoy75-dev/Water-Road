# The balance tests (Assets/WaterRoad/Tests/Editor/BalanceTests.cs): the power curve from level 1 to 50
# and every item against the item budget (docs/BALANCE.md). Runs Unity's EditMode tests in batch mode,
# so close the project in the editor first (or use Window > General > Test Runner there instead).
#   powershell -ExecutionPolicy Bypass -File Tools\test-balance.ps1 [-Unity <path to Unity.exe>]
param([string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.4.9f1\Editor\Unity.exe')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$logs = Join-Path $root 'Builds\Logs'
New-Item -ItemType Directory -Force $logs | Out-Null
$results = Join-Path $logs 'balance-results.xml'
Remove-Item $results -ErrorAction SilentlyContinue
$p = Start-Process $Unity -PassThru -Wait -ArgumentList @('-batchmode', '-projectPath', "`"$root`"", '-runTests',
    '-testPlatform', 'EditMode', '-assemblyNames', 'WaterRoad.Tests.Editor', '-testResults', "`"$results`"",
    '-logFile', "`"$logs\balance.log`"")
if (-not (Test-Path $results)) { Write-Host "No results (exit $($p.ExitCode)); see $logs\balance.log"; exit 1 }
[xml]$x = Get-Content $results
$run = $x.'test-run'
Write-Host "Balance tests: $($run.passed) passed, $($run.failed) failed"
$x.SelectNodes('//test-case[@result="Failed"]') | ForEach-Object { Write-Host "FAILED $($_.name)`n$($_.failure.message.'#cdata-section')" }
exit $run.failed
