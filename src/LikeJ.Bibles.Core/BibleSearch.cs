namespace LikeJ.Bibles.Core;

/// <summary>一筆搜尋結果：哪一卷哪一章哪一節，以及那一節的全文。</summary>
public sealed record SearchHit(BibleBook Book, int Chapter, string Label, string Text)
{
    /// <summary>人看的參照，例如「詩篇 23:1」。</summary>
    public string Reference => $"{Book.Name} {Chapter}:{Label}";

    /// <summary>這一節的起始節號（範圍節取前面那個），畫面用它捲到正確的一列。</summary>
    public int Start
    {
        get
        {
            var span = Label.AsSpan();
            var length = 0;
            while (length < span.Length && char.IsAsciiDigit(span[length])) length++;
            return length > 0 && int.TryParse(span[..length], out var number) ? number : 0;
        }
    }
}

/// <summary>
/// 在單一譯本的經文裡找字串。只做「含這段字」的比對，不做模糊、不做同義詞：
/// 查經要的是字面，猜錯反而比找不到更麻煩。
/// </summary>
public static class BibleSearch
{
    /// <summary>預設最多回傳幾節；整本都在畫面上排隊沒有意義，也拖慢捲動。</summary>
    public const int DefaultLimit = 200;

    public static IReadOnlyList<SearchHit> Search(
        BibleRepository repository,
        string version,
        string? query,
        int limit = DefaultLimit)
    {
        var needle = query?.Trim();
        if (string.IsNullOrEmpty(needle) || limit <= 0) return [];

        var hits = new List<SearchHit>();

        foreach (var book in BibleBooks.All)
        {
            foreach (var chapter in repository.LoadBook(version, book))
            {
                foreach (var verse in chapter.Verses)
                {
                    if (!verse.Text.Contains(needle, StringComparison.Ordinal)) continue;

                    hits.Add(new SearchHit(book, chapter.Number, verse.Label, verse.Text));
                    if (hits.Count >= limit) return hits;
                }
            }
        }

        return hits;
    }
}
