$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ('ATC scan ' + [guid]::NewGuid().ToString('N'))
$priorFixture = $env:ATC_SCAN_FIXTURE_DIR
$utf8 = [Text.UTF8Encoding]::new($false)
$pwsh = (Get-Process -Id $PID).Path
$testScript = Join-Path $root 'scan-airports.ps1'
$trace = Join-Path $root 'calls.txt'
$output = Join-Path $root 'test scan.jsonl'
$work = $output + '.work'
$first = Join-Path $work 'facility-batch-00000.jsonl'
$second = Join-Path $work 'facility-batch-00001.jsonl'
$checkpoint = Join-Path $work 'checkpoint.json'

function Assert-Scan([bool]$Passed, [string]$Context) {
    if (-not $Passed) { throw "Scanner regression: $Context" }
}

function Invoke-Case {
    param([string]$Scenario, [string]$Mode, [int]$Expected, [string]$Calls, [int]$Retries = 0, [switch]$MainlandCandidates)
    [IO.File]::WriteAllText((Join-Path $root 'scenario.txt'), $Scenario, $utf8)
    [IO.File]::WriteAllText($trace, '', $utf8)
    $params = @('-NoProfile', '-NonInteractive', '-File', $testScript, '-NoAutoBuild',
        '-BridgePath', $fixture, '-BatchSize', '2', '-RetryCount', "$Retries",
        '-OutputPath', $output, $Mode)
    if ($MainlandCandidates) { $params += '-MainlandCandidates' } else { $params += '-SkipLedgerImport' }
    $console = & $pwsh @params 2>&1
    $code = $LASTEXITCODE
    $actual = [IO.File]::ReadAllLines($trace) -join ','
    if ($code -ne $Expected -or $actual -cne $Calls) {
        $console | Out-Host
        throw "$Scenario $Mode returned $code [$actual], expected $Expected [$Calls]"
    }
    Write-Host "PASS $Scenario $Mode exit=$code calls=[$actual]"
}

try {
    New-Item -ItemType Directory -Path $root | Out-Null
    $env:ATC_SCAN_FIXTURE_DIR = $root
    # Copy the real scanner without the local scenery scanner. No access to a user's packages.
    foreach ($name in @('scan-airports.ps1','airport-scan-state.ps1')) {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination $root
    }
    $bin = Join-Path $root 'bin'
    $project = Join-Path $PSScriptRoot 'tests/ScanFixture/ScanFixture.csproj'
    & dotnet build $project --nologo -c Release -o $bin
    if ($LASTEXITCODE -ne 0) { throw 'Cannot build scanner fixture.' }
    $fixture = Join-Path $bin 'ScanFixture'
    if ($IsWindows) { $fixture += '.exe' }
    # v4 salvage: failed batch is split down to singles; TSTA still exits
    # nonzero alone and is skipped, TSTB is salvaged into the evidence.
    Invoke-Case exit-error -Mode '-Reset' -Expected 2 -Calls 'inventory,TSTA,TSTA,TSTA,TSTB,TSTC'
    Assert-Scan (-not [IO.File]::Exists($first + '.ok.json')) 'nonzero exit was cached'
    Assert-Scan ([IO.File]::Exists($first + '.failed')) 'failed evidence not isolated'
    Assert-Scan (([IO.File]::ReadAllLines($first + '.skipped.txt') -join ',') -ceq 'TSTA|') 'exit-error airport not recorded as skipped'
    Assert-Scan ([IO.File]::ReadAllLines($output).Count -eq 8) 'salvaged evidence not merged into result'
    $progress = [IO.File]::ReadAllText($checkpoint) | ConvertFrom-Json
    Assert-Scan (($progress.completedBatchIndexes -join ',') -eq '1') 'wrong completed indexes'

    Invoke-Case ok '-Resume' 0 'inventory,TSTA'
    Assert-Scan ([IO.File]::ReadAllLines($output).Count -eq 10) 'missing or duplicated records'
    $original = (Get-FileHash -LiteralPath $output).Hash
    [IO.File]::WriteAllText($checkpoint, '{', $utf8)
    Invoke-Case reorder '-Resume' 0 'inventory'
    $progress = [IO.File]::ReadAllText($checkpoint) | ConvertFrom-Json
    Assert-Scan (($progress.completedBatchIndexes -join ',') -eq '0,1') 'checkpoint was not rebuilt'
    $originalFragment = [IO.File]::ReadAllText($first)
    $changedFragment = $originalFragment.Replace('Test TSTB', 'Other TSTB')
    Assert-Scan ($changedFragment -cne $originalFragment) 'corruption test did not modify the fixture'
    [IO.File]::WriteAllText($first, $changedFragment, $utf8)
    Invoke-Case ok '-Resume' 0 'inventory,TSTA'
    [IO.File]::Delete($second)
    Invoke-Case ok '-Resume' 0 'inventory,TSTC'
    [IO.File]::WriteAllText($second + '.ok.json', '{', $utf8)
    Invoke-Case ok '-Resume' 0 'inventory,TSTC'
    $oldReceipt = [IO.File]::ReadAllText($second + '.ok.json')
    Invoke-Case retry '-Reset' 0 'inventory,TSTA,TSTA,TSTC' 1
    [IO.File]::WriteAllText($second + '.ok.json', $oldReceipt, $utf8)
    Invoke-Case ok '-Resume' 0 'inventory,TSTC'
    Invoke-Case changed '-Resume' 1 'inventory'
    Invoke-Case lost-packet '-Resume' 1 'inventory'
    Assert-Scan ((Get-FileHash -LiteralPath $output).Hash -ceq $original) 'refused scan overwrote output'
    [IO.File]::AppendAllText((Join-Path $work 'inventory.jsonl'), ' ', $utf8)
    Invoke-Case ok '-Resume' 1 ''
    Invoke-Case duplicate '-Reset' 1 'inventory'
    # Salvage splits each failed batch: whole batch, then singles; the
    # failing airport is skipped, its batch-mate is salvaged.
    Invoke-Case truncated '-Reset' 2 'inventory,TSTA,TSTA,TSTA,TSTA,TSTB,TSTC' 1
    Invoke-Case mismatch '-Resume' 2 'inventory,TSTA,TSTA,TSTA,TSTB'
    Invoke-Case unreadable '-Resume' 2 'inventory,TSTA,TSTA,TSTA,TSTB'
    Invoke-Case ok '-Resume' 0 'inventory,TSTA'
    Assert-Scan ((Get-FileHash -LiteralPath $output).Hash -ceq $original) 'final merge is not reproducible'
    Invoke-Case poison '-Reset' 2 'inventory,TSTA,TSTA,TSTA,TSTB,TSTC'
    Assert-Scan (-not [IO.File]::Exists($first + '.ok.json')) 'salvaged batch was cached as complete'
    Assert-Scan (([IO.File]::ReadAllLines($first + '.skipped.txt') -join ',') -ceq 'TSTB|TS') 'skipped airport not recorded'
    Assert-Scan ([IO.File]::ReadAllText($output).Contains('TSTA')) 'salvaged airport missing from evidence'
    Assert-Scan (-not [IO.File]::ReadAllText($output).Contains('"kind":"airport","icao":"TSTB"')) 'skipped airport fabricated in evidence'
    # Import verification needs a complete scan; the poison evidence above
    # is incomplete and correctly stays pending, so rescan clean first.
    Invoke-Case ok '-Reset' 0 'inventory,TSTA,TSTC'
    $repo = Split-Path -Parent $PSScriptRoot
    $tool = Join-Path $repo 'tools/ChineseAiAtc.AirportMapping/ChineseAiAtc.AirportMapping.csproj'
    $catalog = Join-Path $repo 'tests/fixtures/airport-catalog.json'
    $ledger = Join-Path $root 'fixture-ledger.json'
    & dotnet run --project $tool --configuration Release -- apply --scan $output --catalog $catalog --ledger (Join-Path $root 'empty.json') --output $ledger
    Assert-Scan ($LASTEXITCODE -eq 0) 'full offline evidence could not be imported'
    $result = [IO.File]::ReadAllText($ledger) | ConvertFrom-Json
    $row = $result.airportMappings[0]
    Assert-Scan ($result.verifiedMatchCount -eq 1 -and $row.evidence.autoVerified -and $row.facility.icao -eq 'TSTA') 'localized fixture identity failed'
    Assert-Scan ($row.sceneStatus -eq 'not-verified' -and $row.geometry.aprons -eq 'unknown') 'fixture inferred missing scenery data'
    Invoke-Case mainland-ok '-Reset' 0 'inventory,ZBXX' -MainlandCandidates
    $candidateManifest = [IO.File]::ReadAllLines((Join-Path $work 'facility-batch-00000.txt'))
    Assert-Scan (($candidateManifest -join ',') -ceq 'ZBXX|ZB,ZSXX|ZS') 'non-candidates entered detailed batch'
    $scope = [IO.File]::ReadAllText((Join-Path $work 'candidate-scope.jsonl')) | ConvertFrom-Json
    Assert-Scan ($scope.scope -eq 'mainland-icao-prefix-candidates-v1' -and $scope.worldInventoryRecordCount -eq 5 -and $scope.candidateRequestCount -eq 2 -and -not $scope.coverageProven) 'scope proof or counts incorrect'
    Assert-Scan ([IO.File]::ReadAllLines($output).Count -eq 11) 'world inventory or scoped evidence not preserved'
    $candidateHash = (Get-FileHash -LiteralPath $output).Hash
    Invoke-Case mainland-ok '-Resume' 0 'inventory' -MainlandCandidates
    Assert-Scan ((Get-FileHash -LiteralPath $output).Hash -ceq $candidateHash) 'scoped resume changed evidence'
    Invoke-Case mainland-ok '-Resume' 1 ''
    Invoke-Case mainland-changed '-Resume' 1 'inventory' -MainlandCandidates
    Invoke-Case mainland-empty '-Reset' 1 'inventory' -MainlandCandidates
    Assert-Scan ((Get-FileHash -LiteralPath $output).Hash -ceq $candidateHash) 'empty scoped scan replaced evidence'
    Write-Host 'Scanner interruption, integrity, retry and recovery checks passed.'
} finally {
    $env:ATC_SCAN_FIXTURE_DIR = $priorFixture
    if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force }
}
