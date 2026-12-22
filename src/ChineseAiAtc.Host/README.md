# Chinese AI ATC Pro — Windows Host 开发预览

这是 Windows Host 的早期 WPF 开发预览，不是最终产品界面，也不构成 MSFS 2024 实机验收。

当前包含：

- 多航空器会话工作区 `HostSessionWorkspace`。
- 手动添加离线航空器会话。
- 通过稳定航空器键或唯一呼号发送通话。
- 显示会话摘要、最近管制回复和路由拒绝原因；在所选会话详情中显示事件历史持久化状态、错误码和通话语言。
- 可切换全局通话语言：中文（默认）或 English。切换会更新当前所有会话，并用于之后由手动、Bridge 本机呼号和交通目标创建的会话；只影响后续确定性管制回复、复诵文本和纠错文本，已记录历史不改写。
- 本地通话历史：新会话默认追加到 `%LOCALAPPDATA%\ChineseAiAtcPro\history`；可在“通话历史...”窗口按会话、呼号、内容关键词和管制席位查询通话，在复诵页按所选会话查看复诵事件，并导出所选会话的完整 JSONL 事件日志。
- 覆盖面板：读取本机 `data/frequency-plan.json`、`airport-catalog.json` 和 `msfs-airport-mapping.json`，显示频率计划覆盖（270/270 机场、1620 个逻辑席位、1350 个机场通信组、1350/1350 标准席位、1617 个有效频率、267 ACC、2964 条路线、校验问题）和机场设施映射覆盖（0/270 已核验、270 待处理、未解决机场与几何计数）。该面板不连接 MSFS，也不代表电脑验证通过；频率计划与 MSFS 绑定是两层数据。
- 分角色音频设置：可在“音频设置...”窗口查看和编辑 ATC、副驾驶、机长、乘务长、客舱、系统警报、ATIS、试听八个角色的默认、中文和 English Voice ID、音量、语速、风格和逻辑输出通道，并保存到 `%LOCALAPPDATA%\ChineseAiAtcPro\audio-settings.json` 或恢复默认。语音服务未接入，不能试听；Voice ID 不验证供应商授权。
- 从完整 Bridge 交通快照手动选择交通目标、指定初始席位并建立交通会话；完整快照缺席或 Bridge 进程/飞行变化时清理。
- 实验性本机 Bridge 接入：选择本机 `YunjiSimConnect.exe` 和初始席位后，Host 启动 Bridge 监督器，读取遥测中可选的本机呼号与进程内 `flightSequence`，自动创建、替换或清理稳定键为 `sim:user` 的会话。

当前不包含：

- 自动为所有交通目标建立 ATC 会话。当前只能由操作员从完整交通快照中选择目标并指定初始席位后建立；未实现自动准入策略或席位推断。
- 从呼号推导本机初始管制席位；当前由连接面板手动选择。
- 跨 Bridge 进程的持久飞行身份或会话恢复。进程重启时 Host 会清理并重建会话；同一进程内通过 `flightSequence` 隔离本机飞行/机型变化。
- 用遥测持续更新会话高度、位置、阶段、复诵、转频和许可状态。
- 实际 TTS/音频播放器、Global Audio Manager Host 播放接入、复诵播报的 Host 触发/完成/失败/取消操作及自动播报联动。Core 已支持播报状态事件、共享音频队列、按逻辑输出通道的活动播报、同通道停止确认式抢占、手动暂停/恢复、内存终态历史和分角色音频配置，Host 已提供配置窗口与本地保存，但仍只读取已产生的历史事件，尚未发起播报。
- 历史记录的保留/清理策略、静态加密、云备份和历史会话恢复。当前只做本地追加、查询和导出，不提供界面级日期范围筛选。
- 完整英文界面、Core 状态/诊断文本和无线电交接提示的英文覆盖、AI 对话候选、语音播放或实时模拟器验证。当前英文模式只覆盖确定性管制回复和复诵/纠错文本。
- 完整的最终主界面、账号、语音、地图、诊断和安装程序集成。

## 本地运行

需要 Windows 和 .NET 8 SDK：

```powershell
dotnet run --project src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj --configuration Release
```

启动后可手动添加离线航空器会话，再发送通话。两个会话使用同一呼号时，“按呼号发送”会返回歧义并列出匹配的稳定键，不会修改任何会话；“按航空器键发送”是权威路由。已知中文/英文/ICAO 航司呼号别名（同一航司同一航班）会在路由时按同一呼号匹配。

本机 Bridge 接入需要 Windows、官方 SDK 构建的 `YunjiSimConnect.exe` 以及正在运行的有效 MSFS 2024 会话。选择可执行文件、设置“本机初始席位”后点击“连接”。Host 会加载随程序发布的机场目录和映射账本，并显示 Bridge/遥测状态。Bridge 断开或进程变化时会移除自动创建的本机会话。

交通目标会话入口位于“Bridge 交通目标（完整快照）”：只有完整交通快照中的目标可选，操作员还需选择初始管制席位后点击“建立会话”。会话键由 Bridge 进程实例与 `trafficToken` 组成（`sim:traffic:{processInstance}:{token}`）；同呼号不同 token 会建立独立会话，按呼号发送时由会话管理器返回歧义。完整交通快照缺少目标时会移除对应会话；不完整或过期快照不会推断缺席。飞行或机型变化时可观察 telemetry `flightSequence` 时，Host 会清理交通会话；进程变化、SimConnect 断开和窗口关闭也会清理。

自动会话使用遥测中可选的本机呼号和 `flightSequence`：同一 `flightSequence` 下呼号变化或同呼号持续都不会破坏本机身份；`flightSequence` 变化会移除旧会话并在新呼号到达后创建新会话，即使呼号相同也不会沿用旧历史。Bridge 进程变化时 Host 会清理自动会话。跨 Bridge 进程的恢复尚未实现，仍需在 Windows/MSFS 2024 中验证飞行事件和 `flightSequence` 的实际时序。

“音频设置...”窗口只编辑 Host 本机配置，不会合成或播放语音；语音服务接入前，Voice ID 只是用户输入的字符串，不验证授权或可用性。

“通话历史...”窗口只读取本地已持久化事件。打开时默认显示最近至多 500 条通话；可按呼号、内容关键词和管制席位进一步筛选。复诵记录按上方所选会话加载。导出会重新校验完整会话并写出 JSONL，写入临时文件后再替换目标；“全部会话”时导出按钮禁用。导出目标不能位于本地通话历史目录内，以免覆盖活动日志或在该目录制造无法识别的 `.jsonl` 文件。历史目录初始化失败时 Host 以内存模式继续启动并在日志中说明，会话详情会显示存储降级及错误码；持久化失败不会中断 ATC 处理。

## 验证

```powershell
dotnet test tests/ChineseAiAtc.Host.Core.Tests/ChineseAiAtc.Host.Core.Tests.csproj --configuration Release
```

Windows Host 项目也会在 CircleCI Windows Acceptance 中构建。WPF 窗口运行行为尚待 Windows 桌面人工验证。产品完成状态与验收边界以 [HANDOFF.md](../../docs/HANDOFF.md) 为准。
