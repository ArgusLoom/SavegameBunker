<#
.SYNOPSIS
    Self-test runner for the scripts in this folder.

.DESCRIPTION
    Every folder scripts/fixtures/<script-name>/<case>/ holds a case.psd1 with:
      ExpectedExitCode  exit code the script must return
      Arguments         hashtable of parameters; a string value is a path and resolves against the case
                        folder, $true passes a switch
      LiteralArguments  optional hashtable of parameters whose string value is passed as written (for
                        enum parameters such as -ExitGate on)
      ExpectedOutput    optional substring the script's output must contain
    The runner runs `pwsh -NoProfile -File scripts/<script-name>.ps1` once per case and prints
    PASS or FAIL for it. It exits 1 when any case fails or when it finds no case at all.

.EXAMPLE
    pwsh -NoProfile -File scripts/test-scripts.ps1
#>
$ErrorActionPreference = 'Stop'

$passed = 0
$failed = 0
$caseFiles = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'fixtures') -Recurse -Filter 'case.psd1' -File -ErrorAction SilentlyContinue |
    Sort-Object FullName)

foreach ($caseFile in $caseFiles) {
    $caseDir = $caseFile.Directory
    $scriptName = $caseDir.Parent.Name
    $label = "$scriptName/$($caseDir.Name)"
    $case = Import-PowerShellDataFile -LiteralPath $caseFile.FullName
    $script = Join-Path $PSScriptRoot "$scriptName.ps1"

    $scriptArgs = @()
    foreach ($name in ($case.Arguments.Keys | Sort-Object)) {
        $value = $case.Arguments[$name]
        if ($value -is [bool]) {
            if ($value) { $scriptArgs += "-$name" }
        } else {
            $scriptArgs += "-$name", [IO.Path]::GetFullPath((Join-Path $caseDir.FullName $value))
        }
    }

    foreach ($name in ($case.LiteralArguments.Keys | Sort-Object)) {
        $scriptArgs += "-$name", [string]$case.LiteralArguments[$name]
    }

    $output = (& pwsh -NoProfile -File $script @scriptArgs 2>&1 | Out-String)
    $exit = $LASTEXITCODE

    $problems = @()
    if ($exit -ne $case.ExpectedExitCode) { $problems += "exit code $exit, expected $($case.ExpectedExitCode)" }
    if ($case.ExpectedOutput -and -not $output.Contains($case.ExpectedOutput)) {
        $problems += "output lacks '$($case.ExpectedOutput)'"
    }

    if ($problems.Count -eq 0) {
        Write-Host "PASS $label"
        $passed++
    } else {
        Write-Host "FAIL ${label}: $($problems -join '; ')"
        Write-Host ($output.TrimEnd() -replace '(?m)^', '    ')
        $failed++
    }
}

Write-Host "Script self-tests: $passed passed, $failed failed."
if ($failed -gt 0 -or $passed -eq 0) { exit 1 }
