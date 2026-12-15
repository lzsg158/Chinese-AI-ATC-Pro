# 全国机场覆盖范围与建库规则

## 1. 已确认的产品范围

Chinese AI ATC Pro 全国机场目录范围：

- **只包含中国大陆民航运输机场**。
- 不包含香港、澳门、台湾地区。
- 不包含通用航空机场、私人机场和纯军事机场。
- 机场名录基线采用中国民航局截至 2025-12-31 发布的运输机场名录；该名录只用于确认机场身份、名称、地区分类和省级行政归属，不用于导入频率。

截至 2025 年 12 月 31 日，中国民航局确认境内颁证运输机场共 **270 个**，其中定期航班通航运输机场 **266 个**。本项目已按官方名录 27 页、每页 10 条记录登记 270 个机场身份档案。官方名录没有逐条标注定期航班状态，因此 270 条记录的 scheduledServiceStatus 暂标为 not-individually-verified；不会猜测哪 4 个机场没有定期航班。

参考：
- 中国民用航空局运输机场名录（截至 2025-12-31）：https://www.caac.gov.cn/GYMH/MHGK/MYJC/
- 中国民用航空局《2025 年全国民用运输机场生产统计公报》：https://www.caac.gov.cn/XXGK/XXGK/TJSJ/202602/t20260226_230119.html

## 2. 数据来源边界

允许作为机场目录基础信息的字段：
- 机场中文名称
- 所属省级行政区
- 民航局公布的地区分类
- 名录列示的颁证运输机场身份

需要单独核验后才能填写的字段：
- 机场所在城市（不能只根据名称猜测）
- 定期航班服务状态（官方统计给出总数 266，当前名录没有逐机场标注）
- MSFS 场景标识（不得把未经验证的 ICAO/IATA 代码当作 MSFS 场景标识）

不允许从真实民航来源复制到本项目的字段：
- 真实塔台、地面、放行、离场、进近频率
- 真实城市终端管制频率
- 真实区域管制（区调）频率
- 真实席位之间的频率交接表

本项目所有频率必须来自 data/frequency-plan.json，且 origin 必须为 project-authored-fictional。

## 3. 机场唯一标识

每个机场分配项目内部唯一 ID：CN-APT-0001 至 CN-APT-0270。ID 按官方名录分页顺序分配，不依赖真实 ICAO/IATA 代码。

每条档案保留 sourcePageNumber 和 sourcePageUrl，可以追溯到官方名录原始分页。当前不预填未经验证的城市名或 MSFS 场景标识。

## 4. 每座机场的管制席位档案

标准席位字段：
- DEL：放行
- GND：地面
- TWR：塔台
- DEP：离场
- APP：进近

可选席位：
- APRON：机坪协调
- ATIS：自动终端情报服务（信息服务，不作为许可席位）

机场身份档案与频率席位档案分开维护。机场记录不等于席位已经配置，也不代表 MSFS 场景已匹配。

## 5. 城市终端和区调关系

- 机场档案关联一个项目城市节点；城市归属逐条核验后才能填写。
- 城市节点可以关联一个或多个机场。
- 城市终端管制可以服务一个机场或一组机场。
- 城市 ACC 区调按项目原创空域分区建立；扇区可以跨越行政边界，也可以在同一城市拆分多个扇区。
- 机场、终端、ACC 的交接关系由本项目的 handoffRoutes 定义，不从真实管制席位或频率资料复制。

## 6. 当前登记状态

| 项目 | 当前状态 |
|---|---:|
| 官方名录基线 | 270 |
| 已登记机场身份档案 | 270 |
| 唯一机场名称 | 270 |
| 城市归属已核验 | 51 |
| 定期航班状态逐机场核验 | 0 |
| MSFS 场景标识已核验 | 0 |
| 原创模拟频率已批量分配 | 0 |

因此当前状态是“机场身份目录已登记、首批 20 条城市映射已核验，其余城市/场景匹配和频率网络建设中”，不能宣称全国 ATC 频率网络已经完成。

## 7. 后续建库顺序

1. 逐条核验城市归属和机场身份别名。
2. 匹配 MSFS 2024 场景标识；无场景时明确标记 no-match。
3. 建立城市节点及其机场关联。
4. 为机场建立 DEL/GND/TWR/DEP/APP 标准席位。
5. 按项目原创规则为席位分配模拟频率。
6. 建立城市终端、ACC 扇区及交接路线。
7. 每批运行机场目录与频率目录校验。
8. 最后在 MSFS 2024 实机验证 COM 调谐和席位交接。

未完成登记前显示“机场目录建设中”；未完成频率分配和冲突检查前显示“频率未配置”，不能生成或猜测频率。


## 8. 已完成的首批城市映射

以下 10 条城市映射已保存独立来源链接；其余机场仍保持 cityName=null、cityMappingStatus=not-verified：

| 机场 | 城市节点 | 映射来源 |
|---|---|---|
| 北京首都国际机场 | 北京 | https://zdzqgw.beijing.gov.cn/zqfw/bjsdgjjc/bjsdgjjcjs/202410/t20241012_3917766.html |
| 上海浦东国际机场 | 上海 | https://www.shanghaiairport.com/pudong/ContactDetails/index.html |
| 上海虹桥国际机场 | 上海 | https://www.shanghaiairport.com/hongqiao/ContactDetails/index.html |
| 广州白云国际机场 | 广州 | https://www.baiyun-airports.com/index/show?id=1 |
| 深圳宝安国际机场 | 深圳 | https://www.sz.gov.cn/xxgk/sydwxxgk/jt/jc/ |
| 成都双流国际机场 | 成都 | https://www.csair.com/tw/zh/tourguide/airport_service/airports_info/domestic/1ciittl6m2bj8.shtml |
| 成都天府国际机场 | 成都 | https://www.caac.gov.cn/XXGK/XXGK/GFXWJ/202404/P020240508538682913031.pdf |
| 昆明长水国际机场 | 昆明 | https://km.ynairport.com/jbxx/index.jhtml |
| 杭州萧山国际机场 | 杭州 | https://www.hzairport.com/mobile/survey/index.html |
| 武汉天河国际机场 | 武汉 | https://www.wuhan.gov.cn/gwfbpt/szf/whsrmzf/202309/t20230913_2263251.shtml |

这些记录只确认机场与城市的身份关联，不代表 MSFS 2024 场景已匹配，也不代表频率席位已经建立。


## 9. 第二批城市映射

第二批 10 条机场—城市映射已登记独立来源链接：

| 机场 | 城市节点 | 映射来源 |
|---|---|---|
| 天津滨海国际机场 | 天津 | https://www.tjdl.gov.cn/gongkai/zfxxgkzl/zfgbm/dlqzwfwb/gknr/xzxkfwsx/202012/P020201213857324372483.pdf |
| 南京禄口国际机场 | 南京 | https://www.jiangning.gov.cn/jnqrmzf/202610/t20261019_6021286.html |
| 长沙黄花国际机场 | 长沙 | https://www.hunanairport.cn/content/646056/91/16552161.html |
| 重庆江北国际机场 | 重庆 | https://gzw.cq.gov.cn/gqjj/202603/t20260312_15523078_wap.html |
| 青岛胶东国际机场 | 青岛 | https://www.qingdao.gov.cn/zwgk/xxgk/bgt/ywfl/kagl/kagk/202010/t20201025_1831391.shtml |
| 海口美兰国际机场 | 海口 | https://www.caac.gov.cn/PHONE/GLJ_PHONE/ZNGLJ/ZN_XXGK/ZN_AQGL/201712/t20171225_48174.html |
| 三亚凤凰国际机场 | 三亚 | https://swj.sanya.gov.cn/swjsite/kadt/202404/8c3cbf83e7454152897793b75bc5e002.shtml |
| 郑州新郑国际机场 | 郑州 | https://www.zzhkgq.gov.cn/2024/09-25/3382096.html |
| 厦门高崎国际机场 | 厦门 | https://www.xiamenairport.com.cn/gywm/gywm.aspx |
| 济南遥墙国际机场 | 济南 | https://www.csair.com/sg/zh/tourguide/airport_service/airports_info/domestic/1chctslqtg9kb.shtml |

第二批仍然只确认机场—城市身份关联，不代表 MSFS 2024 场景已匹配或频率席位已建立。


## 10. 2026-12-16：主服务城市与实际行政所在地分开

用户明确确认采用“主服务城市作为主节点，机场实际行政所在地单独保存”的规则：

- cityName 表示机场的主服务城市/ATC 城市节点，不等同于机场所在行政区。
- administrativeLocation 表示机场物理场址的真实行政所在地，必须有独立来源。
- 两个字段不得互相覆盖，也不得仅凭机场名称推断。
- 示例：西宁曹家堡机场的主服务城市为西宁，实际场址位于海东市互助土族自治县。
- 多城市服务机场需要选定一个主节点，其他服务区域单独保留。
- 阶段一的全国映射验收必须同时完成 270 条主服务城市和 270 条实际行政所在地的来源核验。

当前目录 schema 尚无 administrativeLocation 字段。本阶段不直接修改正式代码或 schema；字段层级、来源结构、迁移与兼容规则留待用户 V2 阶段二技术架构研究。

## 11. 第一批实际行政所在地来源研究

已在 docs/AIRPORT_CITY_MAPPING_STAGE1.md 建立来源工作簿。本轮找到 40 条完整行政所在地来源、2 条部分层级来源和 1 条仍待取得可访问官方位置来源，但尚未导入机场 JSON 目录，不能计入 270 条目录验收完成数。

当前主服务城市为 59/270 已核验、211/270 待核验。阶段一继续进行；不得提前启动用户 V2 阶段二，直到 270 条主服务城市和 270 条实际行政所在地均完成来源核验。


## 12. 2026-12-16：第二批主服务城市数据写入

- 保留原有 20 条已核验映射，新增 31 条有来源的主服务城市映射。
- 当前目录中主服务城市已核验 59/270，剩余 211/270。
- 新增映射 ID：CN-APT-0003、0004、0005、0006、0008、0010、0012、0013、0015、0018、0019、0021、0022、0023、0024、0027、0028、0031、0034、0040、0043、0046、0048、0050、0052、0054、0063、0066、0067、0106、0107。
- 目录结构校验：270 条记录、270 个唯一且连续的内部 ID；51 条已核验记录均有城市名和 HTTPS 来源；219 条未核验记录保持 cityName 与 cityMappingSourceUrl 为空。
- 数据提交：[048d1cb9d1b7e7e11c8e22ea521caca0c50a8b54](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/048d1cb9d1b7e7e11c8e22ea521caca0c50a8b54)。
- 未修改正式代码或 JSON Schema；实际行政所在地仍记录在 docs/AIRPORT_CITY_MAPPING_STAGE1.md 工作簿中，待 V2 阶段二设计结构后再迁入目录。
- 未检索到该精确数据提交对应的 GitHub Actions push run，因此不宣称 CI 通过。
- 阶段一仍未完成；必须完成全部 270 个主服务城市及全部 270 个实际行政所在地的独立来源核验后，才能进入用户 V2 阶段二。


## 13. 2026-12-16：第三批主服务城市映射
- 新增洛阳、宁波、喀什 3 条主服务城市映射，保留此前 51 条记录。
- 当前主服务城市已核验 59/270，待核验 211/270。
- 数据提交：[e0177e5ff61a1bf216a3fc7ac8c2469bc47e23ab](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e0177e5ff61a1bf216a3fc7ac8c2469bc47e23ab)。
- 本轮行政所在地研究累计 50 条完整来源、7 条部分来源、1 条待核来源。生产目录尚未新增行政所在地字段。
- 该数据提交对应 GitHub Actions run #95 最终失败：构建通过，但 220 项测试中 219 通过、1 项失败；失败原因为测试仍固定预期 20 条映射，实际为 54 条。不得宣称 CI 通过。


## 14. CI 结果记录
- Run #95：[GitHub Actions](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49650299117) 最终 failure。
- Demo/Core Release build 成功，0 warnings、0 errors；Core tests 219 passed、1 failed、0 skipped。
- 唯一失败测试 AirportCatalogue_OnlyStoresCityMappingsWithSourceEvidence，断言 expected 20、actual 54。当前测试固定数量与目录新增映射不一致。
- 用户 V2 阶段一禁止正式代码开发，因此本阶段不修改测试代码；该问题必须在后续正式开发授权后处理。映射任务不能因此提前验收。


## 15. 2026-12-16：第四批机场映射进度
- 新增林芝、乌鲁木齐、淮安、菏泽、鄂尔多斯 5 条主服务城市映射，当前目录 59/270 已核验、211/270 待核验。
- 新增林芝米林、万州五桥、连城冠豸山、淮安涟水、菏泽牡丹、鄂尔多斯伊金霍洛、喀什徕宁等机场的实际行政所在地来源；乌鲁木齐机场位置暂只核验到市级。
- 实际行政所在地研究累计 55 条完整来源、7 条部分来源、1 条待核来源。
- 最近机场目录数据提交：[60ff6a9cce24a80bbd56a75dd34c88d9b31be3d7](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/60ff6a9cce24a80bbd56a75dd34c88d9b31be3d7)。
- 之前 run #95 仍为失败，原因是测试固定预期 20 条映射、实际 54 条；本阶段不修改测试代码。


## 16. 最新映射数据与 CI（2026-12-16）
- 当前主服务城市：59/270 已核验，211/270 待核验。
- 实际行政所在地来源研究：55 条完整、7 条部分、1 条待核。
- 数据提交：[60ff6a9cce24a80bbd56a75dd34c88d9b31be3d7](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/60ff6a9cce24a80bbd56a75dd34c88d9b31be3d7)；喀什来源更新：[83ac1353501b1461f1a0836c4a525ef4923740d2](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/83ac1353501b1461f1a0836c4a525ef4923740d2)。
- Actions run #104 与 #105 均失败；构建通过，测试 219 passed、1 failed。失败测试固定预期 20 条城市映射，实际 59 条。
- 本阶段不改测试代码；阶段一尚未验收，不能进入用户 V2 阶段二。


### Additional CI run #121
- Run #121: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49651457080 — failure.
- Build succeeded; 219 tests passed and 1 failed. AirportCatalogTests.cs line 35 still expects 20 mappings; actual is 59.
- This is the same test-baseline mismatch already recorded. No formal test/code edits during Stage 1.


## 17. 第六批全国机场映射进度（2026-12-16）
- 机场身份记录：270/270。
- 主服务城市已核验：69/270；待核验：201/270。
- 行政所在地来源研究：60 条完整、10 条部分、1 条待核；实际行政所在地字段仍未加入生产 schema。
- 新增 10 条主服务城市映射的数据提交：[f8fc47fe51fbf2820261ccf291440d81d1c2a6be](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f8fc47fe51fbf2820261ccf291440d81d1c2a6be)。
- 对应 GitHub Actions run #126：[查看](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49654169415) — success；Release build 0 warnings/errors；220 tests passed, 0 failed, 0 skipped。
- 当前映射细节、逐机场来源及行政所在地层级见 `docs/AIRPORT_CITY_MAPPING_STAGE1.md`。
- 阶段一尚未验收；不得提前进入用户 V2 阶段二。


## 18. 第七批全国机场映射进度（2026-12-16）
- 机场身份记录：270/270。
- 主服务城市已核验：78/270；待核验：192/270。
- 行政所在地来源研究：66 条完整、13 条部分、1 条待核。
- 新增 9 条主服务城市映射，目录版本升至 0.6.0。
- 数据提交：[858706a06fb769deeb4212db23b51c4d9a2c9de7](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/858706a06fb769deeb4212db23b51c4d9a2c9de7)。
- GitHub Actions run #128：[查看](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49654968389) — success；Release build 0 warnings/errors；220 tests passed, 0 failed, 0 skipped。
- 白山长白山机场、锦州锦州湾机场仍未标记城市映射完成；部分行政所在地证据不计入完整数量。
- 阶段一尚未验收。


## 19. 第八批全国机场映射进度（2026-12-16）
- 机场身份记录：270/270。
- 主服务城市已核验：88/270；待核验：182/270。
- 行政所在地来源研究：72 条完整、17 条部分、1 条待核。
- 新增 10 条主服务城市映射，目录版本保持 0.7.0。
- 数据提交：[672725b7f5cee5e607e11d94d1e6cdfa3323760a](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/672725b7f5cee5e607e11d94d1e6cdfa3323760a)。
- GitHub Actions run #131：[查看](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49655727977) — success；Release build 0 warnings/errors；220 tests passed, 0 failed, 0 skipped。
- 部分行政所在地证据不计入完整数量；阶段一尚未验收。
