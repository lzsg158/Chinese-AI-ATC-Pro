namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 每用户可写路径（移植 StormATC MIT AppStoragePaths，应用名可配）：
/// 用户数据放 LocalApplicationData，提示与数据放在安装目录旁。
/// </summary>
public sealed class AppStoragePaths
{
    public AppStoragePaths(string applicationName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationName);
        ProductName = applicationName;
        ApplicationDataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            applicationName);
        var contentRoot = Path.GetDirectoryName(Environment.ProcessPath)
                          ?? AppContext.BaseDirectory;
        PromptDirectory = Path.Combine(contentRoot, "prompts");
        DataDirectory = Path.Combine(contentRoot, "data");
    }

    public AppStoragePaths(string applicationDataDirectory, string contentRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationDataDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentRoot);
        ProductName = string.Empty;
        ApplicationDataDirectory = applicationDataDirectory;
        PromptDirectory = Path.Combine(contentRoot, "prompts");
        DataDirectory = Path.Combine(contentRoot, "data");
    }

    public string ProductName { get; }
    public string ApplicationDataDirectory { get; }
    public string DatabasePath => Path.Combine(ApplicationDataDirectory, "history.db");
    public string LogDirectory => Path.Combine(ApplicationDataDirectory, "logs");
    public string FlightPlanCacheDirectory => Path.Combine(ApplicationDataDirectory, "flightplans");
    public string PromptDirectory { get; }
    public string DataDirectory { get; }
}
