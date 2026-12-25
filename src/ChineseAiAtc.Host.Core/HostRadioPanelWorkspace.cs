using System.Security;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>Host-local V41 shortcut preference. It stores no credentials or audio.</summary>
public sealed record HostRadioPanelShortcutSettings
{
    public const string DefaultPttKey = "F8";
    public const string DefaultReadbackKey = "F9";
    public const string DefaultFrequencyTransferKey = "F10";

    public string PttKey { get; init; } = DefaultPttKey;
    public string ReadbackKey { get; init; } = DefaultReadbackKey;
    public string FrequencyTransferKey { get; init; } = DefaultFrequencyTransferKey;

    public static IReadOnlyList<RadioPanelShortcutBinding> Bindings(
        HostRadioPanelShortcutSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return
        [
            new RadioPanelShortcutBinding
            {
                Action = RadioPanelShortcutAction.PushToTalk,
                Key = settings.PttKey
            },
            new RadioPanelShortcutBinding
            {
                Action = RadioPanelShortcutAction.Readback,
                Key = settings.ReadbackKey
            },
            new RadioPanelShortcutBinding
            {
                Action = RadioPanelShortcutAction.FrequencyTransfer,
                Key = settings.FrequencyTransferKey
            }
        ];
    }

    public static RadioPanelShortcutAnalysis Analyze(
        HostRadioPanelShortcutSettings settings) =>
        RadioPanelShortcutAnalyzer.Analyze(Bindings(settings));
}

/// <summary>
/// Strict JSON persistence for the V41 PTT/readback/frequency-transfer keys.
/// Conflicts are rejected before anything is written.
/// </summary>
public sealed class HostRadioPanelShortcutStore
{
    public const string ApplicationDirectoryName = "ChineseAiAtcPro";
    public const string FileName = "radio-panel-shortcuts.json";
    public const int CurrentSchemaVersion = 1;
    private const long MaxFileBytes = 8 * 1024;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private bool _loaded;

    public HostRadioPanelShortcutStore(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("无线电面板快捷键文件路径不能为空。", nameof(filePath));
        FilePath = Path.GetFullPath(filePath);
    }

    public string FilePath { get; }

    public string LoadStatus { get; private set; } = "尚未读取无线电面板快捷键设置。";

    public bool HadLoadWarning { get; private set; }

    public HostRadioPanelShortcutSettings Settings { get; private set; } = new();

    public static string DefaultFilePath
    {
        get
        {
            var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(root))
                throw new InvalidOperationException("无法确定当前用户的本地应用数据目录。");
            return Path.Combine(root, ApplicationDirectoryName, FileName);
        }
    }

    public void Load()
    {
        _loaded = true;
        Settings = new HostRadioPanelShortcutSettings();
        HadLoadWarning = false;
        try
        {
            if (!File.Exists(FilePath))
            {
                LoadStatus = "未发现无线电面板快捷键设置，使用默认 F8 / F9 / F10。";
                return;
            }

            if (new FileInfo(FilePath).Length > MaxFileBytes)
            {
                HadLoadWarning = true;
                LoadStatus = "无线电面板快捷键文件超过 8 KiB，已忽略并使用默认值。";
                return;
            }

            var file = JsonSerializer.Deserialize<StoredSettings>(
                File.ReadAllText(FilePath), SerializerOptions);
            var candidate = file is null
                ? new HostRadioPanelShortcutSettings()
                : new HostRadioPanelShortcutSettings
                {
                    PttKey = file.PttKey,
                    ReadbackKey = file.ReadbackKey,
                    FrequencyTransferKey = file.FrequencyTransferKey
                };
            if (file is null
                || file.Version != CurrentSchemaVersion
                || !HostRadioPanelShortcutSettings.Analyze(candidate).IsValid)
            {
                HadLoadWarning = true;
                LoadStatus = "无线电面板快捷键设置版本或键位无效，已忽略并使用默认值。";
                return;
            }

            Settings = candidate;
            LoadStatus =
                $"已读取无线电面板快捷键：PTT {Settings.PttKey} / 复诵 {Settings.ReadbackKey} / 转频 {Settings.FrequencyTransferKey}。";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or JsonException or NotSupportedException or SecurityException)
        {
            HadLoadWarning = true;
            LoadStatus = $"读取无线电面板快捷键设置失败，已使用默认值：{error.Message}";
        }
    }

    public void Save(HostRadioPanelShortcutSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var analysis = HostRadioPanelShortcutSettings.Analyze(settings);
        if (!analysis.IsValid)
            throw new ArgumentException(
                "无线电面板快捷键设置无效：" + string.Join(" ", analysis.Issues),
                nameof(settings));

        var directory = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);

        var payload = JsonSerializer.Serialize(new StoredSettings
        {
            Version = CurrentSchemaVersion,
            PttKey = settings.PttKey,
            ReadbackKey = settings.ReadbackKey,
            FrequencyTransferKey = settings.FrequencyTransferKey
        }, SerializerOptions);
        var temporary = FilePath + ".tmp";
        File.WriteAllText(temporary, payload);
        File.Move(temporary, FilePath, overwrite: true);
        Settings = settings;
        _loaded = true;
        HadLoadWarning = false;
        LoadStatus =
            $"已保存无线电面板快捷键：PTT {Settings.PttKey} / 复诵 {Settings.ReadbackKey} / 转频 {Settings.FrequencyTransferKey}。";
    }

    public HostRadioPanelShortcutSettings EnsureLoaded()
    {
        if (!_loaded) Load();
        return Settings;
    }

    private sealed class StoredSettings
    {
        public int Version { get; set; }
        public string PttKey { get; set; } = string.Empty;
        public string ReadbackKey { get; set; } = string.Empty;
        public string FrequencyTransferKey { get; set; } = string.Empty;
    }
}

/// <summary>
/// Host-side V41 panel state: keeps the latest Bridge radio observation and
/// builds read-only panel views. It never writes a radio or invents a value.
/// </summary>
public sealed class HostRadioPanelWorkspace
{
    private readonly HostRadioPanelShortcutStore? _shortcutStore;
    private readonly CockpitManualTuningDetector _manualTuningDetector = new();
    private readonly Dictionary<RadioUnit, string> _manualTuningNotices = new();
    private BridgeRadioTelemetry? _telemetry;

    public HostRadioPanelWorkspace(HostRadioPanelShortcutStore? shortcutStore = null)
    {
        _shortcutStore = shortcutStore;
        if (shortcutStore is not null)
            shortcutStore.Load();
    }

    public HostRadioPanelShortcutSettings Shortcuts =>
        _shortcutStore?.Settings ?? new HostRadioPanelShortcutSettings();

    public string ShortcutLoadStatus =>
        _shortcutStore?.LoadStatus ?? "无线电面板快捷键设置未加载，使用默认值。";

    public bool HasShortcutStore => _shortcutStore is not null;

    public BridgeRadioTelemetry? LatestTelemetry => _telemetry;

    public void ObserveTelemetry(string? telemetryJson, DateTimeOffset observedAt)
    {
        if (!BridgeRadioTelemetryParser.TryParse(telemetryJson, observedAt, out var parsed))
            return;

        _telemetry = parsed;
        ObserveManualTuning(parsed.Com1);
        ObserveManualTuning(parsed.Com2);
    }

    public void ClearTelemetry()
    {
        _telemetry = null;
        _manualTuningDetector.Reset();
        _manualTuningNotices.Clear();
    }

    private void ObserveManualTuning(RadioState state)
    {
        var result = _manualTuningDetector.Observe(state);
        if (result.IsManualChange)
        {
            _manualTuningNotices[state.RadioUnit] = result.Message;
            return;
        }

        if (result.Status is CockpitManualTuningStatus.Baseline
            or CockpitManualTuningStatus.Unavailable)
        {
            _manualTuningNotices.Remove(state.RadioUnit);
        }
    }

    public RadioPanelView Build(
        string aircraftKey,
        AtcSessionSummary? session,
        RadioUnit? selectedTransmit,
        DateTimeOffset now)
    {
        var radios = _telemetry is null
            ? Array.Empty<RadioState>()
            : new[] { _telemetry.Com1, _telemetry.Com2 };
        var view = RadioPanelService.Build(new RadioPanelRequest
        {
            AircraftKey = aircraftKey,
            Session = session,
            Radios = radios,
            SimulatorTransmitRadio = _telemetry?.TransmitRadio,
            SelectedTransmitRadio = selectedTransmit ?? _telemetry?.TransmitRadio,
            ShortcutBindings = HostRadioPanelShortcutSettings.Bindings(Shortcuts),
            NowUtc = now
        });
        if (_telemetry is { Issues.Count: > 0 })
        {
            view = view with
            {
                Issues = view.Issues.Concat(_telemetry.Issues)
                    .Distinct(StringComparer.Ordinal).ToArray()
            };
        }

        if (_manualTuningNotices.Count > 0)
        {
            view = view with
            {
                Issues = view.Issues
                    .Concat(_manualTuningNotices.Values.OrderBy(value => value, StringComparer.Ordinal))
                    .Distinct(StringComparer.Ordinal).ToArray()
            };
        }

        return view;
    }

    public bool TrySaveShortcuts(
        HostRadioPanelShortcutSettings settings,
        out string message)
    {
        if (_shortcutStore is null)
        {
            message = "无线电面板快捷键设置不可用，未保存。";
            return false;
        }

        try
        {
            _shortcutStore.Save(settings);
            message = _shortcutStore.LoadStatus;
            return true;
        }
        catch (Exception error) when (error is ArgumentException or IOException
            or UnauthorizedAccessException or NotSupportedException or SecurityException)
        {
            message = $"保存无线电面板快捷键失败：{error.Message}";
            return false;
        }
    }
}
