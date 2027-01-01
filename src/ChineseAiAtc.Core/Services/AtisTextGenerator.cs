using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 确定性 ATIS 通播文本生成（中文 + 英文）。
/// 结构参考 OpenFrequency（MIT）atis_generator 的播报组织方式，本实现为独立 C# 编写。
/// </summary>
public static class AtisTextGenerator
{
    private static readonly string[] LetterWords =
    {
        "Alfa", "Bravo", "Charlie", "Delta", "Echo", "Foxtrot", "Golf", "Hotel",
        "India", "Juliett", "Kilo", "Lima", "Mike", "November", "Oscar", "Papa",
        "Quebec", "Romeo", "Sierra", "Tango", "Uniform", "Victor", "Whiskey",
        "X-ray", "Yankee", "Zulu"
    };

    private static readonly string[] LetterWordsChinese =
    {
        "阿尔法", "布拉沃", "查理", "德尔塔", "埃科", "福克斯", "高尔夫", "霍特",
        "印第亚", "朱丽叶", "基洛", "利马", "迈克", "诺文伯", "奥斯卡", "帕帕",
        "魁北克", "罗密欧", "塞拉", "坦戈", "尤尼弗", "维克托", "威士忌",
        "X 光", "洋基", "祖鲁"
    };

    /// <summary>生成指定天气与跑道信息下的 ATIS 中英文播报文本。</summary>
    public static AtisTextResult Generate(AtisWeatherInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var letter = char.ToUpperInvariant(input.InformationLetter);
        var index = letter is >= 'A' and <= 'Z' ? letter - 'A' : 0;
        var word = LetterWords[index];
        var wordZh = LetterWordsChinese[index];
        var infoLetter = (char)('A' + index);

        var windZh = FormatWindChinese(input);
        var windEn = FormatWindEnglish(input);
        var visibilityZh = FormatVisibilityChinese(input.VisibilityMeters);
        var visibilityEn = FormatVisibilityEnglish(input.VisibilityMeters);
        var qnh = input.QnhHectopascals;
        var runway = string.IsNullOrWhiteSpace(input.ActiveRunway) ? "—" : input.ActiveRunway.Trim();

        var zh = new List<string>
        {
            $"{input.Icao} {input.AirportName}情报通播{wordZh}（{infoLetter}），观测时间 {input.ObservationTimeUtc} 世界协调时。",
            $"{windZh}。",
            $"{visibilityZh}。",
            $"云况：{NullToDash(input.CloudSummary)}。",
            $"温度 {input.TemperatureCelsius} 摄氏度，露点 {input.DewPointCelsius} 摄氏度，修正海压 {qnh} 百帕。",
            $"使用跑道 {runway}。"
        };
        if (!string.IsNullOrWhiteSpace(input.HoldingPoint)) zh.Add($"等待点 {input.HoldingPoint}。");
        if (!string.IsNullOrWhiteSpace(input.Trend)) zh.Add($"形势：{input.Trend}。");
        if (!string.IsNullOrWhiteSpace(input.Remark)) zh.Add($"备注：{input.Remark}。");
        zh.Add($"请复诵情报通播{wordZh}。");

        var en = new List<string>
        {
            $"{input.Icao} {input.AirportName} information {word}, observed {input.ObservationTimeUtc} UTC.",
            $"{windEn}.",
            $"{visibilityEn}.",
            $"Cloud: {NullToDash(input.CloudSummaryEnglish)}.",
            $"Temperature {input.TemperatureCelsius} degrees Celsius, dew point {input.DewPointCelsius}, QNH {qnh} hectopascals.",
            $"Runway {(runway == "—" ? "not reported" : runway)} in use."
        };
        if (!string.IsNullOrWhiteSpace(input.HoldingPoint)) en.Add($"Holding point {input.HoldingPoint}.");
        if (!string.IsNullOrWhiteSpace(input.Trend)) en.Add($"Trend: {input.Trend}.");
        if (!string.IsNullOrWhiteSpace(input.Remark)) en.Add($"Remark: {input.Remark}.");
        en.Add($"Acknowledge information {word}.");

        return new AtisTextResult
        {
            ChineseText = string.Join(string.Empty, zh),
            EnglishText = string.Join(" ", en),
            LetterWord = word
        };
    }

    private static string FormatWindChinese(AtisWeatherInput input)
    {
        if (input.WindSpeedMetersPerSecond == 0 && input.WindDirectionDegrees == 0)
            return "静风";
        var text = $"风向 {input.WindDirectionDegrees:000} 度，风速 {input.WindSpeedMetersPerSecond} 米每秒";
        if (input.WindGustMetersPerSecond is int gust && gust > 0)
            text += $"，阵风 {gust} 米每秒";
        return text;
    }

    private static string FormatWindEnglish(AtisWeatherInput input)
    {
        if (input.WindSpeedMetersPerSecond == 0 && input.WindDirectionDegrees == 0)
            return "Wind calm";
        var text = $"Wind {input.WindDirectionDegrees:000} degrees at {input.WindSpeedMetersPerSecond} meters per second";
        if (input.WindGustMetersPerSecond is int gust && gust > 0)
            text += $", gusting {gust} meters per second";
        return text;
    }

    private static string FormatVisibilityChinese(int meters)
    {
        if (meters >= 10000) return "能见度 10 公里以上";
        if (meters >= 1000) return $"能见度 {meters / 1000.0:0.0} 公里";
        return $"能见度 {meters} 米";
    }

    private static string FormatVisibilityEnglish(int meters)
    {
        if (meters >= 10000) return "Visibility 10 kilometers or more";
        if (meters >= 1000) return $"Visibility {meters / 1000.0:0.0} kilometers";
        return $"Visibility {meters} meters";
    }

    private static string NullToDash(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "—" : value;
}
