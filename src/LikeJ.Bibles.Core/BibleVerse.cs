namespace LikeJ.Bibles.Core;

/// <summary>
/// 一節（或一段連續節）的經文。<see cref="End"/> 大於 <see cref="Start"/> 表示來源把多節併成一節，
/// 例如台語版民數記的「5-15」共用同一段文字。
/// </summary>
public readonly record struct BibleVerse(int Start, int End, string Text)
{
    /// <summary>是否與 [from, to] 有重疊；範圍節只要部分重疊就算命中。</summary>
    public bool Overlaps(int from, int to) => Start <= to && End >= from;

    /// <summary>顯示用節號：單節是「3」，範圍節是「5–15」（en dash，與參照顯示一致）。</summary>
    public string Label => Start == End ? Start.ToString() : $"{Start}\u2013{End}";
}

/// <summary>一章的經文；<see cref="Number"/> 是阿拉伯數字章號。</summary>
public sealed record BibleChapter(int Number, IReadOnlyList<BibleVerse> Verses);
