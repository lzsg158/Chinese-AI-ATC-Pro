[CmdletBinding()]
param(
    [string]$BridgePath = (Join-Path $PSScriptRoot 'out\YunjiSimConnect.exe'),
    [string]$OutputPath = (Join-Path $PSScriptRoot 'out\msfs-airport-scan.jsonl'),
    [int]$BatchSize = 100,
    [int]$RetryCount = 1,
    [switch]$Resume,
    [switch]$Reset,
    [switch]$SkipLedgerImport,
    [switch]$NoAutoBuild,
    [string]$SdkRoot = $env:MSFS2024_SDK,
    [string]$DotNetPath = 'dotnet'
)

$ErrorActionPreference = 'Stop'
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$RepositoryRoot = Split-Path -Parent $PSScriptRoot
$BridgePath = [IO.Path]::GetFullPath($BridgePath)
$OutputPath = [IO.Path]::GetFullPath($OutputPath)
$OutputDirectory = Split-Path -Parent $OutputPath
$WorkDirectory = $OutputPath + '.work'
$InventoryPath = Join-Path $WorkDirectory 'inventory.jsonl'
$SnapshotPath = Join-Path $WorkDirectory 'snapshot.json'
$CheckpointPath = Join-Path $WorkDirectory 'checkpoint.json'

function Write-JsonLines {
    param([string]$Path, [string[]]$Lines)
    $directory = Split-Path -Parent $Path
    if (-not (Test-Path -LiteralPath $directory)) {
        New-Item -ItemType Directory -Path $directory -Force | Out-Null
    }
    [IO.File]::WriteAllLines($Path, $Lines, $Utf8NoBom)
}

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
    $complete = $ExitCode -eq 0 -and $result.status -eq 'complete' -and $rows.Count -gt 0 -and [int]$result.reportedRows -eq $rows.Count -and [int]$result.validRows -eq $rows.Count -and [int]$result.invalidRows -eq 0 -and [int]$result.rejectedPackets -eq 0
    return [pscustomobject]@{
        Complete = $complete
        Rows = $rows
        Result = $result
        Reason = if ($complete) { 'complete' } else { [string]$result.reason }
    }
}

function Get-NormalizedKey {
    param([object]$Record)
    $icao = ([string]$Record.icao).Trim().ToUpperInvariant()
    $region = ([string]$Record.region).Trim().ToUpperInvariant()
    return "$icao|$region"
}

function Test-BatchComplete {
    param(
        [string[]]$Lines,
        [int]$ExitCode,
        [object[]]$ExpectedRequests
    )
    if ($ExitCode -ne 0) { return $false }
    try {
        $objects = Read-JsonLines -Lines $Lines
    }
    catch {
        return $false
    }
    $results = @($objects | Where-Object { $_.type -eq 'facilityResult' })
    $roots = @($objects | Where-Object { $_.type -eq 'facility' -and $_.kind -eq 'airport' })
    if ($results.Count -ne $ExpectedRequests.Count) { return $false }

    $resultKeys = @($results | ForEach-Object { Get-NormalizedKey -Record $_ })
    if (@($resultKeys | Select-Object -Unique).Count -ne $resultKeys.Count) { return $false }

    foreach ($request in $ExpectedRequests) {
        $icao = ([string]$request.Icao).ToUpperInvariant()
        $region = ([string]$request.Region).ToUpperInvariant()
        if ([string]::IsNullOrWhiteSpace($region)) {
            $matching = @($results | Where-Object { ([string]$_.icao).ToUpperInvariant() -eq $icao })
        }
        else {
            $matching = @($results | Where-Object { ([string]$_.icao).ToUpperInvariant() -eq $icao -and ([string]$_.region).ToUpperInvariant() -eq $region })
        }
        if ($matching.Count -ne 1 -or $matching[0].status -ne 'complete') { return $false }
        $result = $matching[0]
        $matchingRoots = @($roots | Where-Object { ([string]$_.icao).ToUpperInvariant() -eq ([string]$result.icao).ToUpperInvariant() -and ([string]$_.region).ToUpperInvariant() -eq ([string]$result.region).ToUpperInvariant() })
        if ($matchingRoots.Count -ne 1) { return $false }
    }
    return $true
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

if ($Reset -and (Test-Path -LiteralPath $WorkDirectory)) { Remove-Item -LiteralPath $WorkDirectory -Recurse -Force }
if ((Test-Path -LiteralPath $WorkDirectory) -and -not $Resume) {
    throw "工作目录已存在：$WorkDirectory。若继续上次扫描请使用 -Resume；若重新扫描请使用 -Reset。"
}
if ($Resume -and -not (Test-Path -LiteralPath $InventoryPath -PathType Leaf)) {
    throw "找不到可恢复的机场清单：$InventoryPath。请移除 -Resume 并重新扫描。"
}
New-Item -ItemType Directory -Path $WorkDirectory -Force | Out-Null
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null

if ($Resume) {
    $inventoryLines = [IO.File]::ReadAllLines($InventoryPath, [Text.Encoding]::UTF8)
    $snapshot = Get-Content -LiteralPath $SnapshotPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $actualHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $InventoryPath).Hash
    if ($actualHash -ne [string]$snapshot.inventorySha256) { throw '已保存的机场清单 SHA-256 与检查点不一致，拒绝恢复。' }
    if ([int]$snapshot.batchSize -ne $BatchSize) { throw "恢复时必须使用原 BatchSize=$($snapshot.batchSize)。" }
    $inventoryState = Get-InventoryState -Lines $inventoryLines -ExitCode ([int]$snapshot.bridgeExitCode)
    if (-not $inventoryState.Complete) { throw '已保存的全量机场清单不完整，不能开始设施批量扫描。' }
    Write-Host "恢复扫描：$($inventoryState.Rows.Count) 条机场清单记录。"
}
else {
    Write-Host '正在请求 MSFS 2024 世界范围机场清单……'
    $inventoryRun = Invoke-CapturedProcess -FilePath $BridgePath -Arguments @('--airport-inventory') -Tag 'inventory'
    $inventoryLines = $inventoryRun.Lines
    Write-JsonLines -Path $InventoryPath -Lines $inventoryLines
    $inventoryHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $InventoryPath).Hash
    $inventoryState = Get-InventoryState -Lines $inventoryLines -ExitCode $inventoryRun.ExitCode
    $snapshot = [pscustomobject]@{
        inventorySha256 = $inventoryHash
        inventoryRecordCount = $inventoryState.Rows.Count
        batchSize = $BatchSize
        capturedAtUtc = [DateTimeOffset]::UtcNow.ToString('o')
        bridgeExitCode = $inventoryRun.ExitCode
        inventoryStatus = if ($null -ne $inventoryState.Result) { [string]$inventoryState.Result.status } else { 'invalid' }
    }
    [IO.File]::WriteAllText($SnapshotPath, ($snapshot | ConvertTo-Json -Depth 8), $Utf8NoBom)
    if (-not $inventoryState.Complete) {
        Write-Warning "全量机场清单未通过完整性检查：$($inventoryState.Reason)。不会请求单机场设施，也不会产生否定匹配。"
        Write-JsonLines -Path $OutputPath -Lines $inventoryLines
        if (-not $SkipLedgerImport) { Write-Host '仍将导入不完整证据，以便账本将机场保持为待处理状态。' }
    }
    else {
        Write-Host "全量机场清单完整：$($inventoryState.Rows.Count) 条记录。"
    }
}

$inventoryRows = @($inventoryState.Rows | Sort-Object packetIndex, rowIndex)
$seenKeys = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
$requests = New-Object System.Collections.Generic.List[object]
$duplicateInventoryKeys = 0
foreach ($row in $inventoryRows) {
    $icao = ([string]$row.icao).Trim().ToUpperInvariant()
    $region = ([string]$row.region).Trim().ToUpperInvariant()
    if ([string]::IsNullOrWhiteSpace($icao)) { $duplicateInventoryKeys++; continue }
    $key = "$icao|$region"
    if ($seenKeys.Add($key)) {
        $requests.Add([pscustomobject]@{ Icao = $icao; Region = $region; Key = $key })
    }
    else {
        $duplicateInventoryKeys++
    }
}
if ($duplicateInventoryKeys -gt 0) {
    Write-Warning "机场清单存在 $duplicateInventoryKeys 条重复或无效组合键；原始记录会保留，导入器将拒绝把该快照视为完整。"
}

$completedBatches = New-Object System.Collections.Generic.List[int]
$batchCount = [int][Math]::Ceiling($requests.Count / [double]$BatchSize)

if ($inventoryState.Complete) {
    for ($batchIndex = 0; $batchIndex -lt $batchCount; $batchIndex++) {
        $offset = $batchIndex * $BatchSize
        $count = [Math]::Min($BatchSize, $requests.Count - $offset)
        $batchRequests = $requests.GetRange($offset, $count).ToArray()
        $fragmentPath = Join-Path $WorkDirectory ('facility-batch-{0:D5}.jsonl' -f $batchIndex)
        $manifestPath = Join-Path $WorkDirectory ('facility-batch-{0:D5}.txt' -f $batchIndex)

        if ($Resume -and (Test-Path -LiteralPath $fragmentPath -PathType Leaf)) {
            $existingLines = [IO.File]::ReadAllLines($fragmentPath, [Text.Encoding]::UTF8)
            if (Test-BatchComplete -Lines $existingLines -ExitCode 0 -ExpectedRequests $batchRequests) {
                $completedBatches.Add($batchIndex)
                Write-Host ("[{0}/{1}] 已完成，跳过批次 {2}。" -f ($batchIndex + 1), $batchCount, ($batchIndex + 1))
                continue
            }
        }

        $manifestLines = foreach ($request in $batchRequests) { "$($request.Icao)|$($request.Region)" }
        [IO.File]::WriteAllLines($manifestPath, [string[]]$manifestLines, $Utf8NoBom)

        $batchComplete = $false
        $lastRun = $null
        for ($attempt = 0; $attempt -le $RetryCount; $attempt++) {
            Write-Progress -Activity 'MSFS 全国机场设施扫描' -Status ("批次 {0}/{1}，{2} 个机场，尝试 {3}/{4}" -f ($batchIndex + 1), $batchCount, $count, ($attempt + 1), ($RetryCount + 1)) -PercentComplete ([int](100 * $batchIndex / [Math]::Max(1, $batchCount)))
            $lastRun = Invoke-CapturedProcess -FilePath $BridgePath -Arguments @('--airport-facility-batch', $manifestPath) -Tag ('batch-{0:D5}-{1}' -f $batchIndex, $attempt)
            $batchComplete = Test-BatchComplete -Lines $lastRun.Lines -ExitCode $lastRun.ExitCode -ExpectedRequests $batchRequests
            if ($batchComplete) { break }
            if ($attempt -lt $RetryCount) {
                Write-Warning "批次 $($batchIndex + 1) 未完整结束，将重试整个批次。"
                Start-Sleep -Seconds 1
            }
        }

        if ($null -ne $lastRun) {
            Write-JsonLines -Path $fragmentPath -Lines $lastRun.Lines
            if (-not [string]::IsNullOrWhiteSpace($lastRun.StdErr)) { [IO.File]::WriteAllText(($fragmentPath + '.stderr.txt'), $lastRun.StdErr, $Utf8NoBom) }
        }
        if ($batchComplete) {
            $completedBatches.Add($batchIndex)
            Write-Host ("[{0}/{1}] 完成：{2} 个机场。" -f ($batchIndex + 1), $batchCount, $count)
        }
        else {
            Write-Warning "批次 $($batchIndex + 1) 仍有失败或不完整设施；原始输出已保存在工作目录，可使用 -Resume 重试。"
        }

        $checkpoint = [pscustomobject]@{
            inventorySha256 = [string]$snapshot.inventorySha256
            inventoryRecordCount = $inventoryRows.Count
            uniqueFacilityKeyCount = $requests.Count
            batchSize = $BatchSize
            completedBatchIndexes = @($completedBatches.ToArray())
            updatedAtUtc = [DateTimeOffset]::UtcNow.ToString('o')
        }
        [IO.File]::WriteAllText($CheckpointPath, ($checkpoint | ConvertTo-Json -Depth 8), $Utf8NoBom)
    }
    Write-Progress -Activity 'MSFS 全国机场设施扫描' -Completed
}

$allLines = New-Object System.Collections.Generic.List[string]
foreach ($line in $inventoryLines) { $allLines.Add($line) }
for ($batchIndex = 0; $batchIndex -lt $batchCount; $batchIndex++) {
    $fragmentPath = Join-Path $WorkDirectory ('facility-batch-{0:D5}.jsonl' -f $batchIndex)
    if (Test-Path -LiteralPath $fragmentPath -PathType Leaf) {
        foreach ($line in [IO.File]::ReadAllLines($fragmentPath, [Text.Encoding]::UTF8)) { $allLines.Add($line) }
    }
}
Write-JsonLines -Path $OutputPath -Lines $allLines.ToArray()

$sceneryInventoryPath = Join-Path $OutputDirectory 'msfs-scenery-package-inventory.json'
$sceneryMarkdownPath = Join-Path $OutputDirectory 'msfs-scenery-package-inventory.md'
$sceneryScannerPath = Join-Path $PSScriptRoot 'scan-scenery-packages.ps1'
$sceneryScanStatus = 'unavailable'
if (Test-Path -LiteralPath $sceneryScannerPath -PathType Leaf) {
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
            Write-Warning '本机地景包清单不可用；设施扫描会继续，视觉地景状态保持未核验。'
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
Write-Host "  全量清单记录：$($inventoryRows.Count)"
Write-Host "  唯一 ICAO+Region 请求：$($requests.Count)"
Write-Host "  完整批次：$completeBatchCount / $batchCount"
Write-Host "  JSONL 证据：$OutputPath"
Write-Host "  地景包清单：$sceneryInventoryPath"
Write-Host "  地景包报告：$sceneryMarkdownPath"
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

if (-not $inventoryState.Complete -or $duplicateInventoryKeys -gt 0 -or $completeBatchCount -ne $batchCount -or $importExitCode -eq 2) { exit 2 }
exit 0
