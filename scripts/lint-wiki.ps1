<#
.SYNOPSIS
    Lints docs/wiki: frontmatter, orphan pages, duplicate behaviour IDs and the Test/Trait links.

.DESCRIPTION
    Structure follows Keystone's lint-wiki.ps1. Wiki text and test sources are data: they are parsed
    with regular expressions only, never executed or dot-sourced.

    Errors (exit code 1):
      - a page (other than the top-level log.md) has no YAML frontmatter, lacks type, description or
        last_verified, has a last_verified that is not yyyy-MM-dd, or has a type outside the schema enum;
      - a page other than index.md and log.md is not linked from index.md (a warning with -AllowUnindexed);
      - a behaviour ID is defined twice;
      - a [[wikilink]] appears outside code.
    Warnings (exit code 0):
      - a **Test:** line names a test that does not exist under -TestsPath or whose Behavior trait is
        another ID (static text search of *.cs, the suite is never run);
      - a Behavior trait in -TestsPath names an ID the wiki does not define;
      - last_verified is older than -MaxAgeDays.
    A -TestsPath that does not exist skips the two trait checks.

.EXAMPLE
    pwsh -NoProfile -File scripts/lint-wiki.ps1
    pwsh -NoProfile -File scripts/lint-wiki.ps1 -AllowUnindexed
#>
param(
    [string]$WikiPath = (Join-Path $PSScriptRoot '..' 'docs' 'wiki'),
    [string]$TestsPath = (Join-Path $PSScriptRoot '..' 'tests'),
    [switch]$AllowUnindexed,
    [int]$MaxAgeDays = 180
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $WikiPath).Path
$today = [DateTime]::UtcNow.Date
$cwd = (Get-Location).Path
$errors = 0
$warnings = 0
$validTypes = 'invariant', 'behavior', 'concept', 'pitfall', 'case', 'source', 'index', 'page'

function Get-RelPath([string]$Full) { [IO.Path]::GetRelativePath($cwd, $Full) -replace '\\', '/' }

function Write-Finding([string]$Level, [string]$File, [string]$Message) {
    if ($env:GITHUB_ACTIONS -eq 'true') {
        Write-Host "::$Level file=$File::$Message"
    } else {
        Write-Host "$($Level.ToUpper()): ${File}: $Message"
    }
    if ($Level -eq 'error') { $script:errors++ } else { $script:warnings++ }
}

# Flat "key: value" frontmatter, plus "- item" lists under a key. Returns $null without frontmatter.
function Read-Frontmatter([string[]]$Lines) {
    if ($Lines.Count -eq 0 -or $Lines[0] -ne '---') { return $null }
    $end = [Array]::IndexOf($Lines, '---', 1)
    if ($end -lt 1) { return $null }
    $fields = @{}
    $key = $null
    foreach ($l in $Lines[1..($end - 1)]) {
        if ($l -match '^([A-Za-z_]+):\s*(.*)$') {
            $key = $Matches[1]
            $value = ($Matches[2] -replace '\s+#.*$', '').Trim().Trim('"')
            $fields[$key] = if ($value) { $value } else { [Collections.Generic.List[string]]::new() }
        } elseif ($key -and $l -match '^\s+-\s+(.*)$' -and $fields[$key] -is [Collections.Generic.List[string]]) {
            $fields[$key].Add($Matches[1].Trim().Trim('"'))
        }
    }
    return $fields
}

$pages = @(Get-ChildItem -LiteralPath $root -Recurse -Filter '*.md' -File | Sort-Object FullName)

# Links from index.md, as full paths
$indexed = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$indexFile = Join-Path $root 'index.md'
if (Test-Path -LiteralPath $indexFile) {
    foreach ($m in [regex]::Matches((Get-Content -LiteralPath $indexFile -Raw -Encoding utf8), '\]\(([^)#\s]+)(?:#[^)]*)?\)')) {
        $target = $m.Groups[1].Value
        if ($target -notmatch '^[a-z][a-z0-9+.-]*:') {
            [void]$indexed.Add([IO.Path]::GetFullPath((Join-Path $root $target)))
        }
    }
}

$definedIds = @{}   # BHV ID -> first page that defines it
$testLines = [Collections.Generic.List[object]]::new()

foreach ($page in $pages) {
    $rel = Get-RelPath $page.FullName
    $isTop = $page.DirectoryName -eq $root
    if ($isTop -and $page.Name -eq 'log.md') { continue }

    $lines = @(Get-Content -LiteralPath $page.FullName -Encoding utf8)

    $fields = Read-Frontmatter $lines
    if ($null -eq $fields -or $fields.Count -eq 0) {
        Write-Finding 'error' $rel 'missing YAML frontmatter'
    } else {
        foreach ($key in 'type', 'description', 'last_verified') {
            if (-not $fields[$key] -or $fields[$key] -isnot [string]) {
                Write-Finding 'error' $rel "frontmatter field '$key' is missing or empty"
            }
        }
        if ($fields['type'] -is [string] -and $fields['type'] -notin $validTypes) {
            Write-Finding 'error' $rel "type '$($fields['type'])' is not one of: $($validTypes -join ', ')"
        }
        $date = [DateTime]::MinValue
        if ($fields['last_verified'] -is [string]) {
            if (-not [DateTime]::TryParseExact($fields['last_verified'], 'yyyy-MM-dd',
                    [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::None, [ref]$date)) {
                Write-Finding 'error' $rel "last_verified '$($fields['last_verified'])' is not a yyyy-MM-dd date"
            } elseif (($today - $date).Days -gt $MaxAgeDays) {
                Write-Finding 'warning' $rel "last verified $(($today - $date).Days) days ago ($($fields['last_verified'])); re-check against code"
            }
        }
    }

    if (-not ($isTop -and $page.Name -eq 'index.md') -and -not $indexed.Contains($page.FullName)) {
        Write-Finding $(if ($AllowUnindexed) { 'warning' } else { 'error' }) $rel 'page is not linked from index.md'
    }

    # Body scan, outside fenced code
    $inCode = $false
    $currentId = $null
    for ($i = 0; $i -lt $lines.Count; $i++) {
        $line = $lines[$i]
        if ($line -match '^\s*```') { $inCode = -not $inCode; continue }
        if ($inCode) { continue }
        $prose = $line -replace '`[^`]*`', ''
        if ($prose -match '\[\[[^\]]+\]\]') {
            Write-Finding 'error' $rel "line $($i + 1): [[wikilink]] found; use a relative markdown link"
        }
        if ($line -match '^###\s+(BHV-[A-Z]+-\d+)\b') {
            $currentId = $Matches[1]
            if ($definedIds.ContainsKey($currentId)) {
                Write-Finding 'error' $rel "line $($i + 1): duplicate behaviour ID $currentId (first defined in $($definedIds[$currentId]))"
            } else {
                $definedIds[$currentId] = $rel
            }
        } elseif ($line -match '^#{1,3}\s') {
            $currentId = $null
        } elseif ($currentId -and $line -match '^\s*-\s+\*\*Test:\*\*\s+`([^`]+)`') {
            $testLines.Add([pscustomobject]@{ Id = $currentId; Test = $Matches[1]; File = $rel; Line = $i + 1 })
        }
    }
}

# Test/Trait links, by static text search of *.cs
if (Test-Path -LiteralPath $TestsPath -PathType Container) {
    $testsRoot = (Resolve-Path -LiteralPath $TestsPath).Path
    $methodIds = @{}                                       # "Class.Method" -> behaviour IDs on its attributes
    $traits = [Collections.Generic.List[object]]::new()    # every Behavior trait: Id, File
    $classRe = '^\s*(?:(?:public|internal|private|protected|sealed|static|abstract|partial)\s+)*class\s+(\w+)'
    $methodRe = '^\s*(?:(?:public|internal|protected|private|static|async|override|virtual|sealed)\s+)*(?:Task|ValueTask|void)\s+(\w+)\s*\('
    $traitRe = 'Trait\(\s*"Behavior"\s*,\s*"([^"]+)"\s*\)'

    $sources = Get-ChildItem -LiteralPath $testsRoot -Recurse -Filter '*.cs' -File |
        Where-Object { $_.FullName -notmatch '[\\/](obj|bin)[\\/]' } | Sort-Object FullName
    foreach ($src in $sources) {
        $srcRel = Get-RelPath $src.FullName
        $class = $null
        $attrIds = [Collections.Generic.List[string]]::new()
        foreach ($l in (Get-Content -LiteralPath $src.FullName -Encoding utf8)) {
            if ($l -match '^\s*\[') {
                foreach ($m in [regex]::Matches($l, $traitRe)) {
                    $attrIds.Add($m.Groups[1].Value)
                    $traits.Add([pscustomobject]@{ Id = $m.Groups[1].Value; File = $srcRel })
                }
                continue
            }
            if ($l -match $classRe) { $class = $Matches[1]; $attrIds.Clear(); continue }
            if ($l -match $methodRe) {
                if ($class) { $methodIds["$class.$($Matches[1])"] = @($attrIds) }
                $attrIds.Clear(); continue
            }
            if ($l.Trim()) { $attrIds.Clear() }
        }
    }

    foreach ($t in $testLines) {
        if (-not $methodIds.ContainsKey($t.Test)) {
            Write-Finding 'warning' $t.File "line $($t.Line): $($t.Id) names test '$($t.Test)', which was not found under $(Get-RelPath $testsRoot)"
        } elseif ($t.Id -notin $methodIds[$t.Test]) {
            Write-Finding 'warning' $t.File "line $($t.Line): test '$($t.Test)' does not carry the Behavior trait $($t.Id)"
        }
    }
    foreach ($tr in $traits) {
        if (-not $definedIds.ContainsKey($tr.Id)) {
            Write-Finding 'warning' $tr.File "Behavior trait $($tr.Id) is not defined in the wiki"
        }
    }
}

Write-Host "Wiki lint: $errors error(s), $warnings warning(s)."
if ($errors -gt 0) { exit 1 }
