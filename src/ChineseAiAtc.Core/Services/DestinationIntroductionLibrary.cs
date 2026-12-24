using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Project-authored destination introductions. The library is deliberately small and
/// contains no imported city/landmark text; missing destinations are skipped by the
/// introduction service rather than filled with guessed copy.
/// </summary>
public sealed class DestinationIntroductionLibrary
{
    private readonly Dictionary<string, DestinationIntroductionScript> _scripts =
        new(StringComparer.Ordinal);

    public DestinationIntroductionLibrary(IEnumerable<DestinationIntroductionScript> scripts)
    {
        ArgumentNullException.ThrowIfNull(scripts);
        foreach (var script in scripts)
        {
            if (script is null)
                throw new ArgumentException("Destination introduction scripts cannot be null.", nameof(scripts));
            var key = Normalize(script.DestinationIcao);
            if (key is null)
                throw new ArgumentException("Destination ICAO must be four ASCII letters.", nameof(scripts));
            if (string.IsNullOrWhiteSpace(script.CityName)
                || script.Landmarks is null
                || script.Landmarks.Count == 0
                || script.Landmarks.Any(string.IsNullOrWhiteSpace)
                || string.IsNullOrWhiteSpace(script.ChineseText)
                || string.IsNullOrWhiteSpace(script.EnglishText))
            {
                throw new ArgumentException("Destination script is incomplete.", nameof(scripts));
            }
            if (!_scripts.TryAdd(key, script with { DestinationIcao = key }))
                throw new ArgumentException($"Duplicate destination ICAO: {key}.", nameof(scripts));
        }
    }

    public static DestinationIntroductionLibrary CreateDefault()
    {
        static DestinationIntroductionScript Script(
            string icao, string city, string landmarks, string chinese, string english)
        {
            return new DestinationIntroductionScript
            {
                DestinationIcao = icao,
                CityName = city,
                Landmarks = landmarks.Split('、', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                ChineseText = chinese,
                EnglishText = english
            };
        }

        return new DestinationIntroductionLibrary(new[]
        {
            Script("ZBAA", "北京", "故宫、天安门、颐和园",
                "尊敬的旅客，我们即将抵达北京。北京拥有故宫、天安门和颐和园等城市景观。请系好安全带，祝您旅途愉快。",
                "Ladies and gentlemen, we are arriving in Beijing. Beijing is home to the Forbidden City, Tiananmen Square and the Summer Palace. Please keep your seat belt fastened. We wish you a pleasant stay."),
            Script("ZSPD", "上海", "外滩、东方明珠、黄浦江",
                "尊敬的旅客，我们即将抵达上海。上海拥有外滩、东方明珠和缓缓流淌的黄浦江等城市景观。请系好安全带，祝您旅途愉快。",
                "Ladies and gentlemen, we are arriving in Shanghai. The city is known for the Bund, the Oriental Pearl Tower and the Huangpu River. Please keep your seat belt fastened. We wish you a pleasant stay."),
            Script("ZGGG", "广州", "广州塔、珠江、陈家祠",
                "尊敬的旅客，我们即将抵达广州。广州拥有广州塔、珠江和岭南建筑陈家祠等城市景观。请系好安全带，祝您旅途愉快。",
                "Ladies and gentlemen, we are arriving in Guangzhou. The city is known for Canton Tower, the Pearl River and the Chen Clan Ancestral Hall. Please keep your seat belt fastened. We wish you a pleasant stay."),
            Script("ZUUU", "成都", "锦里、宽窄巷子、大熊猫繁育研究基地",
                "尊敬的旅客，我们即将抵达成都。成都是锦里、宽窄巷子和大熊猫繁育研究基地所在的城市。请系好安全带，祝您旅途愉快。",
                "Ladies and gentlemen, we are arriving in Chengdu. Chengdu is home to Jinli, the Wide and Narrow Alleys and the panda research base. Please keep your seat belt fastened. We wish you a pleasant stay."),
            Script("ZLXY", "西安", "古城墙、大雁塔、钟楼",
                "尊敬的旅客，我们即将抵达西安。西安拥有古城墙、大雁塔和钟楼等历史景观。请系好安全带，祝您旅途愉快。",
                "Ladies and gentlemen, we are arriving in Xi'an. The city is known for its ancient city wall, the Giant Wild Goose Pagoda and the Bell Tower. Please keep your seat belt fastened. We wish you a pleasant stay.")
        });
    }

    public IReadOnlyList<DestinationIntroductionScript> Scripts => _scripts.Values.ToArray();

    public bool TryGet(string? destinationIcao, out DestinationIntroductionScript script)
    {
        var key = Normalize(destinationIcao);
        if (key is not null && _scripts.TryGetValue(key, out var found))
        {
            script = found;
            return true;
        }
        script = null!;
        return false;
    }

    private static string? Normalize(string? value)
    {
        var trimmed = value?.Trim().ToUpperInvariant();
        if (trimmed is null || trimmed.Length != 4 || trimmed.Any(c => c < 'A' || c > 'Z'))
            return null;
        return trimmed;
    }
}
