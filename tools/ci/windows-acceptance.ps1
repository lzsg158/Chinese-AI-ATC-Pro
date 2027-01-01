$ErrorActionPreference = 'Stop'
Write-Host '=== Verify Windows toolchain ==='
$sdks = dotnet --list-sdks
if (-not ($sdks -match '^8\.')) { throw 'The Windows image does not provide the .NET 8 SDK.' }
if (-not (Get-Command python -ErrorAction SilentlyContinue)) { throw 'Python is missing from the Windows image.' }
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw '.NET SDK is missing from the Windows image.' }
Write-Host '=== Build Windows Host and run Host workspace tests ==='
dotnet build src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj --configuration Release
if ($LASTEXITCODE -ne 0) { throw 'Windows Host build failed.' }
dotnet test tests/ChineseAiAtc.Host.Core.Tests/ChineseAiAtc.Host.Core.Tests.csproj --configuration Release
if ($LASTEXITCODE -ne 0) { throw 'Windows Host workspace tests failed.' }
Write-Host '=== Run Windows WPF control regression ==='
dotnet test tests/ChineseAiAtc.Host.Windows.Tests/ChineseAiAtc.Host.Windows.Tests.csproj --configuration Release
if ($LASTEXITCODE -ne 0) { throw 'Windows WPF regression failed.' }
Write-Host '=== Build Demo and verify pinned routes ==='
dotnet build src/ChineseAiAtc.Demo/ChineseAiAtc.Demo.csproj --configuration Release
if ($LASTEXITCODE -ne 0) { throw 'Demo build failed.' }
$monitorHelp = & dotnet run --project src/ChineseAiAtc.Demo/ChineseAiAtc.Demo.csproj --configuration Release --no-build -- bridge-monitor --help
if ($LASTEXITCODE -ne 0 -or (($monitorHelp -join "`n") -notmatch 'bridge-monitor')) { throw 'Bridge monitor CLI help smoke test failed.' }
python tools/verify_sim_route_pilot.py
if ($LASTEXITCODE -ne 0) { throw 'Pinned route verification failed.' }
Write-Host '=== Run Windows Core compatibility regression ==='
$project = 'tests/ChineseAiAtc.Core.Tests/ChineseAiAtc.Core.Tests.csproj'
$filters = @(
  'FullyQualifiedName~RadioWriteCoordinatorV2Tests|FullyQualifiedName~FallbackCandidateQualificationV2Tests|FullyQualifiedName~FallbackRuleOfficialVerificationGateV3Tests|FullyQualifiedName~AtcSessionManagerTests|FullyQualifiedName~AtcSessionManagerFlightPhaseTests',
  'FullyQualifiedName~LiveAirportFacilityReceiverTests',
  'FullyQualifiedName~RunwayOccupancyEvaluatorTests',
  'FullyQualifiedName~LiveAirportBridgeHostTests',
  'FullyQualifiedName~LiveAirportBridgeSupervisorTests',
  'FullyQualifiedName~AirportAmbientWeatherEvaluatorTests',
  'FullyQualifiedName~MetarReportParserTests',
  'FullyQualifiedName~MetarRunwayVisualRangeEvaluatorTests',
  'FullyQualifiedName~MetarRunwayFacilityEvidenceEvaluatorTests',
  'FullyQualifiedName~CoherentMetarMessageParserTests',
  'FullyQualifiedName~AirportStandClassifierTests',
  'FullyQualifiedName~OfflineTaxiRoutePlannerTests',
  'FullyQualifiedName~ManualRouteDraftTests',
  'FullyQualifiedName~AtcSessionEventJournalPersistenceTests',
  'FullyQualifiedName~OperationalClearanceGateTests',
  'FullyQualifiedName~OwnshipFlightStripAssemblerTests',
  'FullyQualifiedName~RadarVectorInstructionValidatorTests',
  'FullyQualifiedName~ApproachGuidanceEvaluatorTests',
  'FullyQualifiedName~ApproachSequenceEvaluatorTests',
  'FullyQualifiedName~VoiceRadarGuidanceServiceTests',
  'FullyQualifiedName~AutopilotLinkageEvaluatorTests',
  'FullyQualifiedName~PilotTakeoverRegistryTests',
  'FullyQualifiedName~AirportMapServiceTests',
  'FullyQualifiedName~TaxiGuidanceEvaluatorTests',
  'FullyQualifiedName~SimBriefPlanParserTests|FullyQualifiedName~SimBriefLatestPlanProviderTests|FullyQualifiedName~UnifiedSimBriefUsernameReadTests|FullyQualifiedName~UnifiedFlightPlanValidationTests',
  'FullyQualifiedName~AiracCompatibilityEvaluatorTests',
  'FullyQualifiedName~AircraftCompatibilityEvaluatorTests',
  'FullyQualifiedName~AirportGeometryCapabilityValidatorTests',
  'FullyQualifiedName~MsfsAirportMappingLedgerImportValidatorTests|FullyQualifiedName~MainlandScopedAirportMappingTests',
  'FullyQualifiedName~AirportScenerySourceServiceTests',
  'FullyQualifiedName~OfflineOperationalClearanceEvidenceProviderTests',
  'FullyQualifiedName~AiIntentCandidateOfflineHardeningTests',
  'FullyQualifiedName~TelemetryFlightPhaseInferenceTests',
  'FullyQualifiedName~InitialStationAssignmentTests',
  'FullyQualifiedName~FlightIdentityPersistenceTests',
  'FullyQualifiedName~AtcSessionClearanceReviewTests',
  'FullyQualifiedName~AtcSessionIdentityInvalidationTests',
  'FullyQualifiedName~AtcPhraseologyTemplateTests|FullyQualifiedName~AtcPhraseologyLanguageTests|FullyQualifiedName~AtcAirlineAndRouteRecognitionTests|FullyQualifiedName~ReadbackPlaybackLifecycleTests|FullyQualifiedName~GlobalAudioQueueTests|FullyQualifiedName~GlobalAudioManagerTests|FullyQualifiedName~GlobalAudioSettingsTests|FullyQualifiedName~ReadbackVerifierTests|FullyQualifiedName~ReadbackCorrectionTests|FullyQualifiedName~NationalAccBackboneTests|FullyQualifiedName~FrequencyPlanCoverageReportTests|FullyQualifiedName~NationalAirportFrequencyPlanTests|FullyQualifiedName~AirportCatalogTests|FullyQualifiedName~FormalFrequencyRouteResolverTests|FullyQualifiedName~FlightPlanAccRouteResolverTests|FullyQualifiedName~SystemDiagnosticsServiceTests|FullyQualifiedName~AtcIntentParserCoverageTests|FullyQualifiedName~AtcResponsePhraseologyCoverageTests|FullyQualifiedName~FlightRecorderTests|FullyQualifiedName~AtcAiIntentCandidateTests|FullyQualifiedName~AtisInformationManagerTests|FullyQualifiedName~FlightRecordArchiveTests|FullyQualifiedName~SimulatorWeatherInputAdapterTests|FullyQualifiedName~FlightRecordCrewEventTests|FullyQualifiedName~LandingAnalysisServiceTests|FullyQualifiedName~AtisPlaybackCoordinatorTests|FullyQualifiedName~FlightPlaybackTests|FullyQualifiedName~AtcLanguageClosureTests|FullyQualifiedName~AtcParameterRecognitionCompletionTests|FullyQualifiedName~AtcMultiSessionIsolationAcceptanceTests|FullyQualifiedName~AtcProcessedEventPersistenceTests|FullyQualifiedName~CallHistoryRetentionTests|FullyQualifiedName~FlightTrackRecorderTests'
)
for ($i = 0; $i -lt $filters.Count; $i++) {
  $args = @('test', $project, '--configuration', 'Release')
  if ($i -gt 0) { $args += '--no-build' }
  $args += @('--filter', $filters[$i])
  & dotnet @args
  if ($LASTEXITCODE -ne 0) { throw "Windows Core regression failed: $($filters[$i])" }
}
Write-Host '=== Verify manual flight plan confirmation and cancellation ==='
$demo = @('run', '--project', 'src/ChineseAiAtc.Demo/ChineseAiAtc.Demo.csproj', '--configuration', 'Release', '--no-build', '--')
$editArgs = @('route-manual', 'CN-APT-0046', 'CN-APT-0089', 'SIM-NAV-1', 'A', 'B', '--review', 'CN-APT-0046', 'CN-APT-0089', 'SIM-NAV-1', 'A', 'C')
$out = @('confirm' | dotnet @demo @editArgs)
if ($LASTEXITCODE -ne 0 -or $out.Count -ne 2) { throw 'Expected review and result' }
$diff = $out[0] | ConvertFrom-Json
$confirmed = $out[1] | ConvertFrom-Json
if ($diff.stage -ne 'review' -or $diff.waypointChanges[0].before.label -ne 'B' -or $diff.waypointChanges[0].after.label -ne 'C') { throw 'Bad waypoint diff' }
if ($confirmed.stage -ne 'result' -or -not $confirmed.committed -or $confirmed.revision -ne 2 -or $confirmed.draft.isResolved -or $confirmed.draft.waypoints[1].label -ne 'C') { throw 'Bad confirmed draft' }
$out = @('CONFIRM' | dotnet @demo @editArgs)
if ($LASTEXITCODE -ne 0 -or $out.Count -ne 2) { throw 'Expected review and cancellation result' }
$declined = $out[1] | ConvertFrom-Json
if ($declined.committed -or $declined.reason -ne 'cancelled' -or $declined.revision -ne 1 -or $declined.draft.waypoints[1].label -ne 'B') { throw 'Cancellation replaced draft' }
Write-Host '=== Compile and test SDK with MSVC x64 ==='
$vswherePath = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (-not (Test-Path -LiteralPath $vswherePath)) { throw 'vswhere.exe was not found.' }
$vsRoot = & $vswherePath -latest -products '*' -requires 'Microsoft.VisualStudio.Component.VC.Tools.x86.x64' -property installationPath
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($vsRoot)) { throw 'Visual Studio C++ x64 toolchain was not found.' }
$vsDevCmd = Join-Path $vsRoot 'Common7\Tools\VsDevCmd.bat'
if (-not (Test-Path -LiteralPath $vsDevCmd)) { throw 'VsDevCmd.bat was not found.' }
$scriptPath = Join-Path $env:TEMP 'atc-msvc-acceptance.cmd'
$scriptLines = @(
  '@echo off',
  "call `"$vsDevCmd`" -arch=x64 -host_arch=x64",
  'if errorlevel 1 exit /b 1',
  'cl /nologo /std:c++20 /EHsc /W4 /utf-8 sdk\wire_test.cpp /Fe:wire-test.exe',
  'if errorlevel 1 exit /b 1',
  'wire-test.exe',
  'if errorlevel 1 exit /b 1',
  'cl /nologo /std:c++20 /EHsc /W4 /utf-8 sdk\radio_protocol_test.cpp /Fe:radio-test.exe',
  'if errorlevel 1 exit /b 1',
  'radio-test.exe',
  'if errorlevel 1 exit /b 1',
  'cl /nologo /std:c++20 /EHsc /W4 /utf-8 sdk\pushback_protocol_test.cpp /Fe:pushback-test.exe',
  'if errorlevel 1 exit /b 1',
  'pushback-test.exe',
  'if errorlevel 1 exit /b 1',
  'cl /nologo /std:c++20 /EHsc /W4 /utf-8 sdk\weather_test.cpp /Fe:weather-test.exe',
  'if errorlevel 1 exit /b 1',
  'weather-test.exe',
  'if errorlevel 1 exit /b 1',
  'cl /nologo /std:c++20 /EHsc /W4 /utf-8 sdk\aircraft_controls_test.cpp /Fe:aircraft-controls-test.exe',
  'if errorlevel 1 exit /b 1',
  'aircraft-controls-test.exe',
  'if errorlevel 1 exit /b 1',
  'cl /nologo /std:c++20 /EHsc /W4 /utf-8 sdk\traffic_test.cpp /Fe:traffic-test.exe',
  'if errorlevel 1 exit /b 1',
  'traffic-test.exe',
  'if errorlevel 1 exit /b 1',
  'cl /nologo /std:c++20 /EHsc /W4 /utf-8 sdk\coherent_metar_test.cpp /Fe:coherent-metar-test.exe',
  'if errorlevel 1 exit /b 1',
  'coherent-metar-test.exe',
  'if errorlevel 1 exit /b 1',
  'cl /nologo /std:c++20 /EHsc /W4 /utf-8 sdk\terrain_query_test.cpp /Fe:terrain-query-test.exe',
  'if errorlevel 1 exit /b 1',
  'terrain-query-test.exe',
  'if errorlevel 1 exit /b 1',
  'cl /nologo /std:c++20 /EHsc /W4 /utf-8 sdk\live_facility_test.cpp /Fe:live-facility-test.exe',
  'if errorlevel 1 exit /b 1',
  'live-facility-test.exe',
  'if errorlevel 1 exit /b 1',
  'cl /nologo /std:c++20 /EHsc /W4 /utf-8 sdk\inventory_test.cpp /Fe:inventory-test.exe',
  'if errorlevel 1 exit /b 1',
  'inventory-test.exe',
  'if errorlevel 1 exit /b 1'
)
[System.IO.File]::WriteAllLines($scriptPath, $scriptLines, [System.Text.Encoding]::ASCII)
& cmd.exe /d /c "call `"$scriptPath`""
if ($LASTEXITCODE -ne 0) { throw 'MSVC SDK compile or test failed.' }
Write-Host '=== Run PowerShell SDK and scanner regressions ==='
$pwshCommand = Get-Command pwsh -ErrorAction SilentlyContinue
if ($null -ne $pwshCommand) {
  $pwshPath = $pwshCommand.Source
} else {
  dotnet tool install --global PowerShell
  if ($LASTEXITCODE -ne 0) { throw 'PowerShell Core installation failed.' }
  $pwshPath = Join-Path $env:USERPROFILE '.dotnet/tools/pwsh.exe'
}
if (-not (Test-Path -LiteralPath $pwshPath)) { throw 'PowerShell Core executable was not found.' }
& $pwshPath -NoProfile -File sdk/build.tests.ps1
if ($LASTEXITCODE -ne 0) { throw 'SDK build preflight tests failed.' }
& $pwshPath -NoProfile -File sdk/scan-scenery-packages.tests.ps1
if ($LASTEXITCODE -ne 0) { throw 'Scenery package scanner tests failed.' }
& (Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe') -NoProfile -NonInteractive -ExecutionPolicy Bypass -File sdk/airport-scan-state.tests.ps1
if ($LASTEXITCODE -ne 0) { throw 'Windows PowerShell 5.1 scanner numeric regression failed.' }
& $pwshPath -NoProfile -File sdk/airport-scan-state.tests.ps1
if ($LASTEXITCODE -ne 0) { throw 'PowerShell Core scanner numeric regression failed.' }
& $pwshPath -NoProfile -File sdk/scan-airports.tests.ps1
if ($LASTEXITCODE -ne 0) { throw 'Airport scanner recovery tests failed.' }
Write-Host '=== Prepare official SDK native build evidence directory ==='
New-Item -ItemType Directory -Path sdk/out/ci-native -Force | Out-Null
Write-Host '=== Build native Bridge against official MSFS 2024 SDK ==='
try {
  & .circleci\scripts\ci-native-build.ps1
}
catch {
  Write-Host "NATIVE_BUILD_ROOT_CAUSE=$($_.Exception.GetType().FullName): $($_.Exception.Message)"
  Write-Host "NATIVE_BUILD_POSITION=$($_.InvocationInfo.PositionMessage)"
  throw
}
Write-Host '=== Package self-contained Windows Bridge monitor ==='
try {
  & .\tools\package_bridge_monitor.ps1 -BridgePath .\sdk\out\ci-native\ChineseAiAtcBridge.exe -OutputRoot .\sdk\out\ci-native -BuildReportPath .\sdk\out\ci-native\build-report.json -CommitSha $env:BUILD_VCS_NUMBER
  if ($LASTEXITCODE -ne 0) { throw 'Windows Bridge monitor packaging failed.' }
}
catch {
  Write-Host "PACKAGE_ROOT_CAUSE=$($_.Exception.GetType().FullName): $($_.Exception.Message)"
  Write-Host "PACKAGE_FAILURE_POSITION=$($_.InvocationInfo.PositionMessage)"
  throw
}
