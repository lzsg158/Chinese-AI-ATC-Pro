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

    public void SetMode(ReadbackMode mode)
    {
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));

        Mode = mode;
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

    public ReadbackDispatchResult TryDispatch(ReadbackTrigger trigger)
    {
        if (!Enum.IsDefined(trigger))
            throw new ArgumentOutOfRangeException(nameof(trigger));

        if (_pendingInstruction is null)
            return Result(ReadbackDispatchStatus.NoPendingInstruction, "当前没有待复诵指令。");

        if (_hasDispatched)
            return Result(ReadbackDispatchStatus.AlreadyDispatched, "本条指令已经触发复诵，防止重复发送。");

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

        _hasDispatched = true;
        return new ReadbackDispatchResult
        {
            InstructionId = _pendingInstruction.Id,
            Mode = Mode,
            Trigger = trigger,
            Status = ReadbackDispatchStatus.ReadyToSpeak,
            Text = BuildReadbackText(_pendingInstruction),
            Message = "复诵文本已生成，可交由语音输出模块播报。"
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
            Message = message
        };

    private string ModeMessage() => Mode switch
    {
        ReadbackMode.ManualClick => "当前为手动点击复诵，请点击复诵按钮。",
        ReadbackMode.PushToTalk => "当前为按键复诵，请按下已配置的复诵键。",
        _ => "当前为自动复诵模式。"
    };

    private static string BuildReadbackText(ReadbackInstruction instruction)
    {
        var parts = new List<string> { instruction.Callsign.Trim() };

        if (!string.IsNullOrWhiteSpace(instruction.Runway))
            parts.Add(FormatRunway(instruction.Runway));

        if (instruction.AltitudeFeet is not null)
            parts.Add($"保持高度{instruction.AltitudeFeet.Value.ToString("N0", CultureInfo.InvariantCulture)}英尺");

        if (instruction.HeadingDegrees is not null)
            parts.Add($"航向{instruction.HeadingDegrees.Value:000}度");

        if (instruction.SpeedKnots is not null)
            parts.Add($"速度{instruction.SpeedKnots.Value}节");

        return string.Join("，", parts) + "。";
    }

    private static string FormatRunway(string runway)
    {
        var value = runway.Trim().ToUpperInvariant();
        if (value.Length > 1)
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

        return $"跑道{value}号";
    }
}
