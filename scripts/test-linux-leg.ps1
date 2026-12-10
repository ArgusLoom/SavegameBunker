<#
.SYNOPSIS
    Local Linux leg: runs the portable test projects in the .NET SDK container and gates the result.

.DESCRIPTION
    Copies the working tree into a throwaway container (mcr.microsoft.com/dotnet/sdk:10.0 by default),
    runs `dotnet test` per project with a TRX logger, then runs scripts/check-test-skips.ps1 over the
    TRX files on the host. The repository is mounted read-only at /repo and the results folder at
    /results; the container works on a copy in /w (tar, excluding .git, .vs, bin, obj and TestResults), so
    the Windows and Linux legs never share bin/obj or TestResults and nothing is written into the tree.
    Exits non-zero when docker is missing, any test run fails, or the gate fails.

.PARAMETER ResultsDir
    Folder for the TRX files. Default TestResults/linux under the repository root, which git ignores. Only the *.trx files in it are
    deleted first, so a mistyped folder such as the repository root loses no source file.

.PARAMETER Projects
    Test projects to run, relative to the repository root. Default: tests/SavegameBunker.Acceptance, plus
    tests/SavegameBunker.Core.Tests when that folder exists.

.PARAMETER Filter
    Optional dotnet test --filter expression, passed through the TEST_FILTER environment variable so no
    quoting layer touches it.

.PARAMETER MinV2Results
    Passed to the gate. Default 1: a run that discovered no class ending _V2 fails. A Core.Tests-only run
    passes 0, because Core.Tests has no _V2 classes.

.PARAMETER Image
    The SDK image. Default mcr.microsoft.com/dotnet/sdk:10.0.

.EXAMPLE
    pwsh -NoProfile -File scripts/test-linux-leg.ps1
#>
param(
    [string]$ResultsDir,
    [string[]]$Projects,
    [string]$Filter,
    [int]$MinV2Results = 1,
    [string]$Image = 'mcr.microsoft.com/dotnet/sdk:10.0'
)

$ErrorActionPreference = 'Stop'

$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path

if (-not $PSBoundParameters.ContainsKey('Projects')) {
    $Projects = @('tests/SavegameBunker.Acceptance')
    if (Test-Path -LiteralPath (Join-Path $repo 'tests' 'SavegameBunker.Core.Tests') -PathType Container) {
        $Projects += 'tests/SavegameBunker.Core.Tests'
    }
}

if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
    Write-Host 'Linux leg: docker is not on PATH. Install Docker, or run this leg on a Linux CI runner.'
    exit 1
}

if (-not $ResultsDir) { $ResultsDir = Join-Path $repo 'TestResults' 'linux' }
$results = [IO.Path]::GetFullPath($ResultsDir, (Get-Location).Path)
if (Test-Path -LiteralPath $results) {
    # Stale TRX files would reach the gate; nothing else is removed (code review WR-08).
    Get-ChildItem -LiteralPath $results -Filter '*.trx' -File -Recurse -Force | Remove-Item -Force
} else {
    New-Item -ItemType Directory -Path $results | Out-Null
}

# Runs inside the container. $TEST_FILTER stays unexpanded here and is read by bash there.
$inner = @'
set -eu
mkdir /w
tar -C /repo --exclude=.git --exclude=.vs --exclude=bin --exclude=obj --exclude=TestResults -cf - . | tar -C /w -xf -
cd /w
rc=0
for p in "$@"; do
  name=$(basename "$p")
  if [ -n "${TEST_FILTER:-}" ]; then
    dotnet test "$p" -c Release --filter "$TEST_FILTER" --logger "trx;LogFileName=$name.trx" --results-directory /results || rc=1
  else
    dotnet test "$p" -c Release --logger "trx;LogFileName=$name.trx" --results-directory /results || rc=1
  fi
done
exit $rc
'@

$dockerArgs = @('run', '--rm', '-v', "${repo}:/repo:ro", '-v', "${results}:/results")
if ($Filter) { $dockerArgs += @('-e', "TEST_FILTER=$Filter") }
$dockerArgs += @($Image, 'bash', '-c', $inner, 'linux-leg') + $Projects

& docker @dockerArgs
if ($LASTEXITCODE -ne 0) {
    Write-Host "Linux leg: the container run failed (exit $LASTEXITCODE)."
    exit 1
}

& pwsh -NoProfile -File (Join-Path $PSScriptRoot 'check-test-skips.ps1') `
    -ResultsDir $results `
    -AllowanceFile (Join-Path $PSScriptRoot 'skip-allowance.json') `
    -MinV2Results $MinV2Results
if ($LASTEXITCODE -ne 0) { exit 1 }
