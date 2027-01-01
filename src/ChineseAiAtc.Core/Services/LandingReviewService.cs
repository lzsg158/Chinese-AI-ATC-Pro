using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 着陆评分与离线点评：G 值分档、问题检测、本地中文吐槽。
/// 移植自 OpenFrequency core/flight_analyzer.py 与 core/flight_report.py（MIT）；
/// 去掉 LLM、SocketIO 与事件总线，点评改为确定性本地文案。
/// </summary>
public sealed class LandingReviewService
{
    private static readonly (double Threshold, string English, string Chinese, string Grade)[] Ratings =
    {
        (1.2, "Butter", "黄油着陆", "S"),
        (1.5, "Smooth", "平滑", "A"),
        (1.8, "Firm", "结实", "B"),
        (2.2, "Hard", "重着陆", "C"),
        (2.8, "Very Hard", "非常重", "D"),
        (double.PositiveInfinity, "Crash Landing", "砸机", "F")
    };

    private static readonly Dictionary<string, string[]> Roasts = new()
    {
        ["S"] = new[]
        {
            "黄油着陆，纯黄油。乘客甚至都没醒。",
            "云朵落地都比你重。漂亮。",
            "我们真的落地了吗？一点感觉都没有。"
        },
        ["A"] = new[]
        {
            "不错，不错。咖啡只洒出来一点。",
            "够平稳，这次我就不投诉了。",
            "与跑道温柔一吻，多浪漫。"
        },
        ["B"] = new[]
        {
            "起落架应该能扛住。大概吧。",
            "结实但合理，像我奶奶的握手。",
            "你落地了，这勉强算个成就。"
        },
        ["C"] = new[]
        {
            "这是落地还是地震？",
            "我在机械斗牛上都没这么颠。",
            "跑道之后需要做心理治疗。"
        },
        ["D"] = new[]
        {
            "你忘了拉平，还是干脆放弃了？",
            "希望你轮胎没付全价。",
            "这不是落地，这是带着脾气到场。"
        },
        ["F"] = new[]
        {
            "女士们先生们，我们撞上了。",
            "恭喜你发明了新的落地方式：可控撞毁。",
            "连黑匣子都在写投诉信。"
        }
    };

    private static readonly string[] BounceComments =
    {
        "另外，{0} 次弹跳？给个痛快吧！",
        "那 {0} 次弹跳真是锦上添花。",
        "{0} 次弹跳倒是挺有创意。不是。"
    };

    private readonly Random _random;

    public LandingReviewService(Random? random = null)
    {
        _random = random ?? new Random();
    }

    public static LandingGrade Rate(double gForce)
    {
        foreach (var item in Ratings)
        {
            if (gForce < item.Threshold)
            {
                return new LandingGrade
                {
                    Description = item.English,
                    ChineseDescription = item.Chinese,
                    Grade = item.Grade
                };
            }
        }

        return new LandingGrade { Description = "Unknown", ChineseDescription = "未知", Grade = "?" };
    }

    public static IReadOnlyList<string> DetectIssues(LandingCapture landing)
    {
        var issues = new List<string>();
        LandingGrade grade = Rate(landing.GForce);
        if (landing.GForce > 2.0)
        {
            issues.Add($"过载 {landing.GForce:0.0} G（{grade.ChineseDescription}）");
        }

        if (landing.Bounces > 0)
        {
            issues.Add($"弹跳 {landing.Bounces} 次");
        }

        if (landing.TouchdownSpeedKnots > 150)
        {
            issues.Add($"接地速度 {landing.TouchdownSpeedKnots:0} 节（过快）");
        }

        if (landing.HeadingStabilityDegrees > 5)
        {
            issues.Add($"航向不稳定：平均偏移 {landing.HeadingStabilityDegrees:0.0}°");
        }

        if (landing.Flaps < 0.5)
        {
            issues.Add("襟翼未完全放出");
        }

        if (issues.Count == 0)
        {
            issues.Add("未发现重大问题——安静得可疑。");
        }

        return issues;
    }

    public LandingReview GenerateQuickReview(LandingCapture landing)
    {
        LandingGrade rated = Rate(landing.GForce);
        string[] comments = Roasts.TryGetValue(rated.Grade, out var list) ? list : Roasts["C"];
        string comment = comments[_random.Next(comments.Length)];
        if (landing.Bounces > 0)
        {
            string bounce = BounceComments[_random.Next(BounceComments.Length)];
            comment += " " + string.Format(bounce, landing.Bounces);
        }

        return new LandingReview
        {
            Score = rated.Grade,
            GradeDescription = rated.ChineseDescription,
            Comment = comment,
            GForce = landing.GForce,
            Bounces = landing.Bounces,
            TouchdownSpeedKnots = landing.TouchdownSpeedKnots,
            FlapsFraction = landing.Flaps,
            HeadingStabilityDegrees = landing.HeadingStabilityDegrees,
            Issues = DetectIssues(landing)
        };
    }
}
