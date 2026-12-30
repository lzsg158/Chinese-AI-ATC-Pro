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

1. Host 一键连接（`HostBridgeOneClickConnector`）直接启动已校验的
   Bridge。独立的托管文件探测仅供诊断，不能因无法读取游戏进程路径
   或安装位置而阻止原生 Bridge 尝试连接。只有原生连接回执才算成功。
   原生加载失败时给出启动游戏/在 Steam 或 Xbox 验证修复游戏的引导，
   不要求玩家找 DLL 或安装开发 SDK。
2. Bridge（`sdk/bridge.cpp` + `sdk/simconnect_loader.hpp`）不链接
   `SimConnect.lib`（构建只用官方头文件类型），启动时按同一顺序生成
   候选路径（运行中 `FlightSimulator2024.exe` 目录优先），用
   `LoadLibraryExW`（含游戏目录依赖搜索）加载，并 fail-closed 校验
   全部 14 个所需导出；任一候选不合格自动试下一个，全部失败输出
   `simconnect_runtime_missing` 并退出，Host 显示上述引导。
   原有 18 处使用 SDK 默认参数的调用已显式传入相同默认值，
   保证函数指针调用的签名完整；MSVC 构建后使用 `dumpbin /DEPENDENTS`
   拒绝任何静态 SimConnect DLL 依赖。
3. 打包（`tools/package_unified_host_bridge.ps1`、
   `HostUnifiedPackageManifest`）：禁止打包三个 SimConnect 文件名，
   清单把该依赖记为游戏安装自动提供，README 说明零手动。
4. PC-01 一键扫描工具不再暂存复制 DLL，Bridge 自行加载。

## 验证状态与边界

- 离线已验：候选路径顺序/去重/Steam 库解析/检测器来源优先级/
  一键连接失效诊断（C++ `simconnect_loader_test` + Host.Core 测试）。
  本次修正新增原生缺失提示及托管探测不阻断测试，完整 Windows CI 待确认。
- **未实机验证**：在未安装开发 SDK 的 Windows + MSFS 2024 环境一键
  连接成功，仍需在不依赖 SDK 的游戏环境实测（不要求用户卸载现有 SDK）：解压一体包 →
  启动游戏进飞行 → 一键连接 → 截图/日志确认识别与遥测。
  在此之前不得宣称无 SDK 环境已通过。
- 若游戏目录 DLL 导出与 SDK 头文件不一致，Bridge 会拒绝加载并报
  `simconnect_runtime_missing`，不会带病运行；届时按日志候选路径排查。
