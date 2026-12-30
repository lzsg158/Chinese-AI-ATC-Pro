param(
    [Parameter(Mandatory = $true)][string]$IsccPath,
    [string]$Version = "0.1.0",
    [string]$BridgePath = ""
)
# Build the single Windows installer Chinese-AI-ATC-Pro-Setup.exe.
# Requires Windows, .NET 8 SDK, and Inno Setup 6. Not verified on this Linux dev host.
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
Set-Location $repo
if (-not (Test-Path $IsccPath)) { throw "找不到 ISCC.exe: $IsccPath" }
if ([string]::IsNullOrWhiteSpace($BridgePath)) {
    $BridgePath = Join-Path $repo "sdk\out\ci-native\ChineseAiAtcBridge.exe"
}
# Fail-closed: an installer without the Bridge is incomplete; abort before
# publishing instead of silently shipping a Host-only package.
if (-not (Test-Path $BridgePath)) {
    throw "缺少 Bridge 可执行文件: $BridgePath；请先构建 Bridge 或用 -BridgePath 指定，中止打包。"
}
$publish = Join-Path $repo "dist\publish"
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
# Self-contained so internet-cafe machines without a .NET 8 desktop runtime
# can still run; the same $Version is stamped into the Host assembly and
# passed to Inno Setup below so package and program versions cannot drift.
dotnet publish "src\ChineseAiAtc.Host\ChineseAiAtc.Host.csproj" -c Release -r win-x64 --self-contained true -p:Version=$Version -p:FileVersion=$Version -p:InformationalVersion=$Version -o $publish
if ($LASTEXITCODE -ne 0) { throw "dotnet publish 失败。" }
if (Test-Path (Join-Path $repo "data")) {
    Copy-Item (Join-Path $repo "data") (Join-Path $publish "data") -Recurse -Force
}
if (-not (Test-Path (Join-Path $publish "ChineseAiAtc.Host.exe"))) { throw "发布目录缺少 ChineseAiAtc.Host.exe" }
$bridgeDir = Join-Path $publish "bridge"
New-Item -ItemType Directory -Force -Path $bridgeDir | Out-Null
Copy-Item $BridgePath (Join-Path $bridgeDir "ChineseAiAtcBridge.exe") -Force
if (-not (Test-Path (Join-Path $bridgeDir "ChineseAiAtcBridge.exe"))) {
    throw "发布目录缺少 bridge\ChineseAiAtcBridge.exe，中止打包。"
}
& $IsccPath (Join-Path $PSScriptRoot "Chinese-AI-ATC-Pro.iss") "/DAppVersion=$Version"
if ($LASTEXITCODE -ne 0) { throw "Inno Setup 编译失败。" }
$setup = Join-Path $repo "dist\Chinese-AI-ATC-Pro-Setup.exe"
if (-not (Test-Path $setup)) { throw "未生成唯一安装程序 Chinese-AI-ATC-Pro-Setup.exe" }
Get-Item $setup | Select-Object FullName, Length, LastWriteTime
