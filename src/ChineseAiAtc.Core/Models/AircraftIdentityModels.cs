namespace ChineseAiAtc.Core.Models;

/// <summary>Read-only aircraft identity from current Bridge telemetry. This is
/// a title/identity observation, never add-on classification or capability evidence.</summary>
public sealed record BridgeAircraftIdentity
{
    public string? Title { get; init; }
    public Guid ProcessInstance { get; init; }
    public ulong Generation { get; init; }
    public bool IsAvailable => Title is not null;

    /// <summary>Identity boundary used to invalidate operator declarations when the
    /// aircraft, Bridge process or connection generation changes.</summary>
    public string SourceKey => IsAvailable
        ? $"{ProcessInstance:N}:{Generation}:{Title}"
        : "unavailable";

    public string Message { get; init; } = "机模标题未识别。";
}
