using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Validates the official airport identity registry without inferring city, schedule or simulator data.
/// This validator never reads or creates radio-frequency assignments.
/// </summary>
public sealed class AirportCatalogValidator
{
    private static readonly HashSet<string> ValidRegions = new(StringComparer.Ordinal)
    {
        "华北地区", "东北地区", "华东地区", "中南地区", "西南地区", "西北地区", "新疆地区"
    };

    private static readonly HashSet<string> ValidProvinces = new(StringComparer.Ordinal)
    {
        "北京", "天津", "河北", "山西", "内蒙古", "辽宁", "吉林", "黑龙江",
        "上海", "江苏", "浙江", "安徽", "福建", "江西", "山东", "河南",
        "湖北", "湖南", "广东", "广西", "海南", "重庆", "四川", "贵州",
        "云南", "西藏", "陕西", "甘肃", "青海", "宁夏", "新疆"
    };

    public AirportCatalogValidationResult Validate(AirportCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var issues = new List<AirportCatalogIssue>();
        void Add(string code, string path, string message, AirportCatalogIssueSeverity severity = AirportCatalogIssueSeverity.Error) =>
            issues.Add(new AirportCatalogIssue(code, severity, path, message));

        if (catalog.SchemaVersion != 1)
            Add("SCHEMA_VERSION_UNSUPPORTED", "schemaVersion", "当前仅支持机场目录 schemaVersion=1。");
        if (string.IsNullOrWhiteSpace(catalog.CatalogId))
            Add("CATALOG_ID_REQUIRED", "catalogId", "机场目录必须具有 catalogId。");
        if (string.IsNullOrWhiteSpace(catalog.CatalogVersion))
            Add("CATALOG_VERSION_REQUIRED", "catalogVersion", "机场目录必须具有 catalogVersion。");
        if (!string.Equals(catalog.Origin, "airport-identity-reference-only", StringComparison.Ordinal))
            Add("INVALID_CATALOG_ORIGIN", "origin", "机场身份目录必须标记为 airport-identity-reference-only。");
        if (!string.Equals(catalog.FrequencyDataOrigin, "project-authored-fictional", StringComparison.Ordinal))
            Add("INVALID_FREQUENCY_DATA_ORIGIN", "frequencyDataOrigin", "频率数据来源必须标记为项目原创模拟数据。");

        if (catalog.Scope is null)
        {
            Add("SCOPE_REQUIRED", "scope", "必须配置机场目录范围。");
        }
        else
        {
            if (!string.Equals(catalog.Scope.Territory, "中国大陆", StringComparison.Ordinal))
                Add("INVALID_TERRITORY", "scope/territory", "本目录只包含中国大陆运输机场。");
            if (catalog.Scope.BaselineDate != new DateOnly(2025, 12, 31))
                Add("INVALID_BASELINE_DATE", "scope/baselineDate", "当前机场名录基线日期应为 2025-12-31。");
        }

        if (catalog.Baseline is null)
        {
            Add("BASELINE_REQUIRED", "baseline", "必须配置机场数量基线。");
        }
        else
        {
            if (catalog.Baseline.LicensedTransportAirportCount != 270)
                Add("UNEXPECTED_LICENSED_AIRPORT_BASELINE", "baseline/licensedTransportAirportCount", "当前已确认的颁证运输机场基线为 270。");
            if (catalog.Baseline.ScheduledServiceAirportCount != 266)
                Add("UNEXPECTED_SCHEDULED_SERVICE_BASELINE", "baseline/scheduledServiceAirportCount", "当前已确认的定期航班通航机场基线为 266。");
            if (catalog.Baseline.ScheduledServiceAirportCount > catalog.Baseline.LicensedTransportAirportCount)
                Add("INVALID_BASELINE_COUNTS", "baseline", "定期航班机场数不能大于颁证运输机场数。");
        }

        if (catalog.Source is null)
        {
            Add("SOURCE_REQUIRED", "source", "必须记录机场名录来源。");
        }
        else
        {
            if (!string.Equals(catalog.Source.Agency, "中国民用航空局", StringComparison.Ordinal))
                Add("UNEXPECTED_SOURCE_AGENCY", "source/agency", "机场身份名录必须来自中国民用航空局。");
            if (catalog.Source.SnapshotAsOf != new DateOnly(2025, 12, 31))
                Add("SOURCE_SNAPSHOT_MISMATCH", "source/snapshotAsOf", "来源快照日期必须为 2025-12-31。");
            if (catalog.Source.ListPageCount != 27 || catalog.Source.RecordsPerPage != 10)
                Add("SOURCE_PAGINATION_MISMATCH", "source", "本次名录来源应为 27 页，每页 10 条记录。");
            if (string.IsNullOrWhiteSpace(catalog.Source.AirportListUrl)
                || string.IsNullOrWhiteSpace(catalog.Source.StatisticsUrl))
                Add("SOURCE_URL_REQUIRED", "source", "必须保留机场名录和统计公报来源链接。");
        }

        if (catalog.FrequencyPolicy is null)
        {
            Add("FREQUENCY_POLICY_REQUIRED", "frequencyPolicy", "必须保留原创频率数据策略。");
        }
        else
        {
            if (!string.Equals(catalog.FrequencyPolicy.Origin, "project-authored-fictional", StringComparison.Ordinal))
                Add("REAL_FREQUENCY_ORIGIN_FORBIDDEN", "frequencyPolicy/origin", "项目频率必须为原创模拟数据。");
            if (catalog.FrequencyPolicy.CopyRealFrequencies || catalog.FrequencyPolicy.ImportRealFrequencyTables)
                Add("REAL_FREQUENCY_IMPORT_FORBIDDEN", "frequencyPolicy", "禁止复制或导入真实民航频率。");
            if (!string.Equals(catalog.FrequencyPolicy.FrequencyMasterPath, "data/frequency-plan.json", StringComparison.Ordinal))
                Add("FREQUENCY_MASTER_PATH_MISMATCH", "frequencyPolicy/frequencyMasterPath", "频率主数据必须使用 data/frequency-plan.json。");
        }

        var records = catalog.AirportRecords ?? [];
        var expectedCount = catalog.Baseline?.LicensedTransportAirportCount ?? 270;
        if (records.Count != expectedCount)
            Add("AIRPORT_RECORD_COUNT_MISMATCH", "airportRecords", $"机场档案数为 {records.Count}，预期为 {expectedCount}。");

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names = new HashSet<string>(StringComparer.Ordinal);
        var cityPending = false;
        var schedulePending = false;
        var simulatorPending = false;

        for (var index = 0; index < records.Count; index++)
        {
            var airport = records[index];
            var path = $"airportRecords/{index}";

            var expectedId = $"CN-APT-{index + 1:0000}";
            if (!string.Equals(airport.Id, expectedId, StringComparison.Ordinal))
                Add("AIRPORT_ID_SEQUENCE_INVALID", $"{path}/id", $"按来源顺序预期 ID 为 {expectedId}。");
            if (!ids.Add(airport.Id))
                Add("DUPLICATE_AIRPORT_ID", $"{path}/id", $"机场 ID '{airport.Id}' 重复。");
            if (string.IsNullOrWhiteSpace(airport.AirportName))
                Add("AIRPORT_NAME_REQUIRED", $"{path}/airportName", "机场名称不能为空。");
            else if (!names.Add(airport.AirportName))
                Add("DUPLICATE_AIRPORT_NAME", $"{path}/airportName", $"机场名称 '{airport.AirportName}' 重复。");

            if (!ValidProvinces.Contains(airport.ProvinceOrMunicipality))
                Add("INVALID_PROVINCE", $"{path}/provinceOrMunicipality", $"省级行政区 '{airport.ProvinceOrMunicipality}' 不在允许列表中。");
            if (!ValidRegions.Contains(airport.CaacRegion))
                Add("INVALID_CAAC_REGION", $"{path}/caacRegion", $"民航地区分类 '{airport.CaacRegion}' 不在允许列表中。");
            if (!string.Equals(airport.AirportStatus, "licensed-transport-airport", StringComparison.Ordinal))
                Add("INVALID_AIRPORT_STATUS", $"{path}/airportStatus", "该目录中的机场必须是名录列示的颁证运输机场。");

            if (airport.ScheduledServiceStatus is not ("scheduled-service" or "no-scheduled-service" or "not-individually-verified"))
                Add("INVALID_SCHEDULED_SERVICE_STATUS", $"{path}/scheduledServiceStatus", "定期航班状态值无效。");
            if (airport.ScheduledServiceStatus == "not-individually-verified")
                schedulePending = true;

            if (airport.CityMappingStatus is not ("not-verified" or "verified"))
                Add("INVALID_CITY_MAPPING_STATUS", $"{path}/cityMappingStatus", "城市映射状态值无效。");
            if (airport.CityMappingStatus == "verified")
            {
                if (string.IsNullOrWhiteSpace(airport.CityName))
                    Add("VERIFIED_CITY_NAME_REQUIRED", $"{path}/cityName", "已核验的城市映射必须提供非空城市名称。");
                if (!Uri.TryCreate(airport.CityMappingSourceUrl, UriKind.Absolute, out var citySourceUri)
                    || citySourceUri.Scheme is not ("http" or "https"))
                    Add("CITY_MAPPING_SOURCE_REQUIRED", $"{path}/cityMappingSourceUrl", "已核验的城市映射必须提供 HTTP(S) 来源链接。");
            }
            else
            {
                cityPending = true;
                if (airport.CityName is not null || airport.CityMappingSourceUrl is not null)
                    Add("UNVERIFIED_CITY_MAPPING_DATA", $"{path}/cityName", "未核验城市映射必须保持城市名称和来源链接为空。");
            }

            if (airport.SimulatorMatchStatus is not ("not-verified" or "verified-match" or "no-match"))
                Add("INVALID_SIMULATOR_MATCH_STATUS", $"{path}/simulatorMatchStatus", "模拟器匹配状态值无效。");
            if (airport.SimulatorMatchStatus == "verified-match" && string.IsNullOrWhiteSpace(airport.SimulatorAirportIdent))
                Add("SIMULATOR_IDENT_REQUIRED", $"{path}/simulatorAirportIdent", "匹配成功的机场必须提供经验证的模拟器标识。");
            if (airport.SimulatorMatchStatus != "verified-match" && airport.SimulatorAirportIdent is not null)
                Add("UNVERIFIED_SIMULATOR_IDENT", $"{path}/simulatorAirportIdent", "未验证的机场不能预填模拟器标识。");
            if (airport.SimulatorMatchStatus == "not-verified")
                simulatorPending = true;

            var expectedPage = (index / 10) + 1;
            if (airport.SourcePageNumber != expectedPage)
                Add("SOURCE_PAGE_NUMBER_MISMATCH", $"{path}/sourcePageNumber", $"按目录顺序该记录应来自第 {expectedPage} 页。");
            var expectedUrl = expectedPage == 1
                ? "https://www.caac.gov.cn/GYMH/MHGK/MYJC/"
                : $"https://www.caac.gov.cn/GYMH/MHGK/MYJC/index_{expectedPage - 1}.html";
            if (!string.Equals(airport.SourcePageUrl, expectedUrl, StringComparison.Ordinal))
                Add("SOURCE_PAGE_URL_MISMATCH", $"{path}/sourcePageUrl", "来源页面 URL 与页码不一致。");
        }

        if (cityPending)
            Add("CITY_MAPPING_PENDING", "airportRecords/cityName", "机场身份已登记；城市归属仍需逐项核验后再接入城市终端和 ACC。", AirportCatalogIssueSeverity.Warning);
        if (schedulePending)
            Add("SCHEDULED_SERVICE_STATUS_PENDING", "airportRecords/scheduledServiceStatus", "官方统计确认 266 个机场有定期航班，但当前名录没有逐机场标注；未核验的记录不会被猜测。", AirportCatalogIssueSeverity.Warning);
        if (simulatorPending)
            Add("SIMULATOR_MATCH_PENDING", "airportRecords/simulatorAirportIdent", "MSFS 场景标识尚未逐机场验证；未验证记录不会预填 ICAO/场景代码。", AirportCatalogIssueSeverity.Warning);

        return new AirportCatalogValidationResult(issues);
    }
}
