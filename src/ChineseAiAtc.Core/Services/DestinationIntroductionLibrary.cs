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
                "尊敬的旅客，我们的航班即将抵达北京。北京是中国的首都，拥有故宫、天安门和颐和园等著名历史地标。请您调直座椅靠背，收起小桌板，系好安全带；飞机完全停稳后，请听从客舱乘务员安排取回随身行李。感谢您选择本次航班，祝您在北京度过愉快的时光。",
                "Ladies and gentlemen, we are arriving in Beijing. Beijing is the capital of China and is home to the Forbidden City, Tiananmen Square and the Summer Palace. Please return your seat back to the upright position, stow your tray table, and fasten your seat belt. After the aircraft comes to a complete stop, please follow the cabin crew's instructions when retrieving your carry-on baggage. Thank you for flying with us, and we wish you a pleasant stay in Beijing."),
            Script("ZSPD", "上海", "外滩、东方明珠、黄浦江",
                "尊敬的旅客，我们的航班即将抵达上海。上海是一座沿江而建的国际化城市，外滩、东方明珠和黄浦江共同构成了独特的城市景观。请您调直座椅靠背，收起小桌板，系好安全带；飞机完全停稳后，请听从客舱乘务员安排取回随身行李。感谢您选择本次航班，祝您旅途愉快。",
                "Ladies and gentlemen, we are arriving in Shanghai. Shanghai is a major international city on the river, known for the Bund, the Oriental Pearl Tower and the Huangpu River. Please return your seat back to the upright position, stow your tray table, and fasten your seat belt. After the aircraft comes to a complete stop, please follow the cabin crew's instructions when retrieving your carry-on baggage. Thank you for flying with us, and we wish you a pleasant stay."),
            Script("ZGGG", "广州", "广州塔、珠江、陈家祠",
                "尊敬的旅客，我们的航班即将抵达广州。广州是一座充满活力的南方城市，广州塔、珠江两岸的景色以及陈家祠的岭南建筑都值得您驻足欣赏。请您调直座椅靠背，收起小桌板，系好安全带；飞机完全停稳后，请听从客舱乘务员安排取回随身行李。感谢您选择本次航班，祝您在广州行程顺利。",
                "Ladies and gentlemen, we are arriving in Guangzhou. Guangzhou is a vibrant southern city known for Canton Tower, the scenery along the Pearl River and the Lingnan architecture of the Chen Clan Ancestral Hall. Please return your seat back to the upright position, stow your tray table, and fasten your seat belt. After the aircraft comes to a complete stop, please follow the cabin crew's instructions when retrieving your carry-on baggage. Thank you for flying with us, and we wish you a pleasant stay in Guangzhou."),
            Script("ZUUU", "成都", "锦里、宽窄巷子、大熊猫繁育研究基地",
                "尊敬的旅客，我们的航班即将抵达成都。成都是一座兼具历史街区与现代生活气息的城市，锦里、宽窄巷子和大熊猫繁育研究基地都是当地具有代表性的去处。请您调直座椅靠背，收起小桌板，系好安全带；飞机完全停稳后，请听从客舱乘务员安排取回随身行李。感谢您选择本次航班，祝您在成都度过愉快的时光。",
                "Ladies and gentlemen, we are arriving in Chengdu. Chengdu combines historic neighborhoods with modern city life, and is known for Jinli, the Wide and Narrow Alleys and the panda research base. Please return your seat back to the upright position, stow your tray table, and fasten your seat belt. After the aircraft comes to a complete stop, please follow the cabin crew's instructions when retrieving your carry-on baggage. Thank you for flying with us, and we wish you a pleasant stay in Chengdu."),
            Script("ZLXY", "西安", "古城墙、大雁塔、钟楼",
                "尊敬的旅客，我们的航班即将抵达西安。西安是一座历史悠久的城市，古城墙、大雁塔和钟楼等古迹见证了城市的漫长岁月。请您调直座椅靠背，收起小桌板，系好安全带；飞机完全停稳后，请听从客舱乘务员安排取回随身行李。感谢您选择本次航班，祝您在西安旅途愉快。",
                "Ladies and gentlemen, we are arriving in Xi'an. Xi'an is a historic city whose ancient city wall, Giant Wild Goose Pagoda and Bell Tower reflect its long history. Please return your seat back to the upright position, stow your tray table, and fasten your seat belt. After the aircraft comes to a complete stop, please follow the cabin crew's instructions when retrieving your carry-on baggage. Thank you for flying with us, and we wish you a pleasant stay in Xi'an.")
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
