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

/// <summary>Authentication style accepted by the selected Doubao TTS endpoint.</summary>
public enum DoubaoTtsAuthMode { ApiKey, AppKeyAndAccessKey }

/// <summary>Non-secret Doubao TTS configuration. Secret values are never stored here:
/// only environment-variable names that a future adapter may read at call time.</summary>
public sealed record DoubaoTtsSettings
{
    public const string DefaultEndpoint = "wss://openspeech.bytedance.com/api/v3/tts/bidirection";
    public const string DefaultApiKeyEnvironmentVariable = "DOUBAO_TTS_API_KEY";
    public const string DefaultAppKeyEnvironmentVariable = "DOUBAO_TTS_APP_KEY";
    public const string DefaultAccessKeyEnvironmentVariable = "DOUBAO_TTS_ACCESS_KEY";

    public string Endpoint { get; init; } = DefaultEndpoint;
    public string ResourceId { get; init; } = string.Empty;
    public DoubaoTtsAuthMode AuthMode { get; init; } = DoubaoTtsAuthMode.ApiKey;
    public string ApiKeyEnvironmentVariable { get; init; } = DefaultApiKeyEnvironmentVariable;
    public string AppKeyEnvironmentVariable { get; init; } = string.Empty;
    public string AccessKeyEnvironmentVariable { get; init; } = string.Empty;

    /// <summary>Operator-supplied allowlist of authorized voice IDs. The Core only
    /// validates and persists this list; it never claims provider-side authorization.</summary>
    public string[] AuthorizedVoiceTypes { get; init; } = Array.Empty<string>();

    /// <summary>Optional per-seat and per-role voice assignments. Each entry selects one
    /// operator-allowlisted voice plus local volume/speed/style settings. This is local
    /// configuration only and does not prove provider authorization or playback support.</summary>
    public TtsVoiceAssignment[] VoiceAssignments { get; init; } = Array.Empty<TtsVoiceAssignment>();
}

/// <summary>One local TTS voice assignment. AtcController entries must name a controller
/// seat; all other roles must leave Station as Unknown.</summary>
public sealed record TtsVoiceAssignment
{
    public AudioRole Role { get; init; }
    public AtcStation Station { get; init; } = AtcStation.Unknown;
    public string VoiceType { get; init; } = string.Empty;
    public int Volume { get; init; } = 80;
    public double Speed { get; init; } = 1.0;
    public string? Style { get; init; }
}

/// <summary>Snapshot of local TTS readiness. Cloud availability, voice authorization and
/// quota are deliberately reported as unverified/unknown until a real provider adapter
/// query succeeds; local configuration never turns those into a success.</summary>
public sealed record DoubaoTtsServiceStatus
{
    public bool IsLocallyValid { get; init; }
    public bool CredentialsPresent { get; init; }
    public string ResourceId { get; init; } = string.Empty;
    public int AuthorizedVoiceCount { get; init; }
    public int AssignmentCount { get; init; }
    public string ModelAvailability { get; init; } = "未验证";
    public string VoiceAvailability { get; init; } = "未验证";
    public string QuotaStatus { get; init; } = "未知";
    public string Message { get; init; } = string.Empty;
}

public sealed record DoubaoTtsSettingsLoadResult
{
    public bool IsLoaded { get; init; }
    public DoubaoTtsSettings? Settings { get; init; }
    public string Message { get; init; } = string.Empty;
}

public sealed record DoubaoTtsSettingsSaveResult
{
    public bool IsSaved { get; init; }
    public string Message { get; init; } = string.Empty;
}
