# R02.07 · 北京双机场同区调离线交接

北京大兴与北京首都在[机场分组草案](../../docs/ARCH_202_AIRPORTS.csv)中共用 `CN-CITY-0005`。本批刻意让两条模拟路线都只经过北京区调，检查系统能否保留不同机场的身份与各自的离场、进近席位。共用区调不能把两座机场当成同一座，也不需要添加区调到自身的交接。

| [计划序号](routes.json) | 起降机场 | 离场 → 区调 → 进近 |
|---|---|---|
| 0 | 北京大兴（CN-APT-0046）→ 北京首都（CN-APT-0017） | DEP-0046 → ACC-BJ → APP-0017 |
| 1 | 北京首都（CN-APT-0017）→ 北京大兴（CN-APT-0046） | DEP-0017 → ACC-BJ → APP-0046 |

- `SIM-ROUTE-03` 使用独立的原创模拟航点，无实际坐标；两条计划各有一个航段及独立航线键。[交接目录](catalog.json)的 `SIM-COV-03` 只列这两条计划和四条有向交接关系。不得反转去程航点凑出返程。
- [频道表](channels.json)的 `SIM-FREQ-03` 只含本批所用五席，`runtimeEnabled` 为 false。沿用[首批](../simulation-pilot/README.md)的 0、1、7 号分配；首都离场、进近在[第二批](../simulation-pilot-02/README.md)后续用 13、14 号，仍按项目原创公式 `118000 + 25 × ((17 + 73 × i) % 760)` kHz 计算，无真实频率来源。
- 只用可信版本的[摘要清单](manifest.json)核对完整批次，不能删除缺配计划后重算摘要。2/2 只代表这两个方向的离线覆盖；不是实际航班、真实航迹、MSFS 2024 设施验证或运行时交接许可。未启用正式频率、放行或转频。

在仓库根目录用 PowerShell 核对本批：

```powershell
$p = 'data/simulation-pilot-03'
$m = Get-Content -Raw "$p/manifest.json" | ConvertFrom-Json
dotnet run --project src/ChineseAiAtc.Demo -- route-coverage-report "$p/routes.json" $m.files.'routes.json' "$p/catalog.json" $m.files.'catalog.json' "$p/channels.json" $m.files.'channels.json'
```
