<#
.SYNOPSIS
    Lints docs/wiki against the lint rules of docs/wiki/about.md plus the Phase 1 cross-reference rules.

.DESCRIPTION
    Structure follows Keystone's lint-wiki.ps1. Wiki text and test sources are data: they are parsed
    with regular expressions only, never executed, dot-sourced or turned into script blocks.

    Always errors (exit code 1):
      - frontmatter missing, or type / description / last_verified missing or malformed, type outside
        the enum, status outside draft|stable|deprecated, applies_to outside v1|v2|both (all three enum
        checks are case-sensitive: 'Invariant', 'STABLE' and 'V1' are errors), deprecated
        without superseded_by, sources missing or empty (page types other than index, page, source), a
        sources entry matching no CONVENTIONS section 6 form, naming a file that does not exist or
        naming a commit git does not know;
      - a page other than index.md and log.md is not linked from index.md (a warning with -AllowUnindexed);
      - a [[wikilink]] outside code; a relative link whose target does not exist or leaves the repository;
      - a behaviour ID defined twice; an entry with neither a Test line nor a complete prose block;
      - log.md entries that are not newest first (equal dates may be in any order);
      - a Decision trait with an empty value, a value outside AcceptedDecisionIds in
        scripts/test-vocabulary.psd1 (the only copy of that list), or outside Contracts/;
      - a [Fact]/[Theory] under Contracts/ without both a Behavior and a Slice trait;
      - v1 coverage: a key named in a Ported from line and an unmapped row (double claim), an unmapped key
        listed twice, a Class.* row with a wrong Count or next to other rows or Ported-from keys, an
        ingested class section with a key that is neither ported nor listed, a class without a section;
      - feature inventory / UI acceptance script: a missing behaviour link, a Covers ID that is no FI ID.
    Deferred rules (warnings; errors with -ExitGate on, or auto when ExitGatePassed is true in
    scripts/test-vocabulary.psd1):
      - a Test line naming a missing test or a test without that Behavior trait;
      - a Behavior trait naming an ID the wiki does not define;
      - a path@v1.0.2 citation whose file is absent at the tag;
      - a class section still Status: pending (a warning also names its uncovered methods);
      - an active feature-inventory ID that no UI acceptance script item covers.
    Warnings always: last_verified older than -MaxAgeDays or more than one day in the future (the day
    of slack covers a local date ahead of UTC), an invariant page with an empty verified_by.
    A link inside a fenced code block or inline code does not count as an index.md link.
    A -TestsPath that does not exist skips the trait checks.

.PARAMETER ExitGate
    auto (default): on when ExitGatePassed is true in scripts/test-vocabulary.psd1. on / off force it.

.PARAMETER V1InventoryFile
    Text file with one Class.Method key per line, used instead of scripts/inventory-v1-tests.ps1 (a fixture
    has no tag to read).

.EXAMPLE
    pwsh -NoProfile -File scripts/lint-wiki.ps1
    pwsh -NoProfile -File scripts/lint-wiki.ps1 -AllowUnindexed -ExitGate on
#>
param(
    [string]$WikiPath = (Join-Path $PSScriptRoot '..' 'docs' 'wiki'),
    [string]$TestsPath = (Join-Path $PSScriptRoot '..' 'tests'),
    [switch]$AllowUnindexed,
    [ValidateSet('auto', 'on', 'off')]
    [string]$ExitGate = 'auto',
    [string]$V1InventoryFile,
    [int]$MaxAgeDays = 180
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $WikiPath).Path
$repoRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$today = [DateTime]::UtcNow.Date
$cwd = (Get-Location).Path
$errors = 0
$warnings = 0
$v1Tag = 'v1.0.2'
$sep = [IO.Path]::DirectorySeparatorChar
$validTypes = 'invariant', 'behavior', 'concept', 'pitfall', 'case', 'source', 'index', 'page'
$noSourceTypes = 'index', 'page', 'source'
$tagSourceForm = '^[\w./-]+(#L\d+(-L\d+)?)?@v1\.0\.2$'
$hashSourceForm = '^([0-9a-f]{7,40})(\s.*)?$'
$pathSourceForms = @(
    '^(SPEC\.md|CHANGELOG\.md|README\.md|docs/[\w./-]+)(#[\w-]+)?$',
    '^\.planning/[\w./-]+(#[\w-]+)?$'
)
$siblingSourceForm = '^\.\./sources/[\w./-]+$'
$proseFields = 'Given', 'When', 'Then', 'Evidence', 'v2 coverage'
$reasonForms = '^(impl-detail:|leaf-copy|vm-structure|duplicate:)'

# UD-1: the decision list and the gate switch live in the vocabulary file only.
$vocab = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot 'test-vocabulary.psd1')
$acceptedDecisionIds = @($vocab.AcceptedDecisionIds)
$gateOn = switch ($ExitGate) { 'on' { $true } 'off' { $false } default { [bool]$vocab.ExitGatePassed } }
$deferred = if ($gateOn) { 'error' } else { 'warning' }

# Links may not leave the repository (the wiki root when the wiki lives outside it).
$boundary = if ($root.StartsWith($repoRoot + $sep, [StringComparison]::OrdinalIgnoreCase)) { $repoRoot } else { $root }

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
            # An if-expression would unroll the empty list to $null, so assign in each branch.
            if ($value) { $fields[$key] = $value } else { $fields[$key] = [Collections.Generic.List[string]]::new() }
        } elseif ($key -and $l -match '^\s+-\s+(.*)$' -and $fields[$key] -is [Collections.Generic.List[string]]) {
            $fields[$key].Add($Matches[1].Trim().Trim('"'))
        }
    }
    return $fields
}

# A frontmatter list value as an array: absent and "[]" are empty, a bare string is one entry.
function Get-FieldList($Value) {
    if ($null -eq $Value) { return @() }
    if ($Value -is [string]) { if ($Value -eq '[]') { return @() } else { return @($Value) } }
    return @($Value)
}

# 'ok', 'missing' or 'outside' for a relative link target seen from a page folder.
function Test-RelativeLink([string]$PageDir, [string]$Target) {
    $t = ($Target -replace '[#?].*$', '')
    if (-not $t) { return 'ok' }
    $t = [Uri]::UnescapeDataString($t)
    if ([IO.Path]::IsPathRooted($t)) { return 'outside' }
    $full = [IO.Path]::GetFullPath([IO.Path]::Combine($PageDir, $t))
    if ($full -ne $boundary -and -not $full.StartsWith($boundary + $sep, [StringComparison]::OrdinalIgnoreCase)) { return 'outside' }
    if (Test-Path -LiteralPath $full) { return 'ok' } else { return 'missing' }
}

function Test-LinkAndReport([string]$Rel, [int]$LineNo, [string]$PageDir, [string]$Target) {
    # A Windows drive path is not a URL scheme: a one-letter "scheme" is a path that leaves the repository.
    if ($Target -match '^[A-Za-z]:[\\/]') { Write-Finding 'error' $Rel "line ${LineNo}: link '$Target' leaves the repository"; return }
    if ($Target -match '^([a-z][a-z0-9+.-]+:|#)') { return }
    switch (Test-RelativeLink $PageDir $Target) {
        'missing' { Write-Finding 'error' $Rel "line ${LineNo}: broken relative link '$Target'" }
        'outside' { Write-Finding 'error' $Rel "line ${LineNo}: link '$Target' leaves the repository" }
    }
}

# Why a sources entry is rejected, or $null. A path@tag entry is checked against the tag by the citation pass.
function Get-SourceProblem([string]$S, [string]$PageDir) {
    if ($S -cmatch $tagSourceForm) { return $null }
    if ($S -cmatch $hashSourceForm) {
        $hash = $Matches[1]
        & git -C $repoRoot cat-file -e "$hash^{commit}" 2>$null
        if ($LASTEXITCODE -ne 0) { return "sources entry '$S' names no commit in this repository" }
        return $null
    }
    if ($S -cmatch $siblingSourceForm) {
        if ((Test-RelativeLink $PageDir $S) -ne 'ok') { return "sources entry '$S' does not resolve to a page" }
        return $null
    }
    foreach ($form in $pathSourceForms) {
        if ($S -cmatch $form) {
            $p = $S -replace '#.*$', ''
            if (-not (Test-Path -LiteralPath (Join-Path $repoRoot $p))) { return "sources entry '$S' names a file that does not exist" }
            return $null
        }
    }
    return "sources entry '$S' matches no accepted form (path@$v1Tag, commit hash, repository document, .planning path or ../sources link)"
}

# Entry validation: a Test line, or a complete prose block.
function Close-Entry($Entry) {
    if ($null -eq $Entry -or $Entry.Fields.ContainsKey('Test')) { return }
    $missing = @($proseFields | Where-Object { -not $Entry.Fields.ContainsKey($_) })
    if ($missing.Count -gt 0) {
        Write-Finding 'error' $Entry.File "line $($Entry.Line): $($Entry.Id) has neither a Test line nor a complete prose block (missing: $($missing -join ', '))"
    }
}

$pages = @(Get-ChildItem -LiteralPath $root -Recurse -Filter '*.md' -File | Sort-Object FullName)

# Links from index.md, as full paths
$indexed = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$indexFile = Join-Path $root 'index.md'
if (Test-Path -LiteralPath $indexFile) {
    # Same code stripping as the body scan: an example link in a fence or in backticks is not an index link.
    $inIndexCode = $false
    foreach ($indexLine in (Get-Content -LiteralPath $indexFile -Encoding utf8)) {
        if ($indexLine -match '^\s*```') { $inIndexCode = -not $inIndexCode; continue }
        if ($inIndexCode) { continue }
        $indexProse = $indexLine -replace '`[^`]*`', ''
        foreach ($m in [regex]::Matches($indexProse, '\]\(([^)#\s]+)(?:#[^)]*)?\)')) {
            $target = $m.Groups[1].Value
            if ($target -notmatch '^[a-z][a-z0-9+.-]*:') {
                [void]$indexed.Add([IO.Path]::GetFullPath((Join-Path $root $target)))
            }
        }
    }
}

$definedIds = @{}   # BHV ID -> first page that defines it
$testLines = [Collections.Generic.List[object]]::new()
$portedKeys = @{}   # Class.Method -> "file:line" list, from the Ported from lines
$citations = [Collections.Generic.List[object]]::new()
$citationRe = '(?<![\w./#-])([\w./-]+)(?:#L\d+(?:-L\d+)?|#[\w-]+)?@v1\.0\.2'
$fileExt = '\.(cs|md|xaml|json|csproj|props|yml|yaml|sln|txt|ps1|psd1)$'

function Add-Citations([string]$Text, [string]$Rel, [int]$LineNo) {
    foreach ($m in [regex]::Matches($Text, $citationRe)) {
        $p = $m.Groups[1].Value
        if ($p.Contains('/') -or $p -match $fileExt) {
            $citations.Add([pscustomobject]@{ Path = $p; File = $Rel; Line = $LineNo })
        }
    }
}

foreach ($page in $pages) {
    $rel = Get-RelPath $page.FullName
    $isTop = $page.DirectoryName -eq $root
    if ($isTop -and $page.Name -eq 'log.md') { continue }

    $lines = @(Get-Content -LiteralPath $page.FullName -Encoding utf8)

    $fields = Read-Frontmatter $lines
    $bodyStart = 0
    if ($null -eq $fields -or $fields.Count -eq 0) {
        Write-Finding 'error' $rel 'missing YAML frontmatter'
    } else {
        $bodyStart = [Array]::IndexOf($lines, '---', 1) + 1
        foreach ($key in 'type', 'description', 'last_verified') {
            if (-not $fields[$key] -or $fields[$key] -isnot [string]) {
                Write-Finding 'error' $rel "frontmatter field '$key' is missing or empty"
            }
        }
        $type = if ($fields['type'] -is [string]) { $fields['type'] } else { $null }
        if ($type -and $type -cnotin $validTypes) {
            Write-Finding 'error' $rel "type '$type' is not one of: $($validTypes -join ', ')"
        }
        $date = [DateTime]::MinValue
        if ($fields['last_verified'] -is [string]) {
            if (-not [DateTime]::TryParseExact($fields['last_verified'], 'yyyy-MM-dd',
                    [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::None, [ref]$date)) {
                Write-Finding 'error' $rel "last_verified '$($fields['last_verified'])' is not a yyyy-MM-dd date"
            } elseif ($date -gt $today.AddDays(1)) {
                Write-Finding 'warning' $rel "last_verified '$($fields['last_verified'])' is in the future"
            } elseif (($today - $date).Days -gt $MaxAgeDays) {
                Write-Finding 'warning' $rel "last verified $(($today - $date).Days) days ago ($($fields['last_verified'])); re-check against code"
            }
        }
        if ($fields['status'] -is [string] -and $fields['status'] -cnotin 'draft', 'stable', 'deprecated') {
            Write-Finding 'error' $rel "status '$($fields['status'])' is not one of: draft, stable, deprecated"
        }
        if ($fields['applies_to'] -is [string] -and $fields['applies_to'] -cnotin 'v1', 'v2', 'both') {
            Write-Finding 'error' $rel "applies_to '$($fields['applies_to'])' is not one of: v1, v2, both"
        }
        if ($fields['status'] -eq 'deprecated') {
            if ($fields['superseded_by'] -isnot [string]) {
                Write-Finding 'error' $rel 'status is deprecated but has no superseded_by'
            } else {
                Test-LinkAndReport $rel 1 $page.DirectoryName $fields['superseded_by']
            }
        }
        if ($type -and $type -notin $noSourceTypes) {
            $sourceList = @(Get-FieldList $fields['sources'])
            if ($sourceList.Count -eq 0) {
                Write-Finding 'error' $rel "type '$type' requires a non-empty sources list"
            }
            foreach ($s in $sourceList) {
                $problem = Get-SourceProblem $s $page.DirectoryName
                if ($problem) { Write-Finding 'error' $rel $problem }
                Add-Citations $s $rel 1
            }
        }
        if ($type -eq 'invariant' -and @(Get-FieldList $fields['verified_by']).Count -eq 0) {
            Write-Finding 'warning' $rel 'invariant page has an empty verified_by list'
        }
    }

    if (-not ($isTop -and $page.Name -eq 'index.md') -and -not $indexed.Contains($page.FullName)) {
        Write-Finding $(if ($AllowUnindexed) { 'warning' } else { 'error' }) $rel 'page is not linked from index.md'
    }

    # Body scan, outside fenced code
    $inCode = $false
    $entry = $null
    for ($i = $bodyStart; $i -lt $lines.Count; $i++) {
        $line = $lines[$i]
        if ($line -match '^\s*```') { $inCode = -not $inCode; continue }
        if ($inCode) { continue }
        $prose = $line -replace '`[^`]*`', ''
        if ($prose -match '\[\[[^\]]+\]\]') {
            Write-Finding 'error' $rel "line $($i + 1): [[wikilink]] found; use a relative markdown link"
        }
        foreach ($m in [regex]::Matches($prose, '\[[^\]]*\]\(\s*<?([^)\s>]+)>?(?:\s+"[^"]*")?\s*\)')) {
            Test-LinkAndReport $rel ($i + 1) $page.DirectoryName $m.Groups[1].Value
        }
        Add-Citations $line $rel ($i + 1)

        if ($line -match '^#{1,3}\s') {
            Close-Entry $entry
            $entry = $null
            if ($line -match '^###\s+(BHV-[A-Z]+-\d+)\b') {
                $id = $Matches[1]
                $entry = @{ Id = $id; File = $rel; Line = $i + 1; Fields = @{} }
                if ($definedIds.ContainsKey($id)) {
                    Write-Finding 'error' $rel "line $($i + 1): duplicate behaviour ID $id (first defined in $($definedIds[$id]))"
                } else {
                    $definedIds[$id] = $rel
                }
            }
        } elseif ($entry -and $line -match '^\s*-\s+\*\*([^*]+?)\*\*:?\s*(.*)$') {
            $name = $Matches[1].Trim().TrimEnd(':').Trim()
            $value = $Matches[2].Trim()
            if ($value) { $entry.Fields[$name] = $value }
            if ($name -eq 'Test' -and $value) {
                # Every backticked Class.Method is queued; a value with none would otherwise skip the test-link check.
                $testKeys = [regex]::Matches($value, '`([A-Za-z_]\w*\.[A-Za-z_]\w*)`')
                if ($testKeys.Count -eq 0) {
                    Write-Finding 'error' $rel "line $($i + 1): $($entry.Id) Test line names no backticked Class.Method"
                }
                foreach ($tk in $testKeys) {
                    $testLines.Add([pscustomobject]@{ Id = $entry.Id; Test = $tk.Groups[1].Value; File = $rel; Line = $i + 1 })
                }
            } elseif ($name -eq 'Ported from') {
                foreach ($m in [regex]::Matches($value, '(?<![\w./])([A-Za-z_]\w*\.[A-Za-z_]\w*)@v1\.0\.2')) {
                    $k = $m.Groups[1].Value
                    if (-not $portedKeys.ContainsKey($k)) { $portedKeys[$k] = [Collections.Generic.List[string]]::new() }
                    $portedKeys[$k].Add("${rel}:$($i + 1)")
                }
            }
        }
    }
    Close-Entry $entry
}

# ---------------------------------------------------------------- log.md order
$logFile = Join-Path $root 'log.md'
if (Test-Path -LiteralPath $logFile) {
    $logRel = Get-RelPath $logFile
    $logLines = @(Get-Content -LiteralPath $logFile -Encoding utf8)
    $previous = $null
    $inCode = $false
    for ($i = 0; $i -lt $logLines.Count; $i++) {
        if ($logLines[$i] -match '^\s*```') { $inCode = -not $inCode; continue }
        if ($inCode -or $logLines[$i] -notmatch '^##\s+\[') { continue }
        $d = [DateTime]::MinValue
        if ($logLines[$i] -notmatch '^##\s+\[(\d{4}-\d{2}-\d{2})\]\s+\S+\s+\|\s+\S' -or
            -not [DateTime]::TryParseExact($Matches[1], 'yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::None, [ref]$d)) {
            Write-Finding 'error' $logRel "line $($i + 1): log heading is not '## [YYYY-MM-DD] <op> | <subject>'"
            continue
        }
        if ($null -ne $previous -and $d -gt $previous) {
            Write-Finding 'error' $logRel "line $($i + 1): log entries must be newest first; $($Matches[1]) is newer than the entry above"
        }
        $previous = $d
    }
}

# ---------------------------------------------------------------- tests: traits and Test links
if (Test-Path -LiteralPath $TestsPath -PathType Container) {
    $testsRoot = (Resolve-Path -LiteralPath $TestsPath).Path
    $methods = @{}                                         # "Class.Method" -> info
    $traits = [Collections.Generic.List[object]]::new()    # every Behavior trait: Id, File
    $classRe = '^\s*(?:(?:public|internal|private|protected|sealed|static|abstract|partial)\s+)*class\s+(\w+)'
    $methodRe = '^\s*(?:(?:public|internal|protected|private|static|async|override|virtual|sealed)\s+)*(?:Task|ValueTask|void)\s+(\w+)\s*\('
    $traitRe = 'Trait\(\s*"(Behavior|Slice|Decision)"\s*,\s*"([^"]*)"\s*\)'

    $sources = Get-ChildItem -LiteralPath $testsRoot -Recurse -Filter '*.cs' -File |
        Where-Object { $_.FullName -notmatch '[\\/](obj|bin)[\\/]' } | Sort-Object FullName
    foreach ($src in $sources) {
        $srcRel = Get-RelPath $src.FullName
        $inTests = [IO.Path]::GetRelativePath($testsRoot, $src.FullName) -replace '\\', '/'
        $isContract = $inTests -match '^SavegameBunker\.Acceptance/Contracts/'
        $class = $null
        $cur = @{ IsTest = $false; Behavior = @(); Slice = @() }
        $lineNo = 0
        foreach ($l in (Get-Content -LiteralPath $src.FullName -Encoding utf8)) {
            $lineNo++
            if ($l -match '^\s*//') { continue }
            if ($l -match '^\s*\[') {
                # Fact or Theory may sit anywhere in the attribute list ("[Trait(...), Fact]", "[Trait(...)] [Fact]");
                # string literals are blanked first so a trait value such as "Fact" cannot make a non-test one.
                $attrText = $l -replace '"[^"]*"', '""'
                if ($attrText -cmatch '[\[,]\s*(Fact|Theory)\b') { $cur.IsTest = $true }
                foreach ($m in [regex]::Matches($l, $traitRe)) {
                    $kind = $m.Groups[1].Value
                    $val = $m.Groups[2].Value
                    if ($kind -eq 'Decision') {
                        if (-not $val.Trim()) {
                            Write-Finding 'error' $srcRel "line ${lineNo}: Decision trait has an empty value"
                        } elseif ($val -cnotin $acceptedDecisionIds) {
                            Write-Finding 'error' $srcRel "line ${lineNo}: Decision trait '$val' is not an accepted decision ID (see AcceptedDecisionIds in scripts/test-vocabulary.psd1)"
                        }
                        if (-not $isContract) {
                            Write-Finding 'error' $srcRel "line ${lineNo}: Decision trait outside tests/SavegameBunker.Acceptance/Contracts"
                        }
                    } else {
                        $cur[$kind] += $val
                        if ($kind -eq 'Behavior') { $traits.Add([pscustomobject]@{ Id = $val; File = $srcRel }) }
                    }
                }
                # An attribute line may carry the declaration too: "[Fact] public void X() { }".
                $rest = $l -replace '^\s*(\[[^\]]*\]\s*)+', ''
                if ($rest -notmatch $classRe -and $rest -notmatch $methodRe) { continue }
                $l = $rest
            }
            if ($l -match $classRe) { $class = $Matches[1]; $cur = @{ IsTest = $false; Behavior = @(); Slice = @() }; continue }
            if ($l -match $methodRe) {
                $name = $Matches[1]
                if ($class) { $methods["$class.$name"] = $cur }
                if ($isContract -and $cur.IsTest) {
                    $has = @{ Behavior = (@($cur.Behavior | Where-Object { $_.Trim() }).Count -gt 0); Slice = (@($cur.Slice | Where-Object { $_.Trim() }).Count -gt 0) }
                    if (-not ($has.Behavior -and $has.Slice)) {
                        Write-Finding 'error' $srcRel "line ${lineNo}: contract test $name needs both a Behavior and a Slice trait"
                    }
                }
                $cur = @{ IsTest = $false; Behavior = @(); Slice = @() }
                continue
            }
            if ($l.Trim()) { $cur = @{ IsTest = $false; Behavior = @(); Slice = @() } }
        }
    }

    foreach ($t in $testLines) {
        if (-not $methods.ContainsKey($t.Test)) {
            Write-Finding $deferred $t.File "line $($t.Line): $($t.Id) names test '$($t.Test)', which was not found under $(Get-RelPath $testsRoot)"
        } elseif ($t.Id -notin $methods[$t.Test].Behavior) {
            Write-Finding $deferred $t.File "line $($t.Line): test '$($t.Test)' does not carry the Behavior trait $($t.Id)"
        }
    }
    foreach ($tr in $traits) {
        if (-not $definedIds.ContainsKey($tr.Id)) {
            Write-Finding $deferred $tr.File "Behavior trait $($tr.Id) is not defined in the wiki"
        }
    }
}

# ---------------------------------------------------------------- citations at the v1 tag
if ($citations.Count -gt 0) {
    $tree = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $treeLines = & git -C $repoRoot -c core.quotepath=false ls-tree -r --name-only $v1Tag 2>$null
    if ($LASTEXITCODE -eq 0) {
        foreach ($p in $treeLines) { [void]$tree.Add([string]$p) }
        foreach ($c in $citations) {
            if (-not $tree.Contains($c.Path)) {
                Write-Finding $deferred $c.File "line $($c.Line): citation '$($c.Path)@$v1Tag' names a file that does not exist at tag $v1Tag"
            }
        }
    } else {
        Write-Finding $deferred (Get-RelPath $root) "tag $v1Tag not found, so $($citations.Count) @$v1Tag citation(s) were not checked; fetch tags with 'git fetch --tags'"
    }
}

# ---------------------------------------------------------------- v1 coverage
$unmappedFile = Join-Path (Join-Path $root 'behaviors') 'unmapped-v1-tests.md'
$haveUnmapped = Test-Path -LiteralPath $unmappedFile
$inventory = $null
if ($haveUnmapped -or $V1InventoryFile) {
    if ($V1InventoryFile) {
        if (Test-Path -LiteralPath $V1InventoryFile) {
            $inventory = @(Get-Content -LiteralPath $V1InventoryFile -Encoding utf8 | ForEach-Object { $_.Trim() } | Where-Object { $_ })
        } else {
            Write-Finding 'error' (Get-RelPath $V1InventoryFile) '-V1InventoryFile does not exist'
        }
    } else {
        $pwshExe = [Diagnostics.Process]::GetCurrentProcess().MainModule.FileName
        Push-Location $repoRoot
        try { $out = @(& $pwshExe -NoProfile -File (Join-Path $PSScriptRoot 'inventory-v1-tests.ps1') -Tag $v1Tag 2>&1) } finally { Pop-Location }
        if ($LASTEXITCODE -ne 0) {
            Write-Finding 'error' 'scripts/inventory-v1-tests.ps1' "cannot read the $v1Tag test inventory: $((($out | ForEach-Object { [string]$_ }) -join ' ').Trim())"
        } else {
            $inventory = @($out | Where-Object { $_ -is [string] -and $_.Trim() })
        }
    }
} elseif ($gateOn) {
    Write-Finding 'error' (Get-RelPath $root) 'behaviors/unmapped-v1-tests.md is missing'
}

if ($null -ne $inventory) {
    $inventorySet = [Collections.Generic.HashSet[string]]::new([string[]]$inventory, [StringComparer]::Ordinal)
    $classKeys = @{}   # class -> keys
    foreach ($k in $inventory) {
        $c = $k.Substring(0, $k.IndexOf('.'))
        if (-not $classKeys.ContainsKey($c)) { $classKeys[$c] = [Collections.Generic.List[string]]::new() }
        $classKeys[$c].Add($k)
    }
    foreach ($k in $portedKeys.Keys) {
        if (-not $inventorySet.Contains($k)) {
            Write-Finding 'error' ($portedKeys[$k][0] -replace ':\d+$', '') "line $(($portedKeys[$k][0] -split ':')[-1]): Ported from names '$k', which is not a v1 test at $v1Tag"
        }
    }

    $sections = [ordered]@{}
    $unmappedKeys = @{}   # Class.Method -> "line"
    $unmappedRel = Get-RelPath $unmappedFile
    if ($haveUnmapped) {
        $ulines = @(Get-Content -LiteralPath $unmappedFile -Encoding utf8)
        $sec = $null
        $inCode = $false
        for ($i = 0; $i -lt $ulines.Count; $i++) {
            $l = $ulines[$i]
            $n = $i + 1
            if ($l -match '^\s*```') { $inCode = -not $inCode; continue }
            if ($inCode) { continue }
            if ($l -match '^##\s+(\S+)\s*$') {
                $sec = @{ Class = $Matches[1]; Line = $n; Status = $null; Methods = $null; Rows = [Collections.Generic.List[object]]::new() }
                if ($sections.Contains($sec.Class)) {
                    Write-Finding 'error' $unmappedRel "line ${n}: class section $($sec.Class) appears twice"
                } else {
                    $sections[$sec.Class] = $sec
                }
                continue
            }
            if ($l -match '^#{1,2}\s') { $sec = $null; continue }
            if (-not $sec) { continue }
            if ($l -match '^Status:\s*(.*?)\s*$') { $sec.Status = $Matches[1]; continue }
            if ($l -match '^Methods at v1\.0\.2:\s*(\d+)\s*$') { $sec.Methods = [int]$Matches[1]; continue }
            if ($l -notmatch '^\s*\|') { continue }
            $cells = @((($l.Trim() -replace '^\||\|$', '') -split '\|') | ForEach-Object { $_.Trim() })
            if ($cells[0] -eq 'Test' -or $l -match '^[\s:|-]+$') { continue }
            if ($cells.Count -ne 4) {
                Write-Finding 'error' $unmappedRel "line ${n}: table row needs the 4 columns Test, Count, Reason, Knowledge now in"
                continue
            }
            if ($cells[0] -notmatch '^`([A-Za-z_]\w*)\.(\*|[A-Za-z_]\w*)`$') {
                Write-Finding 'error' $unmappedRel "line ${n}: Test cell '$($cells[0])' is not a backticked Class.Method or Class.* key"
                continue
            }
            $row = @{ Class = $Matches[1]; Method = $Matches[2]; Count = $cells[1]; Reason = $cells[2]; Knowledge = $cells[3]; Line = $n }
            $sec.Rows.Add($row)
            if ($row.Class -ne $sec.Class) {
                Write-Finding 'error' $unmappedRel "line ${n}: row names class $($row.Class) inside the $($sec.Class) section"
            }
            if ($row.Reason -cnotmatch $reasonForms) {
                Write-Finding 'error' $unmappedRel "line ${n}: reason '$($row.Reason)' must start with impl-detail:, leaf-copy, vm-structure or duplicate:"
            }
            if ($row.Method -eq '*') {
                if ($row.Count -notmatch '^\d+$') { Write-Finding 'error' $unmappedRel "line ${n}: a Class.* row needs a numeric Count" }
            } else {
                if ($row.Count -and $row.Count -ne '1') { Write-Finding 'error' $unmappedRel "line ${n}: a single-method row has Count '$($row.Count)'; leave it empty or use 1" }
                $key = "$($row.Class).$($row.Method)"
                if (-not $inventorySet.Contains($key)) {
                    Write-Finding 'error' $unmappedRel "line ${n}: '$key' is not a v1 test at $v1Tag"
                }
                if ($unmappedKeys.ContainsKey($key)) {
                    Write-Finding 'error' $unmappedRel "line ${n}: '$key' is listed twice (first at line $($unmappedKeys[$key]))"
                } else {
                    $unmappedKeys[$key] = $n
                }
            }
            if (-not $row.Knowledge) {
                Write-Finding 'error' $unmappedRel "line ${n}: 'Knowledge now in' is empty"
            } elseif ($row.Reason -cnotmatch '^leaf-copy' -and $row.Knowledge -notmatch '\]\(' -and $row.Knowledge -notmatch 'BHV-[A-Z]+-\d+') {
                Write-Finding 'error' $unmappedRel "line ${n}: 'Knowledge now in' needs a relative link or a BHV ID"
            }
            foreach ($m in [regex]::Matches($row.Knowledge, 'BHV-[A-Z]+-\d+')) {
                if (-not $definedIds.ContainsKey($m.Value)) {
                    Write-Finding 'error' $unmappedRel "line ${n}: $($m.Value) is not defined in the wiki"
                }
            }
        }
    }

    foreach ($sec in $sections.Values) {
        if (-not $classKeys.ContainsKey($sec.Class)) {
            Write-Finding 'error' $unmappedRel "line $($sec.Line): section $($sec.Class) is not a v1 test class at $v1Tag"
        }
    }
    foreach ($class in ($classKeys.Keys | Sort-Object { $_ } -CaseSensitive)) {
        $keys = $classKeys[$class]
        if (-not $sections.Contains($class)) {
            Write-Finding 'error' $unmappedRel "no section for v1 test class $class ($($keys.Count) methods)"
            continue
        }
        $sec = $sections[$class]
        if ($sec.Status -cnotin 'pending', 'ingested') {
            Write-Finding 'error' $unmappedRel "line $($sec.Line): section $class needs 'Status: pending' or 'Status: ingested'"
        }
        if ($null -ne $sec.Methods -and $sec.Methods -ne $keys.Count) {
            Write-Finding 'error' $unmappedRel "line $($sec.Line): section $class says $($sec.Methods) methods at $v1Tag, the inventory has $($keys.Count)"
        }
        $stars = @($sec.Rows | Where-Object { $_.Method -eq '*' })
        $classPorted = @($keys | Where-Object { $portedKeys.ContainsKey($_) })
        if ($stars.Count -gt 1) {
            Write-Finding 'error' $unmappedRel "line $($stars[1].Line): $class has more than one Class.* row"
        }
        foreach ($star in $stars) {
            if ($star.Count -match '^\d+$' -and [int]$star.Count -ne $keys.Count) {
                Write-Finding 'error' $unmappedRel "line $($star.Line): $class.* row counts $($star.Count) methods but $class has $($keys.Count) at $v1Tag"
            }
            if ($sec.Rows.Count -gt $stars.Count) {
                Write-Finding 'error' $unmappedRel "line $($star.Line): $class has a Class.* row and other rows; use one or the other"
            }
            if ($classPorted.Count -gt 0) {
                Write-Finding 'error' $unmappedRel "line $($star.Line): double claim: $class.* row covers every method but $($classPorted[0]) is also named in a Ported from line"
            }
        }
        foreach ($k in $keys) {
            if ($unmappedKeys.ContainsKey($k) -and $portedKeys.ContainsKey($k)) {
                Write-Finding 'error' $unmappedRel "line $($unmappedKeys[$k]): double claim: '$k' is listed here and also named in a Ported from line ($($portedKeys[$k][0]))"
            }
        }
        $uncovered = @($keys | Where-Object { -not $portedKeys.ContainsKey($_) -and -not $unmappedKeys.ContainsKey($_) })
        if ($stars.Count -gt 0) { $uncovered = @() }
        if ($sec.Status -ceq 'ingested') {
            foreach ($k in $uncovered) {
                Write-Finding 'error' $unmappedRel "line $($sec.Line): $class is Status: ingested but '$k' is neither ported nor listed"
            }
        } elseif ($sec.Status -ceq 'pending') {
            if ($gateOn) {
                Write-Finding 'error' $unmappedRel "line $($sec.Line): $class is still Status: pending after the exit gate"
            } elseif ($uncovered.Count -gt 0) {
                Write-Finding 'warning' $unmappedRel "line $($sec.Line): $class has $($uncovered.Count) of $($keys.Count) methods neither ported nor listed (Status: pending)"
            }
        }
    }
}

# ---------------------------------------------------------------- feature inventory and UI script
$fiFile = Join-Path (Join-Path $root 'behaviors') 'feature-inventory.md'
$uiaFile = Join-Path (Join-Path $root 'behaviors') 'ui-acceptance-script.md'
$fiIds = @{}   # FI ID -> status
if (Test-Path -LiteralPath $fiFile) {
    $fiRel = Get-RelPath $fiFile
    $fiLines = @(Get-Content -LiteralPath $fiFile -Encoding utf8)
    for ($i = 0; $i -lt $fiLines.Count; $i++) {
        if ($fiLines[$i] -notmatch '^\s*\|\s*(FI-\d+)\s*\|') { continue }
        $id = $Matches[1]
        $cells = @((($fiLines[$i].Trim() -replace '^\||\|$', '') -split '\|') | ForEach-Object { $_.Trim() })
        if ($fiIds.ContainsKey($id)) { Write-Finding 'error' $fiRel "line $($i + 1): $id is listed twice" }
        if ($cells.Count -lt 5) {
            Write-Finding 'error' $fiRel "line $($i + 1): $id needs the 5 columns ID, Function, Where in v1, Behaviour page, Status"
            continue
        }
        $fiIds[$id] = $cells[4]
        if ($cells[3] -notmatch '\]\([^)]+\)') {
            Write-Finding 'error' $fiRel "line $($i + 1): $id has no link to a behaviour page"
        }
        if ($cells[4] -notmatch '^(active|deferred \(\d{4}-\d{2}-\d{2}\))$') {
            Write-Finding 'error' $fiRel "line $($i + 1): $id status '$($cells[4])' is not 'active' or 'deferred (yyyy-MM-dd)'"
        }
    }
}
if (Test-Path -LiteralPath $uiaFile) {
    $uiaRel = Get-RelPath $uiaFile
    $uiaLines = @(Get-Content -LiteralPath $uiaFile -Encoding utf8)
    $covered = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $item = $null
    $itemHasCovers = $true
    $inCode = $false
    for ($i = 0; $i -le $uiaLines.Count; $i++) {
        $l = if ($i -lt $uiaLines.Count) { $uiaLines[$i] } else { '## end' }
        if ($l -match '^\s*```') { $inCode = -not $inCode; continue }
        if ($inCode) { continue }
        if ($l -match '^#{1,3}\s') {
            if ($item -and -not $itemHasCovers) { Write-Finding 'error' $uiaRel "line $($item.Line): $($item.Id) has no Covers line" }
            $item = $null
            if ($l -match '^###\s+(UIA-\d+)\b') { $item = @{ Id = $Matches[1]; Line = $i + 1 }; $itemHasCovers = $false }
        } elseif ($item -and $l -match '^\s*-\s+\*\*Covers:?\*\*:?\s*(.*)$') {
            $itemHasCovers = $true
            foreach ($m in [regex]::Matches($Matches[1], 'FI-\d+')) {
                [void]$covered.Add($m.Value)
                if (-not $fiIds.ContainsKey($m.Value)) {
                    Write-Finding 'error' $uiaRel "line $($i + 1): $($item.Id) covers $($m.Value), which is not in the feature inventory"
                }
            }
        }
    }
    foreach ($id in ($fiIds.Keys | Sort-Object)) {
        if ($fiIds[$id] -eq 'active' -and -not $covered.Contains($id)) {
            Write-Finding $deferred $uiaRel "active feature $id is not covered by any UI acceptance script item"
        }
    }
} elseif ($fiIds.Count -gt 0 -and @($fiIds.Values | Where-Object { $_ -eq 'active' }).Count -gt 0) {
    Write-Finding $deferred (Get-RelPath $fiFile) 'active features exist but behaviors/ui-acceptance-script.md does not'
}

Write-Host "Wiki lint: $errors error(s), $warnings warning(s)."
if ($errors -gt 0) { exit 1 }
