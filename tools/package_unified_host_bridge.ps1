<# Chinese AI ATC Pro - unified Host+Bridge package (Windows x64).

Assembles one folder/ZIP containing:
  ChineseAiAtc.Host.exe (+ self-contained .NET 8 runtime and data files)
  bridge\ChineseAiAtcBridge.exe   (discovered by Host one-click connect)
  package-manifest.json           (version, commit, per-file SHA-256, dependencies)
  README-运行说明.txt, VERSION.txt

Fail-closed: any missing/empty required file, a Bridge hash mismatch against
an optional SDK build report, or a SimConnect.dll found in the staging tree
aborts packaging and removes the partial ZIP. SimConnect.dll is NEVER bundled:
its redistribution rights are unconfirmed for this project (see
sdk/IMPORT-NOTES.md); the user's MSFS 2024 / SDK installation must provide it,
and the manifest records it as an external dependency.

A successful package build is NOT live simulator validation; the manifest
keeps liveSimulatorValidation = "not-run" until verified on Windows + MSFS.

Usage (Windows, .NET 8 SDK installed):
  powershell -ExecutionPolicy Bypass -File tools\package_unified_host_bridge.ps1 `
      -BridgePath sdk\out\ci-native\ChineseAiAtcBridge.exe -Version 0.2.0
#>
[CmdletBinding()]
param(
    [string]$BridgePath = (Join-Path $PSScriptRoot '..\sdk\out\ci-native\ChineseAiAtcBridge.exe'),
    [string]$OutputRoot = (Join-Path $PSScriptRoot '..\dist\unified'),
    [string]$Version = '0.1.0',
    [string]$CommitSha = '',
    # Reuse an existing Host publish directory instead of running dotnet publish.
    [string]$HostPublishDir = '',
    # Optional official SDK native build report; when given, the Bridge
    # SHA-256 must match it exactly.
    [string]$BridgeBuildReportPath = ''
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$hostProject = Join-Path $repoRoot 'src\ChineseAiAtc.Host\ChineseAiAtc.Host.csproj'
$BridgePath = [IO.Path]::GetFullPath($BridgePath)
$OutputRoot = [IO.Path]::GetFullPath($OutputRoot)
if ([string]::IsNullOrWhiteSpace($Version)) { throw 'Version must not be empty.' }
if ([string]::IsNullOrWhiteSpace($CommitSha)) {
    try {
        $CommitSha = (& git -C $repoRoot rev-parse HEAD 2>$null | Select-Object -First 1)
    } catch { $CommitSha = $null }
    if ([string]::IsNullOrWhiteSpace($CommitSha)) { $CommitSha = 'unknown' }
}

$publishDir = Join-Path $OutputRoot 'host-publish'
$packageDir = Join-Path $OutputRoot 'ChineseAiAtcPro-win-x64'
$zipPath = Join-Path $OutputRoot "ChineseAiAtcPro-$Version-win-x64.zip"
$reportPath = Join-Path $OutputRoot 'package-report.json'
$currentStage = 'initialize'
$report = [ordered]@{
    schemaVersion = 1
    status = 'running'
    packageId = 'chinese-ai-atc-pro-unified-host-bridge'
    version = $Version
    commitSha = $CommitSha
    target = 'win-x64'
    startedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    completedAtUtc = $null
    packageZip = $zipPath
    packageSha256 = $null
    packageBytes = $null
    liveSimulatorValidation = 'not-run'
    failureStage = $null
    error = $null
}

# Base required-file contract from HostUnifiedPackageManifestBuilder, plus
# AGPL source and license notices for new packages (relative paths use forward slashes).
$requiredRelativePaths = @(
    'ChineseAiAtc.Host.exe',
    'ChineseAiAtc.Host.dll',
    'ChineseAiAtc.Host.runtimeconfig.json',
    'ChineseAiAtc.Host.deps.json',
    'bridge/ChineseAiAtcBridge.exe',
    'panel/coherent-terrain-profile-adapter.mjs',
    'panel/efb-terrain-lifecycle.mjs',
    'panel/efb-terrain-lifecycle.d.mts',
    'panel/build-efb-terrain.mjs',
    'panel/efb-terrain-app.tsx.in',
    'panel/ChineseAiAtcTerrain.svg',
    'panel/TERRAIN-INTEGRATION.md',
    'data/airport-catalog.json',
    'data/msfs-airport-mapping.json',
    'data/real-atc-airspace.json',
    'data/frequency-plan.json',
    'LICENSE',
    'THIRD_PARTY_NOTICES.md',
    'SOURCE.txt'
)
$forbiddenFileNames = @('SimConnect.dll', 'SimConnect_internal.dll', 'SimConnect.msi')

function Set-PackageStage([string]$Stage, [string]$Message) {
    $script:currentStage = $Stage
    Write-Output "PACKAGE_STAGE=$Stage"
    if (-not [string]::IsNullOrWhiteSpace($Message)) { Write-Output $Message }
}

function Require-File([string]$Path, [string]$Description) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "$Description was not found: $Path"
    }
    if ((Get-Item -LiteralPath $Path).Length -le 0) {
        throw "$Description is empty: $Path"
    }
}

function Get-Sha256Lower([string]$Path) {
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

try {
    New-Item -ItemType Directory -Path $OutputRoot -Force | Out-Null

    Set-PackageStage 'validate_inputs' 'Checking Bridge executable and Host project.'
    Require-File $BridgePath 'Bridge executable'
    if ([IO.Path]::GetFileName($BridgePath) -ne 'ChineseAiAtcBridge.exe') {
        throw "Bridge executable must be named ChineseAiAtcBridge.exe: $BridgePath"
    }
    if (-not [string]::IsNullOrWhiteSpace($BridgeBuildReportPath)) {
        Require-File $BridgeBuildReportPath 'Official SDK native build report'
        $buildReport = Get-Content -LiteralPath $BridgeBuildReportPath -Raw | ConvertFrom-Json
        if ($buildReport.status -ne 'success' -or $buildReport.nativeBuildStatus -ne 'passed') {
            throw 'The official SDK build report does not record a successful native Bridge build.'
        }
        $bridgeHash = Get-Sha256Lower $BridgePath
        if ($bridgeHash -ne ([string]$buildReport.bridgeSha256).ToLowerInvariant()) {
            throw 'The Bridge executable SHA-256 does not match the official SDK build report.'
        }
    }
    if ([string]::IsNullOrWhiteSpace($HostPublishDir)) {
        Require-File $hostProject 'Host project'
    } else {
        $HostPublishDir = [IO.Path]::GetFullPath($HostPublishDir)
        if (-not (Test-Path -LiteralPath $HostPublishDir -PathType Container)) {
            throw "HostPublishDir was not found: $HostPublishDir"
        }
    }

    foreach ($path in @($packageDir, $zipPath)) {
        if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Recurse -Force }
    }

    if ([string]::IsNullOrWhiteSpace($HostPublishDir)) {
        if (Test-Path -LiteralPath $publishDir) {
            Remove-Item -LiteralPath $publishDir -Recurse -Force
        }
        New-Item -ItemType Directory -Path $publishDir -Force | Out-Null
        Set-PackageStage 'publish_host_self_contained' 'Publishing Host self-contained win-x64; no separate .NET install is required.'
        $publishArgs = @(
            'publish', $hostProject,
            '--configuration', 'Release',
            '--runtime', 'win-x64',
            '--self-contained', 'true',
            '-p:PublishSingleFile=false',
            "-p:Version=$Version",
            '-p:PublishTrimmed=false',
            '-p:DebugType=None',
            '-p:DebugSymbols=false',
            '--output', $publishDir
        )
        & dotnet @publishArgs
        if ($LASTEXITCODE -ne 0) {
            throw "Host self-contained publish failed with exit code $LASTEXITCODE."
        }
        $HostPublishDir = $publishDir
    }

    Set-PackageStage 'verify_host_publish' 'Verifying Host publish output before assembly.'
    foreach ($required in @(
        'ChineseAiAtc.Host.exe',
        'ChineseAiAtc.Host.dll',
        'ChineseAiAtc.Host.runtimeconfig.json',
        'ChineseAiAtc.Host.deps.json',
        'data\airport-catalog.json',
        'data\msfs-airport-mapping.json',
        'data\real-atc-airspace.json',
        'data\frequency-plan.json'
    )) {
        Require-File (Join-Path $HostPublishDir $required) "Host publish output: $required"
    }

    $assemblyVersion = [Reflection.AssemblyName]::GetAssemblyName(
        (Join-Path $HostPublishDir 'ChineseAiAtc.Host.dll')).Version.ToString(3)
    if ($assemblyVersion -ne $Version) {
        throw "Host assembly version $assemblyVersion does not match package version $Version."
    }

    Set-PackageStage 'assemble_package' 'Copying Host publish output and Bridge into the unified package.'
    New-Item -ItemType Directory -Path $packageDir -Force | Out-Null
    Copy-Item -Path (Join-Path $HostPublishDir '*') -Destination $packageDir -Recurse -Force
    $bridgeDir = Join-Path $packageDir 'bridge'
    New-Item -ItemType Directory -Path $bridgeDir -Force | Out-Null
    Copy-Item -LiteralPath $BridgePath -Destination (Join-Path $bridgeDir 'ChineseAiAtcBridge.exe') -Force
    $panelDir = Join-Path $packageDir 'panel'
    New-Item -ItemType Directory -Path $panelDir -Force | Out-Null
    foreach ($name in @('coherent-terrain-profile-adapter.mjs', 'efb-terrain-lifecycle.mjs', 'efb-terrain-lifecycle.d.mts', 'build-efb-terrain.mjs', 'efb-terrain-app.tsx.in', 'ChineseAiAtcTerrain.svg', 'TERRAIN-INTEGRATION.md')) {
        $source = Join-Path $repoRoot "panel\$name"
        Require-File $source 'Terrain instrument integration source'
        Copy-Item -LiteralPath $source -Destination (Join-Path $panelDir $name) -Force
    }


    # Provide the AGPL corresponding source at the exact commit of this package.
    Set-Content -LiteralPath (Join-Path $packageDir 'SOURCE.txt') -Encoding UTF8 -Value @(
        'Chinese AI ATC Pro — AGPL-3.0-or-later; no warranty. See LICENSE, THIRD_PARTY_NOTICES.md.'
        "Corresponding source and build scripts: https://github.com/lzsg158/Chinese-AI-ATC-Pro/tree/$CommitSha"
        "Source archive: https://github.com/lzsg158/Chinese-AI-ATC-Pro/archive/$CommitSha.zip"
    )
    $readme = @'
Chinese AI ATC Pro - 一体化包 (Windows x64)

启动
1. 把 ZIP 完整解压到普通本地文件夹，不要只拷单个 exe。
2. 先启动 Microsoft Flight Simulator 2024 并进入实际飞行。
3. 双击 ChineseAiAtc.Host.exe，在 Bridge 区域点“一键连接”。
   Host 会自动找到同目录 bridge 子文件夹里的 ChineseAiAtcBridge.exe，
   启动并等待 SimConnect 连接；失败会直接显示原因。

前置条件
- Windows x64；.NET 运行时已随包提供，无需另装。
- MSFS 2024 已安装即可。Bridge 会自动加载游戏安装目录自带的
  SimConnect_internal.dll（本包不含该文件，再分发许可未确认），
  不需要安装开发 SDK，也不需要手动寻找或复制任何 DLL。
  若提示找不到该组件，请在 Steam / Xbox 应用里对 MSFS 2024
  做一次验证/修复后重试。
- package-manifest.json 记录版本、提交号和每个文件的 SHA-256，
  可用于核对包是否完整、是否被改动。

说明
- 本项目程序采用 AGPL-3.0-or-later。许可证与源码地址见 LICENSE、THIRD_PARTY_NOTICES.md、SOURCE.txt。
- 打包成功不等于实机验证通过；真实 MSFS 连接须在 Windows 上实测。
- panel 子目录附独立地形 EFB 源码及本机 SDK 构建/安装工具，按 TERRAIN-INTEGRATION.md 在 Windows 构建；本 ZIP 不含预编译 Community 插件，默认不会被游戏加载。
'@
    Set-Content -LiteralPath (Join-Path $packageDir 'README-运行说明.txt') -Value $readme -Encoding UTF8
    Set-Content -LiteralPath (Join-Path $packageDir 'VERSION.txt') -Encoding UTF8 -Value @(
        "Chinese AI ATC Pro $Version"
        "commit: $CommitSha"
        'target: win-x64'
        'liveSimulatorValidation: not-run'
    )

    Set-PackageStage 'write_package_manifest' 'Hashing every package file and writing package-manifest.json.'
    $files = @()
    foreach ($file in (Get-ChildItem -LiteralPath $packageDir -Recurse -File)) {
        $relative = $file.FullName.Substring($packageDir.Length).TrimStart('\', '/').Replace('\', '/')
        if ($relative -eq 'package-manifest.json') { continue }
        if ($forbiddenFileNames -contains $file.Name) {
            throw "Package contains forbidden file ${relative}: its redistribution license is unconfirmed; it must not be bundled."
        }
        $files += [ordered]@{
            relativePath = $relative
            bytes = $file.Length
            sha256 = Get-Sha256Lower $file.FullName
        }
    }
    $files = @($files | Sort-Object { $_.relativePath })
    $present = @{}
    foreach ($entry in $files) { $present[$entry.relativePath.ToLowerInvariant()] = $entry }
    foreach ($required in $requiredRelativePaths) {
        $entry = $present[$required.ToLowerInvariant()]
        if ($null -eq $entry -or $entry.bytes -le 0) {
            throw "Package is missing required file (or it is empty): $required"
        }
    }
    $manifest = [ordered]@{
        schemaVersion = 1
        packageId = 'chinese-ai-atc-pro-unified-host-bridge'
        version = $Version
        commitSha = $CommitSha
        createdAtUtc = (Get-Date).ToUniversalTime().ToString('o')
        target = 'win-x64'
        hostExecutable = 'ChineseAiAtc.Host.exe'
        bridgeExecutable = 'bridge/ChineseAiAtcBridge.exe'
        files = $files
        dependencies = @(
            [ordered]@{
                name = 'Microsoft .NET 8 runtime (win-x64, self-contained)'
                bundled = $true
                redistributableStatus = 'redistributable'
                providedBy = 'Bundled with the package'
                note = 'Host is published self-contained; no separate .NET install is required.'
            },
            [ordered]@{
                name = 'SimConnect.dll'
                bundled = $false
                redistributableStatus = 'unconfirmed-do-not-bundle'
                providedBy = "MSFS 2024 installation on the user's PC (auto-detected)"
                note = 'Redistribution is not confirmed for this project, so the package does not contain it. The Bridge dynamically loads SimConnect_internal.dll from the user''s own MSFS 2024 installation (auto-detected; SDK copy only as a developer fallback). No SDK install or manual DLL handling is required.'
            },
            [ordered]@{
                name = 'Microsoft Flight Simulator 2024'
                bundled = $false
                redistributableStatus = 'not-redistributable'
                providedBy = "User's own installation"
                note = 'Must be running and loaded into a flight for Bridge telemetry.'
            }
        )
        liveSimulatorValidation = 'not-run'
    }
    $manifest | ConvertTo-Json -Depth 6 |
        Set-Content -LiteralPath (Join-Path $packageDir 'package-manifest.json') -Encoding UTF8

    Set-PackageStage 'create_and_verify_zip' 'Creating the ZIP and checking required archive entries.'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory(
        $packageDir, $zipPath,
        [System.IO.Compression.CompressionLevel]::Optimal, $false)
    Require-File $zipPath 'Unified package ZIP'
    $archive = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        $entryNames = @($archive.Entries | ForEach-Object { $_.FullName.Replace('\', '/') })
        foreach ($required in ($requiredRelativePaths + @(
            'package-manifest.json', 'README-运行说明.txt', 'VERSION.txt'))) {
            if ($entryNames -notcontains $required) {
                throw "The ZIP is missing required package entry: $required"
            }
        }
        foreach ($entryName in $entryNames) {
            if ($forbiddenFileNames -contains [IO.Path]::GetFileName($entryName)) {
                throw "The ZIP contains forbidden file: $entryName"
            }
        }
    }
    finally {
        $archive.Dispose()
    }

    # Update feed for the in-app one-click updater: publish this file and
    # the ZIP as assets of GitHub Release tag v$Version; the app checks
    # releases/latest/download/update-feed.json by default.
    $feed = [ordered]@{
        schemaVersion = 1
        productId = 'ChineseAiAtcPro'
        version = $Version
        url = "https://github.com/lzsg158/Chinese-AI-ATC-Pro/releases/download/v$Version/ChineseAiAtcPro-$Version-win-x64.zip"
        sha256 = Get-Sha256Lower $zipPath
        notes = "Chinese AI ATC Pro $Version (commit $CommitSha)"
    }
    $feed | ConvertTo-Json -Depth 4 |
        Set-Content -LiteralPath (Join-Path $OutputRoot 'update-feed.json') -Encoding UTF8

    $zipInfo = Get-Item -LiteralPath $zipPath
    $report.status = 'success'
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report.packageSha256 = Get-Sha256Lower $zipPath
    $report.packageBytes = $zipInfo.Length
    $report | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $reportPath -Encoding UTF8
    Write-Output 'PACKAGE_STATUS=success'
    Write-Output "PACKAGE_ZIP=$zipPath"
    Write-Output "PACKAGE_SHA256=$($report.packageSha256)"
    Write-Output "PACKAGE_BYTES=$($report.packageBytes)"
}
catch {
    $caughtError = $_
    # Fail-closed: never leave a partial ZIP that looks like a finished package.
    if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
    $report.status = 'failed'
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    New-Item -ItemType Directory -Path $OutputRoot -Force | Out-Null
    $report | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $reportPath -Encoding UTF8
    Write-Output 'PACKAGE_STATUS=failed'
    Write-Output "PACKAGE_FAILURE_STAGE=$currentStage"
    Write-Output "PACKAGE_ROOT_CAUSE=$($report.error)"
    throw
}
