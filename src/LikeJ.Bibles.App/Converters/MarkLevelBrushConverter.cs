using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace LikeJ.Bibles.App.Converters;

/// <summary>
/// 把標記分類（1–20）換成 Design.xaml 裡的 MarkNBrush；0 或查不到就畫透明。
/// 顏色只留在 Design.xaml，XAML 不必為每一類各寫一個 DataTrigger。
/// </summary>
public sealed class MarkLevelBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not int level || level < 1) return Brushes.Transparent;

        return Application.Current?.TryFindResource($"Mark{level}Brush") as Brush ?? Brushes.Transparent;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>文字標記專用：分類 N 換成同色系第 3 階的底色。</summary>
public sealed class MarkInlineBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not int level || level < 1) return Brushes.Transparent;

        return MarkPalette.InlineBrush(level) ?? Brushes.Transparent;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>
/// 20 類標記的色票：五個色系、每系四階（Design.xaml 的 Mark1–20）。
/// 底色一律用分類本身的顏色；文字標記只靠同色系較深的底線跟整節底色區分。
/// </summary>
public static class MarkPalette
{
    /// <summary>文字標記的底色：就是分類本身的顏色（與整節標記一致）。</summary>
    public static Brush? InlineBrush(int level) =>
        level is < 1 or > 20 ? null : Application.Current?.TryFindResource($"Mark{level}Brush") as Brush;

    /// <summary>文字標記的底線：同一色系最深的一階，疊在同色底色上還看得出來。</summary>
    public static Brush? UnderlineBrush(int level)
    {
        if (level is < 1 or > 20) return null;

        var shade = (level - 1) / 4 * 4 + 4;
        return Application.Current?.TryFindResource($"Mark{shade}Brush") as Brush;
    }
}
