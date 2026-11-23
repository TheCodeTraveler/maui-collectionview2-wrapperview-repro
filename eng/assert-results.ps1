<#
.SYNOPSIS
    Compares the observed outcome of every scenario with eng/expected.json, writes a table to the step summary
    and exits 1 on any mismatch (including a missing result or the wrong collection view handler).
#>
param(
    [Parameter(Mandatory)][ValidateSet('cv2', 'cv1')][string]$Leg,
    [Parameter(Mandatory)][string]$ResultsDirectory,
    [Parameter(Mandatory)][string]$Configuration
)

$ErrorActionPreference = 'Stop'
$expected = Get-Content (Join-Path $PSScriptRoot 'expected.json') -Raw | ConvertFrom-Json
$leg = $expected.$Leg
$rows = @("### Leg $Leg ($Configuration)", '', '| Scenario | Expected | Observed | Handler | Result |', '| --- | --- | --- | --- | --- |')
$failures = 0

foreach ($property in $leg.scenarios.PSObject.Properties) {
    $path = Join-Path $ResultsDirectory "$($property.Name).json"
    if (-not (Test-Path $path)) {
        $rows += "| $($property.Name) | $($property.Value -join ' or ') | no result file | - | FAIL |"
        $failures++
        continue
    }
    $result = Get-Content $path -Raw | ConvertFrom-Json
    $outcomeOk = $property.Value -contains $result.outcome
    $handlerOk = ($result.handler -eq $leg.handler) -or ($result.outcome -eq 'crashed')
    $ok = $outcomeOk -and $handlerOk
    if (-not $ok) { $failures++ }
    $status = if ($ok) { 'PASS' } else { 'FAIL' }
    $rows += "| $($property.Name) | $($property.Value -join ' or ') | $($result.outcome) | $($result.handler) (expected $($leg.handler)) | $status |"
}

$rows | ForEach-Object { Write-Host $_ }
if ($env:GITHUB_STEP_SUMMARY) { $rows | Add-Content -Path $env:GITHUB_STEP_SUMMARY; '' | Add-Content -Path $env:GITHUB_STEP_SUMMARY }
if ($failures -gt 0) { Write-Error "$failures scenario(s) did not match the expectation for leg $Leg."; exit 1 }
Write-Host "All scenarios matched for leg $Leg."
