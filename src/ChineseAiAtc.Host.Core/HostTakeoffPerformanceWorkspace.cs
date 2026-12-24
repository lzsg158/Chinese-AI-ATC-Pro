using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public sealed record TakeoffPerformanceWorkspaceSnapshot(
    bool HasProfile,
    bool IsProfileValid,
    bool IsAttemptActive,
    TakeoffPerformanceValidation? Validation,
    IReadOnlyList<TakeoffCalloutEvent> Events,
    string Status);

/// <summary>
/// Host-local, per-window wrapper for MOD-22. Performance values come only from explicit
/// pilot input; telemetry is supplied by the caller, never read from MSFS/COM, and events are
/// text-only. A new window or ClearFlight starts without any previous-flight performance data.
/// </summary>
public sealed class HostTakeoffPerformanceWorkspace
{
    private readonly AtcPhraseologyLanguage _language;
    private readonly List<TakeoffCalloutEvent> _events = [];
    private TakeoffCalloutEngine? _engine;
    private TakeoffPerformanceProfile? _profile;
    private TakeoffPerformanceValidation? _validation;
    private string _status = "尚未应用飞行员输入的性能数据。";

    public HostTakeoffPerformanceWorkspace(AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese)
    {
        if (!Enum.IsDefined(language))
            throw new ArgumentOutOfRangeException(nameof(language));
        _language = language;
    }

    public TakeoffPerformanceValidation ApplyProfile(TakeoffPerformanceProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var validation = TakeoffPerformanceValidator.Validate(profile);
        _validation = validation;
        _events.Clear();
        if (!validation.IsValid)
        {
            _profile = null;
            _engine = null;
            _status = "性能数据未应用：" + string.Join("；", validation.Issues);
            return validation;
        }

        _profile = profile;
        _engine = new TakeoffCalloutEngine(profile, _language);
        _status = profile.V1 is null || profile.Vr is null || profile.V2 is null
            ? "已应用飞行员输入：未填写的 V1/VR/V2 相应播报将跳过。"
            : "已应用飞行员输入的性能数据；请开始起飞尝试。";
        return validation;
    }

    public bool BeginTakeoffAttempt()
    {
        if (_engine is null)
        {
            _status = "请先应用有效的飞行员性能数据。";
            return false;
        }

        _engine.BeginTakeoffAttempt();
        _events.Clear();
        _status = "已开始起飞尝试。";
        return true;
    }

    public void AbortTakeoff()
    {
        if (_engine is null)
        {
            _status = "请先应用有效的飞行员性能数据。";
            return;
        }

        _engine.AbortTakeoff();
        _events.Clear();
        _status = "已中止起飞并清除当前尝试；未沿用旧尝试状态。";
    }

    public IReadOnlyList<TakeoffCalloutEvent> ProcessTelemetry(TakeoffTelemetrySnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (_engine is null)
        {
            _status = "请先应用有效的飞行员性能数据。";
            return Array.Empty<TakeoffCalloutEvent>();
        }
        if (!_engine.IsAttemptActive)
        {
            _status = "请先开始起飞尝试。";
            return Array.Empty<TakeoffCalloutEvent>();
        }

        var produced = _engine.Process(snapshot);
        _events.AddRange(produced);
        _status = produced.Count == 0
            ? "本次遥测未产生新的播报。"
            : $"已生成 {produced.Count} 条文字播报。";
        return produced;
    }

    public void ClearFlight()
    {
        _profile = null;
        _validation = null;
        _engine = null;
        _events.Clear();
        _status = "已结束本次航班并清除性能数据；下一航班必须重新输入。";
    }

    public TakeoffPerformanceWorkspaceSnapshot Snapshot() => new(
        _profile is not null,
        _validation?.IsValid == true,
        _engine?.IsAttemptActive == true,
        _validation,
        _events.ToArray(),
        _status);
}
