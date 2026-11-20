namespace LikeJ.Bibles.Core;

/// <summary>
/// 經文正文的字型鏈。
/// 使用者選的字型只當「第一順位」：台語罕字、造字區與擴充字集靠後面幾個字型補，
/// 所以不論選哪一種，尾巴都要留著，缺字才不會變成豆腐方塊。
/// </summary>
public static class BibleFonts
{
    public const string Serif = "Noto Serif TC";

    public const string Han = "Open Han Bible TC";

    public const string Kai = "DFKai-SB";

    public const string Ming = "PMingLiU";

    public const string Hei = "Microsoft JhengHei UI";

    /// <summary>保底順序：Open Han Bible TC 補台語罕字，MingLiU-ExtB／HKSCS 補 3 個擴充字，最後黑體。</summary>
    public static readonly IReadOnlyList<string> Fallbacks =
        [Han, "MingLiU-ExtB", "MingLiU_HKSCS", Hei];

    /// <summary>主字型排第一，接上保底字型（去重）；以逗號分隔，直接給 <c>FontFamily</c> 用。</summary>
    public static string Chain(string? primary)
    {
        var first = string.IsNullOrWhiteSpace(primary) ? Serif : primary.Trim();

        var families = new List<string> { first };
        families.AddRange(Fallbacks.Where(fallback =>
            !string.Equals(fallback, first, StringComparison.OrdinalIgnoreCase)));

        return string.Join(", ", families);
    }
}
