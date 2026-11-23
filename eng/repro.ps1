<#
.SYNOPSIS
    One command: publishes the app for a leg, runs every scenario of that leg and asserts the results.
    Needs Windows x64, the .NET SDK from global.json and the MAUI Windows workload (dotnet workload install maui-windows).
#>
param(
    [Parameter(Mandatory)][ValidateSet('cv2', 'cv1')][string]$Leg,
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$useCv2 = if ($Leg -eq 'cv2') { 'true' } else { 'false' }
$appDirectory = Join-Path $root "out/app-$Leg-$Configuration"
$resultsDirectory = Join-Path $root "results/$Leg-$Configuration"
New-Item -ItemType Directory -Force -Path $resultsDirectory | Out-Null

dotnet publish (Join-Path $root 'MauiCv2Repro.csproj') -c $Configuration "-p:UseWindowsCollectionView2Handler=$useCv2" -o $appDirectory 2>&1 | Tee-Object -FilePath (Join-Path $resultsDirectory 'build.log')
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

$expected = Get-Content (Join-Path $PSScriptRoot 'expected.json') -Raw | ConvertFrom-Json
$scenarios = ($expected.$Leg.scenarios.PSObject.Properties.Name) -join ','
& (Join-Path $PSScriptRoot 'run-scenarios.ps1') -AppDirectory $appDirectory -ResultsDirectory $resultsDirectory -Scenarios $scenarios
& (Join-Path $PSScriptRoot 'assert-results.ps1') -Leg $Leg -ResultsDirectory $resultsDirectory -Configuration $Configuration
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
