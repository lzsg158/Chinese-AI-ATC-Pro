# SimConnect 运行组件依赖：许可核实与自动加载方案

更新：2026-12-30

## 结论

- **不得打包** `SimConnect.dll`、`SimConnect_internal.dll` 或 `SimConnect.msi`：
  截至 2026-12-30，未找到微软对 MSFS 2024 SimConnect 客户端 DLL/MSI
  再分发的公开授权确认（DevSupport 多帖询问未获授权答复）。在获得明确
  书面授权前，一律按未授权处理，打包脚本与清单对这三个文件名 fail-closed。
- **普通用户零手动**：Bridge 启动时自动检测并动态加载用户自己 MSFS 2024
  安装目录自带的 `SimConnect_internal.dll`，不需要安装开发 SDK，
  不需要手动寻找或复制 DLL。换机/网吧重启还原后只需解压一体包、
  启动游戏、点一键连接。

## 事实依据

- MSFS 2024 把模拟器加载的 SimConnect DLL 改名为
  `SimConnect_internal.dll`；DevSupport 官方人员答复：它与 SDK 分发的
  `SimConnect.dll` 唯一区别是同进程客户端（如 WASM 模块）的版本号处理，
  不影响外部进程客户端。
  来源：https://devsupport.flightsimulator.com/t/simconnect-dll-is-now-simconnect-internal-dll-in-msfs-2024/13559/3
- SDK 侧文件位置为 `C:\MSFS 2024 SDK\SimConnect SDK\lib\SimConnect.dll`
  （开发者机器兜底来源），无公开独立运行时下载。
- 仓库既有边界：`sdk/IMPORT-NOTES.md` 明示不下载/打包/再分发 SDK 文件。

## 实现（调用链）

1. Host 一键连接（`HostBridgeOneClickConnector`）启动 Bridge 前先跑
   `HostSimConnectRuntimeDetector.Detect()`：运行中游戏进程目录 →
   注册表卸载项 InstallLocation / Steam（含 libraryfolders.vdf 多库）/
   Xbox·Microsoft Store 常见路径 → Bridge 目录 → SDK 根目录（兜底）。
   找不到时不启动 Bridge，直接给合规引导：启动游戏进飞行，或在
   Steam / Xbox 应用对 MSFS 2024 验证/修复；明示不需要手动找 DLL、
   不需要装开发 SDK。
2. Bridge（`sdk/bridge.cpp` + `sdk/simconnect_loader.hpp`）不链接
   `SimConnect.lib`（构建只用官方头文件类型），启动时按同一顺序生成
   候选路径（运行中 `FlightSimulator2024.exe` 目录优先），用
   `LoadLibraryExW`（含游戏目录依赖搜索）加载，并 fail-closed 校验
   全部 14 个所需导出；任一候选不合格自动试下一个，全部失败输出
   `simconnect_runtime_missing` 并退出，Host 显示上述引导。
3. 打包（`tools/package_unified_host_bridge.ps1`、
   `HostUnifiedPackageManifest`）：禁止打包三个 SimConnect 文件名，
   清单把该依赖记为游戏安装自动提供，README 说明零手动。
4. PC-01 一键扫描工具不再暂存复制 DLL，Bridge 自行加载。

## 验证状态与边界

- 离线已验：候选路径顺序/去重/Steam 库解析/检测器来源优先级/
  一键连接缺失拦截（C++ `simconnect_loader_test` + Host.Core 测试）。
- **未实机验证**：在未安装开发 SDK 的 Windows + MSFS 2024 环境一键
  连接成功，仍需 lin 在新机（或卸载 SDK 后）实测：解压一体包 →
  启动游戏进飞行 → 一键连接 → 截图/日志确认识别与遥测。
  在此之前不得宣称无 SDK 环境已通过。
- 若游戏目录 DLL 导出与 SDK 头文件不一致，Bridge 会拒绝加载并报
  `simconnect_runtime_missing`，不会带病运行；届时按日志候选路径排查。
