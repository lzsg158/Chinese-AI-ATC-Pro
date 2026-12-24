namespace ChineseAiAtc.Core.Models;

/// <summary>Authentication style accepted by the selected Doubao speech endpoint.</summary>
public enum DoubaoSttAuthMode { ApiKey, AppKeyAndAccessKey }

/// <summary>
/// Non-secret Doubao STT configuration. Secret values are never stored here: only the
/// names of environment variables that a future adapter may read at call time.
/// </summary>
public sealed record DoubaoSttSettings
{
    public const string DefaultEndpoint = "wss://openspeech.bytedance.com/api/v3/sauc/bigmodel_async";
    public const string DefaultApiKeyEnvironmentVariable = "DOUBAO_STT_API_KEY";
    public const string DefaultAppKeyEnvironmentVariable = "DOUBAO_STT_APP_KEY";
    public const string DefaultAccessKeyEnvironmentVariable = "DOUBAO_STT_ACCESS_KEY";

    public string Endpoint { get; init; } = DefaultEndpoint;
    public string ResourceId { get; init; } = string.Empty;
    public DoubaoSttAuthMode AuthMode { get; init; } = DoubaoSttAuthMode.ApiKey;
    public string ApiKeyEnvironmentVariable { get; init; } = DefaultApiKeyEnvironmentVariable;
    public string AppKeyEnvironmentVariable { get; init; } = string.Empty;
    public string AccessKeyEnvironmentVariable { get; init; } = string.Empty;
}

public sealed record DoubaoSttSettingsLoadResult
{
    public bool IsLoaded { get; init; }
    public DoubaoSttSettings? Settings { get; init; }
    public string Message { get; init; } = string.Empty;
}

public sealed record DoubaoSttSettingsSaveResult
{
    public bool IsSaved { get; init; }
    public string Message { get; init; } = string.Empty;
}
