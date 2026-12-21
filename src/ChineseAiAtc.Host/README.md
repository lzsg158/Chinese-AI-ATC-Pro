# Chinese AI ATC Pro — Windows Host 开发预览

这是 Windows Host 的早期 WPF 开发预览，不是最终产品界面，也不代表已连接 MSFS 2024。

当前只包含：

- 多航空器会话工作区 `HostSessionWorkspace`。
- 手动添加离线航空器会话。
- 通过稳定航空器键或唯一呼号发送通话。
- 显示会话摘要、最近管制回复和路由拒绝原因。

当前不包含：

- MSFS 2024 / SimConnect Bridge 连接。
- 从模拟器交通或自机遥测自动创建会话。
- 飞行阶段、复诵、转频和许可审核的完整桌面操作。
- 最终主界面、账号、语音、地图、诊断和安装程序集成。

## 本地运行

需要 Windows 和 .NET 8 SDK：

```powershell
dotnet run --project src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj --configuration Release
```

启动后先添加一个离线航空器会话，再发送通话。两个会话使用同一呼号时，“按呼号发送”会返回歧义并列出匹配的稳定键，不会修改任何会话；“按航空器键发送”是权威路由。

## 验证

```powershell
dotnet test tests/ChineseAiAtc.Host.Core.Tests/ChineseAiAtc.Host.Core.Tests.csproj --configuration Release
```

Windows Host 项目也会在 CircleCI Windows Acceptance 中构建。WPF 窗口运行行为尚待 Windows 桌面人工验证。产品完成状态与验收边界以 [HANDOFF.md](../../docs/HANDOFF.md) 为准。
