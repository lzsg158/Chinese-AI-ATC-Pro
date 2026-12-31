using System.Globalization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Applies the configured automatic, click or push-to-talk readback trigger.
/// It creates a single deterministic text payload per pending instruction. Audio playback
/// belongs to the later voice pipeline and is deliberately not claimed by this service.
/// </summary>
internal sealed class ReadbackDispatchCoordinator
{
    private ReadbackInstruction? _pendingInstruction;
    private bool _hasDispatched;

    public ReadbackMode Mode { get; private set; } = ReadbackMode.Automatic;
    public AtcPhraseologyLanguage Language { get; private set; } = AtcPhraseologyLanguage.Chinese;

    public void SetMode(ReadbackMode mode)
    {
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));

        Mode = mode;
    }

    public void SetLanguage(AtcPhraseologyLanguage language)
    {
        if (!Enum.IsDefined(language))
            throw new ArgumentOutOfRangeException(nameof(language));

        Language = language;
    }

    public ReadbackDispatchResult SetPendingInstruction(ReadbackInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        if (string.IsNullOrWhiteSpace(instruction.Callsign))
            throw new ArgumentException("A callsign is required to create a readback.", nameof(instruction));

        _pendingInstruction = instruction;
        _hasDispatched = false;

        // Automatic mode dispatches immediately. Manual modes return AwaitingManualAction.
        return TryDispatch(ReadbackTrigger.Automatic);
    }

    public ReadbackDispatchResult TryDispatch(ReadbackTrigger trigger, bool authorizedSpeech = false)
    {
        if (!Enum.IsDefined(trigger))
            throw new ArgumentOutOfRangeException(nameof(trigger));

        if (_pendingInstruction is null)
            return Result(
                ReadbackDispatchStatus.NoPendingInstruction,
                Language == AtcPhraseologyLanguage.English
                    ? "No readback instruction is pending."
                    : "当前没有待复诵指令。");

        if (_pendingInstruction.ClearanceApprovalId is not null && !authorizedSpeech)
            return Result(ReadbackDispatchStatus.AwaitingManualAction,
                "许可已授权，等待飞行员文字复诵；本阶段不生成复诵播报。");

        if (_hasDispatched)
            return Result(
                ReadbackDispatchStatus.AlreadyDispatched,
                Language == AtcPhraseologyLanguage.English
                    ? "This instruction has already been dispatched; duplicate dispatch is blocked."
                    : "本条指令已经触发复诵，防止重复发送。");

        if (trigger == ReadbackTrigger.Automatic && Mode != ReadbackMode.Automatic)
            return Result(ReadbackDispatchStatus.AwaitingManualAction, ModeMessage());

        var expectedTrigger = Mode switch
        {
            ReadbackMode.Automatic => ReadbackTrigger.Automatic,
            ReadbackMode.ManualClick => ReadbackTrigger.ManualClick,
            ReadbackMode.PushToTalk => ReadbackTrigger.PushToTalk,
            _ => throw new InvalidOperationException("Unsupported readback mode.")
        };

        if (trigger != expectedTrigger)
            return Result(ReadbackDispatchStatus.WrongTrigger, ModeMessage());

        var text = BuildReadbackText(_pendingInstruction, Language);
        // Validate the exact generated protected fields before dispatch; never
        // consume the instruction until a pilot/device completion is verified.
        if (_pendingInstruction.ClearanceApprovalId is not null
            && new ReadbackVerifier().Verify(_pendingInstruction, text).Status != ReadbackStatus.Correct)
            return Result(ReadbackDispatchStatus.AwaitingManualAction, "授权复诵字段无法安全生成，请文字复诵。");
        _hasDispatched = true;
        return new ReadbackDispatchResult
        {
            InstructionId = _pendingInstruction.Id,
            Mode = Mode,
            Trigger = trigger,
            Status = ReadbackDispatchStatus.ReadyToSpeak,
            Language = Language,
            Text = text,
            Message = Language == AtcPhraseologyLanguage.English
                ? "Readback text has been generated for the speech output module."
                : "复诵文本已生成，可交由语音输出模块播报。"
        };
    }

    public void ClearPendingInstruction(string instructionId)
    {
        if (_pendingInstruction?.Id != instructionId)
            return;

        _pendingInstruction = null;
        _hasDispatched = false;
    }

    private ReadbackDispatchResult Result(ReadbackDispatchStatus status, string message) =>
        new()
        {
            InstructionId = _pendingInstruction?.Id,
            Mode = Mode,
            Status = status,
            Language = Language,
            Message = message
        };

    private string ModeMessage() => (Language, Mode) switch
    {
        (AtcPhraseologyLanguage.English, ReadbackMode.ManualClick) =>
            "Manual-click readback is selected; click the readback button.",
        (AtcPhraseologyLanguage.English, ReadbackMode.PushToTalk) =>
            "Push-to-talk readback is selected; press the configured readback key.",
        (AtcPhraseologyLanguage.English, _) => "Automatic readback mode is active.",
        (_, ReadbackMode.ManualClick) => "当前为手动点击复诵，请点击复诵按钮。",
        (_, ReadbackMode.PushToTalk) => "当前为按键复诵，请按下已配置的复诵键。",
        _ => "当前为自动复诵模式。"
    };

    private static string BuildReadbackText(
        ReadbackInstruction instruction, AtcPhraseologyLanguage language)
    {
        var english = language == AtcPhraseologyLanguage.English;
        var parts = new List<string> { instruction.Callsign.Trim() };
        if (instruction.ClearanceApprovalId is not null)
        {
            if (instruction.ClearanceScenario != AtcPhraseologyScenario.CenterInstruction
                && ClearanceReadbackFields.TypeName(instruction.ClearanceScenario) is { } type)
                parts.Add(type);
            if (instruction.Destination is { } destination) parts.Add("目的地" + destination);
            if (instruction.DepartureRoute is { } departure) parts.Add("经由" + departure);
            if (instruction.Squawk is { } squawk) parts.Add("应答机" + squawk);
            if (instruction.TaxiRoute is { } route) parts.Add("滑行道" + route);
            if (instruction.HoldShortPoint is { } hold) parts.Add("等待点" + hold);
        }

        if (!string.IsNullOrWhiteSpace(instruction.Runway))
            parts.Add(FormatRunway(instruction.Runway, language));

        if (instruction.AltitudeFeet is not null)
            parts.Add(english
                ? $"maintain {instruction.AltitudeFeet.Value.ToString("0", CultureInfo.InvariantCulture)} feet"
                : $"{(instruction.ClearanceScenario == AtcPhraseologyScenario.CenterInstruction ? "下降至" : "保持高度")}{instruction.AltitudeFeet.Value.ToString("0", CultureInfo.InvariantCulture)}英尺");

        if (instruction.HeadingDegrees is not null)
            parts.Add(english
                ? $"heading {instruction.HeadingDegrees.Value:000}"
                : $"航向{instruction.HeadingDegrees.Value:000}度");

        if (instruction.SpeedKnots is not null)
            parts.Add(english
                ? $"speed {instruction.SpeedKnots.Value} knots"
                : $"速度{instruction.SpeedKnots.Value}节");

        return string.Join(english ? ", " : "，", parts) + (english ? "." : "。");
    }

    private static string FormatRunway(string runway, AtcPhraseologyLanguage language)
    {
        var value = runway.Trim().ToUpperInvariant();
        if (value.Length > 1)
        {
            if (language == AtcPhraseologyLanguage.English)
            {
                var suffix = value[^1] switch
                {
                    'L' => " left",
                    'R' => " right",
                    'C' => " center",
                    _ => string.Empty
                };

                if (suffix.Length > 0)
                    return $"runway {value[..^1]}{suffix}";
            }
            else
            {
                var suffix = value[^1] switch
                {
                    'L' => "左",
                    'R' => "右",
                    'C' => "中",
                    _ => string.Empty
                };

                if (suffix.Length > 0)
                    return $"跑道{value[..^1]}{suffix}";
            }
        }

        return language == AtcPhraseologyLanguage.English
            ? $"runway {value}"
            : $"跑道{value}号";
    }
}
