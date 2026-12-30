using System.Windows;
using System.Windows.Media;

namespace ChineseAiAtc.Host;

/// <summary>
/// Applies the shared product surface to a code-built window.
///
/// An implicit <c>Style TargetType="Window"</c> in ProductTheme.xaml does
/// not apply to Window subclasses, so XAML windows set Background /
/// Foreground / FontFamily explicitly and code-built windows call this.
/// Without it those windows rendered white with dark controls on top
/// (the "white background, black blocks" screenshots). Control-level
/// implicit styles (TextBox, ComboBox, CheckBox, ...) do apply to the
/// exact control types and need no per-window work.
/// </summary>
internal static class ProductWindowChrome
{
    public static void Apply(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        // Constructed windows may run before App resources are available
        // (e.g. Windows regression test, recovery or isolated tool launch).
        if (window.TryFindResource("ProductBackgroundBrush") is null)
            window.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/ChineseAiAtc.Host;component/Themes/ProductTheme.xaml",
                    UriKind.Absolute)
            });
        window.Background = (Brush)window.FindResource("ProductBackgroundBrush");
        window.Foreground = (Brush)window.FindResource("ProductTextBrush");
        window.FontFamily = (FontFamily)window.FindResource("ProductFontFamily");
        window.FontSize = 14;
        window.UseLayoutRounding = true;
        window.SnapsToDevicePixels = true;
    }
}
