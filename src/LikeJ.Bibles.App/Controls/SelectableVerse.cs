using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using LikeJ.Bibles.App.Converters;
using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.App.Controls;

/// <summary>
/// 唯讀、可選取複製的經文區塊。
/// 用 RichTextBox 而不用 TextBox，才能把行高與字級綁在一起（TextBox 不支援 LineHeight）；
/// 每個實例只承載一節，選取範圍不會跨節。
/// 字詞標記也用這裡畫：把文字切成幾段 Run，被標的那段加同色系底色與底線。
/// </summary>
public sealed class SelectableVerse : RichTextBox
{
    /// <summary>行高與字級的比例：17px 對應 27px，字級放大縮小都維持同樣的呼吸感。</summary>
    private const double LineHeightRatio = 1.45;
    public static readonly DependencyProperty VerseTextProperty = DependencyProperty.Register(
        nameof(VerseText),
        typeof(string),
        typeof(SelectableVerse),
        new PropertyMetadata(string.Empty, OnVerseTextChanged));

    public static readonly DependencyProperty HighlightsProperty = DependencyProperty.Register(
        nameof(Highlights),
        typeof(IReadOnlyList<VerseSpan>),
        typeof(SelectableVerse),
        new PropertyMetadata(null, OnHighlightsChanged));

    public SelectableVerse()
    {
        Document = new FlowDocument { PagePadding = new Thickness(0) };

        // 經文選單由 MainWindow 的模板直接掛在這個控制項上（ContextMenu 屬性）；
        // RichTextBox 只要有自己的 ContextMenu 就不會再開內建的「剪下／複製／貼上」選單。
    }

    /// <summary>這一節的文字。</summary>
    public string VerseText
    {
        get => (string)GetValue(VerseTextProperty);
        set => SetValue(VerseTextProperty, value);
    }

    /// <summary>這一節裡的字詞標記範圍；null 或空表示沒有。</summary>
    public IReadOnlyList<VerseSpan>? Highlights
    {
        get => (IReadOnlyList<VerseSpan>?)GetValue(HighlightsProperty);
        set => SetValue(HighlightsProperty, value);
    }

    /// <summary>
    /// 使用者目前選取的字在這一節裡的位置；沒有選取（或只選到空白）回傳 false。
    /// 供右鍵「文字標記」使用：選取範圍永遠只在一節之內。
    /// 用 TextRange 量實際字數，不能用 GetOffsetToPosition——那算的是檔案結構位置，
    /// Paragraph／Run 元素本身也佔位置，會整體偏移一兩個字（選 7、8、9 變 8、9、10）。
    /// </summary>
    public bool TryGetSelectionRange(out int start, out int length)
    {
        start = 0;
        length = 0;

        if (Selection.IsEmpty) return false;
        if (Document.Blocks.FirstBlock is not Paragraph paragraph) return false;

        var text = VerseText ?? string.Empty;
        if (text.Length == 0) return false;

        var from = new TextRange(paragraph.ContentStart, Selection.Start).Text.Length;
        var to = new TextRange(paragraph.ContentStart, Selection.End).Text.Length;

        if (from > to) (from, to) = (to, from);
        from = Math.Clamp(from, 0, text.Length);
        to = Math.Clamp(to, 0, text.Length);
        if (to <= from) return false;

        start = from;
        length = to - from;
        return true;
    }

    private static void OnVerseTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((SelectableVerse)d).RebuildDocument();

    private static void OnHighlightsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((SelectableVerse)d).RebuildDocument();

    /// <summary>字級、字型、粗體一變（使用者按 A+/A−、換字型、開粗體）就要重建，
    /// 因為 RichTextBox 的內文不會自動繼承外層的這些設定。</summary>
    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);

        if (e.Property == FontSizeProperty || e.Property == FontFamilyProperty || e.Property == FontWeightProperty)
        {
            RebuildDocument();
        }
    }

    private void RebuildDocument()
    {
        var lineHeight = Math.Round(FontSize * LineHeightRatio);

        // RichTextBox 的 FlowDocument 自成一個內容樹，不會從外層繼承字級／字型／字重，
        // 所以這裡要明確把目前值寫進段落，否則字級字型下拉看起來會「沒有作用」。
        var paragraph = new Paragraph
        {
            Margin = new Thickness(0),
            FontFamily = FontFamily,
            FontSize = FontSize,
            FontWeight = FontWeight,
            LineHeight = lineHeight,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        };

        AppendText(paragraph, VerseText ?? string.Empty);

        var document = new FlowDocument(paragraph)
        {
            PagePadding = new Thickness(0),
            FontFamily = FontFamily,
            FontSize = FontSize,
            FontWeight = FontWeight,
            LineHeight = lineHeight,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        };

        Document = document;
    }

    /// <summary>
    /// 依字詞標記把文字切成：普通 Run、標記 Run（底色＋底線）、普通 Run…
    /// 重疊或超出範圍的標記直接略過：資料壞掉不該讓整節畫不出來。
    /// </summary>
    private void AppendText(Paragraph paragraph, string text)
    {
        var spans = Highlights;

        if (spans is null || spans.Count == 0)
        {
            paragraph.Inlines.Add(new Run(text));
            return;
        }

        var index = 0;

        foreach (var span in spans.OrderBy(span => span.Start))
        {
            if (span.Start < index || span.Length <= 0) continue;
            if (span.Start + span.Length > text.Length) continue;

            if (span.Start > index) paragraph.Inlines.Add(new Run(text[index..span.Start]));

            var run = new Run(text.Substring(span.Start, span.Length));

            if (MarkPalette.InlineBrush(span.Level) is { } brush)
            {
                run.Background = brush;

                // 底線用同一色系最深的一階：底色就是分類色，靠這條線才分得出字詞範圍。
                var pen = new Pen(MarkPalette.UnderlineBrush(span.Level) ?? brush, 2);
                run.TextDecorations = new TextDecorationCollection
                {
                    new TextDecoration(TextDecorationLocation.Underline, pen, 0,
                        TextDecorationUnit.Pixel, TextDecorationUnit.Pixel),
                };
            }

            paragraph.Inlines.Add(run);
            index = span.Start + span.Length;
        }

        if (index < text.Length) paragraph.Inlines.Add(new Run(text[index..]));
    }
}
