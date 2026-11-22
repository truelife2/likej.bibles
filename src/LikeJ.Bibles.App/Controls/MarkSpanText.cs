using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using LikeJ.Bibles.App.Converters;
using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.App.Controls;

/// <summary>
/// 一行唯讀的經文，其中一段字用文字標記的顏色上底色＋底線。
/// 標記清單的文字標記列用它：整節經文照樣看得到，標記的那幾個字留在句中，
/// 不必把整節文字換成一小塊色塊。
/// </summary>
public sealed class MarkSpanText : TextBlock
{
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source), typeof(string), typeof(MarkSpanText),
        new FrameworkPropertyMetadata(string.Empty, OnSourceChanged));

    /// <summary>要標記的那幾個字；空白時整段只是一般經文。</summary>
    public static readonly DependencyProperty SpanProperty = DependencyProperty.Register(
        nameof(Span), typeof(string), typeof(MarkSpanText),
        new FrameworkPropertyMetadata(string.Empty, OnSourceChanged));

    /// <summary>存檔時的起始位置；只是提示，經文改過就用文字重新找。</summary>
    public static readonly DependencyProperty StartProperty = DependencyProperty.Register(
        nameof(Start), typeof(int), typeof(MarkSpanText),
        new FrameworkPropertyMetadata(0, OnSourceChanged));

    /// <summary>分類 1–20；決定同色系要塗哪一階。</summary>
    public static readonly DependencyProperty LevelProperty = DependencyProperty.Register(
        nameof(Level), typeof(int), typeof(MarkSpanText),
        new FrameworkPropertyMetadata(0, OnSourceChanged));

    public string Source
    {
        get => (string)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public string Span
    {
        get => (string)GetValue(SpanProperty);
        set => SetValue(SpanProperty, value);
    }

    public int Start
    {
        get => (int)GetValue(StartProperty);
        set => SetValue(StartProperty, value);
    }

    public int Level
    {
        get => (int)GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((MarkSpanText)d).Rebuild();

    private void Rebuild()
    {
        Inlines.Clear();

        var text = Source ?? string.Empty;
        if (text.Length == 0) return;

        var brush = MarkPalette.InlineBrush(Level);

        if (brush is null || MarkSpanLocator.Locate(text, Span, Start) is not { } at)
        {
            Inlines.Add(new Run(text));
            return;
        }

        if (at.Start > 0) Inlines.Add(new Run(text[..at.Start]));

        // 底線用同一色系最深的一階：底色就是分類色，靠這條線才分得出字詞範圍。
        var pen = new Pen(MarkPalette.UnderlineBrush(Level) ?? brush, 2);
        var marked = new Run(text.Substring(at.Start, at.Length))
        {
            Background = brush,
            TextDecorations = [new TextDecoration(TextDecorationLocation.Underline, pen, 0, TextDecorationUnit.Pixel, TextDecorationUnit.Pixel)],
        };
        Inlines.Add(marked);

        var rest = at.Start + at.Length;
        if (rest < text.Length) Inlines.Add(new Run(text[rest..]));
    }
}
