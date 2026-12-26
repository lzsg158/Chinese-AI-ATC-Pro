param(
    [Parameter(Mandatory = $true)][string]$IsccPath,
    [string]$Version = "0.1.0"
)
# Build the single Windows installer Chinese-AI-ATC-Pro-Setup.exe.
# Requires Windows, .NET 8 SDK, and Inno Setup 6. Not verified on this Linux dev host.
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
Set-Location $repo
if (-not (Test-Path $IsccPath)) { throw "找不到 ISCC.exe: $IsccPath" }
$publish = Join-Path $repo "dist\publish"
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
dotnet publish "src\ChineseAiAtc.Host\ChineseAiAtc.Host.csproj" -c Release -r win-x64 --self-contained false -o $publish
if ($LASTEXITCODE -ne 0) { throw "dotnet publish 失败。" }
if (Test-Path (Join-Path $repo "data")) {
    Copy-Item (Join-Path $repo "data") (Join-Path $publish "data") -Recurse -Force
}
if (-not (Test-Path (Join-Path $publish "ChineseAiAtc.Host.exe"))) { throw "发布目录缺少 ChineseAiAtc.Host.exe" }
& $IsccPath (Join-Path $PSScriptRoot "Chinese-AI-ATC-Pro.iss") "/DAppVersion=$Version"
if ($LASTEXITCODE -ne 0) { throw "Inno Setup 编译失败。" }
$setup = Join-Path $repo "dist\Chinese-AI-ATC-Pro-Setup.exe"
if (-not (Test-Path $setup)) { throw "未生成唯一安装程序 Chinese-AI-ATC-Pro-Setup.exe" }
Get-Item $setup | Select-Object FullName, Length, LastWriteTime
