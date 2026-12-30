# 自动更新

- 默认更新源：`https://github.com/lzsg158/Chinese-AI-ATC-Pro/releases/latest/download/update-feed.json`
  （环境变量 `CHINESE_AI_ATC_UPDATE_FEED_URL` 可覆盖，设为 `none` 关闭）。
- 启动自动检查；发现严格更新的版本才弹窗，用户点“是”才一键更新，
  绝不静默下载/安装。
- 一键更新：HTTPS 下载一体包 ZIP → SHA-256 与清单核对 → 防越界解压 →
  核对必需文件 → 关闭软件后脚本覆盖替换（不删除额外文件，用户数据与
  LocalAppData 数据保留）→ 自动重启。任一步失败不触碰当前版本。
- 发布流程：CI 打包脚本 `tools/package_unified_host_bridge.ps1 -Version X.Y.Z`
  生成 ZIP 与 `update-feed.json`；把两者传到 GitHub Release `vX.Y.Z` 即可，
  下次启动旧版自动提示。版本号须递增（程序集版本随打包参数写入）。
- 未实机验证：真实下载替换重启须在 Windows 上验（PC 验证）。
