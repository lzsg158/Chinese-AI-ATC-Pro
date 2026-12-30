# State is local to one scanner invocation. The checkpoint is a progress summary,
# never authority to reuse a batch. Only a committed receipt can allow reuse.
function Publish-ScanFile {
    param([string]$Temporary, [string]$Destination)
    if ([IO.File]::Exists($Destination)) {
        $backup = $Temporary + '.bak'
        [IO.File]::Replace($Temporary, $Destination, $backup)
        [IO.File]::Delete($backup)
    } else {
        [IO.File]::Move($Temporary, $Destination)
    }
}

function Write-JsonLines {
    param([string]$Path, [string[]]$Lines)
    if ($null -eq $Lines) { $Lines = [string[]]@() }
    $tmp = $Path + '.' + [guid]::NewGuid().ToString('N') + '.tmp'
    try {
        [IO.File]::WriteAllLines($tmp, $Lines, $Utf8NoBom)
        Publish-ScanFile $tmp $Path
    } finally {
        [IO.File]::Delete($tmp)
    }
}

function Write-ScanState {
    param([string]$Path, [object]$State)
    Write-JsonLines -Path $Path -Lines @($State | ConvertTo-Json -Depth 8 -Compress)
}

function Get-ScanHash {
    param([string]$Path)
    return (Get-FileHash -Algorithm SHA256 -LiteralPath $Path -ErrorAction Stop).Hash
}

function Test-ScanCount {
    param($Value)
    return (($Value -is [long] -or $Value -is [int]) -and $Value -ge 0 -and $Value -le [int]::MaxValue)
}

function Test-ScanLocation {
    param($Row)
    foreach ($number in @($Row.lat, $Row.lon, $Row.elevationM)) {
        # Windows PowerShell 5.1 deserializes JSON fractional numbers as
        # Decimal; PowerShell 7 normally uses Double. Both are numeric data,
        # unlike strings, booleans and nulls. Keep range checks on the original
        # numeric values so a Decimal just outside the bound cannot round in.
        if ($number -isnot [long] -and $number -isnot [int] -and $number -isnot [double] -and $number -isnot [decimal]) { return $false }
        if ([double]::IsNaN([double]$number) -or [double]::IsInfinity([double]$number)) { return $false }
    }
    return ($Row.lat -ge -90 -and $Row.lat -le 90 -and $Row.lon -ge -180 -and $Row.lon -le 180)
}

# Candidate selection only, not proof of a country or an airport match.
# ICAO APAC ANP Vol I, Table AOP I-1 (March 2026) contains mainland
# examples for these prefixes. No official frequencies or procedures are used.
function Get-MainlandCandidateRows {
    param([object[]]$Rows)
    $prefix = '^(ZB|ZG|ZH|ZJ|ZL|ZP|ZS|ZU|ZW|ZY)'
    foreach ($row in $Rows) {
        $icao = ([string]$row.icao).Trim().ToUpperInvariant()
        $region = ([string]$row.region).Trim().ToUpperInvariant()
        if ($icao -match $prefix -or $region -match $prefix) { $row }
    }
}

function Get-InventoryFingerprint {
    param([object[]]$Rows)
    # Packet ordering may change on reconnect. Compare identity and location only.
    $keys = New-Object 'System.Collections.Generic.HashSet[string]'
    $slots = New-Object 'System.Collections.Generic.HashSet[string]'
    $records = New-Object 'System.Collections.Generic.List[string]'
    foreach ($row in $Rows) {
        $key = Get-NormalizedKey $row
        if ($row.source -cne 'MSFS2024_SIMCONNECT') { throw "Invalid inventory source: $key" }
        if ($key -cnotmatch '^[A-Z0-9]{3,8}\|[A-Z0-9]{0,2}$') { throw "Invalid inventory identity: $key" }
        if (-not (Test-ScanLocation $row)) { throw "Invalid inventory coordinate: $key" }
        if (-not (Test-ScanCount $row.packetIndex) -or -not (Test-ScanCount $row.rowIndex)) {
            throw "Invalid inventory packet/row index: $key"
        }
        if (-not $keys.Add($key)) { throw "Duplicate inventory identity: $key" }
        if (-not $slots.Add("$($row.packetIndex)|$($row.rowIndex)")) {
            throw "Duplicate inventory packet/row index: $key"
        }
        $records.Add([string]::Format([Globalization.CultureInfo]::InvariantCulture,
            '{0}|{1:R}|{2:R}|{3:R}', [object[]]@($key, [double]$row.lat, [double]$row.lon, [double]$row.elevationM)))
    }
    $records.Sort([StringComparer]::Ordinal)
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $bytes = $Utf8NoBom.GetBytes([string]::Join([string][char]10, $records.ToArray()))
        return [BitConverter]::ToString($sha.ComputeHash($bytes)).Replace('-', '')
    } finally { $sha.Dispose() }
}

function Test-BatchComplete {
    param([string[]]$Lines, [int]$ExitCode, [object[]]$ExpectedRequests)
    if ($ExitCode -ne 0 -or $ExpectedRequests.Count -eq 0) { return $false }
    $roots = @{}
    $results = @{}
    $byIcao = @{}
    try {
        foreach ($line in $Lines) {
            if ([string]::IsNullOrWhiteSpace($line)) { continue }
            if (-not $line.TrimStart().StartsWith('{')) { return $false }
            $row = $line | ConvertFrom-Json -ErrorAction Stop
            if ($row.type -ceq 'connection') { continue }
            if ($row.type -ceq 'facility' -and $row.kind -cne 'airport') { continue }
            $key = Get-NormalizedKey $row
            if ($key -cnotmatch '^[A-Z0-9]{3,8}\|[A-Z0-9]{0,2}$') { return $false }
            if ($row.type -ceq 'facilityResult') {
                if ($results.ContainsKey($key) -or $row.status -cne 'complete') { return $false }
                $results[$key] = $true
                $icao = ([string]$row.icao).Trim()
                if ($byIcao.ContainsKey($icao)) { $byIcao[$icao] = $null } else { $byIcao[$icao] = $key }
            } elseif ($row.type -ceq 'facility') {
                if ($roots.ContainsKey($key) -or $row.reportedIcao -ne $row.icao -or
                    -not (Test-ScanLocation $row) -or [string]::IsNullOrWhiteSpace($row.name64) -or
                    $row.name64 -match '[?\uFFFD]') { return $false }
                foreach ($name in @('runways','taxiPoints','taxiPaths','parkingSpots','taxiNames','jetways','starts','approaches')) {
                    if (-not (Test-ScanCount $row.$name)) { return $false }
                }
                if ($null -ne $row.aprons -and -not (Test-ScanCount $row.aprons)) { return $false }
                $roots[$key] = $true
            } else { return $false }
        }
        if ($results.Count -ne $ExpectedRequests.Count -or $roots.Count -ne $ExpectedRequests.Count) { return $false }
        foreach ($request in $ExpectedRequests) {
            $key = $request.Key
            if ([string]::IsNullOrWhiteSpace($request.Region)) { $key = $byIcao[$request.Icao] }
            if (-not $key -or -not $results.ContainsKey($key) -or -not $roots.ContainsKey($key)) { return $false }
            $results.Remove($key)
        }
        return ($results.Count -eq 0)
    } catch { return $false }
}

function Test-SavedBatch {
    param([string]$Fragment, [string]$Manifest, [object[]]$RequestsForBatch, [int]$Index, [object]$Scan)
    try {
        $receipt = [IO.File]::ReadAllText($Fragment + '.ok.json', $Utf8NoBom) | ConvertFrom-Json -ErrorAction Stop
        if ($receipt -isnot [pscustomobject] -or $receipt.version -ne 1 -or $receipt.scanId -cne $Scan.scanId -or
            $receipt.inventorySha256 -cne $Scan.inventorySha256 -or $receipt.bridgeSha256 -cne $Scan.bridgeSha256 -or
            -not (Test-ScanCount $receipt.batchIndex) -or $receipt.batchIndex -ne $Index -or $receipt.count -ne $RequestsForBatch.Count -or
            -not (Test-ScanCount $receipt.exitCode) -or $receipt.exitCode -ne 0 -or $receipt.manifestSha256 -cne (Get-ScanHash $Manifest) -or
            $receipt.fragmentSha256 -cne (Get-ScanHash $Fragment)) { return $false }
        $keys = [IO.File]::ReadAllLines($Manifest, $Utf8NoBom)
        if ($keys.Count -ne $RequestsForBatch.Count) { return $false }
        for ($j = 0; $j -lt $keys.Count; $j++) {
            if ($keys[$j] -cne $RequestsForBatch[$j].Key) { return $false }
        }
        if (Test-BatchComplete -Lines ([IO.File]::ReadAllLines($Fragment, $Utf8NoBom)) -ExitCode 0 -ExpectedRequests $RequestsForBatch) {
            return $receipt
        }
        return $false
    } catch { return $false }
}

function Write-ScanCheckpoint {
    param([object]$Scan, [object]$Completed, [int]$RequestCount, [int]$Total)
    Write-ScanState $CheckpointPath ([ordered]@{
        version = 2
        scanId = $Scan.scanId
        inventorySha256 = $Scan.inventorySha256
        inventoryRecordCount = $Scan.inventoryRecordCount
        uniqueFacilityKeyCount = $RequestCount
        batchSize = $Scan.batchSize
        batchCount = $Total
        completedBatchIndexes = @($Completed.ToArray())
        updatedAtUtc = [DateTimeOffset]::UtcNow.ToString('o')
    })
}

function Merge-ScanEvidence {
    param([string]$Destination, [object]$Digests)
    $tmp = $Destination + '.' + [guid]::NewGuid().ToString('N') + '.tmp'
    try {
        $target = [IO.File]::Open($tmp, 'CreateNew', 'Write', 'None')
        try {
            foreach ($source in $Digests.Keys) {
                $inputStream = [IO.File]::Open($source, 'Open', 'Read', 'Read')
                try {
                    if ((Get-FileHash -InputStream $inputStream -Algorithm SHA256).Hash -cne $Digests[$source]) {
                        throw "Evidence changed before merge: $source"
                    }
                    $inputStream.Position = 0
                    $inputStream.CopyTo($target)
                } finally { $inputStream.Dispose() }
            }
        } finally { $target.Dispose() }
        Publish-ScanFile $tmp $Destination
    } finally { [IO.File]::Delete($tmp) }
}

# Expanded candidate selection v2 (PC-01 one-click rescan). Mirrors
# MainlandScopedAirportMapping.ExpandedCandidate exactly: every Z-prefixed
# ident/region plus every facility inside the China bounding box regardless
# of prefix; rows whose ident is duplicated worldwide are excluded (never
# bound) instead of failing the whole scan. Candidate selection only.
function Get-ExpandedCandidateRows {
    param([object[]]$Rows)
    $counts = @{}
    foreach ($row in $Rows) {
        $icao = ([string]$row.icao).Trim().ToUpperInvariant()
        if ($counts.ContainsKey($icao)) { $counts[$icao]++ } else { $counts[$icao] = 1 }
    }
    foreach ($row in $Rows) {
        $icao = ([string]$row.icao).Trim().ToUpperInvariant()
        $region = ([string]$row.region).Trim().ToUpperInvariant()
        $inBox = (Test-ScanLocation $row) -and $row.lat -ge 15 -and $row.lat -le 55 -and $row.lon -ge 70 -and $row.lon -le 140
        if (($icao.StartsWith('Z') -or $region.StartsWith('Z') -or $inBox) -and $counts[$icao] -eq 1) { $row }
    }
}
