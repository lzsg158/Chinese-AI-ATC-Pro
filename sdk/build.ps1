[CmdletBinding()]
param(
    [string]$SdkRoot = $env:MSFS2024_SDK,
    [string]$OutDir = (Join-Path $PSScriptRoot 'out')
)
$ErrorActionPreference = 'Stop'
if (-not $SdkRoot) {
    throw 'Set MSFS2024_SDK to the installed Microsoft Flight Simulator 2024 SDK root, or pass -SdkRoot.'
}
$simRoot = Join-Path $SdkRoot 'SimConnect SDK'
$headers = Join-Path $simRoot 'include'
$header = Join-Path $headers 'SimConnect.h'
$library = Join-Path $simRoot 'lib\SimConnect.lib'
if (-not (Test-Path -LiteralPath $header -PathType Leaf) -or
    -not (Test-Path -LiteralPath $library -PathType Leaf)) {
    throw 'Official MSFS2024 SimConnect.h or SimConnect.lib is absent. No external fallback is used.'
}
if (-not (Select-String -LiteralPath $header -Pattern '\bSimConnect_RequestAllFacilities\s*\(' -Quiet)) {
    throw 'MSFS 2024 SimConnect SDK 1.4.1 or newer is required (Sim Update 3+): SimConnect_RequestAllFacilities is missing.'
}
if (-not (Get-Command cl.exe -ErrorAction SilentlyContinue)) {
    throw 'Run from Visual Studio 2022 x64 Native Tools PowerShell or initialise the official MSVC x64 environment.'
}
if ($env:VSCMD_ARG_TGT_ARCH -ne 'x64') {
    throw 'An MSVC x64 Native Tools environment is required.'
}
$OutDir = [IO.Path]::GetFullPath($OutDir)
New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
$source = Join-Path $PSScriptRoot 'bridge.cpp'
$executable = Join-Path $OutDir 'YunjiSimConnect.exe'
$object = Join-Path $OutDir 'bridge.obj'
& cl.exe /nologo /std:c++20 /utf-8 /O2 /EHsc /MT /W4 "/I$headers" "/Fo$object" "/Fe$executable" $source /link /MACHINE:X64 $library shlwapi.lib user32.lib ws2_32.lib
if ($LASTEXITCODE -ne 0) { throw "MSVC native bridge compile/link failed: $LASTEXITCODE" }
Get-FileHash -Algorithm SHA256 -LiteralPath $executable
