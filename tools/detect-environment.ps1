param(
    [string]$InstallRoot = "",
    [string]$ReportDirectory = "$env:LOCALAPPDATA\ChineseAiAtcPro\installer"
)
$ErrorActionPreference = "SilentlyContinue"

function Find-Msfs2024 {
    $candidates = @()
    $uninstallRoots = @(
        "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*",
        "HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*",
        "HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*"
    )
    foreach ($root in $uninstallRoots) {
        Get-ItemProperty $root | Where-Object { $_.DisplayName -match "Microsoft Flight Simulator 2024" } | ForEach-Object {
            if ($_.InstallLocation) { $candidates += $_.InstallLocation }
            else { $candidates += ($_.DisplayName) }
        }
    }
    $storePackage = Get-AppxPackage -Name "Microsoft.Limitless*" | Select-Object -First 1
    $storeFound = $null -ne $storePackage
    $steam = (Get-ItemProperty "HKCU:\Software\Valve\Steam").SteamPath
    if ($steam) {
        $steamGame = Join-Path $steam "steamapps\common\Microsoft Flight Simulator 2024"
        if (Test-Path $steamGame) { $candidates += $steamGame }
    }
    $known = Join-Path $env:LOCALAPPDATA "Packages\Microsoft.Limitless_8wekyb3d8bbwe"
    if (Test-Path $known) { $candidates += $known }
    return [ordered]@{
        detected = ($candidates.Count -gt 0) -or $storeFound
        storePackage = $storeFound
        paths = @($candidates | Select-Object -Unique)
        note = "仅做路径/注册表/商店包探测；不代表 MSFS 2024 已启动或已验证。"
    }
}

function Find-DotNetRuntime {
    $runtimes = @()
    if (Get-Command dotnet -ErrorAction SilentlyContinue) {
        $runtimes = @(dotnet --list-runtimes 2>$null)
    }
    $desktop = @($runtimes | Where-Object { $_ -match "Microsoft.WindowsDesktop.App 8\." })
    return [ordered]@{
        dotnetCommandFound = [bool](Get-Command dotnet -ErrorAction SilentlyContinue)
        windowsDesktop8Found = ($desktop.Count -gt 0)
        runtimes = @($runtimes)
        note = "需要 .NET 8 Desktop Runtime；发布包为框架依赖发布。"
    }
}

$report = [ordered]@{
    generatedAtUtc = (Get-Date).ToUniversalTime().ToString("o")
    productId = "ChineseAiAtcPro"
    installRoot = $InstallRoot
    os = [ordered]@{
        version = [System.Environment]::OSVersion.VersionString
        architecture = $env:PROCESSOR_ARCHITECTURE
        is64Bit = [System.Environment]::Is64BitOperatingSystem
    }
    msfs2024 = Find-Msfs2024
    dotnet = Find-DotNetRuntime
    notes = @(
        "报告只包含环境检测结果，不包含密码、令牌或账号信息。",
        "安装程序完成不表示 MSFS 2024、COM 或真实语音环境已验证。"
    )
}

New-Item -ItemType Directory -Path $ReportDirectory -Force | Out-Null
$path = Join-Path $ReportDirectory "environment-report.json"
$report | ConvertTo-Json -Depth 8 | Set-Content -Path $path -Encoding UTF8
Write-Host "环境检测报告已写入: $path"
if (-not $report.msfs2024.detected) {
    Write-Host "未检测到 MSFS 2024；可以安装，但实机功能需要另行验证。"
}
if (-not $report.dotnet.windowsDesktop8Found) {
    Write-Host "未检测到 .NET 8 Desktop Runtime；请先安装后再启动应用。"
}
exit 0
