namespace ChineseAiAtc.Core.Models;

/// <summary>摇杆/HOTAS 设备（移植 StormATC MIT JoystickDevice 值对象）。</summary>
public sealed record JoystickDevice(int Id, string Name, int ButtonCount)
{
    public string DisplayName => $"{Name} ({ButtonCount} buttons)";
}

/// <summary>一个物理按键的 PTT 绑定（ButtonIndex 为 0 起，ButtonNumber 供显示）。</summary>
public sealed record JoystickButtonBinding(int DeviceId, string DeviceName, int ButtonIndex)
{
    public int ButtonNumber => ButtonIndex + 1;
    public string DisplayName => $"{DeviceName} · Button {ButtonNumber}";
}

/// <summary>按住说话按钮状态迁移。</summary>
public enum JoystickPushToTalkTransition
{
    None = 0,
    Pressed,
    Released
}
