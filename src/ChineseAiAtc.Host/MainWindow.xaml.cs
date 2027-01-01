using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.Win32;

namespace ChineseAiAtc.Host;

public partial class MainWindow : Window
{
    private static readonly AtcStation[] StationValues =
    [
        AtcStation.ClearanceDelivery,
        AtcStation.Apron,
        AtcStation.Ground,
        AtcStation.Tower,
        AtcStation.Departure,
        AtcStation.Approach,
        AtcStation.Center
    ];

    private static readonly string[] StationLabels =
    [
        "放行",
        "机坪",
        "地面",
        "塔台",
        "离场",
        "进近",
        "区域管制"
    ];

    private static readonly FlightPhase[] PhaseValues =
    [
        FlightPhase.Parked,
        FlightPhase.Pushback,
        FlightPhase.Taxi,
        FlightPhase.Takeoff,
        FlightPhase.Climb,
        FlightPhase.Cruise,
        FlightPhase.Descent,
        FlightPhase.Approach,
        FlightPhase.Landing,
        FlightPhase.GoAround
    ];

    private static readonly string[] PhaseLabels =
        PhaseValues.Select(AtcLabels.Phase).ToArray();

    private readonly HostSessionWorkspace _workspace;
    private readonly HostPilotTakeoverCoordinator _pilotTakeover;
    private readonly HostAutomationCoordinators _automationCoordinators;
    private readonly HostAutomationConsoleWorkspace _automationConsole;
    private DashboardConnectionState _dashboardConnection = DashboardConnectionState.Disconnected;
    private string? _dashboardConnectionDetail;
    private readonly HostCaptainAnnouncementWorkspace _captainAnnouncements;
    private readonly HostCabinAnnouncementWorkspace _cabinAnnouncements;
    private readonly HostMealServiceWorkspace _mealService;
    private readonly HostTerminalAnnouncementWorkspace _terminalAnnouncements;
    private readonly HostDestinationIntroductionWorkspace _destinationIntroductions;
    private readonly HostCopilotChecklistWorkspace _checklist;
    private readonly HostFlightPhaseAnnouncementLinkage _phaseLinkage;
    private readonly HostFlightAutomationCoordinator _automation;
    private readonly HostHistoryWorkspace? _history;
    private readonly HostAudioSettingsWorkspace? _audioSettings;
    private readonly HostCrewEventRecorder? _crewEvents;
    private readonly HostCrewEventSettingsStore? _crewEventSettings;
    private CrewEventRecordingWindow? _crewEventWindow;
    private readonly HostFlightRecordLinkage? _recordLinkage;
    private readonly HostAccountCloudLinkage? _accountCloud;
    private readonly GlobalAudioManager _audioManager;
    private readonly HostSpeechWorkspace _speech;
    private readonly HostDialogueWorkspace _dialogue;
    // PC-21: one shared pushback workspace for the whole run, driven by the
    // Bridge timer; the pushback window is a non-modal view over it.
    private readonly HostPushbackLinkage _pushbackLinkage;
    private PushbackWindow? _pushbackWindow;
    private readonly DispatcherTimer _speechTimer;
    private string? _selectionSessionId;
    private string? _selectedVoiceKey;
    private bool _pttMouseHeld;
    private bool _pttKeyHeld;
    private bool _closing;
    private readonly HashSet<string> _configuredReadbackSessions = new(StringComparer.Ordinal);
    private readonly HostRadioPanelWorkspace _radioPanel;
    private HostSafeExitService? _safeExit;
    private bool _internetCafeMode;
    // PC-18: restricted until the persisted policy is proven readable, so a
    // safe-exit construction failure never silently allows remembered login.
    private HostSessionPolicy _sessionPolicy = HostSessionPolicy.Invalid;
    private HostReleaseAcceptanceLinkage _releaseAcceptance =
        new(HostSessionPolicy.Invalid);
    private bool _sessionBegun;
    private bool _loadingInternetCafeMode;
    private readonly RouteMapService _routeMap = new();
    private readonly HostOwnshipStripWorkspace _ownshipStrip = new();
    private HostCurrentAirportWorkspace? _currentAirport;
    private HostPc01RuntimeLinkage? _pc01Runtime;
    private readonly LocalTcAirportFacilityCache _airportFacilityCache = new();
    private HostLiveRunwayMonitor? _liveRunwayMonitor;
    private readonly HostLivePlanAirportIdentity _liveAirportIdentity;
    private ulong? _pc01Generation;
    private readonly FlightTrackRecorder _routeTrackRecorder = new();
    private readonly HostTodAdvisoryTracker _todAdvisories = new();
    private readonly HostDescentReviewWorkspace _descentReview = new();
    private (Guid Process, ulong Flight, string Session, ActiveFlightPlan Plan)? _automaticDescent;
    private bool _automaticDescentInFlight;
    private bool _automaticDescentIssued;
    private DateTimeOffset _nextAutomaticDescentUtc;
    private HostClearanceAttemptStatus? _lastAutomaticDescentStatus;
    private (Guid Process, ulong Generation, ulong Flight, string Session, ActiveFlightPlan Plan)? _navigationCheck;
    private bool _navigationCheckInFlight;
    private (Guid Process, ulong Generation, ulong Flight, string Session, ActiveFlightPlan Plan)? _terrainCheck;
    private bool _terrainCheckInFlight;
    private bool _terrainCheckIsProfile;
    private DateTimeOffset _nextTerrainCheckUtc;
    private string? _lastTerrainMessage;
    private DateTimeOffset _nextNavigationCheckUtc;
    private string? _lastNavigationCheckMessage;
    private (ActiveFlightPlan Plan, string Message)? _liveAirportIdentityFailure;
    private HostLivePlanAirportPair? _navigationManualPair;
    private (Guid Process, ulong Generation, ulong Flight, string Session, ActiveFlightPlan Plan,
        SimulatorFinalRunway Runway)? _automaticFinal;
    private bool _automaticLandingInFlight;
    private bool _automaticLandingIssued;
    private DateTimeOffset _nextAutomaticLandingUtc;
    private readonly HostCoverageWorkspace? _coverage;
    private readonly HostRouteReleaseCoordinator _routeRelease;
    // PC-20: composed once at startup; invalid real-endpoint configuration
    // disables the candidate instead of silently falling back to the demo.
    private readonly HostAiCandidateComposition _aiCandidate =
        HostAiCandidateCompositionFactory.Create();
    private readonly ObservableCollection<HostTrafficDisplayRow> _trafficTargets = [];
    private readonly DispatcherTimer _bridgeTimer;
    private bool _isSending;
    private string? _phaseComboAircraftKey;
    private LiveAirportBridgeSupervisor? _bridgeSupervisor;
    private string? _activeBridgePath;
    private HostBridgeOneClickConnector? _bridgeOneClick;
    private CancellationTokenSource? _bridgeConnectCts;
    private bool _bridgeConnectInProgress;
    private HostBridgeConnectionSettingsStore? _bridgeConnectionSettings;
    private AtcStation? _bridgeOperatorStation;
    private bool _customBridgePath;
    private string? _configuredBridgePath;
    private bool _restoringBridgeSettings;
    private BridgeTrafficObservation? _latestTraffic;
    private BridgeTrafficObservation? _lastSeenTraffic;
    private Guid? _lastBridgeProcess;
    private ulong? _lastFlightSequence;
    private bool _loadingPhraseologyLanguage;
    private string _activeToolsGroup = "flight";

    private static readonly (string Tag, string Title, string PanelName)[] ToolGroups =
    [
        ("flight", "航线与计划", "ToolsGroupFlightPlan"),
        ("comms", "通话与广播", "ToolsGroupComms"),
        ("tools", "飞行工具", "ToolsGroupFlightTools"),
        ("records", "记录与分析", "ToolsGroupRecords"),
        ("diag", "设置", "ToolsGroupDiagnostics"),
        ("advanced", "高级设置", "ToolsGroupAdvanced")
    ];

    public MainWindow() : this(enableLiveBridgeRadioHandoff: false)
    {
    }

    /// <summary>
    /// Explicit startup-layer entry. The default constructor keeps the existing
    /// fail-closed path with no production radio controller.
    /// </summary>
    public static MainWindow CreateWithLiveBridgeRadioHandoff() =>
        new(enableLiveBridgeRadioHandoff: true);

    public MainWindow(bool enableLiveBridgeRadioHandoff, HostSpeechAdapters? speechAdapters = null,
        Func<string, HostSpeechRadioBinding?>? speechRadioSource = null,
        HostAccountCloudLinkage? preauthenticatedAccountCloud = null,
        string? speechCompositionMessage = null,
        HostReviewedDescentCorridorSource? reviewedDescentCorridors = null,
        TrafficSeparationPolicy? descentTrafficPolicy = null)
    {
        _liveAirportIdentity = new HostLivePlanAirportIdentity(() =>
            (_bridgeSupervisor?.CurrentSession as LiveAirportBridgeHost)?.IsConnected == true
                ? _bridgeSupervisor?.LatestTelemetry : null);
        _routeRelease = new HostRouteReleaseCoordinator(liveAirportIdentity: _liveAirportIdentity);
        InitializeComponent();
        AiCandidateCheckBox.Content = _aiCandidate.CheckboxLabel;
        AiCandidateCheckBox.IsEnabled = _aiCandidate.IsEnabled;
        AiCandidateCheckBox.ToolTip = _aiCandidate.SafeStatusText;
        AiCandidateStatusText.Text = _aiCandidate.SafeStatusText;
        MultiplayerStatusText.Text = BuildMultiplayerStatusText();

        string safeExitStartupMessage;
        try
        {
            var safeExit = new HostSafeExitService(HostSafeExitService.DefaultApplicationDirectory);
            var recovered = safeExit.RecoverPreviousSession();
            var policy = safeExit.LoadPolicy(out var policyMessage);
            var cafeMode = policy == HostSessionPolicy.InternetCafe;
            var begun = safeExit.BeginSession(Environment.ProcessId, cafeMode);
            _safeExit = safeExit;
            _internetCafeMode = cafeMode;
            // PC-18 fail-closed: a failed BeginSession (e.g. another live
            // instance owns the marker) restricts this session instead of
            // running on with remembered-login/auto-backup allowed.
            _sessionBegun = begun.Succeeded;
            _sessionPolicy = begun.Succeeded ? policy : HostSessionPolicy.Invalid;
            _releaseAcceptance = new HostReleaseAcceptanceLinkage(_sessionPolicy);
            var messages = new List<string>();
            if (recovered.Message.Length > 0) messages.Add(recovered.Message);
            if (policyMessage.Length > 0) messages.Add(policyMessage);
            if (begun.Message.Length > 0) messages.Add(begun.Message);
            safeExitStartupMessage = string.Join(" ", messages);
            if (!recovered.Succeeded || !begun.Succeeded)
                safeExitStartupMessage += " 会话清理可能未完成，详情见问题列表。";
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException
            or NotSupportedException or System.Security.SecurityException)
        {
            _safeExit = null;
            _sessionPolicy = HostSessionPolicy.Invalid;
            _releaseAcceptance = new HostReleaseAcceptanceLinkage(_sessionPolicy);
            safeExitStartupMessage = $"安全退出服务不可用，当前会话按受限模式运行（禁自动/记住登录与自动备份）：{error.Message}";
        }

        string historyStartupMessage;
        try
        {
            var history = new HostHistoryWorkspace(HostHistoryWorkspace.DefaultDirectory);
            Directory.CreateDirectory(history.DirectoryPath);
            _history = history;
            var appDirectory = Path.GetDirectoryName(history.DirectoryPath)
                ?? throw new InvalidOperationException("无法确定本地应用数据目录。");
            var dedupeStore = new AtcProcessedEventJournalFileStore(
                Path.Combine(appDirectory, "processed-events.jsonl"));
            _workspace = new HostSessionWorkspace(
                manager: new AtcSessionManager(dedupeStore),
                eventJournalSink: history.Store);
            historyStartupMessage = $"本地通话历史已启用：{history.DirectoryPath}";
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException
            or NotSupportedException or System.Security.SecurityException)
        {
            _history = null;
            _workspace = new HostSessionWorkspace();
            historyStartupMessage = $"本地通话历史不可用，当前会话只保存在内存中：{error.Message}";
        }

        string crewEventStartupMessage;
        try
        {
            var settingsStore = new HostCrewEventSettingsStore(
                HostCrewEventSettingsStore.DefaultFilePath);
            var crewEvents = new HostCrewEventRecorder(
                HostFlightRecordWorkspace.DefaultDirectory,
                settingsStore.Load());
            _crewEvents = crewEvents;
            _crewEventSettings = settingsStore;
            crewEventStartupMessage = $"机组事件记录设置已加载：{settingsStore.FilePath}";
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException
            or NotSupportedException or System.Security.SecurityException
            or JsonException)
        {
            _crewEvents = null;
            _crewEventSettings = null;
            crewEventStartupMessage = $"机组事件记录不可用：{error.Message}";
        }

        string audioSettingsStartupMessage;
        try
        {
            var audioSettings = new HostAudioSettingsWorkspace(
                HostAudioSettingsWorkspace.DefaultFilePath);
            audioSettings.Load();
            _audioSettings = audioSettings;
            audioSettingsStartupMessage =
                $"分角色音频配置已加载：{audioSettings.FilePath}（{audioSettings.LoadStatus}）";
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException
            or NotSupportedException or System.Security.SecurityException)
        {
            _audioSettings = null;
            audioSettingsStartupMessage = $"分角色音频配置不可用：{error.Message}";
        }

        var sharedAudio = new GlobalAudioManager(settings: _audioSettings?.Settings);
        _audioManager = sharedAudio;
        _automationCoordinators = HostPilotTakeoverFactory.CreateDefaultSet(_workspace, sharedAudio);
        _pilotTakeover = _automationCoordinators.Takeover;
        _automationConsole = new HostAutomationConsoleWorkspace(_automationCoordinators);
        _speech = new HostSpeechWorkspace(_workspace, sharedAudio, speechAdapters, speechRadioSource ?? ReadSpeechRadio);
        _dialogue = new HostDialogueWorkspace(_workspace, _speech);
        _speech.SubmitPilotMessageAsync = (key, message, source) => SubmitMessageAsync(key, false, message, source);
        _pushbackLinkage = new HostPushbackLinkage(
            new HostAutoPushbackWorkspace(
                () => BridgeUserAircraftSessionTracker.AircraftKey,
                key => _workspace.GetSummary(key),
                key => _workspace.GetLastCompletedClearanceReadback(key),
                () => _bridgeSupervisor?.LatestTelemetry,
                key => _pilotTakeover.IsTakeoverActive(key),
                key => _speech.BlocksHandoff(key),
                async (stop, token) =>
                {
                    if (_bridgeSupervisor?.CurrentSession is LiveAirportBridgeHost host)
                        return await host.RequestPushbackAsync(stop, token);
                    return BridgePushbackResult.Local("not_connected");
                }),
            status => AppendLog($"自动推出：{status.State}；{status.Message}"));
        _speech.StatusChanged += OnSpeechStatus;
        _speech.TranscriptNeedsReview += OnTranscriptNeedsReview;
        _speechTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _speechTimer.Tick += SpeechTimer_Tick;
        Deactivated += (_, _) =>
        {
            _pttKeyHeld = _pttMouseHeld = false;
            if (PttButton.IsMouseCaptured) PttButton.ReleaseMouseCapture();
            if (_speech.IsCapturing)
            {
                ClearSpeechReviewDraft();
                _speech.CancelPtt("窗口失去焦点，PTT 已取消。");
            }
        };

        _captainAnnouncements = new HostCaptainAnnouncementWorkspace(_workspace, sharedAudio);
        _cabinAnnouncements = new HostCabinAnnouncementWorkspace(_workspace, sharedAudio);
        if (_crewEvents is not null)
            _cabinAnnouncements.AnnouncementStarted += OnCabinAnnouncementStarted;
        _mealService = new HostMealServiceWorkspace(_workspace, sharedAudio);
        _terminalAnnouncements = new HostTerminalAnnouncementWorkspace(sharedAudio);
        _destinationIntroductions = new HostDestinationIntroductionWorkspace(
            _workspace, sharedAudio,
            liveAirportIdentity: _liveAirportIdentity);
        // PC-13: one shared checklist workspace so telemetry-derived phase
        // changes and the checklist window act on the same state.
        _checklist = new HostCopilotChecklistWorkspace(audio: sharedAudio);
        _phaseLinkage = new HostFlightPhaseAnnouncementLinkage(
            _captainAnnouncements, _cabinAnnouncements, _checklist, _destinationIntroductions,
            sessionPhase: key => _workspace.GetSummary(key)?.CurrentFlightPhase);
        // PC-14: fresh Bridge telemetry auto-records the flight, a recorded
        // touchdown auto-runs landing analysis, and Finish builds the replay
        // timeline. Manual recordings are never hijacked or ended.
        _recordLinkage = _crewEvents is null ? null : new HostFlightRecordLinkage(_crewEvents);

        // PC-16: one shared account/continuity/backup linkage for the session.
        // Remembered login auto-restores once at startup; a finished flight
        // record auto-backs-up when the operator enabled backup. Cloud/SMS are
        // not configured, so states stay degraded/unavailable and local ATC is
        // never gated on them.
        string accountCloudStartupMessage;
        try
        {
            // Startup login gate passes its already-authenticated linkage so
            // the session validated at the gate is the session used here.
            _accountCloud = preauthenticatedAccountCloud ?? new HostAccountCloudLinkage(
                Path.Combine(HostSafeExitService.DefaultApplicationDirectory, "offline-accounts.json"),
                HostCloudBackupWorkspace.DefaultFlightsDirectory,
                HostCloudBackupWorkspace.DefaultDataDirectory);
            accountCloudStartupMessage = _accountCloud.DescribeStatus();
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException
            or NotSupportedException or System.Security.SecurityException)
        {
            _accountCloud = null;
            accountCloudStartupMessage = $"账号/云备份联动不可用，本地基础管制继续：{error.Message}";
        }

        string radioPanelStartupMessage;
        try
        {
            _radioPanel = new HostRadioPanelWorkspace(
                new HostRadioPanelShortcutStore(HostRadioPanelShortcutStore.DefaultFilePath));
            radioPanelStartupMessage =
                $"无线电面板快捷键已加载：{_radioPanel.ShortcutLoadStatus}";
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException
            or NotSupportedException or System.Security.SecurityException)
        {
            _radioPanel = new HostRadioPanelWorkspace();
            radioPanelStartupMessage = $"无线电面板快捷键设置不可用：{error.Message}";
        }

        HostOperationalClearanceComposition.TryAttachFromData(_workspace,
            HostCoverageWorkspace.DefaultDataDirectory, out var clearanceStartupMessage,
            currentAirport: () => _currentAirport?.Current,
            telemetry: () => _bridgeSupervisor?.LatestTelemetry,
            traffic: () => _bridgeSupervisor?.LatestTraffic,
            weather: () => _bridgeSupervisor?.LatestWeather,
            metar: () => _bridgeSupervisor?.LatestMetar,
            radio: ReadClearanceRadioObservation,
            sessionAllowed: IsClearanceOwnshipSession,
            reviewedDescentCorridors: reviewedDescentCorridors,
            descentTrafficPolicy: descentTrafficPolicy, liveAirportIdentity: _liveAirportIdentity);

        // Default startup installs only the fail-closed workspace. A caller can
        // explicitly opt into the live Bridge V2 controller composition; data,
        // mappings, connection and settlement must all be present for handoff.
        HostRadioHandoffWorkspace handoffs;
        string handoffStartupMessage;
        var handoffDataDirectory = HostCoverageWorkspace.DefaultDataDirectory;
        if (enableLiveBridgeRadioHandoff)
        {
            if (HostRadioHandoffComposition.TryCreateFromLiveBridge(_workspace, handoffDataDirectory,
                () => _bridgeSupervisor?.CurrentSession as LiveAirportBridgeHost, null, null,
                out var handoffProduction, out var compositionMessage, _liveAirportIdentity))
            {
                handoffs = handoffProduction!.Workspace;
                handoffStartupMessage = compositionMessage;
            }
            else
            {
                handoffs = new HostRadioHandoffWorkspace(_workspace, handoffDataDirectory, liveAirportIdentity: _liveAirportIdentity);
                handoffStartupMessage = $"{handoffs.GetStatus(null).Message} {compositionMessage}";
            }
        }
        else
        {
            handoffs = new HostRadioHandoffWorkspace(_workspace, handoffDataDirectory, liveAirportIdentity: _liveAirportIdentity);
            handoffStartupMessage = handoffs.GetStatus(null).Message;
        }

        string coverageStartupMessage;
        try
        {
            _coverage = new HostCoverageWorkspace(HostCoverageWorkspace.DefaultDataDirectory);
            _coverage.Load();
            coverageStartupMessage = _coverage.LoadStatus;
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException
            or NotSupportedException or System.Security.SecurityException)
        {
            _coverage = null;
            coverageStartupMessage = $"覆盖面板数据不可用：{error.Message}";
        }

        // R01.04: automatic phase, admission, initial station and identity
        // recovery run through one coordinator on the real paths below.
        FrequencyPlanCatalog? frequencyPlan = null;
        try
        {
            var planPath = Path.Combine(
                HostCoverageWorkspace.DefaultDataDirectory, "frequency-plan.json");
            if (File.Exists(planPath))
                frequencyPlan = new FrequencyPlanCatalog(
                    FrequencyPlanJson.Deserialize(File.ReadAllText(planPath)));
        }
        catch (Exception error) when (error is IOException or JsonException
            or ArgumentException or UnauthorizedAccessException)
        {
            frequencyPlan = null;
        }

        FlightIdentityJournalFileStore? identityStore = null;
        try
        {
            var identityDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ChineseAiAtcPro");
            Directory.CreateDirectory(identityDirectory);
            identityStore = new FlightIdentityJournalFileStore(
                Path.Combine(identityDirectory, "flight-identities.jsonl"));
        }
        catch (Exception error) when (error is IOException
            or UnauthorizedAccessException or ArgumentException)
        {
            identityStore = null;
        }

        // PC-10: the shared voice-guidance/linkage/takeover instances are
        // injected so registered guidance contexts auto re-run on complete
        // telemetry/traffic snapshots through the same coordinators the
        // takeover button and automation console use.
        _automation = new HostFlightAutomationCoordinator(
            _workspace, frequencyPlan: frequencyPlan, identityStore: identityStore,
            runwayConflict: _automationCoordinators.RunwayConflict,
            voiceGuidance: _automationCoordinators.VoiceGuidance,
            autopilotLinkage: _automationCoordinators.Linkage,
            pilotTakeover: _pilotTakeover);
        if (_crewEvents is not null)
        {
            _workspace.FlightPhaseChanged += OnRecordedFlightPhaseChanged;
            _workspace.FlightPlanChanged += OnRecordedFlightPlanChanged;
        }

        StationCombo.ItemsSource = StationLabels;
        StationCombo.SelectedIndex = 0;
        BridgeStationCombo.ItemsSource = StationLabels.Append("自动（按机场和飞行阶段）").ToArray();
        BridgeStationCombo.SelectedIndex = HostBridgeConnectionSettings.AutomaticStationIndex;
        try
        {
            _bridgeConnectionSettings = new HostBridgeConnectionSettingsStore(
                HostBridgeConnectionSettingsStore.DefaultFilePath);
            _restoringBridgeSettings = true;
            _bridgeConnectionSettings.Load();
            var remembered = _bridgeConnectionSettings.Settings;
            if (remembered.StationIndex >= 0
                && remembered.StationIndex <= HostBridgeConnectionSettings.AutomaticStationIndex)
                BridgeStationCombo.SelectedIndex = remembered.StationIndex;
            _configuredBridgePath = HostBridgeConnectionSettingsStore.SelectStartupBridgePath(
                AppContext.BaseDirectory, remembered);
            _customBridgePath = remembered.ExplicitCustomBridge
                && HostBridgeConnectionSettingsStore.IsUsableBridgePath(remembered.BridgePath);
            BridgePathBox.Text = _configuredBridgePath ?? string.Empty;
        }
        catch (Exception error) when (error is IOException
            or UnauthorizedAccessException or ArgumentException
            or InvalidOperationException)
        {
            _bridgeConnectionSettings = null;
        }
        finally { _restoringBridgeSettings = false; }
        TrafficStationCombo.ItemsSource = StationLabels;
        TrafficStationCombo.SelectedIndex = 0;
        PhaseTargetCombo.ItemsSource = PhaseLabels;
        PhaseTargetCombo.SelectedIndex = 0;
        SessionGrid.ItemsSource = _workspace.Sessions;
        TrafficGrid.ItemsSource = _trafficTargets;
        HistoryButton.IsEnabled = _history is not null;
        AudioSettingsButton.IsEnabled = _audioSettings is not null;
        CoverageButton.IsEnabled = _coverage is not null;

        _loadingPhraseologyLanguage = true;
        PhraseologyLanguageCombo.ItemsSource = new[] { "中文", "English" };
        PhraseologyLanguageCombo.SelectedIndex =
            _workspace.PhraseologyLanguage == AtcPhraseologyLanguage.English ? 1 : 0;
        _loadingPhraseologyLanguage = false;

        _loadingInternetCafeMode = true;
        InternetCafeModeCheckBox.IsChecked = _internetCafeMode;
        _loadingInternetCafeMode = false;

        _bridgeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _bridgeTimer.Tick += BridgeTimer_Tick;

        AppendLog("Chinese AI ATC Pro 已启动；当前未连接 MSFS 2024。");
        AppendLog("连接模拟器后将自动建立本机航班；手动调试会话在“设置 → 高级设置”中。");
        AppendLog(historyStartupMessage);
        AppendLog(clearanceStartupMessage);
        AppendLog(handoffStartupMessage);
        AppendLog(HostStartupOptions.GroundHandoffNotice);
        OnSpeechStatus(_speech.Status);
        if (!string.IsNullOrWhiteSpace(speechCompositionMessage))
        {
            AppendLog(speechCompositionMessage);
            SpeechStatusText.ToolTip = speechCompositionMessage;
        }
        _speechTimer.Start();
        AppendLog(crewEventStartupMessage);
        AppendLog(audioSettingsStartupMessage);
        AppendLog(coverageStartupMessage);
        AppendLog(radioPanelStartupMessage);
        AppendLog(safeExitStartupMessage);
        AppendLog(accountCloudStartupMessage);
        _releaseAcceptance.ObserveContinuity(_accountCloud);
        AppendLog(_releaseAcceptance.DescribeStatus());
        AppendLog(_aiCandidate.SafeStatusText);
        _ = TryAutoRestoreLoginAsync();
        _ = CheckUpdateAtStartupAsync();
        UpdateSidebarCounts();
        UpdateDashboard();
    }

    private void UpdateSidebarCounts()
    {
        SidebarCountFlight.Text = CountToolButtons("ToolsGroupFlightPlan");
        SidebarCountComms.Text = CountToolButtons("ToolsGroupComms");
        SidebarCountTools.Text = CountToolButtons("ToolsGroupFlightTools");
        SidebarCountRecords.Text = CountToolButtons("ToolsGroupRecords");
        SidebarCountSettings.Text = CountToolButtons("ToolsGroupDiagnostics");
    }

    private string CountToolButtons(string panelName) =>
        FindName(panelName) is Panel panel
            ? panel.Children.OfType<Button>().Count().ToString()
            : "0";

    private void AddAircraftButton_Click(object sender, RoutedEventArgs e)
    {
        var key = AircraftKeyBox.Text.Trim();
        var callsign = CallsignBox.Text.Trim();
        if (key.Length == 0 || callsign.Length == 0)
        {
            StatusText.Text = "请输入航空器键和呼号。";
            return;
        }

        if (key.StartsWith("sim:", StringComparison.OrdinalIgnoreCase))
        {
            StatusText.Text = "稳定键 sim: 前缀保留给模拟器数据源。";
            return;
        }

        if (StationCombo.SelectedIndex < 0 || StationCombo.SelectedIndex >= StationValues.Length)
        {
            StatusText.Text = "请选择有效的初始管制席位。";
            return;
        }

        try
        {
            var result = _workspace.AddAircraft(key, callsign, StationValues[StationCombo.SelectedIndex]);
            if (!result.IsRegistered)
            {
                StatusText.Text = result.Message;
                AppendLog($"注册失败：{result.Message}");
                return;
            }

            StatusText.Text = $"已注册离线会话 {result.AircraftKey}。";
            AppendLog($"新建离线会话：{result.AircraftKey} / {callsign} / {StationLabels[StationCombo.SelectedIndex]}");
            AircraftKeyBox.Clear();
            CallsignBox.Clear();
            SelectSession(result.AircraftKey);
            AircraftKeyBox.Focus();
        }
        catch (ArgumentException error)
        {
            StatusText.Text = $"输入无效：{error.Message}";
        }
    }

    private void RemoveButton_Click(object sender, RoutedEventArgs e)
    {
        if (SessionGrid.SelectedItem is not AtcSessionSummary selected)
        {
            StatusText.Text = "请先选择一个会话。";
            return;
        }

        if (_workspace.RemoveAircraft(selected.AircraftKey))
        {
            _automation.ForgetSession(selected.AircraftKey);
            AppendLog($"已移除会话：{selected.AircraftKey} / {selected.Callsign}");
            StatusText.Text = $"已移除会话 {selected.AircraftKey}。";
            MessageInput.Clear();
        }
        else
        {
            StatusText.Text = "会话不存在或已被移除。";
        }
    }

    private void BrowseBridgeButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择 ChineseAiAtcBridge.exe",
            Filter = "ChineseAiAtcBridge.exe|ChineseAiAtcBridge.exe|可执行文件 (*.exe)|*.exe|所有文件 (*.*)|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) == true)
        {
            _customBridgePath = true;
            _configuredBridgePath = dialog.FileName;
            BridgePathBox.Text = dialog.FileName;
            _bridgeConnectionSettings?.Save(
                dialog.FileName, BridgeStationCombo.SelectedIndex, explicitCustomBridge: true);
        }
    }

    // One-click connect: the coordinator resolves the Bridge (explicit path,
    // otherwise the bundled copy beside the Host / in its bridge subfolder),
    // starts the supervisor through the launcher below, and only reports
    // success on real SimConnect connection evidence. Any failure tears the
    // supervisor back down and shows the reason instead of retrying silently.
    private async void ConnectBridgeButton_Click(object sender, RoutedEventArgs e)
    {
        if (_bridgeSupervisor is not null)
            return;

        if (BridgeStationCombo.SelectedIndex < 0 || BridgeStationCombo.SelectedIndex > HostBridgeConnectionSettings.AutomaticStationIndex)
        {
            SetBridgeStatus("连接失败：初始席位无效，请在高级诊断里重新选择席位。");
            return;
        }

        AirportCatalog catalog;
        // Live facilities are authoritative for the simulator airport. The historical
        // ledger remains in the diagnostic tools, but is not read by normal connection.
        var ledger = new MsfsAirportMappingLedger();
        const string mappingSource = "实时模拟器设施（无需映射账本）";
        var dataDirectory = Path.Combine(AppContext.BaseDirectory, "data");
        try
        {
            catalog = AirportCatalogJson.Deserialize(
                File.ReadAllText(Path.Combine(dataDirectory, "airport-catalog.json")));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or JsonException or ArgumentException)
        {
            SetBridgeStatus($"连接失败：无法读取内置机场数据：{error.Message}");
            return;
        }

        FrequencyPlan? frequencyPlan = null;
        try
        {
            var planPath = Path.Combine(dataDirectory, "frequency-plan.json");
            if (File.Exists(planPath))
                frequencyPlan = FrequencyPlanJson.Deserialize(File.ReadAllText(planPath));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or JsonException or InvalidDataException or NotSupportedException
            or ArgumentException or System.Security.SecurityException)
        {
            AppendLog($"项目频率计划未加载，当前机场只能识别名称：{error.Message}");
        }

        var stationIndex = BridgeStationCombo.SelectedIndex;
        AtcStation? station = stationIndex == HostBridgeConnectionSettings.AutomaticStationIndex
            ? null : StationValues[stationIndex];
        var launcher = new SupervisorBridgeLauncher(bridgePath =>
        {
            _bridgeOperatorStation = station;
            var supervisor = new LiveAirportBridgeSupervisor(token =>
                new LiveAirportBridgeHost(bridgePath, catalog, ledger, currentScene: null, cancellation: token));
            _bridgeSupervisor = supervisor;
            _activeBridgePath = bridgePath;
            _currentAirport = new HostCurrentAirportWorkspace(
                catalog, ledger, frequencyPlan, mappingSource: mappingSource, runtimeOnly: true);
            // PC-01 runtime identification: Bridge on-demand facilities,
            // no ledger required; reconnect invalidates cached facilities.
            _airportFacilityCache.Invalidate();
            _liveAirportIdentity.Invalidate();
            _pc01Runtime?.OnBridgeReconnected();
            _pc01Runtime = new HostPc01RuntimeLinkage(
                new Pc01RuntimeAirportIdentification(catalog,
                    new HostPc01BridgeFacilitySource(bridgePath, _airportFacilityCache.RunAsync),
                    frequencyPlan));
            UpdateCurrentAirport(_currentAirport.Current);
            _lastBridgeProcess = null;
            _lastFlightSequence = null;
            ClearTrafficView();
            _bridgeTimer.Start();
            SetBridgeControls(connected: true);
            _dashboardConnection = DashboardConnectionState.Disconnected;
            _dashboardConnectionDetail = "Bridge 监督器已启动，等待 SimConnect 连接与遥测。";
            SetBridgeStatus("正在连接 MSFS 2024…",
                "Bridge 监督器已启动，等待 SimConnect 连接与遥测。");
            UpdateDashboard();
            AppendLog("已启动 Bridge 监督器（实验性本机接入）。");
            return supervisor;
        });
        _bridgeOneClick = new HostBridgeOneClickConnector(
            launcher, AppContext.BaseDirectory,
            new HostBridgeOneClickOptions
            {
                // No SDK / no manual DLL: detect the game-provided
                // SimConnect_internal.dll before launching the Bridge.
                SimConnectRuntimeDetector =
                    new HostSimConnectRuntimeDetector().Detect
            });
        _bridgeOneClick.StatusChanged += (_, statusText) =>
            Dispatcher.Invoke(() => SetBridgeStatus(statusText));
        _bridgeConnectCts?.Dispose();
        _bridgeConnectCts = new CancellationTokenSource();

        var preferredPath = BridgePathBox.Text.Trim();
        if (!string.Equals(preferredPath, _configuredBridgePath ?? string.Empty, StringComparison.OrdinalIgnoreCase))
            _customBridgePath = preferredPath.Length > 0;
        HostBridgeOneClickResult result;
        _bridgeConnectInProgress = true;
        try
        {
            result = await _bridgeOneClick.ConnectAsync(
                string.IsNullOrWhiteSpace(preferredPath) ? null : preferredPath,
                _bridgeConnectCts.Token);
        }
        catch (Exception error)
        {
            // The coordinator converts expected failures into results; anything
            // escaping it must still not leave a half-started supervisor.
            _bridgeConnectInProgress = false;
            await DisconnectBridgeAsync();
            SetBridgeStatus($"一键连接失败：{error.Message}");
            AppendLog($"一键连接失败：{error.Message}");
            return;
        }

        _bridgeConnectInProgress = false;
        if (result.Success)
        {
            if (result.BridgePath is not null)
            {
                BridgePathBox.Text = result.BridgePath;
                _configuredBridgePath = result.BridgePath;
                _bridgeConnectionSettings?.Save(result.BridgePath, stationIndex, _customBridgePath);
            }
            SetBridgeStatus("已连接 MSFS 2024，可以开始飞行。",
                "Bridge 已连接（SimConnect 连接已确认）。");
            AppendLog("一键连接成功：Bridge 已连接。");
            return;
        }

        // Failure: restore the disconnected state, then surface the reason.
        await DisconnectBridgeAsync();
        SetBridgeStatus(result.Message);
        _dashboardConnectionDetail = result.Message;
        UpdateDashboard();
        AppendLog($"一键连接失败：{result.Message}");
    }

    /// <summary>
    /// Adapts the existing supervisor/session to the one-click coordinator.
    /// IsConnected requires the live session's SimConnect flag; a supervisor
    /// that already restarted once means the first Bridge session ended
    /// before connecting, which is reported instead of retrying silently.
    /// </summary>
    private sealed class SupervisorBridgeLauncher(
        Func<string, LiveAirportBridgeSupervisor> startSupervisor)
        : IBridgeConnectionLauncher
    {
        public Task<IBridgeConnectionHandle> StartAsync(
            string bridgePath, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<IBridgeConnectionHandle>(
                new SupervisorBridgeHandle(startSupervisor(bridgePath)));
        }
    }

    private sealed class SupervisorBridgeHandle(LiveAirportBridgeSupervisor supervisor)
        : IBridgeConnectionHandle
    {
        private bool _disposed;

        public bool IsConnected =>
            (supervisor.CurrentSession as LiveAirportBridgeHost)?.IsConnected == true;

        public bool HasExited =>
            supervisor.RestartCount > 0
            || supervisor.State == LiveAirportBridgeSupervisorState.Stopped;

        public string? FailureReason => supervisor.LastFailure;

        public async ValueTask DisposeAsync()
        {
            if (_disposed)
                return;
            _disposed = true;
            await supervisor.DisposeAsync();
        }
    }

    private async void DisconnectBridgeButton_Click(object sender, RoutedEventArgs e) =>
        await DisconnectBridgeAsync();

    private async Task DisconnectBridgeAsync()
    {
        // Cancels a one-click connect still waiting for SimConnect evidence.
        _bridgeConnectCts?.Cancel();
        _bridgeTimer.Stop();
        ClearSpeechReviewDraft();
        _speech.CancelAll("Bridge 断开，旧通话与播报已取消。");
        _workspace.RadioHandoffs?.CancelAll("Bridge 断开，移交已撤销。");
        _pushbackLinkage.Revoke("Bridge 已断开，推出自动控制撤销；未盲发 STOP，请人工确认飞机。");
        _captainAnnouncements.Dispose();
        _automation.ClearAutoAdmittedSessions();
        _latestTraffic = null;
        _lastSeenTraffic = null;
        _lastFlightSequence = null;
        ClearTrafficView();
        _ownshipStrip.Clear();
        var supervisor = _bridgeSupervisor;
        _bridgeSupervisor = null;
        _activeBridgePath = null;
        _currentAirport = null;
        _pc01Generation = null;
        _airportFacilityCache.Invalidate();
        _liveAirportIdentity.Invalidate();
        _pc01Runtime?.OnBridgeReconnected();
        _pc01Runtime = null;
        UpdateCurrentAirport(null);
        _lastBridgeProcess = null;
        _dashboardConnection = DashboardConnectionState.Disconnected;
        _dashboardConnectionDetail = null;
        SetBridgeControls(connected: false);

        if (supervisor is null)
            return;

        if (!_bridgeConnectInProgress && _bridgeOneClick is not null)
            await _bridgeOneClick.DisconnectAsync();

        ConnectBridgeButton.IsEnabled = false;
        SetBridgeStatus("正在断开…", "正在断开 Bridge...");
        try
        {
            await supervisor.DisposeAsync();
        }
        catch (Exception)
        {
            // The user-facing status below remains authoritative; never mask a
            // Bridge shutdown error with an unhandled UI exception.
        }

        SetBridgeControls(connected: false);
        SetBridgeStatus("未连接。先打开 MSFS 2024 进入飞行，再点一键连接。", "未连接。");
        AppendLog("Bridge 已断开；本机自动会话与交通会话已移除。");
        UpdateSelectedSession();
    }

    private readonly HashSet<string> _optionalTelemetryErrors = [];

    private void TryOptionalTelemetryAction(string feature, Action action)
    {
        try
        {
            action();
            _optionalTelemetryErrors.Remove(feature);
        }
        catch (Exception error)
        {
            if (_optionalTelemetryErrors.Add(feature))
            {
                HostFeatureDiagnostics.Record(feature, error);
                AppendLog($"{feature}暂不可用（{error.GetType().Name}）；已记录诊断。");
            }
        }
    }

    private void BridgeTimer_Tick(object? sender, EventArgs e)
    {
        var supervisor = _bridgeSupervisor;
        if (supervisor is null)
        {
            _pushbackLinkage.Observe();
            return;
        }

        var currentSession = supervisor.CurrentSession;
        var process = currentSession?.ProcessInstance;
        if (process != _lastBridgeProcess)
        {
            ClearSpeechReviewDraft();
            _speech.CancelAll("Bridge 进程已变化，旧通话与播报已取消。");
            _workspace.RadioHandoffs?.CancelAll("Bridge 进程已变化，旧移交撤销。");
            _lastBridgeProcess = process;
            _pc01Generation = null;
            _currentAirport?.Reset();
            _airportFacilityCache.Invalidate();
            _liveAirportIdentity.Invalidate();
            _pc01Runtime?.OnBridgeReconnected();
            _automation.ClearAutoAdmittedSessions();
            _phaseLinkage.Reset();
            FinishRecordLinkage();
            _lastFlightSequence = null;
            ClearTrafficView();
        }

        var isConnected = (currentSession as LiveAirportBridgeHost)?.IsConnected == true;
        if (!isConnected)
        {
            _liveAirportIdentity.Invalidate();
            if (!_speech.IsOfflineSimulation && (_speech.IsCapturing || _speech.IsRecognizing || _speech.IsDevicePlaying))
            {
                ClearSpeechReviewDraft();
                _speech.CancelAll("Bridge 连接失效，旧语音已取消。");
            }
            _workspace.RadioHandoffs?.CancelAll("Bridge 连接不可用，移交已撤销。");
            _pushbackLinkage.Observe();
            _automation.ClearAutoAdmittedSessions();
            ClearTrafficView();
            _radioPanel.ClearTelemetry();
            _currentAirport?.Reset();
            UpdateCurrentAirport(null);
            var failure = supervisor.LastFailure;
            SetBridgeStatus(
                "正在连接 MSFS 2024…" +
                (string.IsNullOrWhiteSpace(failure) ? string.Empty : $"最近错误：{failure}"),
                $"Bridge 状态：{supervisor.State}；SimConnect 尚未连接。" +
                (string.IsNullOrWhiteSpace(failure) ? string.Empty : $" 最近错误：{failure}"));
            _dashboardConnection = DashboardConnectionState.Disconnected;
            _dashboardConnectionDetail = string.IsNullOrWhiteSpace(failure)
                ? "正在等待模拟器连接：请确认 MSFS 2024 已启动并进入飞行。"
                : $"尚未连接模拟器：{failure} 请确认 MSFS 2024 已启动并进入飞行。";
            UpdateDashboard();
            return;
        }

        var telemetry = supervisor.LatestTelemetry;
        if (telemetry is null || telemetry.CurrentAgeSeconds is not (>= 0 and <= 2))
        {
            _liveAirportIdentity.Invalidate();
            ClearSpeechReviewDraft();
            if (_speech.IsCapturing || _speech.IsRecognizing || _speech.IsDevicePlaying)
                _speech.CancelAll("Bridge 遥测已失效，旧通话已取消。");
            _workspace.RadioHandoffs?.CancelAll("Bridge 遥测已失效，移交已撤销。");
            ClearTrafficView();
            _ownshipStrip.Clear();
            _pushbackLinkage.Observe();
            _radioPanel.ClearTelemetry();
            _currentAirport?.Reset();
            UpdateCurrentAirport(null);
            SetBridgeStatus("已连接，等待飞行数据…", "SimConnect 已连接，等待有效遥测。");
            _dashboardConnection = DashboardConnectionState.WaitingForTelemetry;
            _dashboardConnectionDetail = "等待新鲜飞行遥测（超过 2 秒不使用旧数据）。";
            UpdateDashboard();
            return;
        }

        _radioPanel.ObserveTelemetry(telemetry.Json, DateTimeOffset.UtcNow);

        var flightChanged = false;
        if (BridgeTelemetryIdentity.TryReadFlightSequence(telemetry.Json, out var flightSequence))
        {
            if (_lastFlightSequence is { } previous && previous != flightSequence)
            {
                _automation.ClearAutoAdmittedSessions();
                _phaseLinkage.Reset();
                FinishRecordLinkage();
                ClearTrafficView();
                _ownshipStrip.Clear();
                flightChanged = true;
                _currentAirport?.Reset();
                _airportFacilityCache.Invalidate();
                _liveAirportIdentity.Invalidate();
                _pc01Runtime?.OnBridgeReconnected();
                AppendLog("检测到飞行或机型变化，已清理交通会话。");
            }
            _lastFlightSequence = flightSequence;
        }

        const string userKey = BridgeUserAircraftSessionTracker.AircraftKey;
        var previousSummary = _workspace.GetSummary(userKey);
        var previousSessionId = previousSummary?.SessionId;
        var previousStation = previousSummary?.ActiveStation ?? AtcStation.Unknown;
        var observed = _automation.ObserveUserTelemetry(
            telemetry, _bridgeOperatorStation);
        // PC-13: fresh ownship telemetry drives captain/cabin/checklist/
        // destination linkage after the session phase path above; stale,
        // paused or incomplete telemetry, takeover or a disabled automatic
        // announcement switch fail closed inside the linkage.
        TryOptionalTelemetryAction("阶段广播与检查单", () => _phaseLinkage.Observe(
            userKey, telemetry.Json, observed.Callsign,
            DateTimeOffset.UtcNow,
            TimeSpan.FromSeconds(telemetry.CurrentAgeSeconds),
            autoEnabled: _captainAnnouncements.AutoPhaseEnabled
                && _cabinAnnouncements.AutoPhaseEnabled,
            takeoverActive: _pilotTakeover.IsTakeoverActive(userKey), liveTelemetry: telemetry));
        TryOptionalTelemetryAction("航程记录", () => TryRecordBridgeStatus(telemetry));
        var currentSummary = _workspace.GetSummary(userKey);
        if (observed.SessionChanged)
            _ownshipStrip.Clear();
        TryOptionalTelemetryAction("航线与当前机场", () => TryRecordRouteTelemetry(
            telemetry,
            observed.Callsign ?? currentSummary?.Callsign,
            currentSummary is null ? null : AtcLabels.Phase(currentSummary.CurrentFlightPhase)));
        TryOptionalTelemetryAction("下降预告与导航兼容", () =>
            ObserveFlightPlanNavigation(telemetry, currentSummary));
        TryRecordStationChange(userKey, previousSessionId, previousStation);
        if (observed.SessionChanged && observed.Callsign is not null)
        {
            AppendLog($"本机呼号会话：{observed.Callsign}。");
            if (SessionGrid.SelectedItem is null)
                SelectSession(BridgeUserAircraftSessionTracker.AircraftKey);
        }

        if (!flightChanged)
            TryOptionalTelemetryAction("交通显示", () => RefreshTrafficView(supervisor.LatestTraffic));
        TryOptionalTelemetryAction("跑道实时观察", RefreshLiveRunwayView);

        SetBridgeStatus(
            observed.Callsign is null
                ? "已连接，等待本机呼号…"
                : $"已连接，本机呼号 {observed.Callsign}，可以开始飞行。",
            observed.Callsign is null
                ? "SimConnect 已连接，遥测有效；尚未取得有效的本机呼号。"
                : $"SimConnect 已连接，遥测有效；本机呼号 {observed.Callsign}。");
        _dashboardConnection = DashboardConnectionState.Connected;
        _dashboardConnectionDetail = null;
        UpdateDashboard();
        // PC-21: the shared pushback workspace is driven here every 500 ms,
        // whether or not the pushback window is open.
        _ = DrivePushbackAsync();
    }

    private async Task DrivePushbackAsync()
    {
        try
        {
            await _pushbackLinkage.TickAsync();
        }
        catch (Exception error) when (error is IOException or InvalidOperationException
            or ObjectDisposedException or OperationCanceledException or TimeoutException)
        {
            AppendLog($"自动推出轮询未完成：{error.Message}");
        }
    }

    private async void SendByKeyButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isSending)
            return;

        if (SessionGrid.SelectedItem is not AtcSessionSummary selected)
        {
            StatusText.Text = "请先选择目标会话。";
            return;
        }

        await SubmitMessageAsync(selected.AircraftKey, byCallsign: false);
    }

    private async void SendByCallsignButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isSending)
            return;

        await SubmitMessageAsync(null, byCallsign: true);
    }

    private async void QuickAtcRequestButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isSending || _closing || sender is not Button { Tag: string tag }
            || !Enum.TryParse<AtcIntent>(tag, out var intent)
            || HostQuickAtcRequests.Message(intent) is not { } message)
            return;
        const string key = BridgeUserAircraftSessionTracker.AircraftKey;
        var session = _workspace.GetSummary(key);
        if (session is null || !IsCurrentBridgeOwnship(session.Callsign))
        {
            StatusText.Text = "请先连接模拟器，等待本机身份与实时遥测就绪。";
            AppendLog(StatusText.Text);
            return;
        }
        if (session.ActiveStation == AtcStation.Unknown)
        {
            StatusText.Text = "当前管制席位尚未就绪，请等待机场识别或检查电台。";
            AppendLog(StatusText.Text);
            return;
        }
        if (session.HasPendingReadback || session.PendingHandoffStation is not null)
        {
            StatusText.Text = "仍有待复诵或移交通话，请先完成当前通话。";
            AppendLog(StatusText.Text);
            return;
        }
        try
        {
            SelectSession(key);
            // Use the typed, currently owned session key, not a guessed callsign
            // or the arbitrary aircraft selected in the developer session grid.
            await SubmitMessageAsync(key, byCallsign: false, recognizedMessage: message);
        }
        catch (Exception error)
        {
            StatusText.Text = "快捷申请处理失败，当前许可未确认。";
            AppendLog(StatusText.Text);
            HostFeatureDiagnostics.Record("快捷申请", error);
        }
    }

    private async Task SubmitMessageAsync(string? selectedAircraftKey, bool byCallsign,
        string? recognizedMessage = null, HostPilotMessageSource source = HostPilotMessageSource.Text)
    {
        if (_isSending || _closing) return;
        var message = recognizedMessage ?? MessageInput.Text;
        if (string.IsNullOrWhiteSpace(message))
        {
            StatusText.Text = "请输入通话内容。";
            MessageInput.Focus();
            return;
        }

        var useAi = AiCandidateCheckBox.IsChecked == true && _aiCandidate.Provider is not null;
        _isSending = true;
        UpdateSelectedSession();
        AiCandidateStatusText.Text = useAi
            ? $"AI 候选：正在等待供应商响应...（{_aiCandidate.SafeStatusText}）"
            : _aiCandidate.Mode == HostAiCandidateMode.InvalidConfiguration
                ? _aiCandidate.SafeStatusText
                : "AI 候选：未启用。";

        var stationsBefore = _workspace.Sessions.ToDictionary(
            summary => summary.SessionId,
            summary => summary.ActiveStation);
        AtcPilotMessageRoutingResult result;
        HostClearanceAttempt clearance;
        try
        {
            var selection = _selectionSessionId;
            var dialogue = await _dialogue.SendAsync(selectedAircraftKey, message, byCallsign, source,
                useAi ? _aiCandidate.Provider : null, () => _selectionSessionId == selection,
                providerTimeout: _aiCandidate.ProviderTimeout);
            result = dialogue.Routing;
            clearance = dialogue.Clearance;
        }
        catch (ArgumentException error)
        {
            StatusText.Text = $"无法发送：{error.Message}";
            return;
        }
        finally
        {
            _isSending = false;
            RecognizedFieldsText.Text = _workspace.LastRecognizedSummary;
            UpdateSelectedSession();
        }

        var routeLabel = byCallsign ? "按呼号" : selectedAircraftKey ?? "未指定";
        var sourceLabel = source switch
        {
            HostPilotMessageSource.Speech => "语音",
            HostPilotMessageSource.OfflineSimulation => "离线模拟识别",
            HostPilotMessageSource.DeviceReadback => "设备复诵",
            HostPilotMessageSource.OfflineDeviceReadback => "离线模拟设备复诵",
            _ => "文本"
        };
        AppendLog($"飞行员（{routeLabel} / {sourceLabel}）：{message}");
        if (useAi)
        {
            var evaluation = result.AiIntentCandidateEvaluation;
            AppendLog(evaluation is null
                ? "AI 候选：未调用（消息未进入会话处理）。"
                : $"AI 候选：{AtcLabels.AiCandidateStatus(evaluation.Status)}（{evaluation.ProviderId}）。");
        }

        if (result.IsProcessed)
        {
            if (clearance.Status == HostClearanceAttemptStatus.SessionChanged)
            {
                // A permission attempt may have yielded while the aircraft was replaced.
                // Do not send the stale response to the replacement aircraft or speech queue.
                AppendLog("通话后会话已变化，旧许可及回复未播报。");
                StatusText.Text = "会话已变化，请按当前会话重新申请。";
            }
            else
            {
                TryRecordProcessedMessage(result, stationsBefore, message);
                if (clearance is { Status: HostClearanceAttemptStatus.Generated, Phraseology: { } authorized })
                {
                    AppendLog($"许可话术（{result.AircraftKey}，{clearance.Message}）：{authorized.Text}");
                    StatusText.Text = clearance.Message;
                }
                else if (result.Response!.HandoffReadbackStatus is { } handoffReadback)
                {
                    AppendLog(result.Response!.Text);
                    StatusText.Text = result.Response.Text;
                    if (handoffReadback == ReadbackStatus.Correct && result.AircraftKey is { } handoffKey
                        && _workspace.RadioHandoffs is { } handoffWorkspace)
                    {
                        // Manual transfer mode: readback alone must not tune.
                        // Wait for the configured frequency-transfer key (F10).
                        var snapshot = new HostReadbackWorkspace(_workspace).GetSnapshot(handoffKey);
                        if (snapshot is { FrequencyTransferMode: FrequencyTransferMode.Manual,
                                IsHandoffTransferAuthorized: false })
                        {
                            StatusText.Text = "移交复诵通过。当前为手动转频，请按转频键 "
                                + (_radioPanel?.Shortcuts.FrequencyTransferKey ?? "F10")
                                + " 授权后自动调谐并换席。";
                            AppendLog(StatusText.Text);
                        }
                        else
                        {
                        var previous = _workspace.GetSummary(handoffKey);
                        StatusText.Text = "移交复诵通过，正在核验备用调谐及激活回执。";
                        _isSending = true;
                        UpdateSelectedSession();
                        HostRadioHandoffStatus handoff;
                        try { handoff = await handoffWorkspace.ExecuteAuthorizedAsync(handoffKey); }
                        finally { _isSending = false; UpdateSelectedSession(); }
                        StatusText.Text = handoff.Describe();
                        AppendLog(handoff.Describe());
                        if (handoff.Stage == HostHandoffStage.Completed && previous is not null)
                            TryRecordStationChange(handoffKey, previous.SessionId, previous.ActiveStation);
                        }
                    }
                }
                else if (result.Response!.ClearanceReadbackStatus is { } readback)
                {
                    StatusText.Text = readback switch
                    {
                        ReadbackStatus.Correct => "许可复诵通过，待复诵已清除。",
                        ReadbackStatus.Incorrect => "许可复诵错误，等待纠正复诵。",
                        _ => "许可复诵不完整，继续等待复诵。"
                    };
                    AppendLog($"{StatusText.Text} {result.Response!.Text}");
                }
                else if (clearance.Status != HostClearanceAttemptStatus.NotApplicable)
                {
                    AppendLog(clearance.Message);
                    StatusText.Text = clearance.Message;
                }
                else
                {
                    AppendLog($"管制（{result.AircraftKey}）：{result.Response!.Text}");
                    StatusText.Text = $"已处理；目标会话 {result.AircraftKey}。";
                }
            }
            if (recognizedMessage is null) MessageInput.Clear();
        }
        else
        {
            var matches = result.MatchingAircraftKeys.Count == 0
                ? string.Empty
                : $" 匹配会话：{string.Join("、", result.MatchingAircraftKeys)}。";
            AppendLog($"路由 {result.Status}：{result.Message}{matches}");
            StatusText.Text = $"{result.Status}：{result.Message}{matches}";
        }

        ShowAiEvaluation(result, useAi);
        SelectSession(result.AircraftKey ?? selectedAircraftKey);
    }

    private bool IsCurrentBridgeOwnship(string sessionCallsign)
    {
        var telemetry = _bridgeSupervisor?.LatestTelemetry;
        return (_bridgeSupervisor?.CurrentSession as LiveAirportBridgeHost)?.IsConnected == true
            && telemetry is not null && telemetry.ProcessInstance == _lastBridgeProcess
            && telemetry.CurrentAgeSeconds is >= 0 and <= 2
            && BridgeTelemetryIdentity.TryReadFlightSequence(telemetry.Json, out var sequence)
            && sequence == _lastFlightSequence
            && BridgeTelemetryIdentity.TryReadCallsign(telemetry.Json, out var callsign)
            && BridgeTelemetryIdentity.CallsignsMatch(callsign, sessionCallsign);
    }

    private bool IsClearanceOwnshipSession(HostClearanceSessionSnapshot session)
    {
        var airport = _currentAirport?.Current;
        var now = DateTimeOffset.UtcNow;
        return session.AircraftKey == BridgeUserAircraftSessionTracker.AircraftKey
            && IsCurrentBridgeOwnship(session.Callsign)
            && ((session.ActiveStation == AtcStation.Center && session.CurrentFlightPhase == FlightPhase.Cruise)
                || (airport is { IsIdentified: true }
                    && airport.EvaluatedAtUtc <= now && now - airport.EvaluatedAtUtc <= TimeSpan.FromSeconds(5)));
    }

    private BridgeRadioTelemetry? ReadClearanceRadioObservation()
    {
        var telemetry = _bridgeSupervisor?.LatestTelemetry;
        if (telemetry is null || telemetry.ProcessInstance != _lastBridgeProcess
            || telemetry.CurrentAgeSeconds is not (>= 0 and <= 2))
            return null;
        // Derive the receipt time from the monotonic age, never refresh a cached sample.
        var received = DateTimeOffset.UtcNow - TimeSpan.FromSeconds(telemetry.CurrentAgeSeconds);
        return BridgeRadioTelemetryParser.TryParse(telemetry.Json, received, out var radio)
            ? radio : null;
    }

    private void ShowAiEvaluation(AtcPilotMessageRoutingResult result, bool useAi)
    {
        if (!useAi)
        {
            AiCandidateStatusText.Text =
                _aiCandidate.Mode == HostAiCandidateMode.InvalidConfiguration
                    ? _aiCandidate.SafeStatusText
                    : "AI 候选：未启用。";
            return;
        }

        var evaluation = result.AiIntentCandidateEvaluation;
        if (evaluation is null)
        {
            AiCandidateStatusText.Text = "AI 候选：未处理（消息未进入会话）。";
            return;
        }

        AiCandidateStatusText.Text =
            $"AI 候选：{AtcLabels.AiCandidateStatus(evaluation.Status)}｜供应商 {evaluation.ProviderId}｜" +
            $"提议 {AtcLabels.Intent(evaluation.ProposedIntent)} → 最终 {AtcLabels.Intent(evaluation.EffectiveIntent)}。";
    }

    private void ClearLogButton_Click(object sender, RoutedEventArgs e)
    {
        LogBox.Clear();
        CallLogEmptyState.Visibility = Visibility.Visible;
    }

    private void ApplyPhaseButton_Click(object sender, RoutedEventArgs e)
    {
        if (SessionGrid.SelectedItem is not AtcSessionSummary selected
            || PhaseTargetCombo.SelectedIndex < 0
            || PhaseTargetCombo.SelectedIndex >= PhaseValues.Length)
        {
            StatusText.Text = "请先选择会话和目标飞行阶段。";
            return;
        }

        var targetPhase = PhaseValues[PhaseTargetCombo.SelectedIndex];
        var result = _automation.TransitionFlightPhaseManually(
            selected.AircraftKey,
            selected.CurrentFlightPhase,
            targetPhase);
        StatusText.Text =
            $"阶段操作（{AtcLabels.Phase(selected.CurrentFlightPhase)} → {AtcLabels.Phase(targetPhase)}）：{result.Message}";
        AppendLog($"{selected.AircraftKey} 阶段操作：{result.Message}");
        SelectSession(selected.AircraftKey);
    }

    private void SessionGrid_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        UpdateSelectedSession();

    private void SelectSession(string? aircraftKey)
    {
        var item = aircraftKey is null
            ? null
            : SessionGrid.Items.Cast<AtcSessionSummary>()
                .FirstOrDefault(summary => summary.AircraftKey == aircraftKey);
        SessionGrid.SelectedItem = item;
        if (item is not null)
            SessionGrid.ScrollIntoView(item);
        UpdateSelectedSession();
    }

    private void RefreshWorkspaceKeepingSelection()
    {
        var selectedKey = (SessionGrid.SelectedItem as AtcSessionSummary)?.AircraftKey;
        _workspace.Refresh();
        if (selectedKey is null)
            UpdateSelectedSession();
        else
            SelectSession(selectedKey);
    }

    private void UpdateSelectedSession()
    {
        UpdateDashboard();
        if (_radioPanel is not null && PttKeyText is not null && ReadbackShortcutButton is not null)
        {
            PttKeyText.Text = "快捷键 " + _radioPanel.Shortcuts.PttKey;
            ReadbackShortcutButton.Content = "复诵 " + _radioPanel.Shortcuts.ReadbackKey;
        }
        QuickRequestsPanel.IsEnabled = !_isSending;
        MessageInput.IsEnabled = !_isSending;
        SendByCallsignButton.IsEnabled = !_isSending;
        AiCandidateCheckBox.IsEnabled = !_isSending && _aiCandidate.IsEnabled;
        PhaseTargetCombo.IsEnabled = false;
        ApplyPhaseButton.IsEnabled = false;

        if (SessionGrid.SelectedItem is not AtcSessionSummary selected)
        {
            SelectedSessionText.Text = "未选择会话。";
            SendByKeyButton.IsEnabled = false;
            RemoveButton.IsEnabled = false;
            _phaseComboAircraftKey = null;
            // Collection refresh can temporarily clear WPF selection. Revoke
            // only after restoration has had a chance to complete.
            if (_speech is not null && _selectedVoiceKey is not null)
                _ = Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                {
                    if (!_closing && SessionGrid.SelectedItem is not AtcSessionSummary && _selectedVoiceKey is not null)
                    {
                        ClearSpeechReviewDraft();
                        _selectedVoiceKey = _selectionSessionId = null;
                        _speech.Select(null);
                    }
                }));
            return;
        }

        var lastReply = string.IsNullOrWhiteSpace(selected.LastControllerResponse)
            ? "（无）"
            : selected.LastControllerResponse;
        var persistence = AtcLabels.Persistence(selected.EventJournalPersistenceStatus);
        if (!string.IsNullOrWhiteSpace(selected.EventJournalPersistenceErrorCode))
            persistence += $"（{selected.EventJournalPersistenceErrorCode}）";
        if (_speech is not null && (_selectedVoiceKey != selected.AircraftKey || _selectionSessionId != selected.SessionId))
        {
            ClearSpeechReviewDraft();
            _selectedVoiceKey = selected.AircraftKey;
            _selectionSessionId = selected.SessionId;
            _speech.Select(selected.AircraftKey);
            if (_configuredReadbackSessions.Add(selected.SessionId))
            {
                try
                {
                    var settings = new HostReadbackTriggerSettingsStore(HostReadbackTriggerSettingsStore.DefaultFilePath).EnsureLoaded();
                    var readback = new HostReadbackWorkspace(_workspace);
                    readback.ConfigureMode(selected.AircraftKey, settings.Mode);
                    readback.ConfigureTransferMode(selected.AircraftKey, settings.FrequencyTransferMode);
                }
                catch { /* default session modes retain safe behavior */ }
            }
        }
        SelectedSessionText.Text =
            $"航空器键 {selected.AircraftKey} ｜ 呼号 {selected.Callsign} ｜ 席位 {AtcLabels.Station(selected.ActiveStation)}" +
            $" ｜ 阶段 {AtcLabels.Phase(selected.CurrentFlightPhase)}" +
            $" ｜ 通话语言 {AtcLabels.Language(selected.PhraseologyLanguage)}" +
            $" ｜ 通话次数 {selected.HistoryCount}" +
            $" ｜ 历史存储 {persistence}\n" +
            $"最近管制回复：{lastReply}";
        SendByKeyButton.IsEnabled = !_isSending;
        PhaseTargetCombo.IsEnabled = !_isSending;
        ApplyPhaseButton.IsEnabled = !_isSending;
        if (!string.Equals(_phaseComboAircraftKey, selected.AircraftKey, StringComparison.Ordinal))
        {
            var currentPhaseIndex = Array.IndexOf(PhaseValues, selected.CurrentFlightPhase);
            PhaseTargetCombo.SelectedIndex = currentPhaseIndex >= 0 ? currentPhaseIndex : 0;
            _phaseComboAircraftKey = selected.AircraftKey;
        }
        var isBridgeOwned = selected.AircraftKey == BridgeUserAircraftSessionTracker.AircraftKey
            && _bridgeSupervisor is not null;
        RemoveButton.IsEnabled = !_isSending && !isBridgeOwned;
    }

    private void SetBridgeControls(bool connected)
    {
        var connectLabel = connected ? "断开连接" : "一键连接 MSFS 2024";
        SidebarConnectButton.Content = connectLabel;
        TopConnectButton.Content = connectLabel;
        BridgePathBox.IsEnabled = !connected;
        BrowseBridgeButton.IsEnabled = !connected;
        BridgeStationCombo.IsEnabled = !connected;
        ConnectBridgeButton.IsEnabled = !connected;
        DisconnectBridgeButton.IsEnabled = connected;
        UpdateSelectedSession();
    }

    /// <summary>
    /// Single connection-status sink: the main interface always shows the
    /// plain status and any failure reason; technical detail goes to the
    /// advanced-diagnostics card. Errors are never hidden from the player.
    /// </summary>
    private void SetBridgeStatus(string mainStatus, string? detailStatus = null)
    {
        MainConnectStatusText.Text = mainStatus;
        BridgeStatusText.Text = detailStatus ?? mainStatus;
        // Product UI wiring only: mirror the one-click coordinator's status
        // into the sidebar failure line so reasons stay on the main console.
        var isFailure = mainStatus.Contains("失败", StringComparison.Ordinal)
            || mainStatus.Contains("未找到", StringComparison.Ordinal)
            || mainStatus.Contains("无效", StringComparison.Ordinal);
        _dashboardConnectionDetail = isFailure ? mainStatus : _dashboardConnectionDetail;
        if (SidebarConnectionDetailText is not null)
        {
            SidebarConnectionDetailText.Text = isFailure ? mainStatus : string.Empty;
            SidebarConnectionDetailText.Visibility = isFailure
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
    }

    private void BridgeStationCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Auto-save configuration; the player never has to press save.
        if (_restoringBridgeSettings || _bridgeConnectionSettings is null
            || BridgeStationCombo.SelectedIndex < 0
            || BridgeStationCombo.SelectedIndex > HostBridgeConnectionSettings.AutomaticStationIndex)
            return;
        var path = BridgePathBox.Text.Trim();
        if (!string.Equals(path, _configuredBridgePath ?? string.Empty, StringComparison.OrdinalIgnoreCase))
            _customBridgePath = path.Length > 0;
        _bridgeConnectionSettings.Save(path, BridgeStationCombo.SelectedIndex, _customBridgePath);
    }

    private void RefreshTrafficView(BridgeTrafficObservation? traffic)
    {
        if (ReferenceEquals(traffic, _lastSeenTraffic) && traffic is not null)
            return;
        _lastSeenTraffic = traffic;
        _latestTraffic = traffic is { IsComplete: true } ? traffic : null;
        var view = HostTrafficDisplay.From(traffic);
        TrafficSnapshotText.Text = $"{view.StatusText}：{view.DetailText}";
        if (traffic is { IsComplete: true })
        {
            var removed = _automation.ObserveTraffic(traffic).RemovedCount;
            if (removed > 0)
                AppendLog($"完整交通快照缺少目标，已移除 {removed} 个交通会话。");
        }

        var selectedToken = (TrafficGrid.SelectedItem as HostTrafficDisplayRow)?.Target.TrafficToken;
        _trafficTargets.Clear();
        foreach (var row in view.Rows)
            _trafficTargets.Add(row);
        if (selectedToken is not null)
        {
            var match = _trafficTargets.FirstOrDefault(row => row.Target.TrafficToken == selectedToken);
            if (match is not null)
                TrafficGrid.SelectedItem = match;
        }
        UpdateTrafficSelection();
    }

    private static string BuildMultiplayerStatusText()
    {
        var view = MultiplayerTrafficPresenter.Present(
            MultiplayerCapabilityInfo.Unavailable("尚未接入多人联机交通适配器。"), null);
        return $"{view.CapabilityText} · {view.VisibleScopeText} · {view.StatusText}";
    }

    private void RefreshLiveRunwayView()
    {
        _liveRunwayMonitor ??= new HostLiveRunwayMonitor((ident, cancellation) =>
            new HostAirportFacilityGeometryService(() => _activeBridgePath, _airportFacilityCache.RunAsync)
                .LoadAsync(ident, cancellation));
        var view = _liveRunwayMonitor.Observe(ReadGroundMapTelemetry(), _currentAirport?.Current, DateTimeOffset.UtcNow);
        RunwayObservationText.Text = view.Message;
    }

    private void ClearTrafficView()
    {
        _liveRunwayMonitor?.Clear();
        _descentReview.Clear();
        RunwayObservationText.Text = "跑道观察：等待同航班新鲜遥测与明确机场识别。";
        _latestTraffic = null;
        _lastSeenTraffic = null;
        _trafficTargets.Clear();
        TrafficSnapshotText.Text = "未收到交通快照：未取得模拟器交通枚举结果；不表示附近没有其他航空器。";
        UpdateTrafficSelection();
    }

    private void UpdateTrafficSelection()
    {
        PromoteTrafficButton.IsEnabled = _latestTraffic is { IsComplete: true }
            && TrafficGrid.SelectedItem is HostTrafficDisplayRow { CanEstablishSession: true };
    }

    private void TrafficGrid_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        UpdateTrafficSelection();

    private void PromoteTrafficButton_Click(object sender, RoutedEventArgs e)
    {
        if (TrafficGrid.SelectedItem is not HostTrafficDisplayRow row
            || !row.CanEstablishSession
            || _latestTraffic is not { IsComplete: true } traffic
            || _bridgeSupervisor is null)
        {
            StatusText.Text = "请选择完整交通快照中的可靠交通目标；部分/不完整快照不能建立会话。";
            return;
        }
        var target = row.Target;

        if (TrafficStationCombo.SelectedIndex < 0 || TrafficStationCombo.SelectedIndex >= StationValues.Length)
        {
            StatusText.Text = "请选择有效的交通会话初始席位。";
            return;
        }

        try
        {
            var result = _automation.AdmitTrafficTarget(traffic, target);
            if (result.Status is not (TrafficAdmissionStatus.Admitted
                or TrafficAdmissionStatus.AlreadyAdmitted))
            {
                StatusText.Text = result.Message;
                AppendLog($"交通会话未建立：{result.Message}");
                return;
            }

            StatusText.Text = $"已建立交通会话 {result.AircraftKey}。";
            AppendLog(
                $"建立交通会话：{target.Callsign} / {StationLabels[TrafficStationCombo.SelectedIndex]} / {result.AircraftKey}。");
            SelectSession(result.AircraftKey);
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException)
        {
            StatusText.Text = $"无法建立交通会话：{error.Message}";
        }
    }

    private void PhraseologyLanguageCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingPhraseologyLanguage)
            return;

        if (PhraseologyLanguageCombo.SelectedIndex is not (0 or 1))
            return;

        var language = PhraseologyLanguageCombo.SelectedIndex == 1
            ? AtcPhraseologyLanguage.English
            : AtcPhraseologyLanguage.Chinese;
        var selectedKey = (SessionGrid.SelectedItem as AtcSessionSummary)?.AircraftKey;
        _workspace.SetPhraseologyLanguage(language);
        if (selectedKey is not null)
            SelectSession(selectedKey);

        AppendLog($"通话语言已切换为 {AtcLabels.Language(language)}；仅影响后续管制回复和复诵/纠错文本。");
        StatusText.Text = $"通话语言：{AtcLabels.Language(language)}。";
    }

    private void RunFeatureAction(string feature, Action action)
    {
        if (_closing) return;
        try { action(); }
        catch (Exception error)
        {
            // Contain feature construction/dialog errors; unrelated and fatal
            // Dispatcher errors are still diagnosed by App, not suppressed.
            HostFeatureDiagnostics.Record(feature, error);
            AppendLog($"{feature}打开失败（{error.GetType().Name}），已记录本地诊断。");
            MessageBox.Show(this, $"{feature}暂不可用；已记录本地诊断。",
                feature, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void AudioSettingsButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("音频设置", () =>
    {
        if (_audioSettings is null)
        {
            StatusText.Text = "分角色音频配置不可用：无法确定本地设置文件位置。";
            return;
        }

        var window = new AudioSettingsWindow(_audioSettings) { Owner = this };
        window.ShowDialog();
    });

    private void AudioConsoleButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("音频播放", () =>
    {
        var window = new AudioPlaybackWindow(_audioManager) { Owner = this };
        window.ShowDialog();
    });

    private void CoverageButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("机场与频率覆盖", () =>
    {
        if (_coverage is null)
        {
            StatusText.Text = "覆盖面板数据不可用：无法读取本机 data 目录。";
            return;
        }

        var coverageSession = SessionGrid.SelectedItem as AtcSessionSummary;
        var window = new CoverageWindow(
            _coverage,
            _routeRelease,
            coverageSession?.SessionId,
            () => _workspace.GetActiveFlightPlan(coverageSession?.AircraftKey ?? string.Empty)?.Plan) { Owner = this };
        window.ShowDialog();
    });

    private static FrequencyPlan? LoadFrequencyPlanForConfirmation()
    {
        try
        {
            var path = Path.Combine(
                HostCoverageWorkspace.DefaultDataDirectory, "frequency-plan.json");
            if (!File.Exists(path))
                return null;
            return FrequencyPlanJson.Deserialize(File.ReadAllText(path));
        }
        catch (Exception error) when (error is IOException or JsonException
            or InvalidDataException or ArgumentException or UnauthorizedAccessException
            or NotSupportedException or System.Security.SecurityException)
        {
            return null;
        }
    }

    private void RoutePreviewButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("航线预览", () =>
    {
        if (SessionGrid.SelectedItem is null && _workspace.Sessions.Count == 1)
            SelectSession(_workspace.Sessions[0].AircraftKey);
        var previewSession = SessionGrid.SelectedItem as AtcSessionSummary;
        var window = new RoutePreviewWindow(
            _coverage?.DataDirectory ?? HostCoverageWorkspace.DefaultDataDirectory,
            _routeRelease,
            previewSession?.SessionId,
            () => _workspace.GetActiveFlightPlan(previewSession?.AircraftKey ?? string.Empty)?.Plan)
        {
            Owner = this
        };
        window.ShowDialog();
    });

    private HostUnifiedFlightPlanWorkspace? _unifiedFlightPlans;

    private void UnifiedFlightPlanButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("飞行计划", () =>
    {
        _unifiedFlightPlans ??= new HostUnifiedFlightPlanWorkspace(_workspace,
            HostManualRouteWorkspace.DefaultDataDirectory, liveAirportIdentity: _liveAirportIdentity);
        var selectedKey = (SessionGrid.SelectedItem as AtcSessionSummary)?.AircraftKey;
        var context = new UnifiedFlightPlanContext(
            () => new HostFlightPlanCoordinator(_workspace, liveAirportIdentity: _liveAirportIdentity),
            key => _workspace.GetActiveFlightPlan(key ?? string.Empty)?.Plan,
            LoadFrequencyPlanForConfirmation(),
            _coverage?.DataDirectory ?? HostCoverageWorkspace.DefaultDataDirectory);
        new UnifiedFlightPlanWindow(_unifiedFlightPlans, SessionGrid.SelectedItem as AtcSessionSummary,
            context: context)
        { Owner = this }.ShowDialog();
        // Plan activation refreshes summaries; keep the same aircraft
        // selected so route preview does not report "no plan".
        RefreshWorkspaceKeepingSelection();
        if (SessionGrid.SelectedItem is null && selectedKey is not null)
            SelectSession(selectedKey);
    });

    private void AircraftCompatibilityButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("机型兼容", () =>
    {
        if (SessionGrid.SelectedItem is not AtcSessionSummary selected)
        {
            StatusText.Text = "请先选择当前航空器会话。";
            return;
        }
        var window = new AircraftCompatibilityWindow(
            new HostFlightPlanCoordinator(_workspace, liveAirportIdentity: _liveAirportIdentity), selected.AircraftKey, _bridgeSupervisor)
        {
            Owner = this
        };
        window.ShowDialog();
    });

    private void ReadbackButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("复诵", () =>
    {
        if (SessionGrid.SelectedItem is not AtcSessionSummary selected)
        {
            StatusText.Text = "请先选择当前航空器会话。";
            return;
        }
        var window = new ReadbackWindow(_workspace, selected.AircraftKey, _speech,
            text => SubmitMessageAsync(selected.AircraftKey, false, text, HostPilotMessageSource.Text),
            readbackKey: _radioPanel?.Shortcuts.ReadbackKey) { Owner = this };
        window.ShowDialog();
        RefreshWorkspaceKeepingSelection();
    });

    private void RadioPanelButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("无线电", () =>
    {
        var window = new RadioPanelWindow(
            _radioPanel,
            _workspace,
            (SessionGrid.SelectedItem as AtcSessionSummary)?.AircraftKey,
            _bridgeSupervisor, AppendLog) { Owner = this };
        window.ShowDialog();
        UpdateDashboard();
    });

    private void AutomationConsoleButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("自动化", () =>
    {
        var window = new AutomationConsoleWindow(
            _automationConsole,
            _workspace,
            (SessionGrid.SelectedItem as AtcSessionSummary)?.AircraftKey) { Owner = this };
        window.ShowDialog();
        UpdateDashboard();
    });

    private void PushbackButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("推出", () =>
    {
        if (_pushbackWindow is not null)
        {
            _pushbackWindow.Activate();
            return;
        }
        var window = new PushbackWindow(_pushbackLinkage.Workspace) { Owner = this };
        window.Closed += (_, _) => _pushbackWindow = null;
        window.Show();
        _pushbackWindow = window;
    });

    private void AccountButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("账户", () =>
    {
        new AccountWindow(_accountCloud, _releaseAcceptance.Gate.AllowRememberLogin) { Owner = this }.ShowDialog();
    });


    // PC-17: startup auto-linkage for installer environment report and update
    // check. No feed configured means no network; results only log, never
    // silently download or install.
    private async Task CheckUpdateAtStartupAsync()
    {
        try
        {
            var reportPath = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ChineseAiAtcPro", "installer", "environment-report.json");
            var environmentReport = HostUpdateLinkage.ReadEnvironmentReport(reportPath);
            AppendLog(environmentReport.Message);
            _releaseAcceptance.ObserveEnvironmentReport(environmentReport);
            var version = System.Reflection.Assembly.GetExecutingAssembly()
                .GetName().Version?.ToString(3) ?? "0.1.0";
            var result = await HostUpdateLinkage.FromEnvironment(version).CheckAsync();
            AppendLog(result.Message);
            _releaseAcceptance.ObserveUpdateCheck(result);
            if (result.Status == HostUpdateStatus.UpdateAvailable)
                await PromptOneClickUpdateAsync(result);
            AppendLog(_releaseAcceptance.DescribeStatus());
        }
        catch (Exception)
        {
            // Update/environment linkage must never block startup or ATC.
        }
    }


    // One-click update: explicit user confirmation, download + SHA-256
    // verify + replace + restart via HostUpdateApplier; never silent.
    private async Task PromptOneClickUpdateAsync(HostUpdateCheckResult update)
    {
        var choice = MessageBox.Show(this,
            $"发现新版本 {update.TargetVersion}。\n\n点“是”一键更新：自动下载、校验、替换并重启，用户数据保留。\n点“否”稍后再说。",
            "软件更新", MessageBoxButton.YesNo, MessageBoxImage.Information);
        if (choice != MessageBoxResult.Yes)
        {
            AppendLog("已推迟更新；下次启动会再次提示。");
            return;
        }
        var lastLoggedAt = DateTimeOffset.MinValue;
        var lastLoggedStage = HostUpdateStage.Preparing;
        var result = await new HostUpdateApplier().DownloadVerifyAndStageAsync(
            update, AppContext.BaseDirectory, Environment.ProcessId,
            progressReport: report => Dispatcher.Invoke(() =>
            {
                StatusText.Text = report.Message;
                var now = DateTimeOffset.UtcNow;
                var stageChanged = report.Stage != lastLoggedStage;
                if (report.Stage != HostUpdateStage.Downloading || stageChanged ||
                    now - lastLoggedAt >= TimeSpan.FromSeconds(1))
                {
                    AppendLog(report.Message);
                    lastLoggedAt = now;
                    lastLoggedStage = report.Stage;
                }
            }));
        StatusText.Text = result.Message;
        AppendLog(result.Message);
        if (result.Started)
            Application.Current.Shutdown();
    }

    private async Task TryAutoRestoreLoginAsync()
    {
        if (_accountCloud is null)
            return;
        // PC-18: internet-cafe/restricted sessions never restore the
        // previous user's remembered login (and never even read it).
        if (!_releaseAcceptance.Gate.AllowAutoLogin)
        {
            AppendLog("当前模式禁止自动恢复记住的登录；本地基础管制继续。");
            return;
        }
        try
        {
            var remembered = AccountRememberStore.Load();
            var result = await _accountCloud.TryAutoLoginAsync(
                remembered?.Username, remembered?.Password);
            if (result.Attempted)
                AppendLog(result.Message);
        }
        catch (Exception)
        {
            // Auto-restore must never block startup or local ATC.
            AppendLog("记住的登录自动恢复失败，保持未登录；本地基础管制继续。");
        }
    }

    private void TerminalAnnouncementButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("候机楼广播", () =>
    {
        new TerminalAnnouncementWindow(_terminalAnnouncements) { Owner = this }.ShowDialog();
    });

    private void AdvancedSettingsButton_Click(object sender, RoutedEventArgs e) =>
        ShowToolsGroup("advanced");

    private void PortedFeaturesButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("扩展能力", () =>
    {
        var selectedKey = (SessionGrid.SelectedItem as AtcSessionSummary)?.AircraftKey;
        var atisWorkspace = new HostAtisPlaybackWorkspace(new AtisInformationManager(), _audioManager);
        var flightPlan = new HostFlightPlanCoordinator(_workspace, liveAirportIdentity: _liveAirportIdentity);
        new PortedFeaturesWindow(_dialogue, _workspace, _automation, atisWorkspace, flightPlan, selectedKey)
        { Owner = this }.ShowDialog();
    });

    private void ModulePagesButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("功能页面", () =>
    {
        var window = new ModulePagesWindow(MainDashboardService.Pages) { Owner = this };
        window.ShowDialog();
        if (window.SelectedAction is { } action)
            OpenModulePageAction(action);
    });

    private void OpenModulePageAction(ModulePageAction action)
    {
        switch (action)
        {
            case ModulePageAction.ManualRoute:
                UnifiedFlightPlanButton_Click(this, new RoutedEventArgs());
                break;
            case ModulePageAction.RoutePreview:
                RoutePreviewButton_Click(this, new RoutedEventArgs());
                break;
            case ModulePageAction.Coverage:
                CoverageButton_Click(this, new RoutedEventArgs());
                break;
            case ModulePageAction.ExternalTraffic:
                ExternalTrafficButton_Click(this, new RoutedEventArgs());
                break;
            case ModulePageAction.CaptainAnnouncement:
                CaptainAnnouncementButton_Click(this, new RoutedEventArgs());
                break;
            case ModulePageAction.Checklist:
                ChecklistButton_Click(this, new RoutedEventArgs());
                break;
            case ModulePageAction.SpeechSettings:
                SpeechSettingsButton_Click(this, new RoutedEventArgs());
                break;
            case ModulePageAction.Readback:
                ReadbackButton_Click(this, new RoutedEventArgs());
                break;
            case ModulePageAction.FlightRecords:
                FlightRecordsButton_Click(this, new RoutedEventArgs());
                break;
            case ModulePageAction.Replay:
                FlightReplayButton_Click(this, new RoutedEventArgs());
                break;
            case ModulePageAction.CloudBackup:
                CloudBackupButton_Click(this, new RoutedEventArgs());
                break;
            case ModulePageAction.Diagnostics:
                DiagnosticsButton_Click(this, new RoutedEventArgs());
                break;
            case ModulePageAction.Account:
                AccountButton_Click(this, new RoutedEventArgs());
                break;
            case ModulePageAction.Pushback:
                PushbackButton_Click(this, new RoutedEventArgs());
                break;
            case ModulePageAction.TerminalAnnouncement:
                TerminalAnnouncementButton_Click(this, new RoutedEventArgs());
                break;
        }
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            ToggleWindowMaximize();
            return;
        }
        if (e.LeftButton == MouseButtonState.Pressed && WindowState != WindowState.Maximized)
            DragMove();
    }

    private void WindowClose_Click(object sender, RoutedEventArgs e) => Close();

    private void WindowMinimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void WindowMaximize_Click(object sender, RoutedEventArgs e) => ToggleWindowMaximize();

    private void ToggleWindowMaximize() =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void QuickConnectButton_Click(object sender, RoutedEventArgs e)
    {
        if (_bridgeSupervisor is null)
            ConnectBridgeButton_Click(sender, e);
        else
            DisconnectBridgeButton_Click(sender, e);
    }

    private void SidebarDashboard_Click(object sender, RoutedEventArgs e)
    {
        ConsolePanel.Visibility = Visibility.Visible;
        ToolsPanel.Visibility = Visibility.Collapsed;
    }

    private void SidebarGroup_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag })
            ShowToolsGroup(tag);
    }

    private void ShowToolsGroup(string tag)
    {
        _activeToolsGroup = tag;
        ConsolePanel.Visibility = Visibility.Collapsed;
        ToolsPanel.Visibility = Visibility.Visible;
        var advanced = tag == "advanced";
        // Ordinary groups show the formal feature catalogue and current
        // status only. Connection/session/debug controls live exclusively
        // in the advanced view; no capability is removed.
        FunctionEntryBorder.Visibility = advanced ? Visibility.Collapsed : Visibility.Visible;
        DashboardPanel.Visibility = advanced ? Visibility.Collapsed : Visibility.Visible;
        AdvancedPanel.Visibility = advanced ? Visibility.Visible : Visibility.Collapsed;
        var title = "工具";
        foreach (var (groupTag, groupTitle, panelName) in ToolGroups)
        {
            var panel = FindName(panelName) as Panel;
            if (panel is null)
                continue;
            var match = groupTag == tag;
            panel.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
            if (match)
            {
                title = groupTitle;
                foreach (var child in panel.Children)
                {
                    if (child is Button button)
                        button.Visibility = Visibility.Visible;
                }
            }
        }
        ToolsHeaderText.Text = title;
        ToolsSubtitleText.Text = tag switch
        {
            "flight" => "填写并确认飞行计划，查看航线、机场与天气。",
            "comms" => "无线电、复诵、ATIS 与各类广播。",
            "tools" => "检查单、推出、性能与机模工具。",
            "records" => "通话、航班记录、回放与分析都在本机。",
            "diag" => "账户、音频与通话语言；技术工具在高级设置中。",
            "advanced" => "连接、会话与技术诊断工具，普通飞行不需要修改。",
            _ => "选择一个功能开始。"
        };
    }

    private void SidebarSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var query = SidebarSearchBox.Text.Trim();
        SidebarSearchPlaceholder.Visibility = SidebarSearchBox.Text.Length == 0
            ? Visibility.Visible : Visibility.Collapsed;
        if (query.Length == 0)
        {
            if (ToolsPanel.Visibility == Visibility.Visible)
                ShowToolsGroup(_activeToolsGroup);
            return;
        }

        ConsolePanel.Visibility = Visibility.Collapsed;
        ToolsPanel.Visibility = Visibility.Visible;
        FunctionEntryBorder.Visibility = Visibility.Visible;
        DashboardPanel.Visibility = Visibility.Collapsed;
        AdvancedPanel.Visibility = Visibility.Collapsed;
        ToolsHeaderText.Text = "搜索 · " + query;
        ToolsSubtitleText.Text = "包含高级设置中的诊断工具，入口会标注用途。";
        var matches = 0;
        foreach (var (_, _, panelName) in ToolGroups)
        {
            // Advanced diagnostics are reached through the 高级设置 entry,
            // whose tooltip carries their names for search.
            if (panelName == "ToolsGroupAdvanced")
                continue;
            if (FindName(panelName) is not Panel panel)
                continue;
            panel.Visibility = Visibility.Visible;
            foreach (var child in panel.Children)
            {
                if (child is not Button button)
                    continue;
                var text = (button.Content?.ToString() ?? string.Empty) + " " +
                    (button.ToolTip?.ToString() ?? string.Empty);
                var visible = text.Contains(query, StringComparison.OrdinalIgnoreCase);
                button.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
                if (visible)
                    matches++;
            }
        }
        if (matches == 0)
            ToolsHeaderText.Text = $"搜索 · {query}（没有匹配的功能）";
    }

    private HostSpeechRadioBinding? ReadSpeechRadio(string key)
    {
        if (key != BridgeUserAircraftSessionTracker.AircraftKey
            || _bridgeSupervisor?.LatestTelemetry is not { } latest
            || latest.CurrentAgeSeconds is < 0 or > 2.0
            || latest.Generation == 0 || latest.Generation > long.MaxValue
            || !BridgeTelemetryIdentity.TryReadFlightSequence(latest.Json, out var flightSequence)
            || !BridgeRadioTelemetryParser.TryParse(latest.Json, DateTimeOffset.UtcNow, out var radio)
            || radio.TransmitRadio is not (RadioUnit.COM1 or RadioUnit.COM2)) return null;
        var state = radio.TransmitRadio == RadioUnit.COM1 ? radio.Com1 : radio.Com2;
        return state.ActiveFrequencyMHz is { } mhz
            ? new HostSpeechRadioBinding(state.RadioUnit, mhz, (long)latest.Generation, latest.ProcessInstance, flightSequence) : null;
    }

    private string? _speechReviewDraft;

    private void OnSpeechStatus(HostSpeechStatus status)
    {
        if (_closing) return;
        SpeechStatusText.Text = status.Message
            + (status.Transcript is { } text ? "\n识别：" + text : "")
            + (status.SpeakingText is { } speaking ? "\n播报：" + speaking : "");
    }

    private void OnTranscriptNeedsReview(string transcript)
    {
        if (_closing) return;
        _speechReviewDraft = transcript;
        MessageInput.Text = transcript;
        MessageInput.Focus();
        MessageInput.CaretIndex = MessageInput.Text.Length;
    }

    private void ClearSpeechReviewDraft()
    {
        if (_speechReviewDraft is null) return;
        if (MessageInput.Text == _speechReviewDraft) MessageInput.Text = string.Empty;
        _speechReviewDraft = null;
    }

    private async void SpeechTimer_Tick(object? sender, EventArgs e)
    {
        if (_closing) return;
        _speech.Poll();
        try
        {
            _cabinAnnouncements.RefreshAll();
            await _speech.PumpOnceAsync();
            if (!_closing) _cabinAnnouncements.RefreshAll();
        }
        catch { if (!_closing) OnSpeechStatus(new("语音运行失败；继续使用文本。")); }
    }

    private bool BeginPtt()
    {
        if (_isSending || SessionGrid.SelectedItem is not AtcSessionSummary selected)
        {
            StatusText.Text = "请先选择当前航空器并等待通话处理结束。";
            return false;
        }
        ClearSpeechReviewDraft();
        return _speech.BeginPtt(selected.AircraftKey);
    }

    private void PttButton_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (_pttMouseHeld || _pttKeyHeld) return;
        _pttMouseHeld = BeginPtt();
        if (_pttMouseHeld) PttButton.CaptureMouse();
    }

    private async void PttButton_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (!_pttMouseHeld) return;
        _pttMouseHeld = false;
        PttButton.ReleaseMouseCapture();
        await _speech.EndPttAsync();
    }

    private void PttButton_LostMouseCapture(object sender, MouseEventArgs e)
    {
        if (!_pttMouseHeld) return;
        _pttMouseHeld = false;
        ClearSpeechReviewDraft();
        _speech.CancelPtt("PTT 鼠标捕获丢失，已取消。");
    }

    private bool IsShortcut(Key actual, string configured) =>
        Enum.TryParse<Key>(configured, true, out var key) && key == actual;

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (_radioPanel is not null && !_closing)
        {
            var keys = _radioPanel.Shortcuts;
            if (IsShortcut(e.Key, keys.PttKey))
            {
                e.Handled = true;
                if (!e.IsRepeat && !_pttKeyHeld && !_pttMouseHeld)
                    _pttKeyHeld = BeginPtt();
                return;
            }
            if (IsShortcut(e.Key, keys.ReadbackKey))
            {
                e.Handled = true;
                if (!e.IsRepeat && SessionGrid.SelectedItem is AtcSessionSummary selected)
                    _speech.TriggerReadback(selected.AircraftKey, ReadbackTrigger.PushToTalk);
                return;
            }
            if (IsShortcut(e.Key, keys.FrequencyTransferKey))
            {
                e.Handled = true;
                if (!e.IsRepeat && SessionGrid.SelectedItem is AtcSessionSummary selected)
                    _ = AuthorizeManualTransferAsync(selected.AircraftKey);
                return;
            }
        }
        base.OnPreviewKeyDown(e);
    }

    protected override async void OnPreviewKeyUp(KeyEventArgs e)
    {
        if (_radioPanel is not null && IsShortcut(e.Key, _radioPanel.Shortcuts.PttKey))
        {
            e.Handled = true;
            if (_pttKeyHeld) { _pttKeyHeld = false; await _speech.EndPttAsync(); }
            return;
        }
        base.OnPreviewKeyUp(e);
    }

    /// <summary>Manual frequency-transfer key: authorize the pending handoff
    /// only after a correct readback, then run the same verified tune/activate
    /// chain as automatic mode. Failure keeps the original station.</summary>
    private async Task AuthorizeManualTransferAsync(string aircraftKey)
    {
        if (_isSending || _workspace.RadioHandoffs is not { } handoffWorkspace) return;
        HandoffTransferAuthorizationResult authorization;
        try
        {
            authorization = new HostReadbackWorkspace(_workspace)
                .AuthorizeManualTransfer(aircraftKey, HandoffTransferTrigger.ManualShortcut);
        }
        catch (InvalidOperationException error)
        {
            StatusText.Text = error.Message;
            return;
        }
        if (!authorization.IsAuthorized)
        {
            StatusText.Text = authorization.Message;
            AppendLog(authorization.Message);
            return;
        }
        var previous = _workspace.GetSummary(aircraftKey);
        StatusText.Text = "手动转频已授权，正在核验备用调谐及激活回执。";
        _isSending = true;
        UpdateSelectedSession();
        HostRadioHandoffStatus handoff;
        try { handoff = await handoffWorkspace.ExecuteAuthorizedAsync(aircraftKey); }
        finally { _isSending = false; UpdateSelectedSession(); }
        StatusText.Text = handoff.Describe();
        AppendLog(handoff.Describe());
        if (handoff.Stage == HostHandoffStage.Completed && previous is not null)
            TryRecordStationChange(aircraftKey, previous.SessionId, previous.ActiveStation);
    }

    private void ReadbackShortcutButton_Click(object sender, RoutedEventArgs e)
    {
        if (SessionGrid.SelectedItem is AtcSessionSummary selected)
            _speech.TriggerReadback(selected.AircraftKey, ReadbackTrigger.ManualClick);
        else StatusText.Text = "请先选择航空器会话。";
    }

    private void MessageInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_speechReviewDraft is not null && MessageInput.Text != _speechReviewDraft)
            _speechReviewDraft = null;
        if (MessageInputPlaceholder is not null)
            MessageInputPlaceholder.Visibility = MessageInput.Text.Length == 0
                ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowConnectionFailure(string message)
    {
        // Connection failures are ordinary-user information: always surface
        // them on the main console (sidebar + status), never only in
        // advanced settings.
        _dashboardConnection = DashboardConnectionState.Disconnected;
        _dashboardConnectionDetail = message;
        BridgeStatusText.Text = message;
        AppendLog(message);
        UpdateDashboard();
    }

    private void UpdateDashboard()
    {
        if (DashboardConnectionText is null || _pilotTakeover is null)
            return;

        var selected = SessionGrid?.SelectedItem as AtcSessionSummary;
        var radio = selected is null
            ? null
            : _radioPanel.Build(
                selected.AircraftKey,
                selected,
                selectedTransmit: null,
                DateTimeOffset.UtcNow);
        var view = MainDashboardService.Build(new DashboardRequest
        {
            Session = selected,
            Connection = _dashboardConnection,
            ConnectionDetail = _dashboardConnectionDetail,
            Radio = radio,
            TakeoverActive = selected is null
                ? null
                : _pilotTakeover.IsTakeoverActive(selected.AircraftKey),
            TrafficTargetCount = _trafficTargets.Count,
            NowUtc = DateTimeOffset.UtcNow
        });

        DashboardConnectionText.Text = view.ConnectionText;
        DashboardStationText.Text = view.StationText;
        DashboardExchangeText.Text = view.ExchangeText;
        DashboardRadioText.Text = view.RadioText;
        DashboardTakeoverText.Text = view.TakeoverText;
        DashboardIssuesText.Text = view.Issues.Count == 0
            ? string.Empty
            : $"问题：{string.Join(" ", view.Issues)}";

        var connectionShort = _dashboardConnection switch
        {
            DashboardConnectionState.Connected => "已连接",
            DashboardConnectionState.WaitingForTelemetry => "等待遥测",
            _ => "未连接"
        };
        HeaderConnectionText.Text = connectionShort;
        SidebarConnectionText.Text = connectionShort;
        var connectionDetail = _dashboardConnectionDetail;
        SidebarConnectionDetailText.Text = connectionDetail ?? string.Empty;
        SidebarConnectionDetailText.Visibility = string.IsNullOrWhiteSpace(connectionDetail)
            ? Visibility.Collapsed
            : Visibility.Visible;
        HeaderConnectionText.ToolTip = string.IsNullOrWhiteSpace(connectionDetail)
            ? null
            : connectionDetail;
        HeaderStationText.Text = selected is null
            ? "未选择"
            : selected.ActiveStation == AtcStation.Unknown && _bridgeOperatorStation is null
                ? "自动分配中" : AtcLabels.Station(selected.ActiveStation);
        HeaderStationText.ToolTip = selected?.ActiveStation == AtcStation.Unknown
            ? "等待有效机场、飞行阶段和项目原创频率计划，尚未分配席位。"
            : "当前会话的管制席位。文本通话可直接联系该席位；电台读写仍由独立门控控制。";
        HeaderAirportText.Text = _currentAirport?.Current is { IsIdentified: true } airport
            ? $"{airport.MatchedIcao} {airport.AirportName}"
            : "未识别";
        HeaderRadioText.Text = selected is null
            ? "未调谐"
            : radio is null || radio.Devices.Count == 0
                ? "未读取"
                : radio.Devices.Any(device => device.IsAvailable && device.ActiveFrequencyMHz.HasValue)
                    ? "已读取"
                    : "未调谐";
        HeaderTakeoverText.Text = selected is null
            ? "未选择"
            : _pilotTakeover.IsTakeoverActive(selected.AircraftKey) ? "已接管" : "未接管";
    }

    private void PilotTakeoverButton_Click(object sender, RoutedEventArgs e)
    {
        if (SessionGrid.SelectedItem is not AtcSessionSummary selected)
        {
            StatusText.Text = "请先选择航空器会话，再执行飞行员接管。";
            return;
        }
        ClearSpeechReviewDraft();
        _speech.CancelAll("飞行员接管，语音已取消。");
        var result = _pilotTakeover.EngageTakeover(
            selected.AircraftKey, "飞行员在 Host 界面接管");
        AppendLog($"{selected.AircraftKey} 飞行员接管：{result.Message}");
        StatusText.Text = result.Message;
        UpdateDashboard();
    }

    private void PilotTakeoverReleaseButton_Click(object sender, RoutedEventArgs e)
    {
        if (SessionGrid.SelectedItem is not AtcSessionSummary selected)
        {
            StatusText.Text = "请先选择航空器会话，再解除飞行员接管。";
            return;
        }
        var result = _pilotTakeover.ReleaseTakeover(
            selected.AircraftKey, explicitPilotConfirmation: true);
        AppendLog($"{selected.AircraftKey} 解除接管：{result.Message}");
        StatusText.Text = result.Message;
        UpdateDashboard();
    }

    private void CaptainAnnouncementButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("机长广播", () =>
    {
        if (SessionGrid.SelectedItem is not AtcSessionSummary selected)
        {
            StatusText.Text = "请先选择当前航空器会话。";
            return;
        }
        var window = new CaptainAnnouncementWindow(
            _workspace,
            _captainAnnouncements,
            selected.AircraftKey) { Owner = this };
        window.ShowDialog();
        RefreshWorkspaceKeepingSelection();
    });

    private void CabinAnnouncementButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("客舱广播", () =>
    {
        if (SessionGrid.SelectedItem is not AtcSessionSummary selected)
        {
            StatusText.Text = "请先选择当前航空器会话。";
            return;
        }
        var window = new CabinAnnouncementWindow(
            _workspace,
            _cabinAnnouncements,
            selected.AircraftKey) { Owner = this };
        window.ShowDialog();
        RefreshWorkspaceKeepingSelection();
    });

    private void MealServiceButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("餐食服务", () =>
    {
        if (SessionGrid.SelectedItem is not AtcSessionSummary selected)
        {
            StatusText.Text = "请先选择当前航空器会话。";
            return;
        }
        var window = new MealServiceWindow(
            _workspace,
            _mealService,
            selected.AircraftKey) { Owner = this };
        window.ShowDialog();
        RefreshWorkspaceKeepingSelection();
    });

    private void DestinationIntroductionButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("目的地介绍", () =>
    {
        if (SessionGrid.SelectedItem is not AtcSessionSummary selected)
        {
            StatusText.Text = "请先选择当前航空器会话。";
            return;
        }
        var window = new DestinationIntroductionWindow(
            _workspace,
            _destinationIntroductions,
            selected.AircraftKey) { Owner = this };
        window.ShowDialog();
        RefreshWorkspaceKeepingSelection();
    });

    private void ChecklistButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("副驾驶检查单", () =>
    {
        var aircraftKey = (SessionGrid.SelectedItem as AtcSessionSummary)?.AircraftKey;
        var window = new CopilotChecklistWindow(_workspace, aircraftKey, _crewEvents, _audioManager, _bridgeSupervisor, workspace: _checklist)
        {
            Owner = this
        };
        window.ShowDialog();
    });

    private void TakeoffPerformanceButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("起飞性能", () =>
    {
        var aircraftKey = (SessionGrid.SelectedItem as AtcSessionSummary)?.AircraftKey;
        var window = new TakeoffPerformanceWindow(
            flightPlanProvider: () => aircraftKey is null ? null : _workspace.GetActiveFlightPlan(aircraftKey)?.Plan,
            telemetryProvider: () => _bridgeSupervisor?.LatestTelemetry) { Owner = this };
        window.ShowDialog();
    });

    private void SpeechSettingsButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("语音识别", () =>
    {
        var window = new SpeechSettingsWindow { Owner = this };
        window.ShowDialog();
    });

    private void TtsSettingsButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("语音合成", () =>
    {
        var window = new TtsSettingsWindow { Owner = this };
        window.ShowDialog();
    });

    private void WeatherButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("天气", () =>
    {
        var window = new WeatherWindow(_bridgeSupervisor) { Owner = this };
        window.ShowDialog();
    });

    private void AtisPlaybackButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("ATIS", () =>
    {
        var window = new AtisPlaybackWindow(_audioManager, _bridgeSupervisor) { Owner = this };
        window.ShowDialog();
    });

    private void RouteMapButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("航线地图", () =>
    {
        var window = new RouteMapWindow(BuildRouteMapView, BuildOwnshipStrip) { Owner = this };
        window.ShowDialog();
    });

    private void OpenSourceNoticeButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("开源许可", () =>
    {
        var sourceFile = Path.Combine(AppContext.BaseDirectory, "SOURCE.txt");
        var source = File.Exists(sourceFile) ? File.ReadAllText(sourceFile)
            : "项目源码：https://github.com/lzsg158/Chinese-AI-ATC-Pro";
        MessageBox.Show(this, "Chinese AI ATC Pro — AGPL-3.0-or-later。仅供飞行模拟使用，不作担保。\n"
            + "接收者享有许可证规定的使用、修改及再分发权利。\n"
            + "完整许可与第三方来源：软件目录 LICENSE、THIRD_PARTY_NOTICES.md。\n\n" + source,
            "开源许可与源码", MessageBoxButton.OK, MessageBoxImage.Information);
    });

    private void AirportMapButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("机场地图", () =>
    {
        try
        {
            // Use the same resolved executable as the live airport recognizer.
            var window = new AirportMapWindow(
                new HostAirportMapWorkspace(),
                () => _currentAirport?.Current,
                ownshipProvider: ReadGroundMapTelemetry,
                geometryService: new HostAirportFacilityGeometryService(() => _activeBridgePath, _airportFacilityCache.RunAsync))
                { Owner = this };
            window.ShowDialog();
        }
        catch (Exception error)
        {
            HostFeatureDiagnostics.Record("机场地图", error);
            AppendLog($"机场地图打开失败（{error.GetType().Name}）：{error.Message}");
            MessageBox.Show(this, "机场地图打开失败：" + error.Message,
                "机场地图", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    });

    private void AirportGroundMapButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("2D 机场地面图", () =>
    {
        var window = new AirportGroundMapWindow(new HostAirportGroundMapWorkspace(), ReadGroundMapTelemetry,
            () => _currentAirport?.Current, new HostAirportFacilityGeometryService(() => _activeBridgePath, _airportFacilityCache.RunAsync))
        { Owner = this };
        window.ShowDialog();
    });

    private void AirportGround3DButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("3D 机场地面图", () =>
    {
        var window = new AirportGround3DWindow(new HostAirportGround3DWorkspace(), ReadGroundMapTelemetry,
            () => _currentAirport?.Current, new HostAirportFacilityGeometryService(() => _activeBridgePath, _airportFacilityCache.RunAsync))
        { Owner = this };
        window.ShowDialog();
    });

    private BridgeDiagnosticSnapshot? ReadGroundMapTelemetry()
    {
        var supervisor = _bridgeSupervisor;
        if (supervisor is null || supervisor.CurrentSession is not LiveAirportBridgeHost host)
            return null;

        var observation = host.CaptureDiagnosticSnapshot();
        return ReferenceEquals(_bridgeSupervisor, supervisor) && ReferenceEquals(supervisor.CurrentSession, host)
            ? observation : null;
    }

    private OwnshipFlightStrip BuildOwnshipStrip() =>
        _ownshipStrip.Build(DateTimeOffset.UtcNow);

    private void CurrentAirportButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("当前机场", () =>
    {
        if (_currentAirport is null)
        {
            StatusText.Text = "请先连接 Bridge，再识别当前机场。";
            return;
        }

        var window = new CurrentAirportWindow(_currentAirport) { Owner = this };
        window.ShowDialog();
    });

    private void UpdateCurrentAirport(HostCurrentAirportObservation? observation)
    {
        DashboardAirportText.Text = observation is null
            ? "当前机场：未识别（未连接 Bridge 或无有效遥测）。"
            : "当前机场：" + observation.Message;
        DashboardAirportText.ToolTip = DashboardAirportText.Text;
        HeaderAirportText.Text = observation is { CanLoadFacilityMap: true }
            ? $"{observation.MatchedIcao} {observation.AirportName}"
            : "未识别";
        HeaderAirportText.ToolTip = DashboardAirportText.Text;
    }

    private RouteMapView BuildRouteMapView()
    {
        const string key = BridgeUserAircraftSessionTracker.AircraftKey;
        var now = DateTimeOffset.UtcNow;
        return _routeMap.Update(new RouteMapRequest
        {
            AircraftKey = key,
            Plan = _workspace.GetActiveFlightPlan(key),
            Track = _routeTrackRecorder.GetSnapshot(key, now),
            NowUtc = now
        });
    }

    private void TryRecordRouteTelemetry(
        BridgeTelemetryObservation telemetry, string? callsign, string? flightPhase)
    {
        var now = DateTimeOffset.UtcNow;
        _ownshipStrip.Observe(telemetry.Json, callsign, flightPhase, now, out _);
        if (!BridgeTelemetrySnapshotParser.TryParseLive(
                telemetry, callsign ?? "本机", now, out var snapshot, out _))
        {
            if (_currentAirport is not null)
                UpdateCurrentAirport(_currentAirport.Observe(null, now));
            return;
        }
        if (_pc01Generation != telemetry.Generation)
        {
            _pc01Generation = telemetry.Generation;
            _currentAirport?.Reset();
            _airportFacilityCache.Invalidate();
            _liveAirportIdentity.Invalidate();
            _pc01Runtime?.OnBridgeReconnected();
        }
        if (_currentAirport is { } airportWorkspace)
        {
            var airport = airportWorkspace.Observe(snapshot, now);
            UpdateCurrentAirport(airport);
            CompleteAutomaticInitialStation(telemetry, airport);
            if (_pc01Runtime is { } linkage && telemetry.CurrentAgeSeconds is >= 0 and <= 2)
                _ = ObserveRuntimeAirportAsync(linkage, airportWorkspace, telemetry, snapshot, now);
        }
        _routeTrackRecorder.Append(new FlightParameterSample
        {
            AircraftKey = BridgeUserAircraftSessionTracker.AircraftKey,
            Callsign = callsign,
            TimestampUtc = now,
            Latitude = snapshot.Latitude,
            Longitude = snapshot.Longitude,
            AltitudeFeet = snapshot.AltitudeFeet,
            IndicatedAirspeedKnots = snapshot.IndicatedAirspeedKnots,
            GroundSpeedKnots = snapshot.GroundSpeedKnots,
            HeadingDegrees = snapshot.HeadingDegrees,
            VerticalSpeedFpm = snapshot.VerticalSpeedFpm,
            IsOnGround = snapshot.IsOnGround,
            Source = "msfs-bridge"
        }, now);
    }

    private void ObserveFlightPlanNavigation(BridgeTelemetryObservation telemetry, AtcSessionSummary? summary)
    {
        if (summary is null || !IsCurrentBridgeOwnship(summary.Callsign)
            || !BridgeTelemetryIdentity.TryReadFlightSequence(telemetry.Json, out var flight)
            || !BridgeTelemetrySnapshotParser.TryParseLive(telemetry, summary.Callsign,
                DateTimeOffset.UtcNow, out var snapshot, out _)
            || _workspace.GetActiveFlightPlan(summary.AircraftKey) is not { } plan)
        {
            // The observation lane survives absence of an active plan; actual
            // disconnection, stale telemetry and changed flights invalidate it
            // separately in the Bridge tick.
            _liveAirportIdentity.ClearPlan();
            _descentReview.Clear();
            return;
        }

        _descentReview.Track(telemetry.ProcessInstance, telemetry.Generation, flight, summary.SessionId, plan);

        if (_pc01Runtime is { } linkage && _liveAirportIdentity.TryBegin(telemetry.ProcessInstance,
            telemetry.Generation, flight, summary.SessionId, plan, DateTimeOffset.UtcNow) is { } identityRequest)
            _ = ResolveLivePlanAirportsAsync(linkage, summary, identityRequest);

        if (!_pilotTakeover.IsTakeoverActive(summary.AircraftKey)
            && !summary.HasPendingReadback && summary.PendingHandoffStation is null
            && !_speech.BlocksHandoff(summary.AircraftKey)
            && _todAdvisories.Observe(telemetry.ProcessInstance, telemetry.Generation, flight,
                summary, plan, snapshot) is { } advisory)
        {
            var message = advisory.Text(summary.PhraseologyLanguage);
            AppendLog($"管制（下降预告）：{summary.Callsign}，{message}");
            _speech.PublishDescentAdvisory(summary.AircraftKey, plan, advisory);
        }

        ObserveDescentTerrain(telemetry, summary, plan, flight, snapshot);
        ObserveAutomaticDescent(telemetry, summary, plan, flight, snapshot);
        var navigationPlan = plan.Plan;
        HostLivePlanAirportPair? manualPair = null;
        if (navigationPlan.Source == SimBriefPlanSource.ManualInput)
        {
            manualPair = _liveAirportIdentity.Get(summary.SessionId, plan);
            if (manualPair is null)
            {
                _automaticFinal = null;
                return;
            }
            navigationPlan = navigationPlan with { OriginIcao = manualPair.Origin.Icao, DestinationIcao = manualPair.Destination.Icao };
        }
        ObserveAutomaticLanding(telemetry,summary,plan,flight,snapshot);
        var context = (telemetry.ProcessInstance, telemetry.Generation, flight, summary.SessionId, plan);
        if (_navigationCheckInFlight || _activeBridgePath is not { } path) return;
        var sameCheck = _navigationCheck is { } previous && previous.Process == context.ProcessInstance
            && previous.Generation == context.Generation && previous.Flight == flight
            && previous.Session == summary.SessionId && ReferenceEquals(previous.Plan, plan)
            && ReferenceEquals(_navigationManualPair, manualPair);
        if (sameCheck && DateTimeOffset.UtcNow < _nextNavigationCheckUtc) return;
        if (!sameCheck)
        {
            _lastNavigationCheckMessage = null;
            _automaticFinal = null;
            _automaticLandingIssued = false;
            _nextAutomaticLandingUtc = default;
        }
        _navigationCheck = context;
        _navigationManualPair = manualPair;
        _nextNavigationCheckUtc = DateTimeOffset.UtcNow.AddMinutes(1);
        _ = CheckPlanRunwaysAsync(path, summary, plan, navigationPlan, manualPair, telemetry, flight);
    }

    private async Task ResolveLivePlanAirportsAsync(HostPc01RuntimeLinkage linkage,
        AtcSessionSummary summary, HostLivePlanAirportIdentity.Request request)
    {
        Pc01RuntimeAirportIdentification.RuntimeIdentification? origin = null, destination = null;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(35));
            origin = await linkage.ResolveFlightPlanIdentAsync(request.OriginIdent, timeout.Token);
            destination = await linkage.ResolveFlightPlanIdentAsync(request.DestinationIdent, timeout.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception) { /* a failed query supplies no identity */ }
        var current = _workspace.GetSummary(summary.AircraftKey);
        if (_closing || !ReferenceEquals(linkage, _pc01Runtime) || current?.SessionId != request.SessionId
            || !IsCurrentBridgeOwnship(summary.Callsign)
            || !ReferenceEquals(_workspace.GetActiveFlightPlan(summary.AircraftKey), request.Plan))
        {
            // Only this outstanding request may be completed; never erase a newer one.
            _liveAirportIdentity.Complete(request, null, null);
            return;
        }
        if (_liveAirportIdentity.Complete(request, origin, destination)
            && _liveAirportIdentity.Get(request.SessionId, request.Plan) is { } pair)
        {
            _liveAirportIdentityFailure = null;
            AppendLog($"实时计划机场：{pair.Origin.Icao} → {pair.Destination.Icao} 已统一绑定项目身份；"
                + "仅为模拟器设施身份，许可和航路仍独立审核。");
            _destinationIntroductions.Sync(summary.AircraftKey);
        }
        else if (request.Plan.Plan.Source == SimBriefPlanSource.ManualInput)
        {
            var latest = _bridgeSupervisor?.LatestTelemetry;
            if (latest is not { CurrentAgeSeconds: >= 0 and <= 2 }
                || latest.ProcessInstance != request.Process || latest.Generation != request.Generation
                || !BridgeTelemetryIdentity.TryReadFlightSequence(latest.Json, out var sequence)
                || sequence != request.Flight) return;
            var message = $"手动计划机场未核实：起飞 {request.OriginIdent} ({origin?.Status ?? "未返回"} / {origin?.Airport?.AirportRecordId ?? "无项目身份"})，"
                + $"目的地 {request.DestinationIdent} ({destination?.Status ?? "未返回"} / {destination?.Airport?.AirportRecordId ?? "无项目身份"})。"
                + "请核对游戏机场与所选项目机场；未通过不签发实时许可。";
            if (_liveAirportIdentityFailure is not { } prior || !ReferenceEquals(prior.Plan, request.Plan)
                || prior.Message != message)
            {
                _liveAirportIdentityFailure = (request.Plan, message);
                AppendLog(message);
            }
        }
    }

    private async Task CheckPlanRunwaysAsync(string path, AtcSessionSummary summary,
        ActiveFlightPlan plan, SimBriefPlanResult navigationPlan, HostLivePlanAirportPair? manualPair,
        BridgeTelemetryObservation telemetry, ulong flight)
    {
        _navigationCheckInFlight = true;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(190));
            var reader = new HostLiveAirportNavigationReader(_airportFacilityCache.RunAsync);
            var result = await reader.CheckAsync(path, navigationPlan, timeout.Token);
            // Only show the result for precisely the same flight, plan and live connection.
            var latest = _bridgeSupervisor?.LatestTelemetry;
            if (_closing || latest is null || latest.ProcessInstance != telemetry.ProcessInstance
                || latest.Generation != telemetry.Generation
                || !BridgeTelemetryIdentity.TryReadFlightSequence(latest.Json, out var currentFlight)
                || currentFlight != flight || !IsCurrentBridgeOwnship(summary.Callsign)
                || _workspace.GetSummary(summary.AircraftKey)?.SessionId != summary.SessionId
                || !ReferenceEquals(_workspace.GetActiveFlightPlan(summary.AircraftKey), plan)
                || (manualPair is not null && !ReferenceEquals(_liveAirportIdentity.Get(summary.SessionId, plan), manualPair))) return;
            _nextNavigationCheckUtc = result.RetryNeeded
                ? DateTimeOffset.UtcNow.AddMinutes(1) : DateTimeOffset.MaxValue;
            _automaticFinal = result.FinalRunway is { } runway
                ? (telemetry.ProcessInstance,telemetry.Generation,flight,summary.SessionId,plan,runway) : null;
            // Use the existing real navigation result, only as independent
            // review input; never register a descent corridor from it.
            var reviewMaterial = latest.CurrentAgeSeconds is >= 0 and <= 2
                ? HostDescentProcedureReviewMaterial.TryCreate(plan, navigationPlan, result) : null;
            _descentReview.ObserveProcedure(telemetry.ProcessInstance, telemetry.Generation, flight,
                summary.SessionId, plan, reviewMaterial, DateTimeOffset.UtcNow);
            var navigationMessage = result.Message + (reviewMaterial is null ? "" : " " + reviewMaterial.Message);
            if (!string.Equals(_lastNavigationCheckMessage, navigationMessage, StringComparison.Ordinal))
            {
                _lastNavigationCheckMessage = navigationMessage;
                AppendLog(navigationMessage);
            }
        }
        catch (OperationCanceledException) { /* stale/cancelled query is not navigation evidence */ }
        finally { _navigationCheckInFlight = false; }
    }

    private void ObserveDescentTerrain(BridgeTelemetryObservation telemetry, AtcSessionSummary summary,
        ActiveFlightPlan plan, ulong flight, AircraftSnapshot snapshot)
    {
        // A one-point health probe can reveal the missing EFB provider well before TOD.
        // Only the existing TOD window may start the full diagnostic profile.
        if (_terrainCheckInFlight || _activeBridgePath is not { } path
            || telemetry.CurrentAgeSeconds is not (>= 0 and <= 2)
            || summary.ActiveStation != AtcStation.Center || summary.CurrentFlightPhase != FlightPhase.Cruise
            || snapshot.IsOnGround) return;
        var profile = FlightTodAdvisoryService.Estimate(plan, snapshot, summary.CurrentFlightPhase) is not null
            || FlightTodAdvisoryService.IsAtDescentWindow(plan, snapshot, summary.CurrentFlightPhase);
        var same = _terrainCheck is { } previous && previous.Process == telemetry.ProcessInstance
            && previous.Generation == telemetry.Generation && previous.Flight == flight
            && previous.Session == summary.SessionId && ReferenceEquals(previous.Plan, plan)
            && _terrainCheckIsProfile == profile;
        if (same && DateTimeOffset.UtcNow < _nextTerrainCheckUtc) return;
        if (!same) _lastTerrainMessage = null;
        _terrainCheck = (telemetry.ProcessInstance, telemetry.Generation, flight, summary.SessionId, plan);
        _terrainCheckIsProfile = profile;
        _nextTerrainCheckUtc = DateTimeOffset.UtcNow.AddMinutes(1);
        _terrainCheckInFlight = true;
        _ = CheckDescentTerrainAsync(path, telemetry, summary, plan, flight, profile,
            new HostTerrainPoint(snapshot.Latitude, snapshot.Longitude));
    }

    private async Task CheckDescentTerrainAsync(string path, BridgeTelemetryObservation original,
        AtcSessionSummary summary, ActiveFlightPlan plan, ulong flight, bool profile, HostTerrainPoint ownship)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var reader = new HostLiveDescentTerrainReader(_airportFacilityCache.RunAsync);
            bool available;
            string message;
            HostDescentTerrainResult? terrainMaterial = null;
            try
            {
                if (profile)
                {
                    terrainMaterial = await reader.ReadAsync(path, plan, timeout.Token);
                    available = terrainMaterial.Available;
                    message = terrainMaterial.Message;
                }
                else
                {
                    available = await reader.ProbeAsync(path, ownship, timeout.Token);
                    message = available
                        ? "下降地形连接：MSFS 2024 已返回本机位置的地形点；仅确认查询通道可用，不构成下降许可。"
                        : "下降地形连接：未收到有效游戏地形响应；请检查 EFB 地形应用是否已加载并打开。未生成下降许可。";
                }
            }
            catch (OperationCanceledException)
            {
                available = false;
                message = "下降地形查询超时；没有有效地形结果，未生成下降许可。";
            }
            var latest = _bridgeSupervisor?.LatestTelemetry;
            if (_closing || latest is not { CurrentAgeSeconds: >= 0 and <= 2 }
                || latest.ProcessInstance != original.ProcessInstance || latest.Generation != original.Generation
                || !BridgeTelemetryIdentity.TryReadFlightSequence(latest.Json, out var sequence)
                || sequence != flight || !IsCurrentBridgeOwnship(summary.Callsign)
                || !BridgeTelemetrySnapshotParser.TryParseLive(latest, summary.Callsign,
                    DateTimeOffset.UtcNow, out var latestSnapshot, out _) || latestSnapshot.IsOnGround
                || _workspace.GetSummary(summary.AircraftKey) is not { } current
                || current.SessionId != summary.SessionId
                || current.ActiveStation != AtcStation.Center || current.CurrentFlightPhase != FlightPhase.Cruise
                || !ReferenceEquals(_workspace.GetActiveFlightPlan(summary.AircraftKey), plan)) return;
            if (profile) _descentReview.ObserveTerrain(original.ProcessInstance, original.Generation, flight,
                summary.SessionId, plan, terrainMaterial, DateTimeOffset.UtcNow);
            if (available) _nextTerrainCheckUtc = profile
                ? DateTimeOffset.MaxValue : DateTimeOffset.UtcNow.AddMinutes(2);
            if (!string.Equals(_lastTerrainMessage, message, StringComparison.Ordinal))
            {
                _lastTerrainMessage = message;
                AppendLog(message);
            }
        }
        finally { _terrainCheckInFlight = false; }
    }

    private void ObserveAutomaticDescent(BridgeTelemetryObservation telemetry, AtcSessionSummary summary,
        ActiveFlightPlan plan, ulong flight, AircraftSnapshot snapshot)
    {
        if (_automaticDescentInFlight) return;
        if (_automaticDescent is not { } previous || previous.Process != telemetry.ProcessInstance
            || previous.Flight != flight || previous.Session != summary.SessionId
            || !ReferenceEquals(previous.Plan, plan))
        {
            _automaticDescent = (telemetry.ProcessInstance, flight, summary.SessionId, plan);
            _automaticDescentIssued = false;
            _nextAutomaticDescentUtc = default;
            _lastAutomaticDescentStatus = null;
        }
        if (_automaticDescentIssued || _isSending || DateTimeOffset.UtcNow < _nextAutomaticDescentUtc
            || summary.ActiveStation != AtcStation.Center || summary.CurrentFlightPhase != FlightPhase.Cruise
            || summary.HasPendingReadback || summary.PendingHandoffStation is not null
            || _pilotTakeover.IsTakeoverActive(summary.AircraftKey) || _speech.BlocksHandoff(summary.AircraftKey)
            || !FlightTodAdvisoryService.IsAtDescentWindow(plan, snapshot, summary.CurrentFlightPhase)) return;
        _automaticDescentInFlight = true;
        _nextAutomaticDescentUtc = DateTimeOffset.UtcNow.AddSeconds(10);
        _ = IssueAutomaticDescentAsync(telemetry, summary, plan, flight);
    }

    private async Task IssueAutomaticDescentAsync(BridgeTelemetryObservation original,
        AtcSessionSummary summary, ActiveFlightPlan plan, ulong flight)
    {
        bool CurrentTod()
        {
            var latest = _bridgeSupervisor?.LatestTelemetry;
            return !_closing && latest is { CurrentAgeSeconds: >= 0 and <= 2 }
                && latest.ProcessInstance == original.ProcessInstance && latest.Generation == original.Generation
                && BridgeTelemetryIdentity.TryReadFlightSequence(latest.Json, out var seq) && seq == flight
                && IsCurrentBridgeOwnship(summary.Callsign)
                && _workspace.GetSummary(summary.AircraftKey) is { } current && current.SessionId == summary.SessionId
                && current.ActiveStation == AtcStation.Center && current.CurrentFlightPhase == FlightPhase.Cruise
                && ReferenceEquals(_workspace.GetActiveFlightPlan(summary.AircraftKey), plan)
                && !_pilotTakeover.IsTakeoverActive(summary.AircraftKey)
                && BridgeTelemetrySnapshotParser.TryParseLive(latest, summary.Callsign, DateTimeOffset.UtcNow,
                    out var own, out _)
                && FlightTodAdvisoryService.IsAtDescentWindow(plan, own, current.CurrentFlightPhase);
        }
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var result = await _dialogue.TryAutomaticDescentAsync(summary.AircraftKey, plan, CurrentTod, timeout.Token);
            if (result is { Status: HostClearanceAttemptStatus.Generated, Phraseology: { } authorized })
            {
                _automaticDescentIssued = true;
                AppendLog("管制（主动下降许可）：" + authorized.Text);
                UpdateSelectedSession();
                UpdateDashboard();
            }
            else if (CurrentTod() && result.Status != HostClearanceAttemptStatus.NotApplicable
                && _lastAutomaticDescentStatus != result.Status)
            {
                _lastAutomaticDescentStatus = result.Status;
                AppendLog("主动下降审核：" + result.Message
                    + " 下降需要已核实的航段、目标高度、地形/程序限制及下降通道交通证据。");
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception error) { AppendLog("主动下降审核不可用：" + error.Message); }
        finally { _automaticDescentInFlight = false; }
    }

    private void ObserveAutomaticLanding(BridgeTelemetryObservation telemetry, AtcSessionSummary summary,
        ActiveFlightPlan plan, ulong flight, AircraftSnapshot snapshot)
    {
        if (_automaticLandingInFlight || _automaticLandingIssued || _isSending
            || DateTimeOffset.UtcNow < _nextAutomaticLandingUtc || _automaticFinal is not { } final
            || final.Process!=telemetry.ProcessInstance || final.Generation!=telemetry.Generation
            || final.Flight!=flight || final.Session!=summary.SessionId || !ReferenceEquals(final.Plan,plan)
            || summary.ActiveStation!=AtcStation.Tower || summary.CurrentFlightPhase!=FlightPhase.Approach
            || summary.HasPendingReadback || summary.PendingHandoffStation is not null
            || _pilotTakeover.IsTakeoverActive(summary.AircraftKey) || _speech.BlocksHandoff(summary.AircraftKey)
            || !WilcoFinalApproach.IsOnFinal(final.Runway,snapshot)) return;
        _automaticLandingInFlight=true;
        _nextAutomaticLandingUtc=DateTimeOffset.UtcNow.AddSeconds(15);
        _=IssueAutomaticLandingAsync(telemetry,summary,plan,flight,final.Runway);
    }

    private async Task IssueAutomaticLandingAsync(BridgeTelemetryObservation original,
        AtcSessionSummary summary,ActiveFlightPlan plan,ulong flight,SimulatorFinalRunway runway)
    {
        bool CurrentFinal()
        {
            var latest=_bridgeSupervisor?.LatestTelemetry;
            return !_closing && latest is { CurrentAgeSeconds: >=0 and <=2 }
                && latest.ProcessInstance==original.ProcessInstance && latest.Generation==original.Generation
                && BridgeTelemetryIdentity.TryReadFlightSequence(latest.Json,out var seq) && seq==flight
                && IsCurrentBridgeOwnship(summary.Callsign)
                && _workspace.GetSummary(summary.AircraftKey) is { } current && current.SessionId==summary.SessionId
                && ReferenceEquals(_workspace.GetActiveFlightPlan(summary.AircraftKey),plan)
                && _automaticFinal is { } bound && ReferenceEquals(bound.Runway,runway)
                && !_pilotTakeover.IsTakeoverActive(summary.AircraftKey)
                && BridgeTelemetrySnapshotParser.TryParseLive(latest,summary.Callsign,DateTimeOffset.UtcNow,
                    out var own,out _) && WilcoFinalApproach.IsOnFinal(runway,own);
        }
        try
        {
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var result=await _dialogue.TryAutomaticLandingAsync(summary.AircraftKey,plan,runway,CurrentFinal,timeout.Token);
            if (result is { Status: HostClearanceAttemptStatus.Generated, Phraseology: { } authorized })
            {
                if (_automaticFinal is { } same && ReferenceEquals(same.Plan,plan)
                    && same.Flight==flight && same.Process==original.ProcessInstance)
                    _automaticLandingIssued=true;
                AppendLog("管制（主动着陆许可）："+authorized.Text);
                UpdateSelectedSession();
                UpdateDashboard();
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception error) { AppendLog("主动着陆审核不可用："+error.Message); }
        finally { _automaticLandingInFlight=false; }
    }

    private void CompleteAutomaticInitialStation(BridgeTelemetryObservation telemetry,
        HostCurrentAirportObservation airport)
    {
        if (_bridgeOperatorStation is not null)
            return;
        if (_automation.TryCompleteOwnshipInitialStation(telemetry, airport) is { } assignment)
        {
            AppendLog($"初始管制席位：{AtcLabels.Station(assignment.Station)}；请联系该席位。");
            UpdateSelectedSession();
            UpdateDashboard();
        }
    }

    private async Task ObserveRuntimeAirportAsync(HostPc01RuntimeLinkage linkage,
        HostCurrentAirportWorkspace airportWorkspace, BridgeTelemetryObservation requested,
        AircraftSnapshot requestedSnapshot, DateTimeOffset now)
    {
        try
        {
            if (!BridgeTelemetryIdentity.TryReadFlightSequence(requested.Json, out var flightSequence))
                return;
            var result = await linkage.IdentifyCurrentThrottledAsync(
                requestedSnapshot.Latitude, requestedSnapshot.Longitude, now);
            if (result is null || !ReferenceEquals(linkage, _pc01Runtime)
                || !ReferenceEquals(airportWorkspace, _currentAirport)
                || _bridgeSupervisor?.LatestTelemetry is not { } latest
                || (_bridgeSupervisor?.CurrentSession as LiveAirportBridgeHost)?.IsConnected != true
                || latest.ProcessInstance != requested.ProcessInstance
                || latest.Generation != requested.Generation
                || latest.CurrentAgeSeconds is not (>= 0 and <= 2)
                || !BridgeTelemetryIdentity.TryReadFlightSequence(latest.Json, out var latestFlight)
                || latestFlight != flightSequence)
                return;
            var evaluatedAt = DateTimeOffset.UtcNow;
            if (!BridgeTelemetrySnapshotParser.TryParseLive(latest, requestedSnapshot.Callsign,
                    evaluatedAt, out var current, out _))
                return;
            airportWorkspace.ObserveRuntimeResult(result, requestedSnapshot.Latitude,
                requestedSnapshot.Longitude, evaluatedAt);
            var airport = airportWorkspace.Observe(current, evaluatedAt);
            // Only a still-current, actually identified aircraft airport can
            // supply a lookup hint for a later manual plan. Never read ledger.
            if (airport.IsIdentified && airport.AirportRecordId == result.Airport?.AirportRecordId
                && string.Equals(airport.MatchedIcao, result.Facility?.Ident, StringComparison.OrdinalIgnoreCase))
                _liveAirportIdentity.ObserveCurrent(latest.ProcessInstance, latest.Generation, latestFlight, result);
            UpdateCurrentAirport(airport);
            CompleteAutomaticInitialStation(latest, airport);
            AppendLog($"PC-01 运行时识别：{result.Status} {result.Facility?.Ident} {result.Airport?.CatalogName} {result.Detail}");
        }
        catch (Exception error)
        {
            if (ReferenceEquals(linkage, _pc01Runtime))
                AppendLog($"PC-01 实时识别失败：{error.Message}");
        }
    }

    private void ExternalTrafficButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("外部交通", () =>
    {
        var window = new ExternalTrafficWindow { Owner = this };
        window.ShowDialog();
    });

    private void DescentReviewExportButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("下降审核材料", () =>
    {
        string? CurrentReport()
        {
            if (_sessionPolicy != HostSessionPolicy.Home || _closing
                || _bridgeSupervisor?.LatestTelemetry is not { CurrentAgeSeconds: >= 0 and <= 2 } telemetry
                || !BridgeTelemetryIdentity.TryReadFlightSequence(telemetry.Json, out var flight)
                || _workspace.GetSummary(BridgeUserAircraftSessionTracker.AircraftKey) is not { } summary
                || !IsCurrentBridgeOwnship(summary.Callsign)
                || _workspace.GetActiveFlightPlan(summary.AircraftKey) is not { } plan)
                return null;
            return _descentReview.ExportJson(telemetry.ProcessInstance, telemetry.Generation, flight,
                summary.SessionId, plan, DateTimeOffset.UtcNow);
        }
        if (CurrentReport() is null)
        {
            StatusText.Text = "当前没有同航班下降审核材料，或处于网吧/受限模式；未导出。";
            return;
        }
        var dialog = new SaveFileDialog
        {
            Title = "导出下降审核观测（非许可）", Filter = "JSON (*.json)|*.json",
            FileName = $"descent-observations-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.json",
            AddExtension = true, DefaultExt = ".json", OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != true) return;
        // Dialog dispatch can allow session/flight/policy to change. Recheck.
        if (CurrentReport() is not { } report)
        {
            StatusText.Text = "航班或会话已变化，未导出旧材料。";
            return;
        }
        File.WriteAllText(dialog.FileName, report);
        StatusText.Text = "已导出当前航班模拟器观察；仍需独立连续地形、障碍物及程序审核，不是许可。";
        AppendLog(StatusText.Text);
    });

    private void ClearanceReviewButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("许可审核", () =>
    {
        try
        {
            var window = new ClearanceReviewWindow(new HostClearanceReviewWorkspace())
            {
                Owner = this
            };
            window.ShowDialog();
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException
            or NotSupportedException or System.Security.SecurityException)
        {
            StatusText.Text = $"许可审核不可用：{error.Message}";
            AppendLog(StatusText.Text);
        }
    });

    private void LandingAnalysisButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("着陆分析", () =>
    {
        try
        {
            var records = new HostFlightRecordWorkspace(HostFlightRecordWorkspace.DefaultDirectory);
            var window = new LandingAnalysisWindow(new HostLandingAnalysisWorkspace(records))
            {
                Owner = this
            };
            window.ShowDialog();
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException
            or NotSupportedException or System.Security.SecurityException)
        {
            StatusText.Text = $"着陆分析不可用：{error.Message}";
            AppendLog(StatusText.Text);
        }
    });

    private void FlightReplayButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("航程回放", () =>
    {
        try
        {
            var workspace = new HostFlightRecordWorkspace(HostFlightRecordWorkspace.DefaultDirectory);
            var window = new ReplayWindow(workspace) { Owner = this };
            window.ShowDialog();
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException
            or NotSupportedException or System.Security.SecurityException)
        {
            StatusText.Text = $"航班回放不可用：{error.Message}";
            AppendLog(StatusText.Text);
        }
    });

    private void CloudBackupButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("云备份", () =>
    {
        try
        {
            var window = new CloudBackupWindow(_accountCloud?.Backup) { Owner = this };
            window.ShowDialog();
            _accountCloud?.RefreshContinuity();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                           or ArgumentException or NotSupportedException
                                           or InvalidOperationException)
        {
            AppendLog("无法打开云备份窗口：" + exception.Message);
        }
    });

    private void FlightRecordsButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("航程记录", () =>
    {
        try
        {
            var workspace = new HostFlightRecordWorkspace(HostFlightRecordWorkspace.DefaultDirectory);
            var window = new FlightRecordWindow(workspace) { Owner = this };
            window.ShowDialog();
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException
            or NotSupportedException or System.Security.SecurityException)
        {
            StatusText.Text = $"航班记录归档不可用：{error.Message}";
            AppendLog(StatusText.Text);
        }
    });

    private void CrewEventsButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("机组记录", () =>
    {
        if (_crewEventWindow is not null)
        {
            _crewEventWindow.Activate();
            return;
        }

        var window = new CrewEventRecordingWindow(_workspace, _crewEvents, _crewEventSettings)
        {
            Owner = this
        };
        window.Closed += (_, _) => _crewEventWindow = null;
        window.Show();
        _crewEventWindow = window;
    });

    private void TryRecordBridgeStatus(BridgeTelemetryObservation telemetry)
    {
        if (_recordLinkage is null)
            return;
        const string key = BridgeUserAircraftSessionTracker.AircraftKey;
        var summary = _workspace.GetSummary(key);
        if (summary is null)
            return;
        // PC-14 linkage: stale/paused/malformed telemetry is rejected inside
        // (never recorded as fresh); touchdown auto-analyzes with explicit
        // missing-measurement annotations.
        var result = _recordLinkage.Observe(
            summary.SessionId, summary.Callsign, summary.CurrentFlightPhase,
            telemetry.Json, DateTimeOffset.UtcNow,
            TimeSpan.FromSeconds(telemetry.CurrentAgeSeconds),
            autoEnabled: true, liveTelemetry: telemetry);
        if (result.AutoStarted
            || result.Status is HostFlightRecordLinkageStatus.TouchdownAnalyzed
                or HostFlightRecordLinkageStatus.TouchdownEvidenceGap)
            AppendLog(result.Message);
    }

    private void FinishRecordLinkage()
    {
        if (_recordLinkage is null)
            return;
        var finished = _recordLinkage.Finish();
        if (finished.FlightId is not null)
        {
            AppendLog(finished.Message);
            _ = TryAutoBackupFlightAsync(finished.FlightId);
        }
    }

    private async Task TryAutoBackupFlightAsync(string flightId)
    {
        if (_accountCloud is null)
            return;
        // PC-18: no backup copy may be left behind in cafe/restricted mode.
        if (!_releaseAcceptance.Gate.AllowAutoBackup)
        {
            AppendLog($"航班 {flightId} 当前模式禁止自动备份，未备份；本地记录保留。");
            return;
        }
        try
        {
            var result = await _accountCloud.TryAutoBackupFlightAsync(flightId);
            if (result.Attempted)
                AppendLog(result.Message);
        }
        catch (Exception)
        {
            // Backup failure must never interrupt local ATC or lose the record.
            AppendLog($"航班 {flightId} 自动备份失败；本地记录保留，本地基础管制继续。");
        }
    }

    private void TryRecordProcessedMessage(
        AtcPilotMessageRoutingResult result,
        IReadOnlyDictionary<string, AtcStation> stationsBefore, string pilotMessage)
    {
        if (_crewEvents is null || !result.IsProcessed
            || result.AircraftKey is null || result.Response is null)
            return;
        var summary = _workspace.GetSummary(result.AircraftKey);
        if (summary is null)
            return;
        _crewEvents.RecordControllerEvent(
            summary.SessionId,
            summary.ActiveStation,
            result.EventId,
            result.Response.Text);
        if (result.Response.ClearanceReadbackStatus is { } clearanceStatus
            && clearanceStatus != ReadbackStatus.NoPendingInstruction
            && new HostReadbackWorkspace(_workspace).GetSnapshot(result.AircraftKey)?.LastVerification is { } verified
            && verified.Status == clearanceStatus)
            _crewEvents.RecordReadbackEvent(summary.SessionId, verified.InstructionId, pilotMessage, clearanceStatus, summary.ActiveStation);
        else if (result.Response.HandoffReadbackStatus is { } handoffStatus
            && handoffStatus != ReadbackStatus.NoPendingInstruction
            && _workspace.RadioHandoffs?.GetStatus(result.AircraftKey).Request is { } handoff)
            _crewEvents.RecordReadbackEvent(summary.SessionId, handoff.HandoffId, pilotMessage, handoffStatus, summary.ActiveStation);
        if (stationsBefore.TryGetValue(summary.SessionId, out var previousStation)
            && previousStation != summary.ActiveStation)
            TryRecordStationChange(result.AircraftKey, summary.SessionId, previousStation);
    }

    private void TryRecordStationChange(
        string aircraftKey,
        string? previousSessionId,
        AtcStation previousStation)
    {
        if (_crewEvents is null || previousSessionId is null)
            return;
        var summary = _workspace.GetSummary(aircraftKey);
        if (summary is null
            || !string.Equals(summary.SessionId, previousSessionId, StringComparison.Ordinal)
            || summary.ActiveStation == AtcStation.Unknown
            || summary.ActiveStation == previousStation)
            return;
        var handoff = _workspace.GetLatestCompletedHandoff(aircraftKey);
        var matches = handoff is not null
            && handoff.ToStation == summary.ActiveStation
            && (previousStation == AtcStation.Unknown || handoff.FromStation == previousStation);
        _crewEvents.RecordFrequencyChanged(
            summary.SessionId,
            previousStation == AtcStation.Unknown ? null : previousStation,
            summary.ActiveStation,
            matches ? handoff!.FrequencyMHz : null,
            matches ? handoff!.RadioUnit : null);
    }

    private void OnRecordedFlightPhaseChanged(string aircraftKey, FlightPhase phase)
    {
        if (_crewEvents is null)
            return;
        var summary = _workspace.GetSummary(aircraftKey);
        if (summary is null)
            return;
        _crewEvents.RecordPhaseChanged(summary.SessionId, phase);
    }

    private void OnRecordedFlightPlanChanged(string aircraftKey, string? destinationIcao)
    {
        if (_crewEvents is null)
            return;
        var summary = _workspace.GetSummary(aircraftKey);
        if (summary is null)
            return;
        _crewEvents.RecordRouteObserved(
            summary.SessionId,
            summary.ActiveFlightPlanOrigin,
            summary.ActiveFlightPlanDestination);
    }

    private void OnCabinAnnouncementStarted(
        string aircraftKey,
        CabinAnnouncementStartResult result)
    {
        if (_crewEvents is null)
            return;
        var summary = _workspace.GetSummary(aircraftKey);
        if (summary is null)
            return;
        _crewEvents.RecordCabinAnnouncement(
            summary.SessionId,
            summary.CurrentFlightPhase,
            result.Kind,
            result.Language,
            result.BroadcastId);
    }

    private void DiagnosticsButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var bridgePath = BridgePathBox.Text.Trim();
            var workspace = HostDiagnosticsWorkspace.CreateDefault(
                bridgePath.Length == 0 ? null : bridgePath);
            var report = workspace.Run();
            var summary =
                $"系统诊断完成：通过 {report.Summary.PassedCount}，警告 {report.Summary.WarningCount}，" +
                $"失败 {report.Summary.FailedCount}，未测 {report.Summary.NotTestedCount}，" +
                $"无权限 {report.Summary.NoPermissionCount}。离线检查，未连接 MSFS，未访问真实 COM。";
            StatusText.Text = summary;
            AppendLog(summary);

            var dialog = new SaveFileDialog
            {
                Title = "导出系统诊断报告",
                Filter = "JSON 报告 (*.json)|*.json|Markdown 报告 (*.md)|*.md",
                FileName = $"system-diagnostics-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.json",
                AddExtension = true
            };
            if (Directory.Exists(workspace.StorageDirectory))
                dialog.InitialDirectory = workspace.StorageDirectory;
            if (dialog.ShowDialog(this) != true)
            {
                AppendLog("已取消导出系统诊断报告；诊断结果已保留在本次运行中。");
                return;
            }

            var markdown = dialog.FileName.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
                || dialog.FileName.EndsWith(".markdown", StringComparison.OrdinalIgnoreCase);
            if (markdown)
                workspace.ExportMarkdown(dialog.FileName, overwrite: true);
            else
                workspace.ExportJson(dialog.FileName, overwrite: true);
            StatusText.Text = $"系统诊断报告已导出：{dialog.FileName}";
            AppendLog(StatusText.Text);
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or InvalidOperationException
            or NotSupportedException or System.Security.SecurityException)
        {
            StatusText.Text = $"系统诊断失败：{error.Message}";
            AppendLog(StatusText.Text);
        }
    }

    private void HistoryButton_Click(object sender, RoutedEventArgs e) => RunFeatureAction("历史记录", () =>
    {
        if (_history is null)
        {
            StatusText.Text = "本地通话历史存储不可用；当前会话只保存在内存中。";
            return;
        }

        var window = new HistoryWindow(
            _history,
            () => _workspace.ActiveSessionIds) { Owner = this };
        window.ShowDialog();
    });

    private void AppendLog(string text)
    {
        LogBox.AppendText($"[{DateTimeOffset.Now:HH:mm:ss}] {text}{Environment.NewLine}");
        LogBox.ScrollToEnd();
        CallLogEmptyState.Visibility = Visibility.Collapsed;
    }

    protected override void OnClosed(EventArgs e)
    {
        _closing = true;
        _speechTimer.Stop();
        _speech.Close();
        _speech.StatusChanged -= OnSpeechStatus;
        _speech.TranscriptNeedsReview -= OnTranscriptNeedsReview;
        _bridgeTimer.Stop();
        _cabinAnnouncements.AnnouncementStarted -= OnCabinAnnouncementStarted;
        _workspace.FlightPhaseChanged -= OnRecordedFlightPhaseChanged;
        _workspace.FlightPlanChanged -= OnRecordedFlightPlanChanged;
        _captainAnnouncements.Dispose();
        _cabinAnnouncements.Dispose();
        _mealService.Dispose();
        _destinationIntroductions.Dispose();
        _automation.ClearAutoAdmittedSessions();
        if (_bridgeSupervisor is { } supervisor)
        {
            try
            {
                supervisor.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
            catch (Exception)
            {
                // Closing the window must not surface cleanup failures.
            }
        }

        // PC-16: finish any auto recording and give its auto-backup a bounded
        // chance to complete; failure/timeout never blocks closing or ATC.
        try
        {
            var finished = _recordLinkage?.Finish();
            if (finished?.FlightId is { } flightId && _accountCloud is not null
                && _releaseAcceptance.Gate.AllowAutoBackup)
            {
                var backup = _accountCloud.TryAutoBackupFlightAsync(flightId);
                if (!backup.Wait(TimeSpan.FromSeconds(5)))
                    AppendLog($"航班 {flightId} 自动备份未在关闭前确认完成；本地记录保留。");
                else if (backup.Result.Attempted)
                    AppendLog(backup.Result.Message);
            }
        }
        catch (Exception)
        {
            // Closing the window must not surface backup failures.
        }

        if (_safeExit is { } safeExit)
        {
            try
            {
                var result = safeExit.CompleteSession(_sessionPolicy);
                if (!result.Succeeded)
                    AppendLog(result.Message);
            }
            catch (Exception)
            {
                // Closing the window must not surface cleanup failures.
            }
        }

        base.OnClosed(e);
    }

    private void InternetCafeModeCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_loadingInternetCafeMode)
            return;

        var requested = InternetCafeModeCheckBox.IsChecked == true;
        if (_safeExit is null)
        {
            _loadingInternetCafeMode = true;
            InternetCafeModeCheckBox.IsChecked = _internetCafeMode;
            _loadingInternetCafeMode = false;
            StatusText.Text = "安全退出服务不可用，无法保存网吧模式设置。";
            return;
        }

        var saved = _safeExit.SaveInternetCafeMode(requested);
        if (!saved.Succeeded)
        {
            _loadingInternetCafeMode = true;
            InternetCafeModeCheckBox.IsChecked = _internetCafeMode;
            _loadingInternetCafeMode = false;
            StatusText.Text = saved.Message;
            AppendLog($"网吧模式设置保存失败：{string.Join("；", saved.Issues)}");
            return;
        }

        _internetCafeMode = requested;
        // A session that never owned the marker stays restricted even if
        // the operator toggles the persisted policy for the next start.
        _sessionPolicy = !_sessionBegun
            ? HostSessionPolicy.Invalid
            : requested ? HostSessionPolicy.InternetCafe : HostSessionPolicy.Home;
        _releaseAcceptance.SetPolicy(_sessionPolicy);
        StatusText.Text = saved.Message;
        AppendLog(saved.Message);
        UpdateDashboard();
    }
}
