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
    bridgeSha256 = $null
    liveSimulatorValidation = 'not_run'
    error = $null
}

function Test-OfficialSdkRoot([string]$Root) {
    if ([string]::IsNullOrWhiteSpace($Root)) { return $false }
    $header = Join-Path $Root 'SimConnect SDK\include\SimConnect.h'
    $library = Join-Path $Root 'SimConnect SDK\lib\SimConnect.lib'
    return (Test-Path -LiteralPath $header -PathType Leaf) -and (Test-Path -LiteralPath $library -PathType Leaf)
}

try {
    New-Item -ItemType Directory -Path $workRoot -Force | Out-Null

    if ([string]::IsNullOrWhiteSpace($SdkRoot)) {
        Write-Host 'Reading the official Microsoft Flight Simulator 2024 SDK manifest.'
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

        Write-Host "Downloading official MSFS 2024 SDK Core package $($report.sdkPackageVersion)."
        Invoke-WebRequest -Uri $downloadUri.AbsoluteUri -OutFile $archivePath -TimeoutSec 1800 -UseBasicParsing
        if (-not (Test-Path -LiteralPath $archivePath -PathType Leaf)) { throw 'The official SDK archive was not created.' }
        if ((Get-Item -LiteralPath $archivePath).Length -lt 1MB) { throw 'The official SDK archive is unexpectedly small.' }
        $report.sdkArchiveSha256 = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash

        Write-Host 'Extracting the official SDK Core installer.'
        Expand-Archive -LiteralPath $archivePath -DestinationPath $extractRoot -Force
        $msiName = [IO.Path]::GetFileNameWithoutExtension($archivePath) + '.msi'
        $msiMatches = @(Get-ChildItem -LiteralPath $extractRoot -Filter $msiName -File -Recurse)
        if ($msiMatches.Count -ne 1) { throw "Expected exactly one official SDK MSI named '$msiName'; found $($msiMatches.Count)." }

        $msi = $msiMatches[0]
        $signature = Get-AuthenticodeSignature -FilePath $msi.FullName
        if ($signature.Status -ne 'Valid') { throw "Official SDK MSI Authenticode validation failed: $($signature.Status) $($signature.StatusMessage)" }
        if ($null -ne $signature.SignerCertificate) { $report.sdkMsiSigner = $signature.SignerCertificate.Subject }

        Write-Host 'Installing the signed official SDK Core package on this temporary Windows runner.'
        $msiArguments = '/i "' + $msi.FullName + '" /qn /norestart /l*v "' + $installerLog + '"'
        $installerProcess = Start-Process -FilePath 'msiexec.exe' -ArgumentList $msiArguments -Wait -PassThru
        if ($installerProcess.ExitCode -notin @(0, 3010)) {
            if (Test-Path -LiteralPath $installerLog) { Get-Content -LiteralPath $installerLog -Tail 80 | ForEach-Object { Write-Host $_ } }
            throw "Official SDK MSI installation failed with exit code $($installerProcess.ExitCode)."
        }

        $programFilesX86 = [Environment]::GetFolderPath([Environment+SpecialFolder]::ProgramFilesX86)
        $candidateRoots = @('C:\MSFS 2024 SDK',(Join-Path $env:ProgramFiles 'MSFS 2024 SDK'),(Join-Path $programFilesX86 'MSFS 2024 SDK')) | Select-Object -Unique
        $SdkRoot = $candidateRoots | Where-Object { Test-OfficialSdkRoot $_ } | Select-Object -First 1
        if ([string]::IsNullOrWhiteSpace($SdkRoot)) {
            throw 'The SDK installer completed, but SimConnect.h and SimConnect.lib were not found in the documented SDK locations.'
        }
    }
    else {
        $SdkRoot = [IO.Path]::GetFullPath($SdkRoot)
        if (-not (Test-OfficialSdkRoot $SdkRoot)) { throw "The supplied SDK root is missing the official SimConnect.h or SimConnect.lib: $SdkRoot" }
    }

    $SdkRoot = [IO.Path]::GetFullPath($SdkRoot)
    if ($SdkRoot -match '["&|<>^%!]') { throw 'The SDK root contains command-shell metacharacters.' }
    $report.sdkRoot = $SdkRoot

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
        ('call "' + $vsDevCmd + '" -arch=x64 -host_arch=x64'),
        'if errorlevel 1 exit /b 1',
        ('powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "' + $buildScript + '" -SdkRoot "' + $SdkRoot + '" -OutDir "' + $outDir + '"'),
        'if errorlevel 1 exit /b 1',
        'exit /b 0'
    )
    [IO.File]::WriteAllLines($cmdPath, $cmdLines, [Text.Encoding]::ASCII)

    Write-Host 'Compiling and linking sdk/bridge.cpp against the official MSFS 2024 SimConnect SDK with MSVC x64.'
    $report.nativeBuildStatus = 'running'
    $nativeArguments = @('/d','/c',('"' + $cmdPath + '"'))
    $nativeProcess = Start-Process -FilePath $env:ComSpec -ArgumentList $nativeArguments -Wait -PassThru -NoNewWindow -RedirectStandardOutput $buildStdoutLog -RedirectStandardError $buildStderrLog
    if ($nativeProcess.ExitCode -ne 0) { throw "Official SDK native Bridge build failed with exit code $($nativeProcess.ExitCode)." }

    $bridgePath = Join-Path $outDir 'YunjiSimConnect.exe'
    if (-not (Test-Path -LiteralPath $bridgePath -PathType Leaf)) { throw 'MSVC reported success but YunjiSimConnect.exe was not produced.' }

    $report.bridgeSha256 = (Get-FileHash -LiteralPath $bridgePath -Algorithm SHA256).Hash
    $report.nativeBuildStatus = 'passed'
    $report.status = 'success'
    Write-Host 'OFFICIAL_SDK_NATIVE_BUILD=PASS'
    Write-Host "SDK_GAME_VERSION=$($report.sdkGameVersion)"
    Write-Host "SDK_PACKAGE_VERSION=$($report.sdkPackageVersion)"
    Write-Host "BRIDGE_SHA256=$($report.bridgeSha256)"
    Write-Host 'LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session).'
}
catch {
    $report.status = 'failed'
    if ($report.nativeBuildStatus -eq 'running') { $report.nativeBuildStatus = 'failed' }
    $report.error = $_.Exception.Message
    Write-Host "OFFICIAL_SDK_NATIVE_BUILD=FAIL: $($report.error)"
    foreach ($logPath in @($installerLog,$buildStdoutLog,$buildStderrLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Write-Host "----- Tail of $logPath -----"
            Get-Content -LiteralPath $logPath -Tail 100 | ForEach-Object { Write-Host $_ }
        }
    }
    throw
}
finally {
    $report.completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
    if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "BUILD_EVIDENCE_REPORT=$reportPath"
}
