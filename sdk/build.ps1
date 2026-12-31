[CmdletBinding()]
param(
    [string]$SdkRoot = $env:MSFS2024_SDK,
    [string]$OutDir = (Join-Path $PSScriptRoot 'out')
)
$ErrorActionPreference = 'Stop'

function Write-BuildStage([string]$Stage, [string]$Message) {
    Write-Output "SDK_BUILD_STAGE=$Stage"
    if (-not [string]::IsNullOrWhiteSpace($Message)) { Write-Output $Message }
}

Write-BuildStage 'validate_sdk_root' 'Checking the official MSFS 2024 SDK root.'
if (-not $SdkRoot) {
    throw 'Set MSFS2024_SDK to the installed Microsoft Flight Simulator 2024 SDK root, or pass -SdkRoot.'
}
Write-BuildStage 'validate_simconnect_files' 'Checking the official SimConnect header (types only; the runtime DLL is loaded dynamically from the user''s own MSFS 2024 installation, never linked or bundled).'
$simRoot = Join-Path $SdkRoot 'SimConnect SDK'
$headers = Join-Path $simRoot 'include'
$header = Join-Path $headers 'SimConnect.h'
if (-not (Test-Path -LiteralPath $header -PathType Leaf)) {
    throw 'Official MSFS2024 SimConnect.h is absent. No external fallback is used.'
}
Write-BuildStage 'validate_simconnect_api' 'Checking the minimum MSFS 2024 SimConnect API version.'
if (-not (Select-String -LiteralPath $header -Pattern '\bSimConnect_RequestAllFacilities\s*\(' -Quiet)) {
    throw 'MSFS 2024 SimConnect SDK 1.4.1 or newer is required (Sim Update 3+): SimConnect_RequestAllFacilities is missing.'
}
Write-BuildStage 'validate_commbus_api' 'Checking the required official CommBus API definitions.'
$requiredCommBusTokens = @(
    'SIMCONNECT_RECV_ID_COMM_BUS',
    'SIMCONNECT_RECV_COMM_BUS',
    'SIMCONNECT_RECV_LIST_TEMPLATE',
    'SimConnect_SubscribeToCommBusEvent',
    'SimConnect_CallCommBusEvent',
    'SIMCONNECT_COMM_BUS_BROADCAST_TO_JS',
    'SIMCONNECT_STRINGV',
    'dwEntryNumber',
    'dwOutOf',
    'uEventID',
    'rgData'
)
$missingCommBusTokens = @()
foreach ($token in $requiredCommBusTokens) {
    if (-not (Select-String -LiteralPath $header -SimpleMatch -Pattern $token -Quiet)) {
        $missingCommBusTokens += $token
    }
}
if ($missingCommBusTokens.Count -gt 0) {
    throw "MSFS 2024 SimConnect SDK header is missing required CommBus definitions: $($missingCommBusTokens -join ', '). No fallback header or mock is used."
}
Write-BuildStage 'validate_msvc_architecture' 'Checking that the active MSVC target architecture is x64.'
if ($env:VSCMD_ARG_TGT_ARCH -ne 'x64') {
    throw 'An MSVC x64 Native Tools environment is required.'
}
Write-BuildStage 'locate_msvc_compiler' 'Locating cl.exe in the initialized Visual Studio x64 environment.'
if (-not (Get-Command cl.exe -ErrorAction SilentlyContinue)) {
    throw 'Run from Visual Studio 2022 x64 Native Tools PowerShell or initialise the official MSVC x64 environment.'
}
$OutDir = [IO.Path]::GetFullPath($OutDir)
New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
Write-BuildStage 'compile_and_link' 'Compiling and linking bridge.cpp against the official SimConnect SDK.'
$source = Join-Path $PSScriptRoot 'bridge.cpp'
$executable = Join-Path $OutDir 'ChineseAiAtcBridge.exe'
$object = Join-Path $OutDir 'bridge.obj'
# No SimConnect.lib: bridge.cpp resolves every SimConnect export at runtime
# via LoadLibraryExW from the user's own game/SDK installation.
& cl.exe /nologo /std:c++20 /utf-8 /O2 /EHsc /MT /W4 "/I$headers" "/Fo$object" "/Fe$executable" $source /link /MACHINE:X64 shlwapi.lib user32.lib ws2_32.lib advapi32.lib
if ($LASTEXITCODE -ne 0) { throw "MSVC native bridge compile/link failed: $LASTEXITCODE" }
Write-BuildStage 'verify_runtime_imports' 'Checking that Bridge has no static SimConnect DLL dependency.'
$imports = & dumpbin.exe /DEPENDENTS $executable 2>&1
if ($LASTEXITCODE -ne 0) { throw "Unable to inspect native Bridge imports: $LASTEXITCODE" }
$imports | Write-Output
if (($imports -join "`n") -match '(?im)^\s*SimConnect(?:_internal)?\.dll\s*$') {
    throw 'Bridge unexpectedly imports a SimConnect DLL. The player must not need an SDK or a manually installed DLL.'
}
Write-BuildStage 'completed' 'Official SDK native Bridge compile/link completed; no static SimConnect DLL dependency.'
$sha = [System.Security.Cryptography.SHA256]::Create()
try {
    $stream = [System.IO.File]::OpenRead($executable)
    try {
        $hash = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '').ToLowerInvariant()
    } finally {
        $stream.Dispose()
    }
} finally {
    $sha.Dispose()
}
Write-Output ("SHA256: " + $hash)
