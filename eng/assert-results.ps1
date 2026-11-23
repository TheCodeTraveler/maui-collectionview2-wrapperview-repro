<#
.SYNOPSIS
    Compares the observed outcome of every scenario with eng/expected.json, writes a verdict and a table to the step
    summary and exits 1 on any mismatch (including a missing result, the wrong collection view handler, or a
    0x800F1000 exception that was not thrown from SetupContainer at the trigger step).
#>
param(
    [Parameter(Mandatory)][ValidateSet('cv2', 'cv1', 'cv2-fix')][string]$Leg,
    [Parameter(Mandatory)][string]$ResultsDirectory,
    [Parameter(Mandatory)][string]$Configuration
)

$ErrorActionPreference = 'Stop'
$expected = Get-Content (Join-Path $PSScriptRoot 'expected.json') -Raw | ConvertFrom-Json
$legExpectation = $expected.$Leg
$rows = @('| Scenario | Expected | Observed | Handler | Thrown from | Result |', '| --- | --- | --- | --- | --- | --- |')
$failures = 0
$firstStack = $null
$comResults = 0

foreach ($property in $legExpectation.scenarios.PSObject.Properties) {
    $path = Join-Path $ResultsDirectory "$($property.Name).json"
    if (-not (Test-Path $path)) {
        $rows += "| $($property.Name) | $($property.Value -join ' or ') | no result file | - | - | FAIL |"
        $failures++
        continue
    }
    $result = Get-Content $path -Raw | ConvertFrom-Json
    $outcomeOk = $property.Value -contains $result.outcome
    $handlerOk = $result.handler -eq $legExpectation.handler
    if ($legExpectation.subjectHandlerPrefix) { $handlerOk = $handlerOk -and ([string]$result.subjectHandler).StartsWith($legExpectation.subjectHandlerPrefix, [StringComparison]::Ordinal) }
    $thrownFrom = '-'
    $throwOk = $true
    if ($result.outcome -eq 'com-exception-0x800F1000') {
        $comResults++
        $com = @($result.exceptions | Where-Object { $_.HResult -eq '0x800F1000' })
        $atTrigger = @($com | Where-Object { $_.Where -eq $result.trigger -and $_.Stack -match 'SetupContainer' })
        $unhandledWithStack = @($com | Where-Object { $_.Where -eq 'UnhandledException' })
        $firstChanceWithStack = @($result.firstChanceStacks | Where-Object { $_ -match 'SetupContainer' })
        if ($atTrigger.Count -gt 0) {
            $thrownFrom = "SetupContainer at '$($result.trigger)'"
            if (-not $firstStack) { $firstStack = $atTrigger[0].Stack }
        } elseif ($unhandledWithStack.Count -gt 0 -and $firstChanceWithStack.Count -gt 0) {
            $thrownFrom = "SetupContainer via UnhandledException after '$($result.trigger)'"
            if (-not $firstStack) { $firstStack = $firstChanceWithStack[0] }
        } else {
            $throwOk = $false
            $thrownFrom = 'NOT from SetupContainer at the trigger'
        }
    }
    $ok = $outcomeOk -and $handlerOk -and $throwOk
    if (-not $ok) { $failures++ }
    $status = if ($ok) { 'PASS' } else { 'FAIL' }
    $rows += "| $($property.Name) | $($property.Value -join ' or ') | $($result.outcome) | $($result.handler) (expected $($legExpectation.handler)) | $thrownFrom | $status |"
}

$verdict = if ($failures -gt 0) {
    "MISMATCH on leg $Leg ($Configuration): $failures scenario(s) did not match eng/expected.json."
} elseif ($Leg -eq 'cv2') {
    "BUG REPRODUCED on cv2 ($Configuration): $comResults scenarios threw 0x800F1000 from SetupContainer, s2 left the item blank, workaround c1 clean."
} elseif ($Leg -eq 'cv2-fix') {
    "FIX VERIFIED on cv2-fix ($Configuration): with ContentControl-aware Label and Image handlers every scenario is clean."
} else {
    "CONTROL CLEAN on cv1 ($Configuration): every scenario clean."
}

$summary = @("### Leg $Leg ($Configuration)", '', "**$verdict**", '') + $rows
if ($firstStack) { $summary += @('', 'First 0x800F1000 stack:', '', '```', $firstStack, '```') }
$summary | ForEach-Object { Write-Host $_ }
if ($env:GITHUB_STEP_SUMMARY) { $summary | Add-Content -Path $env:GITHUB_STEP_SUMMARY; '' | Add-Content -Path $env:GITHUB_STEP_SUMMARY }
if ($failures -gt 0) { Write-Error $verdict; exit 1 }
Write-Host $verdict
