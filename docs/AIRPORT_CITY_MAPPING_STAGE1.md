> **已归档 / 不再作为当前开发任务（2026-12-16）**  
> 用户已确认采用 Option A：使用 MSFS 2024 游戏内机场/场景作为机场基础，空管系统与全部管制专用数据由项目原创。  
> 本文件以下内容是此前按真实世界来源整理的历史研究记录，保留仅用于审计和追溯。**不得继续按本文件采集真实主服务城市、机场实际行政所在地或定期航班状态；不得将 88/270、72 完整/17 部分/1 待核作为当前映射进度或阶段验收指标。**  
> 当前机场映射规则与进度以 `docs/AIRPORT_COVERAGE.md`、`docs/DEVELOPMENT_STATUS.md` 和最新 `docs/HANDOFF.md` 为准。当前目标是将 270 条候选机场记录映射到 MSFS 2024 机场设施/场景标识，并记录可用性和可读取的场景几何能力。

# Stage 1 — 全国机场主服务城市与行政所在地映射工作簿

Last updated: 2026-12-16  
Status: 🔄 进行中（不得据此宣称全国映射完成）

## 1. 已确认的映射定义

用户于 2026-12-16 确认采用：

- **主服务城市（cityName）**：机场主要服务的城市/地区节点，也是 ATC 城市网络使用的主节点。
- **实际行政所在地（administrativeLocation）**：机场物理场址所在的真实行政区划，必须与主服务城市分开记录。
- 两个字段分别保存来源证据；机场名称本身不能作为归属证据。
- 若机场服务多个城市，先确定一个主服务城市；其他服务范围另行记录，不能把多个城市拼成一个主节点。
- 直辖市、地级市、自治州、地区、盟等行政类型按官方行政名称记录。县级节点是否独立成为 ATC 城市节点，留待用户 V2 阶段二的城市/ACC 拓扑设计确认。

示例：西宁曹家堡机场的主服务城市为西宁；实际机场场址在海东市互助土族自治县。两者不得混写。

## 2. 证据规则

优先顺序：

1. 中国民航局 AIP/eAIP 的 AD 2.1（机场城市/名称）及 AD 2.2（地理位置和管理资料）。只提取机场身份、城市关系和地理/行政位置；**不得复制或导入真实频率、航路、飞行程序或席位交接资料**。
2. 省、市、县人民政府、民航地区管理局、机场运营方发布的机场介绍、环评、规划、机场使用许可和正式公告。
3. 其他公开资料只用于交叉核对，不作为单独的最终验收证据。

每条记录需要分别有主服务城市证据和实际行政所在地证据。若证据只支持到市级、县级或乡镇级中的某一级，必须明确标注精度，不得把未证实的更细层级补出来。

## 3. 当前基线与进度

| 项目 | 当前状态 |
|---|---:|
| CAAC 2025-12-31 运输机场基线 | 270 |
| 已登记机场身份记录 | 270/270 |
| 现有目录中已独立核验主服务城市 | 88/270 |
| 现有目录中尚未核验主服务城市 | 182/270 |
| 现有机场目录中已结构化保存实际行政所在地 | 0/270（当前 schema 尚无此字段） |
| 本轮已找到完整行政所在地来源的研究记录 | 72 条（尚未导入目录） |
| 本轮只有部分行政所在地层级来源的研究记录 | 17 条（尚未导入目录） |
| 本轮仍待取得可访问官方所在地来源的记录 | 1 条 |

注意：行政所在地来源研究计数仅代表本工作簿的证据整理进度，不等于行政所在地已写入生产目录。生产目录目前仅结构化保存主服务城市；行政所在地字段结构仍留待用户 V2 阶段二设计。现有 88 条已核验主服务城市记录均保留独立 HTTPS 来源，其余 182 条不能因工作簿候选值而提前标记 verified。

## 4. 第一批行政所在地来源研究

下表用于记录已经找到的来源和需要进一步确认的主服务城市。它不是最终机场目录，也不代表这些字段已经写入 JSON。

| Airport ID | 机场 | 主服务城市候选/状态 | 实际行政所在地证据 | 来源 |
|---|---|---|---|---|
| CN-APT-0001 | 阆中古城机场 | 待确认 ATC 主节点 | 阆中市（乡镇级实际场址待核） | 暂无可访问且已核验的官方位置来源；保持待办 |
| CN-APT-0002 | 阿里普兰机场 | 阿里地区/普兰县节点待确认 | 西藏自治区阿里地区普兰县仁贡村 | [普兰县政府环评公告](https://pulan.gov.cn/info/2381/148191.htm)；[阿里地区行政公署](https://www.al.gov.cn/info/1610/164834.htm) |
| CN-APT-0003 | 湘西边城机场 | 湘西土家族苗族自治州（候选，待主节点复核） | 湖南省湘西州花垣县花垣镇老天坪村 | [湖南省交通运输厅](https://jtt.hunan.gov.cn/jtt/xxgk/gzdt/jtyw1/202308/t20230822_29465361.html)；[湖南省政府](https://www.hunan.gov.cn/topic/jjz/jjbs/jcbst/202308/t20230819_29463734.html) |
| CN-APT-0004 | 安阳红旗渠机场 | 安阳市 | 河南省安阳市汤阴县瓦岗乡 | [国家发展改革委](https://www.ndrc.gov.cn/fggz/zcssfz/dffz/202211/t20221124_1341975_ext.html)；[汤阴县政府](https://www.tangyin.gov.cn/2023/01-09/3463663.html) |
| CN-APT-0005 | 朔州滋润机场 | 朔州市 | 山西省朔州市朔城区滋润乡 | [人民网/山西日报](https://sx.people.com.cn/n2/2023/1219/c189130-40683383.html) |
| CN-APT-0006 | 邢台褡裢机场 | 邢台市 | 河北省邢台市沙河市（机场位于沙河市区以西） | [河北广播电视台](https://web.cmc.hebtv.com/cms/rmt0336/0/0rmhlm/qy/zhb/sxxw/11557704.shtml) |
| CN-APT-0007 | 绥芬河东宁机场 | 绥芬河/东宁双服务区，主 ATC 节点待确认 | 黑龙江省牡丹江市代管东宁市绥阳镇 | [首都机场集团](https://www.cah.com.cn/content/2021/12-01/7279806167746875392.html) |
| CN-APT-0008 | 奇台江布拉克机场 | 昌吉回族自治州（候选，待主节点复核） | 新疆昌吉州奇台县西北湾镇 | [新疆维吾尔自治区政府](https://www.xinjiang.gov.cn/xinjiang/xjyw/202408/b7372f241a9b467c80e9503f4fd104e3.shtml) |
| CN-APT-0009 | 巴里坤大河机场 | 巴里坤县/哈密市主节点待确认 | 新疆哈密市巴里坤哈萨克自治县大河镇 | [巴里坤哈萨克自治县政府](https://www.xjblk.gov.cn/xjblk/c119790/202606/8ca20d8252c7441cb2e5549bea58fa58.shtml) |
| CN-APT-0010 | 铜仁德江机场 | 铜仁市（候选；服务范围跨周边县） | 贵州省铜仁市德江县堰塘乡露青村 | [铜仁市政府/融媒体](https://www.tongren.gov.cn/2025/0709/336920.shtml) |
| CN-APT-0011 | 赣州瑞金机场 | 瑞金市/赣州市主节点待确认 | 江西省赣州市代管瑞金市（乡镇级场址仍待核） | [赣州市政府](https://www.ganzhou.gov.cn/gzszf/c100022/202509/488cbbb5281144cba9378b96d7e31ea1.shtml)；[瑞金市政府](https://www.ruijin.gov.cn/rjsxxgk/gmjjhshfzgh/202608/5b2619e442d6428e9d9df78cb51ec64d.shtml) |
| CN-APT-0012 | 蚌埠滕湖机场 | 蚌埠市 | 安徽省蚌埠市怀远县淝河镇滕湖村 | [怀远县政府](https://www.ahhy.gov.cn/zfxxgk/public/24581/52182316.html) |
| CN-APT-0013 | 嘉兴南湖机场 | 嘉兴市 | 浙江省嘉兴市秀洲区 | [国务院国资委转载中国建筑集团信息](https://wap.sasac.gov.cn/n2588025/n13790238/n16406218/c34041907/content.html) |
| CN-APT-0014 | 丽水机场 | 丽水市 | 浙江省丽水市西南部碧湖镇东北区域；区级归属待核 | [丽水市水利局批复](https://zjjcmspublic.oss-cn-hangzhou-zwynet-d01-a.internet.cloud.zj.gov.cn/jcms_files/jcms1/web3670/site/attach/0/b90925733a58491384bec3fca2355e87.pdf) |
| CN-APT-0015 | 亳州机场 | 亳州市 | 安徽省亳州市涡阳县标里镇与谯城区立德镇交界 | [人民网/安徽日报](https://ah.people.com.cn/n2/2025/1001/c358428-41370702.html) |
| CN-APT-0017 | 北京首都国际机场 | 北京市 | 北京市朝阳区与顺义区 | [北京市重点站区管理委员会](https://zdzqgw.beijing.gov.cn/zqfw/bjsdgjjc/bjsdgjjcjs/202410/t20241012_3917766.html) |
| CN-APT-0018 | 哈尔滨太平国际机场 | 哈尔滨市 | 黑龙江省哈尔滨市道里区太平镇 | [哈尔滨市道里区政府采购公告](https://www.ccgp.gov.cn/cggg/dfgg/jzxcs/202609/t20260908_27291041.htm) |
| CN-APT-0019 | 长春龙嘉国际机场 | 长春市 | 吉林省长春市九台区 | [中国吉林网](https://news.cnjiwang.com/jwyc/202111/3482566.html) |
| CN-APT-0020 | 大连周水子国际机场 | 大连市 | 辽宁省大连市甘井子区（CAAC 文件所列机场公司地址；场址需再用机场/政府来源确认） | [中国民航局维修单位批准清单](https://www.caac.gov.cn/PHONE/XXGK_17/XXGK/GFXWJ/201511/P020151103347822063062.pdf#page=141)（部分证据） |
| CN-APT-0021 | 呼和浩特白塔国际机场 | 呼和浩特市 | 内蒙古自治区呼和浩特市赛罕区机场路 | [中国民航局机场司指南](https://www.caac.gov.cn/XXGK/XXGK/GFXWJ/202404/P020240508538682913031.pdf#page=60) |
| CN-APT-0022 | 太原武宿国际机场 | 太原市 | 山西省太原市小店区太榆路199号 | [中国南方航空机场信息页](https://www.csair.cn/sg/zh/tourguide/airport_service/airports_info/domestic/1chfcgb8pcac5.shtml) |
| CN-APT-0023 | 石家庄正定国际机场 | 石家庄市 | 河北省石家庄市正定县新城铺镇 | [石家庄市发展和改革委员会规划资料](https://fgw.sjz.gov.cn/atm/7/20211208151413574.pdf#page=5)；[中国南方航空机场信息页](https://csair.com/sg/zh/tourguide/airport_service/airports_info/domestic/19mrud98botnh.shtml) |
| CN-APT-0024 | 西宁曹家堡国际机场 | 西宁市 | 青海省海东市互助土族自治县 | [互助县政府](https://www.huzhu.gov.cn/info/1041/2828.htm)；[AIP ZLXN AD 2.1](https://yinlei.org/x-plane10/doc/ZLXN.pdf)（AIP 镜像，仅用于核对“西宁/曹家堡”城市标注） |
| CN-APT-0025 | 银川河东国际机场 | 银川市 | 宁夏回族自治区灵武市临河镇 | [中国南方航空机场信息页](https://csair.com/sg/zh/tourguide/airport_service/airports_info/domestic/1chfi6dsulk6p.shtml) |
| CN-APT-0027 | 西安咸阳国际机场 | 西安市 | 陕西省咸阳市渭城区 | [陕西省生态环境厅环评资料](https://sthjt.shaanxi.gov.cn/sy/gs/202101/P020241011626914492852.pdf)；[AIP ZLXY AD 2.1](https://yinlei.org/x-plane10/doc/ZLXY.pdf)（AIP 镜像，仅用于核对“西安/咸阳”城市标注） |
| CN-APT-0028 | 贵阳龙洞堡国际机场 | 贵阳市 | 贵阳市东郊/龙洞堡临空经济区；具体行政边界待核 | [贵阳市政府机场净空管理规定](https://www.guiyang.gov.cn/zwgk/zfxxgks/zcwj_5889695/gz/202111/W020241108396935155627.pdf#page=9)；[中国南方航空出行信息](https://www.csair.com/h5/cn/tourism_strategy/guonei_lvyougonglve/Guiyang2/1c2c0idsb5uui.shtml)（部分证据） |
| CN-APT-0029 | 成都双流国际机场 | 成都市 | 四川省成都市双流区 | [香港特别行政区政府成都生活指南](https://www.cdeto.gov.hk/file/pdf/guidecdsc1.pdf#page=22) |
| CN-APT-0030 | 昆明长水国际机场 | 昆明市 | 云南省昆明市官渡区（街道层级因2023年区划调整待核） | [亚洲基础设施投资银行环境与社会影响评估](https://www.aiib.org/en/projects/details/2026/_download/China/02-KMA_Environmental-and-Social-Impact-Assessment_July-2025_CN.pdf#page=62) |
| CN-APT-0031 | 拉萨贡嘎国际机场 | 拉萨市 | 西藏自治区山南市贡嘎县 | [西藏自治区文化和旅游厅](https://wlt.xizang.gov.cn/xwzx_69/xydt/202312/t20231227_395759.html) |
| CN-APT-0032 | 重庆江北国际机场 | 重庆市 | 重庆市渝北区两路街道 | [中国民航局机场司指南](https://www.caac.gov.cn/XXGK/XXGK/GFXWJ/202404/P020240508538682913031.pdf#page=59) |
| CN-APT-0033 | 广州白云国际机场 | 广州市 | 广东省广州市白云区人和镇与花都区新华街道、花东镇交界 | [中国民航局机场司指南](https://www.caac.gov.cn/XXGK/XXGK/GFXWJ/202404/P020240508538682913031.pdf#page=42)；[白云机场官方介绍](https://www.baiyun-airports.com/index/show?id=1) |
| CN-APT-0034 | 南宁吴圩国际机场 | 南宁市 | 广西壮族自治区南宁市江南区吴圩镇 | [中国民航局机场司指南](https://www.caac.gov.cn/XXGK/XXGK/GFXWJ/202404/P020240508538682913031.pdf#page=50) |
| CN-APT-0035 | 长沙黄花国际机场 | 长沙市 | 湖南省长沙市长沙县黄花镇 | [中国民航局机场司指南](https://www.caac.gov.cn/XXGK/XXGK/GFXWJ/202404/P020240508538682913031.pdf#page=59) |
| CN-APT-0036 | 武汉天河国际机场 | 武汉市 | 湖北省武汉市黄陂区临空经济示范区 | [黄陂区政府](https://www.huangpi.gov.cn/lbtp/202405/t20240506_2396794.html) |
| CN-APT-0040 | 福州长乐国际机场 | 福州市 | 福建省福州市长乐区漳港镇与湖南乡交界 | [福建省商务厅](https://swt.fujian.gov.cn/xxgk/jgzn/jgcs/kaglc/kagk/201508/t20150831_2444010.htm) |
| CN-APT-0042 | 杭州萧山国际机场 | 杭州市 | 浙江省杭州市萧山区 | [浙江省生态环境厅项目资料](https://zjjcmspublic.oss-cn-hangzhou-zwynet-d01-a.internet.cloud.zj.gov.cn/jcms_files/jcms1/web3098/site/attach/0/1d9823493be4469dad7aa86996d3cc87.pdf) |
| CN-APT-0043 | 常州奔牛国际机场 | 常州市 | 江苏省常州市新北区 | [常州机场官方介绍](https://czjc.changzhou.gov.cn/html/czjc/2016/BQACIIDO_0205/34173.html) |
| CN-APT-0044 | 上海浦东国际机场 | 上海市 | 上海市浦东新区 | [中国民航局机场司指南](https://www.caac.gov.cn/XXGK/XXGK/GFXWJ/202404/P020240508538682913031.pdf#page=41) |
| CN-APT-0046 | 北京大兴国际机场 | 北京市 | 北京市大兴区榆垡/礼贤镇与河北省廊坊市广阳区之间 | [首都机场集团](https://www.cah.com.cn/content/2018/09-20/21964.html) |
| CN-APT-0048 | 张家界荷花机场 | 张家界市 | 湖南省张家界市永定区荷花村 | [湖南省交通运输厅](https://jtt.hunan.gov.cn/jtt/xxgk/zdlyxxgk/zbzb/zbgg/202502/t20250207_33582183.html) |
| CN-APT-0050 | 延吉朝阳川国际机场 | 延边朝鲜族自治州/延吉市主节点待复核 | 吉林省延边州延吉市西南部 | [吉林省民航机场集团](https://www.jlairports.com/yanji/contents/60/14.html) |
| CN-APT-0052 | 呼伦贝尔海拉尔国际机场 | 呼伦贝尔市 | 内蒙古自治区呼伦贝尔市海拉尔区东山 | [呼伦贝尔城投集团](https://www.hlbect.com/show.asp?id=244) |
| CN-APT-0054 | 邯郸机场 | 邯郸市 | 河北省邯郸市邯山区马头镇 | [中国南方航空机场/旅游信息页](https://www.csair.com/h5/cn/tourism_strategy/guonei_lvyougonglve/Handan2/1cgj30amhm6se.shtml) |
| CN-APT-0055 | 玉树巴塘机场 | 玉树市 | 青海省玉树藏族自治州玉树市（县/乡镇级场址待核） | [中国东方航空机场指南](https://global.ceair.com/global/static/Announcement/TravelTips/airportguide/airportinfo/Y_Ariport/)；[青海省交通运输厅](https://jtyst.qinghai.gov.cn/jtyst/2025-04/28/article_2025042817315048633.html)（部分证据） |
| CN-APT-0061 | 林芝米林机场 | 林芝 | 西藏自治区林芝市米林市（具体乡镇待细化） | [米林市政府机场运行中心公告](https://milin.gov.cn/mlx/xwzx/202412/6cc7826bdb3f482fa5484681c76b1896.shtml) |
| CN-APT-0062 | 乌鲁木齐天山国际机场 | 乌鲁木齐 | 新疆维吾尔自治区乌鲁木齐市（区级位置待核） | [新疆维吾尔自治区政府机场更名公告](https://www.xinjiang.gov.cn/xinjiang/dzdt/202503/5de7cdd487264add8957044b74632d28.shtml)（部分证据） |
| CN-APT-0063 | 丽江三义国际机场 | 丽江市 | 云南省丽江市古城区三义行政村 | [中国南方航空机场信息页](https://csair.com/sg/zh/tourguide/airport_service/airports_info/domestic/19ntagrh6cts6.shtml) |
| CN-APT-0064 | 万州五桥机场 | 万州/重庆主服务节点待确认 | 重庆市万州区长江南岸毡帽山 | [重庆市发展和改革委员会](https://fzggw.cq.gov.cn/zwxx/bmdt/202002/t20200212_5181126_wap.html) |
| CN-APT-0065 | 深圳宝安机场 | 深圳市 | 广东省深圳市宝安区福永街道 | [中国民航局机场司指南](https://www.caac.gov.cn/XXGK/XXGK/GFXWJ/202404/P020240508538682913031.pdf#page=45)；[深圳市政府](https://www.sz.gov.cn/xxgk/sydwxxgk/jt/jc/) |
| CN-APT-0066 | 桂林两江国际机场 | 桂林市 | 广西壮族自治区桂林市临桂区两江镇 | [中国南方航空机场信息页](https://www.csair.com/h5/cn/guonei/Guilin/) |
| CN-APT-0067 | 宜昌三峡国际机场 | 宜昌市 | 湖北省宜昌市猇亭区机场路1号 | [中国南方航空机场信息页](https://csair.com/sg/zh/tourguide/airport_service/airports_info/domestic/1ch4oroj2mbqn.shtml) |
| CN-APT-0068 | 洛阳北郊机场 | 洛阳市 | 河南省洛阳市北郊；具体区县级行政边界待核 | [中国南方航空机场信息页](https://www.csair.com/tw/zh/tourguide/airport_service/airports_info/domestic/1chcvvv0e8duj.shtml)（部分证据） |
| CN-APT-0070 | 连城冠豸山机场 | 龙岩/连城主服务节点待确认 | 福建省龙岩市连城县 | [福建省生态环境厅环评资料](https://sthjt.fujian.gov.cn/zwgk/ywxx/fsjg/fsxmhpsl/202611/P020261120619646338510.pdf#page=4)；[连城县政府](https://www.fjlylc.gov.cn/xxgk/zfxx/qxzb/zc/gfxwj/202605/t20260514_2292345.htm) |
| CN-APT-0072 | 宁波栎社国际机场 | 宁波市 | 浙江省宁波市海曙区石碶街道 | [中国南方航空机场信息页](https://www.csair.com/tw/zh/tourguide/airport_service/airports_info/domestic/1chcsjmj7cl3l.shtml) |
| CN-APT-0073 | 淮安涟水国际机场 | 淮安市 | 江苏省淮安市涟水县空港路1号 | [江苏省台办生活服务指南](https://www.jsstb.gov.cn/special/gclstl/fwzn/202507/W020250729404771096620.pdf#page=23) |
| CN-APT-0074 | 上海虹桥国际机场 | 上海市 | 上海市长宁区与闵行区交界处 | [中国民航局机场司指南](https://www.caac.gov.cn/XXGK/XXGK/GFXWJ/202404/P020240508538682913031.pdf#page=56) |
| CN-APT-0075 | 成都天府国际机场 | 成都市 | 四川省成都市代管简阳市芦葭镇（成都东部新区建设范围） | [中国民航局机场司指南](https://www.caac.gov.cn/XXGK/XXGK/GFXWJ/202404/P020240508538682913031.pdf#page=47) |
| CN-APT-0076 | 菏泽牡丹机场 | 菏泽市 | 山东省菏泽市定陶区孟海镇 | [生态环境部环评批复](https://www.mee.gov.cn/xxgk2018/xxgk/xxgk11/201805/t20180530_630006.html) |
| CN-APT-0080 | 鄂尔多斯伊金霍洛国际机场 | 鄂尔多斯 | 内蒙古自治区鄂尔多斯市伊金霍洛旗 | [国家税务总局内蒙古自治区税务局](https://neimenggu.chinatax.gov.cn/sjpd/eeds/gzdthhht/202602/t20260205_891152.html)；[伊金霍洛旗政府](https://www.yjhl.gov.cn/zwyw/bmdt_142797/202606/t20260612_3903190.html) |
| CN-APT-0089 | 济南遥墙国际机场 | 济南市 | 山东省济南市历城区遥墙镇 | [济南市生态环境局验收资料](https://jnepb.jinan.gov.cn/jnhbj/32512/13527/%E6%B5%8E%E5%8D%97%E9%81%A5%E5%A2%99%E5%9B%BD%E9%99%85%E6%9C%BA%E5%9C%BA%E6%8C%87%E5%BB%8A%E5%BB%BA%E8%AE%BE%E5%B7%A5%E7%A8%8B%E9%A1%B9%E7%9B%AE%E9%AA%8C%E6%94%B6%E4%BF%AE%E6%94%B9%E7%BB%88%E7%89%88.pdf) |
| CN-APT-0093 | 喀什徕宁国际机场 | 喀什 | 新疆维吾尔自治区喀什市机场路，东至乃则尔巴格镇徕宁村、西至迎宾大道街道科创社区 | [新疆维吾尔自治区民政厅标准地名公告](https://mzt.xinjiang.gov.cn/xjmzt/c112990/202308/0b901ff25eeb4abdb545a6bc983cd8e0.shtml) |
| CN-APT-0106 | 大庆萨尔图机场 | 大庆市 | 黑龙江省大庆市萨尔图区北部 | [首都机场集团](https://www.cah.com.cn/content/2023/01-24/7030485459545362432.html) |
| CN-APT-0107 | 通化三源浦机场 | 通化市 | 吉林省通化市柳河县三源浦镇 | [吉林省交通运输厅](https://jtyst.jl.gov.cn/tonghua/tzgg/202201/P020220224571857247646.pdf#page=21) |
| CN-APT-0125 | 南京禄口国际机场 | 南京市 | 江苏省南京市江宁区 | [中国南方航空机场信息页](https://csair.com/sg/zh/tourguide/airport_service/airports_info/domestic/18h96jr3m68us.shtml) |
| CN-APT-0169 | 青岛胶东国际机场 | 青岛市 | 山东省青岛市胶州市 | [青岛政务网](https://www.qingdao.gov.cn/zwgk/xxgk/bgt/ywfl/kagl/kagk/202010/t20201025_1831391.shtml) |


## 5. 重要边界与待办

- 上表是来源搜集工作底稿；其中标注“待确认”的主服务城市不能直接写入生产目录。
- AIP 镜像不是官方发布站点。最终归档时优先替换为官方 eAIP/CAAC 原始链接；如暂时只能取得镜像，必须保留其版本/生效日期并标注来源性质。
- 已确认的 20 条主服务城市映射不得覆盖或删除。
- 当前 data/airport-catalog.json 和 schema 尚无 administrativeLocation 字段。新增字段、层级结构、来源字段和兼容规则留待用户 V2 阶段二（技术架构）确定；本阶段不改正式代码或 schema。
- 不能因为本工作簿已有 55 条完整行政所在地来源，就将 270 个机场映射任务标记完成。
- 阶段一完成门槛：270/270 主服务城市均有来源，270/270 实际行政所在地均有来源，特殊跨界/多服务城市机场均有明确记录，并完成目录一致性复核。
- 阶段一完成后，按用户要求进入用户 V2 阶段二（技术架构研究）。这不等于进入正式代码开发；用户 V2 阶段三仍须等待明确授权语句“需求确认完成，开始开发”。


## 6. 第二批主服务城市映射已写入目录（2026-12-16）

已在 data/airport-catalog.json 新增 31 条有来源的主服务城市映射，保留原有 20 条，不覆盖既有已核验记录。

| Airport ID | 主服务城市 |
|---|---|
| CN-APT-0003 | 湘西土家族苗族自治州 |
| CN-APT-0004 | 安阳 |
| CN-APT-0005 | 朔州 |
| CN-APT-0006 | 邢台 |
| CN-APT-0008 | 昌吉回族自治州 |
| CN-APT-0010 | 铜仁 |
| CN-APT-0012 | 蚌埠 |
| CN-APT-0013 | 嘉兴 |
| CN-APT-0015 | 亳州 |
| CN-APT-0018 | 哈尔滨 |
| CN-APT-0019 | 长春 |
| CN-APT-0021 | 呼和浩特 |
| CN-APT-0022 | 太原 |
| CN-APT-0023 | 石家庄 |
| CN-APT-0024 | 西宁 |
| CN-APT-0027 | 西安 |
| CN-APT-0028 | 贵阳 |
| CN-APT-0031 | 拉萨 |
| CN-APT-0034 | 南宁 |
| CN-APT-0040 | 福州 |
| CN-APT-0043 | 常州 |
| CN-APT-0046 | 北京 |
| CN-APT-0048 | 张家界 |
| CN-APT-0050 | 延边朝鲜族自治州 |
| CN-APT-0052 | 呼伦贝尔 |
| CN-APT-0054 | 邯郸 |
| CN-APT-0063 | 丽江 |
| CN-APT-0066 | 桂林 |
| CN-APT-0067 | 宜昌 |
| CN-APT-0106 | 大庆 |
| CN-APT-0107 | 通化 |

数据提交： [048d1cb9d1b7e7e11c8e22ea521caca0c50a8b54](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/048d1cb9d1b7e7e11c8e22ea521caca0c50a8b54)。

### 本次结构校验

- 机场记录数：270。
- 唯一机场 ID：270。
- ID 顺序：CN-APT-0001 至 CN-APT-0270 连续。
- 主服务城市已核验：51/270。
- 主服务城市未核验：219/270，未核验记录保持 cityName=null、cityMappingSourceUrl=null。
- 已核验记录均有非空 cityName 和 HTTPS 来源链接。
- 未修改机场身份、定期航班状态、MSFS 场景标识或任何频率数据。
- 本次未修改代码或 JSON Schema；行政所在地字段仍留待用户 V2 阶段二确定结构。
- 对该精确提交未检索到 GitHub Actions push run，因此不能宣称 CI 已通过；本次仅记录上述结构校验结果。

当前全国映射仍未完成。主服务城市还差 219 条；实际行政所在地尚未结构化写入目录，工作簿来源研究为 46 条完整、5 条部分、1 条待核。


## 7. 第三批主服务城市映射与行政所在地研究（2026-12-16）

新增 3 条主服务城市映射并写入机场目录：
- CN-APT-0068 洛阳
- CN-APT-0072 宁波
- CN-APT-0093 喀什

数据提交：[e0177e5ff61a1bf216a3fc7ac8c2469bc47e23ab](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e0177e5ff61a1bf216a3fc7ac8c2469bc47e23ab)。

行政所在地来源同步新增：
- CN-APT-0072 宁波栎社机场：已找到海曙区石碶街道来源，计入完整来源。
- CN-APT-0068 洛阳北郊机场：目前只确认洛阳市北郊，具体区县边界待核，计入部分来源。
- CN-APT-0093 喀什徕宁机场：目前只确认喀什市级，县/街道级场址待核，计入部分来源。

当前主服务城市为 54/270 已核验、216/270 待核验；实际行政所在地研究为 50 条完整来源、7 条部分来源、1 条待核来源。以上数据仍未达到阶段一验收门槛。


## 8. CI 结果与后续约束（2026-12-16）

数据提交 e0177e5ff61a1bf216a3fc7ac8c2469bc47e23ab 对应 GitHub Actions：

- Run #95： [查看运行记录](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49650299117)
- Build demo and core：通过，0 warnings、0 errors。
- Core unit tests：失败，219 passed、1 failed、0 skipped。
- 失败测试：AirportCatalogue_OnlyStoresCityMappingsWithSourceEvidence。
- 断言差异：测试固定预期 20 条已核验城市映射，实际目录现为 54 条。
- 这不是机场目录结构校验发现的字段缺失；本轮独立结构检查仍确认 270 条记录、270 个唯一连续 ID，54 条已核验记录都有城市名和 HTTPS 来源，216 条未核验记录仍保持空值。
- 但 GitHub Actions 的最终结果是 **failure**，因此不得写成“CI 通过”，也不得将映射任务打勾。
- 由于用户 V2 阶段一明确不写正式代码，当前不修改测试代码来绕过或调整断言。将测试期望与数据目录基线同步列为后续正式开发阶段的待处理项；在用户授权前保持代码不变。


## 9. 第四批主服务城市与所在地证据（2026-12-16）

新增主服务城市映射：林芝、乌鲁木齐、淮安、菏泽、鄂尔多斯；目录现为 59/270 已核验，211/270 待核验。

新增所在地研究：
- CN-APT-0061 林芝米林机场：林芝市米林市，完整来源。
- CN-APT-0062 乌鲁木齐天山国际机场：乌鲁木齐市级来源已找到，区级位置待核，部分来源。
- CN-APT-0064 万州五桥机场：重庆市万州区，完整来源；主服务节点待确认。
- CN-APT-0070 连城冠豸山机场：龙岩市连城县，完整来源；主服务节点待确认。
- CN-APT-0073 淮安涟水机场：淮安市涟水县，完整来源。
- CN-APT-0076 菏泽牡丹机场：菏泽市定陶区孟海镇，完整来源。
- CN-APT-0080 鄂尔多斯伊金霍洛机场：鄂尔多斯市伊金霍洛旗，完整来源。
- CN-APT-0093 喀什徕宁机场：已用新疆民政厅标准地名公告升级为完整来源。

所在地研究累计：55 条完整来源、7 条部分来源、1 条待核来源。


## 10. 第五批证据与最新 CI 状态（2026-12-16）

### 最新主服务城市目录
- 主服务城市已核验：59/270。
- 尚未核验：211/270。
- 结构检查：270 条记录、270 个唯一连续 ID；59 条 verified 记录均有非空城市名和 HTTPS 来源；211 条 not-verified 记录的 cityName 与 cityMappingSourceUrl 均保持 null。
- 新增 5 条主服务城市映射的数据提交：[60ff6a9cce24a80bbd56a75dd34c88d9b31be3d7](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/60ff6a9cce24a80bbd56a75dd34c88d9b31be3d7)。
- 喀什徕宁机场的城市来源随后加强为新疆民政厅标准地名公告：[83ac1353501b1461f1a0836c4a525ef4923740d2](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/83ac1353501b1461f1a0836c4a525ef4923740d2)。

### 最新 GitHub Actions 结果
- Run #104：[查看](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49650834238)，failure。
- Run #105：[查看](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49650955870)，failure。
- 两次构建步骤均成功；Core 测试均为 219 passed、1 failed、0 skipped。
- 唯一失败仍是 AirportCatalogue_OnlyStoresCityMappingsWithSourceEvidence：测试写死 expected 20，实际目录为 59。
- 这属于测试基线未随目录数据扩展而更新；但 GitHub Actions 仍然是失败状态，不能打勾。
- 用户 V2 阶段一禁止正式代码开发，所以本阶段不修改测试代码、不绕过测试。将测试基线调整留待正式开发授权后执行。

### 当前行政所在地来源研究
累计 55 条完整来源、7 条部分来源、1 条待核来源。生产机场 JSON 仍未加入行政所在地字段；实际所在地先保存在本工作簿，字段结构待 V2 阶段二设计。


### Additional CI run #121
- Run #121: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49651457080 — failure.
- Release build succeeded; tests 219 passed, 1 failed, 0 skipped. Exact assertion: AirportCatalogue_OnlyStoresCityMappingsWithSourceEvidence expected 20, actual 59 (AirportCatalogTests.cs line 35).
- No code/test changes made during Stage 1.


## 11. 第六批主服务城市映射与行政所在地证据（2026-12-16）

### 新增主服务城市映射

本批新增 10 条主服务城市映射，均保留独立 HTTPS 来源，且只更新原先为 `not-verified` 的记录：

| Airport ID | 机场 | 主服务城市 | 城市证据 |
|---|---|---|---|
| CN-APT-0020 | 大连周水子国际机场 | 大连 | [中国南方航空机场信息](https://www.csair.com/tw/zh/tourguide/airport_service/airports_info/domestic/18h95q7cs5glv.shtml) |
| CN-APT-0025 | 银川河东国际机场 | 银川 | [中国南方航空机场信息](https://csair.com/sg/zh/tourguide/airport_service/airports_info/domestic/1chfi6dsulk6p.shtml) |
| CN-APT-0026 | 兰州中川国际机场 | 兰州 | [中国南方航空机场信息](https://www.csair.com/tw/zh/tourguide/airport_service/airports_info/domestic/1chcv9v76tcc1.shtml) |
| CN-APT-0038 | 赣州黄金机场 | 赣州 | [赣州市现代流通体系建设中长期规划](https://www.ganzhou.gov.cn/zfxxgk/c144158/202502/b98d0bd540de4fd183507eea7eb7c1ba.shtml) |
| CN-APT-0039 | 东营胜利机场 | 东营 | [山东省地方志·东营飞机场](https://shandong-chorography.org/database/g5/section/1/article/112/) |
| CN-APT-0041 | 安庆天柱山机场 | 安庆 | [中国民航局：海航集团与安庆市政府深化合作](https://www.caac.gov.cn/PHONE/XWZX/HYDT/200811/t20081124_17759.html) |
| CN-APT-0049 | 牡丹江海浪国际机场 | 牡丹江 | [首都机场集团机场介绍](https://www.cah.com.cn/content/2023/01-29/7030476855249473536.html) |
| CN-APT-0051 | 沈阳桃仙国际机场 | 沈阳 | [中国南方航空机场信息](https://www.csair.com/tw/zh/tourguide/airport_service/airports_info/domestic/18h96rcahn1di.shtml) |
| CN-APT-0053 | 运城盐湖国际机场 | 运城 | [运城市政府部门公开的机场公司资料](https://gxj.yuncheng.gov.cn/uploadfiles/202409/11/2024091116124197449456.pdf#page=2) |
| CN-APT-0056 | 中卫沙坡头机场 | 中卫 | [宁夏检察机关关于中卫沙坡头机场的调查通报](https://nx.jcy.gov.cn/hlxy/qwfb/202311/t20231106_791102.html) |

### 实际行政所在地证据更新

行政所在地与主服务城市分开记录；以下内容只写入本研究工作簿，未新增生产 JSON 字段：

- CN-APT-0020 大连周水子：部分证据。民航局维修单位批准清单列出机场公司在大连市甘井子区的地址；公司地址不能单独证明整个机场边界，继续寻找机场场址/规划原件。[民航局文件](https://www.caac.gov.cn/PHONE/XXGK_17/XXGK/GFXWJ/201511/P020151103347822063062.pdf#page=141)
- CN-APT-0025 银川河东：完整来源已在前批记录；机场位于银川市代管的灵武市临河乡。[中国南方航空机场信息](https://csair.com/sg/zh/tourguide/airport_service/airports_info/domestic/1chfi6dsulk6p.shtml)
- CN-APT-0026 兰州中川：完整来源。甘肃省生态环境主管部门公开资料记载机场位于兰州市北部永登县中川镇。[甘肃省生态环境部门项目资料](https://sthj.gansu.gov.cn/__local/4/9A/30/A39F83DCDB07C2E08BBAD8A4614_6C0B7A54_9D5C0A.pdf#page=12)
- CN-APT-0038 赣州黄金：完整来源。赣州市政府公开规划资料记载机场位于南康区凤岗镇峨眉村一带。[赣州市城市管理部门规划 PDF](https://cgj.ganzhou.gov.cn/gzscsgl/c102863/202201/609061e99f2a43bab31f884824803d79/files/53325c04b5304722bebe53304fffd21f.pdf#page=28)
- CN-APT-0039 东营胜利：部分证据。山东地方志记载机场在东营市政府驻地东北方向约 13 公里；地图服务将现址标至垦利区，但仍需政府或机场正式场址文件确认区县边界。[山东地方志](https://shandong-chorography.org/database/g5/section/1/article/112/)；[地图位置交叉核对](https://ditu.amap.com/place/B02220NX98)
- CN-APT-0041 安庆天柱山：部分证据。安庆市发改部门关于机场防洪治涝工程的批复转载资料记载项目位于大龙山南侧、宜秀区大桥街道北部；继续寻找该批复的官方原始发布页。[批复转载检索页](https://www.bidcenter.com.cn/zhaobiao/agencies_1158_340800_17/)
- CN-APT-0049 牡丹江海浪：完整来源。首都机场集团机场介绍记载机场位于牡丹江市西安区南部。[首都机场集团](https://www.cah.com.cn/content/2023/01-29/7030476855249473536.html)
- CN-APT-0051 沈阳桃仙：完整来源。南航机场信息页列出桃仙乡位置；沈阳市浑南区生态环境部门 2025 年批复进一步定位机场内南航基地项目至浑南区桃仙镇宁路村。[南航机场信息](https://www.csair.com/tw/zh/tourguide/airport_service/airports_info/domestic/18h96rcahn1di.shtml)；[沈阳市生态环境部门批复](https://sthjj.shenyang.gov.cn/zwgk/fdzdgknr/hjyxpjgs/jsxmhjyxpjwjspjdgg/202507/P020250718418578736560.pdf#page=1)
- CN-APT-0053 运城盐湖：完整来源。运城市工信部门公开的机场公司资料记载机场位于运城市东北方向陶村镇张孝村，距市中心 11.5 公里。[运城市政府部门资料](https://gxj.yuncheng.gov.cn/uploadfiles/202409/11/2024091116124197449456.pdf#page=2)
- CN-APT-0056 中卫沙坡头：部分证据。学术研究记载机场位于中卫市城区以北迎水镇姚滩村；宁夏检察机关资料确认机场属于中卫市检察机关调查范围，但仍需取得机场所在地政府的正式场址文件。[学术研究](https://cjournal.hep.com.cn/1003-4315/CN/10.13432/j.cnki.jgsau.2025.03.025)；[宁夏检察机关资料](https://nx.jcy.gov.cn/hlxy/qwfb/202311/t20231106_791102.html)

本批后，行政所在地来源研究累计 **60 条完整、10 条部分、1 条待核**。Dalian 的部分证据是既有记录的补强，不重复计数；Yinchuan 的完整证据为既有记录复核，不重复计数。

### 数据结构检查与 CI

- 机场身份记录：270/270；内部 ID 唯一且连续。
- 主服务城市：69/270 已核验；201/270 待核验。
- 所有 69 条已核验城市映射均有非空城市名称及 HTTPS 来源；201 条未核验记录仍保持 `cityName=null`、`cityMappingSourceUrl=null`。
- 目录版本：0.5.0；未增加行政所在地 schema 字段，未填写未经核验的 MSFS 场景标识或定期航班状态。
- 数据提交：[f8fc47fe51fbf2820261ccf291440d81d1c2a6be](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f8fc47fe51fbf2820261ccf291440d81d1c2a6be)。
- GitHub Actions run #126：[查看运行记录](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49654169415) — success；Release build 0 warnings、0 errors；220 passed、0 failed、0 skipped。

全国映射仍未完成。阶段一验收条件仍为 270/270 主服务城市与 270/270 实际行政所在地均有独立来源，并对跨界/多服务区域机场完成主节点复核。


## 12. 第七批主服务城市映射与行政所在地证据（2026-12-16）

### 新增主服务城市映射

本批新增 9 条主服务城市映射，均从原先 `not-verified` 记录更新，并保留独立 HTTPS 来源：

| Airport ID | 机场 | 主服务城市 | 城市证据 |
|---|---|---|---|
| CN-APT-0071 | 池州九华山机场 | 池州 | [安徽民航机场集团社会责任报告](https://www.anhuiairport.com/uploadfiles/CSR-2022.pdf#page=17) |
| CN-APT-0077 | 佳木斯松江国际机场 | 佳木斯 | [黑龙江省政府：佳木斯机场改扩建检查](https://www.hlj.gov.cn/hlj/c107858/202506/c00_31847613.shtml) |
| CN-APT-0081 | 大同云冈国际机场 | 大同 | [大同市政府交通信息](https://www.dt.gov.cn/english/comtra/202501/d37f3465142e4cfba927f94ac6649111.shtml) |
| CN-APT-0082 | 张家口宁远机场 | 张家口 | [中国民航局：宁远机场颁发运营许可证](https://www.caac.gov.cn/XWZX/DFDT/201306/t20130619_21863.html) |
| CN-APT-0083 | 库尔勒梨城机场 | 库尔勒 | [库尔勒市政府航线公告](https://www.xjkel.gov.cn/xjkrls/c110164/202610/bbe050df94244bc6bf22e2f491e9cbc5.shtml) |
| CN-APT-0084 | 连云港花果山国际机场 | 连云港 | [中国东方航空机场信息](https://globalgt.ceair.com/global/static/Announcement/TravelTips/AirportInformations/airportinfo/L_Ariport/) |
| CN-APT-0085 | 格尔木机场 | 格尔木 | [格尔木市政府机场运行信息](https://www.geermu.gov.cn/details?id=ff8080819526057b019ba192053906af) |
| CN-APT-0086 | 固原六盘山机场 | 固原 | [中国民航局：固原六盘山机场通航](https://www.caac.gov.cn/XWZX/HYDT/201006/t20100630_17006.html) |
| CN-APT-0088 | 汉中城固机场 | 汉中 | [汉中市交通运输局机场接驳公告](https://jt.hanzhong.gov.cn/hzjtj/kybc/202507/341d269cdbd04f4bb818e483eab771d0.shtml) |

### 实际行政所在地证据更新

本批行政所在地研究新增 6 条完整来源和 3 条部分来源：

- CN-APT-0071 池州九华山：完整。机场集团资料定位至安徽省池州市贵池区梅龙街道。[安徽民航机场集团](https://www.anhuiairport.com/uploadfiles/CSR-2022.pdf#page=17)
- CN-APT-0077 佳木斯松江：部分。佳木斯市东风区政府规划将机场改扩建列为本区交通工程；机场更名资料将场址细化至东风区松江乡，但该细化资料目前来自转载，仍需官方原始公告或机场土地文件。[东风区政府规划](https://www.jmsdf.gov.cn/dfq/c100037/202110/c04_71687.shtml)；[佳木斯市政府国土空间规划](https://www.jms.gov.cn/jms/c100090/202503/c04_41635.shtml)
- CN-APT-0081 大同云冈：完整。大同市政府交通指南明确地址为大同市云州区倍加造镇。[大同市政府](https://www.dt.gov.cn/english/comtra/202501/d37f3465142e4cfba927f94ac6649111.shtml)
- CN-APT-0082 张家口宁远：完整。首都机场集团传媒资料明确机场位于张家口市桥东区机场路。[首都机场集团传媒](https://www.cahm.cn/content/details3_3784.html)
- CN-APT-0083 库尔勒梨城：完整。库尔勒市政府资料记载机场位于库尔勒市西尼尔镇；官方城市规划资料确认西尼尔镇已由尉犁县划归库尔勒市管辖。[库尔勒市政府规划资料](https://www.xjkel.gov.cn/xjkrls/uploads/202206161409105hd2xrcb50g.pdf#page=123)；[库尔勒市政府行政区划沿革资料](https://www.xjkel.gov.cn/xjkrls/c110145/202312/d44e60e6bb124efdbfc1ef0d3d347961.shtml)
- CN-APT-0084 连云港花果山：完整。中国东方航空机场指南明确机场位于连云港市灌云县小伊镇。[中国东方航空](https://globalgt.ceair.com/global/static/Announcement/TravelTips/AirportInformations/airportinfo/L_Ariport/)
- CN-APT-0085 格尔木：部分。格尔木市政府城市总体规划图确认机场位于格尔木市中心城区西侧，但尚未取得可确认具体乡镇/街道的正式场址文件。[格尔木市政府城市总体规划](https://www.geermu.gov.cn/mn/uploads/file/20240408/20240408174221_834.pdf#page=2)
- CN-APT-0086 固原六盘山：部分。民航局资料确认机场距固原市区约 13 公里；公开报道给出原州区彭堡镇石碑村的更细位置，宁夏生态环境部门的相邻机场扩建/直升机坪项目资料可作交叉线索，但仍需机场本体正式场址文件最终确认。[中国民航局](https://www.caac.gov.cn/XWZX/HYDT/201006/t20100630_17006.html)；[宁夏生态环境部门项目资料](https://sthjt.nx.gov.cn/zwgk/hjpj_63348/hjyxpjsl/202507/P020250730628958668469.pdf#page=24)
- CN-APT-0088 汉中城固：完整。陕西省生态环境部门项目资料明确机场位于汉中市城固县柳林镇。[陕西省生态环境部门环评资料](https://sthjt.shaanxi.gov.cn/sy/gs/202309/P020241011617543651759.pdf#page=73)

### 当前数据与验证

- 机场身份记录：270/270。
- 主服务城市：87/270 已核验；183/270 待核验。
- 行政所在地来源研究：66 条完整、13 条部分、1 条待核。
- 目录版本：0.6.0；所有已核验城市映射保留 HTTPS 来源；未核验城市字段保持 null。
- 数据提交：[858706a06fb769deeb4212db23b51c4d9a2c9de7](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/858706a06fb769deeb4212db23b51c4d9a2c9de7)。
- GitHub Actions run #128：[查看运行记录](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49654968389) — success；Release build 0 warnings、0 errors；220 passed、0 failed、0 skipped。

### 明确保留的未决项

- CN-APT-0078 白山长白山机场：机场物理位置在白山市抚松县，但主服务节点可能涉及白山市与长白山旅游区；本轮不擅自将“白山”或“长白山”定为唯一主服务城市，等待城市/ACC 节点规则复核。
- CN-APT-0079 锦州锦州湾机场：尚未取得足够的独立主服务城市来源，本轮保持未核验。
- 其余 183 条未核验记录继续保持 null，不从机场名称推断。

全国映射仍未完成；阶段一仍要求全部 270 条主服务城市和全部 270 条实际行政所在地分别取得来源并交叉核验。


## 13. 第八批主服务城市映射与行政所在地证据（2026-12-16）

### 新增主服务城市映射

本批新增 10 条主服务城市映射，均从原先 `not-verified` 记录更新，并保留独立 HTTPS 来源：

| Airport ID | 机场 | 主服务城市 | 城市证据 |
|---|---|---|---|
| CN-APT-0091 | 襄阳刘集机场 | 襄阳 | [中国南方航空机场信息](https://www.csair.com/au/zh/tourguide/airport_service/airports_info/domestic/1ch4pprv3sluu.shtml) |
| CN-APT-0092 | 绵阳南郊机场 | 绵阳 | [中国国际航空机场信息](https://m.airchina.com.cn/ac/c/invoke/bdgl/mig%40pgzhcn) |
| CN-APT-0097 | 珠海金湾机场 | 珠海 | [珠海机场官方简介](https://www.zhairport.com/about/index.html) |
| CN-APT-0098 | 北海福成机场 | 北海 | [广西机场管理集团机场简介](https://cont.airport.gx.cn/html/xsgs/bhjc/) |
| CN-APT-0099 | 衡阳南岳机场 | 衡阳 | [湖南机场集团机场简介](https://www.hunanairport.cn/content/hyAirPort.html) |
| CN-APT-0100 | 南阳姜营机场 | 南阳 | [南阳市人民政府答复](https://www.nanyang.gov.cn/2021/11-23/319571.html) |
| CN-APT-0101 | 景德镇罗家机场 | 景德镇 | [景德镇市人民政府机场介绍](https://jdz.gov.cn/zjcd/mljdz/sj/t934005.shtml) |
| CN-APT-0102 | 泉州晋江国际机场 | 泉州 | [福建省商务厅：泉州机场航线与城市服务](https://swt.fujian.gov.cn/xxgk/jgzn/jgcs/kaglc/zwdt/202607/t20260702_7170747.htm) |
| CN-APT-0104 | 衢州机场 | 衢州 | [浙江省机场集团机场介绍](https://www.zjairports.com/newMember.html) |
| CN-APT-0113 | 常德桃花源机场 | 常德 | [湖南机场集团机场简介](https://www.hunanairport.cn/content/cdAirPort.html) |

### 实际行政所在地证据更新

本批行政所在地研究新增 6 条完整来源和 4 条部分来源：

- CN-APT-0091 襄阳刘集：部分。南航机场信息确认场址在襄阳市襄州区刘集机场；“刘集街道”细化目前仅有二级转载资料，继续寻找襄州区政府或机场土地/规划原件。[南航机场信息](https://www.csair.com/au/zh/tourguide/airport_service/airports_info/domestic/1ch4pprv3sluu.shtml)；[街道级交叉资料](https://xf.bendibao.com/news/2021129/11499.shtm)
- CN-APT-0092 绵阳南郊：部分。国航机场信息确认机场位于绵阳市；地图资料显示涪城区南郊机场东路，但尚未取得政府/机场正式场址文件确认区级边界。[中国国际航空](https://m.airchina.com.cn/ac/c/invoke/bdgl/mig%40pgzhcn)；[地图交叉核对](https://www.amap.com/place/B033002WUN)
- CN-APT-0097 珠海金湾：完整。珠海机场官方简介确认机场位于珠海市金湾区金海中路；珠海市生态环境部门项目公示进一步确认三灶镇金海中路南侧的机场周边位置。[珠海机场](https://www.zhairport.com/about/index.html)；[珠海市生态环境局](https://ssthjj.zhuhai.gov.cn/zxfw/xmgsgg/spqgs/content/post_3786349.html)
- CN-APT-0098 北海福成：完整。广西机场管理集团北海机场公司公告列明办公楼地址为北海市银海区福成镇北海福成机场。[北海福成机场公司公告](https://bh.airport.gx.cn/html/zbcg/370.html)
- CN-APT-0099 衡阳南岳：完整。湖南机场集团明确机场位于衡南县云集镇。[湖南机场集团](https://www.hunanairport.cn/content/hyAirPort.html)
- CN-APT-0100 南阳姜营：部分。南阳市政府答复明确机场位于南阳市城乡一体化示范区；该示范区为功能区表述，尚需补齐正式行政区/乡镇场址边界。[南阳市人民政府](https://www.nanyang.gov.cn/2021/11-23/319571.html)
- CN-APT-0101 景德镇罗家：完整。景德镇市政府明确机场位于景德镇市浮梁县洪源镇罗家村。[景德镇市人民政府](https://jdz.gov.cn/zjcd/mljdz/sj/t934005.shtml)
- CN-APT-0102 泉州晋江：部分。晋江市政府批准的机场片区控规调整涉及青阳街道东部及新塘街道北部，但该规划调整地块不能直接等同机场全部物理边界；继续核验机场用地红线。[晋江市人民政府](https://www.jinjiang.gov.cn/xxgk/zfxxgkzl/ml/03/202507/t20250714_3189621.htm)
- CN-APT-0104 衢州：完整。衢通控股发布的机场改扩建环评公示明确场址为衢州市柯城区城北机场路沙湾村。[衢通控股](https://www.zjqzjt.com/news.aspx?id=20&newsid=1622)
- CN-APT-0113 常德桃花源：完整。湖南机场集团明确机场位于常德市鼎城区斗姆湖社区。[湖南机场集团](https://www.hunanairport.cn/content/cdAirPort.html)

### 当前数据与验证

- 机场身份记录：270/270。
- 主服务城市：88/270 已核验；182/270 待核验。
- 行政所在地来源研究：72 条完整、17 条部分、1 条待核。
- 目录版本：0.7.0；所有已核验城市映射保留 HTTPS 来源；未核验城市字段保持 null。
- 数据提交：[672725b7f5cee5e607e11d94d1e6cdfa3323760a](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/672725b7f5cee5e607e11d94d1e6cdfa3323760a)。
- GitHub Actions run #131：[查看运行记录](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49655727977) — success；Release build 0 warnings、0 errors；220 passed、0 failed、0 skipped。

全国映射仍未完成。阶段一仍要求全部 270 条主服务城市和全部 270 条实际行政所在地分别取得来源并交叉核验。
