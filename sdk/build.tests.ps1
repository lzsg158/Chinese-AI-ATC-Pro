$ErrorActionPreference = 'Stop'

$buildScript = Join-Path $PSScriptRoot 'build.ps1'
$requiredTokens = @(
    'SimConnect_RequestAllFacilities(',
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
$tempRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("ChineseAiAtcSdkBuildTests-" + [guid]::NewGuid().ToString('N'))
$sdkRoot = Join-Path $tempRoot 'sdk'
$simConnectRoot = Join-Path $sdkRoot 'SimConnect SDK'
$includeRoot = Join-Path $simConnectRoot 'include'
$libraryRoot = Join-Path $simConnectRoot 'lib'
$headerPath = Join-Path $includeRoot 'SimConnect.h'
$libraryPath = Join-Path $libraryRoot 'SimConnect.lib'
$outDir = Join-Path $tempRoot 'out'
$originalArch = $env:VSCMD_ARG_TGT_ARCH
$originalSdkRoot = $env:MSFS2024_SDK

try {
    Remove-Item Env:MSFS2024_SDK -ErrorAction SilentlyContinue
    $caught = $false
    $message = ''
    try {
        & $buildScript -SdkRoot '' -OutDir $outDir 2>&1 | Out-Null
    }
    catch {
        $caught = $true
        $message = $_.Exception.Message
    }
    if (-not $caught -or $message -notmatch 'Set MSFS2024_SDK') {
        throw "A missing SDK root did not produce the required configuration error. Error: $message"
    }

    $headerOnlyRoot = Join-Path $tempRoot 'header-only-sdk'
    $headerOnlyInclude = Join-Path $headerOnlyRoot 'SimConnect SDK\include'
    New-Item -ItemType Directory -Path $headerOnlyInclude -Force | Out-Null
    [System.IO.File]::WriteAllText($headerOnlyRoot + '\SimConnect SDK\include\SimConnect.h', ($requiredTokens -join [Environment]::NewLine))
    $caught = $false
    $message = ''
    try {
        & $buildScript -SdkRoot $headerOnlyRoot -OutDir $outDir 2>&1 | Out-Null
    }
    catch {
        $caught = $true
        $message = $_.Exception.Message
    }
    # Header-only SDK is now sufficient: the Bridge loads the SimConnect
    # runtime dynamically from the user's game installation and never links
    # SimConnect.lib, so preflight must pass the file check and fail later
    # at the toolchain gate instead.
    if (-not $caught -or $message -match 'SimConnect.h is absent') {
        throw "A header-only SDK was rejected even though no SimConnect.lib is linked. Error: $message"
    }

    $libraryOnlyRoot = Join-Path $tempRoot 'library-only-sdk'
    $libraryOnlyLib = Join-Path $libraryOnlyRoot 'SimConnect SDK\lib'
    New-Item -ItemType Directory -Path $libraryOnlyLib -Force | Out-Null
    [System.IO.File]::WriteAllBytes($libraryOnlyLib + '\SimConnect.lib', [byte[]]@())
    $caught = $false
    $message = ''
    try {
        & $buildScript -SdkRoot $libraryOnlyRoot -OutDir $outDir 2>&1 | Out-Null
    }
    catch {
        $caught = $true
        $message = $_.Exception.Message
    }
    if (-not $caught -or $message -notmatch 'SimConnect.h is absent') {
        throw "A missing official SimConnect.h was not rejected. Error: $message"
    }

    New-Item -ItemType Directory -Path $includeRoot -Force | Out-Null
    New-Item -ItemType Directory -Path $libraryRoot -Force | Out-Null
    [System.IO.File]::WriteAllBytes($libraryPath, [byte[]]@())
    $env:VSCMD_ARG_TGT_ARCH = 'x64'
    $originalPath = $env:PATH

    foreach ($missingToken in $requiredTokens) {
        $fixtureLines = @($requiredTokens | Where-Object { $_ -ne $missingToken })
        [System.IO.File]::WriteAllText(
            $headerPath,
            ($fixtureLines -join [Environment]::NewLine),
            [System.Text.UTF8Encoding]::new($false)
        )

        $caught = $false
        $message = ''
        try {
            & $buildScript -SdkRoot $sdkRoot -OutDir $outDir 2>&1 | Out-Null
        }
        catch {
            $caught = $true
            $message = $_.Exception.Message
        }

        if (-not $caught) {
            throw "Build preflight unexpectedly accepted a header missing '$missingToken'."
        }

        if ($missingToken -eq 'SimConnect_RequestAllFacilities(') {
            if ($message -notmatch 'SimConnect_RequestAllFacilities is missing') {
                throw "Missing baseline SDK API produced an unexpected error: $message"
            }
        }
        elseif ($message -notlike "*$missingToken*") {
            throw "Missing CommBus token '$missingToken' was not identified: $message"
        }
    }

    [System.IO.File]::WriteAllText(
        $headerPath,
        ($requiredTokens -join [Environment]::NewLine),
        [System.Text.UTF8Encoding]::new($false)
    )

    # Hide any installed compiler so the valid fixture deterministically reaches each toolchain gate.
    $env:PATH = $tempRoot
    $env:VSCMD_ARG_TGT_ARCH = 'x86'
    $caught = $false
    $message = ''
    try {
        & $buildScript -SdkRoot $sdkRoot -OutDir $outDir 2>&1 | Out-Null
    }
    catch {
        $caught = $true
        $message = $_.Exception.Message
    }
    if (-not $caught -or $message -notmatch 'MSVC x64 Native Tools environment') {
        throw "A non-x64 compiler environment was not rejected before compiler discovery. Error: $message"
    }

    $env:VSCMD_ARG_TGT_ARCH = 'x64'
    $caught = $false
    $message = ''
    $capturedOutput = @()
    try {
        & $buildScript -SdkRoot $sdkRoot -OutDir $outDir 2>&1 | ForEach-Object {
            $capturedOutput += [string]$_
        }
    }
    catch {
        $caught = $true
        $message = $_.Exception.Message
    }

    if (-not $caught -or $message -notmatch '(cl\.exe|Visual Studio 2022 x64 Native Tools PowerShell)') {
        throw "A complete fixture did not pass SDK-header and x64 preflight before compiler discovery. Error: $message"
    }
    $capturedText = $capturedOutput -join [Environment]::NewLine
    foreach ($expectedStage in @('validate_sdk_root','validate_simconnect_files','validate_simconnect_api','validate_commbus_api','validate_msvc_architecture','locate_msvc_compiler')) {
        if ($capturedText -notmatch "SDK_BUILD_STAGE=$expectedStage") {
            throw "The SDK build stage marker '$expectedStage' was not emitted before the compiler-availability gate."
        }
    }

    Write-Host 'PASS: SDK build preflight rejects every missing required API token and accepts the complete header contract.'
    Write-Host 'NOTE: Fixture checks validate preflight behavior only; they do not compile the native Bridge or replace the official SDK.'
}
finally {
    if ($null -ne $originalPath) {
        $env:PATH = $originalPath
    }
    if ($null -eq $originalArch) {
        Remove-Item Env:VSCMD_ARG_TGT_ARCH -ErrorAction SilentlyContinue
    }
    else {
        $env:VSCMD_ARG_TGT_ARCH = $originalArch
    }
    if ($null -eq $originalSdkRoot) {
        Remove-Item Env:MSFS2024_SDK -ErrorAction SilentlyContinue
    }
    else {
        $env:MSFS2024_SDK = $originalSdkRoot
    }
    if (Test-Path -LiteralPath $tempRoot) {
        Remove-Item -LiteralPath $tempRoot -Recurse -Force
    }
}
