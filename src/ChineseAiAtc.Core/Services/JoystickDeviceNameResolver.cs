namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 将 WinMM 驱动标签解析为控制器 OEM 产品名（移植 StormATC MIT JoystickDeviceNameResolver，
/// 去 Windows 注册表读取，OEM 查询由调用方注入）。
/// </summary>
public static class JoystickDeviceNameResolver
{
    public static string Resolve(
        ushort manufacturerId,
        ushort productId,
        string? winMmRegistryKey,
        string? winMmProductName,
        Func<string, string?>? oemNameLookup)
    {
        var hardwareKey = $"VID_{manufacturerId:X4}&PID_{productId:X4}";
        var oemName = oemNameLookup?.Invoke(hardwareKey);

        if (string.IsNullOrWhiteSpace(oemName)
            && !string.IsNullOrWhiteSpace(winMmRegistryKey)
            && !winMmRegistryKey.Equals("DINPUT.DLL", StringComparison.OrdinalIgnoreCase))
        {
            oemName = oemNameLookup?.Invoke(winMmRegistryKey.Trim());
        }

        if (!string.IsNullOrWhiteSpace(oemName))
            return oemName.Trim();

        if (!string.IsNullOrWhiteSpace(winMmProductName) && !LooksLikeGenericDriverName(winMmProductName))
            return winMmProductName.Trim();

        return $"Game controller ({hardwareKey.Replace('&', ' ')})";
    }

    public static bool LooksLikeGenericDriverName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return true;
        return name.Contains("driver for", StringComparison.OrdinalIgnoreCase)
               || name.Contains("pc joystick", StringComparison.OrdinalIgnoreCase)
               || name.Contains("pc-joystick", StringComparison.OrdinalIgnoreCase)
               || name.Contains("pc-styrespak", StringComparison.OrdinalIgnoreCase)
               || name.Equals("joystick", StringComparison.OrdinalIgnoreCase);
    }
}
