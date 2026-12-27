<#
.SYNOPSIS
Tests the current CodeWalker.Core against a known-good git revision, using real game files.

.DESCRIPTION
Checks out the baseline revision in a temporary git worktree, runs these tests against its
CodeWalker.Core to record a snapshot of every sampled file's export, then runs the tests
against the current working tree, comparing with that snapshot. Only regressions fail:
files that already failed in the baseline are listed in the test output but not counted.

Baseline snapshots are cached in .test-baselines/ (gitignored); pass -Refresh to rebuild.
The GTA path comes from CODEWALKER_GTA_PATH or CodeWalker.Core.Tests/testsettings.local.json.

.EXAMPLE
./CodeWalker.Core.Tests/compare-versions.ps1                    # against origin/master, as last fetched
./CodeWalker.Core.Tests/compare-versions.ps1 -Baseline HEAD     # uncommitted changes against the last commit
#>
param(
    [string]$Baseline = "origin/master",
    [int]$SampleSize = 20,
    [switch]$Refresh
)
$ErrorActionPreference = "Stop"

$repo = git -C $PSScriptRoot rev-parse --show-toplevel
$sha = git -C $repo rev-parse --short $Baseline

# Legacy and Enhanced installs have different files, so keep their snapshots apart (the tests check this too).
$gtaPath = $env:CODEWALKER_GTA_PATH
if (-not $gtaPath) {
    $settingsFile = Join-Path $PSScriptRoot "testsettings.local.json"
    if ((Test-Path $settingsFile) -and ((Get-Content $settingsFile -Raw) -match '"GtaPath"\s*:\s*"([^"]*)"')) {
        $gtaPath = $Matches[1]
    }
}
$edition = if ($gtaPath -and (Test-Path (Join-Path $gtaPath "GTA5_Enhanced.exe"))) { "-enhanced" } else { "" }
$baselineDir = Join-Path $repo ".test-baselines/$sha-n$SampleSize$edition"
$currentDir = Join-Path $repo ".test-baselines/current-n$SampleSize$edition"
# These variables would otherwise stay set in the calling session, and point later 'dotnet test' runs there.
$savedEnv = @{}
foreach ($name in "CODEWALKER_SAMPLE", "CODEWALKER_SNAPSHOT_DIR", "CODEWALKER_BASELINE_DIR") {
    $savedEnv[$name] = [Environment]::GetEnvironmentVariable($name)
}
try {
    $env:CODEWALKER_SAMPLE = $SampleSize

    if ($Refresh -or -not (Test-Path (Join-Path $baselineDir ".complete"))) {
        $worktree = Join-Path ([IO.Path]::GetTempPath()) "codewalker-baseline-$sha"
        if (-not (Test-Path $worktree)) {
            git -C $repo worktree add --detach $worktree $sha | Out-Host
        }
        # Run this checkout's tests (and SDK settings) against the baseline's CodeWalker.Core.
        robocopy (Join-Path $repo "CodeWalker.Core.Tests") (Join-Path $worktree "CodeWalker.Core.Tests") /MIR /XD bin obj /NFL /NDL /NJH /NJS | Out-Null
        Copy-Item (Join-Path $repo "global.json") $worktree -Force

        Write-Host "Recording baseline snapshot from $sha..."
        Remove-Item $baselineDir -Recurse -Force -ErrorAction SilentlyContinue
        $env:CODEWALKER_SNAPSHOT_DIR = $baselineDir
        Remove-Item Env:CODEWALKER_BASELINE_DIR -ErrorAction SilentlyContinue
        # Test failures here are expected: they are what the baseline already got wrong.
        # BaselineHarness builds only the game-data tests, which are all the snapshot needs (see the .csproj).
        dotnet test --project (Join-Path $worktree "CodeWalker.Core.Tests") -p:BaselineHarness=true | Out-Null
        if (-not (Test-Path (Join-Path $baselineDir "ymap/results.tsv"))) {
            throw "Baseline run produced no snapshot; run 'dotnet test' in $worktree to see why."
        }
        New-Item (Join-Path $baselineDir ".complete") -ItemType File | Out-Null
    }

    Write-Host "Testing current working tree against $sha..."
    Remove-Item $currentDir -Recurse -Force -ErrorAction SilentlyContinue
    $env:CODEWALKER_SNAPSHOT_DIR = $currentDir
    $env:CODEWALKER_BASELINE_DIR = $baselineDir
    # Only the tests the baseline ran too: others load strings (e.g. street names) that change what exports print.
    dotnet test --project (Join-Path $repo "CodeWalker.Core.Tests") -- --filter-class "CodeWalker.Core.Tests.GameFileTests"
    $exitCode = $LASTEXITCODE
}
finally {
    foreach ($name in $savedEnv.Keys) {
        [Environment]::SetEnvironmentVariable($name, $savedEnv[$name])
    }
}
exit $exitCode
