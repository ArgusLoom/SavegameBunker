<#
.SYNOPSIS
    Checks that a merger plan applied every line of its producers' wiki returns files verbatim.

.DESCRIPTION
    Planning-only helper (Phase 1, CONVENTIONS section 7). It reads .planning, so it lives there; nothing
    under scripts/, src/, tests/ or .github/ calls it. The merge task of 01-08, 01-17, 01-18 and 01-21
    runs it before the wiki lint, so a returns file that was left unmerged fails the task instead of
    surfacing as an orphan page at the exit gate.

    The producer-to-merger map below is held once more in CONVENTIONS section 7; change both together.

    Findings (one line each, naming the returns file and its line number), exit code 1 on any:
      UNKNOWN   a 01-NN-returns.md in -ReturnsDir whose plan is in no merger's list
      MISSING   a producer mapped to -Merger has no returns file
      UNMERGED  in a mapped returns file:
                  (a) an Index bullet "- <folder>: <line>" whose <line> is not a line of the "## <folder>"
                      section of index.md (compared trimmed and ordinal; a line under another folder's
                      heading does not count)
                  (b) a log entry heading ("## [") that is not a line of log.md
                  (c) an Unmapped table row that is not a line inside the "## <Class>" section of
                      behaviors/unmapped-v1-tests.md named by the "### <Class> - ..." heading above it
                  (d) a "### <Class> - set ingested" heading whose class section lacks "Status: ingested"
                  (e) an Invariant links ID that is absent from the frontmatter of the named invariants/<page>.md
                      (matched as a whole token, so BHV-RESTORE-04 is not satisfied by BHV-RESTORE-040)

    Returns text and wiki text are data: regular expressions and ordinal string comparison only, never
    executed, dot-sourced or turned into script blocks.

.EXAMPLE
    pwsh -NoProfile -File .planning/phases/01-knowledge-capture/check-returns-merged.ps1 -Merger 01-08
#>
param(
    [Parameter(Mandatory)]
    [ValidateSet('01-08', '01-17', '01-18', '01-21')]
    [string]$Merger,
    [string]$ReturnsDir = (Join-Path $PSScriptRoot 'returns'),
    [string]$WikiPath = (Join-Path $PSScriptRoot '..' '..' '..' 'docs' 'wiki')
)

$ErrorActionPreference = 'Stop'
$cwd = (Get-Location).Path
$problems = 0
$checked = 0
$emDash = [string][char]0x2014

# Producer -> merger (CONVENTIONS section 7).
$mergerOf = @{
    '01-03' = '01-08'; '01-04' = '01-08'; '01-05' = '01-08'; '01-06' = '01-08'; '01-07' = '01-08'
    '01-10' = '01-17'; '01-11' = '01-17'; '01-12' = '01-17'; '01-15' = '01-17'
    '01-09' = '01-18'; '01-13' = '01-18'; '01-14' = '01-18'; '01-16' = '01-18'; '01-24' = '01-18'
    '01-19' = '01-21'; '01-20' = '01-21'
}

function Get-RelPath([string]$Full) { [IO.Path]::GetRelativePath($cwd, $Full) -replace '\\', '/' }

function Write-Finding([string]$Kind, [string]$File, [int]$Line, [string]$Message) {
    $where = if ($Line -gt 0) { "${File}:${Line}" } else { $File }
    if ($env:GITHUB_ACTIONS -eq 'true') {
        Write-Host "::error file=${File}::${Kind} ${where}: ${Message}"
    } else {
        Write-Host "ERROR: ${Kind} ${where}: ${Message}"
    }
    $script:problems++
}

function Read-Lines([string]$Path) { @(Get-Content -LiteralPath $Path -Encoding utf8) }

$returnsRoot = (Resolve-Path -LiteralPath $ReturnsDir).Path
$wikiRoot = (Resolve-Path -LiteralPath $WikiPath).Path

$indexSections = @{}   # "## <folder>" heading text -> the trimmed lines under it
$logLines = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
$unmappedLines = @()
$logFile = Join-Path $wikiRoot 'log.md'
if (Test-Path -LiteralPath $logFile) {
    foreach ($l in Read-Lines $logFile) { [void]$logLines.Add($l.Trim()) }
}
$indexFile = Join-Path $wikiRoot 'index.md'
if (Test-Path -LiteralPath $indexFile) {
    $heading = ''
    foreach ($l in Read-Lines $indexFile) {
        if ($l -match '^## (.+?)\s*$') {
            $heading = $Matches[1]
            if (-not $indexSections.ContainsKey($heading)) {
                $indexSections[$heading] = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
            }
        } elseif ($indexSections.ContainsKey($heading)) {
            [void]$indexSections[$heading].Add($l.Trim())
        }
    }
}
$unmappedFile = Join-Path $wikiRoot 'behaviors' 'unmapped-v1-tests.md'
if (Test-Path -LiteralPath $unmappedFile) { $unmappedLines = Read-Lines $unmappedFile }

# The lines of one "## <Class>" section of unmapped-v1-tests.md (heading excluded); $null when absent.
function Get-ClassSection([string]$Class) {
    $start = -1
    for ($i = 0; $i -lt $unmappedLines.Count; $i++) {
        if ($unmappedLines[$i].TrimEnd() -ceq "## $Class") { $start = $i + 1; break }
    }
    if ($start -lt 0) { return $null }
    $section = [Collections.Generic.List[string]]::new()
    for ($i = $start; $i -lt $unmappedLines.Count -and $unmappedLines[$i] -notmatch '^## '; $i++) {
        $section.Add($unmappedLines[$i].Trim())
    }
    return , $section
}

# Frontmatter text of a wiki page; $null when the page or its frontmatter is absent.
function Get-FrontmatterText([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path)) { return $null }
    $lines = Read-Lines $Path
    if ($lines.Count -eq 0 -or $lines[0] -ne '---') { return $null }
    $end = [Array]::IndexOf($lines, '---', 1)
    if ($end -lt 1) { return $null }
    return ($lines[1..($end - 1)] -join "`n")
}

$files = @(Get-ChildItem -LiteralPath $returnsRoot -File -Filter '*-returns.md' | Sort-Object Name)
$mine = [Collections.Generic.List[object]]::new()
foreach ($f in $files) {
    if ($f.Name -notmatch '^(01-\d\d)-returns\.md$') { continue }
    $plan = $Matches[1]
    if (-not $mergerOf.ContainsKey($plan)) {
        Write-Finding 'UNKNOWN' (Get-RelPath $f.FullName) 0 "plan $plan has returns but belongs to no merger"
    } elseif ($mergerOf[$plan] -eq $Merger) {
        $mine.Add($f)
    }
}

foreach ($producer in ($mergerOf.Keys | Where-Object { $mergerOf[$_] -eq $Merger } | Sort-Object)) {
    if (-not ($mine | Where-Object { $_.Name -eq "$producer-returns.md" })) {
        Write-Finding 'MISSING' (Get-RelPath (Join-Path $returnsRoot "$producer-returns.md")) 0 "producer $producer of merger $Merger has no returns file"
    }
}

foreach ($f in $mine) {
    $rel = Get-RelPath $f.FullName
    $lines = Read-Lines $f.FullName
    $section = $null
    $class = $null
    $classLine = 0
    $ingest = $false

    for ($i = 0; $i -lt $lines.Count; $i++) {
        $line = $lines[$i]
        $no = $i + 1
        $text = $line.Trim()

        # A section heading names one of the four sections; "## [" inside Log lines is a log entry.
        if ($text -match '^## (Index lines|Log lines|Unmapped rows|Invariant links)$') {
            $section = $Matches[1]
            $class = $null
            continue
        }
        if ($text.Length -eq 0) { continue }

        switch ($section) {
            'Index lines' {
                if ($text -match '^- ([^:]+): (.+)$') {
                    $script:checked++
                    if (-not $indexSections.ContainsKey($Matches[1].Trim())) {
                        Write-Finding 'UNMERGED' $rel $no "index.md has no '## $($Matches[1].Trim())' section for: $($Matches[2].Trim())"
                    } elseif (-not $indexSections[$Matches[1].Trim()].Contains($Matches[2].Trim())) {
                        Write-Finding 'UNMERGED' $rel $no "index line is not in the '## $($Matches[1].Trim())' section of index.md: $($Matches[2].Trim())"
                    }
                }
            }
            'Log lines' {
                if ($text -match '^## \[') {
                    $script:checked++
                    if (-not $logLines.Contains($text)) {
                        Write-Finding 'UNMERGED' $rel $no "log entry is not in log.md: $text"
                    }
                }
            }
            'Unmapped rows' {
                if ($text -match "^### (.+?) $emDash (set ingested|keep pending)$") {
                    $class = $Matches[1]
                    $classLine = $no
                    $ingest = $Matches[2] -eq 'set ingested'
                    if ($ingest) {
                        $script:checked++
                        $body = Get-ClassSection $class
                        if ($null -eq $body) {
                            Write-Finding 'UNMERGED' $rel $no "class section '## $class' is not in unmapped-v1-tests.md"
                        } elseif (-not $body.Contains('Status: ingested')) {
                            Write-Finding 'UNMERGED' $rel $no "section '$class' of unmapped-v1-tests.md lacks 'Status: ingested'"
                        }
                    }
                } elseif ($text.StartsWith('|') -and $null -ne $class) {
                    # The header ("| Test |") and separator ("|---|") rows are table furniture, not content.
                    if ($text -match '^\|[\s|:-]+\|$' -or $text -match '^\|\s*Test\s*\|') { continue }
                    $script:checked++
                    $body = Get-ClassSection $class
                    if ($null -eq $body -or -not $body.Contains($text)) {
                        Write-Finding 'UNMERGED' $rel $no "row is not in the '$class' section of unmapped-v1-tests.md: $text"
                    }
                }
            }
            'Invariant links' {
                if ($text -match '^- (invariants/[^:\s]+\.md): (.+)$') {
                    $front = Get-FrontmatterText (Join-Path $wikiRoot $Matches[1])
                    $page = $Matches[1]
                    foreach ($id in ($Matches[2] -split ',\s*' | Where-Object { $_ })) {
                        $script:checked++
                        if ($null -eq $front) {
                            Write-Finding 'UNMERGED' $rel $no "$page has no readable frontmatter, so $id cannot be linked"
                        } elseif ($front -cnotmatch "(?<![\w-])$([regex]::Escape($id.Trim()))(?![\w-])") {
                            Write-Finding 'UNMERGED' $rel $no "$id is not in the frontmatter of $page"
                        }
                    }
                }
            }
        }
    }
}

Write-Host "Returns merge check ($Merger): $($mine.Count) file(s), $checked line(s) checked, $problems unmerged."
if ($problems -gt 0) { exit 1 }
