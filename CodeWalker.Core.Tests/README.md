# CodeWalker.Core.Tests

Tests that file loading, saving, and XML export/import keep working through refactors.

## Tiers

- **Fixture tests** (`FixtureTests.cs`) use small hand-written files in `Fixtures/` and always run.
- **Conversion tests** (`MetaConversion/`) cover the low-level MetaTypes/PsoTypes helpers on in-memory
  data, and always run. `ConversionEquivalenceTests` compares them byte for byte against a frozen copy
  in `ReferenceConversions.cs`, so optimize them freely; don't edit the copy to get a test passing.
- **Game-data tests** (`GameFileTests.cs`, trait `Category=GameData`) read real files from a GTA V
  install. They're skipped unless a GTA path is configured, because game files can't be committed.

For each format MetaXml can export, the game-data tests take an evenly spread sample of files and check:

| Test | What it checks |
| --- | --- |
| `Export_succeeds` | The file loads and exports to XML. |
| `Xml_round_trip_is_stable` | export → import → export gives identical XML (and identical side files such as textures). |
| `Save_round_trip_is_stable` | load → `Save()` → load exports the same XML as the original. Only for formats with a `Save()`. |
| `Export_matches_baseline` | The export is identical to a known-good version's export of the same file. |

## Setup

Create `CodeWalker.Core.Tests/testsettings.local.json` (gitignored), or set the matching
`CODEWALKER_*` environment variables:

```jsonc
{
  "GtaPath": "F:/Games/Rockstar Games/Grand Theft Auto V Legacy", // CODEWALKER_GTA_PATH
  "GtaKey": "<the Key value from CodeWalker's user.config>",       // CODEWALKER_GTA_KEY (optional, faster startup)
  "SampleSize": 20,                                                // CODEWALKER_SAMPLE, 0 = every file
  "MaxFileMB": 0                                                   // CODEWALKER_MAX_FILE_MB, skip bigger files; 0 = no limit
}
```

## Running

```powershell
dotnet test --project CodeWalker.Core.Tests                     # everything
dotnet test --project CodeWalker.Core.Tests -- --filter-not-trait "Category=GameData"  # fixtures only

# Compare against a known-good version. Only regressions fail; failures the baseline
# already had are listed in the output instead.
./CodeWalker.Core.Tests/compare-versions.ps1                    # vs origin/master, as last fetched
./CodeWalker.Core.Tests/compare-versions.ps1 -Baseline HEAD     # uncommitted changes vs the last commit
```

To record a baseline, the script builds this project against the old revision's CodeWalker.Core with
`-p:BaselineHarness=true`, which compiles only the game-data harness (`GameFileTests.cs` and the files it needs,
listed in the .csproj). The other tests may use APIs an older Core doesn't have. Keep the harness compiling
against older Cores too: `BoundsEquivalence.cs` switches between SharpDX and System.Numerics on `CORE_NUMERICS`.

Snapshots end up in `.test-baselines/` (gitignored). Each format folder has a `results.tsv` and one
export per file, so you can diff a regression directly, for example
`git diff --no-index .test-baselines/7f3c22e-n20/ydr .test-baselines/current-n20/ydr`.
