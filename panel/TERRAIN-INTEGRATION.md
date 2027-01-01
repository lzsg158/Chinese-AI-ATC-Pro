# MSFS 2024 terrain profile adapter and independent EFB build workflow

The simulator's official [Profile Cut listener](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/javascript/coherent-listeners/js_listener_profile_cut/) retrieves terrain elevations at geographical coordinates, in metres above mean sea level. The official [CommBus](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/javascript/communication-api/) transmits the request and result. There are no bundled scenery, real-world charts, frequencies, obstacle datasets or proprietary SDK binaries.

The module `coherent-terrain-profile-adapter.mjs` must be loaded by a running MSFS 2024 JavaScript instrument with `/JS/Services/CommBus.js` already included, then started once per instrument lifetime:

```js
import {startSimulatorTerrainProfile} from "./coherent-terrain-profile-adapter.mjs";
const terrain = await startSimulatorTerrainProfile({
  RegisterViewListener, RegisterCommBusListener, Coherent, LatLong
});
// On instrument teardown:
terrain.adapter.stop();
```

The unified ZIP carries integration **source**, not a Community package or a registered instrument. Copying the module beside the desktop app does not load it in MSFS. Instrument packaging/lifecycle and live compatibility are still to be validated. Do not change an existing aircraft instrument to install this module.

The Bridge CLI `--terrain-samples <32 lowercase hex request ID> <lat,lon> ...` requests 1–20 points via a separate read-only SimConnect connection. Result `terrainSamples` carries request ID, source, metres AMSL and ordered values. Missing provider, malformed response or timeout is not terrain evidence. Host queries two batches at the TOD advisory/window and discards all partial data. Actual elevation zero is valid; a missing value is not zero.

The sampling pattern (five NM before to 25 NM after planned TOD, three lanes at five NM spacing) is developer-selected for diagnostics only. It is sparse, depends on OFP geometry, does not include guaranteed continuous terrain/obstacle coverage, and does not establish a safe altitude or grant a descent clearance. The independently reviewed corridor and approved traffic policy remain mandatory. No real-world operational use.

## MSFS 2024 EFB application lifecycle integration

Use a separate EFB app based on the locally installed official SDK's
[EFB Template Sample](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/efb/electronic-flight-bag-api/).
The original module `efb-terrain-lifecycle.mjs` and its TypeScript declaration
`efb-terrain-lifecycle.d.mts` provide the lifecycle hook. Copy those files and
`coherent-terrain-profile-adapter.mjs` into the app's source directory. The
SDK's EFB sample, API and build tools are not distributed by this repository.
Keep the SDK sample unchanged; work in a separate app/project with its own
identity and package name.

Inside the app source, create **one** lifecycle per instrument JS context.
In the app's existing AppView subclass, integrate these methods (preserve the
app's other logic, including its SDK base calls and view rendering):

```ts
import {createEfbTerrainLifecycle} from "./efb-terrain-lifecycle.mjs";
const terrain = createEfbTerrainLifecycle();

// In the existing AppView subclass:
public onOpen(): void {
    super.onOpen();
    void terrain.activate(this);
}
public onResume(): void {
    super.onResume();
    void terrain.activate(this);
}
public onPause(): void {
    terrain.deactivate(this);
    super.onPause();
}
public onClose(): void {
    terrain.deactivate(this);
    super.onClose();
}
```

The lifecycle loads the documented CommBus service if absent and registers the
Profile Cut and CommBus listeners only once. It serves only while an owning
view is active. Pausing, closing or replacing that view invalidates unfinished
queries; resuming uses the same listener, not a duplicate. A partially failed
registration is not retried in the same JS context: reload the app/instrument.
`terrain.status()` exposes idle, starting, listening, paused, unavailable and
disposed; listening only means callbacks were registered, not that elevation
data have been returned. Call `dispose()` only if the whole instrument context
is being permanently torn down. Do not install two responding providers.

Build the separate app with the installed SDK sample's documented npm build
and package its output through the SDK project editor. Keep the app open when
testing. This source hook has been tested with mocked SDK contracts only; the
SDK app build, actual EFB globals and callback availability, package placement,
background behaviour and game response still require Windows/MSFS verification.
It is **not** a prebuilt EFB app, nor does it modify an aircraft or stock EFB.

After entering a flight with a confirmed plan, in Center cruise the Host probes
the terrain service using one point at the live ownship position. Valid response
(including zero elevation) means the game query channel answered; missing/
malformed/timeout response is logged and retried at most once per minute,
successful probes at most once per two minutes. At the existing TOD
advisory/window it switches to the full 21-point diagnostic even if the previous
probe cooldown has not elapsed. Results are only logged for the current fresh
flight/plan/connection and cruise phase. Neither probe nor profile is fed into
the descent approval source.

## 独立 EFB 应用：本机 SDK 构建与安装

本轮新增原创中文应用 `efb-terrain-app.tsx.in` 与
`build-efb-terrain.mjs`。它为安装了 **MSFS 2024 SDK** 的 Windows 电脑
提供自动化工作流，而不是直接修改原厂飞机、原厂 EFB 或 SDK 样板。
Node.js 18.12+、npm、SDK 官方 EFB 样板、SDK Package Tool 及可用游戏安装
是构建前提。没有 SDK 时只能运行离线单元测试，不能生成经 SDK 编译的成品。

在一体化包的 `panel` 目录打开 PowerShell（路径改成你的实际 SDK 和新工作目录）：

```powershell
node .\build-efb-terrain.mjs build "C:\MSFS 2024 SDK" "C:\ATC-Terrain-EFB-Build"
```

脚本会复制本机官方 SDK EFB 样板到**全新**工作目录；仅在复制品中
改成唯一应用标识 `ChineseAiAtcTerrainApp` 和包名
`chinese-ai-atc-terrain-efb`，用原创界面及生命周期模块替换样板主应用，
保留样板的独立注册入口及本机 SDK API 依赖。自动执行 npm 依赖安装、开启
类型检查的 SDK npm build，并通过官方 `fspackagetool.exe` 构建 Copy 资产组。
SDK 样板布局或 API 导入/注册、输出不兼容时会失败并保留诊断，不猜测
SDK 版本，不绕过类型检查。若两种游戏商店版本都装了且要使用 Steam，可
在 build 命令末尾加 `--steam`。

成功时命令输出 `verified-files-not-simulator-tested` 与包路径。关闭
MSFS 后，使用第二条命令安装到实际 MSFS 2024 Community（或 Community2024）
目录，务必使用你本机游戏实际配置的路径：

```powershell
node .\build-efb-terrain.mjs install "C:\ATC-Terrain-EFB-Build\Packages\chinese-ai-atc-terrain-efb" "D:\MSFS2024\Community"
```

如已确认实际 Community 路径并关闭游戏，也可以一条命令完成构建和安装：

```powershell
node .\build-efb-terrain.mjs build-install "C:\MSFS 2024 SDK" "C:\ATC-Terrain-EFB-Build" "D:\MSFS2024\Community"
```

EFB 独立包版本为 0.1.0，与 Host 的 CI 递增版本分别维护。脚本可用 `prepare <SDK目录> <新工作目录>` 只准备项目，或者
`verify <生成包目录>` 单独核对清单。安装前校验包身份、文件命名空间、
layout 完整性和长度、入口地形协议及图标；复制回读 SHA-256，不覆盖
旧同名包，不写 Official、原厂 EFB 或飞机目录。安装已有同名包时先退出游戏，
由用户自行保留/移走旧的独立地形包后重试，脚本不会删除旧包。
SDK Play/Build 则仍需本机安装环境；此处没有运行真实 SDK 及模拟器。

启动游戏进入航班，打开 EFB 的 **Chinese AI ATC 地形** 应用并保持可见。
应用显示监听器注册状态；Host 实际收到地形点才表示查询成功。先用巡航
预检确认游戏数据，再核对 TOD 21 点诊断。关闭/暂停视图后应停止应答。
找不到应用、SDK 接口不可用、返回值缺失或实机结果异常都不能算验证成功。
当前 CI 仅覆盖生成器的合成 SDK 结构、源码契约、发布文件打包及安装校验，
不是 SDK EFB 工程编译或游戏 Community 实测。

官方依据：[SDK EFB 模板](https://docs.flightsimulator.com/msfs2024/retail/samples-tutorials/samples/efb/efb-template-sample/)、
[SDK EFB API](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/efb/electronic-flight-bag-api/)、
[Package Tool](https://docs.flightsimulator.com/msfs2024/retail/sdk-tools/package-tool/package-tool/)。

兼容性补充：生成器识别两种合成回归覆盖的 SDK 资产包命名、独立入口或单一 Container.use 注册、可选 ContentInfo 样板元数据及大小写不敏感的游戏包清单；保留本机 SDK efb_api 自带 dist/bin，不写回 SDK。其他未知资产组、非唯一注册与重名清单仍拒绝。真实 SDK 版本尚需 Windows 构建验收。
