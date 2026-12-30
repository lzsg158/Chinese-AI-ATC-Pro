[CmdletBinding()]
param(
    [string]$BridgePath = (Join-Path $PSScriptRoot 'out\ChineseAiAtcBridge.exe'),
    [string]$OutputPath = (Join-Path $PSScriptRoot 'out\msfs-airport-scan.jsonl'),
    [int]$BatchSize = 100,
    [int]$RetryCount = 1,
    [switch]$Resume,
    [switch]$Reset,
    [switch]$SkipLedgerImport,
    [switch]$MainlandCandidates,
    [switch]$ExpandedCandidates,
    [switch]$NoAutoBuild,
    [string]$SdkRoot = $env:MSFS2024_SDK,
    [string]$DotNetPath = 'dotnet'
)

$ErrorActionPreference = 'Stop'
if ($MainlandCandidates -and $ExpandedCandidates) { throw 'MainlandCandidates 与 ExpandedCandidates 不能同时使用。' }
$scanScope = if ($ExpandedCandidates) { 'china-expanded-candidates-v2' } elseif ($MainlandCandidates) { 'mainland-icao-prefix-candidates-v1' } else { 'world' }
$candidateScope = $MainlandCandidates -or $ExpandedCandidates
if ($candidateScope) {
    # A candidate scan has deliberately incomplete world facility coverage.
    # Never offer it to the existing full-world mapping ledger importer.
    $SkipLedgerImport = $true
    if (-not $PSBoundParameters.ContainsKey('OutputPath')) {
        $OutputPath = Join-Path $PSScriptRoot $(if ($ExpandedCandidates) { 'out\msfs-airport-expanded-candidates.jsonl' } else { 'out\msfs-airport-mainland-candidates.jsonl' })
    }
}
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$RepositoryRoot = Split-Path -Parent $PSScriptRoot
$BridgePath = [IO.Path]::GetFullPath($BridgePath)
$OutputPath = [IO.Path]::GetFullPath($OutputPath)
$OutputDirectory = Split-Path -Parent $OutputPath
$WorkDirectory = $OutputPath + '.work'
$InventoryPath = Join-Path $WorkDirectory 'inventory.jsonl'
$SnapshotPath = Join-Path $WorkDirectory 'snapshot.json'
$CheckpointPath = Join-Path $WorkDirectory 'checkpoint.json'

. (Join-Path $PSScriptRoot 'airport-scan-state.ps1')

function Read-JsonLines {
    param([string[]]$Lines)
    $items = New-Object System.Collections.Generic.List[object]
    foreach ($line in $Lines) {
        if ([string]::IsNullOrWhiteSpace($line)) { continue }
        $items.Add(($line | ConvertFrom-Json -ErrorAction Stop))
    }
    return ,$items.ToArray()
}

function ConvertTo-ArgumentLine {
    param([string[]]$Arguments)
    $quoted = foreach ($argument in $Arguments) {
        $value = [string]$argument
        if ($value -match '[\s"]') {
            '"' + $value.Replace('"', '\"') + '"'
        }
        else {
            $value
        }
    }
    return ($quoted -join ' ')
}

function Invoke-CapturedProcess {
    param(
        [string]$FilePath,
        [string[]]$Arguments,
        [string]$Tag
    )
    $stdoutPath = Join-Path $WorkDirectory ($Tag + '.stdout.tmp')
    $stderrPath = Join-Path $WorkDirectory ($Tag + '.stderr.tmp')
    Remove-Item -LiteralPath $stdoutPath, $stderrPath -Force -ErrorAction SilentlyContinue
    $argumentLine = ConvertTo-ArgumentLine -Arguments $Arguments
    $process = Start-Process -FilePath $FilePath -ArgumentList $argumentLine -Wait -PassThru -NoNewWindow -RedirectStandardOutput $stdoutPath -RedirectStandardError $stderrPath
    $stdout = if (Test-Path -LiteralPath $stdoutPath) { [IO.File]::ReadAllLines($stdoutPath, [Text.Encoding]::UTF8) } else { [string[]]@() }
    $stderr = if (Test-Path -LiteralPath $stderrPath) { [IO.File]::ReadAllText($stderrPath, [Text.Encoding]::UTF8) } else { '' }
    return [pscustomobject]@{
        ExitCode = $process.ExitCode
        Lines = [string[]]$stdout
        StdErr = $stderr
    }
}

function Get-InventoryState {
    param([string[]]$Lines, [int]$ExitCode)
    try {
        $objects = Read-JsonLines -Lines $Lines
    }
    catch {
        return [pscustomobject]@{ Complete = $false; Rows = @(); Result = $null; Reason = 'stdout_contains_invalid_json' }
    }
    $rows = @($objects | Where-Object { $_.type -eq 'airportInventory' })
    $results = @($objects | Where-Object { $_.type -eq 'airportInventoryResult' })
    if ($results.Count -ne 1) {
        return [pscustomobject]@{ Complete = $false; Rows = $rows; Result = $null; Reason = 'inventory_result_missing_or_duplicated' }
    }
    $result = $results[0]
    foreach ($field in @('reportedRows','validRows','invalidRows','rejectedPackets')) {
        if (-not (Test-ScanCount $result.$field)) { throw "Invalid inventory counter: $field" }
    }
    if ($null -ne $result.expectedPackets -or $null -ne $result.receivedPackets) {
        if (-not (Test-ScanCount $result.expectedPackets) -or $result.expectedPackets -lt 1 -or
            $result.receivedPackets -ne $result.expectedPackets) { throw 'Incomplete inventory packets.' }
    }
    if (@($objects | Where-Object { $_.type -cnotin @('connection','airportInventory','airportInventoryResult') }).Count) {
        throw 'Unexpected inventory record type.'
    }
    $complete = $ExitCode -eq 0 -and $result.status -eq 'complete' -and $rows.Count -gt 0 -and [int]$result.reportedRows -eq $rows.Count -and [int]$result.validRows -eq $rows.Count -and [int]$result.invalidRows -eq 0 -and [int]$result.rejectedPackets -eq 0
    return [pscustomobject]@{
        Complete = $complete
        Rows = $rows
        Result = $result
        Reason = if ($complete) { 'complete' } else { [string]$result.reason }
    }
}

function Get-ScanRequestRows {
    param([object[]]$Rows)
    if ($ExpandedCandidates) {
        $selected = @(Get-ExpandedCandidateRows $Rows)
        if ($selected.Count -eq 0) { throw '没有符合扩大候选范围的机场；不会生成空的成功扫描。' }
        return $selected
    }
    if ($MainlandCandidates) {
        $selected = @(Get-MainlandCandidateRows $Rows)
        if ($selected.Count -eq 0) { throw '没有符合大陆候选前缀的机场；不会生成空的成功扫描。' }
        return $selected
    }
    return $Rows
}

function Invoke-BatchSalvage {
    # A failed batch may contain one airport that crashes the Bridge.
    # Split recursively (halves down to singles), keep every salvaged
    # result, and record singles that still fail as skipped. Never
    # fabricate a result for a skipped airport.
    param([object[]]$RequestsForSalvage, [string]$TagPrefix)
    $lines = New-Object System.Collections.Generic.List[string]
    $skipped = New-Object System.Collections.Generic.List[string]
    $manifestPath = Join-Path $WorkDirectory ($TagPrefix + '.txt')
    Write-JsonLines -Path $manifestPath -Lines @($RequestsForSalvage | ForEach-Object { $_.Key })
    try {
        $run = Invoke-CapturedProcess -FilePath $BridgePath -Arguments @('--airport-facility-batch', $manifestPath) -Tag $TagPrefix
    } catch {
        $run = [pscustomobject]@{ Lines = @(); ExitCode = -1; StdErr = $_.Exception.Message }
    }
    if (Test-BatchComplete -Lines $run.Lines -ExitCode $run.ExitCode -ExpectedRequests $RequestsForSalvage) {
        foreach ($line in $run.Lines) { $lines.Add($line) }
        return [pscustomobject]@{ Lines = [string[]]$lines.ToArray(); Skipped = [string[]]@() }
    }
    if ($RequestsForSalvage.Count -le 1) {
        foreach ($request in $RequestsForSalvage) { $skipped.Add($request.Key) }
        return [pscustomobject]@{ Lines = [string[]]@(); Skipped = [string[]]$skipped.ToArray() }
    }
    $mid = [int][Math]::Floor($RequestsForSalvage.Count / 2)
    $left = @($RequestsForSalvage[0..($mid - 1)])
    $right = @($RequestsForSalvage[$mid..($RequestsForSalvage.Count - 1)])
    foreach ($part in @(
        (Invoke-BatchSalvage -RequestsForSalvage $left -TagPrefix ($TagPrefix + 'a')),
        (Invoke-BatchSalvage -RequestsForSalvage $right -TagPrefix ($TagPrefix + 'b')))) {
        foreach ($line in $part.Lines) { $lines.Add($line) }
        foreach ($key in $part.Skipped) { $skipped.Add($key) }
    }
    return [pscustomobject]@{ Lines = [string[]]$lines.ToArray(); Skipped = [string[]]$skipped.ToArray() }
}

function Get-NormalizedKey {
    param([object]$Record)
    $icao = ([string]$Record.icao).Trim().ToUpperInvariant()
    $region = ([string]$Record.region).Trim().ToUpperInvariant()
    return "$icao|$region"
}

if ($Resume -and $Reset) { throw 'Resume 与 Reset 不能同时使用。' }
if ($BatchSize -lt 1 -or $BatchSize -gt 500) { throw 'BatchSize 必须在 1 到 500 之间。' }
if ($RetryCount -lt 0 -or $RetryCount -gt 3) { throw 'RetryCount 必须在 0 到 3 之间。' }
if (-not (Test-Path -LiteralPath $BridgePath -PathType Leaf)) {
    if (-not $NoAutoBuild) {
        $buildScriptPath = Join-Path $PSScriptRoot 'build.ps1'
        if (-not (Test-Path -LiteralPath $buildScriptPath -PathType Leaf)) {
            throw "找不到 SimConnect Bridge，也找不到构建脚本：$buildScriptPath。"
        }
        Write-Host '未发现已编译的 Bridge，尝试使用本机官方 MSFS 2024 SDK 自动编译……'
        $buildArguments = @{ OutDir = (Split-Path -Parent $BridgePath) }
        if (-not [string]::IsNullOrWhiteSpace($SdkRoot)) {
            $buildArguments.SdkRoot = $SdkRoot
        }
        try {
            & $buildScriptPath @buildArguments | Out-Null
        }
        catch {
            throw "SimConnect Bridge 自动编译失败。请在 Visual Studio 2022 x64 Native Tools PowerShell 中运行，并确认已安装 MSFS 2024 SDK。详细信息：$($_.Exception.Message)"
        }
    }
    if (-not (Test-Path -LiteralPath $BridgePath -PathType Leaf)) {
        throw "找不到 SimConnect Bridge：$BridgePath。请安装 MSFS 2024 官方 SDK，并从 Visual Studio 2022 x64 Native Tools PowerShell 运行 sdk\scan-airports.ps1；也可先单独运行 sdk\build.ps1。"
    }
}

New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$bridgeDigest = Get-ScanHash $BridgePath
$scanLock = [IO.File]::Open(($OutputPath + '.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
try {
if ($Reset -and (Test-Path -LiteralPath $WorkDirectory)) { Remove-Item -LiteralPath $WorkDirectory -Recurse -Force }
if ((Test-Path -LiteralPath $WorkDirectory) -and -not $Resume) {
    throw "工作目录已存在：$WorkDirectory。若继续上次扫描请使用 -Resume；若重新扫描请使用 -Reset。"
}
if ($Resume -and -not (Test-Path -LiteralPath $InventoryPath -PathType Leaf)) {
    throw "找不到可恢复的机场清单：$InventoryPath。请移除 -Resume 并重新扫描。"
}
New-Item -ItemType Directory -Path $WorkDirectory -Force | Out-Null

if ($Resume) {
    try {
        $snapshot = [IO.File]::ReadAllText($SnapshotPath, $Utf8NoBom) | ConvertFrom-Json
        if ($snapshot -isnot [pscustomobject] -or $snapshot.version -ne 2 -or $snapshot.scanId -cnotmatch '^[0-9a-f]{32}$' -or
            $snapshot.bridgeSha256 -cne $bridgeDigest -or $snapshot.inventoryStatus -cne 'complete' -or
            -not (Test-ScanCount $snapshot.bridgeExitCode) -or $snapshot.bridgeExitCode -ne 0 -or $snapshot.inventorySha256 -cne (Get-ScanHash $InventoryPath)) {
            throw 'Invalid snapshot, changed bridge, or inventory hash mismatch.'
        }
        $inventoryLines = [IO.File]::ReadAllLines($InventoryPath, $Utf8NoBom)
        $inventoryState = Get-InventoryState -Lines $inventoryLines -ExitCode 0
        $savedScope = if ($null -eq $snapshot.scope) { 'world' } else { $snapshot.scope }
        if ($savedScope -cne $scanScope) { throw 'Scan scope changed.' }
        if (-not $inventoryState.Complete -or $inventoryState.Rows.Count -ne $snapshot.inventoryRecordCount) {
            throw 'Invalid inventory.'
        }
        $selectedRows = @(Get-ScanRequestRows $inventoryState.Rows)
        if ($candidateScope -and $selectedRows.Count -ne $snapshot.requestRecordCount) { throw 'Invalid candidate count.' }
        if ($snapshot.fingerprint -cne (Get-InventoryFingerprint $selectedRows)) { throw 'Invalid inventory fingerprint.' }
    } catch {
        throw "无法验证旧扫描快照。请保留原始证据并用 -Reset 重新扫描。$($_.Exception.Message)"
    }
    if ($snapshot.batchSize -ne $BatchSize) { throw "恢复时必须使用原 BatchSize=$($snapshot.batchSize)。" }
    Write-Host '正在复核当前模拟器的机场清单……'
    $probe = Invoke-CapturedProcess -FilePath $BridgePath -Arguments @('--airport-inventory') -Tag 'resume-check'
    $live = Get-InventoryState -Lines $probe.Lines -ExitCode $probe.ExitCode
    if (-not $live.Complete) { throw '当前清单不完整，已暂停恢复。连接正常后可重新使用 -Resume。' }
    if ((Get-InventoryFingerprint @(Get-ScanRequestRows $live.Rows)) -cne $snapshot.fingerprint) {
        throw '模拟器机场清单已改变，拒绝混合旧批次。请使用 -Reset 重新扫描。'
    }
    $live = $null
    $probe = $null
    Write-Host "恢复扫描：$($inventoryState.Rows.Count) 条机场清单记录。"
} else {
    Write-Host '正在请求 MSFS 2024 世界范围机场清单……'
    $inventoryRun = Invoke-CapturedProcess -FilePath $BridgePath -Arguments @('--airport-inventory') -Tag 'inventory'
    $inventoryLines = $inventoryRun.Lines
    Write-JsonLines -Path $InventoryPath -Lines $inventoryLines
    $inventoryState = Get-InventoryState -Lines $inventoryLines -ExitCode $inventoryRun.ExitCode
    if (-not $inventoryState.Complete) {
        throw "全量清单未通过验证：$($inventoryState.Reason)。本次原始输出仅保存在工作目录，未更新正式结果。请使用 -Reset 重试。"
    }
    $selectedRows = @(Get-ScanRequestRows $inventoryState.Rows)
    $snapshot = [pscustomobject]@{
        version = 2
        scope = $scanScope
        requestRecordCount = $selectedRows.Count
        scanId = [guid]::NewGuid().ToString('N')
        bridgeSha256 = $bridgeDigest
        inventorySha256 = Get-ScanHash $InventoryPath
        fingerprint = Get-InventoryFingerprint $selectedRows
        inventoryRecordCount = $inventoryState.Rows.Count
        batchSize = $BatchSize
        capturedAtUtc = [DateTimeOffset]::UtcNow.ToString('o')
        bridgeExitCode = $inventoryRun.ExitCode
        inventoryStatus = $inventoryState.Result.status
    }
    Write-ScanState $SnapshotPath $snapshot
    Write-Host "全量机场清单完整：$($inventoryState.Rows.Count) 条记录。"
}

$inventoryRows = @($selectedRows | Sort-Object packetIndex, rowIndex)
$requests = New-Object System.Collections.Generic.List[object]
if ($MainlandCandidates) {
    Write-Host "大陆候选：$($inventoryRows.Count) / 世界清单 $($inventoryState.Rows.Count) 条。仅筛选实际 ICAO/Region 前缀，非国别或覆盖证明。"
    Write-Host '仅扫描候选机场的设施；账本自动导入与地景包盘点关闭。'
}
if ($ExpandedCandidates) {
    Write-Host "扩大候选：$($inventoryRows.Count) / 世界清单 $($inventoryState.Rows.Count) 条。全部 Z 字头加全国地理范围，非国别或覆盖证明。"
    Write-Host '仅扫描候选机场的设施；账本自动导入关闭，地景包盘点开启。'
}
foreach ($row in $inventoryRows) {
    $requests.Add([pscustomobject]@{
        Icao = ([string]$row.icao).Trim().ToUpperInvariant()
        Region = ([string]$row.region).Trim().ToUpperInvariant()
        Key = Get-NormalizedKey $row
    })
}

$completedBatches = New-Object System.Collections.Generic.List[int]
$batchCount = [int][Math]::Ceiling($requests.Count / [double]$BatchSize)
$digests = [ordered]@{}
$digests[$InventoryPath] = $snapshot.inventorySha256
if ($candidateScope) {
    $scopePath = Join-Path $WorkDirectory 'candidate-scope.jsonl'
    Write-ScanState $scopePath ([ordered]@{
        type = 'airportInventoryScope'
        scope = $scanScope
        worldInventorySha256 = $snapshot.inventorySha256
        worldInventoryRecordCount = $snapshot.inventoryRecordCount
        candidateRequestCount = $requests.Count
        coverageProven = $false
    })
    $digests[$scopePath] = Get-ScanHash $scopePath
}
for ($batchIndex = 0; $batchIndex -lt $batchCount; $batchIndex++) {
        $offset = $batchIndex * $BatchSize
        $count = [Math]::Min($BatchSize, $requests.Count - $offset)
        $batchRequests = $requests.GetRange($offset, $count).ToArray()
        $fragmentPath = Join-Path $WorkDirectory ('facility-batch-{0:D5}.jsonl' -f $batchIndex)
        $manifestPath = Join-Path $WorkDirectory ('facility-batch-{0:D5}.txt' -f $batchIndex)
        $receiptPath = $fragmentPath + '.ok.json'

        if ($Resume) {
            $saved = Test-SavedBatch $fragmentPath $manifestPath $batchRequests $batchIndex $snapshot
            if ($saved) {
                $digests[$fragmentPath] = $saved.fragmentSha256
                $completedBatches.Add($batchIndex)
                Write-Host ("[{0}/{1}] 证据一致，复用批次。" -f ($batchIndex + 1), $batchCount)
                continue
            }
        }
        [IO.File]::Delete($receiptPath)
        Write-JsonLines -Path $manifestPath -Lines @($batchRequests | ForEach-Object { $_.Key })
        $manifestDigest = Get-ScanHash $manifestPath
        $batchComplete = $false
        $lastRun = $null
        for ($attempt = 0; $attempt -le $RetryCount; $attempt++) {
            Write-Progress -Activity 'MSFS 全国机场设施扫描' -Status ("批次 {0}/{1}，{2} 个机场，尝试 {3}/{4}" -f ($batchIndex + 1), $batchCount, $count, ($attempt + 1), ($RetryCount + 1)) -PercentComplete ([int](100 * $batchIndex / [Math]::Max(1, $batchCount)))
            try {
                $lastRun = Invoke-CapturedProcess -FilePath $BridgePath -Arguments @('--airport-facility-batch', $manifestPath) -Tag ('batch-{0:D5}-{1}' -f $batchIndex, $attempt)
            } catch {
                $lastRun = [pscustomobject]@{ Lines = @(); ExitCode = -1; StdErr = $_.Exception.Message }
            }
            $batchComplete = Test-BatchComplete -Lines $lastRun.Lines -ExitCode $lastRun.ExitCode -ExpectedRequests $batchRequests
            if ($batchComplete) { break }
            if ($attempt -lt $RetryCount) {
                Write-Warning "批次 $($batchIndex + 1) 未完整结束，将重试整个批次。"
                Start-Sleep -Seconds 1
            }
        }

        if ($batchComplete) {
            if ((Get-ScanHash $manifestPath) -cne $manifestDigest) { throw '批次请求在执行时被修改。' }
            Write-JsonLines -Path $fragmentPath -Lines $lastRun.Lines
            $receipt = [ordered]@{
                version = 1
                scanId = $snapshot.scanId
                inventorySha256 = $snapshot.inventorySha256
                bridgeSha256 = $snapshot.bridgeSha256
                batchIndex = $batchIndex
                count = $count
                exitCode = $lastRun.ExitCode
                manifestSha256 = $manifestDigest
                fragmentSha256 = Get-ScanHash $fragmentPath
            }
            Write-ScanState $receiptPath $receipt
            $digests[$fragmentPath] = $receipt.fragmentSha256
            $completedBatches.Add($batchIndex)
            Write-Host ("[{0}/{1}] 完成：{2} 个机场。" -f ($batchIndex + 1), $batchCount, $count)
        } else {
            Write-JsonLines -Path ($fragmentPath + '.failed') -Lines @($lastRun.Lines)
            # Salvage: split the failed batch down to singles so one
            # crashing airport no longer discards the whole batch.
            # Salvaged lines join the evidence; skipped singles are
            # recorded and the batch stays incomplete (not cached,
            # scope remains unproven) until a clean rescan.
            $salvage = Invoke-BatchSalvage -RequestsForSalvage $batchRequests -TagPrefix ('batch-{0:D5}-salvage' -f $batchIndex)
            if ($salvage.Lines.Count -gt 0) {
                Write-JsonLines -Path $fragmentPath -Lines $salvage.Lines
                $digests[$fragmentPath] = Get-ScanHash $fragmentPath
            }
            Write-JsonLines -Path ($fragmentPath + '.skipped.txt') -Lines @($salvage.Skipped)
            Write-ScanState ($fragmentPath + '.error.json') ([ordered]@{
                scanId = $snapshot.scanId
                exitCode = $lastRun.ExitCode
                attempts = $RetryCount + 1
                stderr = $lastRun.StdErr
                salvagedLineCount = $salvage.Lines.Count
                skippedKeys = @($salvage.Skipped)
            })
            Write-Warning "批次 $($batchIndex + 1) 失败，已拆小补扫：跳过 $($salvage.Skipped.Count) 个机场，其余结果保留。跳过清单见 $($fragmentPath).skipped.txt。"
        }
        Write-ScanCheckpoint $snapshot $completedBatches $requests.Count $batchCount
}
Write-Progress -Activity 'MSFS 全国机场设施扫描' -Completed
Write-ScanCheckpoint $snapshot $completedBatches $requests.Count $batchCount
if ((Get-ScanHash $BridgePath) -cne $bridgeDigest) { throw 'Bridge 在扫描期间已改变，必须使用 -Reset。' }
Merge-ScanEvidence $OutputPath $digests

$sceneryInventoryPath = Join-Path $OutputDirectory 'msfs-scenery-package-inventory.json'
$sceneryMarkdownPath = Join-Path $OutputDirectory 'msfs-scenery-package-inventory.md'
$sceneryScannerPath = Join-Path $PSScriptRoot 'scan-scenery-packages.ps1'
$sceneryScanStatus = 'unavailable'
if ($MainlandCandidates) {
    $sceneryScanStatus = 'not-requested-candidate-scope'
} elseif (Test-Path -LiteralPath $sceneryScannerPath -PathType Leaf) {
    try {
        Write-Host '正在盘点 MSFS 2024 已安装的官方/社区机场与地景包……'
        $sceneryScanResult = & $sceneryScannerPath -OutputPath $sceneryInventoryPath -MarkdownPath $sceneryMarkdownPath
        if ($null -ne $sceneryScanResult) {
            $sceneryScanStatus = [string]$sceneryScanResult.Status
        }
        if ($sceneryScanStatus -eq 'complete') {
            Write-Host "  地景包目录：$($sceneryScanResult.PackageCount)"
            Write-Host "  机场 ICAO 候选包：$($sceneryScanResult.AirportPackageCandidateCount)"
        }
        else {
            Write-Warning "地景包清单状态为 $sceneryScanStatus，请查看盘点报告。设施扫描继续，视觉地景保持未核验。"
        }
    }
    catch {
        Write-Warning "本机地景包盘点失败，设施扫描会继续：$($_.Exception.Message)"
    }
}
else {
    Write-Warning "找不到地景包盘点脚本：$sceneryScannerPath"
}

$completeBatchCount = $completedBatches.Count
Write-Host ''
Write-Host '机场扫描汇总'
Write-Host "  世界清单记录：$($inventoryState.Rows.Count)"
if ($MainlandCandidates) { Write-Host '  范围：大陆候选设施（未证明完整大陆覆盖，未更新账本）' }
if ($ExpandedCandidates) { Write-Host '  范围：扩大候选设施（全部Z字头+全国地理范围，未证明完整覆盖，未更新账本）' }
Write-Host "  唯一 ICAO+Region 请求：$($requests.Count)"
Write-Host "  完整批次：$completeBatchCount / $batchCount"
Write-Host "  JSONL 证据：$OutputPath"
if (-not $MainlandCandidates) {
    Write-Host "  地景包清单：$sceneryInventoryPath"
    Write-Host "  地景包报告：$sceneryMarkdownPath"
}
Write-Host "  地景包扫描状态：$sceneryScanStatus"

$importExitCode = 0
if (-not $SkipLedgerImport) {
    $toolProject = Join-Path $RepositoryRoot 'tools\ChineseAiAtc.AirportMapping\ChineseAiAtc.AirportMapping.csproj'
    $catalogPath = Join-Path $RepositoryRoot 'data\airport-catalog.json'
    $ledgerPath = Join-Path $RepositoryRoot 'data\msfs-airport-mapping.json'
    $generatedLedgerPath = Join-Path $OutputDirectory 'msfs-airport-mapping.generated.json'
    if (-not (Get-Command $DotNetPath -ErrorAction SilentlyContinue)) {
        throw "找不到 .NET SDK 命令：$DotNetPath。可安装 .NET 8 SDK，或使用 -SkipLedgerImport 仅生成 JSONL。"
    }
    Write-Host '正在将扫描证据导入 270 条机场映射账本……'
    $dotnetArguments = @('run', '--project', $toolProject, '--configuration', 'Release', '--', 'apply', '--scan', $OutputPath, '--catalog', $catalogPath, '--ledger', $ledgerPath, '--output', $generatedLedgerPath)
    $importRun = Invoke-CapturedProcess -FilePath $DotNetPath -Arguments $dotnetArguments -Tag 'ledger-import'
    foreach ($line in $importRun.Lines) { Write-Host $line }
    if (-not [string]::IsNullOrWhiteSpace($importRun.StdErr)) { Write-Host $importRun.StdErr }
    $importExitCode = $importRun.ExitCode
    if ($importExitCode -eq 2) {
        Write-Warning '账本已生成，但扫描证据不完整；未匹配机场保持待处理状态。'
    }
    elseif ($importExitCode -ne 0) {
        throw "机场映射账本导入失败，退出码：$importExitCode。"
    }

    if (-not (Test-Path -LiteralPath $generatedLedgerPath -PathType Leaf)) {
        throw "映射导入没有生成账本文件：$generatedLedgerPath"
    }

    $coverageMarkdownPath = Join-Path $OutputDirectory 'msfs-airport-coverage-report.md'
    $coverageJsonPath = Join-Path $OutputDirectory 'msfs-airport-coverage-report.json'
    Write-Host '正在生成全国机场覆盖报告……'
    $reportArguments = @('run', '--project', $toolProject, '--configuration', 'Release', '--no-build', '--', 'report', '--catalog', $catalogPath, '--ledger', $generatedLedgerPath, '--output', $coverageMarkdownPath, '--json-output', $coverageJsonPath)
    $reportRun = Invoke-CapturedProcess -FilePath $DotNetPath -Arguments $reportArguments -Tag 'coverage-report'
    foreach ($line in $reportRun.Lines) { Write-Host $line }
    if (-not [string]::IsNullOrWhiteSpace($reportRun.StdErr)) { Write-Host $reportRun.StdErr }
    if ($reportRun.ExitCode -ne 0) {
        throw "全国机场覆盖报告生成失败，退出码：$($reportRun.ExitCode)。"
    }
    Write-Host "  覆盖报告：$coverageMarkdownPath"
    Write-Host "  覆盖报告 JSON：$coverageJsonPath"
}

if ($completeBatchCount -ne $batchCount -or $importExitCode -eq 2) { exit 2 }
exit 0
} finally {
    $scanLock.Dispose()
}
