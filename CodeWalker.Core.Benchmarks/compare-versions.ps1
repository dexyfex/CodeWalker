<#
.SYNOPSIS
Benchmarks the current CodeWalker.Core against a baseline: startup and (optionally) file loads.

.DESCRIPTION
Baseline results are measured once and cached in .bench-results/<baseline>-*.json (gitignored), since
a given revision on the same machine gives the same results; pass -Refresh to measure it again (e.g.
after hardware or driver changes). Only the current working tree is measured on every run.

A baseline is built from a temporary git worktree (shared with the tests' compare-versions.ps1), or
from -BaselineDir, a folder with another copy of the repo, such as a snapshot of uncommitted work.

The GTA path comes from CODEWALKER_GTA_PATH or CodeWalker.Core.Tests/testsettings.local.json.

.EXAMPLE
./CodeWalker.Core.Benchmarks/compare-versions.ps1                          # startup vs the .NET Framework version
./CodeWalker.Core.Benchmarks/compare-versions.ps1 -Baseline 7c92002 -Files # also file loads, vs the .NET 8 port
./CodeWalker.Core.Benchmarks/compare-versions.ps1 -Files -Filter '*ytyp*'  # only some file benchmarks
./CodeWalker.Core.Benchmarks/compare-versions.ps1 -BaselineDir $env:TEMP\cw-before  # vs a copy of uncommitted work
#>
param(
    [string]$Baseline = "30873a2",
    [string]$BaselineDir,
    [int]$Runs = 3,
    [switch]$Files,
    [string]$Filter = "*",
    [switch]$Refresh
)
$ErrorActionPreference = "Stop"

$repo = git -C $PSScriptRoot rev-parse --show-toplevel
$out = Join-Path $repo ".bench-results"
New-Item $out -ItemType Directory -Force | Out-Null

if ($BaselineDir) {
    $worktree = (Resolve-Path $BaselineDir).Path
    $name = Split-Path $worktree -Leaf
} else {
    $name = git -C $repo rev-parse --short $Baseline
    $worktree = Join-Path ([IO.Path]::GetTempPath()) "codewalker-baseline-$name"
}

function Build-Benchmarks($root, $label) {
    # Benchmark (and test settings) code always comes from this checkout.
    if ($root -ne $repo) {
        foreach ($dir in "CodeWalker.Core.Tests", "CodeWalker.Core.Benchmarks") {
            robocopy (Join-Path $repo $dir) (Join-Path $root $dir) /MIR /XD bin obj BenchmarkDotNet.Artifacts /NFL /NDL /NJH /NJS | Out-Null
        }
        Copy-Item (Join-Path $repo "global.json") $root -Force
    }
    Write-Host "Building $label..."
    $project = Join-Path $root "CodeWalker.Core.Benchmarks"
    dotnet build $project -c Release -nologo -v quiet | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Build of $label failed; run 'dotnet build $project -c Release' to see why." }
    return Join-Path $project "bin/Release/net11.0/CodeWalker.Core.Benchmarks.dll"
}

function Invoke-Benchmarks($exe, $label, $runs, $startupJson, $filesJson) {
    Remove-Item $startupJson -ErrorAction SilentlyContinue
    Write-Host "Warm-up run of $label..."
    dotnet $exe startup --runs 1 | Out-Null
    Write-Host "Startup: $runs runs of $label..."
    dotnet $exe startup --runs $runs --out $startupJson | Out-Null
    if ($filesJson) {
        Write-Host "File benchmarks for $label..."
        # BenchmarkDotNet writes its artifacts to the working directory.
        Push-Location (New-Item (Join-Path $out $label) -ItemType Directory -Force)
        dotnet $exe files --out $filesJson --filter $Filter
        Pop-Location
    }
}

$baseStartup = Join-Path $out "$name-startup.json"
$baseFiles = Join-Path $out "$name-files.json"
$needStartup = $Refresh -or -not (Test-Path $baseStartup)
$needFiles = $Files -and ($Refresh -or -not (Test-Path $baseFiles))
if ($needStartup -or $needFiles) {
    if (-not $BaselineDir -and -not (Test-Path $worktree)) {
        git -C $repo worktree add --detach $worktree $name | Out-Host
    }
    $baseExe = Build-Benchmarks $worktree $name
    if ($needStartup) {
        # A baseline is measured once, so give it a few more runs than the current tree gets.
        Invoke-Benchmarks $baseExe $name ([Math]::Max($Runs, 5)) $baseStartup ($(if ($needFiles) { $baseFiles }))
    } elseif ($needFiles) {
        Push-Location (New-Item (Join-Path $out $name) -ItemType Directory -Force)
        dotnet $baseExe files --out $baseFiles --filter $Filter
        Pop-Location
    }
} else {
    Write-Host "Using cached results for $name (pass -Refresh to measure it again)."
}

$exe = Build-Benchmarks $repo "current"
$curStartup = Join-Path $out "current-startup.json"
$curFiles = Join-Path $out "current-files.json"
Invoke-Benchmarks $exe "current" $Runs $curStartup ($(if ($Files) { $curFiles }))

Write-Host "`nStartup, median: $name vs current`n"
dotnet $exe compare $baseStartup $curStartup
if ($Files) {
    Write-Host "`nFile loads, median: $name vs current`n"
    dotnet $exe compare $baseFiles $curFiles
}
