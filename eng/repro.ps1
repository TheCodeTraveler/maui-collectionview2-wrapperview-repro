<#
.SYNOPSIS
    One command: publishes the app for a leg, runs every scenario of that leg and asserts the results.
    Needs Windows x64, PowerShell 7, the .NET SDK from global.json and the MAUI Windows workload (dotnet workload install maui-windows).
.DESCRIPTION
    -Phase splits the work so CI can report a build failure, a run failure and a mismatch as separate steps.
#>
param(
    [Parameter(Mandatory)][ValidateSet('cv2', 'cv1', 'cv2-fix')][string]$Leg,
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [ValidateSet('All', 'Build', 'Run', 'Assert')][string]$Phase = 'All'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$appDirectory = Join-Path $root "out/app-$Leg-$Configuration"
$resultsDirectory = Join-Path $root "results/$Leg-$Configuration"
New-Item -ItemType Directory -Force -Path $resultsDirectory | Out-Null

if ($Phase -in 'All', 'Build') {
    $project = Join-Path $root 'MauiCv2Repro.csproj'
    $buildLog = Join-Path $resultsDirectory 'build.log'
    if ($Leg -eq 'cv1') {
        dotnet publish $project -c $Configuration '--property:UseWindowsCollectionView2Handler=false' -o $appDirectory 2>&1 | Tee-Object -FilePath $buildLog
    } else {
        dotnet publish $project -c $Configuration -o $appDirectory 2>&1 | Tee-Object -FilePath $buildLog
    }
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

    $assets = Get-Content (Join-Path $root 'obj/project.assets.json') -Raw | ConvertFrom-Json
    $resolved = $assets.libraries.PSObject.Properties.Name | Where-Object { $_ -match '^(Microsoft\.Maui\.Controls|Microsoft\.WindowsAppSDK)/' }
    $versions = @("Runner OS: $env:ImageOS / $env:ImageVersion") + $resolved + @('', 'dotnet workload list:') + (dotnet workload list)
    $versions | Set-Content (Join-Path $resultsDirectory 'versions.txt')
    $versions | ForEach-Object { Write-Host $_ }
    if ($env:GITHUB_STEP_SUMMARY) { (@("### Versions ($Leg, $Configuration)", '', '```') + $versions + '```') | Add-Content -Path $env:GITHUB_STEP_SUMMARY }
}

if ($Phase -in 'All', 'Run') {
    $expected = Get-Content (Join-Path $PSScriptRoot 'expected.json') -Raw | ConvertFrom-Json
    $scenarios = ($expected.$Leg.scenarios.PSObject.Properties.Name) -join ','
    & (Join-Path $PSScriptRoot 'run-scenarios.ps1') -Leg $Leg -AppDirectory $appDirectory -ResultsDirectory $resultsDirectory -Scenarios $scenarios
}

if ($Phase -in 'All', 'Assert') {
    & (Join-Path $PSScriptRoot 'assert-results.ps1') -Leg $Leg -ResultsDirectory $resultsDirectory -Configuration $Configuration
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
