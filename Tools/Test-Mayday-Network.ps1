$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$outputRoot = Split-Path -Parent $projectRoot
$game = Join-Path $outputRoot 'Builds/MaydayIslands/MaydayIslands.exe'
$artifacts = Join-Path $outputRoot 'Artifacts'
if (-not (Test-Path -LiteralPath $game)) { throw "Build the Windows player first: $game" }
New-Item -ItemType Directory -Path $artifacts -Force | Out-Null

$startedAt = Get-Date
$processes = @()
$hostLog = Join-Path $artifacts 'network-four-host.log'
$processes += Start-Process -FilePath $game -ArgumentList "-batchmode -nographics --mayday-net-host --four -logFile `"$hostLog`"" -WindowStyle Hidden -PassThru
Start-Sleep -Seconds 4
foreach ($index in 1..3) {
    $clientLog = Join-Path $artifacts "network-four-client-$index.log"
    $processes += Start-Process -FilePath $game -ArgumentList "-batchmode -nographics --mayday-net-client --four -logFile `"$clientLog`"" -WindowStyle Hidden -PassThru
}
foreach ($process in $processes) {
    if (-not $process.WaitForExit(45000)) { throw "Network test process timed out: $($process.Id)" }
    if ($process.ExitCode -ne 0) { throw "Network test process failed: $($process.Id), exit $($process.ExitCode)" }
}
$reports = @(Get-ChildItem -LiteralPath $artifacts -Filter 'network-four-*.json' | Where-Object { $_.LastWriteTime -ge $startedAt })
if ($reports.Count -ne 4) { throw "Expected four fresh network reports, found $($reports.Count)" }
$reports | ForEach-Object {
    $report = Get-Content -Raw -LiteralPath $_.FullName | ConvertFrom-Json
    if (-not $report.passed) { throw "Network test failed: $($_.Name): $($report.error)" }
    [pscustomobject]@{ Report=$_.Name; Passed=$report.passed; Checks=$report.checks -join '; ' }
}
