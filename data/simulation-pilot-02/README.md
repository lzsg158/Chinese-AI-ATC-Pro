# R02.07 · 第二批离线模拟交接路线

**仅供项目离线测试。** 区调顺序按项目设计明确指定，并非实际飞行路径、真实空域、无线电资料或 MSFS 2024 实测结果。航段使用项目原创的 `SIM-*` 标识，不带坐标。本批不写入生产频率表，不放行、不转频。

[应核对清单](routes.json) 固定三条独立计划，使用 `SIM-ROUTE-02`。每行第一席接离场，最后一席交进近：

| 序号（从 0 开始） | 起降机场 | 按航段指定的模拟区调 |
|---|---|---|
| 0 东线 | 北京大兴 → 长沙黄花 | 北京区调 → 天津区调 → 济南区调 → 郑州区调 → 武汉区调 → 长沙区调 |
| 1 西线 | 北京大兴 → 长沙黄花 | 北京区调 → 石家庄区调 → 郑州区调 → 武汉区调 → 长沙区调 |
| 2 返程 | 长沙黄花 → 北京大兴 | 长沙区调 → 武汉区调 → 郑州区调 → 石家庄区调 → 北京区调 |

- 机场使用候选目录中的 `CN-APT-0046`（大兴）与 `CN-APT-0035`（黄花）。依[机场分组草案](../../docs/ARCH_202_AIRPORTS.csv)分别连接北京、长沙节点。11 条区调之间的有向连接可对照[网络草案](../../docs/ARCH_202_LINKS.csv)逐条复核。草案本身不能产生交接许可。
- [交接目录](catalog.json) 的 `SIM-COV-02` 包含 16 个航段、15 条不重复的有向交接（含 4 条机场衔接）。返程独立指定航点，不能把去程简单倒放。
- [模拟频道表](channels.json) 的 `SIM-FREQ-02` 仅列本批所用的 11 项，`runtimeEnabled` 为 false。沿用[首批](../simulation-pilot/README.md)的 0–4、7 号分配，省去本批不用的济南进近和离场（5、6）。8–12 号依次为郑州区调、武汉区调、长沙区调、长沙黄花进近、长沙黄花离场。原创计算规则：`118000 + 25 × ((17 + 73 × i) % 760)` kHz，不读取真实频率。
- 从可信提交读取[摘要清单](manifest.json)，不可按待测文件重算摘要替代审核。仅本批全部通过才是 3/3，不代表全国覆盖、真实航班或产品验收。

在仓库根目录用 PowerShell 核对本批：

```powershell
$p = 'data/simulation-pilot-02'
$m = Get-Content -Raw "$p/manifest.json" | ConvertFrom-Json
dotnet run --project src/ChineseAiAtc.Demo -- route-coverage-report "$p/routes.json" $m.files.'routes.json' "$p/catalog.json" $m.files.'catalog.json' "$p/channels.json" $m.files.'channels.json'
```
