# 自动更新

- 默认更新源：`https://github.com/lzsg158/Chinese-AI-ATC-Pro/releases/latest/download/update-feed.json`
  （环境变量 `CHINESE_AI_ATC_UPDATE_FEED_URL` 可覆盖，设为 `none` 关闭）。
- 启动自动检查；发现严格更新的版本才弹窗，用户点“是”才一键更新，绝不静默下载安装。
- 下载 HTTPS ZIP、核对清单 SHA-256、限制下载和解压大小、拒绝越界和重复路径、核对包内版本及每个文件 SHA-256。
- 更新时主窗口与日志显示阶段（校验/解压/核对/准备）和下载进度：百分比、已下载/总长、实时速度（约 200ms 刷新一次，日志每秒一条）；总长未知时只显示已下载量与速度。
- 关闭 Host 等其自有 Bridge 正常退出；预先备份全部待覆盖文件，逐项复制核验，失败回滚已触及文件，不删除非包内用户文件，不碰 LocalAppData（网吧模式仍按原退出策略清理）。回滚失败保留备份并记录 %LOCALAPPDATA%/ChineseAiAtcPro/update.log，不启动不完整程序。
- Acceptance CI 发布规则：仅 main；版本号 `0.1.<GITHUB_RUN_NUMBER>` 同时写入 Host 程序集、ZIP 和清单；Linux、Windows（含临时目录的成功升级和注入失败回滚脚本测试）及打包验证都通过后，release 作业核验提交号、文件哈希和版本一致才创建 draft、回读验证两项资产并公布 latest。过期 main 构建不得发布，不覆盖已发布版本，不创建开发分支。
- 发布物为同版本 ZIP 和 update-feed.json；保留原 Actions 统一包下载入口。发布标签是版本标签，不是分支。
- 首次从旧 0.1.0 升级仍使用旧客户端的更新器，旧更新器无本次回滚保护；如需确保使用新保护，先使用新版完整包。须在 Windows 真机检查旧版提示、下载、退出重启、版本、设置、连接和机场识别。CI 临时目录测试不等于实机验收。PC-17 仍待验收。

CI #157：Linux 及发布包验证通过；Windows Host.Core 674/675，正常覆盖测试未达到新版本状态，发布被跳过。改为明确的 .NET 文件操作，检查安装目录内的路径，保留真实回滚检查，并在 Windows 前置专项测试输出失败行、异常与已覆盖文件数量，注入失败必须命中预期原因。等待后续 CI，不记实机验收。

CI #158 前置专项日志确认真实原因：Windows PowerShell 环境没有 Get-FileHash，覆盖后校验命令失败，触发回滚；将复制校验改为 .NET SHA256 流式计算，不依赖 PowerShell Utility 模块。保留完整测试和注入故障检查，不降低发布标准。
