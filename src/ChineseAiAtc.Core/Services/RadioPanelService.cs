using System.Globalization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Checks the V41 shortcut set before any key can be treated as a command.
/// A key bound to two actions is a hard conflict; readback and frequency
/// transfer in particular must never share one key.
/// </summary>
public static class RadioPanelShortcutAnalyzer
{
    public const int MaxKeyLength = 32;

    public static bool IsValidKey(string? key) =>
        !string.IsNullOrWhiteSpace(key) && key.Length is >= 1 and <= MaxKeyLength
        && char.IsAsciiLetter(key[0]) && key.All(char.IsAsciiLetterOrDigit);

    public static string ActionLabel(RadioPanelShortcutAction action) => action switch
    {
        RadioPanelShortcutAction.PushToTalk => "按压通话",
        RadioPanelShortcutAction.Readback => "复诵",
        RadioPanelShortcutAction.FrequencyTransfer => "转频",
        _ => "未知动作"
    };

    public static RadioPanelShortcutAnalysis Analyze(
        IReadOnlyList<RadioPanelShortcutBinding>? bindings)
    {
        var list = bindings?.ToArray() ?? Array.Empty<RadioPanelShortcutBinding>();
        var issues = new List<string>();
        var conflicts = new List<RadioPanelShortcutConflict>();

        if (list.Length == 0)
            issues.Add("未设置任何快捷键。");

        foreach (var binding in list)
        {
            if (!Enum.IsDefined(binding.Action))
                issues.Add($"快捷键动作无效：{binding.Action}。");
            if (!IsValidKey(binding.Key))
                issues.Add(
                    $"键位“{binding.Key}”无效：须为字母开头、仅含字母数字，长度 1–{MaxKeyLength}。");
        }

        var valid = list.Where(binding =>
            Enum.IsDefined(binding.Action) && IsValidKey(binding.Key)).ToArray();

        foreach (var action in Enum.GetValues<RadioPanelShortcutAction>())
        {
            if (!valid.Any(binding => binding.Action == action))
                issues.Add($"未设置{ActionLabel(action)}快捷键。");
        }

        foreach (var group in valid.GroupBy(binding => binding.Key, StringComparer.OrdinalIgnoreCase))
        {
            var actions = group.Select(binding => binding.Action).Distinct().ToArray();
            if (actions.Length > 1)
            {
                var message =
                    $"快捷键 {group.Key} 同时绑定：" +
                    string.Join("、", actions.Select(ActionLabel)) +
                    "。一次按键不能同时授权复诵与转频。";
                issues.Add(message);
                conflicts.Add(new RadioPanelShortcutConflict
                {
                    Key = group.Key,
                    Actions = actions,
                    Message = message
                });
            }

            foreach (var sameAction in group.GroupBy(binding => binding.Action))
            {
                if (sameAction.Count() > 1)
                    issues.Add(
                        $"快捷键 {group.Key} 重复绑定到{ActionLabel(sameAction.Key)}。");
            }
        }

        return new RadioPanelShortcutAnalysis
        {
            Bindings = list,
            Conflicts = conflicts,
            Issues = issues
        };
    }
}

/// <summary>
/// Builds the read-only V41 radio panel snapshot. It never tunes a radio and
/// never fills a missing frequency with a catalogue guess.
/// </summary>
public static class RadioPanelService
{
    private static readonly RadioUnit[] DisplayedUnits =
    [
        RadioUnit.COM1,
        RadioUnit.COM2
    ];

    public static RadioPanelView Build(RadioPanelRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var now = request.NowUtc;
        var staleAfter = request.StaleAfter > TimeSpan.Zero
            ? request.StaleAfter
            : TimeSpan.FromSeconds(2);
        var radios = request.Radios ?? Array.Empty<RadioState>();
        var issues = new List<string>();
        var devices = new List<RadioPanelDeviceView>();
        var simulatorTransmit = request.SimulatorTransmitRadio;
        var selectedTransmit = request.SelectedTransmitRadio ?? simulatorTransmit;

        if (simulatorTransmit is null)
            issues.Add("模拟器未提供发射电台选择。");
        if (selectedTransmit is null)
            issues.Add("未选择发射电台。");
        else if (selectedTransmit is not (RadioUnit.COM1 or RadioUnit.COM2))
            issues.Add($"发射电台 {selectedTransmit} 不受该面板支持。");

        foreach (var unit in DisplayedUnits)
        {
            var state = radios
                .Where(radio => radio.RadioUnit == unit)
                .OrderByDescending(radio => radio.ObservedAt)
                .FirstOrDefault();
            var isStale = state is not null
                && (now < state.ObservedAt || now - state.ObservedAt > staleAfter);
            var isAvailable = state?.IsAvailable == true && !isStale;

            if (state is null)
                issues.Add($"未取得 {unit} 无线电状态。");
            else if (isStale)
                issues.Add($"{unit} 无线电状态已过期。");
            else if (!state.IsAvailable)
                issues.Add($"{unit} 无线电不可用。");

            var activeText = isStale
                ? "过期"
                : state?.ActiveFrequencyMHz is { } active
                    ? FormatFrequency(active)
                    : "缺测";
            var standbyText = isStale
                ? "过期"
                : state?.StandbyFrequencyMHz is { } standby
                    ? FormatFrequency(standby)
                    : "缺测";
            var isSelected = selectedTransmit == unit;
            var isSimulator = simulatorTransmit == unit;
            devices.Add(new RadioPanelDeviceView
            {
                Unit = unit,
                IsAvailable = isAvailable,
                IsStale = isStale,
                ActiveFrequencyMHz = state?.ActiveFrequencyMHz,
                StandbyFrequencyMHz = state?.StandbyFrequencyMHz,
                IsSelectedForTransmit = isSelected,
                IsSimulatorTransmit = isSimulator,
                ActiveText = activeText,
                StandbyText = standbyText,
                StatusText = state is null
                    ? "未提供"
                    : isStale
                        ? "状态过期"
                        : state.IsAvailable
                            ? "正常"
                            : "不可用",
                TransmitText = BuildTransmitText(isSelected, isSimulator)
            });
        }

        if (selectedTransmit is { } selected
            && selected is RadioUnit.COM1 or RadioUnit.COM2
            && devices.First(device => device.Unit == selected) is { IsAvailable: false })
        {
            issues.Add($"发射电台 {selected} 当前不可用。");
        }

        var shortcuts = RadioPanelShortcutAnalyzer.Analyze(request.ShortcutBindings);
        issues.AddRange(shortcuts.Issues);

        var session = request.Session;
        var contactStatus = RadioPanelContactStatus.NoSession;
        var contactText = "未选择会话。";
        if (session is null)
        {
            contactStatus = RadioPanelContactStatus.NoSession;
        }
        else if (session.PendingHandoffStation is { } pending)
        {
            contactStatus = RadioPanelContactStatus.AwaitingRadioConfirmation;
            contactText = $"等待无线电确认转至 {StationLabel(pending)}。";
        }
        else if (session.ActiveStation == AtcStation.Unknown)
        {
            contactStatus = RadioPanelContactStatus.NoStation;
            contactText = "会话尚未指定当前席位。";
        }
        else
        {
            contactStatus = RadioPanelContactStatus.ContactEstablished;
            contactText = $"当前联系 {StationLabel(session.ActiveStation)}。";
            if (session.ExpectedNextStation is { } next)
                contactText += $" 下一席位 {StationLabel(next)}。";
        }

        if (session is not null && session.HasPendingReadback)
            contactText += " 有待确认的复诵。";

        var sendResultText = string.IsNullOrWhiteSpace(session?.LastControllerResponse)
            ? "暂无发送结果。"
            : $"最近发送结果：{session.LastControllerResponse.Trim()}";

        var observedAt = radios.Count == 0
            ? (DateTimeOffset?)null
            : radios.Max(radio => radio.ObservedAt);

        return new RadioPanelView
        {
            AircraftKey = request.AircraftKey,
            Callsign = session?.Callsign ?? string.Empty,
            HasSession = session is not null,
            ActiveStation = session?.ActiveStation ?? AtcStation.Unknown,
            ExpectedNextStation = session?.ExpectedNextStation,
            PendingHandoffStation = session?.PendingHandoffStation,
            ContactStatus = contactStatus,
            ContactText = contactText,
            HasPendingReadback = session?.HasPendingReadback == true,
            SimulatorTransmitRadio = simulatorTransmit,
            SelectedTransmitRadio = selectedTransmit,
            TransmitSummary =
                $"模拟器发射：{UnitText(simulatorTransmit)}；面板选择：{UnitText(selectedTransmit)}",
            SendResultText = sendResultText,
            RadiosObservedAt = observedAt,
            Devices = devices,
            Shortcuts = shortcuts,
            Issues = issues.Distinct(StringComparer.Ordinal).ToArray()
        };
    }

    private static string BuildTransmitText(bool isSelected, bool isSimulator) =>
        (isSelected, isSimulator) switch
        {
            (true, true) => "面板选择 / 模拟器",
            (true, false) => "面板选择",
            (false, true) => "模拟器选择",
            _ => string.Empty
        };

    private static string FormatFrequency(decimal frequencyMHz) =>
        frequencyMHz.ToString("0.000", CultureInfo.InvariantCulture) + " MHz";

    private static string UnitText(RadioUnit? unit) =>
        unit is { } value ? value.ToString() : "未提供";

    private static string StationLabel(AtcStation station) => station switch
    {
        AtcStation.ClearanceDelivery => "放行",
        AtcStation.Ground => "地面",
        AtcStation.Apron => "机坪",
        AtcStation.Tower => "塔台",
        AtcStation.Departure => "离场",
        AtcStation.Approach => "进近",
        AtcStation.Center => "区域管制",
        _ => "未知"
    };
}
