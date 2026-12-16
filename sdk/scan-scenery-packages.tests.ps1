$ErrorActionPreference = 'Stop'
$scriptPath = Join-Path $PSScriptRoot 'scan-scenery-packages.ps1'
$tempRoot = Join-Path ([IO.Path]::GetTempPath()) ('atc-msfs-scenery-test-' + [guid]::NewGuid().ToString('N'))
$utf8 = New-Object System.Text.UTF8Encoding($false)

function Write-TestJson {
    param([string]$Path, [object]$Value)
    $directory = Split-Path -Parent $Path
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
    [IO.File]::WriteAllText($Path, ($Value | ConvertTo-Json -Depth 10), $utf8)
}

try {
    $community2024 = Join-Path $tempRoot 'Community2024'
    $official2024 = Join-Path $tempRoot 'Official2024\OneStore'
    $community = Join-Path $tempRoot 'Community'

    $airportPackage = Join-Path $community2024 'demo-airport-zbaa-beijing'
    Write-TestJson -Path (Join-Path $airportPackage 'manifest.json') -Value @{
        content_type = 'SCENERY'
        title = 'Beijing Airport Test'
        creator = 'ATC Test'
        package_version = '1.0.0'
        package_order_hint = 'CUSTOM_AIRPORT'
    }
    Write-TestJson -Path (Join-Path $airportPackage 'layout.json') -Value @{
        content = @(
            @{ path = 'AirportServices/ZBAA/Services.xml'; size = 10; date = 0 },
            @{ path = 'scenery/world/scenery/zbaa.bgl'; size = 20; date = 0 }
        )
    }

    $servicesPackage = Join-Path $community2024 'demo-airport-life-zbaa-services'
    Write-TestJson -Path (Join-Path $servicesPackage 'manifest.json') -Value @{
        content_type = 'SCENERY'
        title = 'Beijing Airport Services'
        creator = 'ATC Test'
        package_version = '1.0.0'
        package_order_hint = 'CUSTOM_AIRPORT_LIFE'
    }
    Write-TestJson -Path (Join-Path $servicesPackage 'layout.json') -Value @{
        content = @(@{ path = 'AirportServices/ZBAA/Services.xml'; size = 10; date = 0 })
    }

    $defaultPackage = Join-Path $official2024 'fs-base-airports'
    Write-TestJson -Path (Join-Path $defaultPackage 'manifest.json') -Value @{
        content_type = 'SCENERY'
        title = 'Default Airport Data'
        creator = 'Asobo Studio'
        package_version = '1.0.0'
        package_order_hint = 'GENERIC_AIRPORT'
    }
    Write-TestJson -Path (Join-Path $defaultPackage 'layout.json') -Value @{
        content = @(@{ path = 'scenery/world/scenery/APX00001.bgl'; size = 10; date = 0 })
    }

    $regionalPackage = Join-Path $community 'sample-china-region-scenery'
    Write-TestJson -Path (Join-Path $regionalPackage 'manifest.json') -Value @{
        content_type = 'SCENERY'
        title = 'China Regional Scenery'
        creator = 'ATC Test'
        package_version = '1.0.0'
        package_order_hint = 'CUSTOM_LOCAL_SCENERY'
    }
    Write-TestJson -Path (Join-Path $regionalPackage 'layout.json') -Value @{
        content = @(@{ path = 'scenery/world/scenery/china-region.bgl'; size = 10; date = 0 })
    }

    $userCfg = Join-Path $tempRoot 'UserCfg.opt'
    [IO.File]::WriteAllText($userCfg, ('InstalledPackagesPath "' + $tempRoot + '"' + [Environment]::NewLine), $utf8)
    $jsonPath = Join-Path $tempRoot 'out\package-inventory.json'
    $markdownPath = Join-Path $tempRoot 'out\package-inventory.md'

    $result = & $scriptPath -UserCfgPath $userCfg -OutputPath $jsonPath -MarkdownPath $markdownPath
    if ($result.Status -ne 'complete') { throw "Expected complete package scan, got $($result.Status)." }
    if ($result.PackageCount -ne 4) { throw "Expected 4 packages, got $($result.PackageCount)." }
    if ($result.AirportPackageCandidateCount -ne 2) { throw "Expected 2 airport candidate packages, got $($result.AirportPackageCandidateCount)." }

    $inventory = [IO.File]::ReadAllText($jsonPath, [Text.Encoding]::UTF8) | ConvertFrom-Json
    $airport = @($inventory.Packages | Where-Object { $_.AirportIcaoCandidates -contains 'ZBAA' -and $_.PackageOrderHint -eq 'CUSTOM_AIRPORT' })
    if ($airport.Count -ne 1) { throw "Expected exactly one ZBAA package candidate, got $($airport.Count)." }
    if ($airport[0].PackageClassification -ne 'third-party-airport-package') { throw 'Airport package order hint was not classified correctly.' }
    if ($airport[0].MountState -ne 'unknown-not-exposed-by-folder-inventory') { throw 'Folder inventory must not claim VFS mount state.' }
    if ($airport[0].SceneVerificationStatus -ne 'not-verified') { throw 'Folder inventory must not auto-verify visual scenery.' }

    $default = @($inventory.Packages | Where-Object { $_.PackageOrderHint -eq 'GENERIC_AIRPORT' })
    if ($default.Count -ne 1 -or $default[0].PackageClassification -ne 'default-airport-facility-data') {
        throw 'GENERIC_AIRPORT package classification failed.'
    }
    $regional = @($inventory.Packages | Where-Object { $_.PackageOrderHint -eq 'CUSTOM_LOCAL_SCENERY' })
    if ($regional.Count -ne 1 -or $regional[0].PackageClassification -ne 'third-party-regional-or-world-scenery') {
        throw 'CUSTOM_LOCAL_SCENERY package classification failed.'
    }
    $services = @($inventory.Packages | Where-Object { $_.PackageOrderHint -eq 'CUSTOM_AIRPORT_LIFE' })
    if ($services.Count -ne 1 -or $services[0].PackageClassification -ne 'third-party-airport-services-package') {
        throw 'CUSTOM_AIRPORT_LIFE package classification failed.'
    }

    if (-not (Test-Path -LiteralPath $markdownPath -PathType Leaf)) { throw 'Markdown report was not created.' }

    $missingResult = & $scriptPath -UserCfgPath (Join-Path $tempRoot 'missing.opt') -OutputPath (Join-Path $tempRoot 'out\missing.json') -MarkdownPath (Join-Path $tempRoot 'out\missing.md')
    if ($missingResult.Status -ne 'unavailable') { throw 'Missing UserCfg must not be reported as a complete package scan.' }

    if (($services[0].AirportIcaoCandidates -join ',') -ne 'ZBAA') { throw 'Airport service type was treated as an ICAO candidate.' }

    $testRoot = Join-Path $tempRoot 'incomplete'
    New-Item -ItemType Directory -Path $testRoot -Force | Out-Null
    $options = @{ InstalledPackagesPath = $testRoot; OutputPath = $jsonPath; MarkdownPath = $markdownPath }
    $absent = & $scriptPath @options
    if ($absent.Status -ne 'unavailable' -or $absent.Issues -notcontains 'NO_RECOGNIZED_PACKAGE_ROOTS') {
        throw 'Missing package roots treated as a complete scan.'
    }
    $testCommunity = Join-Path $testRoot 'Community'
    New-Item -ItemType Directory -Path $testCommunity -Force | Out-Null
    $empty = & $scriptPath @options
    if ($empty.Status -ne 'empty' -or $empty.PackageCount -ne 0) { throw 'Empty package root misclassified.' }

    $broken = Join-Path $testCommunity 'broken-scenery'
    Write-TestJson -Path (Join-Path $broken 'layout.json') -Value @{
        content = @(@{ path = 'AirportServices/TSTA/test.xml' }, @{ size = 100 })
    }
    $withoutManifest = & $scriptPath @options
    if ($withoutManifest.Status -ne 'partial' -or $withoutManifest.Issues -notcontains 'MISSING_MANIFEST:broken-scenery' -or
        $withoutManifest.Issues -notcontains 'INVALID_LAYOUT:broken-scenery' -or $withoutManifest.AirportPackageCandidateCount -ne 0) {
        throw 'Incomplete metadata or a partially parsed airport code was trusted.'
    }
    $manifestFile = Join-Path $broken 'manifest.json'
    [IO.File]::WriteAllText($manifestFile, '{', $utf8)
    [IO.File]::Delete((Join-Path $broken 'layout.json'))
    $damaged = & $scriptPath @options
    if ($damaged.Status -ne 'partial' -or $damaged.Issues -notcontains 'INVALID_MANIFEST:broken-scenery' -or
        $damaged.Issues -notcontains 'MISSING_LAYOUT:broken-scenery') { throw 'Damaged manifest not diagnosed.' }
    if (-not [IO.File]::ReadAllText($markdownPath).Contains('INVALID_MANIFEST:broken-scenery')) { throw 'Missing diagnostics.' }
    Write-TestJson -Path $manifestFile -Value @{ content_type = 'SCENERY' }
    Write-TestJson -Path (Join-Path $broken 'layout.json') -Value @{ content = @() }
    $repaired = & $scriptPath @options
    if ($repaired.Status -ne 'complete' -or $repaired.Issues.Count -ne 0) { throw 'Stale package errors after repair.' }
    Write-Host 'MSFS scenery package inventory tests passed.'
}
finally {
    if (Test-Path -LiteralPath $tempRoot) {
        Remove-Item -LiteralPath $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}
