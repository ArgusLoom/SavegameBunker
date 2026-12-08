<#
.SYNOPSIS
    Lists every v1 test method (one Class.Method key per [Fact]/[Theory]) at a git tag.

.DESCRIPTION
    The wiki lint and the porting plans use this list as the source of truth for "every v1 test is
    ported or explained". It reads tests/SavegameBunker.Tests/*.cs straight from the tag with
    git ls-tree and git show, so the answer never depends on the working tree.

    Class rule: only a class declaration that starts in column 0 sets the current class. Nested
    helper classes are indented and must not take over the tests that follow them, otherwise
    SynchronousProgress, ByteProgressRecorder, FakeRowActionHost and ThrowingConfirmDialogService
    would be credited with 46 tests that belong to their outer test classes. With this rule the
    tag yields 676 keys in 46 classes, matching the TRX className set exactly.

.PARAMETER Tag
    Git tag (or any rev) to read. Default v1.0.2.

.PARAMETER TrxFile
    Optional TRX of a run at that tag. Each key is joined to its results; the script fails when a
    key has no result or when the TRX holds a test class and method that is not in the inventory.

.PARAMETER Format
    Keys (default): one key per line, sorted ordinal.
    Markdown: one table row per key, "| `Class.Method` | <results> | <Passed|Failed|Skipped> |".
    Markdown needs -TrxFile, because the row carries the recorded result count and outcome.
#>
[CmdletBinding()]
param(
    [string]$Tag = 'v1.0.2',
    [string]$TrxFile,
    [ValidateSet('Keys', 'Markdown')]
    [string]$Format = 'Keys'
)

$ErrorActionPreference = 'Stop'

# git show emits UTF-8; decode it as such so non-ASCII test names survive on Windows PowerShell too.
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$OutputEncoding = [System.Text.UTF8Encoding]::new($false)

$null = git rev-parse --verify --quiet "$Tag^{commit}" 2>$null
if ($LASTEXITCODE -ne 0) {
    [Console]::Error.WriteLine("inventory-v1-tests: tag or revision '$Tag' not found. Fetch tags with 'git fetch --tags' and retry.")
    exit 1
}

$classPattern = '^(public |internal |private )?(sealed |static |abstract )*(partial )?class\s+(\w+)'
$attributePattern = '^\s*\[(Fact|Theory)\b'
$methodPattern = '^\s*(?:public|internal)\s+(?:async\s+)?(?:Task|void)\s+(\w+)\s*\('

$files = git ls-tree -r $Tag --name-only |
    Where-Object { $_ -like 'tests/SavegameBunker.Tests/*.cs' }

$keys = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
foreach ($file in $files) {
    $class = $null
    $pending = $false
    foreach ($line in (git show "${Tag}:$file")) {
        if ($line -cmatch $classPattern) { $class = $Matches[4] }
        if ($line -match $attributePattern) { $pending = $true; continue }
        if ($pending -and $line -match $methodPattern) {
            [void]$keys.Add("$class.$($Matches[1])")
            $pending = $false
        }
    }
}

$sorted = [string[]]$keys
[Array]::Sort($sorted, [StringComparer]::Ordinal)

$results = $null
if ($TrxFile) {
    if (-not (Test-Path -LiteralPath $TrxFile)) {
        [Console]::Error.WriteLine("inventory-v1-tests: TRX file '$TrxFile' not found.")
        exit 1
    }

    [xml]$trx = Get-Content -LiteralPath $TrxFile -Raw
    $ns = @{ t = 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010' }

    # UnitTest id -> "Class.Method" (className's last dotted segment, plus the method name; a theory
    # row keeps the plain method name in TestMethod, so every row of one theory joins to one key).
    $keyById = @{}
    foreach ($node in (Select-Xml -Xml $trx -Namespace $ns -XPath '//t:UnitTest')) {
        $method = $node.Node.TestMethod
        $className = ($method.className -split '\.')[-1]
        $keyById[$node.Node.id] = "$className.$($method.name)"
    }

    $results = @{}
    foreach ($node in (Select-Xml -Xml $trx -Namespace $ns -XPath '//t:UnitTestResult')) {
        $key = $keyById[$node.Node.testId]
        if (-not $key) { continue }
        if (-not $results.ContainsKey($key)) { $results[$key] = [System.Collections.Generic.List[string]]::new() }
        $results[$key].Add($node.Node.outcome)
    }

    $problems = [System.Collections.Generic.List[string]]::new()
    foreach ($key in $sorted) {
        if (-not $results.ContainsKey($key)) { $problems.Add("no TRX result for $key") }
    }
    foreach ($key in $results.Keys) {
        if (-not $keys.Contains($key)) { $problems.Add("TRX test not in the $Tag inventory: $key") }
    }
    if ($problems.Count -gt 0) {
        $problems | Sort-Object { $_ } | ForEach-Object { [Console]::Error.WriteLine("inventory-v1-tests: $_") }
        exit 1
    }
}

if ($Format -eq 'Markdown') {
    if (-not $results) {
        [Console]::Error.WriteLine('inventory-v1-tests: -Format Markdown needs -TrxFile (the rows carry recorded results).')
        exit 1
    }
    foreach ($key in $sorted) {
        $outcomes = $results[$key]
        $outcome = if ($outcomes -contains 'Failed') { 'Failed' }
        elseif ($outcomes -contains 'NotExecuted') { 'Skipped' }
        else { 'Passed' }
        '| `{0}` | {1} | {2} |' -f $key, $outcomes.Count, $outcome
    }
}
else {
    $sorted
}
