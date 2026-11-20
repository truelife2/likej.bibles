using System.Text.RegularExpressions;

namespace LikeJ.Bibles.Core;

/// <summary>
/// 單一經文參照，例如「創1:1-5」「詩23」「太5:3-12」。
/// </summary>
public sealed partial record BibleReference(BibleBook Book, int Chapter, int? FromVerse, int? ToVerse)
{
    [GeneratedRegex(@"^\s*(?<book>\S+?)\s*(?<chapter>\d+)\s*(?:[:：]\s*(?<from>\d+)\s*(?:[-–—~～]\s*(?<to>\d+))?)?\s*$")]
    private static partial Regex Pattern();

    /// <summary>顯示用文字，例如「創世記 1:1–5」。範圍用 en dash，與介面副標一致。</summary>
    public string Display =>
        FromVerse is null
            ? $"{Book.Name} {Chapter}"
            : ToVerse is null || ToVerse == FromVerse
                ? $"{Book.Name} {Chapter}:{FromVerse}"
                : $"{Book.Name} {Chapter}:{FromVerse}–{ToVerse}";

    /// <summary>取此參照的節範圍；只給章時回傳 (1, int.MaxValue)。</summary>
    public (int From, int To) VerseRange =>
        FromVerse is null ? (1, int.MaxValue) : (FromVerse.Value, ToVerse ?? FromVerse.Value);

    public static BibleReference? TryParse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var match = Pattern().Match(text);
        if (!match.Success) return null;

        var book = BibleBooks.Find(match.Groups["book"].Value);
        if (book is null) return null;

        var chapter = int.Parse(match.Groups["chapter"].Value);
        if (chapter < 1 || chapter > book.Chapters) return null;

        int? from = match.Groups["from"].Success ? int.Parse(match.Groups["from"].Value) : null;
        int? to = match.Groups["to"].Success ? int.Parse(match.Groups["to"].Value) : null;

        if (from is null) return new BibleReference(book, chapter, null, null);

        to ??= from;
        if (to < from) (from, to) = (to, from);

        return new BibleReference(book, chapter, from, to);
    }

    /// <summary>解析多段參照；分隔字元可用分號、逗號或空白。</summary>
    public static IReadOnlyList<BibleReference> ParseMany(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];

        var parts = Regex.Split(text, @"[;；,，、\s]+")
            .Where(part => part.Length > 0)
            .Select(TryParse)
            .OfType<BibleReference>()
            .ToList();

        return parts;
    }
}
