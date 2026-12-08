<#
.SYNOPSIS
    Gate over TRX test results: every skip must carry a reason from the closed vocabulary.

.DESCRIPTION
    Reads every *.trx under -ResultsDir as XML (DTDs prohibited; the file is data, never code).
    Fails (exit 1) when:
      - no UnitTestResult exists at all (a wrong filter or a crashed run must not look green);
      - a result has an outcome other than Passed or NotExecuted;
      - a NotExecuted result has no reason, or a reason that does not start with one of the
        SkipPrefixes in test-vocabulary.psd1 followed by ':'.
    The summary counts findings in <f>: failed results, bad skip reasons and the zero-result case.
    The pending allowance (-AllowanceFile) is validated as readable JSON here; later rules read it.

.EXAMPLE
    pwsh -NoProfile -File scripts/check-test-skips.ps1 -ResultsDir TestResults/tracer -AllowanceFile scripts/skip-allowance.json
#>
param(
    [Parameter(Mandatory)][string]$ResultsDir,
    [Parameter(Mandatory)][string]$AllowanceFile
)

$ErrorActionPreference = 'Stop'
$errors = 0

function Write-Finding([string]$Level, [string]$File, [string]$Message) {
    if ($env:GITHUB_ACTIONS -eq 'true') {
        Write-Host "::$Level file=$File::$Message"
    } else {
        Write-Host "$($Level.ToUpper()): ${File}: $Message"
    }
}

$prefixes = @((Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot 'test-vocabulary.psd1')).SkipPrefixes)

if (-not (Test-Path -LiteralPath $AllowanceFile -PathType Leaf)) {
    Write-Finding 'error' $AllowanceFile 'allowance file not found'
    $errors++
} else {
    try { $null = Get-Content -LiteralPath $AllowanceFile -Raw | ConvertFrom-Json -ErrorAction Stop }
    catch { Write-Finding 'error' $AllowanceFile "allowance file is not valid JSON: $($_.Exception.Message)"; $errors++ }
}

$total = 0; $passed = 0; $skipped = 0
$trxFiles = if (Test-Path -LiteralPath $ResultsDir -PathType Container) {
    @(Get-ChildItem -LiteralPath $ResultsDir -Recurse -Filter '*.trx' -File | Sort-Object FullName)
} else { @() }

$ns = [Xml.XmlNamespaceManager]::new([Xml.NameTable]::new())
$ns.AddNamespace('t', 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010')
$settings = [Xml.XmlReaderSettings]::new()
$settings.DtdProcessing = [Xml.DtdProcessing]::Prohibit

foreach ($file in $trxFiles) {
    $doc = [Xml.XmlDocument]::new()
    $reader = [Xml.XmlReader]::Create($file.FullName, $settings)
    try { $doc.Load($reader) } finally { $reader.Dispose() }

    foreach ($r in $doc.SelectNodes('//t:UnitTestResult', $ns)) {
        $total++
        $name = $r.GetAttribute('testName')
        switch ($r.GetAttribute('outcome')) {
            'Passed' { $passed++ }
            'NotExecuted' {
                $reason = $r.SelectSingleNode('t:Output/t:ErrorInfo/t:Message', $ns)?.InnerText
                $ok = $false
                if ($reason) { foreach ($p in $prefixes) { if ($reason.StartsWith("${p}:", [StringComparison]::Ordinal)) { $ok = $true } } }
                if ($ok) { $skipped++ }
                else {
                    Write-Finding 'error' $file.Name "skipped test '$name' has reason '$reason'; it must start with one of: $($prefixes -join ', ') followed by ':'"
                    $errors++
                }
            }
            default {
                Write-Finding 'error' $file.Name "test '$name' has outcome '$($r.GetAttribute('outcome'))'"
                $errors++
            }
        }
    }
}

if ($total -eq 0) {
    Write-Finding 'error' $ResultsDir 'no test results found (wrong filter, missing trx, or a crashed run)'
    $errors++
}

Write-Host "Skip gate: $total result(s), $passed passed, $skipped skipped, $errors failed."
if ($errors -gt 0) { exit 1 }
