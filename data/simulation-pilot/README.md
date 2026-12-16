# 首批离线模拟航线 · SIM-COV-01 / SIM-FREQ-01

**仅用于 Chinese AI ATC Pro 的离线模拟验证。** 不是实际航路、空域分工、频率表或飞行资料，不加载到模拟器电台，不表示航点或机场设施已经在 MSFS 2024 实测。真实机场名称仅用于关联项目机场候选目录的既有编号。

| 文件 | 起降机场候选 | 依次指定的模拟区调 |
|---|---|---|
| east.json | 北京大兴 CN-APT-0046 → 济南遥墙 CN-APT-0089 | 北京区调 → 天津区调 → 济南区调 |
| west.json | 北京大兴 CN-APT-0046 → 济南遥墙 CN-APT-0089 | 北京区调 → 石家庄区调 → 济南区调 |
| return.json | 济南遥墙 CN-APT-0089 → 北京大兴 CN-APT-0046 | 济南区调 → 天津区调 → 北京区调 |

共 3 条具体方向航线、9 个区调航段、8 项离线频率分配、10 条有向交接。专门设计了返程；倒放去程航点不能借返程计划。所有航点均为项目的 SIM 标识，无坐标、无真实导航程序。

- [catalog.json](catalog.json)：离线检查使用的路线键、频率引用及有向交接。
- [channels.json](channels.json)：8 个项目原创模拟频率值，仅作查看，runtimeEnabled 为 false。按固定席位顺序独立生成，公式为 `118000 + 25 × (17 + 73 × i)` kHz（i 从 0 到 7）；未查阅、不复制真实频率表。频道数字不能用于真实通信。
- [manifest.json](manifest.json)：离线审核版本所固定的精确文件摘要，从可信的仓库提交读取，不能重新计算待测文件的摘要并把它当成审核证据。复核覆盖飞机计划顺序、精确席位、方向、频率来源与频道栅格；不代替实机或正式发布审批。

在仓库根目录先构建 Release Demo，再运行 `python3 tools/verify_sim_route_pilot.py`，会逐条经过实际的离线放行入口并验证未登记的反向路线被拒绝。包未写入 `data/frequency-plan.json`，也不会默认载入 Windows／MSFS 2024。

## 在放行前看全程区调（只读预览）

在仓库根目录运行，下面是 PowerShell 示例：

```powershell
$p = 'data/simulation-pilot'
$m = Get-Content -Raw "$p/manifest.json" | ConvertFrom-Json
dotnet run --project src/ChineseAiAtc.Demo -- route-preview "$p/east.json" "$p/catalog.json" $m.files.'catalog.json' "$p/channels.json" $m.files.'channels.json'
```

将 `east.json` 换成 `west.json` 或 `return.json` 可查看另两条航线。需要结构化输出时再加 `--json`。样本编号用于试点，不是实际导航数据。

## 从 PLN 样本预览

```powershell
$p = "data/simulation-pilot"
$m = Get-Content -Raw "$p/manifest.json" | ConvertFrom-Json
$b = Get-Content -Raw "$p/pln/pins.json" | ConvertFrom-Json
dotnet run --project src/ChineseAiAtc.Demo -- route-preview-pln "$p/pln/east.pln" "$p/pln/east-binding.json" $b.files.'east-binding.json' "$p/catalog.json" $m.files.'catalog.json' "$p/channels.json" $m.files.'channels.json'
```

东线、西线和返程的 PLN 是自行制作的离线解析样本，不是 MSFS 导出文件或实际航图。各 PLN 与同名绑定须成对使用。这里的摘要仅用于这个已知样本；正式审核后的输入应使用独立可信发布记录中的摘要，不能拿输入自身充当凭证。

## 从 EFB 格式样本预览

沿用 `route-preview-pln`，把文件参数替换为 `efb/east.pln`、`efb/east-binding.json` 和 `efb/pins.json` 里的对应绑定摘要。频率与航线目录摘要仍取原试点记录。EFB 样本按官方 XML 结构制作，非游戏导出；只支持已审核起降、明确航点且未包含程序或跑道选择的 IFR 子集。
