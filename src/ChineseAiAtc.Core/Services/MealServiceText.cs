using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Original Chinese/English meal-service announcements. The text is queued to the
/// unified audio manager; no speech synthesis or playback happens here.
/// </summary>
public static class MealServiceText
{
    public static string Start(AtcPhraseologyLanguage language) => language == AtcPhraseologyLanguage.Chinese
        ? "客舱送餐服务现在开始。"
        : "Cabin meal service is now starting.";

    public static string Content(MealServiceContent content, AtcPhraseologyLanguage language) =>
        (content, language) switch
        {
            (MealServiceContent.Meal, AtcPhraseologyLanguage.Chinese) =>
                "现在开始提供正餐，请调整好小桌板。",
            (MealServiceContent.Meal, AtcPhraseologyLanguage.English) =>
                "We are now serving meals. Please prepare your tray table.",
            (MealServiceContent.Beverage, AtcPhraseologyLanguage.Chinese) =>
                "现在开始提供饮品，热饮请小心。",
            (MealServiceContent.Beverage, AtcPhraseologyLanguage.English) =>
                "We are now serving beverages. Please use caution with hot drinks.",
            (MealServiceContent.SpecialMeal, AtcPhraseologyLanguage.Chinese) =>
                "特殊餐食将单独送达，请向乘务员确认。",
            (MealServiceContent.SpecialMeal, AtcPhraseologyLanguage.English) =>
                "Special meals will be delivered separately. Please confirm with the cabin crew.",
            _ => throw new ArgumentOutOfRangeException(nameof(content))
        };

    public static string Pause(MealServicePauseReason reason, AtcPhraseologyLanguage language) =>
        (reason, language) switch
        {
            (MealServicePauseReason.Manual, AtcPhraseologyLanguage.Chinese) =>
                "客舱送餐服务已暂停。",
            (MealServicePauseReason.Manual, AtcPhraseologyLanguage.English) =>
                "Cabin meal service is paused.",
            (MealServicePauseReason.Turbulence, AtcPhraseologyLanguage.Chinese) =>
                "前方有颠簸，客舱送餐服务已暂停。",
            (MealServicePauseReason.Turbulence, AtcPhraseologyLanguage.English) =>
                "Due to turbulence, cabin meal service is paused.",
            (MealServicePauseReason.Safety, AtcPhraseologyLanguage.Chinese) =>
                "因安全原因，客舱送餐服务已暂停。",
            (MealServicePauseReason.Safety, AtcPhraseologyLanguage.English) =>
                "Cabin meal service is paused for safety.",
            _ => throw new ArgumentOutOfRangeException(nameof(reason))
        };

    public static string Resume(AtcPhraseologyLanguage language) =>
        language == AtcPhraseologyLanguage.Chinese
            ? "客舱送餐服务已恢复。"
            : "Cabin meal service has resumed.";

    public static string End(AtcPhraseologyLanguage language) =>
        language == AtcPhraseologyLanguage.Chinese
            ? "本次客舱送餐服务已结束。"
            : "Cabin meal service has ended.";

    public static string Reason(MealServicePauseReason reason) => reason switch
    {
        MealServicePauseReason.Manual => "手动暂停",
        MealServicePauseReason.Turbulence => "颠簸暂停",
        MealServicePauseReason.Safety => "安全暂停",
        _ => reason.ToString()
    };
}
