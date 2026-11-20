using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace LikeJ.Bibles.App.Controls;

/// <summary>
/// 一段經文裡把搜尋字詞塗成磚紅的 TextBlock。
/// 不用底色標記也不用粗體：紙面上只有一個顏色在說話（見 docs\04）。
/// </summary>
public sealed class HighlightedText : TextBlock
{
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source),
        typeof(string),
        typeof(HighlightedText),
        new PropertyMetadata(string.Empty, OnSourceChanged));

    public static readonly DependencyProperty HighlightProperty = DependencyProperty.Register(
        nameof(Highlight),
        typeof(string),
        typeof(HighlightedText),
        new PropertyMetadata(string.Empty, OnSourceChanged));

    /// <summary>要顯示的整段文字。</summary>
    public string Source
    {
        get => (string)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    /// <summary>要塗成磚紅的字詞；空字串就是整段同一色。</summary>
    public string Highlight
    {
        get => (string)GetValue(HighlightProperty);
        set => SetValue(HighlightProperty, value);
    }

    private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((HighlightedText)d).Rebuild();

    private void Rebuild()
    {
        Inlines.Clear();

        var text = Source ?? string.Empty;
        var needle = Highlight?.Trim() ?? string.Empty;

        if (text.Length == 0) return;

        if (needle.Length == 0)
        {
            Inlines.Add(new Run(text));
            return;
        }

        var accent = TryFindResource("AccentBrush") as Brush;
        var index = 0;

        while (index < text.Length)
        {
            var hit = text.IndexOf(needle, index, StringComparison.Ordinal);
            if (hit < 0)
            {
                Inlines.Add(new Run(text[index..]));
                break;
            }

            if (hit > index) Inlines.Add(new Run(text[index..hit]));

            var run = new Run(text.Substring(hit, needle.Length));
            if (accent is not null) run.Foreground = accent;
            Inlines.Add(run);

            index = hit + needle.Length;
        }
    }
}
