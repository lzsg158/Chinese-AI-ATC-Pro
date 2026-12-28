using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Original Chinese/English meal-service announcements. The text is queued to the
/// unified audio manager; no speech synthesis or playback happens here.
/// </summary>
public static class MealServiceText
{
    public static string Start(AtcPhraseologyLanguage language) => language == AtcPhraseologyLanguage.Chinese
        ? "女士们、先生们，客舱送餐服务现在开始。请调整好小桌板，我们会有序为您提供服务。"
        : "Ladies and gentlemen, cabin meal service is now starting. Please prepare your tray table; we will serve you in order.";

    public static string Content(MealServiceContent content, AtcPhraseologyLanguage language) =>
        (content, language) switch
        {
            (MealServiceContent.Meal, AtcPhraseologyLanguage.Chinese) =>
                "现在开始提供正餐，请您调整好小桌板。用餐时请妥善放置热饮，防止烫伤。",
            (MealServiceContent.Meal, AtcPhraseologyLanguage.English) =>
                "We are now serving meals. Please prepare your tray table and handle hot drinks carefully.",
            (MealServiceContent.Beverage, AtcPhraseologyLanguage.Chinese) =>
                "现在开始提供饮品，热饮请小心饮用。",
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
                "女士们、先生们，客舱送餐服务已暂停。",
            (MealServicePauseReason.Manual, AtcPhraseologyLanguage.English) =>
                "Ladies and gentlemen, cabin meal service is paused.",
            (MealServicePauseReason.Turbulence, AtcPhraseologyLanguage.Chinese) =>
                "女士们、先生们，由于前方颠簸，客舱送餐服务已暂停。请您回到座位并系好安全带。",
            (MealServicePauseReason.Turbulence, AtcPhraseologyLanguage.English) =>
                "Due to turbulence, cabin meal service is paused. Please return to your seat and fasten your seat belt.",
            (MealServicePauseReason.Safety, AtcPhraseologyLanguage.Chinese) =>
                "女士们、先生们，因安全原因，客舱送餐服务已暂停。请听从客舱乘务员的安排。",
            (MealServicePauseReason.Safety, AtcPhraseologyLanguage.English) =>
                "Ladies and gentlemen, cabin meal service is paused for safety. Please follow the cabin crew's instructions.",
            _ => throw new ArgumentOutOfRangeException(nameof(reason))
        };

    public static string Resume(AtcPhraseologyLanguage language) =>
        language == AtcPhraseologyLanguage.Chinese
            ? "女士们、先生们，客舱送餐服务已恢复。"
            : "Ladies and gentlemen, cabin meal service has resumed.";

    public static string End(AtcPhraseologyLanguage language) =>
        language == AtcPhraseologyLanguage.Chinese
            ? "女士们、先生们，本次客舱送餐服务已结束，感谢您的配合。"
            : "Ladies and gentlemen, cabin meal service has ended. Thank you for your cooperation.";

    public static string Reason(MealServicePauseReason reason) => reason switch
    {
        MealServicePauseReason.Manual => "手动暂停",
        MealServicePauseReason.Turbulence => "颠簸暂停",
        MealServicePauseReason.Safety => "安全暂停",
        _ => reason.ToString()
    };
}
