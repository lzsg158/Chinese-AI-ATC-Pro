using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Text-only callout wording. No TTS provider or pronunciation verification is implied.
/// </summary>
public static class TakeoffCalloutFormatter
{
    public static string Format(
        TakeoffCalloutKind kind,
        double? value,
        AtcPhraseologyLanguage language)
    {
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));
        if (!Enum.IsDefined(language))
            throw new ArgumentOutOfRangeException(nameof(language));

        return language == AtcPhraseologyLanguage.Chinese
            ? FormatChinese(kind, value)
            : FormatEnglish(kind, value);
    }

    private static string FormatChinese(TakeoffCalloutKind kind, double? value) => kind switch
    {
        TakeoffCalloutKind.V1 => "V1",
        TakeoffCalloutKind.Vr => "VR",
        TakeoffCalloutKind.V2 => "V2",
        TakeoffCalloutKind.Rotate => "抬轮",
        TakeoffCalloutKind.PositiveRate => "正上升率",
        TakeoffCalloutKind.GearUp => "起落架收起",
        TakeoffCalloutKind.GearDown => "起落架放下",
        TakeoffCalloutKind.Flaps => $"襟翼 {value:0} 度",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private static string FormatEnglish(TakeoffCalloutKind kind, double? value) => kind switch
    {
        TakeoffCalloutKind.V1 => "V1",
        TakeoffCalloutKind.Vr => "VR",
        TakeoffCalloutKind.V2 => "V2",
        TakeoffCalloutKind.Rotate => "Rotate",
        TakeoffCalloutKind.PositiveRate => "Positive rate",
        TakeoffCalloutKind.GearUp => "Gear up",
        TakeoffCalloutKind.GearDown => "Gear down",
        TakeoffCalloutKind.Flaps => $"Flaps {value:0}",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}
