using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 按住说话（PTT）物理按键状态机（移植 StormATC IJoystickInputService 的语义：
/// 仅在释放→按下时产生一次 Pressed，松开或设备断开时产生 Released；重新绑定清空当前按压状态）。
/// 去 WinMM 读取与事件，由调用方注入按键变化。
/// </summary>
public sealed class JoystickPushToTalkMonitor
{
    private JoystickButtonBinding? _binding;
    private bool _pressed;
    private bool _enabled;

    public JoystickButtonBinding? CurrentBinding => _binding;
    public bool IsPressed => _pressed;
    public bool IsEnabled => _enabled;

    public void Configure(JoystickButtonBinding? binding, bool enabled)
    {
        _binding = binding;
        _enabled = enabled;
        _pressed = false;
    }

    /// <summary>按键状态变化：返回需要通知的迁移（无变化/未启用/不匹配返回 None）。</summary>
    public JoystickPushToTalkTransition OnButtonState(int deviceId, int buttonIndex, bool pressed)
    {
        if (!_enabled || _binding is null) return JoystickPushToTalkTransition.None;
        if (deviceId != _binding.DeviceId || buttonIndex != _binding.ButtonIndex)
            return JoystickPushToTalkTransition.None;
        if (pressed == _pressed) return JoystickPushToTalkTransition.None;
        _pressed = pressed;
        return pressed
            ? JoystickPushToTalkTransition.Pressed
            : JoystickPushToTalkTransition.Released;
    }

    /// <summary>设备断开时若正按住则强制松开。</summary>
    public JoystickPushToTalkTransition OnDeviceDisconnected(int deviceId)
    {
        if (_binding is null || deviceId != _binding.DeviceId || !_pressed)
            return JoystickPushToTalkTransition.None;
        _pressed = false;
        return JoystickPushToTalkTransition.Released;
    }
}
