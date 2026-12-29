# Offline tests of the real shared validation functions. Run under both Windows
# PowerShell 5.1 (Decimal JSON fractions) and PowerShell 7 (Double fractions).
$ErrorActionPreference = 'Stop'
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
. (Join-Path $PSScriptRoot 'airport-scan-state.ps1')
function Get-NormalizedKey {
    param([object]$Record)
    return "$(([string]$Record.icao).Trim().ToUpperInvariant())|$(([string]$Record.region).Trim().ToUpperInvariant())"
}
function Assert-ScanState([bool]$Passed, [string]$Context) {
    if (-not $Passed) { throw "Scan state regression: $Context" }
}
function Assert-InventoryReject([object[]]$Rows, [string]$Expected) {
    try { $null = Get-InventoryFingerprint $Rows }
    catch {
        if ($_.Exception.Message -notlike "*$Expected*") { throw }
        return
    }
    throw "Expected inventory rejection: $Expected"
}
# Synthetic offline row; never used as simulator evidence.
$row = '{"type":"airportInventory","source":"MSFS2024_SIMCONNECT","icao":"TSTA","region":"ZZ","lat":60.19848056138,"lon":-154.3230499327,"elevationM":99.74100494385,"packetIndex":0,"rowIndex":0}' | ConvertFrom-Json
Assert-ScanState (Test-ScanLocation $row) 'JSON fractional coordinates must be accepted'
$decimalRow = [pscustomobject]@{source=$row.source;icao=$row.icao;region=$row.region;lat=[decimal]$row.lat;lon=[decimal]$row.lon;elevationM=[decimal]$row.elevationM;packetIndex=0;rowIndex=0}
# Explicit Decimal/Double instances use the same binary-double fingerprint.
$doubleRow = [pscustomobject]@{source=$row.source;icao=$row.icao;region=$row.region;lat=[double]$decimalRow.lat;lon=[double]$decimalRow.lon;elevationM=[double]$decimalRow.elevationM;packetIndex=0;rowIndex=0}
Assert-ScanState (Test-ScanLocation $decimalRow) 'explicit Decimal row'
Assert-ScanState (Test-ScanLocation $doubleRow) 'explicit Double row'
Assert-ScanState ((Get-InventoryFingerprint @($decimalRow)) -ceq (Get-InventoryFingerprint @($doubleRow))) 'fingerprint differs across numeric representations'
Assert-ScanState (Test-ScanLocation ([pscustomobject]@{lat=90;lon=-180;elevationM=0})) 'integer boundary'
$invalids = @(
    [pscustomobject]@{lat='60.2';lon=2;elevationM=0},
    [pscustomobject]@{lat=$true;lon=2;elevationM=0},
    [pscustomobject]@{lat=$null;lon=2;elevationM=0},
    [pscustomobject]@{lat=[double]::NaN;lon=2;elevationM=0},
    [pscustomobject]@{lat=0;lon=[double]::PositiveInfinity;elevationM=0},
    [pscustomobject]@{lat=[decimal]::Parse('90.0000000000000000001',[Globalization.CultureInfo]::InvariantCulture);lon=0;elevationM=0},
    [pscustomobject]@{lat=0;lon=[decimal]::Parse('-180.0000000000000000001',[Globalization.CultureInfo]::InvariantCulture);elevationM=0},
    [pscustomobject]@{lat=0;lon=0;elevationM='1.2'}
)
foreach ($invalid in $invalids) { Assert-ScanState (-not (Test-ScanLocation $invalid)) 'invalid coordinate accepted' }
Assert-ScanState (-not (Test-ScanCount ([decimal]1))) 'count validation must not accept Decimal'
Assert-InventoryReject @($row,$row) 'Duplicate inventory identity'
$other = [pscustomobject]@{source=$row.source;icao='TSTB';region=$row.region;lat=$row.lat;lon=$row.lon;elevationM=$row.elevationM;packetIndex=0;rowIndex=0}
Assert-InventoryReject @($row,$other) 'Duplicate inventory packet/row index'
# A short worldwide identifier is real SDK inventory, but it is not a
# supported detailed request and must not block mainland candidate selection.
$selectionInput = @(
    [pscustomobject]@{icao='57';region=''},
    [pscustomobject]@{icao='VHHH';region='VH'},
    [pscustomobject]@{icao='ZKXX';region='ZK'},
    [pscustomobject]@{icao='ZMXX';region='ZM'},
    [pscustomobject]@{icao='zbxx';region=''},
    [pscustomobject]@{icao='ZSXX';region='ZS'},
    [pscustomobject]@{icao='TEST';region='ZG'}
)
$selection = @(Get-MainlandCandidateRows $selectionInput)
Assert-ScanState (($selection.icao -join ',') -ceq 'zbxx,ZSXX,TEST') 'candidate scope included unrelated or omitted matching SDK rows'
Assert-ScanState (@(Get-MainlandCandidateRows @([pscustomobject]@{icao='57';region=''})).Count -eq 0) 'empty candidate subset'
# Facility batch roots use the same location validator, including Windows PS 5.1 JSON parsing.
$root = '{"type":"facility","kind":"airport","icao":"TSTA","region":"ZZ","reportedIcao":"TSTA","name64":"Test Airport","lat":60.19848056138,"lon":-154.3230499327,"elevationM":99.74100494385,"runways":1,"taxiPoints":0,"taxiPaths":0,"parkingSpots":0,"jetways":0,"starts":0,"approaches":0,"taxiNames":0}'
$result = '{"type":"facilityResult","icao":"TSTA","region":"ZZ","status":"complete"}'
$request = [pscustomobject]@{Key='TSTA|ZZ';Icao='TSTA';Region='ZZ'}
Assert-ScanState (Test-BatchComplete -Lines @($root,$result) -ExitCode 0 -ExpectedRequests @($request)) 'fractional facility root rejected'
Assert-ScanState (-not (Test-BatchComplete -Lines @($root.Replace('60.19848056138','"60.19848056138"'),$result) -ExitCode 0 -ExpectedRequests @($request))) 'string coordinate accepted in facility root'
Write-Host "Scanner numeric/identity regression passed under PowerShell $($PSVersionTable.PSVersion); JSON fractions are $($row.lat.GetType().Name)."
