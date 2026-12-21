# Chinese AI ATC Pro — Windows Host 开发预览

这是 Windows Host 的早期 WPF 开发预览，不是最终产品界面，也不构成 MSFS 2024 实机验收。

当前包含：

- 多航空器会话工作区 `HostSessionWorkspace`。
- 手动添加离线航空器会话。
- 通过稳定航空器键或唯一呼号发送通话。
- 显示会话摘要、最近管制回复和路由拒绝原因。
- 实验性本机 Bridge 接入：选择本机 `YunjiSimConnect.exe` 和初始席位后，Host 启动 Bridge 监督器，读取遥测中可选的本机呼号，并自动创建或更新稳定键为 `sim:user` 的会话。

当前不包含：

- 从模拟器交通目标自动创建会话。交通目标仍无稳定飞行/航空器身份，不把其对象 ID 当作跨代稳定会话键。
- 从呼号推导本机初始管制席位；当前由连接面板手动选择。
- 基于独立的飞行标识在重新加载同一呼号时隔离会话。
- 用遥测持续更新会话高度、位置、阶段、复诵、转频和许可状态。
- 完整的最终主界面、账号、语音、地图、诊断和安装程序集成。

## 本地运行

需要 Windows 和 .NET 8 SDK：

```powershell
dotnet run --project src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj --configuration Release
```

启动后可手动添加离线航空器会话，再发送通话。两个会话使用同一呼号时，“按呼号发送”会返回歧义并列出匹配的稳定键，不会修改任何会话；“按航空器键发送”是权威路由。

本机 Bridge 接入需要 Windows、官方 SDK 构建的 `YunjiSimConnect.exe` 以及正在运行的有效 MSFS 2024 会话。选择可执行文件、设置“本机初始席位”后点击“连接”。Host 会加载随程序发布的机场目录和映射账本，并显示 Bridge/遥测状态。Bridge 断开或进程变化时会移除自动创建的本机会话。

自动会话只使用遥测中可选的本机呼号：呼号变化会移除旧会话并创建新会话；同一 Bridge 进程内的同一呼号不会重置已有历史。当前没有独立飞行 ID，因此重新加载同一呼号时仍可能沿用旧会话，这一限制必须在完整 Host 验收前解决。

## 验证

```powershell
dotnet test tests/ChineseAiAtc.Host.Core.Tests/ChineseAiAtc.Host.Core.Tests.csproj --configuration Release
```

Windows Host 项目也会在 CircleCI Windows Acceptance 中构建。WPF 窗口运行行为尚待 Windows 桌面人工验证。产品完成状态与验收边界以 [HANDOFF.md](../../docs/HANDOFF.md) 为准。
