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
      - a 'pending:' skip is not exactly 'pending: slice=<Slice> op=<Operation>', names a slice outside
        pendingAllowedSlices of -AllowanceFile, or sits in a class whose name does not end in _V2 (the V2
        driver is the only one that reports an unbuilt operation);
      - a 'decision:' skip names a test method that carries no Decision traits with exactly those IDs
        in the contract sources under -ContractsDir (CONVENTIONS section 3: decision skips are never
        written by hand, so one the contracts do not explain is a hidden test);
      - a 'platform:' skip is not 'platform: <capability> <detail>' with a capability listed in
        PlatformCapabilities of test-vocabulary.psd1 (the probes of Capabilities.cs);
      - fewer than -MinV1Results results come from classes ending _V1 (default 0; CI passes 1), so a
        V1 project that was dropped or discovered nothing cannot hide behind the other projects' results;
      - fewer than -MinV2Results results come from classes ending _V2 (default 0; the Linux leg passes 1),
        for the same reason on the V2 side. Every result is checked on its own, so the verdict does not
        depend on the order the TRX files are read in (they are read sorted by path).
    Each violation prints one line 'Skip gate: <test name>: <rule>'; CR/LF in a reason are collapsed
    to one space first, so a reason cannot start a second line (or a workflow command) in the log.
    The summary line counts results, passes, skips and findings. When GITHUB_STEP_SUMMARY is set, a markdown table of
    result counts per class suffix (_V1, _V2 and other) is appended to that file.

.EXAMPLE
    pwsh -NoProfile -File scripts/check-test-skips.ps1 -ResultsDir TestResults/tracer -AllowanceFile scripts/skip-allowance.json
#>
param(
    [Parameter(Mandatory)][string]$ResultsDir,
    [Parameter(Mandatory)][string]$AllowanceFile,
    [string]$ContractsDir = (Join-Path $PSScriptRoot '..' 'tests' 'SavegameBunker.Acceptance' 'Contracts'),
    [int]$MinV1Results = 0,
    [int]$MinV2Results = 0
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
    # A theory's display name carries its arguments; a newline in one must not start a workflow command.
    $Test = $Test -replace '[\r\n]+', ' '
    Write-Host "Skip gate: ${Test}: $Rule"
    if ($env:GITHUB_ACTIONS -eq 'true') { Write-Host "::error::Skip gate: ${Test}: $Rule" }
}

$vocabulary = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot 'test-vocabulary.psd1')
$prefixes = @($vocabulary.SkipPrefixes)
$decisionIds = @($vocabulary.AcceptedDecisionIds)
$platformCapabilities = @($vocabulary.PlatformCapabilities)

# Method name -> the decision ID lists (sorted like DecisionSkipReason, comma-joined) its Decision traits
# give it in the contract sources. Parsed as text, never executed.
$decisionTagged = @{}
$haveContracts = Test-Path -LiteralPath $ContractsDir -PathType Container
if ($haveContracts) {
    $traitRe = 'Trait\(\s*"Decision"\s*,\s*"([^"]*)"\s*\)'
    $methodRe = '(?:Task|ValueTask|void)\s+(\w+)\s*\('
    foreach ($src in (Get-ChildItem -LiteralPath $ContractsDir -Recurse -Filter '*.cs' -File)) {
        $ids = @()
        foreach ($l in (Get-Content -LiteralPath $src.FullName -Encoding utf8)) {
            if ($l -match '^\s*//') { continue }
            foreach ($m in [regex]::Matches($l, $traitRe)) { $ids += $m.Groups[1].Value }
            $rest = $l -replace '^\s*(\[[^\]]*\]\s*)+', ''
            if ($rest -match "^\s*(?:(?:public|internal|protected|private|static|async|override|virtual|sealed)\s+)*$methodRe") {
                if ($ids.Count -gt 0) {
                    $key = ($ids | Select-Object -Unique | Sort-Object { [int]($_ -replace '\D', '') }, { $_ }) -join ','
                    if (-not $decisionTagged.ContainsKey($Matches[1])) { $decisionTagged[$Matches[1]] = [Collections.Generic.List[string]]::new() }
                    $decisionTagged[$Matches[1]].Add($key)
                }
                $ids = @()
            } elseif ($l -notmatch '^\s*\[' -and $l.Trim()) { $ids = @() }
        }
    }
}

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
$countsV1 = 0; $countsV2 = 0; $countsOther = 0; $passedV2 = 0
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

    # testId -> className and method name, so a result can be attributed to its test class and method.
    $classOf = @{}
    $methodOf = @{}
    foreach ($def in $doc.SelectNodes('//t:UnitTest', $ns)) {
        $classOf[$def.GetAttribute('id')] = $def.SelectSingleNode('t:TestMethod', $ns)?.GetAttribute('className')
        $methodOf[$def.GetAttribute('id')] = $def.SelectSingleNode('t:TestMethod', $ns)?.GetAttribute('name')
    }

    foreach ($r in $doc.SelectNodes('//t:UnitTestResult', $ns)) {
        $total++
        $name = $r.GetAttribute('testName')
        $class = [string]$classOf[$r.GetAttribute('testId')]
        $method = [string]$methodOf[$r.GetAttribute('testId')]
        $isV1 = $class.EndsWith('_V1', [StringComparison]::Ordinal)
        $isV2 = $class.EndsWith('_V2', [StringComparison]::Ordinal)
        if ($isV1) { $countsV1++ } elseif ($isV2) { $countsV2++ } else { $countsOther++ }

        switch ($r.GetAttribute('outcome')) {
            'Passed' { $passed++; if ($isV2) { $passedV2++ } }
            'NotExecuted' {
                # CR/LF collapsed so a multi-line reason cannot start a second '::command' line in the Actions log.
                $reason = ([string]$r.SelectSingleNode('t:Output/t:ErrorInfo/t:Message', $ns)?.InnerText).TrimEnd() -replace '[\r\n]+', ' '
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
                        } elseif (-not $haveContracts) {
                            $rule = "decision skip cannot be checked: contracts folder '$ContractsDir' not found"
                        } elseif (-not ($decisionTagged.ContainsKey($method) -and $decisionTagged[$method].Contains($ids))) {
                            $rule = "decision skip '$reason' names '$method', which carries no Decision traits with exactly those IDs in $ContractsDir"
                        }
                    }
                }
                elseif ($prefix -eq 'platform') {
                    if ($reason -cmatch '^platform: (\S+)') {
                        if ($platformCapabilities -cnotcontains $Matches[1]) {
                            $rule = "platform skip: capability '$($Matches[1])' is not in PlatformCapabilities ($($platformCapabilities -join ', '))"
                        }
                    } else {
                        $rule = "platform reason must read 'platform: <capability> <detail>' (got '$reason')"
                    }
                }
                elseif ($prefix -eq 'pending') {
                    if ($reason -cmatch '^pending: slice=(\w+) op=\w+$') {
                        if ($allowedSlices -cnotcontains $Matches[1]) {
                            $rule = "pending skip: slice '$($Matches[1])' is not in pendingAllowedSlices"
                        } elseif (-not $isV2) {
                            $rule = "pending skip is allowed only in a class ending _V2 (class '$class')"
                        }
                    } else {
                        $rule = "pending reason must read 'pending: slice=<Slice> op=<Operation>' (got '$reason')"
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
elseif ($countsV1 -lt $MinV1Results) {
    Write-Finding 'error' $ResultsDir "only $countsV1 result(s) from classes ending _V1, expected at least $MinV1Results (V1 project not run or not discovered)"
    $errors++
}
if ($total -gt 0 -and $countsV2 -lt $MinV2Results) {
    Write-Finding 'error' $ResultsDir "only $countsV2 result(s) from classes ending _V2, expected at least $MinV2Results (V2 project not run or not discovered)"
    $errors++
}

if ($env:GITHUB_STEP_SUMMARY) {
    @('### Skip gate: results per class suffix', '', '| Suffix | Results |', '|---|---|',
      "| _V1 | $countsV1 |", "| _V2 | $countsV2 |", "| other | $countsOther |", '',
      "V2 progress: $passedV2 of $countsV2 _V2 result(s) pass.", '') |
        Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY
}

Write-Host "Skip gate: $total result(s), $passed passed, $skipped skipped, $errors failed."
# The milestone's progress metric (ROADMAP "Progress metric"): how much of the acceptance suite v2 already passes.
if ($countsV2 -gt 0) { Write-Host "V2 progress: $passedV2 of $countsV2 _V2 result(s) pass." }
if ($errors -gt 0) { exit 1 }
