namespace ChineseAiAtc.Core.Models;

/// <summary>Read-only aircraft identity from current Bridge telemetry. This is
/// a title/identity observation, never add-on classification or capability evidence.</summary>
public sealed record BridgeAircraftIdentity
{
    public string? Title { get; init; }
    public bool IsAvailable => Title is not null;
    public string Message { get; init; } = "机模标题未识别。";
}
