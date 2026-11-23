<#
.SYNOPSIS
    Runs each scenario of the published repro app in its own process and writes one result file per scenario.
.DESCRIPTION
    A scenario that crashes the process must not hide the others. A scenario with a .started file but no .json crashed
    (outcome "crashed"); one with neither never ran (outcome "not-run", which fails the assertion).
#>
param(
    [Parameter(Mandatory)][string]$AppDirectory,
    [Parameter(Mandatory)][string]$ResultsDirectory,
    [Parameter(Mandatory)][string]$Scenarios,
    [int]$TimeoutSeconds = 90
)

$ErrorActionPreference = 'Stop'
$exe = Join-Path $AppDirectory 'MauiCv2Repro.exe'
if (-not (Test-Path $exe)) { throw "The app was not built: $exe is missing." }
New-Item -ItemType Directory -Force -Path $ResultsDirectory | Out-Null

foreach ($scenario in $Scenarios.Split(',')) {
    $env:REPRO_SCENARIO = $scenario
    $env:REPRO_OUT_DIR = $ResultsDirectory
    Write-Host "::group::Run $scenario"
    $process = Start-Process -FilePath $exe -PassThru
    $null = $process.Handle
    if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
        Write-Host "Timed out after $TimeoutSeconds s; killing the app."
        $process.Kill($true)
        $process.WaitForExit()
        $timedOut = $true
    } else { $timedOut = $false }
    $json = Join-Path $ResultsDirectory "$scenario.json"
    $started = Join-Path $ResultsDirectory "$scenario.started"
    if (Test-Path $json) {
        $result = Get-Content $json -Raw | ConvertFrom-Json
        Write-Host "REPRO-RESULT scenario=$scenario handler=$($result.handler) outcome=$($result.outcome)"
    } else {
        $outcome = if ($timedOut) { 'timed-out' } elseif (Test-Path $started) { 'crashed' } else { 'not-run' }
        $hex = if ($null -ne $process.ExitCode) { '0x{0:X8}' -f ([int64]$process.ExitCode -band 0xFFFFFFFFL) } else { 'unknown' }
        @{ scenario = $scenario; handler = 'unknown'; outcome = $outcome; detail = "exit code $hex"; exceptions = @() } | ConvertTo-Json | Set-Content $json
        Write-Host "REPRO-RESULT scenario=$scenario handler=unknown outcome=$outcome (exit code $hex)"
    }
    Write-Host '::endgroup::'
}
