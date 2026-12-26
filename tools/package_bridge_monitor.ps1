[CmdletBinding()]
param(
    [string]$BridgePath = (Join-Path $PSScriptRoot '..\sdk\out\ci-native\ChineseAiAtcBridge.exe'),
    [string]$OutputRoot = (Join-Path $PSScriptRoot '..\sdk\out\ci-native'),
    [string]$BuildReportPath = (Join-Path $PSScriptRoot '..\sdk\out\ci-native\build-report.json'),
    [string]$CommitSha = $env:CIRCLE_SHA1
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $repoRoot 'src\ChineseAiAtc.Demo\ChineseAiAtc.Demo.csproj'
$BridgePath = [IO.Path]::GetFullPath($BridgePath)
$OutputRoot = [IO.Path]::GetFullPath($OutputRoot)
$BuildReportPath = [IO.Path]::GetFullPath($BuildReportPath)
New-Item -ItemType Directory -Path $OutputRoot -Force | Out-Null

$packageReportPath = Join-Path $OutputRoot 'package-report.json'
$failureDetailsPath = Join-Path $OutputRoot 'package-failure-details.txt'
$transcriptPath = Join-Path $OutputRoot 'package-transcript.log'
$publishDir = Join-Path $OutputRoot 'bridge-monitor-publish'
$packageDir = Join-Path $OutputRoot 'bridge-monitor-win-x64'
$zipPath = Join-Path $OutputRoot 'ChineseAiAtcPro-BridgeMonitor-win-x64.zip'
$monitorProjectName = 'ChineseAiAtc.Demo.exe'
$currentStage = 'initialize'
$transcriptStarted = $false
$report = [ordered]@{
    schemaVersion = 1
    status = 'running'
    commitSha = if ([string]::IsNullOrWhiteSpace($CommitSha)) { 'unknown' } else { $CommitSha }
    target = 'win-x64'
    runtime = 'dotnet-8-self-contained-multi-file'
    startedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    completedAtUtc = $null
    bridgeSha256 = $null
    monitorSha256 = $null
    packageSha256 = $null
    packageBytes = $null
    packageZip = $zipPath
    liveSimulatorValidation = 'not-run-by-ci'
    failureStage = $null
    error = $null
}

function Set-PackageStage([string]$Stage, [string]$Message) {
    $script:currentStage = $Stage
    Write-Output "PACKAGE_STAGE=$Stage"
    if (-not [string]::IsNullOrWhiteSpace($Message)) { Write-Output $Message }
}

function Require-File([string]$Path, [string]$Description) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "$Description was not found: $Path"
    }
}

try {
    try {
        Start-Transcript -Path $transcriptPath -Force -ErrorAction Stop | Out-Null
        $transcriptStarted = $true
    }
    catch {
        Write-Output "PACKAGE_TRANSCRIPT_WARNING=$($_.Exception.Message)"
    }

    Set-PackageStage 'validate_inputs' 'Checking the official SDK Bridge output, build report and monitor project.'
    Require-File $BridgePath 'Official SDK Bridge executable'
    Require-File $BuildReportPath 'Official SDK native build report'
    Require-File $projectPath 'Bridge monitor Demo project'

    $buildReport = Get-Content -LiteralPath $BuildReportPath -Raw | ConvertFrom-Json
    if ($buildReport.status -ne 'success' -or $buildReport.nativeBuildStatus -ne 'passed') {
        throw 'The official SDK build report does not record a successful native Bridge build.'
    }
    if ([string]$buildReport.bridgeSha256 -notmatch '^[A-Fa-f0-9]{64}$') {
        throw 'The official SDK build report has no valid Bridge SHA-256.'
    }

    $bridgeHash = (Get-FileHash -LiteralPath $BridgePath -Algorithm SHA256).Hash
    if (-not [string]::Equals($bridgeHash, [string]$buildReport.bridgeSha256, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'The Bridge executable SHA-256 does not match the official SDK build report.'
    }
    $report.bridgeSha256 = $bridgeHash

    foreach ($path in @($publishDir, $packageDir, $zipPath)) {
        if (Test-Path -LiteralPath $path) {
            Remove-Item -LiteralPath $path -Recurse -Force
        }
    }
    New-Item -ItemType Directory -Path $publishDir -Force | Out-Null
    New-Item -ItemType Directory -Path $packageDir -Force | Out-Null

    Set-PackageStage 'publish_self_contained_win_x64' 'Publishing a multi-file self-contained .NET 8 application; no system .NET install is required.'
    $publishArgs = @(
        'publish', $projectPath,
        '--configuration', 'Release',
        '--runtime', 'win-x64',
        '--self-contained', 'true',
        '-p:PublishSingleFile=false',
        '-p:PublishTrimmed=false',
        '-p:DebugType=None',
        '-p:DebugSymbols=false',
        '--output', $publishDir
    )
    & dotnet @publishArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Self-contained Windows publish failed with exit code $LASTEXITCODE."
    }

    Set-PackageStage 'verify_publish_output' 'Verifying apphost, managed entry assembly, runtime and airport data.'
    foreach ($required in @(
        $monitorProjectName,
        'ChineseAiAtc.Demo.dll',
        'ChineseAiAtc.Demo.deps.json',
        'ChineseAiAtc.Demo.runtimeconfig.json',
        'coreclr.dll',
        'hostfxr.dll',
        'hostpolicy.dll',
        'System.Private.CoreLib.dll',
        'data\airport-catalog.json',
        'data\msfs-airport-mapping.json'
    )) {
        Require-File (Join-Path $publishDir $required) "Self-contained publish output: $required"
    }

    Set-PackageStage 'assemble_package' 'Copying the self-contained monitor, official SDK Bridge and project airport data.'
    Copy-Item -Path (Join-Path $publishDir '*') -Destination $packageDir -Recurse -Force
    Copy-Item -LiteralPath $BridgePath -Destination (Join-Path $packageDir 'ChineseAiAtcBridge.exe') -Force

    $launcher = @'
@echo off
setlocal
pushd "%~dp0"
if not exist "ChineseAiAtc.Demo.exe" (
  echo Missing ChineseAiAtc.Demo.exe. Re-extract the complete package.
  set "RESULT=66"
  goto :finish
)
if not exist "ChineseAiAtcBridge.exe" (
  echo Missing ChineseAiAtcBridge.exe. Re-extract the complete package.
  set "RESULT=66"
  goto :finish
)
echo Chinese AI ATC Pro - MSFS 2024 read-only Bridge monitor
echo Start MSFS 2024 and load into a flight before collecting live telemetry.
echo This tool does not write COM frequencies or control the aircraft.
echo.
"ChineseAiAtc.Demo.exe" bridge-monitor "%~dp0ChineseAiAtcBridge.exe" %*
set "RESULT=%ERRORLEVEL%"
if "%RESULT%"=="0" (
  echo Monitor finished after observing valid SimConnect telemetry.
) else if "%RESULT%"=="2" (
  echo No valid telemetry was observed during this run. Check that MSFS 2024 is running.
) else (
  echo Monitor exited with code %RESULT%.
)
:finish
echo.
echo Press any key to close this window.
pause >nul
popd
exit /b %RESULT%
'@
    Set-Content -LiteralPath (Join-Path $packageDir 'Start-Bridge-Monitor.cmd') -Value $launcher -Encoding ASCII

    $readme = @'
Chinese AI ATC Pro - MSFS 2024 Bridge Monitor (Windows x64)

START
1. Extract the complete ZIP to a normal local folder.
2. Start Microsoft Flight Simulator 2024 and load into a flight.
3. Double-click Start-Bridge-Monitor.cmd.
4. To limit the observation period, run:
   Start-Bridge-Monitor.cmd --duration-seconds 120

The monitor writes a JSONL report under:
%LOCALAPPDATA%\ChineseAiAtcPro\diagnostics

SAFETY
- Read-only observation only.
- Does not write COM frequencies.
- Does not send aircraft controls.
- Does not close Microsoft Flight Simulator.
- Does not approve airport facility or scenery evidence.

REQUIREMENTS
- Windows x64.
- Microsoft Flight Simulator 2024 installed and running.
- A working MSFS 2024 SimConnect runtime on this PC.
- No separate .NET runtime installation is required; the monitor is self-contained.

The package includes this project's Bridge executable and monitor application.
It does not include the Microsoft Flight Simulator SDK installer, SDK headers,
or SDK import libraries.

A successful package build is not live simulator acceptance. Actual SimConnect,
CommBus and Coherent METAR provider behavior must be verified in MSFS 2024.
'@
    Set-Content -LiteralPath (Join-Path $packageDir 'README-运行说明.txt') -Value $readme -Encoding UTF8

    Set-PackageStage 'smoke_test_published_monitor' 'Running the packaged Windows executable in CLI help mode.'
    $monitorPath = Join-Path $packageDir $monitorProjectName
    $helpOutput = & $monitorPath 'bridge-monitor' '--help' 2>&1
    $helpExitCode = $LASTEXITCODE
    if ($helpExitCode -ne 0 -or (($helpOutput -join [Environment]::NewLine) -notmatch 'bridge-monitor')) {
        throw "The packaged monitor executable failed its bridge-monitor --help smoke test (exit code $helpExitCode). Output: $($helpOutput -join [Environment]::NewLine)"
    }

    Set-PackageStage 'write_package_manifest' 'Writing file hashes and explicitly marking live simulator validation as not run.'
    $catalogPath = Join-Path $packageDir 'data\airport-catalog.json'
    $ledgerPath = Join-Path $packageDir 'data\msfs-airport-mapping.json'
    $resolvedCommitSha = if ([string]::IsNullOrWhiteSpace($CommitSha)) { 'unknown' } else { $CommitSha }
    $manifest = [ordered]@{
        schemaVersion = 1
        packageId = 'chinese-ai-atc-pro-bridge-monitor'
        createdAtUtc = (Get-Date).ToUniversalTime().ToString('o')
        commitSha = $resolvedCommitSha
        target = 'win-x64'
        runtime = 'dotnet-8-self-contained-multi-file'
        simulator = 'Microsoft Flight Simulator 2024'
        bridgeExecutable = 'ChineseAiAtcBridge.exe'
        bridgeSha256 = $bridgeHash
        monitorExecutable = $monitorProjectName
        monitorSha256 = (Get-FileHash -LiteralPath $monitorPath -Algorithm SHA256).Hash
        airportCatalogSha256 = (Get-FileHash -LiteralPath $catalogPath -Algorithm SHA256).Hash
        airportMappingLedgerSha256 = (Get-FileHash -LiteralPath $ledgerPath -Algorithm SHA256).Hash
        liveSimulatorValidation = 'not-run-by-ci'
    }
    $manifestPath = Join-Path $packageDir 'package-manifest.json'
    $manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $manifestPath -Encoding UTF8

    Set-PackageStage 'create_and_verify_zip' 'Creating the ZIP and checking required archive entries.'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory(
        $packageDir,
        $zipPath,
        [System.IO.Compression.CompressionLevel]::Optimal,
        $false
    )
    Require-File $zipPath 'Packaged Windows Bridge monitor ZIP'
    $zipInfo = Get-Item -LiteralPath $zipPath
    if ($zipInfo.Length -lt 1MB) {
        throw "The packaged Windows Bridge monitor ZIP is unexpectedly small ($($zipInfo.Length) bytes)."
    }

    $archive = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        $entryNames = @($archive.Entries | ForEach-Object { $_.FullName.Replace('\', '/') })
        foreach ($required in @(
            $monitorProjectName,
            'ChineseAiAtc.Demo.dll',
            'ChineseAiAtc.Demo.deps.json',
            'ChineseAiAtc.Demo.runtimeconfig.json',
            'coreclr.dll',
            'hostfxr.dll',
            'hostpolicy.dll',
            'System.Private.CoreLib.dll',
            'ChineseAiAtcBridge.exe',
            'Start-Bridge-Monitor.cmd',
            'README-运行说明.txt',
            'package-manifest.json',
            'data/airport-catalog.json',
            'data/msfs-airport-mapping.json'
        )) {
            if ($entryNames -notcontains $required) {
                throw "The ZIP is missing required package entry: $required"
            }
        }
    }
    finally {
        $archive.Dispose()
    }

    $report.status = 'success'
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report.monitorSha256 = $manifest.monitorSha256
    $report.packageSha256 = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash
    $report.packageBytes = $zipInfo.Length
    $report | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $packageReportPath -Encoding UTF8
    Write-Output 'PACKAGE_STATUS=success'
    Write-Output "BRIDGE_SHA256=$bridgeHash"
    Write-Output "PACKAGE_SHA256=$($report.packageSha256)"
    Write-Output "PACKAGE_ZIP=$zipPath"
    Write-Output "PACKAGE_BYTES=$($report.packageBytes)"
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    @(
        "PACKAGE_FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    ) | Set-Content -LiteralPath $failureDetailsPath -Encoding UTF8

    $report | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $packageReportPath -Encoding UTF8
    Write-Output "PACKAGE_STATUS=failed"
    Write-Output "PACKAGE_FAILURE_STAGE=$currentStage"
    Write-Output "PACKAGE_ROOT_CAUSE=$($report.error)"
    throw
}
finally {
    if ($transcriptStarted) {
        Stop-Transcript | Out-Null
    }
}
