<#
.SYNOPSIS
    Gate over TRX test results: every skip must carry a reason from the closed vocabulary (KNOW-09).

.DESCRIPTION
    Reads every *.trx under -ResultsDir as XML (DTDs prohibited, no external resolver; the file is
    data, never code). Fails (exit 1) when:
      - a TRX file cannot be parsed (the file is named);
      - no UnitTestResult exists at all (a wrong filter or a crashed run must not look green);
      - a result has an outcome other than Passed or NotExecuted;
      - a NotExecuted result has no reason, or a reason that does not start with one of the
        SkipPrefixes in test-vocabulary.psd1 followed by ':' (ordinal, case-sensitive, so
        'Platform:' and an empty message are both unknown prefixes);
      - a 'decision:' skip is not 'decision:OD<n>[,OD<m>...]' with every ID in AcceptedDecisionIds
        (test-vocabulary.psd1, the single list of accepted decisions), or sits in a class whose
        name does not end in _V1;
      - a 'pending:' skip has no 'slice=<Slice>' or names a slice outside pendingAllowedSlices of
        -AllowanceFile (the committed allowance is empty, so any pending skip fails).
    Each violation prints one line 'Skip gate: <test name>: <rule>'. The summary line counts
    results, passes, skips and findings. When GITHUB_STEP_SUMMARY is set, a markdown table of
    result counts per class suffix (_V1 versus other) is appended to that file.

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

function Write-Violation([string]$Test, [string]$Rule) {
    Write-Host "Skip gate: ${Test}: $Rule"
    if ($env:GITHUB_ACTIONS -eq 'true') { Write-Host "::error::Skip gate: ${Test}: $Rule" }
}

$vocabulary = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot 'test-vocabulary.psd1')
$prefixes = @($vocabulary.SkipPrefixes)
$decisionIds = @($vocabulary.AcceptedDecisionIds)

$allowedSlices = @()
if (-not (Test-Path -LiteralPath $AllowanceFile -PathType Leaf)) {
    Write-Finding 'error' $AllowanceFile 'allowance file not found'
    $errors++
} else {
    try {
        $allowance = Get-Content -LiteralPath $AllowanceFile -Raw | ConvertFrom-Json -ErrorAction Stop
        $allowedSlices = @($allowance.pendingAllowedSlices | Where-Object { $_ })
    }
    catch { Write-Finding 'error' $AllowanceFile "allowance file is not valid JSON: $($_.Exception.Message)"; $errors++ }
}

$total = 0; $passed = 0; $skipped = 0
$countsV1 = 0; $countsOther = 0
$trxFiles = if (Test-Path -LiteralPath $ResultsDir -PathType Container) {
    @(Get-ChildItem -LiteralPath $ResultsDir -Recurse -Filter '*.trx' -File | Sort-Object FullName)
} else { @() }

$ns = [Xml.XmlNamespaceManager]::new([Xml.NameTable]::new())
$ns.AddNamespace('t', 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010')
$settings = [Xml.XmlReaderSettings]::new()
$settings.DtdProcessing = [Xml.DtdProcessing]::Prohibit
$settings.XmlResolver = $null

foreach ($file in $trxFiles) {
    $doc = [Xml.XmlDocument]::new()
    try {
        $reader = [Xml.XmlReader]::Create($file.FullName, $settings)
        try { $doc.Load($reader) } finally { $reader.Dispose() }
    }
    catch {
        Write-Finding 'error' $file.Name "TRX file cannot be parsed: $($_.Exception.Message)"
        $errors++
        continue
    }

    # testId -> className, so a result can be attributed to its test class.
    $classOf = @{}
    foreach ($def in $doc.SelectNodes('//t:UnitTest', $ns)) {
        $classOf[$def.GetAttribute('id')] = $def.SelectSingleNode('t:TestMethod', $ns)?.GetAttribute('className')
    }

    foreach ($r in $doc.SelectNodes('//t:UnitTestResult', $ns)) {
        $total++
        $name = $r.GetAttribute('testName')
        $class = [string]$classOf[$r.GetAttribute('testId')]
        $isV1 = $class.EndsWith('_V1', [StringComparison]::Ordinal)
        if ($isV1) { $countsV1++ } else { $countsOther++ }

        switch ($r.GetAttribute('outcome')) {
            'Passed' { $passed++ }
            'NotExecuted' {
                $reason = [string]$r.SelectSingleNode('t:Output/t:ErrorInfo/t:Message', $ns)?.InnerText
                $prefix = $null
                foreach ($p in $prefixes) { if ($reason.StartsWith("${p}:", [StringComparison]::Ordinal)) { $prefix = $p } }

                $rule = $null
                if (-not $prefix) {
                    $rule = "skip reason '$reason' must start with one of: $($prefixes -join ', ') followed by ':'"
                }
                elseif ($prefix -eq 'decision') {
                    $ids = $reason.TrimEnd().Substring('decision:'.Length)
                    if ($ids -cnotmatch '^OD\d+(,OD\d+)*$') {
                        $rule = "decision reason must be 'decision:OD<n>' or 'decision:OD<n>,OD<m>' (got '$reason')"
                    } else {
                        $unknown = @($ids.Split(',') | Where-Object { $decisionIds -cnotcontains $_ })
                        if ($unknown.Count -gt 0) {
                            $rule = "decision ID $($unknown -join ', ') is not in AcceptedDecisionIds"
                        } elseif (-not $isV1) {
                            $rule = "decision skip is allowed only in a class ending _V1 (class '$class')"
                        }
                    }
                }
                elseif ($prefix -eq 'pending') {
                    if ($reason -cmatch 'slice=(\w+)') {
                        if ($allowedSlices -cnotcontains $Matches[1]) {
                            $rule = "pending skip: slice '$($Matches[1])' is not in pendingAllowedSlices"
                        }
                    } else {
                        $rule = "pending reason must name 'slice=<Slice>' (got '$reason')"
                    }
                }

                if ($rule) { Write-Violation $name $rule; $errors++ } else { $skipped++ }
            }
            default {
                Write-Violation $name "outcome '$($r.GetAttribute('outcome'))' is neither Passed nor NotExecuted"
                $errors++
            }
        }
    }
}

if ($total -eq 0) {
    Write-Finding 'error' $ResultsDir 'no test results found (wrong filter, missing trx, or a crashed run)'
    $errors++
}

if ($env:GITHUB_STEP_SUMMARY) {
    @('### Skip gate: results per class suffix', '', '| Suffix | Results |', '|---|---|',
      "| _V1 | $countsV1 |", "| other | $countsOther |", '') |
        Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY
}

Write-Host "Skip gate: $total result(s), $passed passed, $skipped skipped, $errors failed."
if ($errors -gt 0) { exit 1 }
