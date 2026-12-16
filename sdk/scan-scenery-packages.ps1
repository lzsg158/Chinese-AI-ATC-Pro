[CmdletBinding()]
param(
    [string]$UserCfgPath,
    [string]$InstalledPackagesPath,
    [string]$OutputPath = (Join-Path $PSScriptRoot 'out\msfs-scenery-package-inventory.json'),
    [string]$MarkdownPath = (Join-Path $PSScriptRoot 'out\msfs-scenery-package-inventory.md')
)
$ErrorActionPreference = 'Stop'
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)

function Get-ObjectPropertyValue {
    param([object]$Object, [string[]]$Names)
    if ($null -eq $Object) { return $null }
    foreach ($name in $Names) {
        $property = $Object.PSObject.Properties | Where-Object { $_.Name -ieq $name } | Select-Object -First 1
        if ($null -ne $property) { return $property.Value }
    }
    return $null
}

function Resolve-UserCfgPath {
    param([string]$RequestedPath)
    if (-not [string]::IsNullOrWhiteSpace($RequestedPath)) {
        if (Test-Path -LiteralPath $RequestedPath -PathType Leaf) { return [IO.Path]::GetFullPath($RequestedPath) }
        return $null
    }
    $candidates = @()
    if ($env:APPDATA) { $candidates += Join-Path $env:APPDATA 'Microsoft Flight Simulator 2024\UserCfg.opt' }
    if ($env:LOCALAPPDATA) { $candidates += Join-Path $env:LOCALAPPDATA 'Packages\Microsoft.Limitless_8wekyb3d8bbwe\LocalCache\UserCfg.opt' }
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { return [IO.Path]::GetFullPath($candidate) }
    }
    return $null
}

function Read-InstalledPackagesPath {
    param([string]$Path)
    if ([string]::IsNullOrWhiteSpace($Path) -or -not (Test-Path -LiteralPath $Path -PathType Leaf)) { return $null }
    foreach ($line in [IO.File]::ReadAllLines($Path)) {
        if ($line -match '^\s*InstalledPackagesPath\s+"(?<path>[^"]+)"\s*$') {
            return [Environment]::ExpandEnvironmentVariables($Matches.path.Trim())
        }
    }
    return $null
}

function Test-PackageFolder {
    param([string]$Path)
    return ((Test-Path -LiteralPath (Join-Path $Path 'manifest.json') -PathType Leaf) -or
        (Test-Path -LiteralPath (Join-Path $Path 'layout.json') -PathType Leaf))
}

function Get-PackageDirectories {
    param([string]$RootPath)
    $packagePaths = New-Object System.Collections.Generic.List[string]
    if (-not (Test-Path -LiteralPath $RootPath -PathType Container)) { return ,$packagePaths.ToArray() }
    try {
        $children = @(Get-ChildItem -LiteralPath $RootPath -Directory -Force -ErrorAction Stop)
    } catch {
        $issues.Add("UNREADABLE_PACKAGE_ROOT:$RootPath")
        return ,$packagePaths.ToArray()
    }
    foreach ($child in $children) {
        if (Test-PackageFolder -Path $child.FullName) {
            $packagePaths.Add([IO.Path]::GetFullPath($child.FullName))
            continue
        }
        try {
            $nested = @(Get-ChildItem -LiteralPath $child.FullName -Directory -Force -ErrorAction Stop)
        } catch {
            $issues.Add("UNREADABLE_PACKAGE_DIRECTORY:$($child.FullName)")
            continue
        }
        foreach ($grandchild in $nested) {
            if (Test-PackageFolder -Path $grandchild.FullName) {
                $packagePaths.Add([IO.Path]::GetFullPath($grandchild.FullName))
            }
        }
    }
    return ,@($packagePaths.ToArray() | Sort-Object -Unique)
}

function Get-PackageClassification {
    param([string]$PackageOrderHint, [string]$ContentType, [int]$AirportIcaoCandidateCount)
    switch ($PackageOrderHint.ToUpperInvariant()) {
        'GENERIC_AIRPORT' { return 'default-airport-facility-data' }
        'BESPOKE_AIRPORT' { return 'default-airport-override-data' }
        'CUSTOM_AIRPORT_LIFE' { return 'third-party-airport-services-package' }
        { $_ -in @('CUSTOM_AIRPORT', 'CUSTOM_AIRPORT_PATCH', 'GENERIC_AIRPORT_PATCH', 'BESPOKE_AIRPORT_PATCH') } {
            return 'third-party-airport-package'
        }
        'GENERIC_SCENERY' { return 'default-generic-scenery-data' }
        { $_ -in @('CUSTOM_LOCAL_SCENERY', 'CUSTOM_WORLD_SCENERY') } {
            return 'third-party-regional-or-world-scenery'
        }
        { $_ -in @('GENERIC_SCENERY_PATCH', 'CUSTOM_SCENERY_PATCH') } {
            return 'third-party-scenery-patch'
        }
        default {
            if ($AirportIcaoCandidateCount -gt 0) { return 'airport-package-candidate' }
            if ($ContentType -eq 'SCENERY') { return 'scenery-package-unclassified' }
            return 'non-airport-package'
        }
    }
}

function ConvertTo-MarkdownCell {
    param([object]$Value)
    return ([string]$Value).Replace('|', '\|').Replace([string][char]13, ' ').Replace([string][char]10, ' ')
}

$issues = New-Object System.Collections.Generic.List[string]
$resolvedUserCfgPath = Resolve-UserCfgPath -RequestedPath $UserCfgPath
$resolvedPackagesPath = $InstalledPackagesPath
if ([string]::IsNullOrWhiteSpace($resolvedPackagesPath)) {
    if ($null -eq $resolvedUserCfgPath) {
        $issues.Add('MSFS2024_USERCFG_NOT_FOUND')
    }
    else {
        $resolvedPackagesPath = Read-InstalledPackagesPath -Path $resolvedUserCfgPath
        if ([string]::IsNullOrWhiteSpace($resolvedPackagesPath)) { $issues.Add('INSTALLED_PACKAGES_PATH_NOT_FOUND_IN_USERCFG') }
    }
}
if (-not [string]::IsNullOrWhiteSpace($resolvedPackagesPath)) {
    $resolvedPackagesPath = [IO.Path]::GetFullPath([Environment]::ExpandEnvironmentVariables($resolvedPackagesPath))
}

$rootDefinitions = New-Object System.Collections.Generic.List[object]
$rootSpecs = @(
    @{ Source = 'Community'; Origin = 'community-user-package' },
    @{ Source = 'Community2024'; Origin = 'community-user-package' },
    @{ Source = 'Official'; Origin = 'official-or-marketplace-package' },
    @{ Source = 'Official2020'; Origin = 'official-or-marketplace-package' },
    @{ Source = 'Official2024'; Origin = 'official-or-marketplace-package' },
    @{ Source = 'StreamedPackages'; Origin = 'streamed-cache-package' }
)
foreach ($spec in $rootSpecs) {
    $rootPath = ''
    if (-not [string]::IsNullOrWhiteSpace($resolvedPackagesPath)) {
        $rootPath = Join-Path $resolvedPackagesPath $spec.Source
    }
    $rootDefinitions.Add([pscustomobject]@{
        Source = $spec.Source
        Origin = $spec.Origin
        Path = $rootPath
    })
}

$rootResults = New-Object System.Collections.Generic.List[object]
$packages = New-Object System.Collections.Generic.List[object]
$seenPackagePaths = New-Object 'System.Collections.Generic.HashSet[string]' -ArgumentList ([StringComparer]::OrdinalIgnoreCase)
foreach ($root in $rootDefinitions) {
    $rootExists = -not [string]::IsNullOrWhiteSpace($root.Path) -and (Test-Path -LiteralPath $root.Path -PathType Container)
    $rootStatus = [pscustomobject]@{ Source = $root.Source; Path = $root.Path; Status = 'not-present' }
    $rootResults.Add($rootStatus)
    if (-not $rootExists) { continue }

    $before = $issues.Count
    $directories = Get-PackageDirectories -RootPath $root.Path
    $rootStatus.Status = if ($issues.Count -gt $before) { 'partial' } else { 'scanned' }
    foreach ($packagePath in $directories) {
        if (-not $seenPackagePaths.Add($packagePath)) { continue }
        $packageName = Split-Path -Leaf $packagePath
        $manifestPath = Join-Path $packagePath 'manifest.json'
        $layoutPath = Join-Path $packagePath 'layout.json'
        $manifestStatus = 'missing'
        $layoutStatus = 'missing'
        $manifest = $null
        $layoutPaths = New-Object System.Collections.Generic.List[string]

        if (Test-Path -LiteralPath $manifestPath -PathType Leaf) {
            try {
                $manifest = [IO.File]::ReadAllText($manifestPath, [Text.Encoding]::UTF8) | ConvertFrom-Json -ErrorAction Stop
                if ($manifest -isnot [pscustomobject]) { throw 'Invalid manifest object.' }
                $manifestStatus = 'readable'
            }
            catch {
                $manifest = $null
                $manifestStatus = 'invalid'
                $issues.Add("INVALID_MANIFEST:$packageName")
            }
        }
        if (Test-Path -LiteralPath $layoutPath -PathType Leaf) {
            try {
                $rawLayout = [IO.File]::ReadAllText($layoutPath, [Text.Encoding]::UTF8).Trim()
                if ($rawLayout.StartsWith('[')) {
                    $layoutEntries = @($rawLayout | ConvertFrom-Json -ErrorAction Stop)
                } else {
                    $layout = $rawLayout | ConvertFrom-Json -ErrorAction Stop
                    if ($layout.content -isnot [array]) { throw 'Layout content list missing.' }
                    $layoutEntries = $layout.content
                }
                foreach ($entry in $layoutEntries) {
                    $entryPath = Get-ObjectPropertyValue -Object $entry -Names @('path', 'Path')
                    if ($entryPath -isnot [string] -or [string]::IsNullOrWhiteSpace($entryPath)) { throw 'Invalid layout entry.' }
                    $layoutPaths.Add($entryPath.Replace('\', '/'))
                }
                $layoutStatus = 'readable'
            }
            catch {
                $layoutPaths.Clear()
                $layoutStatus = 'invalid'
                $issues.Add("INVALID_LAYOUT:$packageName")
            }
        }

        if ($manifestStatus -eq 'missing') { $issues.Add("MISSING_MANIFEST:$packageName") }
        if ($layoutStatus -eq 'missing') { $issues.Add("MISSING_LAYOUT:$packageName") }

        $airportCodes = New-Object 'System.Collections.Generic.HashSet[string]' -ArgumentList ([StringComparer]::OrdinalIgnoreCase)
        if ($packageName -match '(?i)(?:^|-)airport-(?:life-)?([A-Z0-9]{4,8})(?:-|$)') {
            [void]$airportCodes.Add($Matches[1].ToUpperInvariant())
        }
        foreach ($layoutEntryPath in $layoutPaths) {
            if ($layoutEntryPath -match '(?i)(?:^|/)AirportServices/([A-Z0-9]{4,8})(?:/|$)') {
                [void]$airportCodes.Add($Matches[1].ToUpperInvariant())
            }
        }

        $title = [string](Get-ObjectPropertyValue -Object $manifest -Names @('title', 'Title'))
        $creator = [string](Get-ObjectPropertyValue -Object $manifest -Names @('creator', 'Creator'))
        $contentType = ([string](Get-ObjectPropertyValue -Object $manifest -Names @('content_type', 'contentType', 'ContentType'))).ToUpperInvariant()
        $packageVersion = [string](Get-ObjectPropertyValue -Object $manifest -Names @('package_version', 'packageVersion', 'Version'))
        $packageOrderHint = ([string](Get-ObjectPropertyValue -Object $manifest -Names @('package_order_hint', 'packageOrderHint', 'PackageOrderHint'))).ToUpperInvariant()
        $airportCodeArray = @($airportCodes | Sort-Object)
        $classification = Get-PackageClassification -PackageOrderHint $packageOrderHint -ContentType $contentType -AirportIcaoCandidateCount $airportCodeArray.Count
        $reparsePoint = ((Get-Item -LiteralPath $packagePath -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0

        $packages.Add([pscustomobject]@{
            PackageId = $packageName
            PackagePath = $packagePath
            PackageRootSource = $root.Source
            PackageOrigin = $root.Origin
            PackageFolderPresent = $true
            IsReparsePoint = $reparsePoint
            ManifestStatus = $manifestStatus
            LayoutStatus = $layoutStatus
            Title = $title
            Creator = $creator
            ContentType = $contentType
            PackageVersion = $packageVersion
            PackageOrderHint = $packageOrderHint
            PackageClassification = $classification
            AirportIcaoCandidates = $airportCodeArray
            LayoutFileCount = $layoutPaths.Count
            MountState = 'unknown-not-exposed-by-folder-inventory'
            SceneVerificationStatus = 'not-verified'
        })
    }
}

if (-not [string]::IsNullOrWhiteSpace($resolvedPackagesPath) -and (Test-Path -LiteralPath $resolvedPackagesPath -PathType Container)) {
    if ($issues.Count -gt 0) {
        $scanStatus = 'partial'
    } elseif (@($rootResults | Where-Object { $_.Status -eq 'scanned' }).Count -eq 0) {
        $scanStatus = 'unavailable'
        $issues.Add('NO_RECOGNIZED_PACKAGE_ROOTS')
    } elseif ($packages.Count -eq 0) {
        $scanStatus = 'empty'
        $issues.Add('NO_DISCOVERABLE_PACKAGES')
    } else {
        $scanStatus = 'complete'
    }
}
else {
    $scanStatus = 'unavailable'
    $issues.Add('INSTALLED_PACKAGES_PATH_UNAVAILABLE')
}

$packageArray = @($packages.ToArray() | Sort-Object PackageRootSource, PackageId)
$airportPackageCandidateCount = @($packageArray | Where-Object { $_.AirportIcaoCandidates.Count -gt 0 }).Count
$inventory = [pscustomobject]@{
    SchemaVersion = 1
    Simulator = 'Microsoft Flight Simulator 2024'
    Source = 'LOCAL_PACKAGE_FOLDER_INVENTORY'
    ScanStatus = $scanStatus
    UserCfgPath = $resolvedUserCfgPath
    InstalledPackagesPath = $resolvedPackagesPath
    ScanCompletedAtUtc = [DateTimeOffset]::UtcNow.ToString('o')
    PackageRoots = @($rootResults.ToArray())
    PackageCount = $packageArray.Count
    AirportPackageCandidateCount = $airportPackageCandidateCount
    Packages = $packageArray
    Issues = @($issues.ToArray())
}

$outputDirectory = Split-Path -Parent $OutputPath
if (-not [string]::IsNullOrWhiteSpace($outputDirectory) -and -not (Test-Path -LiteralPath $outputDirectory -PathType Container)) {
    New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
}
[IO.File]::WriteAllText([IO.Path]::GetFullPath($OutputPath), ($inventory | ConvertTo-Json -Depth 12), $Utf8NoBom)

$markdownDirectory = Split-Path -Parent $MarkdownPath
if (-not [string]::IsNullOrWhiteSpace($markdownDirectory) -and -not (Test-Path -LiteralPath $markdownDirectory -PathType Container)) {
    New-Item -ItemType Directory -Path $markdownDirectory -Force | Out-Null
}
$markdown = New-Object System.Collections.Generic.List[string]
$markdown.Add('# MSFS 2024 本机机场/地景包清单')
$markdown.Add('')
$markdown.Add("- 扫描状态：$scanStatus")
$markdown.Add("- 安装包根目录：$(ConvertTo-MarkdownCell $resolvedPackagesPath)")
$markdown.Add("- 已发现包目录：$($packageArray.Count)")
$markdown.Add("- 含机场 ICAO 候选的包：$airportPackageCandidateCount")
$markdown.Add('- VFS 挂载状态：本地文件清单无法确认，均标记为 unknown。')
$markdown.Add('- 视觉地景状态：本清单不自动核验可视地景；仍需在模拟器内检查并单独审核。')
$markdown.Add('')
$markdown.Add('| Package ID | 来源目录 | Package Order Hint | ICAO 候选 | 分类 |')
$markdown.Add('|---|---|---|---|---|')
foreach ($package in $packageArray) {
    $codes = @($package.AirportIcaoCandidates) -join ', '
    $markdown.Add("| $(ConvertTo-MarkdownCell $package.PackageId) | $(ConvertTo-MarkdownCell $package.PackageRootSource) | $(ConvertTo-MarkdownCell $package.PackageOrderHint) | $(ConvertTo-MarkdownCell $codes) | $(ConvertTo-MarkdownCell $package.PackageClassification) |")
}
$markdown.Add('')
if ($issues.Count -gt 0) {
    $markdown.Add('## 需要检查的项目')
    $markdown.Add('')
    foreach ($issue in $issues) { $markdown.Add("- $(ConvertTo-MarkdownCell $issue)") }
    $markdown.Add('')
}
$markdown.Add('## 解释边界')
$markdown.Add('')
$markdown.Add('- GENERIC_AIRPORT 表示模拟器核心机场设施数据包，不等于某机场的高精度视觉地景已安装。')
$markdown.Add('- CUSTOM_AIRPORT、CUSTOM_AIRPORT_PATCH、GENERIC_AIRPORT_PATCH 等是机场包/机场覆盖包类型；目录名和 AirportServices 路径只提供候选 ICAO，不单独证明包已挂载或机场画面已生效。')
$markdown.Add('- manifest.json 和 layout.json 用于读取包元数据及包内文件清单；本工具只读文件，不修改或复制任何 MSFS 内容。')
[IO.File]::WriteAllText([IO.Path]::GetFullPath($MarkdownPath), ($markdown -join [Environment]::NewLine), $Utf8NoBom)

Write-Host "MSFS 2024 地景包盘点：$($packageArray.Count) 个包目录，$airportPackageCandidateCount 个含机场 ICAO 候选。"
Write-Host "JSON：$OutputPath"
Write-Host "Markdown：$MarkdownPath"

return [pscustomobject]@{
    Status = $scanStatus
    PackageCount = $packageArray.Count
    AirportPackageCandidateCount = $airportPackageCandidateCount
    OutputPath = [IO.Path]::GetFullPath($OutputPath)
    MarkdownPath = [IO.Path]::GetFullPath($MarkdownPath)
    Issues = @($issues.ToArray())
}
