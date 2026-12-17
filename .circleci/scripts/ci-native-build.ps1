[CmdletBinding()]
param([string]$SdkRoot = $env:MSFS2024_SDK)

$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$ProgressPreference = 'SilentlyContinue'
$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$outDir = Join-Path $repoRoot 'sdk/out/ci-native'
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

$manifestUri = 'https://sdk.flightsimulator.com/msfs2024/files/sdk.json'
$manifestBaseUri = 'https://sdk.flightsimulator.com/msfs2024/files/'
$installerLog = Join-Path $outDir 'sdk-install.log'
$buildStdoutLog = Join-Path $outDir 'native-build.stdout.log'
$buildStderrLog = Join-Path $outDir 'native-build.stderr.log'
$transcriptPath = Join-Path $outDir 'native-build.transcript.log'
$failureDetailsPath = Join-Path $outDir 'failure-details.txt'
$reportPath = Join-Path $outDir 'build-report.json'
$workBase = if ($env:RUNNER_TEMP) { $env:RUNNER_TEMP } else { $env:TEMP }
$workRoot = Join-Path $workBase ('ChineseAiAtcSdkNative-' + [guid]::NewGuid().ToString('N'))

$report = [ordered]@{
    schemaVersion = 1
    status = 'running'
    startedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    completedAtUtc = $null
    sdkManifestUri = $manifestUri
    sdkGameVersion = $null
    sdkPackageVersion = $null
    sdkArchiveSha256 = $null
    sdkMsiSigner = $null
    sdkRoot = $null
    msvcInstallationPath = $null
    nativeBuildStatus = 'not_started'
    nativeBuildExitCode = $null
    msvcEnvironmentExitCode = $null
    sdkBuildExitCode = $null
    nativeCommandStage = $null
    sdkBuildStage = $null
    bridgeSha256 = $null
    currentStage = 'initialization'
    failureStage = $null
    errorType = $null
    errorCategory = $null
    errorPosition = $null
    errorStackTrace = $null
    liveSimulatorValidation = 'not_run'
    error = $null
}

$currentStage = 'initialization'
$transcriptStarted = $false
try {
    Start-Transcript -Path $transcriptPath -Force -ErrorAction Stop | Out-Null
    $transcriptStarted = $true
}
catch {
    Write-Host "TRANSCRIPT_START_WARNING=$($_.Exception.Message)"
}

function Set-BuildStage([string]$Stage, [string]$Message) {
    $script:currentStage = $Stage
    $report.currentStage = $Stage
    Write-Host "BUILD_STAGE=$Stage"
    if (-not [string]::IsNullOrWhiteSpace($Message)) { Write-Host $Message }
}

function Test-OfficialSdkRoot([string]$Root) {
    if ([string]::IsNullOrWhiteSpace($Root)) { return $false }
    $header = Join-Path $Root 'SimConnect SDK\include\SimConnect.h'
    $library = Join-Path $Root 'SimConnect SDK\lib\SimConnect.lib'
    return (Test-Path -LiteralPath $header -PathType Leaf) -and (Test-Path -LiteralPath $library -PathType Leaf)
}

try {
    Set-BuildStage 'prepare' 'Preparing the isolated Windows SDK build workspace.'
    New-Item -ItemType Directory -Path $workRoot -Force | Out-Null

    if ([string]::IsNullOrWhiteSpace($SdkRoot)) {
        Set-BuildStage 'read_sdk_manifest' 'Reading the official Microsoft Flight Simulator 2024 SDK manifest.'
        $manifest = Invoke-RestMethod -Uri $manifestUri -TimeoutSec 60
        $latestEntry = @($manifest.game_versions | Select-Object -First 1)[0]
        if ($null -eq $latestEntry) { throw 'The official MSFS 2024 SDK manifest contains no game_versions entry.' }

        $relativePath = [string]$latestEntry.downloads_menu.'SDK Installer (Core)'.value
        $pathMatch = [regex]::Match($relativePath, '^installers/(?<folder>\d+\.\d+\.\d+)/MSFS2024_SDK_Core_Installer_(?<version>\d+\.\d+\.\d+)\.zip$')
        if (-not $pathMatch.Success) { throw "Unexpected official SDK Core installer path: $relativePath" }

        $downloadUri = [Uri]::new([Uri]$manifestBaseUri, $relativePath)
        if ($downloadUri.Scheme -ne 'https' -or $downloadUri.Host -ne 'sdk.flightsimulator.com') {
            throw 'The official SDK download URI did not match the trusted HTTPS host.'
        }

        $report.sdkGameVersion = [string]$latestEntry.version
        $report.sdkPackageVersion = $pathMatch.Groups['version'].Value
        $archivePath = Join-Path $workRoot ([IO.Path]::GetFileName($downloadUri.AbsolutePath))
        $extractRoot = Join-Path $workRoot 'extracted'

        Set-BuildStage 'download_sdk_archive' "Downloading official MSFS 2024 SDK Core package $($report.sdkPackageVersion)."
        Invoke-WebRequest -Uri $downloadUri.AbsoluteUri -OutFile $archivePath -TimeoutSec 1800 -UseBasicParsing
        if (-not (Test-Path -LiteralPath $archivePath -PathType Leaf)) { throw 'The official SDK archive was not created.' }
        if ((Get-Item -LiteralPath $archivePath).Length -lt 1MB) { throw 'The official SDK archive is unexpectedly small.' }
        $report.sdkArchiveSha256 = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash

        Set-BuildStage 'extract_sdk_archive' 'Extracting the official SDK Core installer.'
        Expand-Archive -LiteralPath $archivePath -DestinationPath $extractRoot -Force
        $msiName = [IO.Path]::GetFileNameWithoutExtension($archivePath) + '.msi'
        $msiMatches = @(Get-ChildItem -LiteralPath $extractRoot -Filter $msiName -File -Recurse)
        if ($msiMatches.Count -ne 1) { throw "Expected exactly one official SDK MSI named '$msiName'; found $($msiMatches.Count)." }

        $msi = $msiMatches[0]
        Set-BuildStage 'verify_sdk_signature' 'Validating the official SDK MSI Authenticode signature.'
        $signature = Get-AuthenticodeSignature -FilePath $msi.FullName
        if ($signature.Status -ne 'Valid') { throw "Official SDK MSI Authenticode validation failed: $($signature.Status) $($signature.StatusMessage)" }
        if ($null -ne $signature.SignerCertificate) { $report.sdkMsiSigner = $signature.SignerCertificate.Subject }

        Set-BuildStage 'install_sdk' 'Installing the signed official SDK Core package on this temporary Windows runner.'
        $msiArguments = '/i "' + $msi.FullName + '" /qn /norestart /l*v "' + $installerLog + '"'
        $installerProcess = Start-Process -FilePath 'msiexec.exe' -ArgumentList $msiArguments -Wait -PassThru
        if ($installerProcess.ExitCode -notin @(0, 3010)) {
            if (Test-Path -LiteralPath $installerLog) { Get-Content -LiteralPath $installerLog -Tail 80 | ForEach-Object { Write-Host $_ } }
            throw "Official SDK MSI installation failed with exit code $($installerProcess.ExitCode)."
        }

        Set-BuildStage 'locate_sdk' 'Locating the installed official SimConnect header and library.'
        $programFilesX86 = [Environment]::GetFolderPath([Environment+SpecialFolder]::ProgramFilesX86)
        $candidateRoots = @('C:\MSFS 2024 SDK',(Join-Path $env:ProgramFiles 'MSFS 2024 SDK'),(Join-Path $programFilesX86 'MSFS 2024 SDK')) | Select-Object -Unique
        $SdkRoot = $candidateRoots | Where-Object { Test-OfficialSdkRoot $_ } | Select-Object -First 1
        if ([string]::IsNullOrWhiteSpace($SdkRoot)) {
            throw 'The SDK installer completed, but SimConnect.h and SimConnect.lib were not found in the documented SDK locations.'
        }
    }
    else {
        Set-BuildStage 'validate_supplied_sdk_root' 'Validating the caller-supplied official SDK root.'
        $SdkRoot = [IO.Path]::GetFullPath($SdkRoot)
        if (-not (Test-OfficialSdkRoot $SdkRoot)) { throw "The supplied SDK root is missing the official SimConnect.h or SimConnect.lib: $SdkRoot" }
    }

    $SdkRoot = [IO.Path]::GetFullPath($SdkRoot)
    if ($SdkRoot -match '["&|<>^%!]') { throw 'The SDK root contains command-shell metacharacters.' }
    $report.sdkRoot = $SdkRoot

    Set-BuildStage 'initialize_msvc' 'Locating Visual Studio 2022 x64 C++ tools.'
    $programFilesX86 = [Environment]::GetFolderPath([Environment+SpecialFolder]::ProgramFilesX86)
    $vswherePath = Join-Path $programFilesX86 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (-not (Test-Path -LiteralPath $vswherePath -PathType Leaf)) { throw 'Visual Studio vswhere.exe was not found.' }

    $vsRootOutput = & $vswherePath -latest -products '*' -requires 'Microsoft.VisualStudio.Component.VC.Tools.x86.x64' -property installationPath
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace(($vsRootOutput | Select-Object -First 1))) {
        throw 'Visual Studio 2022 C++ x64 toolchain was not found.'
    }
    $vsRoot = [string]($vsRootOutput | Select-Object -First 1)
    $vsDevCmd = Join-Path $vsRoot 'Common7\Tools\VsDevCmd.bat'
    if (-not (Test-Path -LiteralPath $vsDevCmd -PathType Leaf)) { throw 'Visual Studio VsDevCmd.bat was not found.' }
    $report.msvcInstallationPath = $vsRoot

    $buildScript = Join-Path $repoRoot 'sdk/build.ps1'
    $cmdPath = Join-Path $workRoot 'build-official-sdk.cmd'
    $cmdLines = @(
        '@echo off',
        'echo NATIVE_COMMAND_STAGE=initialize_msvc',
        ('call "' + $vsDevCmd + '" -arch=x64 -host_arch=x64'),
        'set "VSCMD_EXIT_CODE=%ERRORLEVEL%"',
        'echo MSVC_ENV_EXIT_CODE=%VSCMD_EXIT_CODE%',
        'if not "%VSCMD_EXIT_CODE%"=="0" exit /b 11',
        'echo NATIVE_COMMAND_STAGE=run_sdk_build',
        ('powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "' + $buildScript + '" -SdkRoot "' + $SdkRoot + '" -OutDir "' + $outDir + '"'),
        'set "SDK_BUILD_EXIT_CODE=%ERRORLEVEL%"',
        'echo SDK_BUILD_EXIT_CODE=%SDK_BUILD_EXIT_CODE%',
        'if not "%SDK_BUILD_EXIT_CODE%"=="0" exit /b 21',
        'echo NATIVE_COMMAND_STAGE=completed',
        'exit /b 0'
    )
    [IO.File]::WriteAllLines($cmdPath, $cmdLines, [Text.Encoding]::ASCII)

    Set-BuildStage 'native_compile_link' 'Compiling and linking sdk/bridge.cpp against the official MSFS 2024 SimConnect SDK with MSVC x64.'
    $report.nativeBuildStatus = 'running'
    $nativeArguments = @('/d','/c',('"' + $cmdPath + '"'))
    $nativeProcess = Start-Process -FilePath $env:ComSpec -ArgumentList $nativeArguments -Wait -PassThru -NoNewWindow -RedirectStandardOutput $buildStdoutLog -RedirectStandardError $buildStderrLog
    $report.nativeBuildExitCode = [int]$nativeProcess.ExitCode

    $nativeOutputParts = @()
    if (Test-Path -LiteralPath $buildStdoutLog) { $nativeOutputParts += Get-Content -LiteralPath $buildStdoutLog -Raw }
    if (Test-Path -LiteralPath $buildStderrLog) { $nativeOutputParts += Get-Content -LiteralPath $buildStderrLog -Raw }
    $nativeOutput = $nativeOutputParts -join "`n"

    $commandStageMatches = [regex]::Matches($nativeOutput, '(?m)^NATIVE_COMMAND_STAGE=(?<stage>[A-Za-z0-9_-]+)\s*
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        "NATIVE_COMMAND_STAGE=$($report.nativeCommandStage)"
        "MSVC_ENV_EXIT_CODE=$($report.msvcEnvironmentExitCode)"
        "SDK_BUILD_EXIT_CODE=$($report.sdkBuildExitCode)"
        "SDK_BUILD_STAGE=$($report.sdkBuildStage)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    Write-Host "NATIVE_COMMAND_STAGE=$($report.nativeCommandStage)"
    Write-Host "MSVC_ENV_EXIT_CODE=$($report.msvcEnvironmentExitCode)"
    Write-Host "SDK_BUILD_EXIT_CODE=$($report.sdkBuildExitCode)"
    Write-Host "SDK_BUILD_STAGE=$($report.sdkBuildStage)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($commandStageMatches.Count -gt 0) { $report.nativeCommandStage = $commandStageMatches[$commandStageMatches.Count - 1].Groups['stage'].Value }

    $msvcExitMatch = [regex]::Match($nativeOutput, '(?m)^MSVC_ENV_EXIT_CODE=(?<code>\d+)\s* 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($msvcExitMatch.Success) { $report.msvcEnvironmentExitCode = [int]$msvcExitMatch.Groups['code'].Value }

    $sdkExitMatch = [regex]::Match($nativeOutput, '(?m)^SDK_BUILD_EXIT_CODE=(?<code>\d+)\s* 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($sdkExitMatch.Success) { $report.sdkBuildExitCode = [int]$sdkExitMatch.Groups['code'].Value }

    $sdkStageMatches = [regex]::Matches($nativeOutput, '(?m)^SDK_BUILD_STAGE=(?<stage>[A-Za-z0-9_-]+)\s* 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($sdkStageMatches.Count -gt 0) { $report.sdkBuildStage = $sdkStageMatches[$sdkStageMatches.Count - 1].Groups['stage'].Value }

    if ($nativeProcess.ExitCode -eq 11) {
        Set-BuildStage 'initialize_msvc_environment' 'Visual Studio x64 environment initialization failed; see MSVC_ENV_EXIT_CODE and the native stdout/stderr logs.'
        throw "Visual Studio x64 environment initialization failed with exit code $($report.msvcEnvironmentExitCode)."
    }
    if ($nativeProcess.ExitCode -eq 21) {
        $sdkFailureStage = if ($report.sdkBuildStage) { "sdk_$($report.sdkBuildStage)" } else { 'sdk_build_stage_unknown' }
        Set-BuildStage $sdkFailureStage 'The SDK build script failed; see SDK_BUILD_STAGE and the native stdout/stderr logs.'
        throw "Official SDK build failed at '$sdkFailureStage' with exit code $($report.sdkBuildExitCode)."
    }
    if ($nativeProcess.ExitCode -ne 0) {
        Set-BuildStage 'native_command_unknown' 'The native command wrapper failed before returning a recognized stage-specific exit code.'
        throw "Official SDK native command wrapper failed with unclassified exit code $($nativeProcess.ExitCode)."
    }

    Set-BuildStage 'verify_bridge_output' 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($commandStageMatches.Count -gt 0) { $report.nativeCommandStage = $commandStageMatches[$commandStageMatches.Count - 1].Groups['stage'].Value }

    $msvcExitMatch = [regex]::Match($nativeOutput, '(?m)^MSVC_ENV_EXIT_CODE=(?<code>\d+)\s*
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        "NATIVE_COMMAND_STAGE=$($report.nativeCommandStage)"
        "MSVC_ENV_EXIT_CODE=$($report.msvcEnvironmentExitCode)"
        "SDK_BUILD_EXIT_CODE=$($report.sdkBuildExitCode)"
        "SDK_BUILD_STAGE=$($report.sdkBuildStage)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    Write-Host "NATIVE_COMMAND_STAGE=$($report.nativeCommandStage)"
    Write-Host "MSVC_ENV_EXIT_CODE=$($report.msvcEnvironmentExitCode)"
    Write-Host "SDK_BUILD_EXIT_CODE=$($report.sdkBuildExitCode)"
    Write-Host "SDK_BUILD_STAGE=$($report.sdkBuildStage)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($commandStageMatches.Count -gt 0) { $report.nativeCommandStage = $commandStageMatches[$commandStageMatches.Count - 1].Groups['stage'].Value }

    $msvcExitMatch = [regex]::Match($nativeOutput, '(?m)^MSVC_ENV_EXIT_CODE=(?<code>\d+)\s* 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($msvcExitMatch.Success) { $report.msvcEnvironmentExitCode = [int]$msvcExitMatch.Groups['code'].Value }

    $sdkExitMatch = [regex]::Match($nativeOutput, '(?m)^SDK_BUILD_EXIT_CODE=(?<code>\d+)\s* 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($sdkExitMatch.Success) { $report.sdkBuildExitCode = [int]$sdkExitMatch.Groups['code'].Value }

    $sdkStageMatches = [regex]::Matches($nativeOutput, '(?m)^SDK_BUILD_STAGE=(?<stage>[A-Za-z0-9_-]+)\s* 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($sdkStageMatches.Count -gt 0) { $report.sdkBuildStage = $sdkStageMatches[$sdkStageMatches.Count - 1].Groups['stage'].Value }

    if ($nativeProcess.ExitCode -eq 11) {
        Set-BuildStage 'initialize_msvc_environment' 'Visual Studio x64 environment initialization failed; see MSVC_ENV_EXIT_CODE and the native stdout/stderr logs.'
        throw "Visual Studio x64 environment initialization failed with exit code $($report.msvcEnvironmentExitCode)."
    }
    if ($nativeProcess.ExitCode -eq 21) {
        $sdkFailureStage = if ($report.sdkBuildStage) { "sdk_$($report.sdkBuildStage)" } else { 'sdk_build_stage_unknown' }
        Set-BuildStage $sdkFailureStage 'The SDK build script failed; see SDK_BUILD_STAGE and the native stdout/stderr logs.'
        throw "Official SDK build failed at '$sdkFailureStage' with exit code $($report.sdkBuildExitCode)."
    }
    if ($nativeProcess.ExitCode -ne 0) {
        Set-BuildStage 'native_command_unknown' 'The native command wrapper failed before returning a recognized stage-specific exit code.'
        throw "Official SDK native command wrapper failed with unclassified exit code $($nativeProcess.ExitCode)."
    }

    Set-BuildStage 'verify_bridge_output' 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($msvcExitMatch.Success) { $report.msvcEnvironmentExitCode = [int]$msvcExitMatch.Groups['code'].Value }

    $sdkExitMatch = [regex]::Match($nativeOutput, '(?m)^SDK_BUILD_EXIT_CODE=(?<code>\d+)\s*
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        "NATIVE_COMMAND_STAGE=$($report.nativeCommandStage)"
        "MSVC_ENV_EXIT_CODE=$($report.msvcEnvironmentExitCode)"
        "SDK_BUILD_EXIT_CODE=$($report.sdkBuildExitCode)"
        "SDK_BUILD_STAGE=$($report.sdkBuildStage)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    Write-Host "NATIVE_COMMAND_STAGE=$($report.nativeCommandStage)"
    Write-Host "MSVC_ENV_EXIT_CODE=$($report.msvcEnvironmentExitCode)"
    Write-Host "SDK_BUILD_EXIT_CODE=$($report.sdkBuildExitCode)"
    Write-Host "SDK_BUILD_STAGE=$($report.sdkBuildStage)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($commandStageMatches.Count -gt 0) { $report.nativeCommandStage = $commandStageMatches[$commandStageMatches.Count - 1].Groups['stage'].Value }

    $msvcExitMatch = [regex]::Match($nativeOutput, '(?m)^MSVC_ENV_EXIT_CODE=(?<code>\d+)\s* 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($msvcExitMatch.Success) { $report.msvcEnvironmentExitCode = [int]$msvcExitMatch.Groups['code'].Value }

    $sdkExitMatch = [regex]::Match($nativeOutput, '(?m)^SDK_BUILD_EXIT_CODE=(?<code>\d+)\s* 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($sdkExitMatch.Success) { $report.sdkBuildExitCode = [int]$sdkExitMatch.Groups['code'].Value }

    $sdkStageMatches = [regex]::Matches($nativeOutput, '(?m)^SDK_BUILD_STAGE=(?<stage>[A-Za-z0-9_-]+)\s* 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($sdkStageMatches.Count -gt 0) { $report.sdkBuildStage = $sdkStageMatches[$sdkStageMatches.Count - 1].Groups['stage'].Value }

    if ($nativeProcess.ExitCode -eq 11) {
        Set-BuildStage 'initialize_msvc_environment' 'Visual Studio x64 environment initialization failed; see MSVC_ENV_EXIT_CODE and the native stdout/stderr logs.'
        throw "Visual Studio x64 environment initialization failed with exit code $($report.msvcEnvironmentExitCode)."
    }
    if ($nativeProcess.ExitCode -eq 21) {
        $sdkFailureStage = if ($report.sdkBuildStage) { "sdk_$($report.sdkBuildStage)" } else { 'sdk_build_stage_unknown' }
        Set-BuildStage $sdkFailureStage 'The SDK build script failed; see SDK_BUILD_STAGE and the native stdout/stderr logs.'
        throw "Official SDK build failed at '$sdkFailureStage' with exit code $($report.sdkBuildExitCode)."
    }
    if ($nativeProcess.ExitCode -ne 0) {
        Set-BuildStage 'native_command_unknown' 'The native command wrapper failed before returning a recognized stage-specific exit code.'
        throw "Official SDK native command wrapper failed with unclassified exit code $($nativeProcess.ExitCode)."
    }

    Set-BuildStage 'verify_bridge_output' 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($sdkExitMatch.Success) { $report.sdkBuildExitCode = [int]$sdkExitMatch.Groups['code'].Value }

    $sdkStageMatches = [regex]::Matches($nativeOutput, '(?m)^SDK_BUILD_STAGE=(?<stage>[A-Za-z0-9_-]+)\s*
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        "NATIVE_COMMAND_STAGE=$($report.nativeCommandStage)"
        "MSVC_ENV_EXIT_CODE=$($report.msvcEnvironmentExitCode)"
        "SDK_BUILD_EXIT_CODE=$($report.sdkBuildExitCode)"
        "SDK_BUILD_STAGE=$($report.sdkBuildStage)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    Write-Host "NATIVE_COMMAND_STAGE=$($report.nativeCommandStage)"
    Write-Host "MSVC_ENV_EXIT_CODE=$($report.msvcEnvironmentExitCode)"
    Write-Host "SDK_BUILD_EXIT_CODE=$($report.sdkBuildExitCode)"
    Write-Host "SDK_BUILD_STAGE=$($report.sdkBuildStage)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($commandStageMatches.Count -gt 0) { $report.nativeCommandStage = $commandStageMatches[$commandStageMatches.Count - 1].Groups['stage'].Value }

    $msvcExitMatch = [regex]::Match($nativeOutput, '(?m)^MSVC_ENV_EXIT_CODE=(?<code>\d+)\s* 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($msvcExitMatch.Success) { $report.msvcEnvironmentExitCode = [int]$msvcExitMatch.Groups['code'].Value }

    $sdkExitMatch = [regex]::Match($nativeOutput, '(?m)^SDK_BUILD_EXIT_CODE=(?<code>\d+)\s* 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($sdkExitMatch.Success) { $report.sdkBuildExitCode = [int]$sdkExitMatch.Groups['code'].Value }

    $sdkStageMatches = [regex]::Matches($nativeOutput, '(?m)^SDK_BUILD_STAGE=(?<stage>[A-Za-z0-9_-]+)\s* 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($sdkStageMatches.Count -gt 0) { $report.sdkBuildStage = $sdkStageMatches[$sdkStageMatches.Count - 1].Groups['stage'].Value }

    if ($nativeProcess.ExitCode -eq 11) {
        Set-BuildStage 'initialize_msvc_environment' 'Visual Studio x64 environment initialization failed; see MSVC_ENV_EXIT_CODE and the native stdout/stderr logs.'
        throw "Visual Studio x64 environment initialization failed with exit code $($report.msvcEnvironmentExitCode)."
    }
    if ($nativeProcess.ExitCode -eq 21) {
        $sdkFailureStage = if ($report.sdkBuildStage) { "sdk_$($report.sdkBuildStage)" } else { 'sdk_build_stage_unknown' }
        Set-BuildStage $sdkFailureStage 'The SDK build script failed; see SDK_BUILD_STAGE and the native stdout/stderr logs.'
        throw "Official SDK build failed at '$sdkFailureStage' with exit code $($report.sdkBuildExitCode)."
    }
    if ($nativeProcess.ExitCode -ne 0) {
        Set-BuildStage 'native_command_unknown' 'The native command wrapper failed before returning a recognized stage-specific exit code.'
        throw "Official SDK native command wrapper failed with unclassified exit code $($nativeProcess.ExitCode)."
    }

    Set-BuildStage 'verify_bridge_output' 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($sdkStageMatches.Count -gt 0) { $report.sdkBuildStage = $sdkStageMatches[$sdkStageMatches.Count - 1].Groups['stage'].Value }

    if ($nativeProcess.ExitCode -eq 11) {
        Set-BuildStage 'initialize_msvc_environment' 'Visual Studio x64 environment initialization failed; see MSVC_ENV_EXIT_CODE and the native stdout/stderr logs.'
        throw "Visual Studio x64 environment initialization failed with exit code $($report.msvcEnvironmentExitCode)."
    }
    if ($nativeProcess.ExitCode -eq 21) {
        $sdkFailureStage = if ($report.sdkBuildStage) { "sdk_$($report.sdkBuildStage)" } else { 'sdk_build_stage_unknown' }
        Set-BuildStage $sdkFailureStage 'The SDK build script failed; see SDK_BUILD_STAGE and the native stdout/stderr logs.'
        throw "Official SDK build failed at '$sdkFailureStage' with exit code $($report.sdkBuildExitCode)."
    }
    if ($nativeProcess.ExitCode -ne 0) {
        Set-BuildStage 'native_command_unknown' 'The native command wrapper failed before returning a recognized stage-specific exit code.'
        throw "Official SDK native command wrapper failed with unclassified exit code $($nativeProcess.ExitCode)."
    }

    Set-BuildStage 'verify_bridge_output' 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        "NATIVE_COMMAND_STAGE=$($report.nativeCommandStage)"
        "MSVC_ENV_EXIT_CODE=$($report.msvcEnvironmentExitCode)"
        "SDK_BUILD_EXIT_CODE=$($report.sdkBuildExitCode)"
        "SDK_BUILD_STAGE=$($report.sdkBuildStage)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    Write-Host "NATIVE_COMMAND_STAGE=$($report.nativeCommandStage)"
    Write-Host "MSVC_ENV_EXIT_CODE=$($report.msvcEnvironmentExitCode)"
    Write-Host "SDK_BUILD_EXIT_CODE=$($report.sdkBuildExitCode)"
    Write-Host "SDK_BUILD_STAGE=$($report.sdkBuildStage)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($commandStageMatches.Count -gt 0) { $report.nativeCommandStage = $commandStageMatches[$commandStageMatches.Count - 1].Groups['stage'].Value }

    $msvcExitMatch = [regex]::Match($nativeOutput, '(?m)^MSVC_ENV_EXIT_CODE=(?<code>\d+)\s* 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($msvcExitMatch.Success) { $report.msvcEnvironmentExitCode = [int]$msvcExitMatch.Groups['code'].Value }

    $sdkExitMatch = [regex]::Match($nativeOutput, '(?m)^SDK_BUILD_EXIT_CODE=(?<code>\d+)\s* 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($sdkExitMatch.Success) { $report.sdkBuildExitCode = [int]$sdkExitMatch.Groups['code'].Value }

    $sdkStageMatches = [regex]::Matches($nativeOutput, '(?m)^SDK_BUILD_STAGE=(?<stage>[A-Za-z0-9_-]+)\s* 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
)
    if ($sdkStageMatches.Count -gt 0) { $report.sdkBuildStage = $sdkStageMatches[$sdkStageMatches.Count - 1].Groups['stage'].Value }

    if ($nativeProcess.ExitCode -eq 11) {
        Set-BuildStage 'initialize_msvc_environment' 'Visual Studio x64 environment initialization failed; see MSVC_ENV_EXIT_CODE and the native stdout/stderr logs.'
        throw "Visual Studio x64 environment initialization failed with exit code $($report.msvcEnvironmentExitCode)."
    }
    if ($nativeProcess.ExitCode -eq 21) {
        $sdkFailureStage = if ($report.sdkBuildStage) { "sdk_$($report.sdkBuildStage)" } else { 'sdk_build_stage_unknown' }
        Set-BuildStage $sdkFailureStage 'The SDK build script failed; see SDK_BUILD_STAGE and the native stdout/stderr logs.'
        throw "Official SDK build failed at '$sdkFailureStage' with exit code $($report.sdkBuildExitCode)."
    }
    if ($nativeProcess.ExitCode -ne 0) {
        Set-BuildStage 'native_command_unknown' 'The native command wrapper failed before returning a recognized stage-specific exit code.'
        throw "Official SDK native command wrapper failed with unclassified exit code $($nativeProcess.ExitCode)."
    }

    Set-BuildStage 'verify_bridge_output' 'Verifying the native Bridge executable and calculating its SHA-256 hash.'
    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Set-BuildStage 'completed' 'Official SDK native Bridge compile/link completed successfully.'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $caughtError = $_
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.currentStage = $currentStage
    $report.failureStage = $currentStage
    $report.error = $caughtError.Exception.Message
    $report.errorType = $caughtError.Exception.GetType().FullName
    $report.errorCategory = [string]$caughtError.CategoryInfo
    $report.errorPosition = [string]$caughtError.InvocationInfo.PositionMessage
    $report.errorStackTrace = [string]$caughtError.ScriptStackTrace

    $failureDetails = @(
        "FAILURE_STAGE=$currentStage"
        "ERROR_TYPE=$($report.errorType)"
        "ROOT_CAUSE=$($report.error)"
        "ERROR_CATEGORY=$($report.errorCategory)"
        "ERROR_POSITION=$($report.errorPosition)"
        "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
        ''
        ($caughtError | Format-List * -Force | Out-String)
    )
    $failureDetails | Set-Content -LiteralPath $failureDetailsPath -Encoding utf8

    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=FAIL'
    Write-Host "FAILURE_STAGE=$currentStage"
    Write-Host "ERROR_TYPE=$($report.errorType)"
    Write-Host "ROOT_CAUSE=$($report.error)"
    Write-Host "ERROR_POSITION=$($report.errorPosition)"
    Write-Host "SCRIPT_STACK_TRACE=$($report.errorStackTrace)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    if ($transcriptStarted) {
        try { Stop-Transcript | Out-Null }
        catch { Write-Host "TRANSCRIPT_STOP_WARNING=$($_.Exception.Message)" }
    }
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
    Write-Host "BUILD_TRANSCRIPT=$transcriptPath"
    if (Test-Path -LiteralPath $failureDetailsPath) { Write-Host "BUILD_FAILURE_DETAILS=$failureDetailsPath" }
}
