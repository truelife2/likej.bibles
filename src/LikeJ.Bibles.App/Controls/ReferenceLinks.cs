using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using LikeJ.Bibles.App.ViewModels;
using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.App.Controls;

/// <summary>
/// 一段經文參照文字，其中每一段各自是一條連結。
/// 單節時跟原本的 Hyperlink 一樣；多段（「太 1:1；路 3:23」）時分號、逗號只當分隔，
/// 點哪一段就跳到哪一段，不再整串只有一個連結、只能去第一段。
/// </summary>
public sealed class ReferenceLinks : TextBlock
{
    public static readonly DependencyProperty ReferenceProperty = DependencyProperty.Register(
        nameof(Reference), typeof(string), typeof(ReferenceLinks),
        new FrameworkPropertyMetadata(string.Empty, OnContentChanged));

    /// <summary>連結前面的文字（例如事件名稱）；文字與連結之間用 <see cref="PrefixGap"/> 隔開。</summary>
    public static readonly DependencyProperty PrefixProperty = DependencyProperty.Register(
        nameof(Prefix), typeof(string), typeof(ReferenceLinks),
        new FrameworkPropertyMetadata(string.Empty, OnContentChanged));

    public static readonly DependencyProperty PrefixGapProperty = DependencyProperty.Register(
        nameof(PrefixGap), typeof(string), typeof(ReferenceLinks),
        new FrameworkPropertyMetadata("　", OnContentChanged));

    /// <summary>連結樣式；預設找資源裡的 VerseLink。</summary>
    public static readonly DependencyProperty LinkStyleProperty = DependencyProperty.Register(
        nameof(LinkStyle), typeof(Style), typeof(ReferenceLinks),
        new FrameworkPropertyMetadata(null, OnContentChanged));

    public string Reference
    {
        get => (string)GetValue(ReferenceProperty);
        set => SetValue(ReferenceProperty, value);
    }

    public string Prefix
    {
        get => (string)GetValue(PrefixProperty);
        set => SetValue(PrefixProperty, value);
    }

    public string PrefixGap
    {
        get => (string)GetValue(PrefixGapProperty);
        set => SetValue(PrefixGapProperty, value);
    }

    public Style? LinkStyle
    {
        get => (Style?)GetValue(LinkStyleProperty);
        set => SetValue(LinkStyleProperty, value);
    }

    private static void OnContentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((ReferenceLinks)d).Rebuild();

    private void Rebuild()
    {
        Inlines.Clear();

        if (Prefix is { Length: > 0 } prefix)
        {
            Inlines.Add(new Run(prefix));
            Inlines.Add(new Run(PrefixGap));
        }

        var text = Reference ?? string.Empty;
        if (text.Length == 0) return;

        var style = LinkStyle ?? TryFindResource("VerseLink") as Style
                    ?? Application.Current?.TryFindResource("VerseLink") as Style;
        BibleReference? previous = null;

        // 保留分隔字元，原文照顯示；只有看得懂的段落才是連結。
        foreach (var token in Regex.Split(text, "([;；,，、\\r\\n]+)"))
        {
            if (token.Length == 0) continue;

            var trimmed = token.Trim();
            var target = BibleReference.TryParse(trimmed);

            // 逗號後只寫節號（「創 50:22,26」）：接續前一段的卷章。
            if (target is null && previous is not null
                && int.TryParse(trimmed, out var verse) && verse >= 1)
            {
                target = previous with { FromVerse = verse, ToVerse = verse };
            }

            if (target is null)
            {
                Inlines.Add(new Run(token));
                continue;
            }

            previous = target;

            // 用完整書名當參數：ReadScripture 一定解析得到，逗號續節也已補成完整參照。
            var query = target.Display;
            var link = new Hyperlink(new Run(token)) { Style = style };
            link.Click += (_, _) => NavigateTo(query);
            Inlines.Add(link);
        }
    }

    private void NavigateTo(string reference)
    {
        if (FindViewModel() is { } viewModel) viewModel.ReadScripture(reference);
    }

    /// <summary>從自己往上找 DataContext 是 ViewModel 的祖先（人物面板會搬到獨立視窗，不能只靠 Window.DataContext）。</summary>
    private MainViewModel? FindViewModel()
    {
        for (DependencyObject? current = this; current is not null; current = ParentOf(current))
        {
            if (current is FrameworkElement { DataContext: MainViewModel viewModel }) return viewModel;
        }

        return Application.Current?.MainWindow?.DataContext as MainViewModel;
    }

    private static DependencyObject? ParentOf(DependencyObject element) =>
        VisualTreeHelper.GetParent(element) ?? LogicalTreeHelper.GetParent(element);
}
