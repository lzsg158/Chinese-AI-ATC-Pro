param(
    [Parameter(Mandatory = $true)][string]$FeedUrl,
    [Parameter(Mandatory = $true)][string]$CurrentVersion,
    [switch]$WhatIfOnly
)
# Auto-update check helper. It only trusts HTTPS feeds, compares the manifest version,
# requires and verifies SHA-256, and never installs silently: the verified
# installer is left for the user to run interactively (same policy as Host).
# Real feed hosting, code signing and Windows verification remain computer-verification tasks.
$ErrorActionPreference = "Stop"
try {
    $uri = [Uri]$FeedUrl
    if ($uri.Scheme -ne "https") { throw "更新源必须使用 HTTPS。" }
    $manifest = Invoke-RestMethod -Uri $FeedUrl -UseBasicParsing -TimeoutSec 30
    if ($manifest.schemaVersion -ne 1 -or $manifest.productId -ne "ChineseAiAtcPro") {
        throw "更新清单格式或产品标识不受支持。"
    }
    $current = [version]$CurrentVersion
    $target = [version]$manifest.version
    if ($target -le $current) {
        Write-Host "已是最新版本（$CurrentVersion）。"
        exit 0
    }
    if ($WhatIfOnly) {
        Write-Host "发现新版本 $($manifest.version)（当前 $CurrentVersion）。"
        exit 0
    }
    $installerUrl = [Uri]$manifest.url
    if ($installerUrl.Scheme -ne "https") { throw "安装包地址必须使用 HTTPS。" }
    if ($installerUrl.AbsolutePath -notmatch "Chinese-AI-ATC-Pro-Setup\.exe$") {
        throw "更新清单指向的不是唯一安装程序 Chinese-AI-ATC-Pro-Setup.exe。"
    }
    # SHA-256 is mandatory (fail-closed, same as Host update linkage):
    # a manifest without a valid hash is rejected before any download.
    $expectedHash = ([string]$manifest.sha256).Trim().ToLowerInvariant()
    if ($expectedHash -notmatch '^[0-9a-f]{64}$') {
        throw "更新清单缺少有效 SHA-256，已拒绝下载。"
    }
    $temp = Join-Path $env:TEMP ("Chinese-AI-ATC-Pro-Setup-" + [Guid]::NewGuid().ToString("N") + ".exe")
    Invoke-WebRequest -Uri $installerUrl -OutFile $temp -UseBasicParsing -TimeoutSec 600
    $actual = (Get-FileHash -Path $temp -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actual -ne $expectedHash) {
        Remove-Item $temp -Force
        throw "安装包 SHA-256 校验失败。"
    }
    # No silent install: report the verified installer for the user to run.
    Write-Host "新版本 $($manifest.version) 安装包已下载并通过 SHA-256 校验：$temp"
    Write-Host "软件不会静默安装；请手动运行该安装程序完成升级。"
    exit 0
}
catch {
    Write-Host "自动更新检查失败：$($_.Exception.Message)"
    exit 1
}
