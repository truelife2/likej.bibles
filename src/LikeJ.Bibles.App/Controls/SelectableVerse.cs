using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace LikeJ.Bibles.App.Controls;

/// <summary>
/// 唯讀、可選取複製的經文區塊。
/// 用 RichTextBox 而不用 TextBox，才能把行高與字級綁在一起（TextBox 不支援 LineHeight）；
/// 每個實例只承載一節，選取範圍不會跨節。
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

    public SelectableVerse()
    {
        Document = new FlowDocument { PagePadding = new Thickness(0) };
    }

    /// <summary>這一節的文字。</summary>
    public string VerseText
    {
        get => (string)GetValue(VerseTextProperty);
        set => SetValue(VerseTextProperty, value);
    }

    private static void OnVerseTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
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
        paragraph.Inlines.Add(new Run(VerseText ?? string.Empty));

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
}
