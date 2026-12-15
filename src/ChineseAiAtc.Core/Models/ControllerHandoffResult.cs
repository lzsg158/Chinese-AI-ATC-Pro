namespace ChineseAiAtc.Core.Models;

public sealed record ControllerHandoffResult
{
    public ControllerHandoffStatus Status { get; init; }
    public AtcStation ActiveStation { get; init; }
    public AtcStation? ExpectedNextStation { get; init; }
    public AtcStation? PendingStation { get; init; }
    public decimal? TargetFrequencyMHz { get; init; }
    public RadioUnit? RadioUnit { get; init; }
    public string Message { get; init; } = string.Empty;

    public bool IsAccepted =>
        Status is ControllerHandoffStatus.PendingRadioVerification
            or ControllerHandoffStatus.Completed;
}
