using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>Identity and intent from the registered session, never from a review file.</summary>
public sealed record HostClearanceInstructionContext(
    string AircraftKey, string SessionId, string Callsign, AtcStation Station,
    FlightPhase Phase, long? ActivePlanVersion, AtcIntent Intent);

/// <summary>
/// Candidate from a trusted controller instruction producer. It is not an approval.
/// Bind it to the exact context instance supplied for this attempt.
/// </summary>
public sealed record HostClearanceInstructionCandidate(
    HostClearanceInstructionContext Context,
    string AirportId,
    AtcPhraseologyClearanceContext Fields,
    RealAtcRouteResolution? RouteResolution = null,
    int? CurrentSegmentIndex = null);

/// <summary>
/// In-process trusted source of current airport, route and instruction fields.
/// Must return an already captured snapshot promptly; no pilot reports, AI guesses,
/// file-preview evidence, blocking network I/O or inferred clearance values.
/// </summary>
public interface IHostClearanceInstructionSource
{
    HostClearanceInstructionCandidate? GetCandidate(HostClearanceInstructionContext context);
}

/// <summary>
/// Explicit composition of independent instruction, evidence and controller approval
/// dependencies. The desktop default does not install a synthetic runtime.
/// </summary>
public sealed class HostOperationalClearanceRuntime
{
    public HostOperationalClearanceRuntime(
        IHostClearanceInstructionSource instructions,
        IOperationalClearanceEvidenceProvider evidence,
        IAtcPhraseologyClearanceAuthority authority,
        Func<DateTimeOffset>? utcNow = null)
    {
        Instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));
        Gate = new OperationalClearanceGate(evidence ?? throw new ArgumentNullException(nameof(evidence)));
        Authority = authority ?? throw new ArgumentNullException(nameof(authority));
        UtcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    internal IHostClearanceInstructionSource Instructions { get; }
    internal OperationalClearanceGate Gate { get; }
    internal IAtcPhraseologyClearanceAuthority Authority { get; }
    internal Func<DateTimeOffset> UtcNow { get; }
}

public enum HostClearanceAttemptStatus
{
    NotApplicable,
    RuntimeUnavailable,
    SessionChanged,
    AlreadyAttempted,
    CandidateUnavailable,
    Rejected,
    Generated,
    WrongClearanceStation,
    WrongClearancePhase,
    FlightPlanRequired,
    DepartureClearanceDataUnavailable
}

/// <summary>Text generation only. A generated result is not a playback or device receipt.</summary>
public sealed record HostClearanceAttempt(
    HostClearanceAttemptStatus Status,
    AtcPhraseologyResult? Phraseology = null)
{
    public string Message => Status switch
    {
        HostClearanceAttemptStatus.Generated => "许可话术已授权，等待复诵（未播报）。",
        HostClearanceAttemptStatus.RuntimeUnavailable => "许可运行时不可用，未签发许可。",
        HostClearanceAttemptStatus.SessionChanged => "会话状态已变化或存在待处理指令，未签发新许可。",
        HostClearanceAttemptStatus.AlreadyAttempted => "该申请已处理，未重复签发许可。",
        HostClearanceAttemptStatus.CandidateUnavailable => "缺少可信许可证据，未签发许可。",
        HostClearanceAttemptStatus.WrongClearanceStation => "当前不是放行席，请联系放行席后再申请仪表飞行放行。",
        HostClearanceAttemptStatus.WrongClearancePhase => "只在停机阶段受理本次离场放行申请。",
        HostClearanceAttemptStatus.FlightPlanRequired => "请先在飞行计划中导入或填写计划并确认，再申请放行。",
        HostClearanceAttemptStatus.DepartureClearanceDataUnavailable => "放行申请已识别，但可信航路、初始高度、应答机编码或电台验证数据不足，未签发许可。",
        HostClearanceAttemptStatus.Rejected => "许可审核或授权未通过，未签发许可。",
        _ => ""
    };
}
