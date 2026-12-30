# PC-01 一键扫描工具打包：Bridge 随包分发，SimConnect.dll 不随包
# （分发许可未确认，见 tools/package_unified_host_bridge.ps1 与
# sdk/IMPORT-NOTES.md）；工具运行时自动查找本机 MSFS SDK 并暂存加载。
# CI 在 Windows 构建 Bridge 后调用本脚本产出完整工具包 artifact；
# 本地无 Bridge 时可不带 -RequireBridge 打包，包内说明会标注缺失。
[CmdletBinding()]
param(
    [string]$BridgePath,
    [string]$OutputZip,
    [switch]$RequireBridge,
    [string]$Configuration = 'Release'
)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($OutputZip)) {
    $OutputZip = Join-Path $repoRoot 'artifacts/pc01-oneclick-scan/PC01一键扫描工具-v3.zip'
}
$stage = Join-Path ([IO.Path]::GetTempPath()) ('pc01-oneclick-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage -Force | Out-Null
try {
    foreach ($project in @(
        @{ Path = 'tools/Pc01OneClickScan/Pc01OneClickScan.csproj'; Name = 'Pc01OneClickScan.exe' },
        @{ Path = 'tools/ChineseAiAtc.AirportMapping/ChineseAiAtc.AirportMapping.csproj'; Name = 'airport-mapping.exe' }
    )) {
        $publishDir = Join-Path $stage ('publish-' + $project.Name)
        & dotnet publish (Join-Path $repoRoot $project.Path) -c $Configuration -r win-x64 `
            --self-contained true -p:PublishSingleFile=true -o $publishDir
        if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed: $($project.Path)" }
        $exe = Get-ChildItem $publishDir -Filter *.exe | Select-Object -First 1
        if (-not $exe) { throw "publish output exe missing: $($project.Path)" }
        Copy-Item $exe.FullName (Join-Path $stage $project.Name)
        Remove-Item $publishDir -Recurse -Force
    }

    $hasBridge = $false
    if (-not [string]::IsNullOrWhiteSpace($BridgePath) -and (Test-Path -LiteralPath $BridgePath -PathType Leaf)) {
        Copy-Item -LiteralPath $BridgePath (Join-Path $stage 'ChineseAiAtcBridge.exe')
        $hasBridge = $true
    }
    elseif ($RequireBridge) {
        throw "Bridge exe not found at '$BridgePath'; complete v3 package requires the CI-built Bridge."
    }

    New-Item -ItemType Directory -Path (Join-Path $stage 'sdk') -Force | Out-Null
    foreach ($script in @('scan-airports.ps1', 'airport-scan-state.ps1', 'scan-scenery-packages.ps1')) {
        Copy-Item (Join-Path $repoRoot "sdk/$script") (Join-Path $stage "sdk/$script")
    }
    New-Item -ItemType Directory -Path (Join-Path $stage 'data') -Force | Out-Null
    foreach ($data in @('airport-catalog.json', 'msfs-airport-mapping.json')) {
        Copy-Item (Join-Path $repoRoot "data/$data") (Join-Path $stage "data/$data")
    }

    $bat = "@echo off`r`nchcp 65001 >nul`r`ncd /d `"%~dp0`"`r`nPc01OneClickScan.exe`r`n"
    [IO.File]::WriteAllText((Join-Path $stage '双击开始扫描.bat'), $bat, [Text.UTF8Encoding]::new($false))

    $bridgeLine = if ($hasBridge) {
        'Bridge 程序已随包附带，不用另外下载。'
    } else {
        '注意：此包未附带 Bridge（本地打包无 Windows 构建产物）。请用 CI 产出的完整 v3 包，或把 ChineseAiAtcBridge.exe 放进本文件夹。'
    }
    $readme = @"
PC-01 全国机场一键扫描工具 v3

用法（只有两步）：
1. 打开 MSFS 2024，进入主菜单。
2. 解压本包，双击「双击开始扫描.bat」，等它跑完。
跑完把桌面上的 PC01扫描证据 ZIP（或拆好的 .part 文件）发回。

$bridgeLine
SimConnect.dll 是微软官方文件，许可未确认、不能随包分发；
工具会自动查找你电脑上 MSFS SDK 自带的那份并加载，不用手动复制。
如果提示没找到 SDK：在游戏里打开开发者模式（设置→通用→开发者），
顶部菜单 Help→SDK Installer 装一次，再双击本工具即可。
"@
    [IO.File]::WriteAllText((Join-Path $stage '使用说明.txt'), $readme, [Text.UTF8Encoding]::new($false))

    # SimConnect.dll must never be bundled (redistribution not confirmed).
    $forbidden = Get-ChildItem $stage -Recurse -Filter 'SimConnect.dll'
    if ($forbidden) { throw 'SimConnect.dll found in staging; it must not be bundled.' }
    foreach ($required in @('双击开始扫描.bat', 'Pc01OneClickScan.exe', 'airport-mapping.exe',
            'sdk/scan-airports.ps1', 'data/airport-catalog.json', '使用说明.txt')) {
        if (-not (Test-Path (Join-Path $stage $required))) { throw "required file missing: $required" }
    }
    if ($RequireBridge -and -not (Test-Path (Join-Path $stage 'ChineseAiAtcBridge.exe'))) {
        throw 'ChineseAiAtcBridge.exe missing from complete package.'
    }

    $outDir = Split-Path -Parent $OutputZip
    New-Item -ItemType Directory -Path $outDir -Force | Out-Null
    if (Test-Path $OutputZip) { Remove-Item $OutputZip -Force }
    Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $OutputZip
    $hash = (Get-FileHash $OutputZip -Algorithm SHA256).Hash
    Write-Host "PC01_ONECLICK_PACKAGE=$OutputZip"
    Write-Host "PC01_ONECLICK_SHA256=$hash"
    Write-Host "PC01_ONECLICK_BRIDGE_INCLUDED=$hasBridge"
}
finally {
    Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
}
